using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using UzImlo.App.Services;
using UzImlo.App.ViewModels;
using UzImlo.App.Views;

namespace UzImlo.App;

/// <summary>The Avalonia application: composition root.</summary>
public sealed class App : Application
{
    /// <inheritdoc />
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    /// <summary>Selects the colour theme: "light", "dark", anything else follows the system.</summary>
    public static void ApplyTheme(string? theme)
    {
        if (Current is { } app)
        {
            var variant = theme switch
            {
                "light" => Avalonia.Styling.ThemeVariant.Light,
                "dark" => Avalonia.Styling.ThemeVariant.Dark,
                _ => Avalonia.Styling.ThemeVariant.Default,
            };
            if (app.RequestedThemeVariant != variant)
            {
                app.RequestedThemeVariant = variant;
            }
        }
    }

    /// <inheritdoc />
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var services = AppServices.Create();
            var window = new MainWindow { DataContext = new MainViewModel(services) };
            desktop.MainWindow = window;
            string[] args = desktop.Args ?? [];
            int measure = Array.IndexOf(args, "--measure-startup");
            string? report = measure >= 0 && measure + 1 < args.Length ? args[measure + 1] : null;
            string? file = args.Where((a, i) => i != measure + 1 || measure < 0).FirstOrDefault(a => !a.StartsWith('-') && File.Exists(a));
            window.Opened += async (_, _) =>
            {
                if (file is not null)
                {
                    await window.OpenAsync(file).ConfigureAwait(true);
                }
                else
                {
                    await window.CheckNowAsync().ConfigureAwait(true);
                }

                if (report is not null)
                {
                    // Cold start (Q-09): process start → window shown and first check done.
                    using var p = System.Diagnostics.Process.GetCurrentProcess();
                    double ms = (DateTime.Now - p.StartTime).TotalMilliseconds;
                    File.WriteAllText(report, string.Create(System.Globalization.CultureInfo.InvariantCulture,
                        $"startup_ms={ms:F0}\nworking_set_mb={p.WorkingSet64 / 1048576}\ndata_load_ms={services.LoadTime.TotalMilliseconds:F0}\nbackdrop={window.ActualTransparencyLevel}\ntheme={window.ActualThemeVariant}\n"));
                    desktop.Shutdown();
                }
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
