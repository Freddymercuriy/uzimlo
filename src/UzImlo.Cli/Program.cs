using System.Diagnostics;
using System.Text;
using UzImlo.Core;
using UzImlo.Core.Checking;
using UzImlo.Core.Data;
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
          uzimlo-cli translit --to cyr|lat95|lat26 [FILE|-]
                                            convert text to Cyrillic, Latin 1995 or Latin 2026
          uzimlo-cli eval-translit PAIRS.tsv [--show N] [--dump OUT.tsv]
                                            accuracy on Cyrillic/Latin word pairs (golden set)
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

        return LanguageData.LoadMini(dir);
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
        stdout.Write(new UzImlo.Core.Orthography.Transliterator().Convert(text, opts.To));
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
        var pairs = new List<(string Cyr, string Lat, int Count)>();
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
        public Script Script { get; init; }
        public Script To { get; init; }
        public bool Strict { get; init; }
        public string Format { get; init; } = "text";
        public int Show { get; init; } = 20;
        public string? Dump { get; init; }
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

                        if (o.File is not null)
                        {
                            return o with { Error = "only one input file is supported" };
                        }

                        o = o with { File = a };
                        break;
                }
            }

            return o;
        }
    }
}
