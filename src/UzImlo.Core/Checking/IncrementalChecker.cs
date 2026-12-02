using UzImlo.Core.Text;

namespace UzImlo.Core.Checking;

/// <summary>Result of an incremental check.</summary>
/// <param name="Issues">All issues of the document, in order.</param>
/// <param name="Document">Script statistics of the document.</param>
/// <param name="ParagraphsChecked">Paragraphs checked in this run.</param>
/// <param name="ParagraphsReused">Paragraphs whose issues were reused unchanged.</param>
public sealed record IncrementalResult(IReadOnlyList<Issue> Issues, DocumentScripts Document, int ParagraphsChecked, int ParagraphsReused);

/// <summary>
/// Checks a document paragraph by paragraph and reuses the issues of every paragraph whose text did
/// not change since the previous run (F-02, Q-08): typing in a 100-page document re-checks one
/// paragraph. Results are identical to <see cref="SpellChecker.Check(string, int, int, CheckerOptions?, DocumentScripts?)"/>
/// over the whole text, because no token spans a line break. The cache is dropped when the
/// document's Latin orthography, the options or the personal dictionary change, or on
/// <see cref="Invalidate"/> (after "ignore"). Calls are serialised; any thread may call.
/// </summary>
public sealed class IncrementalChecker
{
    private readonly SpellChecker _checker;
    private readonly object _gate = new();
    private Dictionary<string, Issue[]> _cache = new(StringComparer.Ordinal);
    private (Script Latin, CheckerOptions? Options, int Generation) _key;
    private int _generation;

    /// <summary>Creates an incremental checker over <paramref name="checker"/>.</summary>
    public IncrementalChecker(SpellChecker checker)
    {
        _checker = checker;
        checker.UserDictionary.Changed += (_, _) => Invalidate();
    }

    /// <summary>The underlying checker.</summary>
    public SpellChecker Checker => _checker;

    /// <summary>Forgets cached results (call after the ignore list or the data changed).</summary>
    public void Invalidate() => Interlocked.Increment(ref _generation);

    /// <summary>Checks <paramref name="text"/>, reusing unchanged paragraphs.</summary>
    public IncrementalResult Check(string text, CheckerOptions? options = null, CancellationToken cancellationToken = default)
    {
        options ??= CheckerOptions.Default;
        lock (_gate)
        {
            var doc = ScriptDetector.DetectDocument(text);
            Script latin = options.LatinOrthography ?? doc.Latin;
            var key = (latin, options, Volatile.Read(ref _generation));
            if (key != _key)
            {
                _cache = new Dictionary<string, Issue[]>(StringComparer.Ordinal);
                _key = key;
            }

            var next = new Dictionary<string, Issue[]>(_cache.Count + 16, StringComparer.Ordinal);
            var issues = new List<Issue>();
            int checkedCount = 0, reused = 0, start = 0;
            while (true)
            {
                int nl = text.IndexOf('\n', start);
                int end = nl < 0 ? text.Length : nl;
                if (end > start)
                {
                    string paragraph = text.Substring(start, end - start);
                    if (!next.TryGetValue(paragraph, out var relative))
                    {
                        if (_cache.TryGetValue(paragraph, out relative))
                        {
                            reused++;
                        }
                        else
                        {
                            relative = [.. _checker.Check(paragraph, 0, paragraph.Length, options, doc)];
                            checkedCount++;
                            if ((checkedCount & 63) == 0)
                            {
                                cancellationToken.ThrowIfCancellationRequested();
                            }
                        }

                        next[paragraph] = relative;
                    }
                    else
                    {
                        reused++;
                    }

                    foreach (var issue in relative)
                    {
                        issues.Add(issue with { Start = issue.Start + start });
                    }
                }

                if (nl < 0)
                {
                    break;
                }

                start = nl + 1;
            }

            cancellationToken.ThrowIfCancellationRequested();
            _cache = next;
            return new IncrementalResult(issues, doc, checkedCount, reused);
        }
    }
}
