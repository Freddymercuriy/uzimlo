using System.Globalization;
using UzImlo.Core.Orthography;
using UzImlo.Core.Text;

namespace UzImlo.Core.Morphology;

/// <summary>A suffix of an explained word, in the word's script, with its description.</summary>
/// <param name="Text">Suffix as written in the word's script.</param>
/// <param name="Tag">Grammatical tag.</param>
/// <param name="Uzbek">Description in Uzbek (`lat95`).</param>
/// <param name="English">Description in English.</param>
public sealed record ExplainedSuffix(string Text, string Tag, string Uzbek, string English);

/// <summary>One reading of a word for Izoh (F-09).</summary>
/// <param name="Lemma">Dictionary form in the word's script (verbs with -moq).</param>
/// <param name="Class">Stem class (N, V, A …).</param>
/// <param name="ClassUzbek">Part of speech in Uzbek (`lat95`).</param>
/// <param name="ClassEnglish">Part of speech in English.</param>
/// <param name="Segmented">The word split into morphs in its script: <c>kitob + lar + imiz + da</c>.</param>
/// <param name="Suffixes">The suffixes with descriptions.</param>
/// <param name="Gloss">English gloss of the lemma from the attributed glossary, if any.</param>
public sealed record WordReading(string Lemma, string Class, string ClassUzbek, string ClassEnglish, string Segmented, IReadOnlyList<ExplainedSuffix> Suffixes, string? Gloss);

/// <summary>Result of <see cref="WordExplainer.Explain"/>.</summary>
/// <param name="Word">The word as given.</param>
/// <param name="Script">Script of the word.</param>
/// <param name="Readings">Readings, simplest first; empty if the word is unknown.</param>
public sealed record WordExplanation(string Word, Script Script, IReadOnlyList<WordReading> Readings);

/// <summary>
/// Izoh (F-09): explains a word in any script — lemma, part of speech, suffix breakdown with
/// descriptions — and adds an English gloss of the lemma when the glossary has one. Words are
/// analysed in `lat95` (Cyrillic → `lat95` is exact) and shown in their own script. Thread-safe.
/// </summary>
public sealed class WordExplainer
{
    private const int MaxReadings = 6;
    private readonly MorphAnalyzer _analyzer;
    private readonly Transliterator _translit;
    private readonly GlossTable? _glosses;
    private readonly MorphDescriptions _descriptions = MorphDescriptions.Default;

    /// <summary>Creates an explainer.</summary>
    public WordExplainer(MorphAnalyzer analyzer, Transliterator translit, GlossTable? glosses = null)
    {
        _analyzer = analyzer;
        _translit = translit;
        _glosses = glosses;
    }

    /// <summary>Explains <paramref name="word"/>; the script is detected unless given.</summary>
    public WordExplanation Explain(string word, Script script = Script.Unknown)
    {
        string trimmed = word.Trim();
        if (script == Script.Unknown)
        {
            script = ScriptDetector.DetectWord(trimmed);
        }

        string lat95 = script switch
        {
            Script.Cyrillic => _translit.ConvertWord(trimmed, Script.Cyrillic, Script.Latin95),
            Script.Latin26 => LatinOrthography.ToLat95(trimmed),
            _ => trimmed,
        };

        var analyses = _analyzer.Analyze(lat95, script == Script.Unknown ? Script.Latin95 : script);
        if (analyses.Count == 0 && lat95.Contains('-', StringComparison.Ordinal))
        {
            // Hyphenated pair (asta-sekin): explain the first part that is known.
            foreach (string part in lat95.Split('-', StringSplitOptions.RemoveEmptyEntries))
            {
                analyses = _analyzer.Analyze(part, script == Script.Unknown ? Script.Latin95 : script);
                if (analyses.Count > 0)
                {
                    break;
                }
            }
        }

        var readings = analyses
            .Select(a => Reading(a, script == Script.Unknown ? Script.Latin95 : script))
            .DistinctBy(r => (r.Lemma, r.Class, r.Segmented))
            .Take(MaxReadings)
            .ToList();
        return new WordExplanation(word, script, readings);
    }

    private WordReading Reading(WordAnalysis a, Script script)
    {
        var (clsUz, clsEn) = _descriptions.OfClass(a.Entry.Class);
        string lemma = a.Entry.Class.StartsWith('V') ? a.Entry.Lemma + "moq" : a.Entry.Lemma;
        string lemmaShown = script == Script.Cyrillic && a.Entry.Cyrillic is { } cyr
            ? (a.Entry.Class.StartsWith('V') ? cyr + "моқ" : cyr)
            : Convert(lemma, script);
        var suffixes = a.Suffixes
            .Select(m =>
            {
                var (uz, en) = _descriptions.OfSuffix(m);
                return new ExplainedSuffix(Convert(m.Text, script), m.Tag, uz, en);
            })
            .ToList();
        string stem = script == Script.Cyrillic && a.Entry.Cyrillic is { } c && a.Stem == a.Entry.Lemma ? c : Convert(a.Stem, script);
        if (script == Script.Cyrillic && suffixes.Count > 0 && stem.Length > 1 && stem[^1] == 'ь')
        {
            stem = stem[..^1]; // ь is dropped before a suffix: медаль + лар → медаллар
        }

        string segmented = string.Join(" + ", new[] { stem }.Concat(suffixes.Select(s => s.Text)));
        return new WordReading(lemmaShown, a.Entry.Class, clsUz, clsEn, segmented, suffixes, _glosses?.Find(a.Entry.Lemma, a.Entry.Class));
    }

    private string Convert(string lat95, Script script) => script switch
    {
        Script.Cyrillic => _translit.ConvertWord(lat95, Script.Latin95, Script.Cyrillic),
        Script.Latin26 => LatinOrthography.ToLat26(lat95),
        _ => lat95,
    };
}

/// <summary>
/// English glosses of lemmas (<c>data/izoh/glosses-en.tsv</c>: lemma TAB class TAB gloss), a
/// separately licensed data file (CC BY-SA 4.0, English Wiktionary; see its header).
/// </summary>
public sealed class GlossTable
{
    private readonly Dictionary<(string Lemma, string Family), string> _glosses = [];

    /// <summary>Number of glosses.</summary>
    public int Count => _glosses.Count;

    /// <summary>The gloss of <paramref name="lemma"/> in class <paramref name="cls"/>, or null.</summary>
    public string? Find(string lemma, string cls) =>
        _glosses.GetValueOrDefault((lemma, Family(cls))) ?? _glosses.GetValueOrDefault((lemma.ToLowerInvariant(), Family(cls)));

    /// <summary>Reads a glossary file; null if it does not exist.</summary>
    public static GlossTable? Load(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        var table = new GlossTable();
        foreach (string line in File.ReadLines(path))
        {
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            string[] c = line.Split('\t');
            if (c.Length >= 3)
            {
                table._glosses.TryAdd((WordNormalizer.Normalize(c[0]), Family(c[1])), c[2]);
            }
        }

        return table;
    }

    private static string Family(string cls) => cls switch
    {
        "NL" => "N",
        "NPL" => "NP",
        _ => cls.Split('.')[0].ToUpper(CultureInfo.InvariantCulture),
    };
}
