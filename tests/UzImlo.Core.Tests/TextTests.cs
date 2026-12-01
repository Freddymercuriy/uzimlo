using UzImlo.Core.Text;

namespace UzImlo.Core.Tests;

public class WordNormalizerTests
{
    [Theory]
    [InlineData("o'zbek", "oʻzbek")]
    [InlineData("o`zbek", "oʻzbek")]
    [InlineData("o’zbek", "oʻzbek")]
    [InlineData("o‘zbek", "oʻzbek")]
    [InlineData("o´zbek", "oʻzbek")]
    [InlineData("oʼzbek", "oʻzbek")]
    [InlineData("tog'", "togʻ")]
    [InlineData("O'ZBEK", "OʻZBEK")]
    [InlineData("ma'no", "maʼno")]
    [InlineData("ma’no", "maʼno")]
    [InlineData("maʻno", "maʼno")]
    [InlineData("Is'hoq", "Isʼhoq")]
    [InlineData("ki\u00ADtob", "kitob")]
    [InlineData("Ișlar", "Işlar")]
    [InlineData("Özbek", "Özbek")]
    public void Canonicalises(string input, string expected) =>
        Assert.Equal(expected, WordNormalizer.Normalize(input));

    [Theory]
    [InlineData("oʻzbek", false)]
    [InlineData("maʼno", false)]
    [InlineData("o'zbek", true)]
    [InlineData("ma'no", true)]
    [InlineData("maʻno", true)]
    [InlineData("kitob", false)]
    public void Detects_non_canonical_apostrophes(string word, bool expected) =>
        Assert.Equal(expected, WordNormalizer.HasNonCanonicalApostrophe(word));

    [Theory]
    [InlineData("kitob", CasePattern.Lower)]
    [InlineData("Kitob", CasePattern.Title)]
    [InlineData("KITOB", CasePattern.Upper)]
    [InlineData("Oʻzbekiston", CasePattern.Title)]
    [InlineData("OʻZBEKISTON", CasePattern.Upper)]
    [InlineData("ToshDU", CasePattern.Mixed)]
    [InlineData("A", CasePattern.Title)]
    public void Case_patterns(string word, CasePattern expected) =>
        Assert.Equal(expected, WordNormalizer.GetCasePattern(word));
}

public class ScriptDetectorTests
{
    [Theory]
    [InlineData("китоб", Script.Cyrillic)]
    [InlineData("kitob", Script.Latin95)]
    [InlineData("oʻzbek", Script.Latin95)]
    [InlineData("shahar", Script.Latin95)]
    [InlineData("özbek", Script.Latin26)]
    [InlineData("şahar", Script.Latin26)]
    [InlineData("123", Script.Unknown)]
    public void Detects_word_script(string word, Script expected) =>
        Assert.Equal(expected, ScriptDetector.DetectWord(word));

    [Fact]
    public void Neutral_latin_words_follow_the_document()
    {
        Assert.Equal(Script.Latin26, ScriptDetector.Resolve("kitob", Script.Latin26));
        Assert.Equal(Script.Latin95, ScriptDetector.Resolve("kitob", Script.Latin95));
        Assert.Equal(Script.Latin95, ScriptDetector.Resolve("oʻzbek", Script.Latin26));
    }

    [Fact]
    public void Document_detection()
    {
        Assert.Equal(Script.Cyrillic, ScriptDetector.DetectDocument("Бу китоб жуда яхши.").Dominant);
        Assert.Equal(Script.Latin95, ScriptDetector.DetectDocument("Bu kitob oʻzbekcha.").Dominant);
        Assert.Equal(Script.Latin26, ScriptDetector.DetectDocument("Bu kitob özbekça.").Dominant);
        var mixed = ScriptDetector.DetectDocument("Бу китоб va bu kitob.");
        Assert.True(mixed.IsMixed);
    }

    [Theory]
    [InlineData("aниқ", "аниқ")]   // Latin a in a Cyrillic word
    [InlineData("китoб", "китоб")] // Latin o
    [InlineData("kitоb", "kitob")] // Cyrillic о in a Latin word
    [InlineData("Сaмарқанд", "Самарқанд")]
    public void Fixes_homoglyphs(string word, string expected) =>
        Assert.Equal(expected, ScriptDetector.FixHomoglyphs(word));

    [Fact]
    public void Homoglyph_fix_requires_look_alikes()
    {
        Assert.Null(ScriptDetector.FixHomoglyphs("kitob"));       // not mixed
        Assert.Null(ScriptDetector.FixHomoglyphs("Тошkент"));     // k has no Cyrillic look-alike in our table → not auto-fixable
    }
}

public class LatinOrthographyTests
{
    [Theory]
    [InlineData("oʻzbek", "özbek")]
    [InlineData("Oʻzbekiston", "Özbekiston")]
    [InlineData("OʻZBEKISTON", "ÖZBEKISTON")]
    [InlineData("togʻ", "toğ")]
    [InlineData("shahar", "şahar")]
    [InlineData("Shahar", "Şahar")]
    [InlineData("SHAHAR", "ŞAHAR")]
    [InlineData("choy", "çoy")]
    [InlineData("Choʻlpon", "Çölpon")]
    [InlineData("qoʻngʻiroq", "qönğiroq")]
    [InlineData("Isʼhoq", "Ishoq")]
    [InlineData("maʼno", "maʼno")]
    [InlineData("kitob", "kitob")]
    [InlineData("yangi", "yangi")]
    public void Converts_lat95_to_lat26(string lat95, string lat26)
    {
        Assert.Equal(lat26, LatinOrthography.ToLat26(lat95));
        Assert.Equal(lat95, LatinOrthography.ToLat95(lat26));
    }
}

public class ForeignWordDetectorTests
{
    [Theory]
    [InlineData("window", Script.Latin95, true)]
    [InlineData("cinema", Script.Latin95, true)]
    [InlineData("café", Script.Latin95, true)]
    [InlineData("choy", Script.Latin95, false)]
    [InlineData("kitob", Script.Latin95, false)]
    [InlineData("şahar", Script.Latin26, false)]
    [InlineData("щука", Script.Cyrillic, true)]
    [InlineData("мы", Script.Cyrillic, true)]
    [InlineData("китоб", Script.Cyrillic, false)]
    public void Recognises_clearly_foreign_words(string word, Script script, bool foreign) =>
        Assert.Equal(foreign, ForeignWordDetector.IsClearlyForeign(word, script));
}
