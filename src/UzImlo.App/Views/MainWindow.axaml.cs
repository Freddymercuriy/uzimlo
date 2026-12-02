using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Controls.Primitives;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Platform;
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
    private readonly SearchPanelLocalizer _searchLocalizer = new();
    private readonly DispatcherTimer _debounce;
    private readonly DispatcherTimer _izohDebounce;
    private readonly Localizer _l = Localizer.Instance;
    private CancellationTokenSource? _pending;
    private LoadedDocument? _loaded;
    private int _version;
    private readonly DispatcherTimer _noticeTimer;
    private bool _closeConfirmed;
    private bool _settingText;
    private bool _jumpedBySelection;
    private bool _focusingList;
    private double _baseFontSize = 16;
    private double _sideWidth = DefaultSideWidth;
    private int _zoom = 100;

    private const double DefaultSideWidth = 320;
    private const double MinSideWidth = 220;
    private const double MaxSideWidth = 640;
    private const double MinPageMargin = 28;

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

        _noticeTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _noticeTimer.Tick += (_, _) =>
        {
            _noticeTimer.Stop();
            if (ViewModel is { } vm)
            {
                vm.Notice = string.Empty;
            }
        };

        Icon = LoadIcon();
        Editor.Options.EnableHyperlinks = false;
        Editor.Options.EnableEmailHyperlinks = false;
        Editor.Options.HighlightCurrentLine = false;
        Editor.TextArea.TextView.BackgroundRenderers.Add(_renderer);
        Editor.Document.Changed += OnDocumentChanged;
        Editor.TextChanged += (_, _) =>
        {
            _version++;
            if (ViewModel is { } vm)
            {
                vm.IsDocumentEmpty = Editor.Document.TextLength == 0;
                if (!_settingText)
                {
                    vm.IsModified = true;
                }
            }

            _debounce.Stop();
            _debounce.Start();
        };
        Editor.TextArea.Caret.PositionChanged += (_, _) => OnCaretMoved();
        Editor.TextArea.AddHandler(KeyDownEvent, OnTextAreaKeyDown, RoutingStrategies.Tunnel);
        Editor.ContextRequested += OnEditorContextRequested;
        Editor.AddHandler(PointerWheelChangedEvent, OnEditorWheel, RoutingStrategies.Tunnel);
        Editor.SizeChanged += (_, _) => UpdateEditorMargins();
        Editor.Document.UndoStack.PropertyChanged += (_, _) => UpdateUndoButtons();
        ErrorList.SelectionChanged += OnErrorListSelection;
        ErrorList.Tapped += OnErrorListTapped;
        ErrorList.AddHandler(KeyDownEvent, OnErrorListKeyDown, RoutingStrategies.Tunnel);
        ErrorList.ContextRequested += OnErrorListContextRequested;
        SizeChanged += (_, _) => UpdateResponsiveLayout();
        ActualThemeVariantChanged += (_, _) => ApplyThemeColors();
        ApplyThemeColors();
        UpdateUndoButtons();
        InitializeBackdrop();
        _l.LanguageChanged += (_, _) =>
        {
            RebuildRecentMenu();
            OnCaretMoved();
            UpdateSidePanel();
            _searchLocalizer.Apply(Editor.SearchPanel);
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
        AddKey(Key.D0, KeyModifiers.Control, () => SetZoom(100));
        AddKey(Key.NumPad0, KeyModifiers.Control, () => SetZoom(100));
        AddKey(Key.OemPeriod, KeyModifiers.Control, OpenSuggestionsAtCaret);
        AddKey(Key.F6, KeyModifiers.None, FocusNextPane);
    }

    /// <summary>The view model.</summary>
    public MainViewModel? ViewModel => DataContext as MainViewModel;

    /// <summary>Number of underlined issues currently shown (tests).</summary>
    public int UnderlinedCount => _renderer.Count;

    /// <summary>The issues currently underlined (tests).</summary>
    public IReadOnlyList<Issue> UnderlinedIssues => _renderer.Issues;

    /// <summary>Number of find-panel texts translated last time (tests).</summary>
    public int SearchTextsTranslated => _searchLocalizer.Translated;

    /// <summary>Editor zoom in percent (tests).</summary>
    public int ZoomPercent => _zoom;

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
                if (args.PropertyName is nameof(MainViewModel.ShowErrorList) or nameof(MainViewModel.ShowIzoh)
                    or nameof(MainViewModel.ErrorListCollapsed) or nameof(MainViewModel.IzohCollapsed))
                {
                    UpdateSidePanel();
                    if (args.PropertyName == nameof(MainViewModel.ShowIzoh) && vm.ShowIzoh)
                    {
                        _ = ExplainAtCaretAsync();
                    }
                }
            };
            vm.IsDocumentEmpty = Editor.Document.TextLength == 0;
            UpdateSidePanel();
            RebuildRecentMenu();
            UpdateResponsiveLayout();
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

    // Error list (F-04). Mouse: every click on a word shows its next occurrence and moves to the
    // editor. Keyboard: Up/Down show the occurrence and stay in the list, Space shows the next one,
    // Enter moves to the editor, Esc returns without moving, the menu key offers the suggestions.
    private void OnErrorListSelection(object? sender, SelectionChangedEventArgs e)
    {
        if (ErrorList.SelectedItem is not ErrorItem item)
        {
            return;
        }

        bool keyboard = _focusingList || ErrorList.IsKeyboardFocusWithin;
        JumpToWord(item.Word, focusEditor: !keyboard);
        if (keyboard)
        {
            _jumpedBySelection = true;
        }
        else
        {
            ErrorList.SelectedItem = null; // a second click jumps to the next occurrence
        }
    }

    private void OnErrorListTapped(object? sender, TappedEventArgs e)
    {
        if (_jumpedBySelection)
        {
            _jumpedBySelection = false;
        }
        else if (ErrorList.SelectedItem is ErrorItem item)
        {
            JumpToWord(item.Word, focusEditor: false);
        }

        Editor.TextArea.Focus();
    }

    private void OnErrorListKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Enter:
                if (!_jumpedBySelection && ErrorList.SelectedItem is ErrorItem current)
                {
                    JumpToWord(current.Word, focusEditor: false);
                }

                _jumpedBySelection = false;
                Editor.TextArea.Focus();
                e.Handled = true;
                break;
            case Key.Space when ErrorList.SelectedItem is ErrorItem item:
                JumpToWord(item.Word, focusEditor: false);
                _jumpedBySelection = true;
                e.Handled = true;
                break;
            case Key.Escape:
                Editor.TextArea.Focus();
                e.Handled = true;
                break;
        }
    }

    private void OnErrorListContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        var item = (e.Source as Control)?.DataContext as ErrorItem ?? ErrorList.SelectedItem as ErrorItem;
        if (item is null || ViewModel is not { } vm)
        {
            return;
        }

        // Prefer the occurrence that is selected in the editor, otherwise the first one.
        var issue = _renderer.IssueAt(Editor.SelectionStart) is { } selected && selected.Word == item.Word
            ? selected
            : vm.NextIssue(0, item.Word);
        if (issue is { } target)
        {
            e.Handled = true;
            Control anchor = ErrorList.ContainerFromItem(item) ?? ErrorList;
            var menu = BuildContextMenu(target.Start, clipboard: false);
            if (!e.TryGetPosition(anchor, out _))
            {
                menu.Placement = PlacementMode.Bottom;
                menu.Opened += (_, _) => SelectFirst(menu);
            }

            menu.Open(anchor);
        }
    }

    private bool JumpToWord(string word, bool focusEditor)
    {
        if (ViewModel?.NextIssue(Editor.SelectionStart + Editor.SelectionLength, word) is not { } issue)
        {
            return false;
        }

        SelectRange(issue.Start, issue.Length, focusEditor);
        return true;
    }

    /// <summary>Moves keyboard focus to the error list and selects its first word if none is selected.</summary>
    public void FocusErrorList()
    {
        if (ViewModel is not { } vm)
        {
            return;
        }

        vm.ShowErrorList = true;
        vm.ErrorListCollapsed = false;
        if (vm.ErrorItems.Count == 0)
        {
            return;
        }

        _focusingList = true;
        try
        {
            if (ErrorList.SelectedIndex < 0)
            {
                ErrorList.SelectedIndex = 0;
            }

            ErrorList.UpdateLayout(); // the rows exist only after a layout pass
            (ErrorList.ContainerFromIndex(ErrorList.SelectedIndex) ?? ErrorList).Focus(NavigationMethod.Tab);
        }
        finally
        {
            _focusingList = false;
        }
    }

    /// <summary>F6: editor → error list → Izoh → editor (panels that are open and not collapsed).</summary>
    public void FocusNextPane()
    {
        var vm = ViewModel;
        bool inErrors = ErrorPanel.IsKeyboardFocusWithin;
        bool inIzoh = IzohPanel.IsKeyboardFocusWithin;
        bool errors = vm is { ShowErrorList: true, ErrorListCollapsed: false, HasErrors: true };
        bool izoh = vm is { ShowIzoh: true, IzohCollapsed: false };
        if (!inErrors && !inIzoh && errors)
        {
            FocusErrorList();
        }
        else if (!inIzoh && izoh)
        {
            IzohScroll.Focus(NavigationMethod.Tab);
        }
        else
        {
            Editor.TextArea.Focus();
        }
    }

    /// <summary>Selects a range and scrolls it into view (error list, next error, tests).</summary>
    public void SelectRange(int start, int length, bool focusEditor = true)
    {
        if (start < 0 || start + length > Editor.Document.TextLength)
        {
            return;
        }

        Editor.Select(start, length);
        var loc = Editor.Document.GetLocation(start);
        Editor.ScrollTo(loc.Line, loc.Column);
        if (focusEditor)
        {
            Editor.TextArea.Focus();
        }
    }

    // ─────────────────────────── context menu ───────────────────────────

    private void OnEditorContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        e.Handled = true;
        if (!e.TryGetPosition(Editor, out var point))
        {
            OpenSuggestionsAtCaret(); // Shift+F10 or the menu key
            return;
        }

        int offset = Editor.GetPositionFromPoint(point) is { } pos ? Editor.Document.GetOffset(pos.Location) : Editor.CaretOffset;
        BuildContextMenu(offset).Open(Editor);
    }

    /// <summary>
    /// Opens the suggestions menu under the word at the caret with its first item selected
    /// (Ctrl+., Shift+F10, menu key), so a correction needs only Enter.
    /// </summary>
    public void OpenSuggestionsAtCaret()
    {
        var menu = BuildContextMenu(Editor.CaretOffset);
        var view = Editor.TextArea.TextView;
        var caret = Editor.TextArea.Caret.CalculateCaretRectangle();
        var origin = view.TranslatePoint(new Point(caret.X - view.ScrollOffset.X, caret.Y - view.ScrollOffset.Y), Editor) ?? default;
        menu.Placement = PlacementMode.AnchorAndGravity;
        menu.PlacementRect = new Rect(origin, new Size(Math.Max(1, caret.Width), Math.Max(1, caret.Height)));
        menu.PlacementAnchor = Avalonia.Controls.Primitives.PopupPositioning.PopupAnchor.BottomLeft;
        menu.PlacementGravity = Avalonia.Controls.Primitives.PopupPositioning.PopupGravity.BottomRight;
        menu.Opened += (_, _) => SelectFirst(menu);
        LastContextMenu = menu;
        menu.Open(Editor);
    }

    /// <summary>The menu opened last by <see cref="OpenSuggestionsAtCaret"/> (tests).</summary>
    public ContextMenu? LastContextMenu { get; private set; }

    private static void SelectFirst(ContextMenu menu)
    {
        if (menu.Items.OfType<MenuItem>().FirstOrDefault(i => i.IsEffectivelyEnabled) is { } first)
        {
            first.IsSelected = true;
            first.Focus(NavigationMethod.Directional);
        }
    }

    /// <summary>
    /// Builds the context menu for <paramref name="offset"/> (F-03); public for tests. Without
    /// <paramref name="clipboard"/> the cut/copy/paste items are left out (error list).
    /// </summary>
    public ContextMenu BuildContextMenu(int offset, bool clipboard = true)
    {
        var menu = new ContextMenu { MinWidth = 220 };
        var vm = ViewModel;
        if (vm is not null && _renderer.IssueAt(offset) is { } issue)
        {
            var suggestions = vm.Suggest(issue);
            if (issue.Kind != IssueKind.Spelling && issue.Fix is { } fix)
            {
                menu.Items.Add(Item(_l.Format("ctx.fix", fix), () => ReplaceIssue(issue, fix), bold: true, icon: "Icon.Check"));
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

                var all = new MenuItem { Header = _l.Format("ctx.replaceAll", string.Empty).TrimEnd(' ', ':'), Icon = IconOf("Icon.ReplaceAll") };
                foreach (string s in suggestions)
                {
                    all.Items.Add(Item(s, () => ReplaceAll(issue.Word, s)));
                }

                menu.Items.Add(all);
            }

            menu.Items.Add(new Separator());
            menu.Items.Add(Item(_l["ctx.ignore"], () => IgnoreWord(issue.Word), icon: "Icon.Ignore"));
            if (issue.Kind == IssueKind.Spelling)
            {
                menu.Items.Add(Item(_l["ctx.addToDictionary"], () => AddToDictionary(issue.Word), icon: "Icon.Dictionary"));
            }

            menu.Items.Add(new Separator());
        }

        if (WordAt(offset) is { Length: > 0 } word)
        {
            menu.Items.Add(Item(_l["ctx.izoh"], () => _ = ShowIzohAsync(word), icon: "Icon.Izoh", gesture: new KeyGesture(Key.I, KeyModifiers.Control)));
            if (clipboard)
            {
                menu.Items.Add(new Separator());
            }
        }

        if (clipboard)
        {
            menu.Items.Add(Item(_l["menu.edit.cut"], () => Editor.Cut(), icon: "Icon.Cut", gesture: new KeyGesture(Key.X, KeyModifiers.Control)));
            menu.Items.Add(Item(_l["menu.edit.copy"], () => Editor.Copy(), icon: "Icon.Copy", gesture: new KeyGesture(Key.C, KeyModifiers.Control)));
            menu.Items.Add(Item(_l["menu.edit.paste"], () => _ = PasteSanitizedAsync(), icon: "Icon.Paste", gesture: new KeyGesture(Key.V, KeyModifiers.Control)));
        }
        else if (menu.Items.Count > 0 && menu.Items[^1] is Separator)
        {
            menu.Items.RemoveAt(menu.Items.Count - 1);
        }

        return menu;
    }

    private static MenuItem Item(string header, Action action, bool bold = false, string? icon = null, KeyGesture? gesture = null)
    {
        var item = new MenuItem { Header = header, Command = new RelayCommand(action), InputGesture = gesture };
        if (bold)
        {
            item.FontWeight = FontWeight.SemiBold;
        }

        if (icon is not null)
        {
            item.Icon = IconOf(icon);
        }

        return item;
    }

    private static Controls.Icon? IconOf(string key) =>
        Application.Current is { } app && app.TryFindResource(key, out object? data) && data is Geometry geometry
            ? new Controls.Icon { Data = geometry }
            : null;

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
        var vm = ViewModel;
        bool visible = vm?.SidePanelVisible ?? false;
        var column = BodyGrid.ColumnDefinitions[2];
        if (visible)
        {
            if (column.Width.Value <= 0)
            {
                column.Width = new GridLength(Math.Clamp(_sideWidth, MinSideWidth, MaxSideWidth));
                UpdateResponsiveLayout();
            }
        }
        else
        {
            if (column.ActualWidth >= MinSideWidth)
            {
                _sideWidth = column.ActualWidth;
            }

            column.MinWidth = 0;
            column.Width = new GridLength(0);
        }

        bool errors = vm?.ShowErrorList == true;
        bool izoh = vm?.ShowIzoh == true;
        bool errorsOpen = errors && !vm!.ErrorListCollapsed;
        bool izohOpen = izoh && !vm!.IzohCollapsed;
        SidePanel.RowDefinitions[0].Height = !errors ? new GridLength(0) : errorsOpen ? GridLength.Star : GridLength.Auto;
        SidePanel.RowDefinitions[2].Height = !izoh ? new GridLength(0)
            : !izohOpen ? GridLength.Auto
            : errorsOpen ? new GridLength(1.2, GridUnitType.Star) : GridLength.Star;
        PanelSplitter.IsVisible = errors && izoh;
        PanelSplitter.IsEnabled = errorsOpen && izohOpen;
        string collapse = _l["panel.collapse"], expand = _l["panel.expand"];
        SetTip(ErrorCollapseButton, vm?.ErrorListCollapsed == true ? expand : collapse);
        SetTip(IzohCollapseButton, vm?.IzohCollapsed == true ? expand : collapse);
        if (vm is not null)
        {
            var s = vm.Services.Settings;
            var updated = s with
            {
                ShowErrorList = vm.ShowErrorList,
                ShowIzoh = vm.ShowIzoh,
                ErrorListCollapsed = vm.ErrorListCollapsed,
                IzohCollapsed = vm.IzohCollapsed,
            };
            if (updated != s)
            {
                vm.Services.UpdateSettings(updated);
            }
        }
    }

    private static void SetTip(Control control, string text)
    {
        ToolTip.SetTip(control, text);
        Avalonia.Automation.AutomationProperties.SetName(control, text);
    }

    /// <summary>Applies settings to the editor and the interface.</summary>
    public void ApplySettings(AppSettings s)
    {
        _l.SetLanguage(s.UiLanguage);
        App.ApplyTheme(s.Theme);
        Editor.FontFamily = new FontFamily($"{s.FontFamily}, Segoe UI, Arial, DejaVu Sans, Noto Sans");
        _baseFontSize = Math.Clamp(s.FontSize, 8, 72);
        Editor.WordWrap = s.WordWrap;
        WordWrapItem.IsChecked = s.WordWrap;
        SetZoom(s.ZoomPercent, save: false);
        if (s.SidePanelWidth >= MinSideWidth)
        {
            _sideWidth = Math.Min(s.SidePanelWidth, MaxSideWidth);
            if (BodyGrid.ColumnDefinitions[2].Width.Value > 0)
            {
                BodyGrid.ColumnDefinitions[2].Width = new GridLength(_sideWidth);
            }
        }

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
        double side = BodyGrid.ColumnDefinitions[2].ActualWidth;
        vm.Services.UpdateSettings(vm.Services.Settings with
        {
            WindowMaximized = max,
            WindowWidth = max ? vm.Services.Settings.WindowWidth : Bounds.Width,
            WindowHeight = max ? vm.Services.Settings.WindowHeight : Bounds.Height,
            SidePanelWidth = side >= MinSideWidth ? side : _sideWidth,
        });
    }

    // ───────────────────────── zoom, layout and theme ─────────────────────────

    /// <summary>Sets the editor zoom (50–300 %, steps of 10); the font size setting is not changed.</summary>
    public void SetZoom(int percent, bool save = true)
    {
        _zoom = Math.Clamp((int)Math.Round(percent / 10.0) * 10, 50, 300);
        Editor.FontSize = _baseFontSize * _zoom / 100.0;
        UpdateEditorMargins();
        if (ViewModel is { } vm)
        {
            vm.ZoomText = $"{_zoom} %";
            if (save && vm.Services.Settings.ZoomPercent != _zoom)
            {
                vm.Services.UpdateSettings(vm.Services.Settings with { ZoomPercent = _zoom });
            }
        }
    }

    private void Zoom(int direction) => SetZoom(_zoom + (direction * 10));

    private void OnEditorWheel(object? sender, PointerWheelEventArgs e)
    {
        if (e.KeyModifiers == KeyModifiers.Control && e.Delta.Y != 0)
        {
            Zoom(e.Delta.Y > 0 ? +1 : -1);
            e.Handled = true;
        }
    }

    // The text column is capped at about 44 em and centred so that lines stay readable in a wide
    // window; the scroll bar stays at the window edge because only the padding changes.
    private void UpdateEditorMargins()
    {
        double width = Editor.Bounds.Width;
        if (width <= 0)
        {
            return;
        }

        double side = Editor.WordWrap ? Math.Max(MinPageMargin, Math.Floor((width - (Editor.FontSize * 44)) / 2)) : MinPageMargin;
        var padding = new Thickness(side, 20, side, 20);
        if (Editor.Padding != padding)
        {
            Editor.Padding = padding;
            EmptyHint.Margin = new Thickness(side + 2, 20, side, 0);
        }
    }

    // Narrow windows: the script switch becomes a drop-down, Print and the labels hide, the status
    // bar keeps the error badge, the script and the zoom.
    private void UpdateResponsiveLayout()
    {
        double width = Bounds.Width > 0 ? Bounds.Width : Width;
        bool compact = width < 800;
        bool labels = width >= 1040;
        ScriptSwitch.IsVisible = !compact;
        ScriptDropDown.IsVisible = compact;
        PrintButton.IsVisible = !compact;
        CheckLabel.IsVisible = labels;
        IzohLabel.IsVisible = labels;
        PositionTextBlock.IsVisible = width >= 760;
        WordsText.IsVisible = width >= 640;

        // The side panel never takes more than the window can spare for the text.
        var column = BodyGrid.ColumnDefinitions[2];
        if (column.Width.Value > 0)
        {
            column.MaxWidth = Math.Clamp(width - 300, 200, MaxSideWidth);
            column.MinWidth = Math.Min(MinSideWidth, column.MaxWidth);
        }
    }

    private void ApplyThemeColors()
    {
        _renderer.SetColors(ThemeBrush("Uz.MarkSpellingBrush"), ThemeBrush("Uz.MarkHomoglyphBrush"), ThemeBrush("Uz.MarkNoticeBrush"));
        Editor.TextArea.SelectionBrush = ThemeBrush("Uz.SelectionBrush");
        Editor.TextArea.SelectionForeground = null;
        Editor.TextArea.SelectionCornerRadius = 2;
        Editor.TextArea.TextView.InvalidateLayer(KnownLayer.Selection);
    }

    private IBrush? ThemeBrush(string key) =>
        this.TryFindResource(key, ActualThemeVariant, out object? value) ? value as IBrush : null;

    // Windows 11: Mica behind the menu, command bar and status bar. Anywhere Mica is not available
    // (Windows 10, remote sessions, other systems) the chrome keeps its solid colour.
    private void InitializeBackdrop()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        TransparencyLevelHint = [WindowTransparencyLevel.Mica, WindowTransparencyLevel.None];
        PropertyChanged += (_, e) =>
        {
            if (e.Property == ActualTransparencyLevelProperty)
            {
                UpdateBackdrop();
            }
        };
        UpdateBackdrop();
    }

    private void UpdateBackdrop()
    {
        if (ActualTransparencyLevel == WindowTransparencyLevel.Mica)
        {
            Background = Brushes.Transparent;
        }
        else
        {
            this[!BackgroundProperty] = new DynamicResourceExtension("Uz.ChromeBrush");
        }
    }

    private static WindowIcon LoadIcon()
    {
        // Windows picks the right size from the .ico (title bar 16–24 px, taskbar 24–48 px).
        string name = OperatingSystem.IsWindows() ? "uzimlo.ico" : "uzimlo.png";
        using var stream = AssetLoader.Open(new Uri($"avares://UzImlo/Assets/{name}"));
        return new WindowIcon(stream);
    }

    private void UpdateUndoButtons()
    {
        UndoButton.IsEnabled = Editor.CanUndo;
        RedoButton.IsEnabled = Editor.CanRedo;
    }

    /// <summary>Shows a short message in the status bar for a few seconds.</summary>
    public void Notify(string message)
    {
        if (ViewModel is { } vm)
        {
            vm.Notice = message;
            _noticeTimer.Stop();
            _noticeTimer.Start();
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

    /// <summary>Opens the find panel (or find and replace), translated into the interface language.</summary>
    public void OpenSearch(bool replace)
    {
        var panel = Editor.SearchPanel;
        panel.IsReplaceMode = replace;
        panel.Open();
        Dispatcher.UIThread.Post(() => _searchLocalizer.Apply(panel), DispatcherPriority.Loaded);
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

        Notify(_l.Format("status.converted", _l[to switch { Script.Cyrillic => "script.cyr", Script.Latin26 => "script.lat26", _ => "script.lat95" }]));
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

        Notify(_l.Format("status.fixes", edits.Count));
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
            Notify(_l.Format("status.saved", Path.GetFileName(path)));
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

    private void OnZoomReset(object? sender, RoutedEventArgs e) => SetZoom(100);

    private void OnNextPane(object? sender, RoutedEventArgs e) => FocusNextPane();

    private void OnSuggest(object? sender, RoutedEventArgs e) => OpenSuggestionsAtCaret();

    private void OnStatusErrors(object? sender, RoutedEventArgs e) => FocusErrorList();

    private void OnCollapseErrorList(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            vm.ErrorListCollapsed = !vm.ErrorListCollapsed;
        }
    }

    private void OnCollapseIzoh(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            vm.IzohCollapsed = !vm.IzohCollapsed;
        }
    }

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
        UpdateEditorMargins();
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
