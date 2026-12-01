using System.Globalization;
using UzImlo.Core.Orthography;
using UzImlo.Core.Text;

namespace UzImlo.Core.Tests;

/// <summary>
/// Golden tests on official parallel text (tests/golden/, built by tools/golden/). Targets from the
/// brief: ≥ 2 000 golden pairs, ≥ 99 % of words correct, Cyrillic → Latin → Cyrillic round trip ≥ 98 %,
/// lat95 ↔ lat26 100 % apart from documented differences.
/// </summary>
public class GoldenTransliterationTests(ITestOutputHelper output)
{
    private static readonly Transliterator T = new();

    private static readonly Lazy<List<(string Cyr, string Lat, int Count, string Status)>> Pairs = new(() =>
        TestData.ReadTsv("tests/golden/translit-pairs.tsv")
            .Select(c => (c[0], WordNormalizer.Normalize(c[1]), int.Parse(c[2], CultureInfo.InvariantCulture), c[3]))
            .ToList());

    private static IEnumerable<(string Cyr, string Lat, int Count, string Status)> Usable =>
        Pairs.Value.Where(p => p.Status is "ok" or "lexicon");

    [Fact]
    public void Golden_set_is_large_enough() => Assert.True(Usable.Count() >= 2000, $"usable pairs: {Usable.Count()}");

    [Fact]
    public void Cyrillic_to_latin_is_exact_on_every_golden_pair()
    {
        var wrong = Usable.Where(p => T.ConvertWord(p.Cyr, Script.Cyrillic, Script.Latin95) != p.Lat).ToList();
        long tokens = Usable.Sum(p => (long)p.Count);
        long bad = wrong.Sum(p => (long)p.Count);
        output.WriteLine($"cyr → lat95: {Usable.Count() - wrong.Count}/{Usable.Count()} types, {100.0 * (tokens - bad) / tokens:F3} % of {tokens} tokens");
        Assert.True(wrong.Count == 0, "wrong: " + string.Join(", ", wrong.Take(20).Select(p => $"{p.Cyr}→{T.ConvertWord(p.Cyr, Script.Cyrillic, Script.Latin95)} (expected {p.Lat})")));
    }

    [Fact]
    public void Latin_to_cyrillic_is_exact_on_ok_pairs_and_above_target_overall()
    {
        var ok = Pairs.Value.Where(p => p.Status == "ok").ToList();
        var wrongOk = ok.Where(p => T.ConvertWord(p.Lat, Script.Latin95, Script.Cyrillic) != p.Cyr).ToList();
        Assert.True(wrongOk.Count == 0, "regressions: " + string.Join(", ", wrongOk.Take(20).Select(p => $"{p.Lat}→{T.ConvertWord(p.Lat, Script.Latin95, Script.Cyrillic)} (expected {p.Cyr})")));

        long tokens = Usable.Sum(p => (long)p.Count);
        long good = Usable.Where(p => T.ConvertWord(p.Lat, Script.Latin95, Script.Cyrillic) == p.Cyr).Sum(p => (long)p.Count);
        double accuracy = 100.0 * good / tokens;
        output.WriteLine($"lat95 → cyr: {accuracy:F3} % of {tokens} tokens");
        Assert.True(accuracy >= 99.9, $"lat95 → cyr token accuracy {accuracy:F3} %");
    }

    [Fact]
    public void Cyrillic_latin_cyrillic_round_trip()
    {
        var words = Usable.Select(p => (p.Cyr, p.Count)).ToList();
        var failed = words.Where(w => T.ConvertWord(T.ConvertWord(w.Cyr, Script.Cyrillic, Script.Latin95), Script.Latin95, Script.Cyrillic) != w.Cyr).ToList();
        double types = 100.0 * (words.Count - failed.Count) / words.Count;
        long tokens = words.Sum(w => (long)w.Count);
        double tokenRate = 100.0 * (tokens - failed.Sum(w => (long)w.Count)) / tokens;
        output.WriteLine($"round trip: {types:F2} % of types, {tokenRate:F3} % of tokens; e.g. {string.Join(", ", failed.Take(8).Select(f => f.Cyr))}");
        Assert.True(types >= 98.0, $"round trip {types:F2} % of word types");
    }

    [Fact]
    public void Golden_paragraphs_cyrillic_to_latin()
    {
        var rows = TestData.ReadTsv("tests/golden/translit-paragraphs.tsv").ToList();
        Assert.True(rows.Count >= 200);
        int exact = 0;
        var failures = new List<string>();
        foreach (var r in rows)
        {
            string actual = Canon(T.Convert(r[2], Script.Latin95));
            if (actual == Canon(r[3]))
            {
                exact++;
            }
            else
            {
                failures.Add($"[{r[0]}/{r[1]}] {FirstDifference(actual, Canon(r[3]))}");
            }
        }

        output.WriteLine($"paragraphs cyr → lat95 exact: {exact}/{rows.Count}");
        Assert.True(failures.Count == 0, string.Join("\n", failures.Take(10)));
    }

    [Fact]
    public void Golden_paragraphs_latin_to_cyrillic_words()
    {
        var rows = TestData.ReadTsv("tests/golden/translit-paragraphs.tsv").ToList();
        int words = 0, good = 0;
        foreach (var r in rows)
        {
            var expected = Tokenizer.Tokenize(r[2]).Select(t => t.TextOf(r[2])).ToList();
            string converted = T.Convert(r[3], Script.Cyrillic);
            var actual = Tokenizer.Tokenize(converted).Select(t => t.TextOf(converted)).ToList();
            Assert.Equal(expected.Count, actual.Count);
            words += expected.Count;
            good += expected.Zip(actual).Count(x => x.First == x.Second);
        }

        double accuracy = 100.0 * good / words;
        output.WriteLine($"paragraphs lat95 → cyr: {accuracy:F3} % of {words} words");
        Assert.True(accuracy >= 99.5, $"{accuracy:F3} %");
    }

    [Fact]
    public void Lat95_lat26_golden_set_is_exact()
    {
        var rows = TestData.ReadTsv("tests/golden/lat26-pairs.tsv").ToList();
        Assert.True(rows.Count >= 100);
        var lat26Text = new TransliterationOptions { SourceLatin = Script.Latin26 };
        foreach (var r in rows)
        {
            Assert.Equal(r[1], T.Convert(r[0], Script.Latin26));
            Assert.Equal(Canon(r[0]), T.Convert(r[1], Script.Latin95, lat26Text));
        }
    }

    [Fact]
    public void Lat95_lat26_round_trip_on_all_golden_latin_words()
    {
        var failures = Usable.Select(p => p.Lat).Distinct()
            .Where(w => T.ConvertWord(T.ConvertWord(w, Script.Latin95, Script.Latin26), Script.Latin26, Script.Latin95) != w)
            .ToList();
        Assert.True(failures.Count == 0, string.Join(", ", failures.Take(20)));
    }

    /// <summary>Canonical apostrophes in every Latin word, so only real differences count.</summary>
    private static string Canon(string text)
    {
        var sb = new System.Text.StringBuilder(text);
        foreach (var t in Tokenizer.Tokenize(text).Where(t => t.Kind != TokenKind.Url && t.Kind != TokenKind.Email))
        {
            string n = WordNormalizer.Normalize(text.AsSpan(t.Start, t.Length));
            if (n.Length == t.Length)
            {
                sb.Remove(t.Start, t.Length).Insert(t.Start, n);
            }
        }

        return sb.ToString();
    }

    private static string FirstDifference(string a, string b)
    {
        int i = 0;
        while (i < a.Length && i < b.Length && a[i] == b[i])
        {
            i++;
        }

        int from = Math.Max(0, i - 25);
        return $"got «{a.Substring(from, Math.Min(60, a.Length - from))}» expected «{b.Substring(from, Math.Min(60, b.Length - from))}»";
    }
}
