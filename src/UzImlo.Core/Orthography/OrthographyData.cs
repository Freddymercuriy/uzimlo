using System.Reflection;

namespace UzImlo.Core.Orthography;

/// <summary>
/// The orthography tables of <c>data/orthography/</c>: alphabets, conversion rules, system
/// exceptions and homoglyphs. Embedded in the assembly at build time (ADR 0003: rules are data);
/// a data directory may override them. Immutable and thread-safe.
/// </summary>
public sealed class OrthographyData
{
    private const string ResourcePrefix = "UzImlo.Orthography.";
    private static readonly Lazy<OrthographyData> EmbeddedInstance = new(() => Load(ReadEmbedded));
    private readonly Dictionary<(Script From, Script To), RuleTransliterator> _directions = [];

    private OrthographyData(
        IReadOnlyDictionary<Script, Alphabet> alphabets,
        IReadOnlyList<RuleTable> tables,
        IReadOnlyList<TransliterationException> systemExceptions,
        IReadOnlyList<(char Latin, char Cyrillic)> homoglyphs,
        IReadOnlySet<string> keepLatin)
    {
        Alphabets = alphabets;
        KeepLatin = keepLatin;
        SystemExceptions = systemExceptions;
        Homoglyphs = homoglyphs;
        foreach (var t in tables)
        {
            _directions[(t.From, t.To)] = new RuleTransliterator(t, alphabets[t.From]);
        }
    }

    /// <summary>The tables embedded in UzImlo.Core.</summary>
    public static OrthographyData Embedded => EmbeddedInstance.Value;

    /// <summary>Alphabets by script.</summary>
    public IReadOnlyDictionary<Script, Alphabet> Alphabets { get; }

    /// <summary>System transliteration exceptions (<c>exceptions.tsv</c>).</summary>
    public IReadOnlyList<TransliterationException> SystemExceptions { get; }

    /// <summary>Latin/Cyrillic look-alike letter pairs (<c>homoglyphs.tsv</c>).</summary>
    public IReadOnlyList<(char Latin, char Cyrillic)> Homoglyphs { get; }

    /// <summary>Latin abbreviations kept unchanged in Cyrillic text (<c>keep-latin.tsv</c>), case-sensitive.</summary>
    public IReadOnlySet<string> KeepLatin { get; }

    /// <summary>The rule transliterator for a direction that has its own table.</summary>
    public RuleTransliterator Direction(Script from, Script to) =>
        _directions.TryGetValue((from, to), out var t)
            ? t
            : throw new ArgumentException($"No rule table for {from.Id()} → {to.Id()}.");

    /// <summary>Loads the tables from <paramref name="directory"/> (files named as in data/orthography).</summary>
    public static OrthographyData LoadFromDirectory(string directory) =>
        Load(name =>
        {
            string path = Path.Combine(directory, name);
            return File.Exists(path) ? new StreamReader(path, System.Text.Encoding.UTF8) : ReadEmbedded(name);
        });

    private static TextReader ReadEmbedded(string name)
    {
        var stream = typeof(OrthographyData).Assembly.GetManifestResourceStream(ResourcePrefix + name)
            ?? throw new InvalidDataException($"Embedded orthography table missing: {name}");
        return new StreamReader(stream, System.Text.Encoding.UTF8);
    }

    private static OrthographyData Load(Func<string, TextReader> open)
    {
        var alphabets = ReadAlphabets(open("alphabets.tsv"));
        var tables = new List<RuleTable>();
        foreach (var (file, from, to) in new[]
        {
            ("cyr-lat95.tsv", Script.Cyrillic, Script.Latin95),
            ("lat95-cyr.tsv", Script.Latin95, Script.Cyrillic),
            ("lat95-lat26.tsv", Script.Latin95, Script.Latin26),
            ("lat26-lat95.tsv", Script.Latin26, Script.Latin95),
        })
        {
            using var r = open(file);
            tables.Add(RuleTable.Parse(Path.GetFileNameWithoutExtension(file), from, to, r));
        }

        List<TransliterationException> exceptions;
        using (var r = open("exceptions.tsv"))
        {
            exceptions = [.. ExceptionList.ReadTsv(r)];
        }

        var homoglyphs = new List<(char, char)>();
        using (var r = open("homoglyphs.tsv"))
        {
            while (r.ReadLine() is { } line)
            {
                if (line.Length == 0 || line[0] == '#')
                {
                    continue;
                }

                string[] cols = line.Split('\t');
                if (cols.Length >= 2 && cols[0].Length == 1 && cols[1].Length == 1)
                {
                    homoglyphs.Add((cols[0][0], cols[1][0]));
                }
            }
        }

        var keepLatin = new HashSet<string>(StringComparer.Ordinal);
        using (var r = open("keep-latin.tsv"))
        {
            while (r.ReadLine() is { } line)
            {
                string w = line.Split('#', 2)[0].Trim();
                if (w.Length > 0)
                {
                    keepLatin.Add(w);
                }
            }
        }

        return new OrthographyData(alphabets, tables, exceptions, homoglyphs, keepLatin);
    }

    private static Dictionary<Script, Alphabet> ReadAlphabets(TextReader reader)
    {
        var letters = new Dictionary<Script, List<Letter>>();
        using (reader)
        {
            while (reader.ReadLine() is { } line)
            {
                if (line.Length == 0 || line[0] == '#')
                {
                    continue;
                }

                string[] c = line.Split('\t');
                if (c.Length < 5 || !ScriptExtensions.TryParse(c[0], out var script))
                {
                    throw new InvalidDataException($"alphabets.tsv: bad line '{line}'");
                }

                if (!letters.TryGetValue(script, out var list))
                {
                    letters[script] = list = [];
                }

                list.Add(new Letter(c[1], c[2], int.Parse(c[3], System.Globalization.CultureInfo.InvariantCulture), c[4][0]));
            }
        }

        return letters.ToDictionary(kv => kv.Key, kv => new Alphabet(kv.Key, kv.Value));
    }

    /// <summary>Names of the embedded tables (diagnostics).</summary>
    public static IEnumerable<string> EmbeddedNames() =>
        Assembly.GetExecutingAssembly().GetManifestResourceNames()
            .Where(n => n.StartsWith(ResourcePrefix, StringComparison.Ordinal))
            .Select(n => n[ResourcePrefix.Length..]);
}
