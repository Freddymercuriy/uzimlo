namespace UzImlo.Core.Text;

/// <summary>Letter statistics of one word, used for script detection and homoglyph checks.</summary>
/// <param name="Cyrillic">Number of Cyrillic letters.</param>
/// <param name="Latin">Number of Latin letters (including ö ğ ş ç).</param>
/// <param name="Lat26Markers">Letters specific to the reformed alphabet: ö ğ ş ç.</param>
/// <param name="Lat95Markers">Spellings that exist only in the 1995 alphabet: oʻ, gʻ, ch, sʼh.</param>
/// <param name="Other">Letters of other scripts (Greek, Arabic …).</param>
/// <param name="ShDigraphs">Occurrences of "sh": ш in `lat95`, but s + h in `lat26` (decided by the document).</param>
public readonly record struct WordLetters(int Cyrillic, int Latin, int Lat26Markers, int Lat95Markers, int Other, int ShDigraphs = 0)
{
    /// <summary>True if the word mixes Cyrillic and Latin letters.</summary>
    public bool IsMixed => Cyrillic > 0 && Latin > 0;

    /// <summary>True if the word is written the same in `lat95` and `lat26`.</summary>
    public bool IsNeutralLatin => Lat26Markers == 0 && Lat95Markers == 0 && ShDigraphs == 0;
}

/// <summary>
/// Detects the script of words and documents and finds Latin/Cyrillic look-alike letters
/// (homoglyphs) inside words. Thread-safe.
/// </summary>
public static class ScriptDetector
{
    // Latin ↔ Cyrillic look-alikes, from data/orthography/homoglyphs.tsv.
    private static readonly Lazy<Dictionary<char, char>> LatinToCyrillicMap = new(() =>
        Orthography.OrthographyData.Embedded.Homoglyphs.ToDictionary(h => h.Latin, h => h.Cyrillic));

    private static readonly Lazy<Dictionary<char, char>> CyrillicToLatinMap = new(() =>
        Orthography.OrthographyData.Embedded.Homoglyphs.ToDictionary(h => h.Cyrillic, h => h.Latin));

    /// <summary>True for Cyrillic letters (U+0400–U+052F).</summary>
    public static bool IsCyrillic(char c) => c is >= 'Ѐ' and <= 'ԯ';

    /// <summary>True for Latin letters (ASCII and Latin-1/Extended-A/B letters).</summary>
    public static bool IsLatin(char c) =>
        char.IsAsciiLetter(c) || (c is >= 'À' and <= 'ɏ' && c != '×' && c != '÷');

    /// <summary>Counts the letters of <paramref name="word"/> by script.</summary>
    public static WordLetters Count(ReadOnlySpan<char> word)
    {
        int cyr = 0, lat = 0, l26 = 0, l95 = 0, other = 0, sh = 0;
        for (int i = 0; i < word.Length; i++)
        {
            char c = word[i];
            if (IsCyrillic(c))
            {
                cyr++;
            }
            else if (IsLatin(c))
            {
                lat++;
                char n = i + 1 < word.Length ? word[i + 1] : '\0';
                char n2 = i + 2 < word.Length ? word[i + 2] : '\0';
                if (c is 'ö' or 'Ö' or 'ğ' or 'Ğ' or 'ş' or 'Ş' or 'ç' or 'Ç' or 'ș' or 'Ș' or 'ǧ' or 'Ǧ')
                {
                    l26++;
                }
                else if ((c is 'o' or 'O' or 'g' or 'G') && Tokenizer.IsApostrophe(n))
                {
                    l95++; // oʻ, gʻ
                }
                else if ((c is 'c' or 'C') && n is 'h' or 'H')
                {
                    l95++; // ch
                }
                else if ((c is 's' or 'S') && Tokenizer.IsApostrophe(n) && n2 is 'h' or 'H')
                {
                    l95++; // sʼh
                }
                else if ((c is 's' or 'S') && n is 'h' or 'H')
                {
                    sh++;
                }
            }
            else if (char.IsLetter(c) && !Tokenizer.IsApostrophe(c))
            {
                other++;
            }
        }

        return new WordLetters(cyr, lat, l26, l95, other, sh);
    }

    /// <summary>
    /// Script of a single word. Latin words without distinguishing letters are reported as
    /// <see cref="Script.Latin95"/>; use <see cref="Resolve"/> with the document script to refine.
    /// </summary>
    public static Script DetectWord(ReadOnlySpan<char> word) => Resolve(word, Script.Latin95);

    /// <summary>
    /// Script used to check or convert a word inside a document whose dominant Latin orthography is
    /// <paramref name="documentLatin"/>: words without 1995/2026-specific letters, and words whose
    /// only clue is "sh" (ш in `lat95`, s + h in `lat26`), follow the document.
    /// </summary>
    public static Script Resolve(ReadOnlySpan<char> word, Script documentLatin)
    {
        var n = Count(word);
        if (n.Cyrillic == 0 && n.Latin == 0)
        {
            return Script.Unknown;
        }

        if (n.Cyrillic >= n.Latin)
        {
            return Script.Cyrillic;
        }

        if (n.Lat26Markers > 0 && n.Lat95Markers == 0)
        {
            return Script.Latin26;
        }

        if (n.Lat95Markers > 0)
        {
            return Script.Latin95;
        }

        return documentLatin == Script.Latin26 ? Script.Latin26 : Script.Latin95;
    }

    /// <summary>Script statistics of a whole text: dominant script and Latin orthography.</summary>
    public static DocumentScripts DetectDocument(string text)
    {
        int cyrWords = 0, latWords = 0, lat26 = 0, lat95 = 0;
        foreach (var t in Tokenizer.Tokenize(text))
        {
            if (t.Kind != TokenKind.Word)
            {
                continue;
            }

            var n = Count(text.AsSpan(t.Start, t.Length));
            if (n.Cyrillic > n.Latin)
            {
                cyrWords++;
            }
            else if (n.Latin > 0)
            {
                latWords++;
                if (n.Lat26Markers > 0)
                {
                    lat26++;
                }

                if (n.Lat95Markers > 0 || n.ShDigraphs > 0)
                {
                    lat95++;
                }
            }
        }

        Script latin = lat26 > lat95 ? Script.Latin26 : Script.Latin95;
        Script dominant = cyrWords == 0 && latWords == 0 ? Script.Unknown
            : cyrWords >= latWords ? Script.Cyrillic : latin;
        return new DocumentScripts(dominant, latin, cyrWords, latWords);
    }

    /// <summary>
    /// If <paramref name="word"/> mixes scripts and every minority letter has a look-alike in the
    /// majority script, returns the repaired single-script word; otherwise null.
    /// </summary>
    public static string? FixHomoglyphs(ReadOnlySpan<char> word)
    {
        var n = Count(word);
        if (!n.IsMixed)
        {
            return null;
        }

        bool toCyrillic = n.Cyrillic >= n.Latin;
        var map = toCyrillic ? LatinToCyrillicMap.Value : CyrillicToLatinMap.Value;
        var chars = word.ToArray();
        for (int i = 0; i < chars.Length; i++)
        {
            bool minority = toCyrillic ? IsLatin(chars[i]) : IsCyrillic(chars[i]);
            if (!minority)
            {
                continue;
            }

            if (!map.TryGetValue(chars[i], out char repl))
            {
                return null;
            }

            chars[i] = repl;
        }

        return new string(chars);
    }
}

/// <summary>Script statistics of a document.</summary>
/// <param name="Dominant">Script of the majority of words.</param>
/// <param name="Latin">Dominant Latin orthography (lat95 unless lat26 letters dominate).</param>
/// <param name="CyrillicWords">Number of Cyrillic words.</param>
/// <param name="LatinWords">Number of Latin words.</param>
public readonly record struct DocumentScripts(Script Dominant, Script Latin, int CyrillicWords, int LatinWords)
{
    /// <summary>True if both Cyrillic and Latin words occur.</summary>
    public bool IsMixed => CyrillicWords > 0 && LatinWords > 0;
}
