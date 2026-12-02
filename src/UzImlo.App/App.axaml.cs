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

    /// <inheritdoc />
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var services = AppServices.Create();
            var window = new MainWindow { DataContext = new MainViewModel(services) };
            desktop.MainWindow = window;
            string? file = desktop.Args?.FirstOrDefault(a => !a.StartsWith('-') && File.Exists(a));
            if (file is not null)
            {
                window.Opened += async (_, _) => await window.OpenAsync(file).ConfigureAwait(true);
            }
            else
            {
                window.Opened += async (_, _) => await window.CheckNowAsync().ConfigureAwait(true);
            }
        }

        base.OnFrameworkInitializationCompleted();
    }
}
