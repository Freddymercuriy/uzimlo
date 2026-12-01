namespace UzImlo.Core.Text;

/// <summary>
/// Recognises words that are clearly not Uzbek (F-17): Latin words with letters Uzbek does not use
/// (w, c outside ch, ä, é, ü …) and Cyrillic words with Russian-only letters (щ, ы). Conservative:
/// anything uncertain is treated as Uzbek and checked. Thread-safe.
/// </summary>
public static class ForeignWordDetector
{
    /// <summary>True if <paramref name="word"/> is clearly Russian, English or another language.</summary>
    public static bool IsClearlyForeign(ReadOnlySpan<char> word, Script script)
    {
        if (script == Script.Cyrillic)
        {
            foreach (char c in word)
            {
                if (c is 'щ' or 'Щ' or 'ы' or 'Ы')
                {
                    return true;
                }
            }

            return false;
        }

        for (int i = 0; i < word.Length; i++)
        {
            char c = char.ToLowerInvariant(word[i]);
            switch (c)
            {
                case 'w':
                    return true;
                case 'c':
                    char next = i + 1 < word.Length ? char.ToLowerInvariant(word[i + 1]) : '\0';
                    if (next != 'h')
                    {
                        return true;
                    }

                    break;
                case >= 'À' and <= 'ɏ':
                    if (script == Script.Latin26 && c is 'ö' or 'ğ' or 'ş' or 'ç')
                    {
                        break;
                    }

                    if (c is 'ö' or 'ğ' or 'ş' or 'ç')
                    {
                        break; // lat26 letters inside a lat95 document: not foreign, checked as lat26
                    }

                    return true;
            }
        }

        return false;
    }
}
