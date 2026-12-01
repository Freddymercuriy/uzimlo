using Avalonia;
using Avalonia.Headless;

[assembly: Avalonia.Headless.AvaloniaTestApplication(typeof(UzImlo.App.Tests.TestAppBuilder))]

namespace UzImlo.App.Tests;

/// <summary>Headless Avalonia with real Skia rendering so that screenshots show the UI.</summary>
public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}

internal static class Screenshots
{
    /// <summary>Directory for screenshots: $UZIMLO_SCREENSHOT_DIR or ./screenshots under the test output.</summary>
    public static string Directory
    {
        get
        {
            string dir = Environment.GetEnvironmentVariable("UZIMLO_SCREENSHOT_DIR")
                ?? Path.Combine(AppContext.BaseDirectory, "screenshots");
            System.IO.Directory.CreateDirectory(dir);
            return dir;
        }
    }
}
