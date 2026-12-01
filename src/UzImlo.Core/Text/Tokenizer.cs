namespace UzImlo.Core.Text;

/// <summary>Kinds of lexical tokens. Only <see cref="Word"/> tokens are spell-checked.</summary>
public enum TokenKind : byte
{
    /// <summary>A word, possibly with internal apostrophes or hyphens (oʻgʻil, asta-sekin, keldi-ku).</summary>
    Word,

    /// <summary>A number (12, 3,5, 1 000 is two numbers).</summary>
    Number,

    /// <summary>A number with a hyphenated suffix: 5-sinf, 2026-yil, 1990-yillarda.</summary>
    NumberWithSuffix,

    /// <summary>A Roman numeral in capitals (XX, XIX, IV).</summary>
    RomanNumeral,

    /// <summary>An abbreviation (BMT, AQSH, ToshDU), possibly with a suffix (BMTning).</summary>
    Abbreviation,

    /// <summary>An initial: one capital letter (or capital digraph) followed by a full stop (A., Sh.).</summary>
    Initial,

    /// <summary>A URL or bare domain (https://lex.uz, kun.uz/news).</summary>
    Url,

    /// <summary>An e-mail address.</summary>
    Email,

    /// <summary>Code-like strings (x86_64, A4, COVID-19, file.txt): never checked.</summary>
    CodeLike,
}

/// <summary>A token: a span of the source text and its kind.</summary>
/// <param name="Start">Offset of the first character.</param>
/// <param name="Length">Number of characters.</param>
/// <param name="Kind">Classification.</param>
public readonly record struct Token(int Start, int Length, TokenKind Kind)
{
    /// <summary>Offset one past the last character.</summary>
    public int End => Start + Length;

    /// <summary>The token text.</summary>
    public string TextOf(string source) => source.Substring(Start, Length);

    /// <summary>The token text as a span.</summary>
    public ReadOnlySpan<char> SpanOf(ReadOnlySpan<char> source) => source.Slice(Start, Length);
}

/// <summary>
/// Splits Uzbek text (any script, mixed) into lexical tokens. Whitespace and punctuation are not
/// returned: everything between tokens is a "gap" that callers copy unchanged. Thread-safe.
/// </summary>
public static class Tokenizer
{
    private static readonly string[] Tlds =
    [
        "uz", "com", "ru", "org", "net", "gov", "edu", "info", "io", "biz", "kz", "kg", "tj", "tm", "tr",
        "de", "uk", "us", "eu", "me", "tv", "app", "dev", "ai", "su", "int", "online", "site", "pro",
    ];

    /// <summary>Tokenises <paramref name="text"/>.</summary>
    public static List<Token> Tokenize(string text) => Tokenize(text, 0, text.Length);

    /// <summary>Tokenises the range [<paramref name="start"/>, <paramref name="end"/>) of <paramref name="text"/>.</summary>
    public static List<Token> Tokenize(string text, int start, int end)
    {
        var tokens = new List<Token>();
        int i = start;
        while (i < end)
        {
            // Skip whitespace between chunks.
            while (i < end && IsChunkSeparator(text[i]))
            {
                i++;
            }

            if (i >= end)
            {
                break;
            }

            int chunkStart = i;
            while (i < end && !IsChunkSeparator(text[i]))
            {
                i++;
            }

            TokenizeChunk(text, chunkStart, i, tokens);
        }

        return tokens;
    }

    /// <summary>True for characters that may appear inside a word as an apostrophe (oʻ, gʻ, tutuq).</summary>
    public static bool IsApostrophe(char c) =>
        c is '\'' or '`' or '\u2018' or '\u2019' or '\u00B4' or 'ʻ' or 'ʼ' or '\u02B9' or '\u02BD' or '\u02C8';

    /// <summary>True for hyphen characters that join word parts.</summary>
    public static bool IsHyphen(char c) => c is '-' or '\u2010' or '\u2011';

    /// <summary>Characters that are ignored inside words (removed by normalisation).</summary>
    public static bool IsIgnorableInWord(char c) =>
        c is '\u00AD' or '\u200B' or '\u200C' or '\u200D' or '\u2060' or '\uFEFF';

    /// <summary>True for letters and combining marks (but not apostrophe-like modifier letters).</summary>
    public static bool IsWordLetter(char c)
    {
        if (IsApostrophe(c))
        {
            return false;
        }

        if (char.IsLetter(c))
        {
            return true;
        }

        var cat = char.GetUnicodeCategory(c);
        return cat is System.Globalization.UnicodeCategory.NonSpacingMark
            or System.Globalization.UnicodeCategory.SpacingCombiningMark;
    }

    private static bool IsChunkSeparator(char c) => char.IsWhiteSpace(c) || c is '\u2028' or '\u2029';

    private static void TokenizeChunk(string text, int start, int end, List<Token> tokens)
    {
        // Trim surrounding punctuation that cannot belong to a URL/e-mail.
        int coreStart = start;
        int coreEnd = end;
        while (coreStart < coreEnd && IsLeadingPunct(text[coreStart]))
        {
            coreStart++;
        }

        while (coreEnd > coreStart && IsTrailingPunct(text[coreEnd - 1]))
        {
            coreEnd--;
        }

        if (coreStart >= coreEnd)
        {
            return;
        }

        var core = text.AsSpan(coreStart, coreEnd - coreStart);
        if (LooksLikeEmail(core))
        {
            tokens.Add(new Token(coreStart, coreEnd - coreStart, TokenKind.Email));
            return;
        }

        if (LooksLikeUrl(core))
        {
            tokens.Add(new Token(coreStart, coreEnd - coreStart, TokenKind.Url));
            return;
        }

        SplitWords(text, start, end, tokens);
    }

    private static bool IsLeadingPunct(char c) =>
        c is '(' or '[' or '{' or '«' or '"' or '\u201C' or '\u201E' or '\u2039' or '<' or '\'' or '\u2018' or '`' or 'ʻ';

    private static bool IsTrailingPunct(char c) =>
        c is '.' or ',' or ';' or ':' or '!' or '?' or ')' or ']' or '}' or '»' or '"' or '\u201D' or '\u203A' or '>' or '\u2026';

    private static bool LooksLikeEmail(ReadOnlySpan<char> s)
    {
        int at = s.IndexOf('@');
        if (at <= 0 || at != s.LastIndexOf('@') || at >= s.Length - 3)
        {
            return false;
        }

        var domain = s[(at + 1)..];
        int dot = domain.LastIndexOf('.');
        return dot > 0 && dot < domain.Length - 2;
    }

    private static bool LooksLikeUrl(ReadOnlySpan<char> s)
    {
        if (s.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || s.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            || s.StartsWith("ftp://", StringComparison.OrdinalIgnoreCase)
            || s.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // Bare domain: label(.label)*.tld optionally followed by /path.
        int slash = s.IndexOf('/');
        var host = slash >= 0 ? s[..slash] : s;
        int lastDot = host.LastIndexOf('.');
        if (lastDot <= 0 || lastDot == host.Length - 1)
        {
            return false;
        }

        var tld = host[(lastDot + 1)..];
        foreach (string t in Tlds)
        {
            if (tld.Equals(t, StringComparison.OrdinalIgnoreCase))
            {
                foreach (char c in host)
                {
                    if (!(char.IsAsciiLetterOrDigit(c) || c is '.' or '-'))
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        return false;
    }

    /// <summary>Splits a chunk (no whitespace) into words, numbers and other tokens.</summary>
    private static void SplitWords(string text, int start, int end, List<Token> tokens)
    {
        int i = start;
        while (i < end)
        {
            char c = text[i];
            if (char.IsDigit(c))
            {
                i = ScanNumber(text, i, end, tokens);
                continue;
            }

            if (IsWordLetter(c))
            {
                i = ScanWord(text, i, end, tokens);
                continue;
            }

            i++; // punctuation or symbol: part of the gap
        }
    }

    private static int ScanNumber(string text, int i, int end, List<Token> tokens)
    {
        int start = i;
        while (i < end && (char.IsDigit(text[i])
               || ((text[i] is ',' or '.') && i + 1 < end && char.IsDigit(text[i + 1]) && i > start)))
        {
            i++;
        }

        // Letters glued to digits (A4, 5G, x86): code-like.
        if (i < end && IsWordLetter(text[i]))
        {
            int j = i;
            while (j < end && (char.IsLetterOrDigit(text[j]) || text[j] == '_'))
            {
                j++;
            }

            tokens.Add(new Token(start, j - start, TokenKind.CodeLike));
            return j;
        }

        // Number + hyphen + suffix (5-sinf, 2026-yil, 1990-yillarda, 535-II-son).
        if (i + 1 < end && IsHyphen(text[i]) && IsWordLetter(text[i + 1]))
        {
            int j = i + 1;
            while (j < end && (IsWordLetter(text[j]) || (IsApostrophe(text[j]) && j + 1 < end && IsWordLetter(text[j + 1]))
                   || (IsApostrophe(text[j]) && IsOorG(text[j - 1]))
                   || (IsHyphen(text[j]) && j + 1 < end && IsWordLetter(text[j + 1]))))
            {
                j++;
            }

            tokens.Add(new Token(start, j - start, TokenKind.NumberWithSuffix));
            return j;
        }

        tokens.Add(new Token(start, i - start, TokenKind.Number));
        return i;
    }

    private static bool IsOorG(char c) => c is 'o' or 'O' or 'g' or 'G';

    private static int ScanWord(string text, int i, int end, List<Token> tokens)
    {
        int start = i;
        bool hasDigit = false;
        bool hasUnderscore = false;
        while (i < end)
        {
            char c = text[i];
            if (IsWordLetter(c) || IsIgnorableInWord(c))
            {
                i++;
                continue;
            }

            if (char.IsDigit(c))
            {
                hasDigit = true;
                i++;
                continue;
            }

            if (c == '_' && i + 1 < end && char.IsLetterOrDigit(text[i + 1]))
            {
                hasUnderscore = true;
                i++;
                continue;
            }

            if (IsApostrophe(c) && i > start)
            {
                char prev = text[i - 1];
                bool nextIsLetter = i + 1 < end && IsWordLetter(text[i + 1]);
                // Inside a word, or the modifier of a word-final oʻ/gʻ (obroʻ).
                if (IsWordLetter(prev) && (nextIsLetter || IsOorG(prev)))
                {
                    i++;
                    continue;
                }

                break;
            }

            if (IsHyphen(c) && i > start && i + 1 < end && (IsWordLetter(text[i + 1]) || char.IsDigit(text[i + 1])))
            {
                if (char.IsDigit(text[i + 1]))
                {
                    hasDigit = true; // COVID-19
                }

                i++;
                continue;
            }

            break;
        }

        int length = i - start;

        // Initials: one capital letter (or Sh, Ch, Oʻ, Gʻ, Ng) followed by a full stop.
        if (i < end && text[i] == '.' && IsInitial(text.AsSpan(start, length)))
        {
            tokens.Add(new Token(start, length + 1, TokenKind.Initial));
            return i + 1;
        }

        TokenKind kind = TokenKind.Word;
        var span = text.AsSpan(start, length);
        if (hasDigit || hasUnderscore)
        {
            kind = TokenKind.CodeLike;
        }
        else if (IsRomanNumeral(span))
        {
            kind = TokenKind.RomanNumeral;
        }
        else if (IsAbbreviation(span))
        {
            kind = TokenKind.Abbreviation;
        }

        tokens.Add(new Token(start, length, kind));
        return i;
    }

    private static bool IsInitial(ReadOnlySpan<char> w)
    {
        if (w.Length == 1)
        {
            return char.IsUpper(w[0]);
        }

        if (w.Length == 2 && char.IsUpper(w[0]))
        {
            char b = w[1];
            return b is 'h' or 'H' or 'g' or 'G' || (IsApostrophe(b) && IsOorG(w[0]));
        }

        return false;
    }

    /// <summary>True for a well-formed Roman numeral written in capitals (I … MMMCMXCIX).</summary>
    public static bool IsRomanNumeral(ReadOnlySpan<char> w)
    {
        if (w.IsEmpty || w.Length > 12)
        {
            return false;
        }

        foreach (char c in w)
        {
            if (c is not ('I' or 'V' or 'X' or 'L' or 'C' or 'D' or 'M'))
            {
                return false;
            }
        }

        // Validate by round-tripping through integer value.
        int value = 0;
        for (int k = 0; k < w.Length; k++)
        {
            int v = RomanValue(w[k]);
            int next = k + 1 < w.Length ? RomanValue(w[k + 1]) : 0;
            value += v < next ? -v : v;
        }

        return value is > 0 and < 4000 && ToRoman(value).AsSpan().SequenceEqual(w);
    }

    private static int RomanValue(char c) => c switch
    {
        'I' => 1,
        'V' => 5,
        'X' => 10,
        'L' => 50,
        'C' => 100,
        'D' => 500,
        'M' => 1000,
        _ => 0,
    };

    private static string ToRoman(int n)
    {
        ReadOnlySpan<int> values = [1000, 900, 500, 400, 100, 90, 50, 40, 10, 9, 5, 4, 1];
        string[] symbols = ["M", "CM", "D", "CD", "C", "XC", "L", "XL", "X", "IX", "V", "IV", "I"];
        var sb = new System.Text.StringBuilder();
        for (int k = 0; k < values.Length; k++)
        {
            while (n >= values[k])
            {
                sb.Append(symbols[k]);
                n -= values[k];
            }
        }

        return sb.ToString();
    }

    /// <summary>
    /// Abbreviations: all capitals with at most 5 letters (BMT, AQSH, OʻzR), or a capital following a
    /// lower-case letter (ToshDU, SamDU), optionally followed by a lower-case suffix (BMTning).
    /// </summary>
    private static bool IsAbbreviation(ReadOnlySpan<char> w)
    {
        int upper = 0;
        int letters = 0;
        bool upperAfterLower = false;
        bool seenLower = false;
        int leadingUpper = 0;
        bool inLeading = true;
        foreach (char c in w)
        {
            if (!char.IsLetter(c) || IsApostrophe(c))
            {
                continue;
            }

            letters++;
            if (char.IsUpper(c))
            {
                upper++;
                if (seenLower)
                {
                    upperAfterLower = true;
                }

                if (inLeading)
                {
                    leadingUpper++;
                }
            }
            else
            {
                seenLower = true;
                inLeading = false;
            }
        }

        if (letters == 0)
        {
            return false;
        }

        if (upperAfterLower)
        {
            // ToshDU, OʻzMU — but a word starting in lower case with a capital inside is a typo
            // (oQnuni, gRespublikasining), not an abbreviation.
            return char.IsUpper(w[0]);
        }

        // All capitals, short: BMT, AQSH. Long all-caps words are headings: checked normally.
        if (upper == letters)
        {
            return letters <= 5;
        }

        // Capital run of ≥ 2 then lower-case suffix: BMTning, AQShda.
        return leadingUpper >= 2 && leadingUpper <= 5;
    }
}
