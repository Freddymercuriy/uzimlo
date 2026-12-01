using UzImlo.Core.Automata;
using UzImlo.Core.Data;
using UzImlo.Core.Text;

namespace UzImlo.Core.Suggestions;

/// <summary>A correction candidate.</summary>
/// <param name="Word">The suggested spelling (capitalised like the input).</param>
/// <param name="Cost">Weighted edit distance from the input.</param>
/// <param name="Score">Ranking score: cost minus a frequency bonus (lower is better).</param>
public readonly record struct Suggestion(string Word, double Cost, double Score);

/// <summary>
/// Spelling suggestions (L-09): a depth-first search of the script's automaton that carries one row
/// of a weighted Damerau–Levenshtein matrix per depth and prunes branches whose best cost exceeds
/// the budget, so only valid words are produced. Edit costs come from <see cref="ErrorModel"/>;
/// candidates are ranked by cost and corpus frequency; a missing space is tried by splitting the
/// word. Thread-safe (no shared mutable state).
/// </summary>
public sealed class Suggester
{
    private const double FrequencyWeight = 0.12;
    private readonly LanguageData _data;
    private readonly FrequencyTable? _frequencies;

    /// <summary>Creates a suggester over the compiled data and optional word frequencies.</summary>
    public Suggester(LanguageData data, FrequencyTable? frequencies = null)
    {
        _data = data;
        _frequencies = frequencies;
    }

    /// <summary>Returns up to <paramref name="max"/> suggestions for <paramref name="word"/>, best first.</summary>
    public IReadOnlyList<Suggestion> Suggest(string word, Script script, int max = 7, double budget = 2.0)
    {
        var dfa = _data.Acceptor(script);
        if (dfa is null || word.Length == 0 || word.Length > 40)
        {
            return [];
        }

        string canonical = WordNormalizer.Normalize(word);
        var pattern = WordNormalizer.GetCasePattern(canonical);
        string input = pattern is CasePattern.Title or CasePattern.Upper ? canonical.ToLowerInvariant() : canonical;
        var model = ErrorModel.For(script);

        var found = new Dictionary<string, double>(StringComparer.Ordinal);
        Search(dfa, model, input, budget, found);

        AddSplits(dfa, input, found);
        found.Remove(input);

        var ranked = found
            .Select(kv => new Suggestion(ApplyCase(kv.Key, pattern), kv.Value, kv.Value - (FrequencyWeight * Math.Log10(1 + Frequency(kv.Key, script)))))
            .OrderBy(s => s.Score)
            .ThenBy(s => s.Cost)
            .ThenBy(s => s.Word, StringComparer.Ordinal)
            .ToList();

        // The same word may appear twice after re-casing (kitob / Kitob): keep the best.
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<Suggestion>(max);
        foreach (var s in ranked)
        {
            if (seen.Add(s.Word))
            {
                result.Add(s);
                if (result.Count == max)
                {
                    break;
                }
            }
        }

        return result;
    }

    private double Frequency(string word, Script script) => _frequencies?.Get(script, word) ?? 0;

    private static void Search(Dfa dfa, ErrorModel model, string input, double budget, Dictionary<string, double> found)
    {
        int n = input.Length;
        int maxDepth = n + 6;
        var rows = new double[maxDepth + 1][];
        for (int i = 0; i <= maxDepth; i++)
        {
            rows[i] = new double[n + 1];
        }

        // Row 0: deleting the first j typed characters.
        rows[0][0] = 0;
        for (int j = 1; j <= n; j++)
        {
            rows[0][j] = rows[0][j - 1] + model.Delete(input[j - 1], j > 1 ? input[j - 2] : '\0');
        }

        var path = new char[maxDepth + 1];
        Walk(dfa, model, input, budget, found, rows, path, 0, 0);
    }

    private static void Walk(Dfa dfa, ErrorModel model, string input, double budget, Dictionary<string, double> found,
        double[][] rows, char[] path, int state, int depth)
    {
        int n = input.Length;
        if (depth + 1 >= rows.Length)
        {
            return;
        }

        var prev = rows[depth];
        var cur = rows[depth + 1];
        int end = dfa.EndTransition(state);
        for (int t = dfa.FirstTransition(state); t < end; t++)
        {
            char c = dfa.CharOf(dfa.TransitionSymbol(t));
            char prevIntended = depth > 0 ? path[depth - 1] : '\0';
            cur[0] = prev[0] + model.Insert(c, prevIntended);
            double best = cur[0];
            for (int j = 1; j <= n; j++)
            {
                char typed = input[j - 1];
                double v = prev[j - 1] + model.Substitute(typed, c);
                double del = cur[j - 1] + model.Delete(typed, j > 1 ? input[j - 2] : '\0');
                if (del < v)
                {
                    v = del;
                }

                double ins = prev[j] + model.Insert(c, prevIntended);
                if (ins < v)
                {
                    v = ins;
                }

                if (depth > 0 && j > 1 && typed == prevIntended && input[j - 2] == c && typed != c)
                {
                    double tr = rows[depth - 1][j - 2] + model.Transpose;
                    if (tr < v)
                    {
                        v = tr;
                    }
                }

                cur[j] = v;
                if (v < best)
                {
                    best = v;
                }
            }

            if (best > budget)
            {
                continue;
            }

            path[depth] = c;
            int next = dfa.TransitionTarget(t);
            if (dfa.IsFinal(next) && cur[n] <= budget)
            {
                string w = new(path, 0, depth + 1);
                if (!found.TryGetValue(w, out double old) || cur[n] < old)
                {
                    found[w] = cur[n];
                }
            }

            Walk(dfa, model, input, budget, found, rows, path, next, depth + 1);

            // The recursion reused rows[depth + 2 …]; rows[depth + 1] still holds this branch's row
            // until the next transition overwrites it.
        }
    }

    /// <summary>Missing space: kitobjuda → "kitob juda".</summary>
    private static void AddSplits(Dfa dfa, string input, Dictionary<string, double> found)
    {
        for (int i = 2; i <= input.Length - 2; i++)
        {
            var left = input.AsSpan(0, i);
            var right = input.AsSpan(i);
            if (dfa.Accepts(left) && dfa.Accepts(right))
            {
                string w = string.Concat(left, " ", right);
                found.TryAdd(w, 0.6);
            }
        }
    }

    private static string ApplyCase(string word, CasePattern pattern) => pattern switch
    {
        CasePattern.Upper => word.ToUpperInvariant(),
        CasePattern.Title when word.Length > 0 && char.IsLower(word[0]) => string.Concat(char.ToUpperInvariant(word[0]).ToString(), word.AsSpan(1)),
        _ => word,
    };
}

/// <summary>Word-form frequencies per script for ranking suggestions (corpus counts).</summary>
public sealed class FrequencyTable
{
    private readonly Dictionary<string, int>[] _tables = [new(StringComparer.Ordinal), new(StringComparer.Ordinal), new(StringComparer.Ordinal), new(StringComparer.Ordinal)];

    /// <summary>Count of <paramref name="word"/> in <paramref name="script"/> (0 if unknown).</summary>
    public int Get(Script script, string word) => _tables[(int)script].GetValueOrDefault(word);

    /// <summary>Number of entries for a script.</summary>
    public int Count(Script script) => _tables[(int)script].Count;

    /// <summary>Adds or replaces a count.</summary>
    public void Set(Script script, string word, int count) => _tables[(int)script][word] = count;

    /// <summary>
    /// Loads <c>freq-cyr.tsv</c> and <c>freq-lat95.tsv</c> (word TAB count) from <paramref name="directory"/>;
    /// `lat26` counts are derived from `lat95` (ADR 0003).
    /// </summary>
    public static FrequencyTable? Load(string directory)
    {
        var table = new FrequencyTable();
        bool any = false;
        foreach (var script in new[] { Script.Cyrillic, Script.Latin95 })
        {
            string path = Path.Combine(directory, $"freq-{script.Id()}.tsv");
            if (!File.Exists(path))
            {
                continue;
            }

            any = true;
            foreach (string line in File.ReadLines(path))
            {
                if (line.Length == 0 || line[0] == '#')
                {
                    continue;
                }

                int tab = line.IndexOf('\t', StringComparison.Ordinal);
                if (tab > 0 && int.TryParse(line.AsSpan(tab + 1), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int count))
                {
                    string word = line[..tab];
                    table._tables[(int)script][word] = count;
                    if (script == Script.Latin95)
                    {
                        table._tables[(int)Script.Latin26][LatinOrthography.ToLat26(word)] = count;
                    }
                }
            }
        }

        return any ? table : null;
    }
}
