using System.ComponentModel;
using System.Globalization;
using System.Text;
using Avalonia.Data;
using Avalonia.Markup.Xaml;
using UzImlo.Core;
using UzImlo.Core.Orthography;

namespace UzImlo.App.Localization;

/// <summary>
/// Interface strings (F-18): one table in Uzbek `lat95` (<c>Resources/strings.tsv</c>) with an
/// English column; `lat26` and Cyrillic are generated from the Uzbek text by UzImlo's own
/// transliterator, so the three Uzbek interfaces can never drift apart. Text in `backticks` is
/// kept as written (product names). Missing keys fall back to Uzbek, then English, then the key.
/// Bindings to the indexer update when the language changes.
/// </summary>
public sealed class Localizer : INotifyPropertyChanged
{
    /// <summary>Interface language ids, in the order shown in settings.</summary>
    public static readonly string[] Languages = ["lat95", "lat26", "cyr", "en"];

    private static readonly Lazy<Localizer> Shared = new(() => new Localizer());
    private readonly Dictionary<string, string> _uzbek = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _english = new(StringComparer.Ordinal);
    private readonly Transliterator _translit = new();
    private Dictionary<string, string> _current = new(StringComparer.Ordinal);

    private Localizer()
    {
        using var stream = typeof(Localizer).Assembly.GetManifestResourceStream("UzImlo.App.strings.tsv")
            ?? throw new InvalidDataException("Embedded interface strings missing.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            string[] c = line.Split('\t');
            if (c.Length >= 3)
            {
                _uzbek[c[0]] = c[1];
                _english[c[0]] = c[2];
            }
        }

        SetLanguage("lat95");
    }

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Raised after the language changed.</summary>
    public event EventHandler? LanguageChanged;

    /// <summary>The shared instance used by bindings.</summary>
    public static Localizer Instance => Shared.Value;

    /// <summary>The current language id.</summary>
    public string Language { get; private set; } = "lat95";

    /// <summary>All keys.</summary>
    public IReadOnlyCollection<string> Keys => _uzbek.Keys;

    /// <summary>The source (Uzbek `lat95`) text of a key, with its backtick markers.</summary>
    public string Source(string key) => _uzbek.GetValueOrDefault(key, key);

    /// <summary>The English text of a key.</summary>
    public string English(string key) => _english.GetValueOrDefault(key, key);

    /// <summary>The text of <paramref name="key"/> in the current language.</summary>
    public string this[string key] =>
        _current.TryGetValue(key, out string? v) ? v
        : _uzbek.TryGetValue(key, out v) ? Generate(v, "lat95")
        : _english.TryGetValue(key, out v) ? Generate(v, "en")
        : key;

    /// <summary>Formats <paramref name="key"/> with arguments.</summary>
    public string Format(string key, params object?[] args) => string.Format(CultureInfo.CurrentCulture, this[key], args);

    /// <summary>Switches the language (lat95, lat26, cyr, en); unknown ids select lat95.</summary>
    public void SetLanguage(string language)
    {
        if (!Languages.Contains(language))
        {
            language = "lat95";
        }

        var table = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, uz) in _uzbek)
        {
            table[key] = language == "en" ? Generate(_english.GetValueOrDefault(key, uz), "en") : Generate(uz, language);
        }

        _current = table;
        Language = language;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Language)));
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The script of the current language (`lat95` for English).</summary>
    public Script Script => Language switch
    {
        "cyr" => Script.Cyrillic,
        "lat26" => Script.Latin26,
        _ => Script.Latin95,
    };

    /// <summary>Converts Uzbek `lat95` text to the script of <paramref name="language"/> (backtick segments kept).</summary>
    public string Generate(string text, string language)
    {
        var sb = new StringBuilder(text.Length);
        string[] parts = text.Split('`');
        for (int i = 0; i < parts.Length; i++)
        {
            bool keep = i % 2 == 1 || language is "lat95" or "en";
            sb.Append(keep ? parts[i] : Convert(parts[i], language == "cyr" ? Script.Cyrillic : Script.Latin26));
        }

        return sb.ToString();
    }

    /// <summary>Converts Uzbek text written in `lat95` (descriptions, messages) to the current interface script.</summary>
    public string ToInterfaceScript(string lat95) => Language is "cyr" or "lat26" ? Generate(lat95, Language) : lat95;

    private string Convert(string text, Script to) =>
        _translit.Convert(text, to, new TransliterationOptions { SkipForeignWords = false, FixHomoglyphs = false, SourceLatin = Script.Latin95 });
}

/// <summary>
/// XAML: <c>{loc:Tip menu.file.open, Gesture=Ctrl+O}</c> — the interface string as a tooltip or an
/// accessible name: access-key underscores and the trailing ellipsis are removed and the shortcut,
/// if given, is appended in brackets. Updated on language change.
/// </summary>
public sealed class TipExtension : MarkupExtension
{
    /// <summary>Creates the extension.</summary>
    public TipExtension()
    {
    }

    /// <summary>Creates the extension for <paramref name="key"/>.</summary>
    public TipExtension(string key) => Key = key;

    /// <summary>The string key.</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>Keyboard shortcut shown after the text, e.g. <c>Ctrl+O</c>.</summary>
    public string? Gesture { get; set; }

    /// <summary>Plain label of <paramref name="text"/>: no access-key marker, no trailing ellipsis or colon.</summary>
    public static string Clean(string text) =>
        text.Replace("_", string.Empty, StringComparison.Ordinal).TrimEnd('…', ':', ' ');

    /// <summary>Label with the shortcut in brackets.</summary>
    public static string WithGesture(string text, string? gesture) =>
        string.IsNullOrEmpty(gesture)
            ? Clean(text)
            : $"{Clean(text)} ({gesture.Replace("Plus", "+", StringComparison.Ordinal).Replace("Minus", "−", StringComparison.Ordinal)})";

    /// <inheritdoc />
    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new ReflectionBinding($"[{Key}]") { Source = Localizer.Instance, Mode = BindingMode.OneWay, Converter = new TipConverter(Gesture) };

    private sealed class TipConverter(string? gesture) : Avalonia.Data.Converters.IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            value is string s ? WithGesture(s, gesture) : value;

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => value;
    }
}

/// <summary>XAML: <c>{loc:Tr menu.file}</c> — a binding to the interface string, updated on language change.</summary>
public sealed class TrExtension : MarkupExtension
{
    /// <summary>Creates the extension.</summary>
    public TrExtension()
    {
    }

    /// <summary>Creates the extension for <paramref name="key"/>.</summary>
    public TrExtension(string key) => Key = key;

    /// <summary>The string key.</summary>
    public string Key { get; set; } = string.Empty;

    /// <inheritdoc />
    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new ReflectionBinding($"[{Key}]") { Source = Localizer.Instance, Mode = BindingMode.OneWay };
}
