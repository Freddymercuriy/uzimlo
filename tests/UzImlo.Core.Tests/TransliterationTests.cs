using UzImlo.Core.Orthography;

namespace UzImlo.Core.Tests;

public class TransliterationRuleTests
{
    private static readonly Transliterator T = new();

    private static string C2L(string w) => T.ConvertWord(w, Script.Cyrillic, Script.Latin95);

    private static string L2C(string w) => T.ConvertWord(w, Script.Latin95, Script.Cyrillic);

    [Theory]
    // е → ye at the start, after vowels and after ъ/ь; e elsewhere; э → e
    [InlineData("ер", "yer")]
    [InlineData("етти", "yetti")]
    [InlineData("Европа", "Yevropa")]
    [InlineData("поезд", "poyezd")]
    [InlineData("объект", "obyekt")]
    [InlineData("пьеса", "pyesa")]
    [InlineData("кел", "kel")]
    [InlineData("телефон", "telefon")]
    [InlineData("эл", "el")]
    [InlineData("поэма", "poema")]
    [InlineData("эл-юрт", "el-yurt")]
    [InlineData("ер-сув", "yer-suv")]
    // ц → ts after a vowel, s elsewhere
    [InlineData("концерт", "konsert")]
    [InlineData("милиция", "militsiya")]
    [InlineData("абзац", "abzats")]
    [InlineData("станция", "stansiya")]
    [InlineData("Франция", "Fransiya")]
    [InlineData("доцент", "dotsent")]
    [InlineData("цех", "sex")]
    [InlineData("лицей", "litsey")]
    [InlineData("реакция", "reaksiya")]
    [InlineData("революция", "revolyutsiya")]
    [InlineData("конституция", "konstitutsiya")]
    // ъ, ь
    [InlineData("маъно", "maʼno")]
    [InlineData("шеър", "sheʼr")]
    [InlineData("қатъий", "qatʼiy")]
    [InlineData("эълон", "eʼlon")]
    [InlineData("санъат", "sanʼat")]
    [InlineData("мўъжиза", "moʻjiza")]
    [InlineData("мўътабар", "moʻtabar")]
    [InlineData("съезд", "syezd")]
    [InlineData("медаль", "medal")]
    [InlineData("июль", "iyul")]
    [InlineData("фильм", "film")]
    [InlineData("компьютер", "kompyuter")]
    [InlineData("бульон", "bulyon")]
    [InlineData("павильон", "pavilyon")]
    // ё ю я
    [InlineData("ёз", "yoz")]
    [InlineData("юлдуз", "yulduz")]
    [InlineData("янги", "yangi")]
    [InlineData("актёр", "aktyor")]
    [InlineData("бюро", "byuro")]
    [InlineData("қуёш", "quyosh")]
    // с + ҳ vs ш
    [InlineData("Исҳоқ", "Isʼhoq")]
    [InlineData("асҳоб", "asʼhob")]
    [InlineData("шаҳар", "shahar")]
    // Uzbek letters
    [InlineData("ўзбек", "oʻzbek")]
    [InlineData("ғоз", "gʻoz")]
    [InlineData("қишлоқ", "qishloq")]
    [InlineData("ҳаво", "havo")]
    [InlineData("йўл", "yoʻl")]
    [InlineData("тўғри", "toʻgʻri")]
    [InlineData("янгилик", "yangilik")]
    [InlineData("сингил", "singil")]
    public void Cyrillic_to_latin_rules(string cyr, string lat) => Assert.Equal(lat, C2L(cyr));

    [Theory]
    [InlineData("Шаҳар", "Shahar")]
    [InlineData("ШАҲАР", "SHAHAR")]
    [InlineData("Ш.", "Sh.")]
    [InlineData("Ўзбекистон", "Oʻzbekiston")]
    [InlineData("ЎЗБЕКИСТОН", "OʻZBEKISTON")]
    [InlineData("Чирчиқ", "Chirchiq")]
    [InlineData("ЧИРЧИҚ", "CHIRCHIQ")]
    [InlineData("Ёқубов", "Yoqubov")]
    [InlineData("ЮНЕСКО", "YUNESKO")]
    [InlineData("ЕВРОПА", "YEVROPA")]
    [InlineData("Цех", "Sex")]
    [InlineData("АҚШ", "AQSH")]
    [InlineData("ТошДУ", "ToshDU")]
    [InlineData("ЎзМУ", "OʻzMU")]
    [InlineData("Ғарб", "Gʻarb")]
    public void Case_patterns_are_preserved(string cyr, string lat) => Assert.Equal(lat, C2L(cyr));

    [Theory]
    [InlineData("yoʻl", "йўл")]   // y + oʻ, not ё + modifier (brief §6.3)
    [InlineData("yoz", "ёз")]
    [InlineData("oʻzbek", "ўзбек")]
    [InlineData("gʻoz", "ғоз")]
    [InlineData("shahar", "шаҳар")]
    [InlineData("choy", "чой")]
    [InlineData("Isʼhoq", "Исҳоқ")]
    [InlineData("maʼno", "маъно")]
    [InlineData("ekran", "экран")]
    [InlineData("el", "эл")]
    [InlineData("poema", "поэма")]
    [InlineData("aeroport", "аэропорт")]
    [InlineData("yer", "ер")]
    [InlineData("poyezd", "поезд")]
    [InlineData("obyekt", "объект")]
    [InlineData("militsiya", "милиция")]
    [InlineData("konstitutsiya", "конституция")]
    [InlineData("ketsa", "кетса")]
    [InlineData("aytsa", "айтса")]
    [InlineData("abzats", "абзац")]
    [InlineData("dotsent", "доцент")]
    [InlineData("yangi", "янги")]
    [InlineData("kelyapti", "келяпти")]
    [InlineData("quyosh", "қуёш")]
    [InlineData("toʻgʻri", "тўғри")]
    [InlineData("SHAHAR", "ШАҲАР")]
    [InlineData("Shahar", "Шаҳар")]
    [InlineData("Sh.", "Ш.")]
    [InlineData("AQSH", "АҚШ")]
    [InlineData("OʻZBEKISTON", "ЎЗБЕКИСТОН")]
    [InlineData("o'zbek", "ўзбек")]   // apostrophe variants are normalised first
    [InlineData("to‘g‘ri", "тўғри")]
    public void Latin_to_cyrillic_rules(string lat, string cyr) => Assert.Equal(cyr, L2C(lat));

    [Theory]
    [InlineData("сентябрь", "sentabr")]
    [InlineData("октябрь", "oktabr")]
    [InlineData("роль", "rol")]
    [InlineData("цирк", "sirk")]
    [InlineData("бюджет", "budjet")]
    [InlineData("Сентябрь", "Sentabr")]
    [InlineData("сентябрда", "sentabrda")]
    [InlineData("сентябрьда", "sentabrda")]
    [InlineData("бюджетнинг", "budjetning")]
    [InlineData("бюджетлари", "budjetlari")]
    [InlineData("БЮДЖЕТ", "BUDJET")]
    public void System_exceptions_cyrillic_to_latin(string cyr, string lat) => Assert.Equal(lat, C2L(cyr));

    [Theory]
    [InlineData("sentabr", "сентябрь")]
    [InlineData("oktabr", "октябрь")]
    [InlineData("rol", "роль")]
    [InlineData("sirk", "цирк")]
    [InlineData("budjet", "бюджет")]
    [InlineData("sentabrda", "сентябрда")]
    [InlineData("budjetni", "бюджетни")]
    [InlineData("Sentabr", "Сентябрь")]
    public void System_exceptions_latin_to_cyrillic(string lat, string cyr) => Assert.Equal(cyr, L2C(lat));

    [Theory]
    [InlineData("rolik", "ролик")]       // not "роль" + "ik": the remainder is not a suffix chain
    [InlineData("sirkul", "сиркул")]     // unrelated word sharing the stem letters
    [InlineData("ролик", "rolik")]
    public void Exceptions_do_not_leak_into_other_words(string from, string to)
    {
        bool cyr = from[0] >= 'Ѐ';
        Assert.Equal(to, cyr ? C2L(from) : L2C(from));
    }

    [Fact]
    public void User_exceptions_take_priority_and_cover_inflections()
    {
        var t = new Transliterator();
        Assert.Equal("Moskva", t.ConvertWord("Москва", Script.Cyrillic, Script.Latin95));
        t.UserExceptions.Add("Тошкент", "Toshkent");
        t.UserExceptions.Add("веб-сайт", "web-sayt");
        Assert.Equal("web-sayt", t.ConvertWord("веб-сайт", Script.Cyrillic, Script.Latin95));
        Assert.Equal("веб-сайтлар", t.ConvertWord("web-saytlar", Script.Latin95, Script.Cyrillic));
        t.UserExceptions.Add("штрих", "shtrix");
        Assert.Equal("штрихни", t.ConvertWord("shtrixni", Script.Latin95, Script.Cyrillic));
        t.UserExceptions.Add("ноутбук", "noutbuk");
        Assert.Equal("ноутбуклар", t.ConvertWord("noutbuklar", Script.Latin95, Script.Cyrillic));
        Assert.True(t.UserExceptions.Remove("noutbuk"));
        Assert.Equal(3, t.UserExceptions.Count);
    }
}

public class Lat26TransliterationTests
{
    private static readonly Transliterator T = new();

    [Theory]
    [InlineData("Ўзбекистон", "Özbekiston")]
    [InlineData("Шаҳар", "Şahar")]
    [InlineData("ШАҲАР", "ŞAHAR")]
    [InlineData("Исҳоқ", "Ishoq")]
    [InlineData("чой", "çoy")]
    [InlineData("тоғ", "toğ")]
    [InlineData("сентябрь", "sentabr")]
    public void Cyrillic_to_lat26(string cyr, string lat26) =>
        Assert.Equal(lat26, T.ConvertWord(cyr, Script.Cyrillic, Script.Latin26));

    [Theory]
    [InlineData("Özbekiston", "Ўзбекистон")]
    [InlineData("şahar", "шаҳар")]
    [InlineData("Ishoq", "Исҳоқ")]
    [InlineData("çoy", "чой")]
    [InlineData("ŞAHAR", "ШАҲАР")]
    public void Lat26_to_cyrillic(string lat26, string cyr) =>
        Assert.Equal(cyr, T.ConvertWord(lat26, Script.Latin26, Script.Cyrillic));

    [Theory]
    [InlineData("Oʻzbekiston", "Özbekiston")]
    [InlineData("SHAHAR", "ŞAHAR")]
    [InlineData("Isʼhoq", "Ishoq")]
    [InlineData("maʼno", "maʼno")]
    [InlineData("qoʻngʻiroq", "qönğiroq")]
    [InlineData("o'zbek", "özbek")]
    public void Lat95_lat26_round_trip(string lat95, string lat26)
    {
        Assert.Equal(lat26, T.ConvertWord(lat95, Script.Latin95, Script.Latin26));
        Assert.Equal(WordNormalizerCanonical(lat95), T.ConvertWord(lat26, Script.Latin26, Script.Latin95));
    }

    private static string WordNormalizerCanonical(string w) => Text.WordNormalizer.Normalize(w);
}

public class TextTransliterationTests
{
    private static readonly Transliterator T = new();

    [Fact]
    public void Paragraph_keeps_punctuation_numbers_urls_and_line_breaks()
    {
        const string lat = "Toshkent shahrida 2026-yil 1-sentabrda 5-sinf oʻquvchilari «Yangi kitob» oldi.\n" +
                           "Manba: https://kun.uz/news, e-pochta: info@gov.uz (Microsoft Word).\r\n" +
                           "XX asr, AQSH va BMT; Sh. Rashidov.";
        const string cyr = "Тошкент шаҳрида 2026-йил 1-сентябрда 5-синф ўқувчилари «Янги китоб» олди.\n" +
                           "Манба: https://kun.uz/news, э-почта: info@gov.uz (Microsoft Word).\r\n" +
                           "XX аср, АҚШ ва БМТ; Ш. Рашидов.";
        Assert.Equal(cyr, T.Convert(lat, Script.Cyrillic));
        Assert.Equal(lat, T.Convert(cyr, Script.Latin95));
    }

    [Fact]
    public void Mixed_text_converts_every_word_to_the_target()
    {
        Assert.Equal("Бу китоб ва бу китоб ва бу китоб", T.Convert("Бу китоб va bu kitob va bu kitob", Script.Cyrillic));
        Assert.Equal("Bu kitob va bu özbekça kitob", T.Convert("Бу китоб va bu oʻzbekcha kitob", Script.Latin26));
    }

    [Fact]
    public void Homoglyphs_are_repaired_before_conversion()
    {
        Assert.Equal("kitob", T.Convert("китoб", Script.Latin95)); // Latin o inside a Cyrillic word
    }

    [Fact]
    public void Foreign_words_are_left_alone_by_default()
    {
        // Words with letters Uzbek does not use (w, c outside ch) are foreign. Words like "Linux" that
        // use only Uzbek letters are converted (the lexicon may refine this later).
        Assert.Equal("Windows ва Microsoft", T.Convert("Windows va Microsoft", Script.Cyrillic));
        Assert.EndsWith("ва Линух", T.Convert("Windows va Linux", Script.Cyrillic, new TransliterationOptions { SkipForeignWords = false }), StringComparison.Ordinal);
    }

    [Fact]
    public void Russian_words_with_russian_only_letters_stay_cyrillic()
    {
        Assert.Equal("Bu «Общество» degani", T.Convert("Бу «Общество» дегани", Script.Latin95));
    }
}

public sealed class LexiconCyrillicSpellerTests
{
    private static readonly Lazy<UzImlo.Core.Orthography.Transliterator> WithLexicon = new(() =>
        new UzImlo.Core.Orthography.Transliterator().UseLexicon(TestData.Full.Acceptor(Script.Cyrillic), TestData.Frequencies));

    [Theory]
    [InlineData("konferensiya", "конференция")]
    [InlineData("Konferensiyasining", "Конференциясининг")]
    [InlineData("yetgan", "етган")]
    [InlineData("etgan", "этган")]
    [InlineData("fakultet", "факультет")]
    [InlineData("kitob", "китоб")]
    [InlineData("sen-la", "сен-ла")]
    [InlineData("kitb", "китб")]
    public void UsesTheLexiconForLatinToCyrillic(string latin, string cyrillic) =>
        Assert.Equal(cyrillic, WithLexicon.Value.ConvertWord(latin, Script.Latin95, Script.Cyrillic));

    [Fact]
    public void GoldenPairsWithLexicon()
    {
        var rows = TestData.ReadTsv("tests/golden/translit-pairs.tsv").Where(c => c.Length > 3).ToList();
        var t = WithLexicon.Value;
        string Cyr(string[] r) => t.ConvertWord(UzImlo.Core.Text.WordNormalizer.Normalize(r[1]), Script.Latin95, Script.Cyrillic);
        var regressions = rows.Where(r => r[3] == "ok" && Cyr(r) != r[0]).Select(r => $"{r[1]}→{Cyr(r)} (expected {r[0]})").ToList();
        Assert.True(regressions.Count == 0, string.Join(", ", regressions.Take(20)));
        var lexicon = rows.Where(r => r[3] == "lexicon").ToList();
        int solved = lexicon.Count(r => Cyr(r) == r[0]);
        Assert.True(solved >= 30, $"lexicon pairs solved: {solved}/{lexicon.Count}");
    }

    [Fact]
    public void RulesAloneCannotTell() =>
        Assert.Equal("конференсия", new UzImlo.Core.Orthography.Transliterator().ConvertWord("konferensiya", Script.Latin95, Script.Cyrillic));
}
