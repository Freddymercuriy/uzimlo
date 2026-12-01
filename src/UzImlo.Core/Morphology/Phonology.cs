using UzImlo.Core.Text;

namespace UzImlo.Core.Morphology;

/// <summary>
/// Sound changes at morpheme boundaries (1995 rules, rules 31–35), for `lat95` and Cyrillic text:
/// context features of a segment end, k→g / q→gʻ, vowel drop, final a→o / i→u, geminate reduction.
/// Thread-safe.
/// </summary>
public static class Phonology
{
    private const char Okina = WordNormalizer.Okina;

    /// <summary>Context flags of the end of a `lat95` segment.</summary>
    public static PhonContext ContextOf(string lat95)
    {
        if (lat95.Length == 0)
        {
            return PhonContext.None;
        }

        char last = lat95[^1];
        bool vowel = IsLatinVowel(last) || (last == Okina && lat95.Length > 1 && lat95[^2] == 'o');
        PhonContext ctx = vowel ? PhonContext.V : PhonContext.C;
        switch (last)
        {
            case 'k': ctx |= PhonContext.K; break;
            case 'q': ctx |= PhonContext.Q; break;
            case 'a': ctx |= PhonContext.A; break;
            case 'i': ctx |= PhonContext.I; break;
            case 'l': ctx |= PhonContext.L; break;
            case 'z': ctx |= PhonContext.Z; break;
        }

        if (lat95.EndsWith("iy", StringComparison.Ordinal))
        {
            ctx |= PhonContext.IY;
        }

        if (!vowel && IsVoicedFinal(lat95) && SyllableCount(lat95) == 1)
        {
            ctx |= PhonContext.VM;
        }

        return ctx;
    }

    /// <summary>Number of vowels (syllables) in a `lat95` word (oʻ counts once).</summary>
    public static int SyllableCount(string lat95)
    {
        int n = 0;
        foreach (char c in lat95)
        {
            if (IsLatinVowel(char.ToLowerInvariant(c)))
            {
                n++;
            }
        }

        return n;
    }

    /// <summary>k → g, q → gʻ at the end (tilak → tilag, qishloq → qishlogʻ); null if not applicable.</summary>
    public static string? AlternateKq(string lat95) =>
        lat95.Length == 0 ? null
        : lat95[^1] == 'k' ? lat95[..^1] + "g"
        : lat95[^1] == 'q' ? lat95[..^1] + "g" + Okina
        : null;

    /// <summary>Cyrillic k → г, қ → ғ at the end; null if not applicable.</summary>
    public static string? AlternateKqCyrillic(string cyr) =>
        cyr.Length == 0 ? null
        : cyr[^1] == 'к' ? cyr[..^1] + "г"
        : cyr[^1] == 'қ' ? cyr[..^1] + "ғ"
        : null;

    /// <summary>
    /// Drops the vowel of the last syllable of a consonant-final word (burun → burn, ogʻiz → ogʻz,
    /// shahar → shahr, koʻngil → koʻngl); null if not applicable.
    /// </summary>
    public static string? DropLastVowel(string lat95)
    {
        if (lat95.Length < 3 || IsLatinVowel(lat95[^1]))
        {
            return null;
        }

        for (int i = lat95.Length - 2; i > 0; i--)
        {
            if (IsLatinVowel(lat95[i]))
            {
                // oʻ: remove the modifier together with the o.
                int len = i + 1 < lat95.Length && lat95[i] == 'o' && lat95[i + 1] == Okina ? 2 : 1;
                return lat95.Remove(i, len);
            }
        }

        return null;
    }

    /// <summary>Cyrillic counterpart of <see cref="DropLastVowel"/>.</summary>
    public static string? DropLastVowelCyrillic(string cyr)
    {
        if (cyr.Length < 3 || IsCyrillicVowel(cyr[^1]))
        {
            return null;
        }

        for (int i = cyr.Length - 2; i > 0; i--)
        {
            if (IsCyrillicVowel(cyr[i]))
            {
                return cyr.Remove(i, 1);
            }
        }

        return null;
    }

    /// <summary>Final a → o, i → u (ishla → ishlo, oʻqi → oʻqu); null if not applicable.</summary>
    public static string? ChangeFinalVowel(string text) =>
        text.Length == 0 ? null
        : text[^1] switch
        {
            'a' => text[..^1] + "o",
            'i' => text[..^1] + "u",
            'а' => text[..^1] + "о",
            'и' => text[..^1] + "у",
            _ => null,
        };

    /// <summary>The doubled final consonant of metall, kilogramm (lat95 or Cyrillic), or '\0'.</summary>
    public static char GeminateFinal(string text)
    {
        if (text.Length < 3)
        {
            return '\0';
        }

        char a = text[^1];
        char b = text[^2];
        return a == b && char.IsLetter(a) && !IsLatinVowel(a) && !IsCyrillicVowel(a) ? a : '\0';
    }

    /// <summary>True for a, e, i, o, u.</summary>
    public static bool IsLatinVowel(char c) => c is 'a' or 'e' or 'i' or 'o' or 'u';

    /// <summary>True for Cyrillic vowels.</summary>
    public static bool IsCyrillicVowel(char c) => c is 'а' or 'е' or 'ё' or 'и' or 'о' or 'у' or 'э' or 'ю' or 'я' or 'ў';

    private static bool IsVoicedFinal(string lat95)
    {
        char last = lat95[^1];
        if (last == Okina)
        {
            return lat95.Length > 1 && lat95[^2] == 'g'; // gʻ
        }

        if (last == 'g' && lat95.Length > 1 && lat95[^2] == 'n')
        {
            return true; // ng
        }

        return last is 'b' or 'd' or 'g' or 'j' or 'l' or 'm' or 'n' or 'r' or 'v' or 'y' or 'z';
    }
}
