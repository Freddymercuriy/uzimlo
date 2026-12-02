using System.Text;
using UzImlo.Core.Text;

namespace UzImlo.Core.Orthography;

/// <summary>Options for text conversion.</summary>
public sealed record TransliterationOptions
{
    /// <summary>Default options.</summary>
    public static readonly TransliterationOptions Default = new();

    /// <summary>Leave clearly Russian/English words unchanged (F-17, L-07).</summary>
    public bool SkipForeignWords { get; init; } = true;

    /// <summary>Repair Latin/Cyrillic look-alike letters inside words before converting.</summary>
    public bool FixHomoglyphs { get; init; } = true;

    /// <summary>Latin orthography of the source text; null = detect from the text (ambiguous "sh").</summary>
    public Script? SourceLatin { get; init; }
}

/// <summary>
/// Lexicon-based choices for Latin → Cyrillic (M4): returns the Cyrillic spelling of a canonical
/// lower-case `lat95` word when the dictionary knows it (ь, ц, э, йо …), otherwise null.
/// </summary>
public interface ICyrillicSpeller
{
    /// <summary>The Cyrillic form of <paramref name="lowerLatin95"/>, or null if unknown.</summary>
    string? ToCyrillic(string lowerLatin95);
}

/// <summary>
/// Converts words and texts between `cyr`, `lat95` and `lat26` (F-06, F-07, L-07). Layers, from
/// highest priority: user exceptions → system exceptions → lexicon (<see cref="CyrillicSpeller"/>,
/// Latin → Cyrillic only) → rule tables. Thread-safe.
/// </summary>
public sealed class Transliterator
{
    private readonly RuleTransliterator _cyrToLat;
    private readonly RuleTransliterator _latToCyr;
    private readonly RuleTransliterator _lat95To26;
    private readonly RuleTransliterator _lat26To95;

    /// <summary>Creates a transliterator over <paramref name="data"/> (default: embedded tables).</summary>
    public Transliterator(OrthographyData? data = null, ExceptionList? userExceptions = null)
    {
        Data = data ?? OrthographyData.Embedded;
        _cyrToLat = Data.Direction(Script.Cyrillic, Script.Latin95);
        _latToCyr = Data.Direction(Script.Latin95, Script.Cyrillic);
        _lat95To26 = Data.Direction(Script.Latin95, Script.Latin26);
        _lat26To95 = Data.Direction(Script.Latin26, Script.Latin95);
        Suffixes = new SuffixSet(SuffixSet.NominalChains(), _latToCyr.Convert);
        SystemExceptions = new ExceptionList(Suffixes);
        SystemExceptions.ReplaceAll(Data.SystemExceptions);
        UserExceptions = userExceptions ?? new ExceptionList(Suffixes);
    }

    /// <summary>The orthography tables.</summary>
    public OrthographyData Data { get; }

    /// <summary>Suffix chains used to match inflected forms of exceptions.</summary>
    public SuffixSet Suffixes { get; }

    /// <summary>Built-in exceptions (<c>data/orthography/exceptions.tsv</c>).</summary>
    public ExceptionList SystemExceptions { get; }

    /// <summary>The user's exceptions (F-07); take priority over the system list.</summary>
    public ExceptionList UserExceptions { get; }

    /// <summary>Optional lexicon-based Latin → Cyrillic speller (set once the lexicon is loaded).</summary>
    public ICyrillicSpeller? CyrillicSpeller { get; set; }

    /// <summary>Uses the Cyrillic acceptor for Latin → Cyrillic choices (ц, ь, э …; <see cref="LexiconCyrillicSpeller"/>).</summary>
    public Transliterator UseLexicon(Automata.Dfa? cyrillic, Suggestions.FrequencyTable? frequencies = null)
    {
        CyrillicSpeller = cyrillic is null ? null : new LexiconCyrillicSpeller(cyrillic, _latToCyr, frequencies);
        return this;
    }

    /// <summary>Converts a single word from <paramref name="from"/> to <paramref name="to"/>.</summary>
    public string ConvertWord(string word, Script from, Script to)
    {
        if (from == to || from == Script.Unknown || to == Script.Unknown || word.Length == 0)
        {
            return word;
        }

        if (from.IsLatin())
        {
            word = WordNormalizer.Normalize(word);
        }

        // Exceptions may contain hyphens (veb-sayt): try the whole word before splitting it.
        if (word.IndexOfAny(['-', '\u2010', '\u2011']) >= 0)
        {
            if (from == Script.Cyrillic && TryCyrillicException(word, out string latin))
            {
                return to == Script.Latin26 ? _lat95To26.Convert(latin) : latin;
            }

            string lat95 = from == Script.Latin26 ? _lat26To95.Convert(word) : word;
            if (from.IsLatin() && to == Script.Cyrillic && TryLatinException(lat95, out string cyrillic))
            {
                return cyrillic;
            }
        }

        return (from, to) switch
        {
            (Script.Cyrillic, Script.Latin95) => ByParts(word, CyrillicPartToLatin),
            (Script.Cyrillic, Script.Latin26) => _lat95To26.Convert(ByParts(word, CyrillicPartToLatin)),
            (Script.Latin95, Script.Cyrillic) => ByParts(word, LatinPartToCyrillic),
            (Script.Latin26, Script.Cyrillic) => ByParts(_lat26To95.Convert(word), LatinPartToCyrillic),
            (Script.Latin95, Script.Latin26) => _lat95To26.Convert(word),
            (Script.Latin26, Script.Latin95) => _lat26To95.Convert(word),
            _ => word,
        };
    }

    /// <summary>
    /// Converts every Uzbek word of <paramref name="text"/> to <paramref name="to"/>, whatever its
    /// current script. Punctuation, numbers, line structure, URLs, e-mail addresses, code-like strings
    /// and (by default) foreign words are kept unchanged.
    /// </summary>
    public string Convert(string text, Script to, TransliterationOptions? options = null)
    {
        options ??= TransliterationOptions.Default;
        Script latin = options.SourceLatin ?? ScriptDetector.DetectDocument(text).Latin;
        var sb = new StringBuilder(text.Length + (text.Length / 8));
        int pos = 0;
        foreach (var token in Tokenizer.Tokenize(text))
        {
            sb.Append(text, pos, token.Start - pos);
            string t = text.Substring(token.Start, token.Length);
            sb.Append(token.Kind switch
            {
                TokenKind.Word or TokenKind.Abbreviation or TokenKind.Initial => ConvertToken(t, to, latin, options),
                TokenKind.NumberWithSuffix => ConvertNumberSuffix(t, to, latin, options),
                _ => t,
            });
            pos = token.End;
        }

        sb.Append(text, pos, text.Length - pos);
        return sb.ToString();
    }

    private string ConvertToken(string token, Script to, Script documentLatin, TransliterationOptions options)
    {
        var letters = ScriptDetector.Count(token);
        if ((letters.Cyrillic == 0 && letters.Latin == 0) || letters.Other > 0)
        {
            return token;
        }

        if (letters.IsMixed)
        {
            if (!options.FixHomoglyphs)
            {
                return token;
            }

            token = ScriptDetector.FixHomoglyphs(token) ?? token;
        }

        Script from = ScriptDetector.Resolve(token, documentLatin);
        if (from == to || (from.IsLatin() && to.IsLatin() && ScriptDetector.Count(token).IsNeutralLatin))
        {
            return token;
        }

        if (options.SkipForeignWords && ForeignWordDetector.IsClearlyForeign(token, from))
        {
            return token;
        }

        return ConvertWord(token, from, to);
    }

    private string ConvertNumberSuffix(string token, Script to, Script documentLatin, TransliterationOptions options)
    {
        int hyphen = token.IndexOfAny(['-', '\u2010', '\u2011']);
        return hyphen < 0 || hyphen == token.Length - 1
            ? token
            : string.Concat(token.AsSpan(0, hyphen + 1), ConvertToken(token[(hyphen + 1)..], to, documentLatin, options));
    }

    private string ByParts(string word, Func<string, string> convertPart)
    {
        if (word.IndexOfAny(['-', '\u2010', '\u2011']) < 0)
        {
            return KeepAsIs(word) ? word : convertPart(word);
        }

        var sb = new StringBuilder(word.Length + 4);
        int start = 0;
        for (int i = 0; i <= word.Length; i++)
        {
            if (i == word.Length || Tokenizer.IsHyphen(word[i]))
            {
                if (i > start)
                {
                    string part = word[start..i];
                    sb.Append(KeepAsIs(part) ? part : convertPart(part));
                }

                if (i < word.Length)
                {
                    sb.Append(word[i]);
                }

                start = i + 1;
            }
        }

        return sb.ToString();
    }

    /// <summary>Roman numerals (II-son) and listed Latin abbreviations (ID-karta) are never converted.</summary>
    private bool KeepAsIs(string part) => Tokenizer.IsRomanNumeral(part) || Data.KeepLatin.Contains(part);

    private bool TryCyrillicException(string word, out string latin)
    {
        string lower = word.ToLowerInvariant();
        if (UserExceptions.TryMatchCyrillic(lower, out string stem, out string remainder)
            || SystemExceptions.TryMatchCyrillic(lower, out stem, out remainder))
        {
            latin = ApplyCase(stem + _cyrToLat.Convert(remainder), WordNormalizer.GetCasePattern(word));
            return true;
        }

        latin = string.Empty;
        return false;
    }

    private bool TryLatinException(string word, out string cyrillic)
    {
        string lower = word.ToLowerInvariant();
        if (UserExceptions.TryMatchLatin(lower, out string stem, out string remainder)
            || SystemExceptions.TryMatchLatin(lower, out stem, out remainder))
        {
            cyrillic = ApplyCase(stem + _latToCyr.Convert(remainder), WordNormalizer.GetCasePattern(word));
            return true;
        }

        cyrillic = string.Empty;
        return false;
    }

    private string CyrillicPartToLatin(string part) =>
        TryCyrillicException(part, out string latin) ? latin : _cyrToLat.Convert(part);

    private string LatinPartToCyrillic(string part)
    {
        if (TryLatinException(part, out string cyrillic))
        {
            return cyrillic;
        }

        string lower = part.ToLowerInvariant();
        if (CyrillicSpeller?.ToCyrillic(lower) is { } known)
        {
            return ApplyCase(known, WordNormalizer.GetCasePattern(part));
        }

        return _latToCyr.Convert(part);
    }

    private static string ApplyCase(string lower, CasePattern pattern) => pattern switch
    {
        CasePattern.Upper => lower.ToUpperInvariant(),
        CasePattern.Title when lower.Length > 0 => string.Concat(char.ToUpperInvariant(lower[0]).ToString(), lower.AsSpan(1)),
        _ => lower,
    };
}
