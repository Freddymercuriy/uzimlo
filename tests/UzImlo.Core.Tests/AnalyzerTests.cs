using UzImlo.Core.Morphology;
using UzImlo.Core.Text;

namespace UzImlo.Core.Tests;

public sealed class AnalyzerTests
{
    [Theory]
    [InlineData("kitoblarimizda", "kitob", "N", "kitob+lar+imiz+da", "PL,P1PL,LOC")]
    [InlineData("tilagi", "tilak", "N", "tilag+i", "P3SG")]
    [InlineData("burni", "burun", "N", "burn+i", "P3SG")]
    [InlineData("qishlogʻimizga", "qishloq", "N", "qishlogʻ+imiz+ga", "P1PL,DAT")]
    [InlineData("bormoqchiman", "bor", "V", "bor+moqchi+man", "INT,1SG")]
    [InlineData("oʻquvchilar", "oʻqi", "V", "oʻqu+vchi+lar", "PTCP,PL")]
    [InlineData("yozilmagan", "yoz", "V", "yoz+il+ma+gan", "PASS,NEG,PTCP")]
    [InlineData("Samarqanddagi", "Samarqand", "NP", "Samarqand+da+gi", "LOC,ATTR")]
    [InlineData("samarqandlik", "samarqand", "NPL", "samarqand+lik", "ABST")]
    [InlineData("yaxshiroq", "yaxshi", "A", "yaxshi+roq", "CMP")]
    [InlineData("beshinchi", "besh", "NUM", "besh+inchi", "ORD")]
    public void Analyses(string word, string lemma, string cls, string segmented, string tags)
    {
        var all = TestData.Analyzer.Analyze(word);
        Assert.Contains(all, a => a.Entry.Lemma == lemma && a.Entry.Class == cls && a.Segmented == segmented
            && string.Join(",", a.Suffixes.Select(s => s.Tag)) == tags);
    }

    [Fact]
    public void CaseAndApostrophesAreNormalised()
    {
        Assert.Contains(TestData.Analyzer.Analyze("KITOBLAR"), a => a.Entry.Lemma == "kitob");
        Assert.Contains(TestData.Analyzer.Analyze("O'quvchi"), a => a.Entry.Lemma == "oʻqi");
    }

    [Theory]
    [InlineData("kitb")]
    [InlineData("kitoblarlar")]
    [InlineData("")]
    public void RejectsNonWords(string word) => Assert.Empty(TestData.Analyzer.Analyze(word));

    [Theory]
    [InlineData("китобларимизда", "китоб", "китоб + лар + имиз + да")]
    [InlineData("медаллар", "медаль", "медал + лар")]
    [InlineData("kitoblarimizda", "kitob", "kitob + lar + imiz + da")]
    [InlineData("oʻqiyapti", "oʻqimoq", "oʻqi + yap + ti")]
    [InlineData("öqiyapti", "öqimoq", "öqi + yap + ti")]
    public void ExplainsInTheWordsScript(string word, string lemma, string segmented)
    {
        var explainer = new WordExplainer(TestData.Analyzer, new Orthography.Transliterator());
        var e = explainer.Explain(word);
        Assert.Contains(e.Readings, r => r.Lemma == lemma && r.Segmented == segmented);
        Assert.All(e.Readings[0].Suffixes, s => Assert.NotEqual(s.Tag, s.Uzbek));
    }

    [Fact]
    public void ExplainsUnknownWordsAsEmpty() =>
        Assert.Empty(new WordExplainer(TestData.Analyzer, new Orthography.Transliterator()).Explain("qwzx").Readings);

    [Fact]
    public void SimplestAnalysisFirst()
    {
        // "olma" is a noun (apple) and also ol+ma (do not take): the bare noun comes first.
        var first = TestData.Analyzer.Analyze("olma")[0];
        Assert.Equal("olma", first.Entry.Lemma);
        Assert.Empty(first.Suffixes);
    }

    /// <summary>The analyser and the acceptor are built from the same grammar: every accepted word has an analysis.</summary>
    [Fact]
    public void EveryAcceptedWordHasAnAnalysis()
    {
        string text = File.ReadAllText(TestData.RepoFile("eval/clean/legal.lat95.txt"));
        var words = Tokenizer.Tokenize(text)
            .Where(t => t.Kind == TokenKind.Word)
            .Select(t => WordNormalizer.Normalize(text.AsSpan(t.Start, t.Length)))
            .SelectMany(w => w.Split('-'))
            .Where(w => w.Length > 1)
            .Distinct(StringComparer.Ordinal)
            .Take(6000)
            .ToList();
        var accepted = words.Where(w => TestData.Full.Accepts(Script.Latin95, w)).ToList();
        Assert.True(accepted.Count > 3000, $"only {accepted.Count} accepted words in the sample");
        var missing = accepted.Where(w => TestData.Analyzer.Analyze(w).Count == 0).Take(20).ToList();
        Assert.True(missing.Count == 0, "no analysis for: " + string.Join(" ", missing));
    }

    [Fact]
    public void DescriptionsCoverEveryTagOfTheGrammar()
    {
        var d = MorphDescriptions.Default;
        var grammar = TestData.Sources.ReadGrammar();
        var missing = grammar.Classes.SelectMany(c => c.Edges)
            .Where(e => !e.IsEmpty)
            .SelectMany(e => e.Allomorphs.Select(a => new Morph(e.Tag, a.Text)))
            .Where(m => d.OfSuffix(m).Uz == m.Tag)
            .Select(m => m.Tag + ":" + m.Text)
            .Distinct()
            .ToList();
        Assert.True(missing.Count == 0, "no description for " + string.Join(", ", missing));
        foreach (string cls in new[] { "N", "NP", "A", "ADV", "W", "NUM", "V" })
        {
            Assert.NotEqual(cls, d.OfClass(cls).Uz);
        }

        Assert.Equal("koʻplik qoʻshimchasi", d.OfSuffix(new Morph("PL", "lar")).Uz);
        Assert.StartsWith("ot yoki sifat yasovchi", d.OfSuffix(new Morph("ABST", "lig")).Uz, StringComparison.Ordinal);
    }
}
