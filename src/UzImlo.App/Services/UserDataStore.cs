using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using UzImlo.Core;
using UzImlo.Core.Checking;
using UzImlo.Core.Orthography;

namespace UzImlo.App.Services;

/// <summary>User settings (F-20), stored as <c>settings.json</c>.</summary>
public sealed record AppSettings
{
    /// <summary>Interface language: lat95, lat26, cyr or en.</summary>
    public string UiLanguage { get; set; } = "lat95";

    /// <summary>Editor font family.</summary>
    public string FontFamily { get; set; } = "Segoe UI";

    /// <summary>Editor font size in device-independent pixels.</summary>
    public double FontSize { get; set; } = 16;

    /// <summary>Report non-canonical apostrophes (F-15).</summary>
    public bool StrictTypography { get; set; }

    /// <summary>Skip clearly Russian or English words (F-17).</summary>
    public bool SkipForeignWords { get; set; } = true;

    /// <summary>Do not check abbreviations.</summary>
    public bool IgnoreAbbreviations { get; set; } = true;

    /// <summary>Flag rare words that are probably typos of frequent ones.</summary>
    public bool FlagLikelyTypos { get; set; } = true;

    /// <summary>Latin orthography of documents: auto, lat95 or lat26.</summary>
    public string LatinOrthography { get; set; } = "auto";

    /// <summary>Colour theme: system (follow the OS), light or dark.</summary>
    public string Theme { get; set; } = "system";

    /// <summary>Editor zoom in percent (50–300); the font size itself is not changed by zooming.</summary>
    public int ZoomPercent { get; set; } = 100;

    /// <summary>Show the error list panel.</summary>
    public bool ShowErrorList { get; set; } = true;

    /// <summary>Show the Izoh panel.</summary>
    public bool ShowIzoh { get; set; }

    /// <summary>Error list collapsed to its header.</summary>
    public bool ErrorListCollapsed { get; set; }

    /// <summary>Izoh panel collapsed to its header.</summary>
    public bool IzohCollapsed { get; set; }

    /// <summary>Width of the side panel (0 = default).</summary>
    public double SidePanelWidth { get; set; }

    /// <summary>Wrap long lines.</summary>
    public bool WordWrap { get; set; } = true;

    /// <summary>Recently opened files, newest first.</summary>
    public IReadOnlyList<string> RecentFiles { get; set; } = [];

    /// <summary>Main window width (0 = default).</summary>
    public double WindowWidth { get; set; }

    /// <summary>Main window height (0 = default).</summary>
    public double WindowHeight { get; set; }

    /// <summary>Main window maximised.</summary>
    public bool WindowMaximized { get; set; }

    /// <summary>
    /// The same settings with every value in its valid range: a file written by an older version or
    /// edited by hand may lack keys, hold nulls or hold values the program cannot use.
    /// </summary>
    public AppSettings Normalized() => this with
    {
        UiLanguage = UiLanguage is "lat95" or "lat26" or "cyr" or "en" ? UiLanguage : "lat95",
        FontFamily = string.IsNullOrWhiteSpace(FontFamily) ? "Segoe UI" : FontFamily,
        FontSize = FontSize is >= 8 and <= 72 ? FontSize : 16,
        LatinOrthography = LatinOrthography is "auto" or "lat95" or "lat26" ? LatinOrthography : "auto",
        Theme = Theme is "system" or "light" or "dark" ? Theme : "system",
        ZoomPercent = ZoomPercent is >= 50 and <= 300 ? ZoomPercent : 100,
        SidePanelWidth = SidePanelWidth is > 0 and < 10_000 ? SidePanelWidth : 0,
        WindowWidth = WindowWidth is > 0 and < 100_000 ? WindowWidth : 0,
        WindowHeight = WindowHeight is > 0 and < 100_000 ? WindowHeight : 0,
        RecentFiles = RecentFiles is null ? [] : [.. RecentFiles.Where(f => !string.IsNullOrWhiteSpace(f)).Take(8)],
    };

    /// <summary>The checker options these settings select.</summary>
    public CheckerOptions ToCheckerOptions() => new()
    {
        StrictTypography = StrictTypography,
        SkipForeignWords = SkipForeignWords,
        IgnoreAbbreviations = IgnoreAbbreviations,
        FlagLikelyTypos = FlagLikelyTypos,
        LatinOrthography = LatinOrthography switch
        {
            "lat95" => Script.Latin95,
            "lat26" => Script.Latin26,
            _ => null,
        },
    };

    /// <summary>Adds <paramref name="path"/> to the front of the recent files (at most 8).</summary>
    public AppSettings WithRecent(string path) => this with
    {
        RecentFiles = [path, .. RecentFiles.Where(p => !string.Equals(p, path, StringComparison.OrdinalIgnoreCase)).Take(7)],
    };
}

/// <summary>Source-generated JSON for <see cref="AppSettings"/> (no reflection).</summary>
[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(AppSettings))]
internal sealed partial class SettingsJson : JsonSerializerContext;

/// <summary>
/// The user's files (F-20): <c>settings.json</c>, <c>dictionary.txt</c> (one word per line) and
/// <c>exceptions.tsv</c> (Cyrillic TAB Latin), all plain UTF-8 under <c>%APPDATA%\UzImlo</c>
/// (<c>~/.config/UzImlo</c> elsewhere), or <c>UserData\</c> next to the program in the portable
/// edition. Writes are atomic; unreadable files are kept aside as <c>*.bad</c>, never lost.
/// </summary>
public sealed class UserDataStore
{
    /// <summary>Marker file that makes an installation portable.</summary>
    public const string PortableMarker = "portable.txt";

    /// <summary>Creates a store in <paramref name="directory"/>.</summary>
    public UserDataStore(string directory) => Directory = directory;

    /// <summary>The data directory.</summary>
    public string Directory { get; }

    /// <summary>Settings file.</summary>
    public string SettingsPath => Path.Combine(Directory, "settings.json");

    /// <summary>Personal dictionary file.</summary>
    public string DictionaryPath => Path.Combine(Directory, "dictionary.txt");

    /// <summary>Transliteration exceptions file.</summary>
    public string ExceptionsPath => Path.Combine(Directory, "exceptions.tsv");

    /// <summary>
    /// The default directory: <c>UserData</c> next to the program when <see cref="PortableMarker"/>
    /// exists there and is writable, otherwise the per-user application data folder.
    /// </summary>
    public static string DefaultDirectory(string? programDirectory = null)
    {
        programDirectory ??= AppContext.BaseDirectory;
        if (File.Exists(Path.Combine(programDirectory, PortableMarker)))
        {
            string portable = Path.Combine(programDirectory, "UserData");
            if (IsWritable(portable))
            {
                return portable;
            }
        }

        string root = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create);
        if (string.IsNullOrEmpty(root))
        {
            root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config");
        }

        return Path.Combine(root, "UzImlo");
    }

    /// <summary>Reads the settings; defaults when the file is missing or unreadable.</summary>
    public AppSettings LoadSettings()
    {
        if (!File.Exists(SettingsPath))
        {
            return new AppSettings();
        }

        try
        {
            // Properties have setters (not init) on purpose: the source-generated reader then starts
            // from new AppSettings() and assigns only the keys present in the file, so a file from an
            // older version keeps the defaults of settings it does not know.
            return (JsonSerializer.Deserialize(File.ReadAllText(SettingsPath, Encoding.UTF8), SettingsJson.Default.AppSettings) ?? new AppSettings()).Normalized();
        }
        catch (JsonException)
        {
            KeepAside(SettingsPath);
            return new AppSettings();
        }
    }

    /// <summary>Writes the settings.</summary>
    public void SaveSettings(AppSettings settings) =>
        WriteAtomic(SettingsPath, JsonSerializer.Serialize(settings, SettingsJson.Default.AppSettings));

    /// <summary>Loads the personal dictionary into <paramref name="dictionary"/>.</summary>
    public void LoadDictionary(UserDictionary dictionary) => dictionary.Load(DictionaryPath);

    /// <summary>Saves the personal dictionary.</summary>
    public void SaveDictionary(UserDictionary dictionary) =>
        WriteAtomic(DictionaryPath, string.Join("\n", dictionary.Words) + (dictionary.Count > 0 ? "\n" : string.Empty));

    /// <summary>Loads the user's transliteration exceptions into <paramref name="exceptions"/>.</summary>
    public void LoadExceptions(ExceptionList exceptions)
    {
        if (!File.Exists(ExceptionsPath))
        {
            return;
        }

        try
        {
            using var r = new StreamReader(ExceptionsPath, Encoding.UTF8);
            exceptions.ReplaceAll(ExceptionList.ReadTsv(r).ToList());
        }
        catch (InvalidDataException)
        {
            KeepAside(ExceptionsPath);
        }
    }

    /// <summary>Saves the user's transliteration exceptions.</summary>
    public void SaveExceptions(ExceptionList exceptions)
    {
        using var w = new StringWriter();
        exceptions.WriteTsv(w);
        WriteAtomic(ExceptionsPath, w.ToString());
    }

    private void WriteAtomic(string path, string content)
    {
        System.IO.Directory.CreateDirectory(Directory);
        string temp = path + ".tmp";
        File.WriteAllText(temp, content, new UTF8Encoding(false));
        File.Move(temp, path, overwrite: true);
    }

    private static void KeepAside(string path)
    {
        try
        {
            File.Move(path, path + ".bad", overwrite: true);
        }
        catch (IOException)
        {
            // Leave the file where it is; defaults are used this session.
        }
    }

    private static bool IsWritable(string directory)
    {
        try
        {
            System.IO.Directory.CreateDirectory(directory);
            string probe = Path.Combine(directory, ".write-test");
            File.WriteAllText(probe, string.Empty);
            File.Delete(probe);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
}
