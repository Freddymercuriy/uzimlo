using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using UzImlo.App.Localization;
using UzImlo.App.Views;

namespace UzImlo.App.Tests;

/// <summary>
/// Renders every screen and state to PNG files (UI audit, documentation): main window (empty, with
/// errors, panels), context menu and all dialogs, in each interface language, light and dark.
/// Files go to <c>$UZIMLO_SCREENSHOT_DIR/gallery</c>.
/// </summary>
public class UiGalleryTests
{
    private const string Sample =
        "Bu kitb juda yaxshi. Oʻzbekiston Respublikasi, Toshkent shahri.\n" +
        "Бу китоб жуда яхши, лекин меёрларга фуқоролар.\n" +
        "Бу китoб va 2026-yil.\n" +
        "Kitoblarimizda soʻzlar.";

    public static TheoryData<string, string> Variants => new()
    {
        { "lat95", "light" }, { "lat95", "dark" },
        { "lat26", "light" }, { "cyr", "light" }, { "cyr", "dark" },
        { "en", "light" }, { "en", "dark" },
    };

    [AvaloniaTheory]
    [MemberData(nameof(Variants))]
    public async Task Gallery(string language, string theme)
    {
        var app = Application.Current!;
        var previousTheme = app.RequestedThemeVariant;
        var services = TestServices.Create();
        var window = TestServices.NewWindow(services);
        string tag = $"{language}-{theme}";
        try
        {
            app.RequestedThemeVariant = theme == "dark" ? ThemeVariant.Dark : ThemeVariant.Light;
            Localizer.Instance.SetLanguage(language);
            Dispatcher.UIThread.RunJobs();
            Save(window, $"{tag}-1-empty.png");

            window.SetText(Sample);
            await window.CheckNowAsync();
            window.Editor.CaretOffset = Sample.Length - 12;
            await window.ShowIzohAsync();
            Dispatcher.UIThread.RunJobs();
            Save(window, $"{tag}-2-errors-izoh.png");

            window.Editor.TextArea.Focus();
            window.Editor.CaretOffset = 5;
            window.OpenSuggestionsAtCaret();
            Dispatcher.UIThread.RunJobs();
            var menu = window.LastContextMenu!;
            var popup = menu.GetVisualAncestors().OfType<TopLevel>().FirstOrDefault();
            Save(popup is null || ReferenceEquals(popup, window) ? window : popup, $"{tag}-3-suggestions.png");
            menu.Close();

            foreach (int index in new[] { 2, 5 })
            {
                var top = (MenuItem)window.MainMenu.Items[index]!;
                top.Open();
                Dispatcher.UIThread.RunJobs();
                Save(window, $"{tag}-12-menu-{index}.png");
                top.Close();
                window.MainMenu.Close();
                Dispatcher.UIThread.RunJobs();
            }

            // 200 % scaling: the same layout rendered at 192 dpi (icons and marks are vector)
            using (var hiDpi = new RenderTargetBitmap(new PixelSize(2200, 1440), new Vector(192, 192)))
            {
                hiDpi.Render(window);
                string path = Path.Combine(Screenshots.Directory, "gallery", $"{tag}-11-scale-200.png");
                hiDpi.Save(path, PngBitmapEncoderOptions.Default);
                Assert.True(new FileInfo(path).Length > 20_000, path);
            }

            window.OpenSearch(replace: true);
            Dispatcher.UIThread.RunJobs();
            Save(window, $"{tag}-9-find.png");
            window.Editor.SearchPanel.Close();

            window.Width = 560;
            window.Height = 420;
            Dispatcher.UIThread.RunJobs();
            Save(window, $"{tag}-10-narrow.png");
            window.Width = 1100;
            window.Height = 720;
            Dispatcher.UIThread.RunJobs();

            await Dialog(window, () => Dialogs.ShowSettingsAsync(window, services), $"{tag}-4-settings.png");
            services.Checker.UserDictionary.Add("Zarnigorbonu");
            services.Checker.UserDictionary.Add("UzImlo");
            await Dialog(window, () => Dialogs.ShowDictionaryAsync(window, services), $"{tag}-5-dictionary.png");
            services.Transliterator.UserExceptions.Add("Шекспир", "Shekspir");
            await Dialog(window, () => Dialogs.ShowExceptionsAsync(window, services), $"{tag}-6-exceptions.png");
            await Dialog(window, () => Dialogs.ShowAboutAsync(window), $"{tag}-7-about.png");
            await Dialog(window, () => Dialogs.AskSaveAsync(window, "hujjat.txt"), $"{tag}-8-unsaved.png");
        }
        finally
        {
            Localizer.Instance.SetLanguage("lat95");
            app.RequestedThemeVariant = previousTheme;
            window.ViewModel!.IsModified = false;
            window.Close();
        }
    }

    private static async Task Dialog(Window owner, Func<Task> show, string name)
    {
        var task = show();
        Dispatcher.UIThread.RunJobs();
        var dialog = owner.OwnedWindows.Count > 0 ? owner.OwnedWindows[^1] : null;
        Assert.NotNull(dialog);
        Dispatcher.UIThread.RunJobs();
        Save(dialog!, name);
        dialog!.Close();
        await task;
    }

    private static void Save(TopLevel top, string name)
    {
        var frame = top.CaptureRenderedFrame();
        Assert.NotNull(frame);
        string dir = Path.Combine(Screenshots.Directory, "gallery");
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, name);
        frame!.Save(path, PngBitmapEncoderOptions.Default);
        Assert.True(new FileInfo(path).Length > 500, name);
    }
}
