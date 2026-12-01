using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using UzImlo.App.Services;
using UzImlo.App.ViewModels;
using UzImlo.App.Views;

namespace UzImlo.App.Tests;

public class MainWindowTests
{
    private const string Sample =
        "Bu kitb juda yaxshi. Oʻzbekiston Respublikasi, Toshkent shahri.\n" +
        "Бу китоб жуда яхши, лекин меёрларга фуқоролар.\n" +
        "Бу китoб va 2026-yil.";

    private static MainWindow NewWindow()
    {
        var window = new MainWindow { DataContext = new MainViewModel(AppServices.Create()) };
        window.Show();
        return window;
    }

    [AvaloniaFact]
    public async Task Underlines_misspelled_words_after_checking()
    {
        var window = NewWindow();
        window.SetText(Sample);
        await window.CheckNowAsync();
        Assert.Equal(4, window.UnderlinedCount); // kitb, меёрларга, фуқоролар, китoб
        Assert.Equal("Xatolar: 4", window.ViewModel!.Status);
        Assert.Contains("irill", window.ViewModel.ScriptIndicator, StringComparison.Ordinal);
        Assert.Contains("otin", window.ViewModel.ScriptIndicator, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task Typing_triggers_a_debounced_check()
    {
        var window = NewWindow();
        window.SetText("Bu kitob yaxshi.");
        await window.CheckNowAsync();
        Assert.Equal(0, window.UnderlinedCount);
        window.SetText("Bu kitob yaxshi. Bu kitb.");
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (window.UnderlinedCount == 0 && DateTime.UtcNow < deadline)
        {
            await Task.Delay(50);
            Dispatcher.UIThread.RunJobs();
        }

        Assert.Equal(1, window.UnderlinedCount);
    }

    [AvaloniaFact]
    public async Task Main_window_screenshot()
    {
        var window = NewWindow();
        window.SetText(Sample);
        await window.CheckNowAsync();
        Dispatcher.UIThread.RunJobs();
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        string path = Path.Combine(Screenshots.Directory, "main-window.png");
        frame!.Save(path, Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
        Assert.True(new FileInfo(path).Length > 1000);
    }

    [Fact]
    public void Selftest_passes()
    {
        var output = new StringWriter();
        Assert.Equal(0, SelfTest.Run(output));
        Assert.Contains("selftest: OK", output.ToString(), StringComparison.Ordinal);
    }
}
