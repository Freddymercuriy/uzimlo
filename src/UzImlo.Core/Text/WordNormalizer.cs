using System.Text;

namespace UzImlo.Core.Text;

/// <summary>
/// Turns a word as typed into the canonical form used by the lexicon (docs/ORTHOGRAPHY.md §4):
/// NFC, ignorable characters removed, apostrophe variants resolved to U+02BB (oʻ, gʻ modifier) or
/// U+02BC (tutuq belgisi), `lat26` look-alikes (Ș, Ǧ) mapped to the official letters. Thread-safe.
/// </summary>
public static class WordNormalizer
{
    /// <summary>The oʻ/gʻ modifier, U+02BB MODIFIER LETTER TURNED COMMA.</summary>
    public const char Okina = 'ʻ';

    /// <summary>The tutuq belgisi, U+02BC MODIFIER LETTER APOSTROPHE.</summary>
    public const char Tutuq = 'ʼ';

    /// <summary>Canonical form of <paramref name="word"/> for lexicon lookup.</summary>
    public static string Normalize(ReadOnlySpan<char> word)
    {
        if (IsAlreadyCanonical(word))
        {
            return word.ToString();
        }

        var sb = new StringBuilder(word.Length);
        for (int i = 0; i < word.Length; i++)
        {
            char c = word[i];
            if (Tokenizer.IsIgnorableInWord(c))
            {
                continue;
            }

            if (Tokenizer.IsApostrophe(c))
            {
                char prev = sb.Length > 0 ? sb[^1] : '\0';
                sb.Append(prev is 'o' or 'O' or 'g' or 'G' ? Okina : Tutuq);
                continue;
            }

            sb.Append(c switch
            {
                '\u0218' => 'Ş', // Ș (comma below) → Ş
                '\u0219' => 'ş',
                '\u01E6' => 'Ğ', // Ǧ (caron) → Ğ
                '\u01E7' => 'ğ',
                '\u2010' or '\u2011' => '-',
                _ => c,
            });
        }

        string s = sb.ToString();
        return s.IsNormalized(NormalizationForm.FormC) ? s : s.Normalize(NormalizationForm.FormC);
    }

    /// <summary>
    /// True if the word uses apostrophe characters that differ from the canonical ones
    /// (reported only when "strict typography" is on).
    /// </summary>
    public static bool HasNonCanonicalApostrophe(ReadOnlySpan<char> word)
    {
        for (int i = 0; i < word.Length; i++)
        {
            char c = word[i];
            if (!Tokenizer.IsApostrophe(c))
            {
                continue;
            }

            char prev = i > 0 ? word[i - 1] : '\0';
            char expected = prev is 'o' or 'O' or 'g' or 'G' ? Okina : Tutuq;
            if (c != expected)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Lower-cases with invariant rules (Uzbek has no dotted/dotless i distinction).</summary>
    public static string ToLower(string s) => s.ToLowerInvariant();

    /// <summary>Upper-cases the first character and lower-cases the rest.</summary>
    public static string ToTitle(string s) =>
        s.Length == 0 ? s : string.Concat(s[..1].ToUpperInvariant(), s[1..].ToLowerInvariant());

    /// <summary>Case pattern of a word.</summary>
    public static CasePattern GetCasePattern(ReadOnlySpan<char> word)
    {
        int upper = 0;
        int lower = 0;
        bool firstUpper = false;
        bool first = true;
        foreach (char c in word)
        {
            if (!char.IsLetter(c) || Tokenizer.IsApostrophe(c))
            {
                continue;
            }

            bool isUpper = char.IsUpper(c);
            if (first)
            {
                firstUpper = isUpper;
                first = false;
            }

            if (isUpper)
            {
                upper++;
            }
            else if (char.IsLower(c))
            {
                lower++;
            }
        }

        if (upper == 0)
        {
            return CasePattern.Lower;
        }

        if (lower == 0)
        {
            return upper == 1 ? CasePattern.Title : CasePattern.Upper;
        }

        return firstUpper && upper == 1 ? CasePattern.Title : CasePattern.Mixed;
    }

    private static bool IsAlreadyCanonical(ReadOnlySpan<char> word)
    {
        foreach (char c in word)
        {
            if (c < 0x80)
            {
                if (c is '\'' or '`')
                {
                    return false;
                }

                continue;
            }

            if (Tokenizer.IsIgnorableInWord(c) || c is '\u2018' or '\u2019' or '\u00B4' or '\u02B9' or '\u02BD'
                or '\u02C8' or '\u0218' or '\u0219' or '\u01E6' or '\u01E7' or '\u2010' or '\u2011'
                || (c is >= '̀' and <= 'ͯ'))
            {
                return false;
            }
        }

        // ʻ/ʼ must also be in the right position.
        return !HasNonCanonicalApostrophe(word);
    }
}

/// <summary>Capitalisation pattern of a word.</summary>
public enum CasePattern : byte
{
    /// <summary>all lower case.</summary>
    Lower,

    /// <summary>First letter upper, rest lower.</summary>
    Title,

    /// <summary>ALL UPPER CASE.</summary>
    Upper,

    /// <summary>Anything else (ToshDU, mIxEd).</summary>
    Mixed,
}
