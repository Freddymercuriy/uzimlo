using UzImlo.Core.Checking;
using UzImlo.Core.Data;

namespace UzImlo.App.Services;

/// <summary>
/// Shared services created once at start-up (composition root). A future licence gate (N-04)
/// would be added here and nowhere else.
/// </summary>
public sealed class AppServices
{
    private AppServices(LanguageData data, SpellChecker checker)
    {
        Data = data;
        Checker = checker;
    }

    /// <summary>Compiled linguistic data.</summary>
    public LanguageData Data { get; }

    /// <summary>The spell checker (thread-safe).</summary>
    public SpellChecker Checker { get; }

    /// <summary>Loads the data shipped next to the executable.</summary>
    public static AppServices Create()
    {
        string dataDir = LanguageData.FindDataDirectory()
            ?? throw new DirectoryNotFoundException("UzImlo data directory not found next to the executable.");
        var data = LanguageData.LoadMini(dataDir);
        return new AppServices(data, new SpellChecker(data));
    }
}
