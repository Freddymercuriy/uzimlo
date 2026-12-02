using UzImlo.Core.Automata;
using UzImlo.Core.Morphology;
using UzImlo.Core.Text;

namespace UzImlo.Core.Tests;

/// <summary>
/// The grammar (data/morphology/uzbek.morph) compiled with a small test lexicon; every case in
/// fixtures/morph-cases.tsv is accepted (+) or rejected (−) as listed. Negative cases guard against
/// overgeneration (brief §6.4).
/// </summary>
public class MorphologyTests(ITestOutputHelper output)
{
    private static readonly Lazy<(MorphCompiler Compiler, Dictionary<Script, Dfa> Dfas, List<CompileStats> Stats)> Compiled = new(() =>
    {
        var grammar = LoadGrammar();
        var compiler = new MorphCompiler(grammar);
        var entries = LoadFixtureStems();
        var dfas = new Dictionary<Script, Dfa>();
        var stats = new List<CompileStats>();
        foreach (var script in ScriptExtensions.All)
        {
            dfas[script] = compiler.Compile(entries, script, out var s);
            stats.Add(s);
        }

        return (compiler, dfas, stats);
    });

    internal static MorphGrammar LoadGrammar()
    {
        using var r = new StreamReader(Path.Combine(TestData.DataDirectory, "morphology", "uzbek.morph"));
        return MorphGrammar.Parse(r, "uzbek.morph");
    }

    internal static List<LexiconEntry> LoadFixtureStems()
    {
        using var r = new StreamReader(Path.Combine(AppContext.BaseDirectory, "fixtures", "morph-stems.tsv"));
        return [.. LexiconEntry.ReadTsv(r)];
    }

    [Fact]
    public void Grammar_parses_and_is_acyclic()
    {
        var g = LoadGrammar();
        Assert.True(g.Classes.Count > 40);
        Assert.True(g.IsFinalClosure(g.IndexOf("N")));
        Assert.False(g.IsFinalClosure(g.IndexOf("NPL")));
    }

    [Fact]
    public void Grammar_rejects_cycles_and_unknown_targets()
    {
        Assert.Throws<InvalidDataException>(() => MorphGrammar.Parse(new StringReader("class A final\n  X a > B\nclass B\n  Y b > A\n")));
        Assert.Throws<InvalidDataException>(() => MorphGrammar.Parse(new StringReader("class A final\n  X a > Nowhere\n")));
        Assert.Throws<InvalidDataException>(() => MorphGrammar.Parse(new StringReader("class A final\n  X Q9:a > A\n")));
    }

    [Fact]
    public void All_listed_forms_are_accepted_or_rejected_as_expected()
    {
        var (_, dfas, stats) = Compiled.Value;
        foreach (var s in stats)
        {
            output.WriteLine($"{s.Script.Id()}: {s.Entries} stems, NFA {s.NfaStates}, DFA {s.DfaStates} → minimal {s.MinimalStates} states, {s.Transitions} transitions, {s.Elapsed.TotalMilliseconds:F0} ms");
        }

        var failures = new List<string>();
        int cases = 0;
        foreach (string line in File.ReadLines(Path.Combine(AppContext.BaseDirectory, "fixtures", "morph-cases.tsv")))
        {
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            string[] c = line.Split('\t');
            Assert.True(ScriptExtensions.TryParse(c[1], out var script), line);
            bool expected = c[2] == "+";
            string word = WordNormalizer.Normalize(c[0]);
            bool actual = dfas[script].Accepts(word);
            cases++;
            if (actual != expected)
            {
                failures.Add($"{(expected ? "REJECTED" : "ACCEPTED")} {c[0]} [{c[1]}] {(c.Length > 3 ? c[3] : string.Empty)}");
            }
        }

        output.WriteLine($"{cases} cases, {failures.Count} failures");
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    [Fact]
    public void Language_is_finite_and_large()
    {
        var (_, dfas, _) = Compiled.Value;
        var words = dfas[Script.Latin95].CountWords();
        output.WriteLine($"lat95 forms from the test lexicon: {words}");
        Assert.True(words > 100_000);
    }

    [Fact]
    public void Automata_survive_serialisation()
    {
        var (_, dfas, _) = Compiled.Value;
        using var ms = new MemoryStream();
        dfas[Script.Cyrillic].Save(ms);
        ms.Position = 0;
        var loaded = Dfa.Load(ms);
        Assert.True(loaded.Accepts("қўяётган"));
        Assert.False(loaded.Accepts("қўйаётган"));
    }

    [Fact]
    public void Stem_variants_include_alternations()
    {
        var (compiler, _, _) = Compiled.Value;
        var stems = LoadFixtureStems();
        var tilak = stems.First(e => e.Lemma == "tilak");
        Assert.Equal(["tilag", "tilak"], compiler.StemSurfaces(tilak, Script.Latin95));
        Assert.Equal(["тилаг", "тилак"], compiler.StemSurfaces(tilak, Script.Cyrillic));
        var medal = stems.First(e => e.Lemma == "medal");
        Assert.Equal(["медал(SoftSign)"], compiler.StemSurfaces(medal, Script.Cyrillic));
    }
}

public sealed class MorphGrammarScriptTests
{
    [Fact]
    public void EdgesCanBeLimitedToOneScript()
    {
        const string text = "class N final\n  PL lar > E\n  CONJ@cyr C:u > E\nclass E final\n";
        var g = MorphGrammar.Parse(new StringReader(text));
        var conj = g.Classes[0].Edges.Single(e => e.Tag == "CONJ");
        Assert.Equal(Script.Cyrillic, conj.Only);
        Assert.True(conj.AppliesTo(Script.Cyrillic));
        Assert.False(conj.AppliesTo(Script.Latin95));
        Assert.True(g.Classes[0].Edges.Single(e => e.Tag == "PL").AppliesTo(Script.Latin26));

        var c = new MorphCompiler(g);
        var entries = new[] { new LexiconEntry("kitob", "N", new HashSet<string>(), null, "test") };
        Assert.True(c.Compile(entries, Script.Cyrillic, out _).Accepts("китобу"));
        Assert.False(c.Compile(entries, Script.Latin95, out _).Accepts("kitobu"));
        Assert.Contains(new MorphAnalyzer(g, entries).Analyze("kitobu", Script.Cyrillic), a => a.Suffixes.Single().Tag == "CONJ");
        Assert.Empty(new MorphAnalyzer(g, entries).Analyze("kitobu", Script.Latin95));
    }

    [Fact]
    public void UnknownScriptIsAnError() =>
        Assert.Throws<InvalidDataException>(() => MorphGrammar.Parse(new StringReader("class N final\n  X@xx a > N2\nclass N2 final\n")));
}
