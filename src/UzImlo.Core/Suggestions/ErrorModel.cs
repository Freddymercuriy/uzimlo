using System.Globalization;

namespace UzImlo.Core.Suggestions;

/// <summary>
/// Weighted edit costs for one script family (<c>data/orthography/confusions-*.tsv</c>, brief §6.5):
/// cheap Uzbek confusions (x↔h, q↔k, х↔ҳ, ў↔у …), cheap missing/extra ʻ ʼ ъ ь, doubled consonants,
/// adjacent keyboard keys, case differences. Everything else costs 1. Immutable, thread-safe.
/// </summary>
public sealed class ErrorModel
{
    /// <summary>Cost of an ordinary edit.</summary>
    public const double DefaultCost = 1.0;

    private readonly Dictionary<(char Typed, char Intended), double> _sub = [];
    private readonly Dictionary<char, double> _ins = [];
    private readonly Dictionary<char, double> _del = [];
    private readonly double _double;
    private readonly double _case;

    private ErrorModel(IEnumerable<string[]> rows)
    {
        double key = DefaultCost;
        var layout = new List<string>();
        _double = DefaultCost;
        _case = DefaultCost;
        foreach (var r in rows)
        {
            switch (r[0])
            {
                case "sub" when r.Length >= 4 && r[1].Length == 1 && r[2].Length == 1:
                    double c = Parse(r[3]);
                    _sub[(r[1][0], r[2][0])] = c;
                    _sub[(r[2][0], r[1][0])] = Math.Min(c, _sub.GetValueOrDefault((r[2][0], r[1][0]), c));
                    break;
                case "ins" when r.Length >= 3 && r[1].Length == 1:
                    _ins[r[1][0]] = Parse(r[2]);
                    break;
                case "del" when r.Length >= 3 && r[1].Length == 1:
                    _del[r[1][0]] = Parse(r[2]);
                    break;
                case "dbl":
                    _double = Parse(r[^1]);
                    break;
                case "case":
                    _case = Parse(r[^1]);
                    break;
                case "key":
                    key = Parse(r[^1]);
                    break;
                case "layout" when r.Length >= 2:
                    layout.Add(r[1]);
                    break;
            }
        }

        // Adjacent keys (8-neighbourhood on the layout grid), unless a cheaper confusion exists.
        for (int row = 0; row < layout.Count; row++)
        {
            for (int col = 0; col < layout[row].Length; col++)
            {
                for (int dr = -1; dr <= 1; dr++)
                {
                    int r2 = row + dr;
                    if (r2 < 0 || r2 >= layout.Count)
                    {
                        continue;
                    }

                    for (int dc = -1; dc <= 1; dc++)
                    {
                        int c2 = col + dc;
                        if ((dr == 0 && dc == 0) || c2 < 0 || c2 >= layout[r2].Length)
                        {
                            continue;
                        }

                        var pair = (layout[row][col], layout[r2][c2]);
                        if (!_sub.ContainsKey(pair))
                        {
                            _sub[pair] = key;
                        }
                    }
                }
            }
        }
    }

    /// <summary>Loads a model from TSV rows (see the data files).</summary>
    public static ErrorModel Parse(TextReader reader)
    {
        var rows = new List<string[]>();
        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            rows.Add(line.Split('\t'));
        }

        return new ErrorModel(rows);
    }

    /// <summary>The embedded model for <paramref name="script"/> (Latin models serve lat95 and lat26).</summary>
    public static ErrorModel For(Script script) => script == Script.Cyrillic ? Cyrillic.Value : Latin.Value;

    private static readonly Lazy<ErrorModel> Latin = new(() => Load("confusions-lat.tsv"));
    private static readonly Lazy<ErrorModel> Cyrillic = new(() => Load("confusions-cyr.tsv"));

    /// <summary>Cost of the typed character <paramref name="typed"/> standing for <paramref name="intended"/>.</summary>
    public double Substitute(char typed, char intended)
    {
        if (typed == intended)
        {
            return 0;
        }

        if (char.ToLowerInvariant(typed) == char.ToLowerInvariant(intended))
        {
            return _case;
        }

        if (_sub.TryGetValue((char.ToLowerInvariant(typed), char.ToLowerInvariant(intended)), out double c))
        {
            return c;
        }

        return DefaultCost;
    }

    /// <summary>
    /// Cost of <paramref name="intended"/> missing from the typed word (it is in the dictionary word);
    /// cheap when it doubles the previous dictionary letter (aval → avval).
    /// </summary>
    public double Insert(char intended, char previousIntended)
    {
        if (intended == previousIntended && char.IsLetter(intended))
        {
            return Math.Min(_double, _ins.GetValueOrDefault(intended, DefaultCost));
        }

        return _ins.GetValueOrDefault(char.ToLowerInvariant(intended), DefaultCost);
    }

    /// <summary>
    /// Cost of an extra typed character <paramref name="typed"/>; cheap when it repeats the previous
    /// typed letter (avvval → avval).
    /// </summary>
    public double Delete(char typed, char previousTyped)
    {
        if (typed == previousTyped && char.IsLetter(typed))
        {
            return Math.Min(_double, _del.GetValueOrDefault(typed, DefaultCost));
        }

        return _del.GetValueOrDefault(char.ToLowerInvariant(typed), DefaultCost);
    }

    /// <summary>Cost of swapping two adjacent letters.</summary>
    public double Transpose => 0.8;

    private static ErrorModel Load(string name)
    {
        var stream = typeof(ErrorModel).Assembly.GetManifestResourceStream("UzImlo.Orthography." + name)
            ?? throw new InvalidDataException($"Embedded error model missing: {name}");
        using var r = new StreamReader(stream);
        return Parse(r);
    }

    private static double Parse(string s) => double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
}
