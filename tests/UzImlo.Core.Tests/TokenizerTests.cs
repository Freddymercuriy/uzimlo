using UzImlo.Core.Text;

namespace UzImlo.Core.Tests;

public class TokenizerTests
{
    private static List<(string Text, TokenKind Kind)> Tok(string s) =>
        Tokenizer.Tokenize(s).Select(t => (t.TextOf(s), t.Kind)).ToList();

    [Fact]
    public void Splits_words_and_skips_punctuation()
    {
        var t = Tok("Bu kitob, juda yaxshi!");
        Assert.Equal(["Bu", "kitob", "juda", "yaxshi"], t.Select(x => x.Text));
        Assert.All(t, x => Assert.Equal(TokenKind.Word, x.Kind));
    }

    [Theory]
    [InlineData("oʻgʻil")]
    [InlineData("o'g'il")]
    [InlineData("o`g`il")]
    [InlineData("o‘g’il")]
    [InlineData("maʼno")]
    [InlineData("ma'no")]
    [InlineData("Isʼhoq")]
    public void Keeps_apostrophes_inside_words(string word) =>
        Assert.Equal([(word, TokenKind.Word)], Tok(word));

    [Fact]
    public void Word_final_okina_belongs_to_the_word_but_quotes_do_not()
    {
        Assert.Equal([("obroʻ", TokenKind.Word)], Tok("obroʻ"));
        Assert.Equal([("kitob", TokenKind.Word)], Tok("'kitob'"));
        Assert.Equal([("kitob", TokenKind.Word)], Tok("‘kitob’"));
        Assert.Equal([("kitob", TokenKind.Word)], Tok("«kitob»"));
    }

    [Theory]
    [InlineData("asta-sekin")]
    [InlineData("keldi-ku")]
    [InlineData("el-yurt")]
    [InlineData("қоп-қора")]
    public void Hyphenated_pairs_are_one_word(string word) =>
        Assert.Equal([(word, TokenKind.Word)], Tok(word));

    [Theory]
    [InlineData("5-sinf")]
    [InlineData("2026-yil")]
    [InlineData("1990-yillarda")]
    [InlineData("3-modda")]
    [InlineData("5-синф")]
    public void Numbers_with_suffixes(string token) =>
        Assert.Equal([(token, TokenKind.NumberWithSuffix)], Tok(token));

    [Fact]
    public void Plain_numbers_and_ranges()
    {
        Assert.Equal([("12", TokenKind.Number)], Tok("12"));
        Assert.Equal([("3,5", TokenKind.Number)], Tok("3,5"));
        Assert.Equal([("2", TokenKind.Number), ("3", TokenKind.Number)], Tok("2-3"));
        Assert.Equal([("10", TokenKind.Number)], Tok("10%"));
    }

    [Theory]
    [InlineData("https://lex.uz/docs/1625271")]
    [InlineData("http://example.com")]
    [InlineData("www.gov.uz")]
    [InlineData("kun.uz")]
    [InlineData("lex.uz/docs/112286")]
    public void Urls_are_one_token(string url) =>
        Assert.Equal([(url, TokenKind.Url)], Tok(url));

    [Fact]
    public void Url_inside_a_sentence_loses_trailing_punctuation()
    {
        var t = Tok("Manba: https://lex.uz/docs/1625271.");
        Assert.Equal(("https://lex.uz/docs/1625271", TokenKind.Url), t[1]);
    }

    [Theory]
    [InlineData("info@gov.uz")]
    [InlineData("ali.valiyev@mail.ru")]
    public void Emails(string email) => Assert.Equal([(email, TokenKind.Email)], Tok(email));

    [Theory]
    [InlineData("XX")]
    [InlineData("XIX")]
    [InlineData("IV")]
    [InlineData("MMXXVI")]
    public void Roman_numerals(string s) => Assert.Equal([(s, TokenKind.RomanNumeral)], Tok(s));

    [Theory]
    [InlineData("IIII")]
    [InlineData("VX")]
    public void Invalid_roman_numerals_are_not_roman(string s) => Assert.False(Tokenizer.IsRomanNumeral(s));

    [Theory]
    [InlineData("BMT")]
    [InlineData("AQSH")]
    [InlineData("ToshDU")]
    [InlineData("BMTning")]
    [InlineData("ТошДУ")]
    [InlineData("OʻzMU")]
    public void Abbreviations(string s) => Assert.Equal([(s, TokenKind.Abbreviation)], Tok(s));

    [Fact]
    public void Long_capitals_are_words_not_abbreviations()
    {
        Assert.Equal([("OʻZBEKISTON", TokenKind.Word)], Tok("OʻZBEKISTON"));
        Assert.Equal([("RESPUBLIKASI", TokenKind.Word)], Tok("RESPUBLIKASI"));
    }

    [Fact]
    public void Initials()
    {
        var t = Tok("A.J. Jabborov va Sh. Mirziyoyev, Ш. Рашидов");
        Assert.Contains(("A.", TokenKind.Initial), t);
        Assert.Contains(("J.", TokenKind.Initial), t);
        Assert.Contains(("Sh.", TokenKind.Initial), t);
        Assert.Contains(("Ш.", TokenKind.Initial), t);
        Assert.Contains(("Jabborov", TokenKind.Word), t);
    }

    [Theory]
    [InlineData("x86_64")]
    [InlineData("A4")]
    [InlineData("COVID-19")]
    [InlineData("5G")]
    public void Code_like_strings(string s) => Assert.Equal([(s, TokenKind.CodeLike)], Tok(s));

    [Fact]
    public void Ranges_respect_bounds()
    {
        const string s = "bir ikki uch";
        var t = Tokenizer.Tokenize(s, 4, 8);
        Assert.Single(t);
        Assert.Equal("ikki", t[0].TextOf(s));
    }

    [Fact]
    public void Soft_hyphen_and_zero_width_stay_inside_the_word()
    {
        string s = "ki\u00ADtob o\u200Bzbek";
        var t = Tok(s);
        Assert.Equal(2, t.Count);
        Assert.Equal("ki\u00ADtob", t[0].Text);
    }

    [Fact]
    public void Slash_separates_words()
    {
        Assert.Equal(["va", "yoki"], Tok("va/yoki").Select(x => x.Text));
    }
}
