using UzImlo.Core.Data;
using UzImlo.Core.Suggestions;

namespace UzImlo.Core.Tests;

/// <summary>Suggestions over the full compiled lexicon (L-09, L-10).</summary>
public class SuggesterTests
{
    private static readonly Lazy<Suggester> Full = new(() =>
    {
        var data = LanguageData.Load(TestData.DataDirectory);
        return new Suggester(data, FrequencyTable.Load(Path.Combine(TestData.DataDirectory, "frequency")));
    });

    [Theory]
    // brief §6.5: must work in every script
    [InlineData("habar", "xabar", Script.Latin95)]
    [InlineData("xafta", "hafta", Script.Latin95)]
    [InlineData("shaxar", "shahar", Script.Latin95)]
    [InlineData("maxalla", "mahalla", Script.Latin95)]
    [InlineData("xatto", "hatto", Script.Latin95)]
    [InlineData("tugri", "toʻgʻri", Script.Latin95)]
    [InlineData("mumkun", "mumkin", Script.Latin95)]
    [InlineData("aval", "avval", Script.Latin95)]
    [InlineData("ҳабар", "хабар", Script.Cyrillic)]
    [InlineData("хафта", "ҳафта", Script.Cyrillic)]
    [InlineData("шахар", "шаҳар", Script.Cyrillic)]
    [InlineData("махалла", "маҳалла", Script.Cyrillic)]
    [InlineData("хатто", "ҳатто", Script.Cyrillic)]
    [InlineData("тугри", "тўғри", Script.Cyrillic)]
    [InlineData("мумкун", "мумкин", Script.Cyrillic)]
    [InlineData("авал", "аввал", Script.Cyrillic)]
    [InlineData("habar", "xabar", Script.Latin26)]
    [InlineData("xafta", "hafta", Script.Latin26)]
    [InlineData("şaxar", "şahar", Script.Latin26)]
    [InlineData("maxalla", "mahalla", Script.Latin26)]
    [InlineData("tugri", "töğri", Script.Latin26)]
    [InlineData("mumkun", "mumkin", Script.Latin26)]
    // reference description examples (L-10)
    [InlineData("меёрларга", "меъёрларга", Script.Cyrillic)]
    [InlineData("конунсизлика", "қонунсизликка", Script.Cyrillic)]
    [InlineData("демакратик", "демократик", Script.Cyrillic)]
    [InlineData("фуқоролар", "фуқаролар", Script.Cyrillic)]
    public void Required_corrections_are_in_the_top_three(string typed, string expected, Script script)
    {
        var list = Full.Value.Suggest(typed, script);
        Assert.Contains(expected, list.Take(3).Select(s => s.Word));
    }

    [Fact]
    public void Suggestions_are_valid_words_and_keep_capitalisation()
    {
        var list = Full.Value.Suggest("Habar", Script.Latin95);
        Assert.Equal("Xabar", list[0].Word);
        Assert.All(list, s => Assert.True(s.Cost <= 2.0));
    }

    [Fact]
    public void Missing_space_is_suggested()
    {
        Assert.Contains("kitob juda", Full.Value.Suggest("kitobjuda", Script.Latin95).Select(s => s.Word));
    }
}
