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
          uzimlo-cli translit --to lat26|lat95 [FILE|-]
                                            convert Latin text between the 1995 and 2026 alphabets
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
        if (opts.To is not (Script.Latin26 or Script.Latin95))
        {
            stderr.WriteLine("uzimlo-cli: translit needs --to lat26 or --to lat95 (Cyrillic conversion arrives in M3).");
            return 2;
        }

        string text = ReadInput(opts, stdin);
        var sb = new StringBuilder(text.Length);
        int pos = 0;
        foreach (var t in Tokenizer.Tokenize(text))
        {
            sb.Append(text, pos, t.Start - pos);
            string w = text.Substring(t.Start, t.Length);
            if (t.Kind is TokenKind.Word or TokenKind.NumberWithSuffix or TokenKind.Abbreviation or TokenKind.Initial)
            {
                string canonical = WordNormalizer.Normalize(w);
                w = opts.To == Script.Latin26 ? LatinOrthography.ToLat26(canonical) : LatinOrthography.ToLat95(canonical);
            }

            sb.Append(w);
            pos = t.End;
        }

        sb.Append(text, pos, text.Length - pos);
        stdout.Write(sb.ToString());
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
