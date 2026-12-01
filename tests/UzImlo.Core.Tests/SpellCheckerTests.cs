using UzImlo.Core.Checking;

namespace UzImlo.Core.Tests;

public class SpellCheckerTests
{
    private static List<string> Flagged(string text, CheckerOptions? options = null) =>
        TestData.NewChecker().Check(text, options).Select(i => i.Word).ToList();

    [Fact]
    public void Clean_sentences_have_no_issues_in_every_script()
    {
        Assert.Empty(Flagged("Bu kitob juda yaxshi. Oʻzbekiston Respublikasi, Toshkent shahri."));
        Assert.Empty(Flagged("Бу китоб жуда яхши. Ўзбекистон Республикаси, Тошкент шаҳри."));
        Assert.Empty(Flagged("Bu kitob juda yaxşi. Özbekiston Respublikasi, Toşkent şahri."));
    }

    [Fact]
    public void Misspellings_are_flagged_with_their_position()
    {
        const string text = "Bu kitb juda yaxshi.";
        var issues = TestData.NewChecker().Check(text);
        var issue = Assert.Single(issues);
        Assert.Equal(IssueKind.Spelling, issue.Kind);
        Assert.Equal("kitb", text.Substring(issue.Start, issue.Length));
        Assert.Equal(Script.Latin95, issue.Script);
    }

    [Fact]
    public void Reference_description_examples_are_flagged() // L-10
    {
        var flagged = Flagged("меёрларга конунсизлика демакратик фуқоролар");
        Assert.Equal(["меёрларга", "конунсизлика", "демакратик", "фуқоролар"], flagged);
        Assert.Empty(Flagged("меъёрларга қонунсизликка демократик фуқаролар"));
    }

    [Fact]
    public void Apostrophe_variants_are_accepted_unless_strict()
    {
        Assert.Empty(Flagged("O'zbekiston, to`g'ri, ma’no, sheʼr"));
        var strict = TestData.NewChecker().Check("O'zbekiston va maʼno", new CheckerOptions { StrictTypography = true });
        var issue = Assert.Single(strict);
        Assert.Equal(IssueKind.Apostrophe, issue.Kind);
        Assert.Equal("Oʻzbekiston", issue.Fix);
    }

    [Fact]
    public void Capitalisation_rules()
    {
        Assert.Empty(Flagged("Kitob. KITOB. OʻZBEKISTON. TOSHKENT."));
        Assert.Equal(["toshkent"], Flagged("toshkent")); // proper noun needs a capital
    }

    [Fact]
    public void Homoglyphs_are_their_own_issue_kind_with_a_fix()
    {
        var issue = Assert.Single(TestData.NewChecker().Check("Бу китoб яхши."));
        Assert.Equal(IssueKind.Homoglyph, issue.Kind);
        Assert.Equal("китоб", issue.Fix);
    }

    [Fact]
    public void Hyphenated_particles_and_pairs()
    {
        Assert.Empty(Flagged("keldi-ku, sen-chi, kitob-u"));
        Assert.Empty(Flagged("келди-ку, сен-чи"));
        Assert.Equal(["keldi-kuu"], Flagged("keldi-kuu"));
    }

    [Fact]
    public void Numbers_with_suffixes_check_the_suffix()
    {
        Assert.Empty(Flagged("2026-yil, 5-sinf, 3-modda"));
        var issue = Assert.Single(TestData.NewChecker().Check("2026-yyl"));
        Assert.Equal("yyl", issue.Word);
    }

    [Fact]
    public void Non_words_are_skipped()
    {
        Assert.Empty(Flagged("https://lex.uz/docs/1 info@gov.uz XX asr BMT x86_64 A.J. 12,5"));
    }

    [Fact]
    public void Foreign_words_are_skipped_by_default_and_checked_on_request()
    {
        Assert.Empty(Flagged("Microsoft Word va kitob"));
        Assert.Contains("Microsoft", Flagged("Microsoft Word va kitob", new CheckerOptions { SkipForeignWords = false }));
    }

    [Fact]
    public void Old_letters_in_a_lat26_document_get_a_conversion()
    {
        var issues = TestData.NewChecker().Check("Bu kitob özbekça. Oʻzbekiston şahri.");
        var issue = Assert.Single(issues, i => i.Word == "Oʻzbekiston");
        Assert.Equal(IssueKind.OldAlphabet, issue.Kind);
        Assert.Equal("Özbekiston", issue.Fix);
    }

    [Fact]
    public void User_dictionary_and_ignore_list()
    {
        var checker = TestData.NewChecker();
        Assert.Single(checker.Check("Gulnoza yaxshi"));
        checker.UserDictionary.Add("Gulnoza");
        Assert.Empty(checker.Check("Gulnoza yaxshi, GULNOZA"));
        checker.Ignore("kitb");
        Assert.Empty(checker.Check("kitb"));
    }

    [Fact]
    public void Ranges_can_be_checked_independently()
    {
        const string text = "kitb yaxshi. kitob yomn.";
        var checker = TestData.NewChecker();
        var issues = checker.Check(text, 13, text.Length, null, null);
        var issue = Assert.Single(issues);
        Assert.Equal("yomn", issue.Word);
    }

    [Fact]
    public void Checking_is_thread_safe()
    {
        var checker = TestData.NewChecker();
        const string text = "Bu kitb juda yaxshi. Бу китб жуда яхши.";
        var counts = new int[64];
        Parallel.For(0, counts.Length, i => counts[i] = checker.Check(text).Count);
        Assert.All(counts, c => Assert.Equal(2, c));
    }
}

public class UserDictionaryTests
{
    [Fact]
    public void Add_remove_and_case_insensitive_lookup()
    {
        var d = new UserDictionary();
        Assert.True(d.Add("Termiz"));
        Assert.False(d.Add("termiz"));
        Assert.True(d.Contains("TERMIZ"));
        Assert.True(d.Remove("TERMIZ"));
        Assert.Equal(0, d.Count);
    }

    [Fact]
    public void Apostrophe_variants_match()
    {
        var d = new UserDictionary();
        d.Add("Gʻulom");
        Assert.True(d.Contains("G'ulom"));
    }

    [Fact]
    public void Save_and_load()
    {
        string path = Path.Combine(Path.GetTempPath(), $"uzimlo-dict-{Guid.NewGuid():N}.txt");
        try
        {
            var d = new UserDictionary();
            d.Add("Termiz");
            d.Add("Navoiy");
            d.Save(path);
            var e = new UserDictionary();
            e.Load(path);
            Assert.Equal(["navoiy", "termiz"], e.Words);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Changed_event_fires()
    {
        var d = new UserDictionary();
        int fired = 0;
        d.Changed += (_, _) => fired++;
        d.Add("a");
        d.Add("a");
        d.Remove("a");
        Assert.Equal(2, fired);
    }
}

public class TypoVersusForeignTests
{
    [Fact]
    public void Typos_with_c_are_flagged_but_foreign_words_are_skipped()
    {
        var checker = TestData.NewChecker();
        Assert.Contains("kitcob", checker.Check("kitcob").Select(i => i.Word));       // c inserted into kitob
        Assert.Empty(checker.Check("Microsoft Word"));                                 // clearly foreign
    }

    [Fact]
    public void Lower_case_word_with_inner_capital_is_checked()
    {
        var checker = TestData.NewChecker();
        Assert.Contains("kItob", checker.Check("kItob").Select(i => i.Word));
    }
}
