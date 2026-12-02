using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;
using CommunityToolkit.Mvvm.Input;
using UzImlo.App.Editor;
using UzImlo.App.Localization;
using UzImlo.App.Services;
using UzImlo.App.ViewModels;
using UzImlo.Core;
using UzImlo.Core.Checking;
using UzImlo.Core.Documents;
using UzImlo.Core.Orthography;
using UzImlo.Core.Text;

namespace UzImlo.App.Views;

/// <summary>Main window: editor with background spell checking, error list and Izoh panels.</summary>
public sealed partial class MainWindow : Window
{
    private readonly SpellingRenderer _renderer = new();
    private readonly DispatcherTimer _debounce;
    private readonly DispatcherTimer _izohDebounce;
    private readonly Localizer _l = Localizer.Instance;
    private CancellationTokenSource? _pending;
    private LoadedDocument? _loaded;
    private int _version;
    private bool _closeConfirmed;
    private bool _settingText;

    /// <summary>Creates the window.</summary>
    public MainWindow()
    {
        InitializeComponent();
        _debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _debounce.Tick += (_, _) =>
        {
            _debounce.Stop();
            _ = CheckNowAsync();
        };
        _izohDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        _izohDebounce.Tick += (_, _) =>
        {
            _izohDebounce.Stop();
            _ = ExplainAtCaretAsync();
        };

        Editor.Options.EnableHyperlinks = false;
        Editor.Options.EnableEmailHyperlinks = false;
        Editor.Options.HighlightCurrentLine = false;
        Editor.TextArea.TextView.BackgroundRenderers.Add(_renderer);
        Editor.Document.Changed += OnDocumentChanged;
        Editor.TextChanged += (_, _) =>
        {
            _version++;
            if (!_settingText && ViewModel is { } vm)
            {
                vm.IsModified = true;
            }

            _debounce.Stop();
            _debounce.Start();
        };
        Editor.TextArea.Caret.PositionChanged += (_, _) => OnCaretMoved();
        Editor.TextArea.AddHandler(KeyDownEvent, OnTextAreaKeyDown, RoutingStrategies.Tunnel);
        Editor.ContextRequested += OnEditorContextRequested;
        ErrorList.SelectionChanged += OnErrorListSelection;
        _l.LanguageChanged += (_, _) =>
        {
            RebuildRecentMenu();
            OnCaretMoved();
        };

        AddKey(Key.N, KeyModifiers.Control, () => _ = NewDocumentAsync());
        AddKey(Key.O, KeyModifiers.Control, () => _ = OpenAsync());
        AddKey(Key.S, KeyModifiers.Control, () => _ = SaveAsync(false));
        AddKey(Key.S, KeyModifiers.Control | KeyModifiers.Shift, () => _ = SaveAsync(true));
        AddKey(Key.P, KeyModifiers.Control, () => _ = PrintAsync());
        AddKey(Key.F, KeyModifiers.Control, () => OpenSearch(false));
        AddKey(Key.H, KeyModifiers.Control, () => OpenSearch(true));
        AddKey(Key.F7, KeyModifiers.None, () => _ = CheckNowAsync());
        AddKey(Key.F8, KeyModifiers.None, GoToNextError);
        AddKey(Key.I, KeyModifiers.Control, () => _ = ShowIzohAsync());
        AddKey(Key.K, KeyModifiers.Control | KeyModifiers.Shift, () => Transliterate(Script.Cyrillic));
        AddKey(Key.L, KeyModifiers.Control | KeyModifiers.Shift, () => Transliterate(Script.Latin95));
        AddKey(Key.Y, KeyModifiers.Control | KeyModifiers.Shift, () => Transliterate(Script.Latin26));
        AddKey(Key.OemPlus, KeyModifiers.Control, () => Zoom(+1));
        AddKey(Key.Add, KeyModifiers.Control, () => Zoom(+1));
        AddKey(Key.OemMinus, KeyModifiers.Control, () => Zoom(-1));
        AddKey(Key.Subtract, KeyModifiers.Control, () => Zoom(-1));
    }

    /// <summary>The view model.</summary>
    public MainViewModel? ViewModel => DataContext as MainViewModel;

    /// <summary>Number of underlined issues currently shown (tests).</summary>
    public int UnderlinedCount => _renderer.Count;

    /// <summary>The issues currently underlined (tests).</summary>
    public IReadOnlyList<Issue> UnderlinedIssues => _renderer.Issues;

    /// <summary>The editor text.</summary>
    public string Text => Editor.Text ?? string.Empty;

    /// <summary>Replaces the editor text without marking the document modified (tests, file loading).</summary>
    public void SetText(string text)
    {
        _settingText = true;
        try
        {
            Editor.Document.UndoStack.ClearAll();
            Editor.Text = text;
            Editor.Document.UndoStack.ClearAll();
            Editor.TextArea.Caret.Offset = 0;
        }
        finally
        {
            _settingText = false;
        }
    }

    /// <inheritdoc />
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (ViewModel is { } vm)
        {
            ApplySettings(vm.Services.Settings);
            vm.ResetIzoh();
            vm.Status = _l["status.ready"];
            vm.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName is nameof(MainViewModel.ShowErrorList) or nameof(MainViewModel.ShowIzoh))
                {
                    UpdateSidePanel();
                    if (args.PropertyName == nameof(MainViewModel.ShowIzoh) && vm.ShowIzoh)
                    {
                        _ = ExplainAtCaretAsync();
                    }
                }
            };
            UpdateSidePanel();
            RebuildRecentMenu();
        }
    }

    /// <inheritdoc />
    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (_closeConfirmed || ViewModel is not { IsModified: true })
        {
            SaveWindowState();
            return;
        }

        e.Cancel = true;
        _ = ConfirmCloseAsync();
    }

    // ───────────────────────────── checking ─────────────────────────────

    /// <summary>Checks the current text now and applies the result; completes on the UI thread.</summary>
    public async Task CheckNowAsync()
    {
        var vm = ViewModel;
        if (vm is null)
        {
            return;
        }

        if (_pending is { } previous)
        {
            await previous.CancelAsync().ConfigureAwait(true);
        }

        var cts = new CancellationTokenSource();
        _pending = cts;
        string text = Editor.Text ?? string.Empty;
        int version = _version;
        try
        {
            var result = await Task.Run(() => vm.Check(text, cts.Token), cts.Token).ConfigureAwait(true);
            if (cts.IsCancellationRequested || version != _version)
            {
                return;
            }

            vm.Apply(result);
            _renderer.SetIssues(result.Issues);
            Editor.TextArea.TextView.InvalidateLayer(KnownLayer.Selection);
        }
        catch (OperationCanceledException)
        {
            // A newer edit superseded this check.
        }
    }

    private void OnDocumentChanged(object? sender, DocumentChangeEventArgs e)
    {
        _renderer.OnDocumentChanged(e);
        Editor.TextArea.TextView.InvalidateLayer(KnownLayer.Selection);
    }

    private void GoToNextError()
    {
        if (ViewModel?.NextIssue(Editor.CaretOffset + 1) is { } issue)
        {
            SelectRange(issue.Start, issue.Length);
        }
    }

    private void OnErrorListSelection(object? sender, SelectionChangedEventArgs e)
    {
        if (ErrorList.SelectedItem is ErrorItem item && ViewModel?.NextIssue(Editor.SelectionStart + Editor.SelectionLength, item.Word) is { } issue)
        {
            SelectRange(issue.Start, issue.Length);
            ErrorList.SelectedItem = null; // a second click jumps to the next occurrence
        }
    }

    /// <summary>Selects a range and scrolls it into view (error list, next error, tests).</summary>
    public void SelectRange(int start, int length)
    {
        if (start < 0 || start + length > Editor.Document.TextLength)
        {
            return;
        }

        Editor.Select(start, length);
        var loc = Editor.Document.GetLocation(start);
        Editor.ScrollTo(loc.Line, loc.Column);
        Editor.TextArea.Focus();
    }

    // ─────────────────────────── context menu ───────────────────────────

    private void OnEditorContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        int offset = Editor.CaretOffset;
        if (e.TryGetPosition(Editor, out var point) && Editor.GetPositionFromPoint(point) is { } pos)
        {
            offset = Editor.Document.GetOffset(pos.Location);
        }

        var menu = BuildContextMenu(offset);
        e.Handled = true;
        menu.Open(Editor);
    }

    /// <summary>Builds the context menu for <paramref name="offset"/> (F-03); public for tests.</summary>
    public ContextMenu BuildContextMenu(int offset)
    {
        var menu = new ContextMenu();
        var vm = ViewModel;
        if (vm is not null && _renderer.IssueAt(offset) is { } issue)
        {
            var suggestions = vm.Suggest(issue);
            if (issue.Kind != IssueKind.Spelling && issue.Fix is { } fix)
            {
                menu.Items.Add(Item(_l.Format("ctx.fix", fix), () => ReplaceIssue(issue, fix), bold: true));
            }
            else if (suggestions.Count == 0)
            {
                menu.Items.Add(new MenuItem { Header = _l["ctx.noSuggestions"], IsEnabled = false });
            }
            else
            {
                foreach (string s in suggestions)
                {
                    menu.Items.Add(Item(s, () => ReplaceIssue(issue, s), bold: true));
                }

                var all = new MenuItem { Header = _l.Format("ctx.replaceAll", string.Empty).TrimEnd(' ', ':') };
                foreach (string s in suggestions)
                {
                    all.Items.Add(Item(s, () => ReplaceAll(issue.Word, s)));
                }

                menu.Items.Add(all);
            }

            menu.Items.Add(new Separator());
            menu.Items.Add(Item(_l["ctx.ignore"], () => IgnoreWord(issue.Word)));
            if (issue.Kind == IssueKind.Spelling)
            {
                menu.Items.Add(Item(_l["ctx.addToDictionary"], () => AddToDictionary(issue.Word)));
            }

            menu.Items.Add(new Separator());
        }

        if (WordAt(offset) is { Length: > 0 } word)
        {
            menu.Items.Add(Item(_l["ctx.izoh"], () => _ = ShowIzohAsync(word)));
            menu.Items.Add(new Separator());
        }

        menu.Items.Add(Item(_l["menu.edit.cut"], () => Editor.Cut()));
        menu.Items.Add(Item(_l["menu.edit.copy"], () => Editor.Copy()));
        menu.Items.Add(Item(_l["menu.edit.paste"], () => _ = PasteSanitizedAsync()));
        return menu;
    }

    private static MenuItem Item(string header, Action action, bool bold = false)
    {
        var item = new MenuItem { Header = header, Command = new RelayCommand(action) };
        if (bold)
        {
            item.FontWeight = FontWeight.SemiBold;
        }

        return item;
    }

    /// <summary>Replaces one flagged word (context menu).</summary>
    public void ReplaceIssue(Issue issue, string replacement)
    {
        var doc = Editor.Document;
        if (issue.End <= doc.TextLength && doc.GetText(issue.Start, issue.Length) == issue.Word)
        {
            doc.Replace(issue.Start, issue.Length, replacement);
        }
    }

    /// <summary>Replaces every flagged occurrence of <paramref name="word"/> in one undo step.</summary>
    public void ReplaceAll(string word, string replacement)
    {
        var doc = Editor.Document;
        var targets = _renderer.Issues.Where(i => i.Word == word).OrderByDescending(i => i.Start).ToList();
        doc.BeginUpdate();
        try
        {
            foreach (var i in targets)
            {
                if (i.End <= doc.TextLength && doc.GetText(i.Start, i.Length) == word)
                {
                    doc.Replace(i.Start, i.Length, replacement);
                }
            }
        }
        finally
        {
            doc.EndUpdate();
        }
    }

    /// <summary>Ignores a word for this session.</summary>
    public void IgnoreWord(string word)
    {
        if (ViewModel is not { } vm)
        {
            return;
        }

        vm.Services.Checker.Ignore(word);
        vm.Services.Incremental.Invalidate();
        _ = CheckNowAsync();
    }

    /// <summary>Adds a word to the personal dictionary and saves it.</summary>
    public void AddToDictionary(string word)
    {
        if (ViewModel is not { } vm)
        {
            return;
        }

        vm.Services.Checker.UserDictionary.Add(word);
        vm.Services.SaveDictionary();
        _ = CheckNowAsync();
    }

    /// <summary>The word (letters, apostrophes, inner hyphens) around <paramref name="offset"/>.</summary>
    public string WordAt(int offset)
    {
        var doc = Editor.Document;
        if (doc.TextLength == 0)
        {
            return string.Empty;
        }

        var line = doc.GetLineByOffset(Math.Clamp(offset, 0, doc.TextLength));
        string text = doc.GetText(line.Offset, line.Length);
        int rel = Math.Clamp(offset - line.Offset, 0, text.Length);
        foreach (var token in Tokenizer.Tokenize(text))
        {
            if (token.Start <= rel && rel <= token.End && token.Kind is TokenKind.Word or TokenKind.Abbreviation)
            {
                return text.Substring(token.Start, token.Length);
            }
        }

        return string.Empty;
    }

    // ─────────────────────────────── Izoh ───────────────────────────────

    private void OnCaretMoved()
    {
        if (ViewModel is { } vm)
        {
            var loc = Editor.Document.GetLocation(Math.Min(Editor.CaretOffset, Editor.Document.TextLength));
            vm.PositionText = _l.Format("status.position", loc.Line, loc.Column);
            if (vm.ShowIzoh)
            {
                _izohDebounce.Stop();
                _izohDebounce.Start();
            }
        }
    }

    private Task ExplainAtCaretAsync()
    {
        string word = Editor.SelectionLength is > 0 and < 64 ? Editor.SelectedText : WordAt(Editor.CaretOffset);
        return ViewModel is { } vm && word != vm.IzohWord ? vm.ExplainAsync(word) : Task.CompletedTask;
    }

    /// <summary>Opens the Izoh panel for <paramref name="word"/> (default: the word at the caret).</summary>
    public async Task ShowIzohAsync(string? word = null)
    {
        if (ViewModel is not { } vm)
        {
            return;
        }

        vm.ShowIzoh = true;
        word ??= Editor.SelectionLength is > 0 and < 64 ? Editor.SelectedText : WordAt(Editor.CaretOffset);
        await vm.ExplainAsync(word).ConfigureAwait(true);
    }

    // ───────────────────────── panels and settings ─────────────────────────

    private void UpdateSidePanel()
    {
        bool visible = ViewModel?.SidePanelVisible ?? false;
        BodyGrid.ColumnDefinitions[2].Width = visible ? new GridLength(Math.Max(240, BodyGrid.ColumnDefinitions[2].ActualWidth > 0 ? BodyGrid.ColumnDefinitions[2].ActualWidth : 300)) : new GridLength(0);
        bool both = ViewModel is { ShowErrorList: true, ShowIzoh: true };
        SidePanel.RowDefinitions[0].Height = ViewModel?.ShowErrorList == true ? GridLength.Star : new GridLength(0);
        SidePanel.RowDefinitions[2].Height = ViewModel?.ShowIzoh == true ? (both ? new GridLength(1.2, GridUnitType.Star) : GridLength.Star) : new GridLength(0);
        if (ViewModel is { } vm && vm.Services.Settings.ShowErrorList != vm.ShowErrorList)
        {
            vm.Services.UpdateSettings(vm.Services.Settings with { ShowErrorList = vm.ShowErrorList });
        }
    }

    /// <summary>Applies settings to the editor and the interface.</summary>
    public void ApplySettings(AppSettings s)
    {
        _l.SetLanguage(s.UiLanguage);
        Editor.FontFamily = new FontFamily($"{s.FontFamily}, Segoe UI, Arial, DejaVu Sans, Noto Sans");
        Editor.FontSize = Math.Clamp(s.FontSize, 8, 72);
        Editor.WordWrap = s.WordWrap;
        WordWrapItem.IsChecked = s.WordWrap;
        if (s.WindowWidth > 300 && s.WindowHeight > 200)
        {
            Width = s.WindowWidth;
            Height = s.WindowHeight;
        }

        if (s.WindowMaximized)
        {
            WindowState = WindowState.Maximized;
        }
    }

    private void SaveWindowState()
    {
        if (ViewModel is not { } vm)
        {
            return;
        }

        bool max = WindowState == WindowState.Maximized;
        vm.Services.UpdateSettings(vm.Services.Settings with
        {
            WindowMaximized = max,
            WindowWidth = max ? vm.Services.Settings.WindowWidth : Bounds.Width,
            WindowHeight = max ? vm.Services.Settings.WindowHeight : Bounds.Height,
            FontSize = Editor.FontSize,
        });
    }

    private void Zoom(int direction)
    {
        Editor.FontSize = Math.Clamp(Editor.FontSize + (direction * 2), 8, 72);
        if (ViewModel is { } vm)
        {
            vm.Services.UpdateSettings(vm.Services.Settings with { FontSize = Editor.FontSize });
        }
    }

    private void RebuildRecentMenu()
    {
        if (ViewModel is not { } vm)
        {
            return;
        }

        var recent = vm.Services.Settings.RecentFiles.Where(File.Exists).ToList();
        RecentMenu.Items.Clear();
        foreach (string path in recent)
        {
            string p = path;
            RecentMenu.Items.Add(Item(p, () => _ = OpenAsync(p)));
        }

        RecentMenu.IsEnabled = recent.Count > 0;
    }

    // ───────────────────────────── editing ─────────────────────────────

    private void OnTextAreaKeyDown(object? sender, KeyEventArgs e)
    {
        bool paste = (e.Key == Key.V && e.KeyModifiers == KeyModifiers.Control) || (e.Key == Key.Insert && e.KeyModifiers == KeyModifiers.Shift);
        if (paste)
        {
            e.Handled = true;
            _ = PasteSanitizedAsync();
        }
    }

    /// <summary>Pastes the clipboard text cleaned of HTML, NBSP, zero-width and control characters (F-12).</summary>
    public async Task PasteSanitizedAsync()
    {
        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        string? text = clipboard is null ? null : await clipboard.TryGetTextAsync().ConfigureAwait(true);
        if (!string.IsNullOrEmpty(text))
        {
            InsertSanitized(text);
        }
    }

    /// <summary>Inserts <paramref name="raw"/> at the selection after sanitising it (tests call this directly).</summary>
    public void InsertSanitized(string raw)
    {
        string clean = TextSanitizer.Sanitize(raw).Replace("\r\n", "\n", StringComparison.Ordinal);
        Editor.Document.Replace(Editor.SelectionStart, Editor.SelectionLength, clean);
        Editor.CaretOffset = Math.Min(Editor.Document.TextLength, Editor.SelectionStart + clean.Length);
    }

    private void OpenSearch(bool replace)
    {
        var panel = Editor.SearchPanel;
        panel.IsReplaceMode = replace;
        panel.Open();
        if (Editor.SelectionLength is > 0 and < 100)
        {
            panel.SearchPattern = Editor.SelectedText;
        }
    }

    /// <summary>Converts the selection, or the whole text, to <paramref name="to"/> in one undo step (F-06).</summary>
    public void Transliterate(Script to)
    {
        if (ViewModel is not { } vm)
        {
            return;
        }

        var s = vm.Services.Settings;
        var options = new TransliterationOptions
        {
            SkipForeignWords = s.SkipForeignWords,
            SourceLatin = s.ToCheckerOptions().LatinOrthography,
        };
        int start = Editor.SelectionLength > 0 ? Editor.SelectionStart : 0;
        int length = Editor.SelectionLength > 0 ? Editor.SelectionLength : Editor.Document.TextLength;
        string source = Editor.Document.GetText(start, length);
        string converted = vm.Services.Transliterator.Convert(source, to, options);
        if (converted != source)
        {
            int caret = Editor.CaretOffset;
            Editor.Document.Replace(start, length, converted);
            Editor.CaretOffset = Math.Min(caret, Editor.Document.TextLength);
        }

        vm.Status = _l.Format("status.converted", _l[to switch { Script.Cyrillic => "script.cyr", Script.Latin26 => "script.lat26", _ => "script.lat95" }]);
    }

    /// <summary>Applies a clean-up (F-10, F-15, F-16) as one undo step; returns the number of edits.</summary>
    public int ApplyCleanup(Func<string, IReadOnlyList<TextEdit>> cleanup)
    {
        var doc = Editor.Document;
        var edits = cleanup(doc.Text);
        doc.BeginUpdate();
        try
        {
            foreach (var e in edits.OrderByDescending(e => e.Start))
            {
                doc.Replace(e.Start, e.Length, e.Replacement);
            }
        }
        finally
        {
            doc.EndUpdate();
        }

        if (ViewModel is { } vm)
        {
            vm.Status = _l.Format("status.fixes", edits.Count);
        }

        return edits.Count;
    }

    // ───────────────────────────── files ─────────────────────────────

    private async Task NewDocumentAsync()
    {
        if (await ConfirmDiscardAsync().ConfigureAwait(true))
        {
            SetText(string.Empty);
            _loaded = null;
            if (ViewModel is { } vm)
            {
                vm.FilePath = null;
                vm.IsModified = false;
            }
        }
    }

    /// <summary>Opens a file (a dialog when <paramref name="path"/> is null).</summary>
    public async Task OpenAsync(string? path = null)
    {
        if (ViewModel is not { } vm || !await ConfirmDiscardAsync().ConfigureAwait(true))
        {
            return;
        }

        if (path is null)
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                AllowMultiple = false,
                FileTypeFilter =
                [
                    new FilePickerFileType(_l["filter.documents"]) { Patterns = ["*.txt", "*.docx", "*.rtf"] },
                    new FilePickerFileType(_l["filter.txt"]) { Patterns = ["*.txt"] },
                    new FilePickerFileType(_l["filter.docx"]) { Patterns = ["*.docx"] },
                    new FilePickerFileType(_l["filter.rtf"]) { Patterns = ["*.rtf"] },
                ],
            }).ConfigureAwait(true);
            path = files.Count > 0 ? files[0].TryGetLocalPath() : null;
            if (path is null)
            {
                return;
            }
        }

        try
        {
            string file = path;
            var doc = await Task.Run(() => DocumentFile.Open(file)).ConfigureAwait(true);
            _loaded = doc;
            SetText(doc.Text);
            vm.FilePath = path;
            vm.IsModified = false;
            vm.Services.UpdateSettings(vm.Services.Settings.WithRecent(path));
            RebuildRecentMenu();
            await CheckNowAsync().ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or System.Xml.XmlException)
        {
            await Dialogs.ShowMessageAsync(this, _l["dlg.error.title"], _l.Format("dlg.openFailed", ex.Message)).ConfigureAwait(true);
        }
    }

    /// <summary>Saves (to a new name when <paramref name="saveAs"/> or the document has none); false if cancelled.</summary>
    public async Task<bool> SaveAsync(bool saveAs, string? path = null)
    {
        if (ViewModel is not { } vm)
        {
            return false;
        }

        path ??= saveAs || vm.FilePath is null || DocumentFile.FormatOf(vm.FilePath) == DocumentFormat.Rtf ? null : vm.FilePath;
        if (path is null)
        {
            string suggested = Path.GetFileNameWithoutExtension(vm.FilePath ?? _l["app.untitled"]);
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                SuggestedFileName = suggested,
                DefaultExtension = vm.FilePath is { } fp && DocumentFile.FormatOf(fp) == DocumentFormat.Docx ? "docx" : "txt",
                ShowOverwritePrompt = true,
                FileTypeChoices =
                [
                    new FilePickerFileType(_l["filter.txt"]) { Patterns = ["*.txt"] },
                    new FilePickerFileType(_l["filter.docx"]) { Patterns = ["*.docx"] },
                ],
            }).ConfigureAwait(true);
            path = file?.TryGetLocalPath();
            if (path is null)
            {
                return false;
            }
        }

        try
        {
            var s = vm.Services.Settings;
            var options = SaveOptions.Default with
            {
                NewLine = _loaded is { Format: DocumentFormat.Text, NewLine: "\n" } ? "\n" : "\r\n",
                Utf8Bom = _loaded is not { Format: DocumentFormat.Text, Encoding: "utf-8", HadBom: false },
                FontFamily = s.FontFamily,
            };
            string text = Text;
            string target = path;
            await Task.Run(() => DocumentFile.Save(target, text, options)).ConfigureAwait(true);
            vm.FilePath = path;
            vm.IsModified = false;
            vm.Status = _l.Format("status.saved", Path.GetFileName(path));
            vm.Services.UpdateSettings(vm.Services.Settings.WithRecent(path));
            RebuildRecentMenu();
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            await Dialogs.ShowMessageAsync(this, _l["dlg.error.title"], _l.Format("dlg.saveFailed", ex.Message)).ConfigureAwait(true);
            return false;
        }
    }

    private async Task<bool> ConfirmDiscardAsync()
    {
        if (ViewModel is not { IsModified: true } vm)
        {
            return true;
        }

        var answer = await Dialogs.AskSaveAsync(this, vm.DocumentName).ConfigureAwait(true);
        return answer switch
        {
            SaveAnswer.Save => await SaveAsync(false).ConfigureAwait(true),
            SaveAnswer.DontSave => true,
            _ => false,
        };
    }

    private async Task ConfirmCloseAsync()
    {
        if (await ConfirmDiscardAsync().ConfigureAwait(true))
        {
            _closeConfirmed = true;
            Close();
        }
    }

    private async Task PrintAsync()
    {
        if (ViewModel is { } vm)
        {
            await Dialogs.ShowPrintAsync(this, Text, vm.DocumentName, vm.Services.Settings).ConfigureAwait(true);
        }
    }

    // ───────────────────────────── menu handlers ─────────────────────────────

    private void AddKey(Key key, KeyModifiers modifiers, Action action) =>
        KeyBindings.Add(new KeyBinding { Gesture = new KeyGesture(key, modifiers), Command = new RelayCommand(action) });

    private void OnNew(object? sender, RoutedEventArgs e) => _ = NewDocumentAsync();

    private void OnOpen(object? sender, RoutedEventArgs e) => _ = OpenAsync();

    private void OnSave(object? sender, RoutedEventArgs e) => _ = SaveAsync(false);

    private void OnSaveAs(object? sender, RoutedEventArgs e) => _ = SaveAsync(true);

    private void OnPrint(object? sender, RoutedEventArgs e) => _ = PrintAsync();

    private void OnExit(object? sender, RoutedEventArgs e) => Close();

    private void OnUndo(object? sender, RoutedEventArgs e) => Editor.Undo();

    private void OnRedo(object? sender, RoutedEventArgs e) => Editor.Redo();

    private void OnCut(object? sender, RoutedEventArgs e) => Editor.Cut();

    private void OnCopy(object? sender, RoutedEventArgs e) => Editor.Copy();

    private void OnPaste(object? sender, RoutedEventArgs e) => _ = PasteSanitizedAsync();

    private void OnSelectAll(object? sender, RoutedEventArgs e) => Editor.SelectAll();

    private void OnFind(object? sender, RoutedEventArgs e) => OpenSearch(false);

    private void OnReplace(object? sender, RoutedEventArgs e) => OpenSearch(true);

    private void OnCheckNow(object? sender, RoutedEventArgs e) => _ = CheckNowAsync();

    private void OnNextError(object? sender, RoutedEventArgs e) => GoToNextError();

    private void OnIzoh(object? sender, RoutedEventArgs e) => _ = ShowIzohAsync();

    private void OnToCyrillic(object? sender, RoutedEventArgs e) => Transliterate(Script.Cyrillic);

    private void OnToLatin95(object? sender, RoutedEventArgs e) => Transliterate(Script.Latin95);

    private void OnToLatin26(object? sender, RoutedEventArgs e) => Transliterate(Script.Latin26);

    private void OnRemoveSpaces(object? sender, RoutedEventArgs e) => ApplyCleanup(Cleanup.RemoveExtraSpaces);

    private void OnNormalizeApostrophes(object? sender, RoutedEventArgs e) => ApplyCleanup(Cleanup.NormalizeApostrophes);

    private void OnFixHomoglyphs(object? sender, RoutedEventArgs e) => ApplyCleanup(Cleanup.FixHomoglyphs);

    private void OnZoomIn(object? sender, RoutedEventArgs e) => Zoom(+1);

    private void OnZoomOut(object? sender, RoutedEventArgs e) => Zoom(-1);

    private void OnCloseErrorList(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            vm.ShowErrorList = false;
        }
    }

    private void OnCloseIzoh(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            vm.ShowIzoh = false;
        }
    }

    private void OnToggleWordWrap(object? sender, RoutedEventArgs e)
    {
        Editor.WordWrap = !Editor.WordWrap;
        WordWrapItem.IsChecked = Editor.WordWrap;
        if (ViewModel is { } vm)
        {
            vm.Services.UpdateSettings(vm.Services.Settings with { WordWrap = Editor.WordWrap });
        }
    }

    private async void OnDictionary(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            await Dialogs.ShowDictionaryAsync(this, vm.Services).ConfigureAwait(true);
            vm.Services.Incremental.Invalidate();
            await CheckNowAsync().ConfigureAwait(true);
        }
    }

    private async void OnExceptions(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            await Dialogs.ShowExceptionsAsync(this, vm.Services).ConfigureAwait(true);
        }
    }

    private async void OnSettings(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm && await Dialogs.ShowSettingsAsync(this, vm.Services).ConfigureAwait(true) is { } settings)
        {
            vm.Services.UpdateSettings(settings);
            ApplySettings(settings);
            await CheckNowAsync().ConfigureAwait(true);
        }
    }

    private async void OnAbout(object? sender, RoutedEventArgs e) => await Dialogs.ShowAboutAsync(this).ConfigureAwait(true);
}
