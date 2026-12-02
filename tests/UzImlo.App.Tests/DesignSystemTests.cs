using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;

namespace UzImlo.App.Tests;

/// <summary>The design tokens of docs/UI_DESIGN.md: both themes define every token and meet WCAG AA.</summary>
public class DesignSystemTests
{
    private static readonly string[] Tokens =
    [
        "Chrome", "Surface", "Panel", "Card", "Border", "Text", "TextSecondary", "Accent", "AccentFill",
        "AccentSubtle", "Error", "ErrorSubtle", "Success", "MarkSpelling", "MarkHomoglyph", "MarkNotice",
        "Hover", "Pressed", "Selection",
    ];

    public static TheoryData<string, string, double> Pairs => new()
    {
        // text on every surface it is used on: AA for normal text
        { "Text", "Chrome", 4.5 }, { "Text", "Surface", 4.5 }, { "Text", "Panel", 4.5 }, { "Text", "Card", 4.5 },
        { "TextSecondary", "Chrome", 4.5 }, { "TextSecondary", "Surface", 4.5 }, { "TextSecondary", "Panel", 4.5 }, { "TextSecondary", "Card", 4.5 },
        { "Accent", "Chrome", 4.5 }, { "Accent", "Surface", 4.5 }, { "Accent", "Panel", 4.5 }, { "Accent", "Card", 4.5 }, { "Accent", "AccentSubtle", 4.5 },
        { "Error", "Chrome", 4.5 }, { "Error", "Panel", 4.5 }, { "Error", "ErrorSubtle", 4.5 },
        { "Success", "Chrome", 4.5 }, { "Success", "Panel", 4.5 },
        // marks and other graphics: AA for non-text (3:1)
        { "MarkSpelling", "Surface", 3 }, { "MarkHomoglyph", "Surface", 3 }, { "MarkNotice", "Surface", 3 },
        { "MarkSpelling", "Panel", 3 }, { "MarkHomoglyph", "Panel", 3 }, { "MarkNotice", "Panel", 3 },
    };

    [AvaloniaTheory]
    [MemberData(nameof(Pairs))]
    public void Colour_pairs_meet_WCAG_AA_in_both_themes(string foreground, string background, double minimum)
    {
        foreach (var theme in new[] { ThemeVariant.Light, ThemeVariant.Dark })
        {
            double ratio = Contrast(Token(foreground, theme), Token(background, theme));
            Assert.True(ratio >= minimum, $"{theme}: {foreground} on {background} is {ratio:F2}:1, needs {minimum}:1");
        }
    }

    [AvaloniaFact]
    public void White_text_on_accent_buttons_meets_AA_and_every_token_exists_in_both_themes()
    {
        foreach (var theme in new[] { ThemeVariant.Light, ThemeVariant.Dark })
        {
            Assert.True(Contrast(Colors.White, Token("AccentFill", theme)) >= 4.5, $"{theme}: white on AccentFill");
            foreach (string token in Tokens)
            {
                _ = Token(token, theme);
            }
        }

        Assert.NotEqual(Token("Surface", ThemeVariant.Light), Token("Surface", ThemeVariant.Dark));
    }

    [AvaloniaFact]
    public void Every_icon_is_vector_geometry_on_the_20_px_grid()
    {
        var app = Application.Current!;
        string[] keys = ["New", "Open", "Save", "Print", "Undo", "Redo", "Check", "Next", "Find", "Izoh", "Errors", "Settings", "Close", "Ok", "Error", "Add", "Subtract", "Delete", "Import", "Export", "ChevronUp", "ChevronDown", "Script"];
        foreach (string key in keys)
        {
            Assert.True(app.TryFindResource("Icon." + key, out object? value), key);
            var bounds = Assert.IsAssignableFrom<Geometry>(value).Bounds;
            Assert.True(bounds.Left >= 0 && bounds.Top >= 0 && bounds.Right <= 20 && bounds.Bottom <= 20, $"{key}: {bounds}");
        }
    }

    internal static Color Token(string name, ThemeVariant theme)
    {
        Assert.True(Application.Current!.TryFindResource($"Uz.{name}Brush", theme, out object? value), $"Uz.{name}Brush missing in {theme}");
        return Assert.IsAssignableFrom<ISolidColorBrush>(value).Color;
    }

    /// <summary>WCAG 2 contrast ratio; a translucent foreground is not expected here.</summary>
    private static double Contrast(Color a, Color b)
    {
        double la = Luminance(a), lb = Luminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    private static double Luminance(Color c)
    {
        static double Channel(byte v)
        {
            double s = v / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Channel(c.R)) + (0.7152 * Channel(c.G)) + (0.0722 * Channel(c.B));
    }
}
