namespace UzImlo.Core.Checking;

/// <summary>What is wrong with a word.</summary>
public enum IssueKind : byte
{
    /// <summary>The word is not in the lexicon (red underline).</summary>
    Spelling,

    /// <summary>The word mixes Cyrillic and Latin look-alike letters (F-16).</summary>
    Homoglyph,

    /// <summary>Non-canonical apostrophe; reported only with strict typography (F-15).</summary>
    Apostrophe,

    /// <summary>A `lat95` spelling inside a `lat26` document (oʻ gʻ sh ch instead of ö ğ ş ç).</summary>
    OldAlphabet,
}

/// <summary>A problem found in the text.</summary>
/// <param name="Start">Offset of the word in the checked text.</param>
/// <param name="Length">Length of the word.</param>
/// <param name="Kind">Kind of problem.</param>
/// <param name="Script">Script the word was checked in.</param>
/// <param name="Word">The word as written.</param>
/// <param name="Fix">A one-click replacement when the fix is certain (homoglyphs, apostrophes, old letters).</param>
public readonly record struct Issue(int Start, int Length, IssueKind Kind, Script Script, string Word, string? Fix = null)
{
    /// <summary>Offset one past the end of the word.</summary>
    public int End => Start + Length;
}

/// <summary>Options that change what is reported.</summary>
public sealed record CheckerOptions
{
    /// <summary>Default options.</summary>
    public static readonly CheckerOptions Default = new();

    /// <summary>Report non-canonical apostrophes (ʻ U+02BB in oʻ/gʻ, ʼ U+02BC for the tutuq).</summary>
    public bool StrictTypography { get; init; }

    /// <summary>Skip words that are clearly Russian or English (F-17).</summary>
    public bool SkipForeignWords { get; init; } = true;

    /// <summary>Do not check abbreviations (BMT, ToshDU, BMTning).</summary>
    public bool IgnoreAbbreviations { get; init; } = true;

    /// <summary>Force the Latin orthography of the document; null = detect.</summary>
    public Script? LatinOrthography { get; init; }

    /// <summary>
    /// Flag valid but very rare words when one common Uzbek confusion (x↔h, q↔k, missing ʻ/ʼ, х↔ҳ,
    /// ў↔у …) turns them into a very frequent word (likely real-word typos, e.g. hol ← xol). Needs
    /// word frequencies.
    /// </summary>
    public bool FlagLikelyTypos { get; init; } = true;

    /// <summary>Frequency ratio required by <see cref="FlagLikelyTypos"/>.</summary>
    public int LikelyTypoMinFrequency { get; init; } = 1000;
}
