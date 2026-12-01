using UzImlo.Core.Checking;
using UzImlo.Core.Data;

namespace UzImlo.Core.Tests;

/// <summary>Shared, lazily loaded test data (the repository's data/ directory).</summary>
internal static class TestData
{
    private static readonly Lazy<LanguageData> MiniData = new(() =>
        LanguageData.LoadMini(DataDirectory));

    public static string DataDirectory =>
        LanguageData.FindDataDirectory() ?? throw new DirectoryNotFoundException("data/ not found above the test directory");

    public static LanguageData Mini => MiniData.Value;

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
