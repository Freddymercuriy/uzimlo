namespace UzImlo.Core;

/// <summary>The three Uzbek orthographies handled by UzImlo (see docs/ORTHOGRAPHY.md).</summary>
public enum Script : byte
{
    /// <summary>No Uzbek script could be determined (digits, punctuation, foreign letters).</summary>
    Unknown = 0,

    /// <summary>Uzbek Cyrillic (`cyr`).</summary>
    Cyrillic = 1,

    /// <summary>Uzbek Latin, 1995 alphabet (`lat95`): oʻ gʻ sh ch ng ʼ.</summary>
    Latin95 = 2,

    /// <summary>Uzbek Latin, reformed alphabet of Law OʻRQ-1184 (`lat26`): ö ğ ş ç ʼ.</summary>
    Latin26 = 3,
}

/// <summary>Helpers for <see cref="Script"/>.</summary>
public static class ScriptExtensions
{
    /// <summary>All three Uzbek scripts, in a stable order.</summary>
    public static readonly IReadOnlyList<Script> All = [Script.Cyrillic, Script.Latin95, Script.Latin26];

    /// <summary>Short identifier used in file names and the CLI (`cyr`, `lat95`, `lat26`).</summary>
    public static string Id(this Script script) => script switch
    {
        Script.Cyrillic => "cyr",
        Script.Latin95 => "lat95",
        Script.Latin26 => "lat26",
        _ => "unknown",
    };

    /// <summary>Parses an identifier produced by <see cref="Id"/>; case-insensitive.</summary>
    public static bool TryParse(string? id, out Script script)
    {
        script = (id ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "cyr" or "cyrl" or "cyrillic" => Script.Cyrillic,
            "lat95" or "lat" or "latn" or "latin" => Script.Latin95,
            "lat26" or "new" or "latin26" => Script.Latin26,
            _ => Script.Unknown,
        };
        return script != Script.Unknown;
    }

    /// <summary>True for the two Latin orthographies.</summary>
    public static bool IsLatin(this Script script) => script is Script.Latin95 or Script.Latin26;
}
