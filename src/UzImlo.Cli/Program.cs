using System.Diagnostics;
using System.Text;
using UzImlo.Core;
using UzImlo.Core.Checking;
using UzImlo.Core.Data;
using UzImlo.Core.Morphology;
using UzImlo.Core.Orthography;
using UzImlo.Core.Text;

namespace UzImlo.Cli;

/// <summary>Entry point of the <c>uzimlo-cli</c> command-line tool (F-23).</summary>
public static class Program
{
    private const string Usage = """
        uzimlo-cli — Uzbek spelling checker (Cyrillic, Latin 1995, Latin 2026)

        Usage:
          uzimlo-cli check [options] [FILE|-]   report misspelled words (exit 1 if any)
              --script cyr|lat95|lat26      force the Latin orthography of the text
              --strict                      also report non-canonical apostrophes
              --format text|tsv             output format (default: text)
          uzimlo-cli suggest [--script cyr|lat95|lat26] WORD...
                                            correction suggestions (best first)
          uzimlo-cli translit --to cyr|lat95|lat26 [FILE|-] [--no-lexicon]
                                            convert text to Cyrillic, Latin 1995 or Latin 2026
          uzimlo-cli eval-translit PAIRS.tsv [--show N] [--dump OUT.tsv] [--no-lexicon]
                                            accuracy on Cyrillic/Latin word pairs (golden set)
          uzimlo-cli build-data [--out DIR] compile grammar + lexicon into data/compiled (or DIR)
          uzimlo-cli eval-clean FILE... [--out DIR]
                                            false-alarm rate on clean text (script from FILE name:
                                            *.cyr.txt, *.lat95.txt, *.lat26.txt); flagged words → DIR
          uzimlo-cli eval-errors FILE.tsv... [--out DIR]
                                            detection of injected/real errors (tools/eval/*.py
                                            format: id, line, start, length, corrupted, original, type)
          uzimlo-cli unknown --script cyr|lat95|lat26 < WORDS
                                            print the words (one per line, optional TAB count) the
                                            lexicon does not accept (data pipeline)
          uzimlo-cli analyze WORD...        Izoh: lemma, part of speech and suffixes of each word
          uzimlo-cli bench FILE...          checking speed (words/s), load time and memory
          uzimlo-cli stats                  sizes of the loaded data
          uzimlo-cli --version

        Exit codes: 0 no issues, 1 issues found, 2 usage or I/O error.
        """;

    /// <summary>Runs the tool.</summary>
    public static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        try
        {
            return Run(args, Console.In, Console.Out, Console.Error);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Console.Error.WriteLine($"uzimlo-cli: {ex.Message}");
            return 2;
        }
    }

    /// <summary>Runs the tool with explicit streams (used by tests).</summary>
    public static int Run(string[] args, TextReader stdin, TextWriter stdout, TextWriter stderr)
    {
        if (args.Length == 0 || args[0] is "-h" or "--help" or "help")
        {
            stdout.WriteLine(Usage);
            return args.Length == 0 ? 2 : 0;
        }

        if (args[0] is "--version" or "version")
        {
            stdout.WriteLine($"uzimlo-cli {typeof(Program).Assembly.GetName().Version?.ToString(3)}");
            return 0;
        }

        var opts = Options.Parse(args.Skip(1));
        if (opts.Error is not null)
        {
            stderr.WriteLine($"uzimlo-cli: {opts.Error}");
            return 2;
        }

        return args[0] switch
        {
            "check" => Check(opts, stdin, stdout, stderr),
            "translit" => Translit(opts, stdin, stdout, stderr),
            "stats" => Stats(stdout, stderr),
            "eval-translit" => EvalTranslit(opts, stdout, stderr),
            "build-data" => BuildData(opts, stdout, stderr),
            "eval-clean" => EvalClean(opts, stdout, stderr),
            "unknown" => Unknown(opts, stdin, stdout, stderr),
            "eval-errors" => EvalErrors(opts, stdout, stderr),
            "suggest" => Suggest(opts, stdout, stderr),
            "bench" => Bench(opts, stdout, stderr),
            "analyze" => Analyze(opts, stdout, stderr),
            _ => UnknownCommand(args[0], stderr),
        };
    }

    private static int UnknownCommand(string command, TextWriter stderr)
    {
        stderr.WriteLine($"uzimlo-cli: unknown command '{command}'. Run 'uzimlo-cli --help'.");
        return 2;
    }

    private static LanguageData? LoadData(TextWriter stderr)
    {
        string? dir = LanguageData.FindDataDirectory();
        if (dir is null)
        {
            stderr.WriteLine("uzimlo-cli: data directory not found next to the executable.");
            return null;
        }

        return LanguageData.Load(dir, log: m => stderr.WriteLine($"uzimlo-cli: {m}"));
    }

    private static int BuildData(Options opts, TextWriter stdout, TextWriter stderr)
    {
        string? dir = LanguageData.FindDataDirectory();
        var sources = dir is null ? null : DataSources.Find(dir);
        if (dir is null || sources is null)
        {
            stderr.WriteLine("uzimlo-cli: no grammar/lexicon found under data/.");
            return 2;
        }

        string output = opts.Out ?? Path.Combine(dir, "compiled");
        var data = LanguageData.Compile(sources, log: m => stdout.WriteLine(m));
        data.Save(output);
        stdout.WriteLine($"build-data: {data.Description} → {output}");
        return 0;
    }

    private static string ReadInput(Options opts, TextReader stdin)
    {
        if (opts.File is null or "-")
        {
            return stdin.ReadToEnd();
        }

        return File.ReadAllText(opts.File, Encoding.UTF8);
    }

    private static int Check(Options opts, TextReader stdin, TextWriter stdout, TextWriter stderr)
    {
        var data = LoadData(stderr);
        if (data is null)
        {
            return 2;
        }

        string text = ReadInput(opts, stdin);
        var checker = new SpellChecker(data);
        var options = new CheckerOptions
        {
            StrictTypography = opts.Strict,
            LatinOrthography = opts.Script is Script.Latin95 or Script.Latin26 ? opts.Script : null,
        };
        var issues = checker.Check(text, options);
        var lineStarts = LineStarts(text);
        foreach (var issue in issues)
        {
            int line = UpperBound(lineStarts, issue.Start);
            int col = issue.Start - lineStarts[line - 1] + 1;
            if (opts.Format == "tsv")
            {
                stdout.WriteLine($"{line}\t{col}\t{issue.Kind}\t{issue.Script.Id()}\t{issue.Word}\t{issue.Fix}");
            }
            else
            {
                string fix = issue.Fix is null ? string.Empty : $" → {issue.Fix}";
                stdout.WriteLine($"{line}:{col}: {KindLabel(issue.Kind)} [{issue.Script.Id()}] {issue.Word}{fix}");
            }
        }

        return issues.Count == 0 ? 0 : 1;
    }

    private static int Translit(Options opts, TextReader stdin, TextWriter stdout, TextWriter stderr)
    {
        if (opts.To == Script.Unknown)
        {
            stderr.WriteLine("uzimlo-cli: translit needs --to cyr|lat95|lat26.");
            return 2;
        }

        string text = ReadInput(opts, stdin);
        var t = new UzImlo.Core.Orthography.Transliterator();
        if (opts.To == Script.Cyrillic && !opts.NoLexicon && LoadData(stderr) is { } data)
        {
            t.UseLexicon(data.Acceptor(Script.Cyrillic), LoadFrequencies()); // ц, ь, э from the lexicon
        }

        stdout.Write(t.Convert(text, opts.To));
        return 0;
    }

    private static int EvalTranslit(Options opts, TextWriter stdout, TextWriter stderr)
    {
        if (opts.File is null)
        {
            stderr.WriteLine("uzimlo-cli: eval-translit needs a pairs file (cyr<TAB>lat<TAB>count).");
            return 2;
        }

        var t = new UzImlo.Core.Orthography.Transliterator();
        if (!opts.NoLexicon && LoadData(stderr) is { } lexicon)
        {
            t.UseLexicon(lexicon.Acceptor(Script.Cyrillic), LoadFrequencies());
            stderr.WriteLine("uzimlo-cli: Latin → Cyrillic uses the lexicon (--no-lexicon: rules only)");
        }

        var pairs = new List<(string Cyr, string Lat, int Count)>();
        var lexiconRows = new List<(string Cyr, string Lat, int Count)>();
        int sourceErrors = 0;
        foreach (string line in File.ReadLines(opts.File, Encoding.UTF8))
        {
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            string[] c = line.Split('\t');
            if (c.Length < 2)
            {
                continue;
            }

            // Golden files mark defects of the source text (Latin p for Cyrillic р …): not scored.
            if (c.Length > 3 && c[3] == "source-error")
            {
                sourceErrors++;
                continue;
            }

            if (c.Length > 3 && c[3] == "lexicon")
            {
                lexiconRows.Add((c[0], WordNormalizer.Normalize(c[1]), 1));
            }

            int count = c.Length > 2 && int.TryParse(c[2], System.Globalization.CultureInfo.InvariantCulture, out int n) ? n : 1;
            pairs.Add((c[0], WordNormalizer.Normalize(c[1]), count));
        }

        if (opts.Dump is not null)
        {
            using var w = new StreamWriter(opts.Dump, false, new UTF8Encoding(false));
            w.WriteLine("# cyr\tlat\tcount\tcyr→lat95\tlat95→cyr");
            foreach (var (cyr, lat, count) in pairs)
            {
                w.WriteLine($"{cyr}\t{lat}\t{count}\t{t.ConvertWord(cyr, Script.Cyrillic, Script.Latin95)}\t{t.ConvertWord(lat, Script.Latin95, Script.Cyrillic)}");
            }
        }

        if (sourceErrors > 0)
        {
            stdout.WriteLine($"skipped {sourceErrors} pairs marked source-error");
        }

        if (lexiconRows.Count > 0)
        {
            int fixedByLexicon = lexiconRows.Count(r => t.ConvertWord(r.Lat, Script.Latin95, Script.Cyrillic) == r.Cyr);
            stdout.WriteLine($"pairs marked 'lexicon' (rules alone cannot spell them): {fixedByLexicon}/{lexiconRows.Count} correct lat95 → cyr");
        }

        foreach (var (name, from, to) in new[] { ("cyr → lat95", Script.Cyrillic, Script.Latin95), ("lat95 → cyr", Script.Latin95, Script.Cyrillic) })
        {
            long tokens = 0, tokensOk = 0;
            int types = 0, typesOk = 0;
            var errors = new List<(string Source, string Expected, string Actual, int Count)>();
            foreach (var (cyr, lat, count) in pairs)
            {
                string source = from == Script.Cyrillic ? cyr : lat;
                string expected = to == Script.Cyrillic ? cyr : lat;
                string actual = t.ConvertWord(source, from, to);
                bool ok = actual == expected;
                types++;
                tokens += count;
                if (ok)
                {
                    typesOk++;
                    tokensOk += count;
                }
                else
                {
                    errors.Add((source, expected, actual, count));
                }
            }

            stdout.WriteLine(string.Create(System.Globalization.CultureInfo.InvariantCulture,
                $"{name}: tokens {tokensOk}/{tokens} = {100.0 * tokensOk / Math.Max(1, tokens):F2} %  types {typesOk}/{types} = {100.0 * typesOk / Math.Max(1, types):F2} %"));
            foreach (var e in errors.OrderByDescending(e => e.Count).Take(opts.Show))
            {
                stdout.WriteLine($"  {e.Count,6}  {e.Source}  expected {e.Expected}  got {e.Actual}");
            }
        }

        return 0;
    }

    private static int EvalClean(Options opts, TextWriter stdout, TextWriter stderr)
    {
        var data = LoadData(stderr);
        if (data is null || opts.Files.Count == 0)
        {
            stderr.WriteLine("uzimlo-cli: eval-clean needs data and at least one file.");
            return 2;
        }

        var checker = new SpellChecker(data, null, LoadFrequencies());
        foreach (string file in opts.Files)
        {
            string name = Path.GetFileName(file);
            Script? latin = name.Contains(".lat26.", StringComparison.Ordinal) ? Script.Latin26
                : name.Contains(".lat95.", StringComparison.Ordinal) ? Script.Latin95 : null;
            string text = File.ReadAllText(file, Encoding.UTF8);
            int words = Tokenizer.Tokenize(text).Count(t => t.Kind == TokenKind.Word);
            var issues = checker.Check(text, new CheckerOptions { LatinOrthography = latin });
            var spelling = issues.Where(i => i.Kind == IssueKind.Spelling).ToList();
            var byKind = issues.GroupBy(i => i.Kind).ToDictionary(g => g.Key, g => g.Count());
            double rate = 100.0 * spelling.Count / Math.Max(1, words);
            stdout.WriteLine(string.Create(System.Globalization.CultureInfo.InvariantCulture,
                $"{name}: words {words}, flagged (spelling) {spelling.Count} = {rate:F2} %, other issues {string.Join(" ", byKind.Where(k => k.Key != IssueKind.Spelling).Select(k => $"{k.Key}={k.Value}"))}"));
            if (opts.Out is not null)
            {
                Directory.CreateDirectory(opts.Out);
                var types = spelling.GroupBy(i => i.Word, StringComparer.Ordinal).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal);
                File.WriteAllLines(Path.Combine(opts.Out, Path.GetFileNameWithoutExtension(file) + ".flagged.tsv"),
                    types.Select(g => $"{g.Key}\t{g.Count()}"), new UTF8Encoding(false));
            }
        }

        return 0;
    }

    private static UzImlo.Core.Suggestions.FrequencyTable? LoadFrequencies()
    {
        string? dir = LanguageData.FindDataDirectory();
        return dir is null ? null : UzImlo.Core.Suggestions.FrequencyTable.Load(Path.Combine(dir, "frequency"));
    }

    private static UzImlo.Core.Suggestions.Suggester NewSuggester(LanguageData data)
    {
        string? dir = LanguageData.FindDataDirectory();
        var freq = dir is null ? null : UzImlo.Core.Suggestions.FrequencyTable.Load(Path.Combine(dir, "frequency"));
        return new UzImlo.Core.Suggestions.Suggester(data, freq);
    }

    private static int Analyze(Options opts, TextWriter stdout, TextWriter stderr)
    {
        string? dir = LanguageData.FindDataDirectory();
        var sources = dir is null ? null : DataSources.Find(dir);
        if (sources is null || opts.Files.Count == 0)
        {
            stderr.WriteLine("uzimlo-cli: analyze needs the lexicon sources (data/) and at least one word.");
            return 2;
        }

        var sw = Stopwatch.StartNew();
        var analyzer = new MorphAnalyzer(sources.ReadGrammar(), sources.ReadEntries());
        var explainer = new WordExplainer(analyzer, new UzImlo.Core.Orthography.Transliterator(), GlossTable.Load(Path.Combine(dir!, "izoh", "glosses-en.tsv")));
        stderr.WriteLine($"uzimlo-cli: analyser ready ({analyzer.SurfaceCount} stem surfaces, {sw.ElapsedMilliseconds} ms)");
        foreach (string word in opts.Files)
        {
            var e = explainer.Explain(word, opts.Script);
            stdout.WriteLine($"{word} [{e.Script.Id()}]" + (e.Readings.Count == 0 ? ": not in the lexicon" : string.Empty));
            foreach (var r in e.Readings)
            {
                stdout.WriteLine($"  {r.Segmented}  — {r.Lemma} ({r.ClassUzbek})" + (r.Gloss is null ? string.Empty : $" “{r.Gloss}”"));
                foreach (var s in r.Suffixes)
                {
                    stdout.WriteLine($"      -{s.Text} {s.Tag}: {s.Uzbek}");
                }
            }
        }

        return 0;
    }

    private static int Bench(Options opts, TextWriter stdout, TextWriter stderr)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var load = Stopwatch.StartNew();
        var data = LoadData(stderr);
        var freq = LoadFrequencies();
        if (data is null || opts.Files.Count == 0)
        {
            stderr.WriteLine("uzimlo-cli: bench needs data and at least one text file.");
            return 2;
        }

        var checker = new SpellChecker(data, null, freq);
        load.Stop();
        string text = string.Join("\n", opts.Files.Select(f => File.ReadAllText(f, Encoding.UTF8)));
        int words = Tokenizer.Tokenize(text).Count(t => t.Kind == TokenKind.Word);
        checker.Check(text); // warm-up (JIT)
        var sw = Stopwatch.StartNew();
        int rounds = 0, issues = 0;
        while (sw.Elapsed.TotalSeconds < 5 || rounds < 3)
        {
            issues = checker.Check(text).Count;
            rounds++;
        }

        sw.Stop();
        double wps = words * (double)rounds / sw.Elapsed.TotalSeconds;
        var suggester = NewSuggester(data);
        var flagged = checker.Check(text).Where(i => i.Kind == IssueKind.Spelling).Take(300).ToList();
        var ss = Stopwatch.StartNew();
        foreach (var i in flagged)
        {
            suggester.Suggest(i.Word, i.Script);
        }

        ss.Stop();
        // Typing (Q-08): one character changed in a ~100-page document (500 words per page), then the
        // incremental re-check the editor runs after each pause.
        var incremental = new IncrementalChecker(checker);
        string doc = text;
        incremental.Check(doc);
        var rnd = new Random(8);
        var edits = new List<double>();
        for (int k = 0; k < 40; k++)
        {
            int at = rnd.Next(doc.Length);
            doc = doc.Insert(at, "a");
            var es = Stopwatch.StartNew();
            incremental.Check(doc);
            edits.Add(es.Elapsed.TotalMilliseconds);
        }

        edits.Sort();
        using var proc = Process.GetCurrentProcess();
        stdout.WriteLine(string.Create(inv, $"load (data + frequencies): {load.Elapsed.TotalMilliseconds:F0} ms"));
        stdout.WriteLine(string.Create(inv, $"typing: {words} words ≈ {words / 500.0:F0} pages, re-check after a one-character edit: median {edits[edits.Count / 2]:F1} ms, max {edits[^1]:F1} ms"));
        stdout.WriteLine(string.Create(inv, $"check: {words} words × {rounds} rounds in {sw.Elapsed.TotalSeconds:F2} s = {wps:F0} words/s ({issues} issues per round)"));
        stdout.WriteLine(string.Create(inv, $"suggest: {flagged.Count} flagged words in {ss.Elapsed.TotalMilliseconds:F0} ms = {ss.Elapsed.TotalMilliseconds / Math.Max(1, flagged.Count):F1} ms each"));
        stdout.WriteLine(string.Create(inv, $"memory: working set {proc.WorkingSet64 / 1048576} MB, peak {proc.PeakWorkingSet64 / 1048576} MB, managed {GC.GetTotalMemory(false) / 1048576} MB"));
        return 0;
    }

    private static int Suggest(Options opts, TextWriter stdout, TextWriter stderr)
    {
        var data = LoadData(stderr);
        if (data is null || opts.Files.Count == 0)
        {
            stderr.WriteLine("uzimlo-cli: suggest needs at least one word.");
            return 2;
        }

        var suggester = NewSuggester(data);
        foreach (string word in opts.Files)
        {
            Script script = opts.Script != Script.Unknown ? opts.Script : ScriptDetector.DetectWord(word);
            var sw = Stopwatch.StartNew();
            var list = suggester.Suggest(word, script);
            stdout.WriteLine(string.Create(System.Globalization.CultureInfo.InvariantCulture,
                $"{word} [{script.Id()}] ({sw.Elapsed.TotalMilliseconds:F1} ms): {string.Join(", ", list.Select(s => $"{s.Word} {s.Cost:F1}"))}"));
        }

        return 0;
    }

    private static int EvalErrors(Options opts, TextWriter stdout, TextWriter stderr)
    {
        var data = LoadData(stderr);
        if (data is null || opts.Files.Count == 0)
        {
            stderr.WriteLine("uzimlo-cli: eval-errors needs data and at least one file.");
            return 2;
        }

        var checker = new SpellChecker(data, null, LoadFrequencies());
        var suggester = NewSuggester(data);
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        foreach (string file in opts.Files)
        {
            string name = Path.GetFileName(file);
            Script? latin = name.Contains(".lat26.", StringComparison.Ordinal) ? Script.Latin26
                : name.Contains(".lat95.", StringComparison.Ordinal) ? Script.Latin95 : null;
            int total = 0, detected = 0, top1 = 0, top5 = 0;
            var sw = Stopwatch.StartNew();
            var byType = new SortedDictionary<string, (int Total, int Detected)>(StringComparer.Ordinal);
            var missed = new List<string>();
            foreach (string row in File.ReadLines(file, Encoding.UTF8))
            {
                if (row.Length == 0 || row[0] == '#')
                {
                    continue;
                }

                string[] c = row.Split('\t');
                if (c.Length == 2)
                {
                    // misspelling TAB correction (eval/real/*.tsv): the word alone is the line.
                    c = ["0", c[0], "0", c[0].Length.ToString(inv), c[0], c[1], "real"];
                }

                string line = c[1];
                int start = int.Parse(c[2], inv), length = int.Parse(c[3], inv);
                var issues = checker.Check(line, new CheckerOptions { LatinOrthography = latin });
                bool hit = issues.Any(i => i.Kind != IssueKind.Apostrophe && i.Start < start + length && start < i.End);
                total++;
                detected += hit ? 1 : 0;
                if (hit)
                {
                    Script script = latin is { } l && ScriptDetector.Count(c[4]).Cyrillic == 0 ? l : ScriptDetector.DetectWord(c[4]);
                    var list = suggester.Suggest(c[4], script, 5);
                    string expected = WordNormalizer.Normalize(c[5]);
                    int rank = list.Select((x, k) => (x, k)).Where(p => WordNormalizer.Normalize(p.x.Word) == expected).Select(p => p.k + 1).FirstOrDefault();
                    top1 += rank == 1 ? 1 : 0;
                    top5 += rank is >= 1 and <= 5 ? 1 : 0;
                }
                string type = c.Length > 6 ? c[6] : "?";
                var t = byType.GetValueOrDefault(type);
                byType[type] = (t.Total + 1, t.Detected + (hit ? 1 : 0));
                if (!hit)
                {
                    missed.Add($"{c[4]}\t{c[5]}\t{type}");
                }
            }

            stdout.WriteLine(string.Create(inv, $"{name}: errors {total}, detected {detected} = {100.0 * detected / Math.Max(1, total):F2} %, correct fix top-1 {100.0 * top1 / Math.Max(1, detected):F2} % top-5 {100.0 * top5 / Math.Max(1, detected):F2} % of detected ({sw.Elapsed.TotalSeconds:F1} s)"));
            foreach (var (type, (t, d)) in byType.OrderByDescending(kv => kv.Value.Total).Take(12))
            {
                stdout.WriteLine(string.Create(inv, $"    {type,-16} {d,5}/{t,-5} {100.0 * d / Math.Max(1, t),6:F1} %"));
            }

            if (opts.Out is not null)
            {
                Directory.CreateDirectory(opts.Out);
                File.WriteAllLines(Path.Combine(opts.Out, Path.GetFileNameWithoutExtension(file) + ".missed.tsv"), missed, new UTF8Encoding(false));
            }
        }

        return 0;
    }

    private static int Unknown(Options opts, TextReader stdin, TextWriter stdout, TextWriter stderr)
    {
        var data = LoadData(stderr);
        if (data is null || opts.Script == Script.Unknown)
        {
            stderr.WriteLine("uzimlo-cli: unknown needs --script cyr|lat95|lat26.");
            return 2;
        }

        var checker = new SpellChecker(data);
        while (stdin.ReadLine() is { } line)
        {
            string word = line.Split('\t', 2)[0];
            if (word.Length > 0 && !checker.IsCorrect(word, opts.Script))
            {
                stdout.WriteLine(line);
            }
        }

        return 0;
    }

    private static int Stats(TextWriter stdout, TextWriter stderr)
    {
        var sw = Stopwatch.StartNew();
        var data = LoadData(stderr);
        if (data is null)
        {
            return 2;
        }

        stdout.WriteLine($"data: {data.Description} (loaded in {sw.ElapsedMilliseconds} ms)");
        foreach (var script in ScriptExtensions.All)
        {
            var dfa = data.Acceptor(script);
            if (dfa is null)
            {
                stdout.WriteLine($"{script.Id(),-6} no data");
                continue;
            }

            stdout.WriteLine($"{script.Id(),-6} states={dfa.StateCount} transitions={dfa.TransitionCount} words={dfa.CountWords()} bytes={dfa.SizeInBytes}");
        }

        return 0;
    }

    private static string KindLabel(IssueKind kind) => kind switch
    {
        IssueKind.Spelling => "imlo xatosi",
        IssueKind.Homoglyph => "aralash harflar",
        IssueKind.Apostrophe => "apostrof",
        IssueKind.OldAlphabet => "eski alifbo",
        _ => kind.ToString(),
    };

    private static List<int> LineStarts(string text)
    {
        var starts = new List<int> { 0 };
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '\n')
            {
                starts.Add(i + 1);
            }
        }

        return starts;
    }

    private static int UpperBound(List<int> starts, int offset)
    {
        int lo = 0, hi = starts.Count;
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            if (starts[mid] <= offset)
            {
                lo = mid + 1;
            }
            else
            {
                hi = mid;
            }
        }

        return lo;
    }

    private sealed record Options
    {
        public string? File { get; init; }
        public List<string> Files { get; init; } = [];
        public Script Script { get; init; }
        public Script To { get; init; }
        public bool Strict { get; init; }
        public bool NoLexicon { get; init; }
        public string Format { get; init; } = "text";
        public int Show { get; init; } = 20;
        public string? Dump { get; init; }
        public string? Out { get; init; }
        public string? Error { get; init; }

        public static Options Parse(IEnumerable<string> args)
        {
            var o = new Options();
            using var e = args.GetEnumerator();
            while (e.MoveNext())
            {
                string a = e.Current;
                switch (a)
                {
                    case "--strict":
                        o = o with { Strict = true };
                        break;
                    case "--no-lexicon":
                        o = o with { NoLexicon = true };
                        break;
                    case "--out":
                        if (!e.MoveNext())
                        {
                            return o with { Error = "--out needs a directory" };
                        }

                        o = o with { Out = e.Current };
                        break;
                    case "--dump":
                        if (!e.MoveNext())
                        {
                            return o with { Error = "--dump needs a file name" };
                        }

                        o = o with { Dump = e.Current };
                        break;
                    case "--show":
                        if (!e.MoveNext() || !int.TryParse(e.Current, System.Globalization.CultureInfo.InvariantCulture, out int show))
                        {
                            return o with { Error = "--show needs a number" };
                        }

                        o = o with { Show = show };
                        break;
                    case "--script" or "--to" or "--format":
                        if (!e.MoveNext())
                        {
                            return o with { Error = $"{a} needs a value" };
                        }

                        if (a == "--format")
                        {
                            if (e.Current is not ("text" or "tsv"))
                            {
                                return o with { Error = $"unknown format '{e.Current}'" };
                            }

                            o = o with { Format = e.Current };
                            break;
                        }

                        if (!ScriptExtensions.TryParse(e.Current, out var s))
                        {
                            return o with { Error = $"unknown script '{e.Current}'" };
                        }

                        o = a == "--to" ? o with { To = s } : o with { Script = s };
                        break;
                    default:
                        if (a.StartsWith("--", StringComparison.Ordinal))
                        {
                            return o with { Error = $"unknown option '{a}'" };
                        }

                        o.Files.Add(a);
                        o = o with { File = o.File ?? a };
                        break;
                }
            }

            return o;
        }
    }
}
