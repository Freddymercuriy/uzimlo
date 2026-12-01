using System.Text;

namespace UzImlo.Core.Text;

/// <summary>
/// Conversion between the 1995 Latin alphabet (`lat95`) and the reformed alphabet (`lat26`) for
/// canonical words: oʻ↔ö, gʻ↔ğ, sh↔ş, ch↔ç, and the provisional sʼh↔sh rule (ADR 0003).
/// Case-aware. Thread-safe.
/// </summary>
public static class LatinOrthography
{
    /// <summary>Converts a canonical `lat95` word to `lat26`.</summary>
    public static string ToLat26(string word)
    {
        var sb = new StringBuilder(word.Length);
        for (int i = 0; i < word.Length; i++)
        {
            char c = word[i];
            char next = i + 1 < word.Length ? word[i + 1] : '\0';
            char next2 = i + 2 < word.Length ? word[i + 2] : '\0';

            // sʼh (s + h) → sh: the separator is not needed in lat26.
            if ((c is 's' or 'S') && next == WordNormalizer.Tutuq && next2 is 'h' or 'H')
            {
                sb.Append(c).Append(next2);
                i += 2;
                continue;
            }

            if ((c is 'o' or 'O' or 'g' or 'G') && next == WordNormalizer.Okina)
            {
                sb.Append(c switch { 'o' => 'ö', 'O' => 'Ö', 'g' => 'ğ', _ => 'Ğ' });
                i++;
                continue;
            }

            if ((c is 's' or 'S' or 'c' or 'C') && next is 'h' or 'H')
            {
                bool upper = char.IsUpper(c);
                sb.Append((char.ToLowerInvariant(c), upper) switch
                {
                    ('s', false) => 'ş',
                    ('s', true) => 'Ş',
                    ('c', false) => 'ç',
                    _ => 'Ç',
                });
                i++;
                continue;
            }

            sb.Append(c);
        }

        return sb.ToString();
    }

    /// <summary>Converts a canonical `lat26` word to `lat95`.</summary>
    public static string ToLat95(string word)
    {
        bool allUpper = IsAllUpper(word);
        var sb = new StringBuilder(word.Length + 4);
        for (int i = 0; i < word.Length; i++)
        {
            char c = word[i];
            char next = i + 1 < word.Length ? word[i + 1] : '\0';
            switch (c)
            {
                case 'ö': sb.Append('o').Append(WordNormalizer.Okina); break;
                case 'Ö': sb.Append('O').Append(WordNormalizer.Okina); break;
                case 'ğ': sb.Append('g').Append(WordNormalizer.Okina); break;
                case 'Ğ': sb.Append('G').Append(WordNormalizer.Okina); break;
                case 'ş': sb.Append("sh"); break;
                case 'Ş': sb.Append(allUpper ? "SH" : "Sh"); break;
                case 'ç': sb.Append("ch"); break;
                case 'Ç': sb.Append(allUpper ? "CH" : "Ch"); break;
                case 's' or 'S' when next is 'h' or 'H':
                    // In lat26 "sh" can only be s + h; lat95 writes it sʼh.
                    sb.Append(c).Append(WordNormalizer.Tutuq);
                    break;
                default: sb.Append(c); break;
            }
        }

        return sb.ToString();
    }

    private static bool IsAllUpper(string word)
    {
        int letters = 0;
        foreach (char c in word)
        {
            if (char.IsLetter(c) && !Tokenizer.IsApostrophe(c))
            {
                letters++;
                if (!char.IsUpper(c))
                {
                    return false;
                }
            }
        }

        return letters > 1;
    }
}
