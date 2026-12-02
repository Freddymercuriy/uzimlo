using UzImlo.Core.Checking;
using UzImlo.Core.Data;
using UzImlo.Core.Morphology;

namespace UzImlo.Core.Tests;

/// <summary>Shared, lazily loaded test data (the repository's data/ directory).</summary>
internal static class TestData
{
    private static readonly Lazy<LanguageData> MiniData = new(() =>
        LanguageData.LoadMini(DataDirectory));

    public static string DataDirectory =>
        LanguageData.FindDataDirectory() ?? throw new DirectoryNotFoundException("data/ not found above the test directory");

    private static readonly Lazy<LanguageData> FullData = new(() => LanguageData.Load(DataDirectory));

    private static readonly Lazy<DataSources> SourceData = new(() =>
        DataSources.Find(DataDirectory) ?? throw new DirectoryNotFoundException("lexicon sources not found"));

    private static readonly Lazy<MorphAnalyzer> AnalyzerData = new(() =>
        new MorphAnalyzer(SourceData.Value.ReadGrammar(), SourceData.Value.ReadEntries()));

    private static readonly Lazy<Suggestions.FrequencyTable?> FrequencyData = new(() =>
        Suggestions.FrequencyTable.Load(Path.Combine(DataDirectory, "frequency")));

    public static LanguageData Mini => MiniData.Value;

    /// <summary>Corpus word frequencies (data/frequency).</summary>
    public static Suggestions.FrequencyTable? Frequencies => FrequencyData.Value;

    /// <summary>The full compiled data (compiled on first use into the cache).</summary>
    public static LanguageData Full => FullData.Value;

    /// <summary>Grammar and lexicon sources.</summary>
    public static DataSources Sources => SourceData.Value;

    /// <summary>The analyser over the full lexicon.</summary>
    public static MorphAnalyzer Analyzer => AnalyzerData.Value;

    public static SpellChecker NewChecker() => new(Mini);

    /// <summary>Absolute path of a file in the repository (tests/golden/…).</summary>
    public static string RepoFile(string relative) =>
        Path.Combine(Path.GetDirectoryName(DataDirectory)!, relative);

    /// <summary>Reads a TSV file, skipping comments and blank lines.</summary>
    public static IEnumerable<string[]> ReadTsv(string relative) =>
        File.ReadLines(RepoFile(relative))
            .Where(l => l.Length > 0 && l[0] != '#')
            .Select(l => l.Split('\t'));
}
