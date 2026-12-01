using UzImlo.Core.Orthography;

namespace UzImlo.Core.Text;

/// <summary>
/// Conversion between the 1995 Latin alphabet (`lat95`) and the reformed alphabet (`lat26`) for
/// canonical words, driven by <c>data/orthography/lat95-lat26.tsv</c> and <c>lat26-lat95.tsv</c>
/// (oʻ↔ö, gʻ↔ğ, sh↔ş, ch↔ç, provisional sʼh↔sh; ADR 0003). Case-aware. Thread-safe.
/// </summary>
public static class LatinOrthography
{
    /// <summary>Converts a canonical `lat95` word to `lat26`.</summary>
    public static string ToLat26(string word) =>
        OrthographyData.Embedded.Direction(Script.Latin95, Script.Latin26).Convert(word);

    /// <summary>Converts a canonical `lat26` word to `lat95`.</summary>
    public static string ToLat95(string word) =>
        OrthographyData.Embedded.Direction(Script.Latin26, Script.Latin95).Convert(word);
}
