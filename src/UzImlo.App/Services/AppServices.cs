using System.Diagnostics;
using UzImlo.Core;
using UzImlo.Core.Checking;
using UzImlo.Core.Data;
using UzImlo.Core.Morphology;
using UzImlo.Core.Orthography;
using UzImlo.Core.Suggestions;

namespace UzImlo.App.Services;

/// <summary>
/// Extension point for a future licence check (N-04). v1.0 has no licensing: <see cref="Open"/>
/// allows everything. A gate would be passed to <see cref="AppServices.Create"/> and nowhere else.
/// </summary>
public interface ILicenseGate
{
    /// <summary>True if the application may run with full functionality.</summary>
    bool IsAllowed { get; }
}

/// <summary>The licence gate of v1.0: no restrictions.</summary>
public sealed class OpenLicenseGate : ILicenseGate
{
    /// <summary>The single instance.</summary>
    public static readonly OpenLicenseGate Open = new();

    /// <inheritdoc />
    public bool IsAllowed => true;
}

/// <summary>
/// Shared services created once at start-up (composition root): language data, checker,
/// suggester, transliterator with the user's exceptions, Izoh analyser (loaded in the background),
/// user files. Nothing here uses the network (F-11).
/// </summary>
public sealed class AppServices
{
    private readonly Lazy<Task<WordExplainer?>> _explainer;

    private AppServices(string dataDirectory, LanguageData data, FrequencyTable? frequencies, UserDataStore store, ILicenseGate gate, TimeSpan loadTime)
    {
        DataDirectory = dataDirectory;
        Data = data;
        Frequencies = frequencies;
        Store = store;
        License = gate;
        LoadTime = loadTime;
        Settings = store.LoadSettings();
        Checker = new SpellChecker(data, null, frequencies);
        store.LoadDictionary(Checker.UserDictionary);
        Incremental = new IncrementalChecker(Checker);
        Suggester = new Suggester(data, frequencies);
        Transliterator = new Transliterator().UseLexicon(data.Acceptor(Script.Cyrillic), frequencies);
        store.LoadExceptions(Transliterator.UserExceptions);
        _explainer = new(() => Task.Run(CreateExplainer));
    }

    /// <summary>Directory of the language data.</summary>
    public string DataDirectory { get; }

    /// <summary>Compiled linguistic data.</summary>
    public LanguageData Data { get; }

    /// <summary>Corpus word frequencies (null if not shipped).</summary>
    public FrequencyTable? Frequencies { get; }

    /// <summary>The spell checker (thread-safe); owns the personal dictionary.</summary>
    public SpellChecker Checker { get; }

    /// <summary>Paragraph-cached checking for the editor.</summary>
    public IncrementalChecker Incremental { get; }

    /// <summary>Suggestions.</summary>
    public Suggester Suggester { get; }

    /// <summary>Transliterator with the lexicon and the user's exceptions.</summary>
    public Transliterator Transliterator { get; }

    /// <summary>User files.</summary>
    public UserDataStore Store { get; }

    /// <summary>Licence gate (N-04).</summary>
    public ILicenseGate License { get; }

    /// <summary>Time taken to load the language data.</summary>
    public TimeSpan LoadTime { get; }

    /// <summary>Current settings (replace with <see cref="UpdateSettings"/>).</summary>
    public AppSettings Settings { get; private set; }

    /// <summary>The Izoh explainer; built in the background on first use (null if the sources are missing).</summary>
    public Task<WordExplainer?> Explainer => _explainer.Value;

    /// <summary>
    /// Loads everything from the data directory next to the executable. User files go to
    /// <paramref name="userDataDirectory"/> (default: <see cref="UserDataStore.DefaultDirectory"/>);
    /// automata compiled on this machine are cached under it (none are compiled when the shipped
    /// precompiled ones match the data).
    /// </summary>
    public static AppServices Create(string? userDataDirectory = null, ILicenseGate? gate = null)
    {
        var sw = Stopwatch.StartNew();
        string dataDir = LanguageData.FindDataDirectory()
            ?? throw new DirectoryNotFoundException("UzImlo data directory not found next to the executable.");
        var store = new UserDataStore(userDataDirectory ?? UserDataStore.DefaultDirectory());
        string cache = userDataDirectory is null ? Path.Combine(store.Directory, "cache") : LanguageData.DefaultCacheDirectory();
        var data = LanguageData.Load(dataDir, cache);
        var frequencies = FrequencyTable.Load(Path.Combine(dataDir, "frequency"));
        return new AppServices(dataDir, data, frequencies, store, gate ?? OpenLicenseGate.Open, sw.Elapsed);
    }

    /// <summary>Creates services over already loaded data (tests: one load, many isolated sessions).</summary>
    internal static AppServices Create(string dataDirectory, LanguageData data, FrequencyTable? frequencies, UserDataStore store) =>
        new(dataDirectory, data, frequencies, store, OpenLicenseGate.Open, TimeSpan.Zero);

    /// <summary>Stores new settings and saves them.</summary>
    public void UpdateSettings(AppSettings settings)
    {
        Settings = settings;
        try
        {
            Store.SaveSettings(settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Trace.WriteLine($"UzImlo: settings not saved: {ex.Message}");
        }

        Incremental.Invalidate();
    }

    /// <summary>Saves the personal dictionary and re-checks.</summary>
    public void SaveDictionary()
    {
        try
        {
            Store.SaveDictionary(Checker.UserDictionary);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Trace.WriteLine($"UzImlo: dictionary not saved: {ex.Message}");
        }
    }

    /// <summary>Saves the transliteration exceptions.</summary>
    public void SaveExceptions()
    {
        try
        {
            Store.SaveExceptions(Transliterator.UserExceptions);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Trace.WriteLine($"UzImlo: exceptions not saved: {ex.Message}");
        }
    }

    private WordExplainer? CreateExplainer()
    {
        var sources = DataSources.Find(DataDirectory);
        if (sources is null)
        {
            return null;
        }

        var analyzer = new MorphAnalyzer(sources.ReadGrammar(), sources.ReadEntries());
        return new WordExplainer(analyzer, Transliterator, GlossTable.Load(Path.Combine(DataDirectory, "izoh", "glosses-en.tsv")));
    }
}
