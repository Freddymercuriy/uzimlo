using UzImlo.Core.Text;

namespace UzImlo.Core.Tests;

public class TextSanitizerTests
{
    [Fact]
    public void Removes_invisible_characters_and_normalises_spaces()
    {
        string input = "Bu\u00A0kitob\u200B juda\u00ADyaxshi\uFEFF.\u202Fva\u2009u";
        Assert.Equal("Bu kitob judayaxshi. va u", TextSanitizer.Sanitize(input));
    }

    [Fact]
    public void Removes_bidi_and_control_characters_but_keeps_line_structure()
    {
        string input = "\u200Fbir\u202Aikki\u202C\nuch\u000Bto\u0000rt\r\nbesh\u2028olti\tyetti";
        Assert.Equal("birikki\nuchtoʻrt".Replace("ʻ", string.Empty, StringComparison.Ordinal) + "\r\nbesh\nolti\tyetti", TextSanitizer.Sanitize(input));
    }

    [Fact]
    public void Composes_decomposed_letters()
    {
        Assert.Equal("Özbek", TextSanitizer.Sanitize("Özbek"));
    }

    [Fact]
    public void Converts_html_to_text()
    {
        const string html = "<html><head><title>x</title><style>p{}</style></head><body>" +
                            "<p>Oʻzbekiston&nbsp;Respublikasi</p><div>Toshkent &amp; <b>Samarqand</b></div>" +
                            "<script>alert(1)</script><ul><li>bir</li><li>ikki</li></ul>&#8220;kitob&#x201D; &laquo;a&raquo;</body></html>";
        Assert.Equal("Oʻzbekiston Respublikasi\nToshkent & Samarqand\nbir\nikki\n“kitob” «a»", TextSanitizer.Sanitize(html));
    }

    [Fact]
    public void Extracts_the_windows_clipboard_fragment()
    {
        const string cf = "Version:0.9\r\nStartHTML:0000000105\r\n<html><body><!--StartFragment--><span style=\"x\">Bu <i>matn</i></span><!--EndFragment--></body></html>";
        Assert.Equal("Bu matn", TextSanitizer.Sanitize(cf));
    }

    [Fact]
    public void Plain_text_with_angle_brackets_is_not_treated_as_html()
    {
        Assert.False(TextSanitizer.LooksLikeHtml("a < b va c > d"));
        Assert.Equal("a < b va c > d", TextSanitizer.Sanitize("a < b va c > d"));
    }

    [Fact]
    public void Unknown_entities_are_kept()
    {
        Assert.Equal("&bogus; &amp", TextSanitizer.DecodeEntities("&bogus; &amp"));
    }
}

public class CleanupTests
{
    [Theory]
    [InlineData("Bu  kitob   juda yaxshi.", "Bu kitob juda yaxshi.")]
    [InlineData("Bu kitob , juda yaxshi !", "Bu kitob, juda yaxshi!")]
    [InlineData("( qavs ) va « tirnoq »", "(qavs) va «tirnoq»")]
    [InlineData("satr oxiri   \nkeyingi", "satr oxiri\nkeyingi")]
    [InlineData("    chekinish saqlanadi", "    chekinish saqlanadi")]
    [InlineData("bir\t\tikki", "bir ikki")]
    [InlineData("10 %", "10%")]
    [InlineData("", "")]
    [InlineData("toza matn.", "toza matn.")]
    public void Remove_extra_spaces(string input, string expected) =>
        Assert.Equal(expected, Cleanup.Apply(input, Cleanup.RemoveExtraSpaces(input)));

    [Fact]
    public void Remove_extra_spaces_never_joins_lines()
    {
        const string input = "bir\n\nikki\r\nuch";
        Assert.Equal(input, Cleanup.Apply(input, Cleanup.RemoveExtraSpaces(input)));
        Assert.Empty(Cleanup.RemoveExtraSpaces(input));
    }

    [Theory]
    [InlineData("O'zbekiston, to`g'ri, ma'no", "Oʻzbekiston, toʻgʻri, maʼno")]
    [InlineData("o‘qituvchi va she’r", "oʻqituvchi va sheʼr")]
    [InlineData("maʻno", "maʼno")]
    [InlineData("'kitob' va ‘daftar’", "'kitob' va ‘daftar’")]
    [InlineData("Oʻzbekiston maʼno", "Oʻzbekiston maʼno")]
    public void Normalise_apostrophes(string input, string expected) =>
        Assert.Equal(expected, Cleanup.Apply(input, Cleanup.NormalizeApostrophes(input)));

    [Fact]
    public void Fix_homoglyphs_repairs_mixed_words_only()
    {
        const string input = "Бу китoб va kitоb, lekin https://kun.uz ham Тошкент.";
        var edits = Cleanup.FixHomoglyphs(input);
        Assert.Equal(2, edits.Count);
        Assert.Equal("Бу китоб va kitob, lekin https://kun.uz ham Тошкент.", Cleanup.Apply(input, edits));
    }

    [Fact]
    public void Apply_rejects_overlapping_edits()
    {
        Assert.Throws<ArgumentException>(() => Cleanup.Apply("abcdef", [new TextEdit(0, 3, "x"), new TextEdit(2, 2, "y")]));
    }
}
