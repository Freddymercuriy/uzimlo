using UzImlo.Core.Automata;
using UzImlo.Core.Text;

namespace UzImlo.Core.Data;

/// <summary>
/// The compiled linguistic data for all scripts: one acceptor automaton per script.
/// Immutable after construction and safe to share between threads.
/// </summary>
public sealed class LanguageData
{
    private readonly Dfa?[] _acceptors = new Dfa?[4];

    /// <summary>Creates language data from per-script automata (missing scripts are allowed).</summary>
    public LanguageData(IReadOnlyDictionary<Script, Dfa> acceptors, string description)
    {
        foreach (var (script, dfa) in acceptors)
        {
            _acceptors[(int)script] = dfa;
        }

        Description = description;
    }

    /// <summary>Human-readable description (source and size of the data).</summary>
    public string Description { get; }

    /// <summary>The acceptor of a script, or null if that script has no data.</summary>
    public Dfa? Acceptor(Script script) => _acceptors[(int)script];

    /// <summary>True if the automaton of <paramref name="script"/> accepts the canonical word.</summary>
    public bool Accepts(Script script, ReadOnlySpan<char> canonicalWord) =>
        _acceptors[(int)script]?.Accepts(canonicalWord) ?? false;

    /// <summary>
    /// Builds data from plain word lists (one canonical word per line). The `lat26` list is derived
    /// from `lat95` by the official letter substitution (ADR 0003).
    /// </summary>
    public static LanguageData FromWordLists(IEnumerable<string> cyrillic, IEnumerable<string> latin95, string description)
    {
        var lat95 = latin95.Select(w => WordNormalizer.Normalize(w.Trim())).Where(w => w.Length > 0).ToList();
        var acceptors = new Dictionary<Script, Dfa>
        {
            [Script.Cyrillic] = Build(cyrillic.Select(w => WordNormalizer.Normalize(w.Trim())).Where(w => w.Length > 0), "cyr"),
            [Script.Latin95] = Build(lat95, "lat95"),
            [Script.Latin26] = Build(lat95.Select(LatinOrthography.ToLat26), "lat26"),
        };
        return new LanguageData(acceptors, description);
    }

    /// <summary>Loads the word lists in <c>{dataDir}/lexicon/mini/</c> (walking-skeleton data, M2).</summary>
    public static LanguageData LoadMini(string dataDir)
    {
        string dir = Path.Combine(dataDir, "lexicon", "mini");
        return FromWordLists(
            ReadWordList(Path.Combine(dir, "cyr.txt")),
            ReadWordList(Path.Combine(dir, "lat95.txt")),
            $"mini word lists ({dir})");
    }

    /// <summary>Locates the <c>data</c> directory next to the executable or in a parent directory.</summary>
    public static string? FindDataDirectory(string? startDirectory = null)
    {
        string? dir = startDirectory ?? AppContext.BaseDirectory;
        for (int depth = 0; dir is not null && depth < 8; depth++)
        {
            string candidate = Path.Combine(dir, "data");
            if (Directory.Exists(Path.Combine(candidate, "lexicon")))
            {
                return candidate;
            }

            dir = Path.GetDirectoryName(dir);
        }

        return null;
    }

    /// <summary>Reads a UTF-8 word list: one word per line, '#' starts a comment.</summary>
    public static IEnumerable<string> ReadWordList(string path) =>
        File.ReadLines(path)
            .Select(l => l.Split('#', 2)[0].Trim())
            .Where(l => l.Length > 0);

    private static Dfa Build(IEnumerable<string> words, string script)
    {
        var builder = new DfaBuilder();
        int count = 0;
        foreach (string w in words.Distinct(StringComparer.Ordinal))
        {
            builder.AddWord(w);
            count++;
        }

        return builder.ToMinimalDfa($"{{\"script\":\"{script}\",\"words\":{count}}}");
    }
}
