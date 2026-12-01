using System.Text;

namespace UzImlo.Core.Orthography;

/// <summary>A transliteration exception: a Cyrillic stem and its official Latin (1995) spelling.</summary>
/// <param name="Cyrillic">Cyrillic form, lower case (сентябрь).</param>
/// <param name="Latin">Latin 1995 form, lower case, canonical apostrophes (sentabr).</param>
/// <param name="Note">Optional comment.</param>
public sealed record TransliterationException(string Cyrillic, string Latin, string? Note = null);

/// <summary>
/// Words that do not follow the letter rules (F-07), applied in both directions. An entry also
/// covers inflected forms: the stem followed by a common suffix chain (сентябрда ↔ sentabrda).
/// A final ь/ъ of the Cyrillic stem is dropped before a suffix. Thread-safe for reads; writes
/// replace the immutable index (copy-on-write).
/// </summary>
public sealed class ExceptionList
{
    private readonly object _gate = new();
    private readonly SuffixSet _suffixes;
    private Index _index = Index.Empty;

    /// <summary>Creates an empty list that recognises inflected forms with <paramref name="suffixes"/>.</summary>
    public ExceptionList(SuffixSet suffixes) => _suffixes = suffixes;

    /// <summary>Number of entries.</summary>
    public int Count => _index.Entries.Count;

    /// <summary>All entries in insertion order.</summary>
    public IReadOnlyList<TransliterationException> Entries => _index.Entries;

    /// <summary>Raised after the list changes.</summary>
    public event EventHandler? Changed;

    /// <summary>Adds or replaces an entry (matched by either form).</summary>
    public void Add(string cyrillic, string latin, string? note = null)
    {
        var entry = new TransliterationException(Clean(cyrillic), Text.WordNormalizer.Normalize(Clean(latin)).ToLowerInvariant(), note);
        if (entry.Cyrillic.Length == 0 || entry.Latin.Length == 0)
        {
            throw new ArgumentException("Both forms are required.");
        }

        lock (_gate)
        {
            var list = _index.Entries.Where(e => e.Cyrillic != entry.Cyrillic && e.Latin != entry.Latin).ToList();
            list.Add(entry);
            _index = new Index(list);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Removes the entry with this Cyrillic or Latin form.</summary>
    public bool Remove(string form)
    {
        string key = Clean(form);
        string latKey = Text.WordNormalizer.Normalize(key);
        bool removed;
        lock (_gate)
        {
            var list = _index.Entries.Where(e => e.Cyrillic != key && e.Latin != latKey).ToList();
            removed = list.Count != _index.Entries.Count;
            if (removed)
            {
                _index = new Index(list);
            }
        }

        if (removed)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }

        return removed;
    }

    /// <summary>Replaces all entries.</summary>
    public void ReplaceAll(IEnumerable<TransliterationException> entries)
    {
        var list = new List<TransliterationException>();
        foreach (var e in entries)
        {
            list.Add(e with { Cyrillic = Clean(e.Cyrillic), Latin = Text.WordNormalizer.Normalize(Clean(e.Latin)).ToLowerInvariant() });
        }

        lock (_gate)
        {
            _index = new Index(list);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// If <paramref name="lowerWord"/> (Cyrillic, lower case) is an exception or an inflected form of
    /// one, returns the Latin stem and the Cyrillic suffix remainder (still to be converted).
    /// </summary>
    public bool TryMatchCyrillic(string lowerWord, out string latinStem, out string cyrillicRemainder)
    {
        var index = _index;
        if (index.ByCyrillic.TryGetValue(lowerWord, out var exact))
        {
            latinStem = exact.Latin;
            cyrillicRemainder = string.Empty;
            return true;
        }

        foreach (var (stem, entry) in index.CyrillicStems)
        {
            if (lowerWord.Length > stem.Length && lowerWord.StartsWith(stem, StringComparison.Ordinal)
                && _suffixes.ContainsCyrillic(lowerWord[stem.Length..]))
            {
                latinStem = entry.Latin;
                cyrillicRemainder = lowerWord[stem.Length..];
                return true;
            }
        }

        latinStem = cyrillicRemainder = string.Empty;
        return false;
    }

    /// <summary>
    /// If <paramref name="lowerWord"/> (Latin 1995, lower case, canonical) is an exception or an
    /// inflected form of one, returns the Cyrillic form (stem without final ь/ъ before a suffix) and
    /// the Latin suffix remainder.
    /// </summary>
    public bool TryMatchLatin(string lowerWord, out string cyrillicStem, out string latinRemainder)
    {
        var index = _index;
        if (index.ByLatin.TryGetValue(lowerWord, out var exact))
        {
            cyrillicStem = exact.Cyrillic;
            latinRemainder = string.Empty;
            return true;
        }

        foreach (var entry in index.Entries)
        {
            if (lowerWord.Length > entry.Latin.Length && lowerWord.StartsWith(entry.Latin, StringComparison.Ordinal)
                && _suffixes.ContainsLatin(lowerWord[entry.Latin.Length..]))
            {
                cyrillicStem = StemForSuffix(entry.Cyrillic);
                latinRemainder = lowerWord[entry.Latin.Length..];
                return true;
            }
        }

        cyrillicStem = latinRemainder = string.Empty;
        return false;
    }

    /// <summary>Reads entries from a TSV file: <c>cyr	lat95	# note</c>.</summary>
    public static IEnumerable<TransliterationException> ReadTsv(TextReader reader)
    {
        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            string[] cols = line.Split('\t');
            if (cols.Length < 2 || cols[0].Trim().Length == 0 || cols[1].Trim().Length == 0)
            {
                continue;
            }

            string? note = cols.Length > 2 ? cols[2].Trim().TrimStart('#').Trim() : null;
            yield return new TransliterationException(cols[0].Trim(), cols[1].Trim(), string.IsNullOrEmpty(note) ? null : note);
        }
    }

    /// <summary>Writes entries as TSV (UTF-8, header comment).</summary>
    public void WriteTsv(TextWriter writer)
    {
        writer.WriteLine("# cyr\tlat95\tnote — UzImlo transliteration exceptions");
        foreach (var e in Entries)
        {
            writer.WriteLine(e.Note is null ? $"{e.Cyrillic}\t{e.Latin}" : $"{e.Cyrillic}\t{e.Latin}\t# {e.Note}");
        }
    }

    /// <summary>The Cyrillic stem used before a suffix: a final ь or ъ is dropped (сентябрь → сентябр-да).</summary>
    public static string StemForSuffix(string cyrillic) =>
        cyrillic.Length > 1 && cyrillic[^1] is 'ь' or 'ъ' ? cyrillic[..^1] : cyrillic;

    private static string Clean(string s) => s.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormC);

    private sealed class Index
    {
        public static readonly Index Empty = new([]);

        public Index(List<TransliterationException> entries)
        {
            Entries = entries;
            ByCyrillic = new Dictionary<string, TransliterationException>(StringComparer.Ordinal);
            ByLatin = new Dictionary<string, TransliterationException>(StringComparer.Ordinal);
            var stems = new List<(string, TransliterationException)>();
            foreach (var e in entries)
            {
                ByCyrillic[e.Cyrillic] = e;
                ByLatin[e.Latin] = e;
                stems.Add((StemForSuffix(e.Cyrillic), e));
                if (StemForSuffix(e.Cyrillic) != e.Cyrillic)
                {
                    stems.Add((e.Cyrillic, e)); // сентябрьда is also accepted on input
                }
            }

            // Longest stems first so that the most specific entry wins.
            stems.Sort((a, b) => b.Item1.Length.CompareTo(a.Item1.Length));
            CyrillicStems = stems;
        }

        public List<TransliterationException> Entries { get; }

        public Dictionary<string, TransliterationException> ByCyrillic { get; }

        public Dictionary<string, TransliterationException> ByLatin { get; }

        public List<(string Stem, TransliterationException Entry)> CyrillicStems { get; }
    }
}

/// <summary>
/// Common inflectional suffix chains used to recognise inflected forms of exception stems
/// (sentabr-da, sirk-ka, budjet-ning). Generated from a small nominal paradigm in Latin and
/// converted to Cyrillic with the rule tables.
/// </summary>
public sealed class SuffixSet
{
    private readonly HashSet<string> _latin;
    private readonly HashSet<string> _cyrillic;

    /// <summary>Creates the set from Latin chains and their Cyrillic conversions.</summary>
    public SuffixSet(IEnumerable<string> latin, Func<string, string> toCyrillic)
    {
        _latin = new HashSet<string>(latin, StringComparer.Ordinal);
        _cyrillic = new HashSet<string>(_latin.Select(toCyrillic), StringComparer.Ordinal);
    }

    /// <summary>Number of Latin chains.</summary>
    public int Count => _latin.Count;

    /// <summary>True if <paramref name="remainder"/> is a known Latin suffix chain.</summary>
    public bool ContainsLatin(string remainder) => _latin.Contains(remainder);

    /// <summary>True if <paramref name="remainder"/> is a known Cyrillic suffix chain.</summary>
    public bool ContainsCyrillic(string remainder) => _cyrillic.Contains(remainder);

    /// <summary>
    /// The nominal paradigm: [plural] [possessive] [case or -dagi/-gacha/-day/-cha], for stems
    /// ending in a consonant or a vowel, including the -ka/-qa allomorphs.
    /// </summary>
    public static IEnumerable<string> NominalChains()
    {
        // Common derivations of a stem (rayon → rayonlashtirish, sirk → sirkchi), then inflection.
        string[] derivation = ["", "li", "lik", "siz", "chi", "dor", "lash", "lashtir", "lashtirish", "lashuv", "iy", "viy", "cha"];
        foreach (string d in derivation)
        {
            foreach (string chain in InflectionChains())
            {
                string full = d + chain;
                if (full.Length > 0)
                {
                    yield return full;
                }
            }

            if (d.Length > 0)
            {
                yield return d;
            }
        }
    }

    private static IEnumerable<string> InflectionChains()
    {
        string[] plural = ["", "lar"];
        string[] possessive = ["", "im", "ing", "i", "imiz", "ingiz", "m", "ng", "si", "miz", "ngiz", "lari"];
        string[] cases = ["", "ni", "ning", "ga", "ka", "qa", "da", "dan", "dagi", "gacha", "day", "dek", "cha", "lik", "chi", "mi", "ku", "dir"];
        foreach (string p in plural)
        {
            foreach (string s in possessive)
            {
                if (p.Length > 0 && s == "lari")
                {
                    continue;
                }

                foreach (string c in cases)
                {
                    string chain = p + s + c;
                    if (chain.Length > 0)
                    {
                        yield return chain;
                    }
                }
            }
        }
    }
}
