using UzImlo.Core.Automata;

namespace UzImlo.Core.Tests;

public class DfaTests
{
    private static Dfa Build(params string[] words)
    {
        var b = new DfaBuilder();
        foreach (string w in words.Order(StringComparer.Ordinal))
        {
            b.AddWord(w);
        }

        return b.ToMinimalDfa("{\"test\":true}");
    }

    [Fact]
    public void Accepts_exactly_the_added_words()
    {
        var dfa = Build("kitob", "kitoblar", "kitobda", "uy", "uyda");
        Assert.True(dfa.Accepts("kitob"));
        Assert.True(dfa.Accepts("uyda"));
        Assert.False(dfa.Accepts("kito"));
        Assert.False(dfa.Accepts("kitobx"));
        Assert.False(dfa.Accepts(""));
        Assert.False(dfa.Accepts("uylar"));
    }

    [Fact]
    public void Minimisation_shares_common_suffixes()
    {
        // kitob+lar, uy+lar, bola+lar share the "lar" tail; minimal DAFSA for these 6 words:
        var dfa = Build("kitob", "kitoblar", "uy", "uylar", "bola", "bolalar");
        Assert.Equal(6, (int)dfa.CountWords());
        // Trie would need 1+5+3+2+3+4+3 = 21 states; the minimal automaton reuses "lar".
        Assert.True(dfa.StateCount <= 14, $"states = {dfa.StateCount}");
        var words = dfa.Enumerate().ToHashSet();
        Assert.Equal(new HashSet<string> { "kitob", "kitoblar", "uy", "uylar", "bola", "bolalar" }, words);
    }

    [Fact]
    public void Minimal_automaton_is_canonical_regardless_of_insertion_order()
    {
        string[] words = ["oʻzbek", "oʻzbekcha", "oʻzbeklar", "kitob", "kitoblar", "toʻgʻri"];
        var a = Build(words);
        var b2 = new DfaBuilder();
        foreach (string w in words.Reverse())
        {
            b2.AddWord(w);
        }

        var b = b2.ToMinimalDfa();
        Assert.Equal(a.StateCount, b.StateCount);
        Assert.Equal(a.TransitionCount, b.TransitionCount);
    }

    [Fact]
    public void Save_and_load_round_trip()
    {
        var dfa = Build("бу", "китоб", "яхши", "ўзбек", "қишлоқ", "ғоз", "ҳаво");
        using var ms = new MemoryStream();
        dfa.Save(ms);
        ms.Position = 0;
        var loaded = Dfa.Load(ms);
        Assert.Equal(dfa.StateCount, loaded.StateCount);
        Assert.Equal(dfa.TransitionCount, loaded.TransitionCount);
        Assert.Equal(dfa.Metadata, loaded.Metadata);
        Assert.True(loaded.Accepts("қишлоқ"));
        Assert.False(loaded.Accepts("кишлок"));
        Assert.Equal(dfa.Enumerate().ToList(), loaded.Enumerate().ToList());
    }

    [Fact]
    public void Load_rejects_foreign_files()
    {
        using var ms = new MemoryStream("not an automaton at all"u8.ToArray());
        Assert.Throws<InvalidDataException>(() => Dfa.Load(ms));
    }

    [Fact]
    public void Unknown_characters_have_no_transition()
    {
        var dfa = Build("abc");
        Assert.Equal(Dfa.NoState, dfa.Next(0, 'z'));
        Assert.Equal(Dfa.NoState, dfa.Next(0, '中'));
        Assert.Equal(-1, dfa.SymbolOf('中'));
    }

    [Fact]
    public void Builder_rejects_cycles()
    {
        var b = new DfaBuilder();
        int s1 = b.AddState(final: true);
        b.SetTransition(0, 'a', s1);
        b.SetTransition(s1, 'a', 0);
        Assert.Throws<InvalidOperationException>(() => b.ToMinimalDfa());
    }

    [Fact]
    public void Count_handles_large_languages()
    {
        // 10 positions with 2 choices each → 1024 words, few states.
        var b = new DfaBuilder();
        int prev = 0;
        for (int i = 0; i < 10; i++)
        {
            int next = b.AddState(final: i == 9);
            b.SetTransition(prev, 'a', next);
            b.SetTransition(prev, 'b', next);
            prev = next;
        }

        var dfa = b.ToMinimalDfa();
        Assert.Equal(1024, (int)dfa.CountWords());
        Assert.Equal(11, dfa.StateCount);
    }
}
