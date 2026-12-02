using System.Collections.ObjectModel;
using System.Reflection;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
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

/// <summary>Dialog windows built in code (localised through <see cref="Localizer"/>).</summary>
public static class Dialogs
{
    private static Localizer L => Localizer.Instance;

    /// <summary>A message with an OK button.</summary>
    public static async Task ShowMessageAsync(Window owner, string title, string message)
    {
        var w = NewDialog(title, 440);
        var ok = Button(L["dlg.ok"], isDefault: true);
        ok.Click += (_, _) => w.Close();
        w.Content = Layout(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap }, ok);
        await w.ShowDialog(owner).ConfigureAwait(true);
    }

    /// <summary>"Save the changes to …?" with Save / Don't save / Cancel.</summary>
    public static async Task<SaveAnswer> AskSaveAsync(Window owner, string documentName)
    {
        var answer = SaveAnswer.Cancel;
        var w = NewDialog(L["dlg.unsaved.title"], 460);
        var save = Button(L["dlg.save"], isDefault: true);
        var dont = Button(L["dlg.dontSave"]);
        var cancel = Button(L["dlg.cancel"], isCancel: true);
        save.Click += (_, _) => { answer = SaveAnswer.Save; w.Close(); };
        dont.Click += (_, _) => { answer = SaveAnswer.DontSave; w.Close(); };
        cancel.Click += (_, _) => w.Close();
        w.Content = Layout(new TextBlock { Text = L.Format("dlg.unsaved.text", documentName), TextWrapping = TextWrapping.Wrap }, save, dont, cancel);
        await w.ShowDialog(owner).ConfigureAwait(true);
        return answer;
    }

    /// <summary>Personal dictionary manager (F-08): add, remove, import, export; saved on close.</summary>
    public static async Task ShowDictionaryAsync(Window owner, AppServices services)
    {
        var dictionary = services.Checker.UserDictionary;
        var words = new ObservableCollection<string>(dictionary.Words.OrderBy(x => x, StringComparer.Ordinal));
        var w = NewDialog(L["dict.title"], 460);
        w.Name = "DictionaryWindow";
        var input = new TextBox { Name = "WordInput", PlaceholderText = L["dict.add"] };
        var add = Button(L["dict.add"], isDefault: true);
        var list = new ListBox { Name = "WordList", ItemsSource = words, Height = 260 };
        var count = new TextBlock { Foreground = Brushes.Gray };
        var remove = Button(L["dict.remove"]);
        var import = Button(L["dict.import"]);
        var export = Button(L["dict.export"]);
        var close = Button(L["panel.close"], isCancel: true);
        void Refresh()
        {
            words.Clear();
            foreach (string word in dictionary.Words.OrderBy(x => x, StringComparer.Ordinal))
            {
                words.Add(word);
            }

            count.Text = L.Format("dict.count", words.Count);
        }

        add.Click += (_, _) =>
        {
            if (!string.IsNullOrWhiteSpace(input.Text) && dictionary.Add(input.Text.Trim()))
            {
                Refresh();
            }

            input.Text = string.Empty;
        };
        remove.Click += (_, _) =>
        {
            foreach (string word in list.SelectedItems?.Cast<string>().ToList() ?? [])
            {
                dictionary.Remove(word);
            }

            Refresh();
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
        var addRow = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        DockPanel.SetDock(add, Dock.Right);
        add.Margin = new Thickness(8, 0, 0, 0);
        addRow.Children.Add(add);
        addRow.Children.Add(input);
        w.Content = Layout(
            new StackPanel
            {
                Spacing = 6,
                Children =
                {
                    new TextBlock { Text = L["dict.hint"], TextWrapping = TextWrapping.Wrap, Foreground = Brushes.DimGray },
                    addRow,
                    list,
                    count,
                },
            },
            remove, import, export, close);
        await w.ShowDialog(owner).ConfigureAwait(true);
        services.SaveDictionary();
    }

    /// <summary>Transliteration exceptions editor (F-07): pairs applied in both directions; saved on close.</summary>
    public static async Task ShowExceptionsAsync(Window owner, AppServices services)
    {
        var list = services.Transliterator.UserExceptions;
        var rows = new ObservableCollection<string>();
        var w = NewDialog(L["exc.title"], 520);
        var cyr = new TextBox { PlaceholderText = L["exc.cyr"], Width = 180 };
        var lat = new TextBox { PlaceholderText = L["exc.lat"], Width = 180 };
        var add = Button(L["dict.add"], isDefault: true);
        var view = new ListBox { ItemsSource = rows, Height = 260 };
        var remove = Button(L["dict.remove"]);
        var import = Button(L["dict.import"]);
        var export = Button(L["dict.export"]);
        var close = Button(L["panel.close"], isCancel: true);
        void Refresh()
        {
            rows.Clear();
            foreach (var e in list.Entries)
            {
                rows.Add($"{e.Cyrillic}  ↔  {e.Latin}");
            }
        }

        add.Click += (_, _) =>
        {
            if (!string.IsNullOrWhiteSpace(cyr.Text) && !string.IsNullOrWhiteSpace(lat.Text))
            {
                list.Add(cyr.Text.Trim(), lat.Text.Trim());
                cyr.Text = lat.Text = string.Empty;
                Refresh();
            }
        };
        remove.Click += (_, _) =>
        {
            if (view.SelectedIndex >= 0 && view.SelectedIndex < list.Entries.Count)
            {
                list.Remove(list.Entries[view.SelectedIndex].Cyrillic);
                Refresh();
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
        w.Content = Layout(
            new StackPanel
            {
                Spacing = 6,
                Children =
                {
                    new TextBlock { Text = L["exc.hint"], TextWrapping = TextWrapping.Wrap, Foreground = Brushes.DimGray },
                    new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { cyr, lat, add } },
                    view,
                },
            },
            remove, import, export, close);
        await w.ShowDialog(owner).ConfigureAwait(true);
        services.SaveExceptions();
    }

    /// <summary>Settings (F-20); returns the new settings, or null if cancelled.</summary>
    public static async Task<AppSettings?> ShowSettingsAsync(Window owner, AppServices services)
    {
        var s = services.Settings;
        AppSettings? result = null;
        var w = NewDialog(L["set.title"], 520);
        var language = new ComboBox { ItemsSource = Localizer.Languages.Select(id => L["lang." + id]).ToList(), SelectedIndex = Math.Max(0, Array.IndexOf(Localizer.Languages, s.UiLanguage)), MinWidth = 240 };
        var fonts = FontManager.Current.SystemFonts.Select(f => f.Name).Distinct().OrderBy(n => n, StringComparer.CurrentCulture).ToList();
        var font = new ComboBox { ItemsSource = fonts, SelectedItem = fonts.Contains(s.FontFamily) ? s.FontFamily : null, MinWidth = 240, MaxDropDownHeight = 320 };
        var size = new NumericUpDown { Minimum = 8, Maximum = 72, Increment = 1, Value = (decimal)s.FontSize, FormatString = "0", MinWidth = 120 };
        var wrap = new CheckBox { Content = L["set.wordWrap"], IsChecked = s.WordWrap };
        var strict = new CheckBox { Content = L["set.strict"], IsChecked = s.StrictTypography };
        var foreign = new CheckBox { Content = L["set.skipForeign"], IsChecked = s.SkipForeignWords };
        var abbr = new CheckBox { Content = L["set.ignoreAbbr"], IsChecked = s.IgnoreAbbreviations };
        var typos = new CheckBox { Content = L["set.likelyTypos"], IsChecked = s.FlagLikelyTypos };
        string[] latinIds = ["auto", "lat95", "lat26"];
        var latin = new ComboBox { ItemsSource = latinIds.Select(id => L["set.latin." + id]).ToList(), SelectedIndex = Math.Max(0, Array.IndexOf(latinIds, s.LatinOrthography)), MinWidth = 240 };
        var ok = Button(L["dlg.ok"], isDefault: true);
        var cancel = Button(L["dlg.cancel"], isCancel: true);
        ok.Click += (_, _) =>
        {
            result = s with
            {
                UiLanguage = Localizer.Languages[Math.Max(0, language.SelectedIndex)],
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
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto"), RowSpacing = 8, ColumnSpacing = 12 };
        AddRow(grid, 0, L["set.language"], language);
        AddRow(grid, 1, L["set.font"], font);
        AddRow(grid, 2, L["set.fontSize"], size);
        AddRow(grid, 3, L["set.latin"], latin);
        w.Content = Layout(
            new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    grid,
                    wrap,
                    new TextBlock { Text = L["set.checking"], FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 8, 0, 0) },
                    strict, foreign, abbr, typos,
                    new TextBlock { Text = L.Format("set.dataFolder", services.Store.Directory), Foreground = Brushes.Gray, FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) },
                },
            },
            ok, cancel);
        await w.ShowDialog(owner).ConfigureAwait(true);
        return result;
    }

    /// <summary>About UzImlo.</summary>
    public static async Task ShowAboutAsync(Window owner)
    {
        string version = typeof(Dialogs).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "?";
        var w = NewDialog(L["about.title"], 480);
        var ok = Button(L["dlg.ok"], isDefault: true);
        ok.Click += (_, _) => w.Close();
        w.Content = Layout(
            new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    new TextBlock { Text = "UzImlo", FontSize = 22, FontWeight = FontWeight.SemiBold },
                    new TextBlock { Text = L.Format("about.version", version), Foreground = Brushes.DimGray },
                    new TextBlock { Text = L["about.text"], TextWrapping = TextWrapping.Wrap },
                    new TextBlock { Text = L["about.licences"], TextWrapping = TextWrapping.Wrap, Foreground = Brushes.DimGray, FontSize = 12 },
                },
            },
            ok);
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
        var w = NewDialog(L["print.title"], 440);
        var printerBox = new ComboBox { ItemsSource = printers, SelectedItem = TextPrinter.DefaultPrinter() ?? printers[0], MinWidth = 260 };
        var copiesBox = new NumericUpDown { Minimum = 1, Maximum = 99, Value = 1, FormatString = "0", MinWidth = 120 };
        var print = Button(L["print.print"], isDefault: true);
        var cancel = Button(L["dlg.cancel"], isCancel: true);
        print.Click += (_, _) =>
        {
            printer = printerBox.SelectedItem as string;
            copies = (int)(copiesBox.Value ?? 1);
            w.Close();
        };
        cancel.Click += (_, _) => w.Close();
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), RowDefinitions = new RowDefinitions("Auto,Auto"), RowSpacing = 8, ColumnSpacing = 12 };
        AddRow(grid, 0, L["print.printer"], printerBox);
        AddRow(grid, 1, L["print.copies"], copiesBox);
        w.Content = Layout(grid, print, cancel);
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

    private static Window NewDialog(string title, double width) => new()
    {
        Title = title,
        Width = width,
        SizeToContent = SizeToContent.Height,
        CanResize = false,
        ShowInTaskbar = false,
        WindowStartupLocation = WindowStartupLocation.CenterOwner,
    };

    private static Button Button(string text, bool isDefault = false, bool isCancel = false) =>
        new() { Content = text, IsDefault = isDefault, IsCancel = isCancel, MinWidth = 90, HorizontalContentAlignment = HorizontalAlignment.Center };

    private static Control Layout(Control body, params Button[] buttons)
    {
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
        foreach (var b in buttons)
        {
            bar.Children.Add(b);
        }

        return new StackPanel { Margin = new Thickness(20), Children = { body, bar } };
    }

    private static void AddRow(Grid grid, int row, string label, Control control)
    {
        var text = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetRow(text, row);
        Grid.SetRow(control, row);
        Grid.SetColumn(control, 1);
        grid.Children.Add(text);
        grid.Children.Add(control);
    }
}
