using UzImlo.App.Services;
using UzImlo.Core;
using UzImlo.Core.Checking;
using UzImlo.Core.Orthography;

namespace UzImlo.App.Tests;

public class UserDataTests
{
    [Fact]
    public void Settings_round_trip()
    {
        var store = new UserDataStore(TestServices.NewUserDirectory());
        Assert.Equal(new AppSettings().UiLanguage, store.LoadSettings().UiLanguage); // missing file: defaults
        var s = new AppSettings { UiLanguage = "cyr", FontFamily = "Arial", FontSize = 20, StrictTypography = true, LatinOrthography = "lat26", RecentFiles = ["a.txt"] }.WithRecent("b.docx");
        store.SaveSettings(s);
        var loaded = store.LoadSettings();
        Assert.Equal(("cyr", "Arial", 20.0, true, "lat26"), (loaded.UiLanguage, loaded.FontFamily, loaded.FontSize, loaded.StrictTypography, loaded.LatinOrthography));
        Assert.Equal(["b.docx", "a.txt"], loaded.RecentFiles);
        Assert.Equal(Script.Latin26, loaded.ToCheckerOptions().LatinOrthography);
        Assert.Null(new AppSettings().ToCheckerOptions().LatinOrthography);
        Assert.Contains("\"uiLanguage\": \"cyr\"", File.ReadAllText(store.SettingsPath), StringComparison.Ordinal);
    }

    [Fact]
    public void A_settings_file_without_some_keys_keeps_the_defaults_for_them()
    {
        // settings.json exactly as UzImlo 1.0.0 wrote it: no theme, zoom or panel keys (upgrade to 1.1).
        var store = new UserDataStore(TestServices.NewUserDirectory());
        File.WriteAllText(store.SettingsPath, """
            {
              "uiLanguage": "cyr",
              "fontFamily": "Arial",
              "fontSize": 18,
              "strictTypography": false,
              "skipForeignWords": false,
              "ignoreAbbreviations": true,
              "flagLikelyTypos": true,
              "latinOrthography": "auto",
              "showErrorList": true,
              "wordWrap": true,
              "recentFiles": [ "a.txt" ],
              "windowWidth": 900,
              "windowHeight": 600,
              "windowMaximized": false
            }
            """);
        var upgraded = store.LoadSettings();
        Assert.Equal(new AppSettings { UiLanguage = "cyr", FontFamily = "Arial", FontSize = 18, SkipForeignWords = false, WindowWidth = 900, WindowHeight = 600 } with { RecentFiles = upgraded.RecentFiles }, upgraded);
        Assert.Equal(("system", 100, false, 0d), (upgraded.Theme, upgraded.ZoomPercent, upgraded.ShowIzoh, upgraded.SidePanelWidth));
        Assert.Equal(["a.txt"], upgraded.RecentFiles);

        // a hand-written file with one key, and one with nulls and nonsense values
        File.WriteAllText(store.SettingsPath, "{ \"theme\": \"dark\" }");
        var partial = store.LoadSettings();
        Assert.Equal(new AppSettings { Theme = "dark" } with { RecentFiles = partial.RecentFiles }, partial);
        Assert.Empty(partial.RecentFiles);
        Assert.True(partial is { FontSize: 16, ZoomPercent: 100, SkipForeignWords: true, ShowErrorList: true, WordWrap: true, UiLanguage: "lat95" });

        File.WriteAllText(store.SettingsPath, "{ \"theme\": null, \"uiLanguage\": null, \"fontFamily\": \"\", \"latinOrthography\": null, \"recentFiles\": null, \"zoomPercent\": 0, \"fontSize\": -3 }");
        var odd = store.LoadSettings();
        Assert.Equal(("system", "lat95", "Segoe UI", "auto", 100, 16d), (odd.Theme, odd.UiLanguage, odd.FontFamily, odd.LatinOrthography, odd.ZoomPercent, odd.FontSize));
        Assert.Empty(odd.RecentFiles);
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_window_opens_with_settings_written_by_version_1_0_0()
    {
        string dir = TestServices.NewUserDirectory();
        File.WriteAllText(new UserDataStore(dir).SettingsPath, "{ \"uiLanguage\": \"lat95\", \"fontSize\": 16, \"showErrorList\": true }");
        var window = TestServices.NewWindow(TestServices.Create(dir));
        Assert.Equal(100, window.ZoomPercent);
        Assert.Equal(16, window.Editor.FontSize);
        Assert.False(window.ViewModel!.ShowIzoh);
    }

    [Fact]
    public void A_damaged_settings_file_is_kept_aside_and_defaults_are_used()
    {
        var store = new UserDataStore(TestServices.NewUserDirectory());
        File.WriteAllText(store.SettingsPath, "{ not json");
        Assert.Equal("lat95", store.LoadSettings().UiLanguage);
        Assert.True(File.Exists(store.SettingsPath + ".bad"));
    }

    [Fact]
    public void Dictionary_and_exceptions_round_trip_as_plain_utf8()
    {
        string dir = TestServices.NewUserDirectory();
        var store = new UserDataStore(dir);
        var dictionary = new UserDictionary();
        dictionary.Add("Zarnigorbonu");
        dictionary.Add("ToshDTU");
        store.SaveDictionary(dictionary);
        var reloaded = new UserDictionary();
        store.LoadDictionary(reloaded);
        Assert.True(reloaded.Contains("zarnigorbonu"));
        Assert.Equal(2, reloaded.Count);

        var t = new Transliterator();
        t.UserExceptions.Add("Оксфорд", "Oksford");
        store.SaveExceptions(t.UserExceptions);
        var t2 = new Transliterator();
        store.LoadExceptions(t2.UserExceptions);
        Assert.Single(t2.UserExceptions.Entries);
        Assert.Contains("оксфорд\toksford", File.ReadAllText(store.ExceptionsPath), StringComparison.Ordinal); // stored lower-case; case is re-applied
        Assert.Empty(Directory.GetFiles(dir, "*.tmp"));
    }

    [Fact]
    public void Portable_edition_keeps_user_files_next_to_the_program()
    {
        string program = TestServices.NewUserDirectory();
        Assert.EndsWith("UzImlo", UserDataStore.DefaultDirectory(program), StringComparison.Ordinal);
        File.WriteAllText(Path.Combine(program, UserDataStore.PortableMarker), "portable");
        Assert.Equal(Path.Combine(program, "UserData"), UserDataStore.DefaultDirectory(program));
    }
}
