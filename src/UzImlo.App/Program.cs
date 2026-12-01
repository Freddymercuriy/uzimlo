using Avalonia;
using UzImlo.App.Services;

namespace UzImlo.App;

/// <summary>Desktop entry point.</summary>
public static class Program
{
    /// <summary>Starts the application, or runs the self-test (<c>--selftest</c>, F-22).</summary>
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Contains("--selftest", StringComparer.OrdinalIgnoreCase))
        {
            return SelfTest.Run(Console.Out);
        }

        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    /// <summary>Avalonia configuration (also used by the visual designer).</summary>
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
}
