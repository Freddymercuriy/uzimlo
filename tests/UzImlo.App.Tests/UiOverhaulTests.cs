using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using UzImlo.App.Localization;
using UzImlo.App.Services;
using UzImlo.App.ViewModels;
using UzImlo.App.Views;

namespace UzImlo.App.Tests;

/// <summary>Behaviour added by the UI overhaul (M8, docs/UI_DESIGN.md).</summary>
public class UiOverhaulTests
{
    [AvaloniaFact]
    public void Theme_follows_the_setting_and_changes_every_surface()
    {
        var services = TestServices.Create();
        var window = TestServices.NewWindow(services);
        var app = Application.Current!;
        try
        {
            Assert.Equal(ThemeVariant.Default, app.RequestedThemeVariant); // "system": follow the OS
            window.ApplySettings(services.Settings with { Theme = "dark" });
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(ThemeVariant.Dark, window.ActualThemeVariant);
            Assert.Equal(DesignSystemTests.Token("Chrome", ThemeVariant.Dark), Assert.IsAssignableFrom<ISolidColorBrush>(window.Background).Color);
            Assert.Equal(DesignSystemTests.Token("Text", ThemeVariant.Dark), Assert.IsAssignableFrom<ISolidColorBrush>(window.Editor.Foreground).Color);
            Assert.Equal(DesignSystemTests.Token("Selection", ThemeVariant.Dark), Assert.IsAssignableFrom<ISolidColorBrush>(window.Editor.TextArea.SelectionBrush).Color);

            window.ApplySettings(services.Settings with { Theme = "light" });
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(ThemeVariant.Light, window.ActualThemeVariant);
            Assert.Equal(DesignSystemTests.Token("Chrome", ThemeVariant.Light), Assert.IsAssignableFrom<ISolidColorBrush>(window.Background).Color);
        }
        finally
        {
            App.ApplyTheme("system");
        }
    }

    [AvaloniaFact]
    public async Task Settings_dialog_offers_the_theme_and_keeps_the_other_settings()
    {
        var services = TestServices.Create();
        var window = TestServices.NewWindow(services);
        var task = Dialogs.ShowSettingsAsync(window, services);
        Dispatcher.UIThread.RunJobs();
        var dialog = window.OwnedWindows[^1];
        var theme = dialog.GetVisualDescendants().OfType<ComboBox>().Single(c => c.Name == "ThemeBox");
        Assert.Equal(3, theme.ItemCount);
        Assert.Equal("Mavzu", AutomationProperties.GetName(theme));
        theme.SelectedIndex = 2;
        Click(dialog.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "OkButton"));
        var result = await task;
        Assert.NotNull(result);
        Assert.Equal("dark", result!.Theme);
        Assert.Equal(services.Settings with { Theme = "dark" }, result);

        services.UpdateSettings(result with { ZoomPercent = 130, SidePanelWidth = 400, ShowIzoh = true, IzohCollapsed = true });
        var loaded = new UserDataStore(services.Store.Directory).LoadSettings();
        Assert.Equal(("dark", 130, 400d, true, true), (loaded.Theme, loaded.ZoomPercent, loaded.SidePanelWidth, loaded.ShowIzoh, loaded.IzohCollapsed));
    }

    [AvaloniaFact]
    public void Zoom_scales_the_text_without_changing_the_font_size_setting()
    {
        var services = TestServices.Create();
        var window = TestServices.NewWindow(services);
        Assert.Equal("100 %", window.ViewModel!.ZoomText);
        Click(window.ZoomInButton);
        Click(window.ZoomInButton);
        Assert.Equal(120, window.ZoomPercent);
        Assert.Equal(16 * 1.2, window.Editor.FontSize, 3);
        Assert.Equal("120 %", window.ViewModel.ZoomText);
        Assert.Equal((120, 16d), (services.Settings.ZoomPercent, services.Settings.FontSize));
        window.SetZoom(1000);
        Assert.Equal(300, window.ZoomPercent);
        window.SetZoom(1);
        Assert.Equal(50, window.ZoomPercent);
        Click(window.ZoomButton); // the percentage resets to 100 %
        Assert.Equal(100, window.ZoomPercent);
        window.Close();
        Assert.Equal(16d, services.Settings.FontSize);

        services.UpdateSettings(services.Settings with { ZoomPercent = 150 });
        var again = TestServices.NewWindow(services);
        Assert.Equal(24, again.Editor.FontSize, 3);
    }

    [AvaloniaFact]
    public async Task Command_bar_runs_commands_and_every_button_has_a_name()
    {
        var window = TestServices.NewWindow();
        window.SetText("Бу китоб жуда яхши.");
        await window.CheckNowAsync();
        Dispatcher.UIThread.RunJobs();
        Assert.True(window.ViewModel!.HasCyrillic);
        Assert.Contains("active", window.ScriptCyrButton.Classes);
        Assert.DoesNotContain("active", window.ScriptLat95Button.Classes);
        Assert.False(window.UndoButton.IsEnabled);

        Click(window.ScriptLat95Button); // the script switch converts the text
        Assert.Equal("Bu kitob juda yaxshi.", window.Text);
        Assert.StartsWith("Matn oʻgirildi", window.ViewModel.Notice, StringComparison.Ordinal);
        await window.CheckNowAsync();
        Dispatcher.UIThread.RunJobs();
        Assert.Contains("active", window.ScriptLat95Button.Classes);
        Assert.True(window.UndoButton.IsEnabled);
        Click(window.UndoButton);
        Assert.Equal("Бу китоб жуда яхши.", window.Text);
        Assert.True(window.RedoButton.IsEnabled);

        Assert.Equal("Yangi (Ctrl+N)", ToolTip.GetTip(window.NewButton));
        Assert.Equal("Ochish (Ctrl+O)", ToolTip.GetTip(window.OpenButton));
        Assert.Equal("Kattalashtirish (Ctrl++)", ToolTip.GetTip(window.ZoomInButton));
        var unnamed = window.GetVisualDescendants().OfType<Button>()
            .Where(b => b.IsEffectivelyVisible && b.Content is not string && string.IsNullOrWhiteSpace(AutomationProperties.GetName(b)))
            .Where(b => b.FindAncestorOfType<ScrollBar>() is null && b.FindAncestorOfType<AvaloniaEdit.Search.SearchPanel>() is null)
            .Where(b => b.GetVisualDescendants().OfType<TextBlock>().All(t => string.IsNullOrWhiteSpace(t.Text)))
            .Select(b => b.Name ?? b.GetType().Name)
            .ToList();
        Assert.True(unnamed.Count == 0, "buttons without an accessible name: " + string.Join(", ", unnamed));
        Assert.Equal("Matn", AutomationProperties.GetName(window.Editor));
        Assert.Equal("Xatolar", AutomationProperties.GetName(window.ErrorList));

        Localizer.Instance.SetLanguage("en");
        try
        {
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("New (Ctrl+N)", ToolTip.GetTip(window.NewButton));
            Assert.Equal("Cyrillic", window.ScriptCyrButton.Content);
            Assert.Equal("Collapse", ToolTip.GetTip(window.ErrorCollapseButton));
        }
        finally
        {
            Localizer.Instance.SetLanguage("lat95");
        }
    }

    [AvaloniaFact]
    public async Task Status_bar_badge_opens_the_error_list_and_the_list_works_from_the_keyboard()
    {
        var window = TestServices.NewWindow();
        window.SetText("kitb bir. Yaxshi kitb. Qalamm.");
        await window.CheckNowAsync();
        var vm = window.ViewModel!;
        Assert.True(vm.HasErrors);
        Assert.Equal("3", vm.ErrorCountText);
        vm.ShowErrorList = false;
        vm.ErrorListCollapsed = true;
        Dispatcher.UIThread.RunJobs();

        Click(window.ErrorsButton);
        Dispatcher.UIThread.RunJobs();
        Assert.True(vm.ShowErrorList);
        Assert.False(vm.ErrorListCollapsed);
        Assert.True(window.ErrorList.IsKeyboardFocusWithin);
        Assert.Equal(0, window.ErrorList.SelectedIndex); // the selection stays while the list has the keyboard
        Assert.Equal((0, 4), (window.Editor.SelectionStart, window.Editor.SelectionLength));

        window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None); // next occurrence, still in the list
        Assert.Equal(17, window.Editor.SelectionStart);
        Assert.True(window.ErrorList.IsKeyboardFocusWithin);

        window.KeyPressQwerty(PhysicalKey.ArrowDown, RawInputModifiers.None);
        Assert.Equal(1, window.ErrorList.SelectedIndex);
        Assert.Equal("Qalamm", window.Editor.SelectedText);
        Assert.True(window.ErrorList.IsKeyboardFocusWithin);

        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None); // Enter: continue in the text
        Assert.True(window.Editor.TextArea.IsKeyboardFocusWithin);
        Assert.Equal("Qalamm", window.Editor.SelectedText);

        window.KeyPressQwerty(PhysicalKey.F6, RawInputModifiers.None); // F6 returns to the list
        Assert.True(window.ErrorList.IsKeyboardFocusWithin);
        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Assert.True(window.Editor.TextArea.IsKeyboardFocusWithin);
    }

    [AvaloniaFact]
    public async Task Panels_collapse_resize_and_are_remembered()
    {
        var services = TestServices.Create();
        var window = TestServices.NewWindow(services);
        window.SetText("Bu kitb.");
        await window.CheckNowAsync();
        var vm = window.ViewModel!;
        await window.ShowIzohAsync("kitoblar");
        Dispatcher.UIThread.RunJobs();
        Assert.True(window.ErrorBody.IsVisible);
        Assert.True(window.PanelSplitter.IsVisible);
        Assert.Equal([new IzohMorph("kitob", true), new IzohMorph("lar", false)], vm.IzohReadings[0].Morphs);
        Assert.Equal("-lar", vm.IzohReadings[0].SuffixRows[0].Text);

        Click(window.ErrorCollapseButton);
        Dispatcher.UIThread.RunJobs();
        Assert.True(vm.ErrorListCollapsed);
        Assert.False(window.ErrorBody.IsVisible);
        Assert.True(window.ErrorPanel.IsVisible); // the header stays
        Assert.Equal("Yoyish", ToolTip.GetTip(window.ErrorCollapseButton));
        Assert.True(window.ErrorPanel.Bounds.Height < 60);
        Click(window.IzohCollapseButton);
        Dispatcher.UIThread.RunJobs();
        Assert.False(window.IzohBody.IsVisible);
        Assert.True(services.Settings is { ErrorListCollapsed: true, IzohCollapsed: true, ShowIzoh: true });

        window.BodyGrid.ColumnDefinitions[2].Width = new GridLength(410);
        Dispatcher.UIThread.RunJobs();
        vm.IsModified = false;
        window.Close();
        Assert.Equal(410, services.Settings.SidePanelWidth);

        var again = TestServices.NewWindow(services);
        Dispatcher.UIThread.RunJobs();
        Assert.True(again.ViewModel!.ShowIzoh);
        Assert.True(again.ViewModel.ErrorListCollapsed);
        Assert.Equal(410, again.BodyGrid.ColumnDefinitions[2].ActualWidth, 1);
        Click(again.IzohCloseButton);
        Click(again.ErrorCloseButton);
        Dispatcher.UIThread.RunJobs();
        Assert.False(again.SidePanel.IsVisible);
        Assert.Equal(0, again.BodyGrid.ColumnDefinitions[2].ActualWidth);
        Click(again.ErrorsToggle.IsChecked == false ? again.ErrorsButton : again.ErrorsToggle);
        Dispatcher.UIThread.RunJobs();
        Assert.True(again.ViewModel.ShowErrorList);
        Assert.Equal(410, again.BodyGrid.ColumnDefinitions[2].ActualWidth, 1); // the width comes back
    }

    [AvaloniaFact]
    public async Task Suggestions_menu_opens_at_the_caret_with_the_first_suggestion_selected()
    {
        var window = TestServices.NewWindow();
        window.SetText("Bu kitb juda yaxshi.");
        await window.CheckNowAsync();
        window.Editor.TextArea.Focus();
        window.Editor.CaretOffset = 5;
        window.KeyPressQwerty(PhysicalKey.Period, RawInputModifiers.Control); // Ctrl+.
        Dispatcher.UIThread.RunJobs();
        var menu = window.LastContextMenu;
        Assert.NotNull(menu);
        Assert.True(menu!.IsOpen);
        var items = menu.Items.OfType<MenuItem>().ToList();
        Assert.Equal("kitob", items[0].Header);
        Assert.True(items[0].IsSelected);
        Assert.Equal(FontWeight.SemiBold, items[0].FontWeight);
        Assert.All(items.Where(i => i.Header is "Oʻtkazib yuborish" or "Lugʻatga qoʻshish" or "Izoh" or "Kesib olish"), i => Assert.NotNull(i.Icon));
        Assert.Equal(PlacementMode.AnchorAndGravity, menu.Placement);
        Assert.True(menu.PlacementRect is { Width: > 0, Height: > 0 });
        items[0].Command!.Execute(null);
        menu.Close();
        Assert.Equal("Bu kitob juda yaxshi.", window.Text);

        // the error list offers the same corrections, without the clipboard commands
        window.SetText("Bu kitb.");
        await window.CheckNowAsync();
        var listMenu = window.BuildContextMenu(3, clipboard: false).Items.OfType<MenuItem>().Select(i => i.Header as string).ToList();
        Assert.Equal("kitob", listMenu[0]);
        Assert.Contains("Lugʻatga qoʻshish", listMenu);
        Assert.DoesNotContain("Kesib olish", listMenu);
    }

    [AvaloniaFact]
    public void Narrow_window_keeps_every_control_inside()
    {
        var window = TestServices.NewWindow();
        window.Width = window.MinWidth;
        window.Height = window.MinHeight;
        Dispatcher.UIThread.RunJobs();
        Assert.False(window.ScriptSwitch.IsVisible);
        Assert.True(window.ScriptDropDown.IsVisible); // the script switch becomes a drop-down
        Assert.False(window.PrintButton.IsVisible);
        foreach (var bar in new Control[] { window.CommandBar, window.StatusBar })
        {
            foreach (var control in bar.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible))
            {
                var topLeft = control.TranslatePoint(default, window)!.Value;
                Assert.True(topLeft.X >= 0 && topLeft.X + control.Bounds.Width <= window.Bounds.Width + 0.5,
                    $"{control.Name} at {topLeft.X:F0}..{topLeft.X + control.Bounds.Width:F0} is outside a {window.Bounds.Width:F0} px window");
            }
        }

        window.Width = 1200;
        Dispatcher.UIThread.RunJobs();
        Assert.True(window.ScriptSwitch.IsVisible);
        Assert.True(window.CheckLabel.IsVisible);
    }

    [AvaloniaFact]
    public void Empty_document_shows_a_placeholder_and_the_text_column_is_centred()
    {
        var window = TestServices.NewWindow();
        Dispatcher.UIThread.RunJobs();
        Assert.True(window.EmptyHint.IsVisible);
        Assert.Equal("Matnni shu yerga yozing yoki qoʻying", window.EmptyHintTitle.Text);
        window.Editor.Document.Insert(0, "a");
        Assert.False(window.EmptyHint.IsVisible);

        window.ViewModel!.ShowErrorList = false;
        window.Width = 1600;
        Dispatcher.UIThread.RunJobs();
        double column = window.Editor.Bounds.Width - window.Editor.Padding.Left - window.Editor.Padding.Right;
        Assert.Equal(16 * 44, column, 2); // 44 em
        Assert.Equal(window.Editor.Padding.Left, window.Editor.Padding.Right);
        window.Width = 600;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(28, window.Editor.Padding.Left);
    }

    [AvaloniaFact]
    public void Find_panel_is_translated()
    {
        var window = TestServices.NewWindow();
        window.SetText("Bu kitob.");
        Localizer.Instance.SetLanguage("cyr");
        try
        {
            window.OpenSearch(replace: true);
            Dispatcher.UIThread.RunJobs();
            Assert.True(window.SearchTextsTranslated >= 9, $"only {window.SearchTextsTranslated} texts translated");
            var tips = Tips(window);
            Assert.Contains("Ҳаммасини алмаштириш", tips);
            Assert.Contains("Кейингиси", tips);
            Assert.DoesNotContain(tips, t => t.Any(c => c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z')));
            Localizer.Instance.SetLanguage("en");
            Dispatcher.UIThread.RunJobs();
            Assert.Contains("Replace all", Tips(window));
        }
        finally
        {
            Localizer.Instance.SetLanguage("lat95");
        }
    }

    [Fact]
    public void Application_icon_holds_every_size_Windows_asks_for()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "UzImlo.slnx")))
        {
            dir = dir.Parent;
        }

        byte[] ico = File.ReadAllBytes(Path.Combine(dir!.FullName, "src", "UzImlo.App", "Assets", "uzimlo.ico"));
        Assert.Equal((0, 1), (BitConverter.ToUInt16(ico, 0), BitConverter.ToUInt16(ico, 2)));
        int count = BitConverter.ToUInt16(ico, 4);
        var sizes = Enumerable.Range(0, count).Select(i => ico[6 + (i * 16)] is 0 ? 256 : ico[6 + (i * 16)]).Order().ToList();
        Assert.Equal([16, 20, 24, 32, 40, 48, 64, 128, 256], sizes);
    }

    private static List<string> Tips(MainWindow window) =>
        [.. window.Editor.SearchPanel.GetVisualDescendants().OfType<Control>()
            .Select(c => ToolTip.GetTip(c) switch { string text => text, TextBlock block => block.Text, _ => null })
            .Where(t => !string.IsNullOrEmpty(t)).Select(t => t!)];

    private static void Click(Button button)
    {
        if (button is ToggleButton toggle)
        {
            toggle.IsChecked = toggle.IsChecked != true;
        }
        else
        {
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }

        Dispatcher.UIThread.RunJobs();
    }
}
