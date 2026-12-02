using System.Collections.ObjectModel;
using System.Reflection;
using System.Text;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using UzImlo.App.Controls;
using UzImlo.App.Localization;
using UzImlo.App.Printing;
using UzImlo.App.Services;
using UzImlo.Core.Orthography;

namespace UzImlo.App.Views;

/// <summary>Answer to "save changes?".</summary>
public enum SaveAnswer
{
    /// <summary>Cancel the operation.</summary>
    Cancel,

    /// <summary>Save first.</summary>
    Save,

    /// <summary>Discard the changes.</summary>
    DontSave,
}

/// <summary>
/// Dialog windows built in code (localised through <see cref="Localizer"/>). All of them share one
/// frame (docs/UI_DESIGN.md §4): heading and body on the surface colour, a footer with the buttons,
/// the primary button first and accented; Enter is the primary button, Esc closes.
/// </summary>
public static class Dialogs
{
    private static Localizer L => Localizer.Instance;

    /// <summary>A message with an OK button.</summary>
    public static async Task ShowMessageAsync(Window owner, string title, string message)
    {
        var w = NewDialog(owner, title, 460);
        var ok = Button(L["dlg.ok"], primary: true, isDefault: true, isCancel: true);
        ok.Click += (_, _) => w.Close();
        w.Content = Frame(title, new SelectableTextBlock { Text = message, TextWrapping = TextWrapping.Wrap }, null, ok);
        await w.ShowDialog(owner).ConfigureAwait(true);
    }

    /// <summary>"Save the changes to …?" with Save / Don't save / Cancel.</summary>
    public static async Task<SaveAnswer> AskSaveAsync(Window owner, string documentName)
    {
        var answer = SaveAnswer.Cancel;
        var w = NewDialog(owner, L["dlg.unsaved.title"], 480);
        var save = Button(L["dlg.save"], primary: true, isDefault: true);
        var dont = Button(L["dlg.dontSave"]);
        var cancel = Button(L["dlg.cancel"], isCancel: true);
        save.Click += (_, _) => { answer = SaveAnswer.Save; w.Close(); };
        dont.Click += (_, _) => { answer = SaveAnswer.DontSave; w.Close(); };
        cancel.Click += (_, _) => w.Close();
        w.Content = Frame(
            L["dlg.unsaved.title"],
            new TextBlock { Text = L.Format("dlg.unsaved.text", documentName), TextWrapping = TextWrapping.Wrap },
            null, save, dont, cancel);
        await w.ShowDialog(owner).ConfigureAwait(true);
        return answer;
    }

    /// <summary>Personal dictionary manager (F-08): add, remove, import, export; saved on close.</summary>
    public static async Task ShowDictionaryAsync(Window owner, AppServices services)
    {
        var dictionary = services.Checker.UserDictionary;
        var words = new ObservableCollection<string>();
        var w = NewDialog(owner, L["dict.title"], 500);
        w.Name = "DictionaryWindow";
        var input = new TextBox { Name = "WordInput", PlaceholderText = L["dict.word"] };
        AutomationProperties.SetName(input, L["dict.word"]);
        var add = Button(L["dict.add"], primary: true, isDefault: true, icon: "Icon.Add");
        var list = new ListBox { Name = "WordList", ItemsSource = words, Height = 260, SelectionMode = SelectionMode.Multiple };
        list.Classes.Add("rows");
        list.Classes.Add("boxed");
        AutomationProperties.SetName(list, L["dict.title"]);
        var empty = EmptyText(L["dict.empty"]);
        var count = Caption(string.Empty);
        var remove = Button(L["dict.remove"], icon: "Icon.Delete");
        var import = Button(L["dict.import"], icon: "Icon.Import");
        var export = Button(L["dict.export"], icon: "Icon.Export");
        var close = Button(L["panel.close"], isCancel: true);
        void Refresh()
        {
            words.Clear();
            foreach (string word in dictionary.Words.OrderBy(x => x, StringComparer.Ordinal))
            {
                words.Add(word);
            }

            count.Text = L.Format("dict.count", words.Count);
            empty.IsVisible = words.Count == 0;
            export.IsEnabled = words.Count > 0;
            remove.IsEnabled = list.SelectedItems?.Count > 0;
        }

        void RemoveSelected()
        {
            foreach (string word in list.SelectedItems?.Cast<string>().ToList() ?? [])
            {
                dictionary.Remove(word);
            }

            Refresh();
        }

        add.Click += (_, _) =>
        {
            if (!string.IsNullOrWhiteSpace(input.Text) && dictionary.Add(input.Text.Trim()))
            {
                Refresh();
            }

            input.Text = string.Empty;
            input.Focus();
        };
        remove.Click += (_, _) => RemoveSelected();
        list.SelectionChanged += (_, _) => remove.IsEnabled = list.SelectedItems?.Count > 0;
        list.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Delete)
            {
                RemoveSelected();
                e.Handled = true;
            }
        };
        import.Click += async (_, _) =>
        {
            if (await PickOpenAsync(w, L["filter.words"], "*.txt").ConfigureAwait(true) is { } path)
            {
                foreach (string line in File.ReadLines(path, Encoding.UTF8).Select(l => l.Split('#', 2)[0].Trim()).Where(l => l.Length > 0))
                {
                    dictionary.Add(line);
                }

                Refresh();
            }
        };
        export.Click += async (_, _) =>
        {
            if (await PickSaveAsync(w, L["filter.words"], "txt", "dictionary").ConfigureAwait(true) is { } path)
            {
                dictionary.Save(path);
            }
        };
        close.Click += (_, _) => w.Close();
        Refresh();
        w.Content = Frame(
            L["dict.title"],
            new StackPanel
            {
                Spacing = 12,
                Children =
                {
                    Hint(L["dict.hint"]),
                    InputRow(add, input),
                    new Panel { Children = { list, empty } },
                    ActionRow(remove, import, export),
                },
            },
            count, close);
        w.Opened += (_, _) => input.Focus();
        await w.ShowDialog(owner).ConfigureAwait(true);
        services.SaveDictionary();
    }

    /// <summary>Transliteration exceptions editor (F-07): pairs applied in both directions; saved on close.</summary>
    public static async Task ShowExceptionsAsync(Window owner, AppServices services)
    {
        var list = services.Transliterator.UserExceptions;
        var rows = new ObservableCollection<ExceptionRow>();
        var w = NewDialog(owner, L["exc.title"], 540);
        w.Name = "ExceptionsWindow";
        var cyr = new TextBox { Name = "CyrillicInput", PlaceholderText = L["exc.cyr"] };
        var lat = new TextBox { Name = "LatinInput", PlaceholderText = L["exc.lat"] };
        AutomationProperties.SetName(cyr, L["exc.cyr"]);
        AutomationProperties.SetName(lat, L["exc.lat"]);
        var add = Button(L["dict.add"], primary: true, isDefault: true, icon: "Icon.Add");
        var view = new ListBox
        {
            Name = "ExceptionList",
            ItemsSource = rows,
            Height = 260,
            ItemTemplate = new FuncDataTemplate<ExceptionRow>((_, _) =>
            {
                var left = new TextBlock { [!TextBlock.TextProperty] = new Avalonia.Data.Binding(nameof(ExceptionRow.Cyrillic)), TextTrimming = TextTrimming.CharacterEllipsis };
                var arrow = new Icon { Data = Geometry("Icon.Replace"), Width = 16, Height = 16, Margin = new Thickness(8, 0) };
                arrow.Classes.Add("muted");
                var right = new TextBlock { [!TextBlock.TextProperty] = new Avalonia.Data.Binding(nameof(ExceptionRow.Latin)), TextTrimming = TextTrimming.CharacterEllipsis };
                Grid.SetColumn(arrow, 1);
                Grid.SetColumn(right, 2);
                return new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,*"), Children = { left, arrow, right } };
            }),
        };
        view.Classes.Add("rows");
        view.Classes.Add("boxed");
        AutomationProperties.SetName(view, L["exc.title"]);
        var empty = EmptyText(L["exc.empty"]);
        var count = Caption(string.Empty);
        var remove = Button(L["dict.remove"], icon: "Icon.Delete");
        var import = Button(L["dict.import"], icon: "Icon.Import");
        var export = Button(L["dict.export"], icon: "Icon.Export");
        var close = Button(L["panel.close"], isCancel: true);
        void Refresh()
        {
            rows.Clear();
            foreach (var e in list.Entries)
            {
                rows.Add(new ExceptionRow(e.Cyrillic, e.Latin));
            }

            count.Text = L.Format("dict.count", rows.Count);
            empty.IsVisible = rows.Count == 0;
            export.IsEnabled = rows.Count > 0;
            remove.IsEnabled = view.SelectedIndex >= 0;
        }

        void RemoveSelected()
        {
            if (view.SelectedIndex >= 0 && view.SelectedIndex < list.Entries.Count)
            {
                list.Remove(list.Entries[view.SelectedIndex].Cyrillic);
                Refresh();
            }
        }

        add.Click += (_, _) =>
        {
            if (!string.IsNullOrWhiteSpace(cyr.Text) && !string.IsNullOrWhiteSpace(lat.Text))
            {
                list.Add(cyr.Text.Trim(), lat.Text.Trim());
                cyr.Text = lat.Text = string.Empty;
                Refresh();
                cyr.Focus();
            }
        };
        remove.Click += (_, _) => RemoveSelected();
        view.SelectionChanged += (_, _) => remove.IsEnabled = view.SelectedIndex >= 0;
        view.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Delete)
            {
                RemoveSelected();
                e.Handled = true;
            }
        };
        import.Click += async (_, _) =>
        {
            if (await PickOpenAsync(w, L["filter.tsv"], "*.tsv", "*.txt").ConfigureAwait(true) is { } path)
            {
                using var r = new StreamReader(path, Encoding.UTF8);
                foreach (var e in ExceptionList.ReadTsv(r))
                {
                    list.Add(e.Cyrillic, e.Latin, e.Note);
                }

                Refresh();
            }
        };
        export.Click += async (_, _) =>
        {
            if (await PickSaveAsync(w, L["filter.tsv"], "tsv", "exceptions").ConfigureAwait(true) is { } path)
            {
                await using var writer = new StreamWriter(path, false, new UTF8Encoding(false));
                list.WriteTsv(writer);
            }
        };
        close.Click += (_, _) => w.Close();
        Refresh();
        var inputs = new Grid { ColumnDefinitions = new ColumnDefinitions("*,8,*") };
        Grid.SetColumn(lat, 2);
        inputs.Children.Add(cyr);
        inputs.Children.Add(lat);
        w.Content = Frame(
            L["exc.title"],
            new StackPanel
            {
                Spacing = 12,
                Children =
                {
                    Hint(L["exc.hint"]),
                    InputRow(add, inputs),
                    new Panel { Children = { view, empty } },
                    ActionRow(remove, import, export),
                },
            },
            count, close);
        w.Opened += (_, _) => cyr.Focus();
        await w.ShowDialog(owner).ConfigureAwait(true);
        services.SaveExceptions();
    }

    /// <summary>Settings (F-20); returns the new settings, or null if cancelled.</summary>
    public static async Task<AppSettings?> ShowSettingsAsync(Window owner, AppServices services)
    {
        var s = services.Settings;
        AppSettings? result = null;
        var w = NewDialog(owner, L["set.title"], 560);
        w.Name = "SettingsWindow";
        var language = Combo("LanguageBox", Localizer.Languages.Select(id => L["lang." + id]), Array.IndexOf(Localizer.Languages, s.UiLanguage));
        var theme = Combo("ThemeBox", Themes.Select(id => L["theme." + id]), Array.IndexOf(Themes, s.Theme));
        var fonts = FontManager.Current.SystemFonts.Select(f => f.Name).Distinct().OrderBy(n => n, StringComparer.CurrentCulture).ToList();
        var font = new ComboBox { Name = "FontBox", ItemsSource = fonts, SelectedItem = fonts.Contains(s.FontFamily) ? s.FontFamily : null, PlaceholderText = s.FontFamily, HorizontalAlignment = HorizontalAlignment.Stretch, MaxDropDownHeight = 320 };
        var size = new NumericUpDown { Name = "FontSizeBox", Minimum = 8, Maximum = 72, Increment = 1, Value = (decimal)s.FontSize, FormatString = "0", Width = 140, HorizontalAlignment = HorizontalAlignment.Left };
        var wrap = new CheckBox { Content = L["set.wordWrap"], IsChecked = s.WordWrap };
        var strict = new CheckBox { Content = L["set.strict"], IsChecked = s.StrictTypography };
        var foreign = new CheckBox { Content = L["set.skipForeign"], IsChecked = s.SkipForeignWords };
        var abbr = new CheckBox { Content = L["set.ignoreAbbr"], IsChecked = s.IgnoreAbbreviations };
        var typos = new CheckBox { Content = L["set.likelyTypos"], IsChecked = s.FlagLikelyTypos };
        string[] latinIds = ["auto", "lat95", "lat26"];
        var latin = Combo("LatinBox", latinIds.Select(id => L["set.latin." + id]), Array.IndexOf(latinIds, s.LatinOrthography));
        var ok = Button(L["dlg.ok"], primary: true, isDefault: true);
        ok.Name = "OkButton";
        var cancel = Button(L["dlg.cancel"], isCancel: true);
        ok.Click += (_, _) =>
        {
            result = s with
            {
                UiLanguage = Localizer.Languages[Math.Max(0, language.SelectedIndex)],
                Theme = Themes[Math.Max(0, theme.SelectedIndex)],
                FontFamily = font.SelectedItem as string ?? s.FontFamily,
                FontSize = (double)(size.Value ?? (decimal)s.FontSize),
                WordWrap = wrap.IsChecked == true,
                StrictTypography = strict.IsChecked == true,
                SkipForeignWords = foreign.IsChecked == true,
                IgnoreAbbreviations = abbr.IsChecked == true,
                FlagLikelyTypos = typos.IsChecked == true,
                LatinOrthography = latinIds[Math.Max(0, latin.SelectedIndex)],
            };
            w.Close();
        };
        cancel.Click += (_, _) => w.Close();
        var folder = new SelectableTextBlock { Text = L.Format("set.dataFolder", services.Store.Directory), TextWrapping = TextWrapping.Wrap };
        folder.Classes.Add("caption");
        w.Content = Frame(
            L["set.title"],
            new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    Section(L["set.appearance"], first: true),
                    Group(Field(L["set.language"], language), Field(L["set.theme"], theme)),
                    Section(L["set.text"]),
                    Group(Field(L["set.font"], font), Field(L["set.fontSize"], size), wrap),
                    Section(L["set.checking"]),
                    Group(Field(L["set.latin"], latin), strict, foreign, abbr, typos),
                    folder,
                },
            },
            null, ok, cancel);
        await w.ShowDialog(owner).ConfigureAwait(true);
        return result;
    }

    /// <summary>Theme ids, in the order shown in settings.</summary>
    internal static readonly string[] Themes = ["system", "light", "dark"];

    /// <summary>About UzImlo.</summary>
    public static async Task ShowAboutAsync(Window owner)
    {
        string version = typeof(Dialogs).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "?";
        var w = NewDialog(owner, L["about.title"], 500);
        w.Name = "AboutWindow";
        var ok = Button(L["dlg.ok"], primary: true, isDefault: true, isCancel: true);
        ok.Click += (_, _) => w.Close();
        var name = new TextBlock { Text = "UzImlo" };
        name.Classes.Add("title");
        using var stream = AssetLoader.Open(new Uri("avares://UzImlo/Assets/uzimlo.png"));
        var logo = new Image { Source = new Bitmap(stream), Width = 64, Height = 64, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 20, 0) };
        AutomationProperties.SetName(logo, "UzImlo");
        var text = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                new StackPanel { Children = { name, Caption(L.Format("about.version", version)) } },
                new TextBlock { Text = L["about.text"], TextWrapping = TextWrapping.Wrap },
                Hint(L["about.licences"]),
            },
        };
        var row = new DockPanel();
        DockPanel.SetDock(logo, Dock.Left);
        row.Children.Add(logo);
        row.Children.Add(text);
        w.Content = Frame(null, row, null, ok);
        await w.ShowDialog(owner).ConfigureAwait(true);
    }

    /// <summary>Print dialog (Windows): printer and copies, then prints the text.</summary>
    public static async Task ShowPrintAsync(Window owner, string text, string title, AppSettings settings)
    {
        if (!OperatingSystem.IsWindows())
        {
            await ShowMessageAsync(owner, L["print.title"], L["print.unavailable"]).ConfigureAwait(true);
            return;
        }

        var printers = TextPrinter.Printers();
        if (printers.Count == 0)
        {
            await ShowMessageAsync(owner, L["print.title"], L["print.noPrinters"]).ConfigureAwait(true);
            return;
        }

        string? printer = null;
        int copies = 1;
        var w = NewDialog(owner, L["print.title"], 480);
        var printerBox = new ComboBox { ItemsSource = printers, SelectedItem = TextPrinter.DefaultPrinter() ?? printers[0], HorizontalAlignment = HorizontalAlignment.Stretch };
        var copiesBox = new NumericUpDown { Minimum = 1, Maximum = 99, Value = 1, FormatString = "0", Width = 140, HorizontalAlignment = HorizontalAlignment.Left };
        var print = Button(L["print.print"], primary: true, isDefault: true, icon: "Icon.Print");
        var cancel = Button(L["dlg.cancel"], isCancel: true);
        print.Click += (_, _) =>
        {
            printer = printerBox.SelectedItem as string;
            copies = (int)(copiesBox.Value ?? 1);
            w.Close();
        };
        cancel.Click += (_, _) => w.Close();
        w.Content = Frame(L["print.title"], Group(Field(L["print.printer"], printerBox), Field(L["print.copies"], copiesBox)), null, print, cancel);
        await w.ShowDialog(owner).ConfigureAwait(true);
        if (printer is null)
        {
            return;
        }

        try
        {
            int pages = await Task.Run(() => TextPrinter.Print(text, title, printer, copies, settings.FontFamily, 12)).ConfigureAwait(true);
            await ShowMessageAsync(owner, L["print.title"], L.Format("print.done", pages)).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or ArgumentException or System.ComponentModel.Win32Exception)
        {
            await ShowMessageAsync(owner, L["print.title"], L.Format("print.failed", ex.Message)).ConfigureAwait(true);
        }
    }

    private static async Task<string?> PickOpenAsync(Window owner, string name, params string[] patterns)
    {
        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType(name) { Patterns = patterns }],
        }).ConfigureAwait(true);
        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }

    private static async Task<string?> PickSaveAsync(Window owner, string name, string extension, string suggested)
    {
        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = suggested,
            DefaultExtension = extension,
            ShowOverwritePrompt = true,
            FileTypeChoices = [new FilePickerFileType(name) { Patterns = ["*." + extension] }],
        }).ConfigureAwait(true);
        return file?.TryGetLocalPath();
    }

    // ───────────────────────────── dialog frame ─────────────────────────────

    private sealed record ExceptionRow(string Cyrillic, string Latin);

    private static Window NewDialog(Window owner, string title, double width)
    {
        var w = new Window
        {
            Title = title,
            Width = width,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Icon = owner.Icon,
        };
        w.Classes.Add("dialog");
        w.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && !e.Handled)
            {
                e.Handled = true;
                w.Close();
            }
        };
        return w;
    }

    /// <summary>Heading and body above a footer: <paramref name="footerLeft"/> on the left, buttons on the right.</summary>
    private static Control Frame(string? heading, Control body, Control? footerLeft, params Button[] buttons)
    {
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        bar.Children.AddRange(buttons);
        var footerGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        if (footerLeft is not null)
        {
            footerLeft.VerticalAlignment = VerticalAlignment.Center;
            footerGrid.Children.Add(footerLeft);
        }

        Grid.SetColumn(bar, 1);
        footerGrid.Children.Add(bar);
        var footer = new Border { Child = footerGrid };
        footer.Classes.Add("dialogFooter");

        var content = new StackPanel { Margin = new Thickness(24, 20, 24, 24), Spacing = 12 };
        if (heading is not null)
        {
            var title = new TextBlock { Text = heading, TextWrapping = TextWrapping.Wrap };
            title.Classes.Add("title");
            content.Children.Add(title);
        }

        content.Children.Add(body);
        var root = new DockPanel();
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);
        root.Children.Add(content);
        return root;
    }

    private static Button Button(string text, bool primary = false, bool isDefault = false, bool isCancel = false, string? icon = null)
    {
        var button = new Button { IsDefault = isDefault, IsCancel = isCancel };
        button.Classes.Add("dialog");
        if (primary)
        {
            button.Classes.Add("accent");
        }

        if (icon is null)
        {
            button.Content = text;
        }
        else
        {
            button.Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                Children =
                {
                    new Icon { Data = Geometry(icon), Width = 16, Height = 16 },
                    new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center },
                },
            };
            AutomationProperties.SetName(button, text);
        }

        return button;
    }

    private static Geometry? Geometry(string key) =>
        Application.Current is { } app && app.TryFindResource(key, out object? data) ? data as Geometry : null;

    private static TextBlock Caption(string text)
    {
        var t = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
        t.Classes.Add("caption");
        return t;
    }

    private static TextBlock Hint(string text)
    {
        var t = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
        t.Classes.Add("secondary");
        return t;
    }

    private static TextBlock EmptyText(string text)
    {
        var t = Hint(text);
        t.HorizontalAlignment = HorizontalAlignment.Center;
        t.VerticalAlignment = VerticalAlignment.Center;
        t.IsHitTestVisible = false;
        return t;
    }

    private static TextBlock Section(string text, bool first = false)
    {
        var t = new TextBlock { Text = text };
        t.Classes.Add("sectionTitle");
        if (first)
        {
            t.Margin = default;
        }

        return t;
    }

    /// <summary>A bordered block of fields and check boxes.</summary>
    private static Border Group(params Control[] rows)
    {
        var panel = new StackPanel { Spacing = 10 };
        panel.Children.AddRange(rows);
        var border = new Border { Child = panel };
        border.Classes.Add("fieldGroup");
        return border;
    }

    /// <summary>A label on the left, the control on the right; the label is the control's accessible name.</summary>
    private static Grid Field(string label, Control control)
    {
        var text = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 12, 0) };
        AutomationProperties.SetName(control, label);
        Grid.SetColumn(control, 1);
        return new Grid { ColumnDefinitions = new ColumnDefinitions("170,*"), Children = { text, control } };
    }

    private static ComboBox Combo(string name, IEnumerable<string> items, int selected) =>
        new() { Name = name, ItemsSource = items.ToList(), SelectedIndex = Math.Max(0, selected), HorizontalAlignment = HorizontalAlignment.Stretch };

    /// <summary>An input that fills the row with its button on the right.</summary>
    private static DockPanel InputRow(Button button, Control input)
    {
        var row = new DockPanel();
        DockPanel.SetDock(button, Dock.Right);
        button.Margin = new Thickness(8, 0, 0, 0);
        row.Children.Add(button);
        row.Children.Add(input);
        return row;
    }

    /// <summary>Actions on a list, left-aligned directly under it.</summary>
    private static StackPanel ActionRow(params Button[] buttons)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        row.Children.AddRange(buttons);
        return row;
    }
}
