using System.Text;
using UzImlo.Core.Text;

namespace UzImlo.Core.Orthography;

/// <summary>
/// Applies one <see cref="RuleTable"/> to a single word (letters, apostrophes, hyphens).
/// Matching is case-insensitive on the lower-cased word; the capitalisation of each source letter
/// is re-applied to its output: a capital that becomes two letters is title-case (Ш → Sh) unless
/// the word is written in capitals around it (ШАҲАР → SHAHAR). Thread-safe.
/// </summary>
public sealed class RuleTransliterator
{
    private readonly RuleTable _table;
    private readonly Alphabet _source;

    /// <summary>Creates the transliterator for <paramref name="table"/> over the source alphabet.</summary>
    public RuleTransliterator(RuleTable table, Alphabet sourceAlphabet)
    {
        _table = table;
        _source = sourceAlphabet;
    }

    /// <summary>The rule table.</summary>
    public RuleTable Table => _table;

    /// <summary>Converts one word; characters without a rule are copied unchanged.</summary>
    public string Convert(string word)
    {
        if (word.Length == 0)
        {
            return word;
        }

        string lower = word.ToLowerInvariant();
        var sb = new StringBuilder(word.Length + 4);
        int i = 0;
        while (i < lower.Length)
        {
            var rule = Match(lower, i);
            if (rule is null)
            {
                sb.Append(word[i]);
                i++;
                continue;
            }

            int end = i + rule.From.Length;
            AppendCased(sb, rule.To, word, i, end);
            i = end;
        }

        return sb.ToString();
    }

    private TransliterationRule? Match(string s, int i)
    {
        var candidates = _table.Candidates(s[i]);
        if (candidates is null)
        {
            return null;
        }

        foreach (var rule in candidates)
        {
            if (string.CompareOrdinal(s, i, rule.From, 0, rule.From.Length) != 0 || i + rule.From.Length > s.Length)
            {
                continue;
            }

            if (ConditionsHold(rule, s, i, i + rule.From.Length))
            {
                return rule;
            }
        }

        return null;
    }

    private bool ConditionsHold(TransliterationRule rule, string s, int start, int end)
    {
        foreach (var c in rule.Conditions)
        {
            bool value = c.Kind switch
            {
                ConditionKind.Start => start == 0 || IsPartSeparator(s[start - 1]),
                ConditionKind.End => end == s.Length || IsPartSeparator(s[end]),
                ConditionKind.After => start > 0 && InSet(s, start - 1, c.Set),
                ConditionKind.Before => end < s.Length && InSet(s, end, c.Set),
                ConditionKind.Followed => FollowedBy(s, end, c.Set),
                _ => false,
            };
            if (value == c.Negated)
            {
                return false;
            }
        }

        return true;
    }

    private static bool FollowedBy(string s, int index, string alternatives)
    {
        foreach (string seq in alternatives.Split('|'))
        {
            if (seq.Length > 0 && index + seq.Length <= s.Length && string.CompareOrdinal(s, index, seq, 0, seq.Length) == 0)
            {
                return true;
            }
        }

        return false;
    }

    private bool InSet(string s, int index, string set) => set switch
    {
        "@vowel" => _source.IsVowelAt(s, index),
        "@consonant" => _source.IsConsonantAt(s, index),
        "@letter" => _source.IsLetter(s[index]),
        _ => set.Contains(s[index], StringComparison.Ordinal),
    };

    private static bool IsPartSeparator(char c) => Tokenizer.IsHyphen(c) || !(char.IsLetter(c) || Tokenizer.IsApostrophe(c));

    /// <summary>Appends <paramref name="output"/> with the capitalisation of source[start..end).</summary>
    private static void AppendCased(StringBuilder sb, string output, string source, int start, int end)
    {
        if (output.Length == 0)
        {
            return;
        }

        char first = source[start];
        bool upper = char.IsUpper(first);
        if (!upper && !char.IsLower(first))
        {
            // A caseless sign (ʼ ↔ ъ): upper case only inside a word written in capitals (TAʼMINLASH → ТАЪМИНЛАШ).
            upper = output.Any(char.IsLower) && CapitalsAround(source, start, end);
        }

        if (!upper)
        {
            sb.Append(output);
            return;
        }

        if (output.Length == 1 || AllCapsContext(source, start, end))
        {
            sb.Append(output.ToUpperInvariant());
            return;
        }

        // Title case: first letter upper, the rest lower (Sh, Ch, Ye, Oʻ, Ts).
        sb.Append(char.ToUpperInvariant(output[0]));
        sb.Append(output.AsSpan(1));
    }

    /// <summary>True if the nearest letters on both sides (where present) are capitals.</summary>
    private static bool CapitalsAround(string source, int start, int end)
    {
        int prev = start - 1;
        while (prev >= 0 && !char.IsLetter(source[prev]))
        {
            prev--;
        }

        int next = end;
        while (next < source.Length && !char.IsLetter(source[next]))
        {
            next++;
        }

        bool hasPrev = prev >= 0 && char.IsUpper(source[prev]);
        bool hasNext = next < source.Length && char.IsUpper(source[next]);
        bool prevExists = prev >= 0;
        bool nextExists = next < source.Length;
        return (hasPrev || !prevExists) && (hasNext || !nextExists) && (prevExists || nextExists);
    }

    /// <summary>
    /// True if the letters around source[start..end) are capitals: the next letter is upper case, or
    /// there is no next letter and the previous letter is upper case (ШАҲАР, ТОШКЕНТ, АҚШ).
    /// </summary>
    private static bool AllCapsContext(string source, int start, int end)
    {
        // Inside a multi-character source unit (SH, OʻZ …) the remaining letters decide.
        for (int k = start + 1; k < end; k++)
        {
            if (char.IsLetter(source[k]) && !Tokenizer.IsApostrophe(source[k]))
            {
                return char.IsUpper(source[k]);
            }
        }

        for (int k = end; k < source.Length; k++)
        {
            char c = source[k];
            if (Tokenizer.IsApostrophe(c))
            {
                continue;
            }

            if (!char.IsLetter(c))
            {
                break;
            }

            return char.IsUpper(c);
        }

        for (int k = start - 1; k >= 0; k--)
        {
            char c = source[k];
            if (Tokenizer.IsApostrophe(c))
            {
                continue;
            }

            if (!char.IsLetter(c))
            {
                break;
            }

            return char.IsUpper(c);
        }

        return false; // a single capital letter: Ш → Sh, Ш. → Sh.
    }
}
