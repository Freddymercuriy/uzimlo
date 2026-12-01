using System.Collections.Concurrent;
using UzImlo.Core.Data;
using UzImlo.Core.Text;

namespace UzImlo.Core.Checking;

/// <summary>
/// Finds spelling problems in text (F-02, F-05, F-15, F-16, F-17). Stateless apart from the
/// session ignore list and the user dictionary, both thread-safe: <see cref="Check(string, CheckerOptions?)"/>
/// may be called concurrently from background threads.
/// </summary>
public sealed class SpellChecker
{
    private readonly LanguageData _data;
    private readonly ConcurrentDictionary<string, byte> _ignored = new(StringComparer.Ordinal);

    /// <summary>Creates a checker over <paramref name="data"/> with an optional personal dictionary and word frequencies.</summary>
    public SpellChecker(LanguageData data, UserDictionary? userDictionary = null, Suggestions.FrequencyTable? frequencies = null)
    {
        _data = data;
        UserDictionary = userDictionary ?? new UserDictionary();
        Frequencies = frequencies;
    }

    /// <summary>Word frequencies (optional) used to flag likely real-word typos.</summary>
    public Suggestions.FrequencyTable? Frequencies { get; }

    /// <summary>The personal dictionary consulted for every word.</summary>
    public UserDictionary UserDictionary { get; }

    /// <summary>The language data in use.</summary>
    public LanguageData Data => _data;

    /// <summary>Ignores a word for the rest of the session (context menu "ignore").</summary>
    public void Ignore(string word) => _ignored[IgnoreKey(word)] = 0;

    /// <summary>Checks a whole text.</summary>
    public IReadOnlyList<Issue> Check(string text, CheckerOptions? options = null) =>
        Check(text, 0, text.Length, options, null);

    /// <summary>
    /// Checks the range [<paramref name="start"/>, <paramref name="end"/>) of <paramref name="text"/>.
    /// Pass <paramref name="document"/> (from <see cref="ScriptDetector.DetectDocument"/>) when checking
    /// ranges of a larger document, so that neutral Latin words follow the document's orthography.
    /// </summary>
    public IReadOnlyList<Issue> Check(string text, int start, int end, CheckerOptions? options, DocumentScripts? document)
    {
        options ??= CheckerOptions.Default;
        var doc = document ?? ScriptDetector.DetectDocument(text);
        Script latin = options.LatinOrthography ?? doc.Latin;
        var issues = new List<Issue>();

        foreach (var token in Tokenizer.Tokenize(text, start, end))
        {
            switch (token.Kind)
            {
                case TokenKind.Word:
                    CheckWord(text, token, latin, options, issues);
                    break;
                case TokenKind.NumberWithSuffix:
                    CheckNumberSuffix(text, token, latin, issues);
                    break;
                case TokenKind.Abbreviation when !options.IgnoreAbbreviations:
                    CheckWord(text, token, latin, options, issues);
                    break;
            }
        }

        return issues;
    }

    /// <summary>
    /// True if <paramref name="word"/> is correct in <paramref name="script"/>: in the lexicon (allowing
    /// capitalised and upper-case variants), in the personal dictionary, or a hyphenated combination
    /// of valid parts and particles.
    /// </summary>
    public bool IsCorrect(ReadOnlySpan<char> word, Script script)
    {
        string canonical = WordNormalizer.Normalize(word);
        if (AcceptsWithCase(canonical, script))
        {
            return true;
        }

        if (canonical.Contains('-', StringComparison.Ordinal))
        {
            string[] parts = canonical.Split('-');
            if (parts.Any(p => p.Length == 0) || !(AcceptsWithCase(parts[0], script) || Tokenizer.IsRomanNumeral(parts[0])))
            {
                return false;
            }

            for (int i = 1; i < parts.Length; i++)
            {
                if (Tokenizer.IsRomanNumeral(parts[i]))
                {
                    continue;
                }

                if (!AcceptsWithCase(parts[i], script) && !AcceptsWithCase("-" + parts[i].ToLowerInvariant(), script))
                {
                    return false;
                }
            }

            return true;
        }

        return false;
    }

    private bool AcceptsWithCase(string w, Script script)
    {
        if (_data.Accepts(script, w) || UserDictionary.Contains(w))
        {
            return true;
        }

        switch (WordNormalizer.GetCasePattern(w))
        {
            case CasePattern.Title:
                string lowerFirst = string.Concat(w[..1].ToLowerInvariant(), w[1..]);
                return _data.Accepts(script, lowerFirst);
            case CasePattern.Upper:
                return _data.Accepts(script, w.ToLowerInvariant()) || _data.Accepts(script, WordNormalizer.ToTitle(w));
            default:
                return false;
        }
    }

    private void CheckWord(string text, Token token, Script latin, CheckerOptions options, List<Issue> issues)
    {
        var span = text.AsSpan(token.Start, token.Length);
        string word = span.ToString();
        var letters = ScriptDetector.Count(span);

        // Single letters are list labels (a) b) v)) or abbreviations; 1–2 lower-case letters followed
        // by a full stop are abbreviations (y., sh.k., v.b.).
        int letterCount = letters.Cyrillic + letters.Latin + letters.Other;
        if (letterCount <= 1 || (letterCount <= 2 && token.End < text.Length && text[token.End] == '.' && !char.IsUpper(span[0])))
        {
            return;
        }

        // After a number: counters, suffixes and units written apart (10 ta, 5 tadan, 3 mln, 20 km).
        if (FollowsNumber(text, token.Start) && AfterNumber.Value.Contains(WordNormalizer.Normalize(span).ToLowerInvariant()))
        {
            return;
        }

        // A suffix written after a closing quote or bracket: «Hukumat»ga, toʻgʻrisida”gi.
        if (token.Start > 0 && text[token.Start - 1] is '»' or '\u201D' or '"' or '\u2019' or ')' or ']' or '\u201C'
            && QuoteSuffixes.Value.Contains(WordNormalizer.Normalize(span).ToLowerInvariant()))
        {
            return;
        }

        if (letters.IsMixed)
        {
            issues.Add(new Issue(token.Start, token.Length, IssueKind.Homoglyph,
                letters.Cyrillic >= letters.Latin ? Script.Cyrillic : latin, word, ScriptDetector.FixHomoglyphs(span)));
            return;
        }

        Script script = ScriptDetector.Resolve(span, latin);
        if (script == Script.Unknown || letters.Other > 0)
        {
            return;
        }

        if (_ignored.ContainsKey(IgnoreKey(word)))
        {
            return;
        }

        if (options.SkipForeignWords && ForeignWordDetector.IsClearlyForeign(span, script) && !LooksLikeUzbekTypo(word, script))
        {
            return;
        }

        // A word written with the 1995 letters (oʻ gʻ sh ch) inside a lat26 document: report it as
        // "old alphabet" with the conversion. A word whose only clue is "sh" is first accepted as a
        // lat26 word with s + h (Ishoq).
        bool shOnly = latin == Script.Latin26 && script == Script.Latin26 && letters.ShDigraphs > 0 && letters.Lat26Markers == 0;
        if (shOnly && !IsCorrect(span, Script.Latin26))
        {
            script = Script.Latin95;
        }

        if (latin == Script.Latin26 && script == Script.Latin95)
        {
            string converted = LatinOrthography.ToLat26(WordNormalizer.Normalize(span));
            bool valid = IsCorrect(converted, Script.Latin26) || IsCorrect(span, Script.Latin95);
            issues.Add(valid
                ? new Issue(token.Start, token.Length, IssueKind.OldAlphabet, Script.Latin26, word, converted)
                : new Issue(token.Start, token.Length, IssueKind.Spelling, Script.Latin26, word));
            return;
        }

        if (IsCorrect(span, script))
        {
            if (options.StrictTypography && WordNormalizer.HasNonCanonicalApostrophe(span))
            {
                issues.Add(new Issue(token.Start, token.Length, IssueKind.Apostrophe, script, word, WordNormalizer.Normalize(span)));
            }
            else if (options.FlagLikelyTypos && Frequencies is not null && LikelyTypo(word, script, options.LikelyTypoMinFrequency) is { } intended)
            {
                issues.Add(new Issue(token.Start, token.Length, IssueKind.Spelling, script, word, intended));
            }

            return;
        }

        issues.Add(new Issue(token.Start, token.Length, IssueKind.Spelling, script, word));
    }

    /// <summary>
    /// For a valid but rare word: the much more frequent word one common confusion away, or null.
    /// </summary>
    private string? LikelyTypo(string word, Script script, int minFrequency)
    {
        string lower = WordNormalizer.Normalize(word).ToLowerInvariant();
        if (lower.Length < 3 || Frequencies!.Get(script, lower) > 0 || UserDictionary.Contains(lower))
        {
            return null;
        }

        string? best = null;
        int bestCount = minFrequency - 1;
        foreach (string v in ConfusionVariants(lower, script))
        {
            int n = Frequencies.Get(script, v);
            if (n > bestCount)
            {
                best = v;
                bestCount = n;
            }
        }

        if (best is null)
        {
            return null;
        }

        return char.IsUpper(word[0]) ? string.Concat(char.ToUpperInvariant(best[0]).ToString(), best.AsSpan(1)) : best;
    }

    private static IEnumerable<string> ConfusionVariants(string w, Script script)
    {
        (string From, string To)[] pairs = script == Script.Cyrillic
            ? [("х", "ҳ"), ("ҳ", "х"), ("қ", "к"), ("к", "қ"), ("ғ", "г"), ("г", "ғ"), ("ў", "у"), ("у", "ў"), ("ъ", string.Empty)]
            : script == Script.Latin26
                ? [("x", "h"), ("h", "x"), ("q", "k"), ("k", "q"), ("ö", "o"), ("o", "ö"), ("ğ", "g"), ("g", "ğ"), ("\u02BC", string.Empty)]
                : [("x", "h"), ("h", "x"), ("q", "k"), ("k", "q"), ("o\u02BB", "o"), ("o", "o\u02BB"), ("g\u02BB", "g"), ("g", "g\u02BB"), ("\u02BC", string.Empty)];
        foreach (var (from, to) in pairs)
        {
            int i = -1;
            while ((i = w.IndexOf(from, i + 1, StringComparison.Ordinal)) >= 0)
            {
                // o → oʻ only where no modifier follows already
                if (to.Length > from.Length && i + from.Length < w.Length && w[i + from.Length] == '\u02BB')
                {
                    continue;
                }

                yield return string.Concat(w.AsSpan(0, i), to, w.AsSpan(i + from.Length));
            }
        }

        // missing tutuq: maʼno ← mano (after a vowel, before a consonant)
        char tutuq = script == Script.Cyrillic ? 'ъ' : '\u02BC';
        for (int i = 1; i < w.Length - 1; i++)
        {
            if (IsVowel(w[i - 1]) && !IsVowel(w[i]) && char.IsLetter(w[i]))
            {
                yield return string.Concat(w.AsSpan(0, i), tutuq.ToString(), w.AsSpan(i));
            }
        }
    }

    private static bool IsVowel(char c) => c is 'a' or 'e' or 'i' or 'o' or 'u' or 'а' or 'е' or 'и' or 'о' or 'у' or 'э' or 'ў';

    /// <summary>
    /// A word with letters Uzbek does not use (c outside ch, w) is a typo, not a foreign word, when a
    /// one-letter repair gives a known word (ucxun → uchun, birincxi → birinchi).
    /// </summary>
    private bool LooksLikeUzbekTypo(string word, Script script)
    {
        if (script == Script.Cyrillic)
        {
            return false;
        }

        string lower = WordNormalizer.Normalize(word).ToLowerInvariant();
        foreach (var (from, to) in Repairs)
        {
            int i = -1;
            while ((i = lower.IndexOf(from, i + 1, StringComparison.Ordinal)) >= 0)
            {
                string candidate = string.Concat(lower.AsSpan(0, i), to, lower.AsSpan(i + from.Length));
                if (AcceptsWithCase(candidate, script) || AcceptsWithCase(WordNormalizer.ToTitle(candidate), script))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static readonly (string From, string To)[] Repairs =
    [
        ("cx", "ch"), ("cc", "ch"), ("ct", "ch"), ("c", "ch"), ("c", "s"), ("c", "x"), ("c", "k"), ("c", string.Empty),
        ("w", "v"), ("w", "u"), ("w", "a"), ("w", "o"), ("w", string.Empty), ("ce", "ch"), ("ci", "chi"),
    ];

    private void CheckNumberSuffix(string text, Token token, Script latin, List<Issue> issues)
    {
        var span = text.AsSpan(token.Start, token.Length);
        int hyphen = span.IndexOfAny('-', '\u2010', '\u2011');
        if (hyphen < 0 || hyphen == span.Length - 1)
        {
            return;
        }

        // 1998-y., 535-II-son, 5-6-son, 3-«A»: check each lettered part after the number.
        int partStart = token.Start + hyphen + 1;
        for (int i = partStart; i <= token.End; i++)
        {
            if (i < token.End && !Tokenizer.IsHyphen(text[i]))
            {
                continue;
            }

            var part = text.AsSpan(partStart, i - partStart);
            int start = partStart;
            partStart = i + 1;
            if (part.Length <= 1 || Tokenizer.IsRomanNumeral(part))
            {
                continue;
            }

            Script script = ScriptDetector.Resolve(part, latin);
            if (script == Script.Unknown)
            {
                continue;
            }

            string canonical = WordNormalizer.Normalize(part);
            if (IsCorrect(part, script) || AcceptsWithCase("-" + canonical.ToLowerInvariant(), script)
                || _ignored.ContainsKey(IgnoreKey(part.ToString())))
            {
                continue;
            }

            issues.Add(new Issue(start, part.Length, IssueKind.Spelling, script, part.ToString()));
        }
    }

    private static bool FollowsNumber(string text, int start)
    {
        int i = start - 1;
        while (i >= 0 && text[i] is ' ' or '\u00A0' or '\u202F')
        {
            i--;
        }

        return i >= 0 && i < start - 1 && char.IsDigit(text[i]);
    }

    /// <summary>Suffix chains that may follow a closing quote (Latin and Cyrillic).</summary>
    private static readonly Lazy<HashSet<string>> QuoteSuffixes = new(() =>
    {
        var toCyr = Orthography.OrthographyData.Embedded.Direction(Script.Latin95, Script.Cyrillic);
        var lat = Orthography.SuffixSet.NominalChains().Concat(["gi", "dagi", "niki", "ki"]).ToHashSet(StringComparer.Ordinal);
        var all = new HashSet<string>(lat, StringComparer.Ordinal);
        foreach (string l in lat)
        {
            all.Add(toCyr.Convert(l));
            all.Add(Orthography.OrthographyData.Embedded.Direction(Script.Latin95, Script.Latin26).Convert(l));
        }

        return all;
    });

    /// <summary>Counters, suffix chains and unit abbreviations that may follow a number (Latin and Cyrillic).</summary>
    private static readonly Lazy<HashSet<string>> AfterNumber = new(() =>
    {
        string[] lat =
        [
            "ta", "tasi", "tadan", "taga", "tani", "taning", "tada", "tacha", "talab", "nchi", "inchi", "chi",
            "mln", "mlrd", "trln", "ming", "km", "kg", "sm", "mm", "m", "ga", "gb", "mb", "kb", "tb", "kv", "mvt",
            "kvt", "sht", "dona", "foiz", "yosh", "yil", "y", "soat", "daqiqa", "soniya",
        ];
        var toCyr = Orthography.OrthographyData.Embedded.Direction(Script.Latin95, Script.Cyrillic);
        var set = new HashSet<string>(QuoteSuffixes.Value, StringComparer.Ordinal);
        foreach (string l in lat)
        {
            set.Add(l);
            set.Add(toCyr.Convert(l));
        }

        return set;
    });

    private static string IgnoreKey(string word) => WordNormalizer.Normalize(word).ToLowerInvariant();
}
