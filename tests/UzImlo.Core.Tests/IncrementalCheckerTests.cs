using UzImlo.Core.Checking;

namespace UzImlo.Core.Tests;

public sealed class IncrementalCheckerTests
{
    private static SpellChecker NewFullChecker() => new(TestData.Full, null, TestData.Frequencies);

    private static IncrementalResult Run(IncrementalChecker inc, string text, CheckerOptions? options = null) =>
        inc.Check(text, options, TestContext.Current.CancellationToken);

    [Theory]
    [InlineData("eval/clean/news.cyr.txt")]
    [InlineData("eval/clean/news.lat95.txt")]
    [InlineData("eval/clean/news.lat26.txt")]
    public void SameIssuesAsAFullCheck(string file)
    {
        string text = File.ReadAllText(TestData.RepoFile(file)).Replace("\r\n", "\n", StringComparison.Ordinal);
        text = text[..Math.Min(text.Length, 120_000)];
        var checker = NewFullChecker();
        var full = checker.Check(text, 0, text.Length, CheckerOptions.Default, null);
        var incremental = Run(new IncrementalChecker(checker), text);
        Assert.Equal(full, incremental.Issues);
    }

    [Fact]
    public void EditingOneParagraphChecksOnlyThatParagraph()
    {
        var inc = new IncrementalChecker(NewFullChecker());
        string text = string.Join("\n", Enumerable.Range(0, 500).Select(i => $"Bu {i}-xatboshi. Kitob juda yaxshi, lekin kitb emas."));
        var first = Run(inc, text);
        Assert.Equal(500, first.Issues.Count);
        Assert.Equal(500, first.ParagraphsChecked);
        string edited = text.Replace("Bu 250-xatboshi. Kitob", "Bu 250-xatboshi. Kitobb", StringComparison.Ordinal);
        var second = Run(inc, edited);
        Assert.Equal(1, second.ParagraphsChecked);
        Assert.Equal(501, second.Issues.Count);
        Assert.Equal(Run(new IncrementalChecker(NewFullChecker()), edited).Issues, second.Issues);
    }

    [Fact]
    public void PersonalDictionaryAndIgnoreInvalidate()
    {
        var checker = NewFullChecker();
        var inc = new IncrementalChecker(checker);
        const string text = "Kitob kitbolar.\nYana kitbolar bor.";
        Assert.Equal(2, Run(inc, text).Issues.Count);
        checker.UserDictionary.Add("kitbolar");
        Assert.Empty(Run(inc, text).Issues);
        checker.UserDictionary.Remove("kitbolar");
        Assert.Equal(2, Run(inc, text).Issues.Count);
        checker.Ignore("kitbolar");
        inc.Invalidate();
        Assert.Empty(Run(inc, text).Issues);
    }

    [Fact]
    public void OptionsChangeRechecks()
    {
        var inc = new IncrementalChecker(NewFullChecker());
        const string text = "Bu kitob O'zbekistonda.";
        Assert.Empty(Run(inc, text).Issues);
        var strict = Run(inc, text, CheckerOptions.Default with { StrictTypography = true });
        Assert.Contains(strict.Issues, i => i.Kind == IssueKind.Apostrophe);
        Assert.Equal(1, strict.ParagraphsChecked);
    }

    [Fact]
    public void CancellationLeavesTheCacheUsable()
    {
        var inc = new IncrementalChecker(NewFullChecker());
        string text = string.Join("\n", Enumerable.Range(0, 300).Select(i => $"Satr {i} kitb."));
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() => inc.Check(text, null, cts.Token));
        Assert.Equal(300, Run(inc, text).Issues.Count);
    }
}
