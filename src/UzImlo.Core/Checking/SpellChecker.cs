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

    /// <summary>Creates a checker over <paramref name="data"/> with an optional personal dictionary.</summary>
    public SpellChecker(LanguageData data, UserDictionary? userDictionary = null)
    {
        _data = data;
        UserDictionary = userDictionary ?? new UserDictionary();
    }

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
            if (parts.Any(p => p.Length == 0) || !AcceptsWithCase(parts[0], script))
            {
                return false;
            }

            for (int i = 1; i < parts.Length; i++)
            {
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

        if (options.SkipForeignWords && ForeignWordDetector.IsClearlyForeign(span, script))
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

            return;
        }

        issues.Add(new Issue(token.Start, token.Length, IssueKind.Spelling, script, word));
    }

    private void CheckNumberSuffix(string text, Token token, Script latin, List<Issue> issues)
    {
        var span = text.AsSpan(token.Start, token.Length);
        int hyphen = span.IndexOfAny('-', '\u2010', '\u2011');
        if (hyphen < 0 || hyphen == span.Length - 1)
        {
            return;
        }

        var suffix = span[(hyphen + 1)..];
        Script script = ScriptDetector.Resolve(suffix, latin);
        if (script == Script.Unknown)
        {
            return;
        }

        string canonical = WordNormalizer.Normalize(suffix);
        if (IsCorrect(suffix, script) || AcceptsWithCase("-" + canonical.ToLowerInvariant(), script)
            || _ignored.ContainsKey(IgnoreKey(suffix.ToString())))
        {
            return;
        }

        int start = token.Start + hyphen + 1;
        issues.Add(new Issue(start, suffix.Length, IssueKind.Spelling, script, suffix.ToString()));
    }

    private static string IgnoreKey(string word) => WordNormalizer.Normalize(word).ToLowerInvariant();
}
