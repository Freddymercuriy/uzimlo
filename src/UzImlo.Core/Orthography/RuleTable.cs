using System.Globalization;

namespace UzImlo.Core.Orthography;

/// <summary>One letter of an alphabet, from <c>alphabets.tsv</c>.</summary>
/// <param name="Lower">Lower-case form (may be two characters: oʻ, sh).</param>
/// <param name="Upper">Upper-/title-case form.</param>
/// <param name="Order">Position in the official letter order.</param>
/// <param name="Class">V vowel, C consonant, S sign.</param>
public sealed record Letter(string Lower, string Upper, int Order, char Class);

/// <summary>The letters of one script and the character classes used by rule conditions.</summary>
public sealed class Alphabet
{
    private readonly HashSet<char> _vowels = [];
    private readonly HashSet<char> _consonants = [];
    private readonly HashSet<char> _letters = [];

    /// <summary>Creates an alphabet from its letters.</summary>
    public Alphabet(Script script, IReadOnlyList<Letter> letters)
    {
        Script = script;
        Letters = letters;
        foreach (var l in letters)
        {
            foreach (char c in l.Lower)
            {
                _letters.Add(c);
            }

            // Single-character letters define the character classes; digraphs (oʻ, gʻ, sh) are
            // resolved by looking at the character before the modifier (see IsVowelAt).
            if (l.Lower.Length == 1)
            {
                (l.Class == 'V' ? _vowels : l.Class == 'C' ? _consonants : null)?.Add(l.Lower[0]);
            }
        }
    }

    /// <summary>The script.</summary>
    public Script Script { get; }

    /// <summary>Letters in official order.</summary>
    public IReadOnlyList<Letter> Letters { get; }

    /// <summary>True if <paramref name="c"/> (lower case) is a letter of this script.</summary>
    public bool IsLetter(char c) => _letters.Contains(c);

    /// <summary>
    /// True if the letter ending at <paramref name="index"/> of <paramref name="s"/> is a vowel.
    /// A modifier ʻ belongs to the preceding o (vowel oʻ) or g (consonant gʻ).
    /// </summary>
    public bool IsVowelAt(string s, int index)
    {
        if (index < 0 || index >= s.Length)
        {
            return false;
        }

        char c = s[index];
        if (c == 'ʻ' && index > 0)
        {
            return s[index - 1] == 'o';
        }

        return _vowels.Contains(c);
    }

    /// <summary>True if the letter ending at <paramref name="index"/> is a consonant.</summary>
    public bool IsConsonantAt(string s, int index)
    {
        if (index < 0 || index >= s.Length)
        {
            return false;
        }

        char c = s[index];
        if (c == 'ʻ' && index > 0)
        {
            return s[index - 1] == 'g';
        }

        return _consonants.Contains(c);
    }
}

/// <summary>A conversion rule: <see cref="From"/> → <see cref="To"/> when all conditions hold.</summary>
public sealed record TransliterationRule(string From, string To, IReadOnlyList<RuleCondition> Conditions, int Line);

/// <summary>Kinds of rule conditions (see data/orthography/README.md).</summary>
public enum ConditionKind : byte
{
    /// <summary>At the start of a word or hyphenated part.</summary>
    Start,

    /// <summary>At the end of a word or hyphenated part.</summary>
    End,

    /// <summary>The previous character is in the set.</summary>
    After,

    /// <summary>The next character after the match is in the set.</summary>
    Before,

    /// <summary>The text after the match starts with one of the '|'-separated sequences.</summary>
    Followed,
}

/// <summary>A rule condition, possibly negated.</summary>
/// <param name="Kind">Kind of test.</param>
/// <param name="Negated">True for <c>!cond</c>.</param>
/// <param name="Set">Literal characters, or a class name starting with '@'.</param>
public sealed record RuleCondition(ConditionKind Kind, bool Negated, string Set);

/// <summary>An ordered rule table for one direction (e.g. <c>cyr-lat95.tsv</c>).</summary>
public sealed class RuleTable
{
    private readonly Dictionary<char, TransliterationRule[]> _byFirstChar;

    private RuleTable(string name, Script from, Script to, List<TransliterationRule> rules)
    {
        Name = name;
        From = from;
        To = to;
        Rules = rules;
        // Longest "from" first; among equal lengths keep file order (stable sort).
        _byFirstChar = rules
            .GroupBy(r => r.From[0])
            .ToDictionary(
                g => g.Key,
                g => g.Select((r, i) => (r, i)).OrderByDescending(x => x.r.From.Length).ThenBy(x => x.i).Select(x => x.r).ToArray());
    }

    /// <summary>Table name (file name without extension).</summary>
    public string Name { get; }

    /// <summary>Source script.</summary>
    public Script From { get; }

    /// <summary>Target script.</summary>
    public Script To { get; }

    /// <summary>All rules in file order.</summary>
    public IReadOnlyList<TransliterationRule> Rules { get; }

    /// <summary>Rules whose source starts with <paramref name="c"/>, longest first.</summary>
    internal TransliterationRule[]? Candidates(char c) => _byFirstChar.GetValueOrDefault(c);

    /// <summary>Parses a rule file (see data/orthography/README.md).</summary>
    public static RuleTable Parse(string name, Script from, Script to, TextReader reader)
    {
        var rules = new List<TransliterationRule>();
        int lineNo = 0;
        while (reader.ReadLine() is { } raw)
        {
            lineNo++;
            if (raw.Length == 0 || raw[0] == '#')
            {
                continue;
            }

            string line = StripComment(raw);
            string[] cols = line.Split('\t');
            if (cols.Length == 0 || cols[0].Length == 0)
            {
                continue;
            }

            string source = cols[0].Trim().ToLowerInvariant();
            string target = cols.Length > 1 ? cols[1].Trim() : string.Empty;
            var conditions = new List<RuleCondition>();
            if (cols.Length > 2 && cols[2].Trim().Length > 0)
            {
                foreach (string part in cols[2].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    conditions.Add(ParseCondition(part, name, lineNo));
                }
            }

            rules.Add(new TransliterationRule(source, target, conditions, lineNo));
        }

        if (rules.Count == 0)
        {
            throw new InvalidDataException($"{name}: no rules");
        }

        return new RuleTable(name, from, to, rules);
    }

    private static string StripComment(string line)
    {
        // A comment starts with a tab followed by '#', or a '#' in the "when"/note column.
        int i = line.IndexOf("\t#", StringComparison.Ordinal);
        return (i >= 0 ? line[..i] : line).TrimEnd();
    }

    private static RuleCondition ParseCondition(string text, string file, int line)
    {
        bool negated = text.StartsWith('!');
        string body = negated ? text[1..] : text;
        int eq = body.IndexOf('=', StringComparison.Ordinal);
        string key = (eq >= 0 ? body[..eq] : body).ToLowerInvariant();
        string set = eq >= 0 ? body[(eq + 1)..] : string.Empty;
        ConditionKind kind = key switch
        {
            "start" => ConditionKind.Start,
            "end" => ConditionKind.End,
            "after" => ConditionKind.After,
            "before" => ConditionKind.Before,
            "followed" => ConditionKind.Followed,
            _ => throw new InvalidDataException(string.Create(CultureInfo.InvariantCulture, $"{file}:{line}: unknown condition '{text}'")),
        };
        if (kind is ConditionKind.After or ConditionKind.Before or ConditionKind.Followed && set.Length == 0)
        {
            throw new InvalidDataException(string.Create(CultureInfo.InvariantCulture, $"{file}:{line}: '{key}' needs a set"));
        }

        return new RuleCondition(kind, negated, set);
    }
}
