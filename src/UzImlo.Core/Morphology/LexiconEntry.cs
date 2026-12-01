using System.Text;
using UzImlo.Core.Text;

namespace UzImlo.Core.Morphology;

/// <summary>
/// A stem of the lexicon (<c>data/lexicon/*.tsv</c>): lemma in canonical `lat95`, continuation
/// class, flags and an explicit Cyrillic form when the rules cannot derive it.
/// </summary>
/// <param name="Lemma">Canonical `lat95` form; proper nouns are capitalised.</param>
/// <param name="Class">Continuation class of the grammar (N, A, V, NP, NUM, ADV, W …).</param>
/// <param name="Flags">Flags: <c>kq</c> (k→g, q→gʻ before possessives), <c>drop</c> (vowel drop),
/// <c>-TAG</c> (suffix TAG may not follow the stem directly, e.g. <c>-CAUS</c> for kel).</param>
/// <param name="Cyrillic">Cyrillic form when irregular (ь, ц, э, ё/йо …); null = derived by rules.</param>
/// <param name="Source">Provenance code (uzmorph, corpus, manual …).</param>
public sealed record LexiconEntry(string Lemma, string Class, IReadOnlySet<string> Flags, string? Cyrillic, string Source)
{
    /// <summary>True if <paramref name="flag"/> is set.</summary>
    public bool Has(string flag) => Flags.Contains(flag);

    /// <summary>Tags blocked directly after the stem (flags written as -TAG).</summary>
    public IEnumerable<string> BlockedTags => Flags.Where(f => f.StartsWith('-')).Select(f => f[1..]);

    /// <summary>
    /// Reads a lexicon TSV file: <c>lemma	class	flags	cyr	source</c>. Several classes may be
    /// given as <c>N,V</c>; each yields its own entry. Lines starting with '#' are comments.
    /// </summary>
    public static IEnumerable<LexiconEntry> ReadTsv(TextReader reader, string defaultSource = "")
    {
        int lineNo = 0;
        while (reader.ReadLine() is { } line)
        {
            lineNo++;
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            string[] c = line.Split('\t');
            string lemma = WordNormalizer.Normalize(c[0].Trim());
            if (lemma.Length == 0)
            {
                continue;
            }

            string classes = c.Length > 1 && c[1].Trim().Length > 0 ? c[1].Trim() : "N";
            var flags = new HashSet<string>(
                (c.Length > 2 ? c[2] : string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
                StringComparer.Ordinal);
            string? cyr = c.Length > 3 && c[3].Trim().Length > 0 ? c[3].Trim().Normalize(NormalizationForm.FormC) : null;
            string source = c.Length > 4 && c[4].Trim().Length > 0 ? c[4].Trim() : defaultSource;
            foreach (string cls in classes.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                yield return new LexiconEntry(lemma, cls, flags, cyr, source);
            }
        }
    }
}
