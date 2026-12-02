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
