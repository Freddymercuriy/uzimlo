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
}
