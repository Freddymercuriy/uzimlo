using UzImlo.App.Services;
using UzImlo.App.ViewModels;
using UzImlo.App.Views;
using UzImlo.Core.Data;
using UzImlo.Core.Suggestions;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace UzImlo.App.Tests;

/// <summary>Language data loaded once; every test gets its own services and user directory.</summary>
internal static class TestServices
{
    private static readonly Lazy<(string Dir, LanguageData Data, FrequencyTable? Frequencies)> Shared = new(() =>
    {
        string dir = LanguageData.FindDataDirectory() ?? throw new DirectoryNotFoundException("data");
        return (dir, LanguageData.Load(dir), FrequencyTable.Load(Path.Combine(dir, "frequency")));
    });

    public static string NewUserDirectory() => Directory.CreateTempSubdirectory("uzimlo-app-test").FullName;

    public static AppServices Create(string? userDirectory = null)
    {
        var (dir, data, freq) = Shared.Value;
        return AppServices.Create(dir, data, freq, new UserDataStore(userDirectory ?? NewUserDirectory()));
    }

    public static MainWindow NewWindow(AppServices? services = null)
    {
        Localization.Localizer.Instance.SetLanguage("lat95");
        var window = new MainWindow { DataContext = new MainViewModel(services ?? Create()) };
        window.Show();
        return window;
    }
}
