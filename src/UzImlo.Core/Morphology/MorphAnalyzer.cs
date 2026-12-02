using UzImlo.Core.Text;

namespace UzImlo.Core.Morphology;

/// <summary>One suffix of an analysis.</summary>
/// <param name="Tag">Grammatical tag from the grammar (PL, P1SG, LOC …).</param>
/// <param name="Text">Suffix text in `lat95` as it appears in the word.</param>
public sealed record Morph(string Tag, string Text);

/// <summary>One analysis of a word: a lexicon entry, its surface stem and the suffix chain.</summary>
/// <param name="Entry">The lexicon entry (lemma, class).</param>
/// <param name="Stem">The stem as it appears in the word (`lat95`; may be an alternate form: tilag-, burn-).</param>
/// <param name="Suffixes">Suffixes in order.</param>
public sealed record WordAnalysis(LexiconEntry Entry, string Stem, IReadOnlyList<Morph> Suffixes)
{
    /// <summary>The word split into morphs: <c>kitob+lar+imiz+da</c>.</summary>
    public string Segmented => Stem + string.Concat(Suffixes.Select(s => "+" + s.Text));
}

/// <summary>
/// Morphological analyser for Izoh (F-09): splits a `lat95` word into a lexicon stem and a suffix
/// chain by backtracking over the same grammar and stem variants the compiler uses, so that every
/// form the acceptor accepts has at least one analysis. Immutable and thread-safe after construction.
/// </summary>
public sealed class MorphAnalyzer
{
    private const int MaxAnalyses = 16;
    private readonly MorphGrammar _grammar;
    private readonly Dictionary<string, List<StemRef>> _stems = new(StringComparer.Ordinal);

    /// <summary>Indexes the stem variants of <paramref name="entries"/>.</summary>
    public MorphAnalyzer(MorphGrammar grammar, IEnumerable<LexiconEntry> entries)
    {
        _grammar = grammar;
        foreach (var entry in entries)
        {
            if (!grammar.Contains(entry.Class))
            {
                continue;
            }

            Add(entry, grammar.IndexOf(entry.Class));
            if (entry.Class == "NP" && grammar.Contains("NPL"))
            {
                // Lower-case demonyms in -lik (toshkentlik), as in the compiler.
                var lower = entry with { Lemma = entry.Lemma.ToLowerInvariant(), Cyrillic = entry.Cyrillic?.ToLowerInvariant(), Class = "NPL" };
                Add(lower, grammar.IndexOf("NPL"));
            }
        }
    }

    /// <summary>Number of indexed stem surfaces.</summary>
    public int SurfaceCount => _stems.Count;

    /// <summary>
    /// All analyses of <paramref name="word"/> (`lat95`, any case and apostrophe variant), simplest
    /// first (fewest suffixes); empty if the word is not in the lexicon. <paramref name="script"/> is
    /// the script the word was written in (edges marked for one script, such as Cyrillic -у/-ю).
    /// </summary>
    public IReadOnlyList<WordAnalysis> Analyze(string word, Script script = Script.Latin95)
    {
        string canonical = WordNormalizer.Normalize(word);
        if (canonical.Length == 0)
        {
            return [];
        }

        string lower = canonical.ToLowerInvariant();
        string title = string.Concat(char.ToUpperInvariant(lower[0]).ToString(), lower.AsSpan(1));
        var results = new List<WordAnalysis>();
        foreach (string form in lower == title ? new[] { lower } : new[] { lower, title })
        {
            for (int i = 1; i <= form.Length; i++)
            {
                if (!_stems.TryGetValue(form[..i], out var refs))
                {
                    continue;
                }

                foreach (var r in refs)
                {
                    var ctx = Phonology.ContextOf(r.Surface.ToLowerInvariant());
                    Parse(form, i, r.Class, ctx, r.Rule, r, [], results, script);
                }
            }
        }

        return results
            .DistinctBy(a => (a.Entry.Lemma, a.Entry.Class, a.Segmented, string.Join(",", a.Suffixes.Select(s => s.Tag))))
            .OrderBy(a => a.Suffixes.Count)
            .ThenBy(a => ClassRank(a.Entry.Class))
            .ThenByDescending(a => a.Stem.Length)
            .Take(MaxAnalyses)
            .ToList();
    }

    private void Add(LexiconEntry entry, int cls)
    {
        foreach (var (surface, rule, _) in StemVariants.Of(entry))
        {
            if (!_stems.TryGetValue(surface, out var list))
            {
                list = [];
                _stems[surface] = list;
            }

            list.Add(new StemRef(entry, surface, cls, rule));
        }
    }

    private void Parse(string word, int pos, int cls, PhonContext ctx, FirstRule rule, StemRef stem, List<Morph> chain, List<WordAnalysis> results, Script script)
    {
        if (results.Count >= MaxAnalyses * 4)
        {
            return;
        }

        if (pos == word.Length)
        {
            if (rule.AllowsEnd && _grammar.IsFinalClosure(cls))
            {
                results.Add(new WordAnalysis(stem.Entry, stem.Surface, [.. chain]));
            }

            return;
        }

        foreach (int c in _grammar.EpsilonClosures[cls])
        {
            foreach (var edge in _grammar.Classes[c].Edges)
            {
                if (edge.IsEmpty || !edge.AppliesTo(script))
                {
                    continue;
                }

                var a = edge.Select(ctx);
                if (a is null || !rule.Allows(edge, a))
                {
                    continue;
                }

                if (edge.AlternatesKq && Phonology.AlternateKq(a.Text) is { } altText)
                {
                    Try(altText, FirstRule.None with { RequireAlt = true });
                    Try(a.Text, FirstRule.None with { ForbidAlt = true });
                }
                else
                {
                    Try(a.Text, FirstRule.None);
                }

                void Try(string text, FirstRule next)
                {
                    if (pos + text.Length <= word.Length && string.CompareOrdinal(word, pos, text, 0, text.Length) == 0)
                    {
                        chain.Add(new Morph(edge.Tag, text));
                        Parse(word, pos + text.Length, edge.Target, Phonology.ContextOf(text), next, stem, chain, results, script);
                        chain.RemoveAt(chain.Count - 1);
                    }
                }
            }
        }
    }

    private static int ClassRank(string cls) => cls switch
    {
        "N" or "NL" => 0,
        "V" => 1,
        "A" => 2,
        "ADV" => 3,
        "NUM" => 4,
        "NP" => 5,
        "W" => 6,
        _ => 7,
    };

    private readonly record struct StemRef(LexiconEntry Entry, string Surface, int Class, FirstRule Rule);
}

/// <summary>
/// Uzbek and English descriptions of stem classes and suffix tags (<c>data/morphology/tags.tsv</c>,
/// embedded). Uzbek text is `lat95`; callers convert it to the interface script.
/// </summary>
public sealed class MorphDescriptions
{
    private static readonly Lazy<MorphDescriptions> Embedded = new(Load);
    private readonly Dictionary<(string Tag, string Text), (string Uz, string En)> _rows = [];

    private MorphDescriptions()
    {
    }

    /// <summary>The descriptions shipped with UzImlo.</summary>
    public static MorphDescriptions Default => Embedded.Value;

    /// <summary>Description of a stem class (N → ot / noun); the class name itself if unknown.</summary>
    public (string Uz, string En) OfClass(string cls) =>
        _rows.TryGetValue(("@" + cls, "*"), out var d) ? d : (cls, cls);

    /// <summary>Description of a suffix; tries the exact text, its unalternated form, then any text.</summary>
    public (string Uz, string En) OfSuffix(Morph morph)
    {
        if (_rows.TryGetValue((morph.Tag, morph.Text), out var d))
        {
            return d;
        }

        string unalternated = morph.Text.EndsWith("gʻ", StringComparison.Ordinal) ? morph.Text[..^2] + "q"
            : morph.Text.EndsWith('g') ? morph.Text[..^1] + "k" : morph.Text;
        if (_rows.TryGetValue((morph.Tag, unalternated), out d) || _rows.TryGetValue((morph.Tag, "*"), out d))
        {
            return d;
        }

        return (morph.Tag, morph.Tag);
    }

    private static MorphDescriptions Load()
    {
        var result = new MorphDescriptions();
        using var stream = typeof(MorphDescriptions).Assembly.GetManifestResourceStream("UzImlo.Morphology.tags.tsv")
            ?? throw new InvalidDataException("Embedded morphology descriptions missing.");
        using var reader = new StreamReader(stream);
        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            string[] c = line.Split('\t');
            if (c.Length >= 4)
            {
                result._rows[(c[0], WordNormalizer.Normalize(c[1]))] = (c[2], c[3]);
            }
        }

        return result;
    }
}
