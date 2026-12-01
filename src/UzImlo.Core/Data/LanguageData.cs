using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using UzImlo.Core.Automata;
using UzImlo.Core.Morphology;
using UzImlo.Core.Text;

namespace UzImlo.Core.Data;

/// <summary>
/// The compiled linguistic data for all scripts: one acceptor automaton per script.
/// Immutable after construction and safe to share between threads.
/// </summary>
public sealed class LanguageData
{
    /// <summary>Bumped whenever the compiler's output format or semantics change.</summary>
    public const string CompilerVersion = "4";

    private readonly Dfa?[] _acceptors = new Dfa?[4];

    /// <summary>Creates language data from per-script automata (missing scripts are allowed).</summary>
    public LanguageData(IReadOnlyDictionary<Script, Dfa> acceptors, string description)
    {
        foreach (var (script, dfa) in acceptors)
        {
            _acceptors[(int)script] = dfa;
        }

        Description = description;
    }

    /// <summary>Human-readable description (source and size of the data).</summary>
    public string Description { get; }

    /// <summary>The acceptor of a script, or null if that script has no data.</summary>
    public Dfa? Acceptor(Script script) => _acceptors[(int)script];

    /// <summary>True if the automaton of <paramref name="script"/> accepts the canonical word.</summary>
    public bool Accepts(Script script, ReadOnlySpan<char> canonicalWord) =>
        _acceptors[(int)script]?.Accepts(canonicalWord) ?? false;

    /// <summary>
    /// Loads the language data from <paramref name="dataDir"/>: precompiled automata in
    /// <c>compiled/</c> when they match the sources, otherwise compiles the grammar and lexicon and
    /// caches the result in <paramref name="cacheDir"/> (default: a per-user temp directory).
    /// Falls back to the walking-skeleton word lists when no lexicon exists.
    /// </summary>
    public static LanguageData Load(string dataDir, string? cacheDir = null, Action<string>? log = null)
    {
        var sources = DataSources.Find(dataDir);
        if (sources is null)
        {
            // Shipped application: compiled automata only, no sources to check them against.
            if (TryLoadCompiled(Path.Combine(dataDir, "compiled"), null, out var shipped))
            {
                return shipped!;
            }

            return LoadMini(dataDir);
        }

        string hash = sources.Hash();
        foreach (string dir in new[] { Path.Combine(dataDir, "compiled"), cacheDir ?? DefaultCacheDirectory() })
        {
            if (TryLoadCompiled(dir, hash, out var loaded))
            {
                log?.Invoke($"loaded compiled automata from {dir}");
                return loaded!;
            }
        }

        var data = Compile(sources, hash, log);
        string target = cacheDir ?? DefaultCacheDirectory();
        try
        {
            data.Save(target);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log?.Invoke($"could not write the cache to {target}: {ex.Message}");
        }

        return data;
    }

    /// <summary>Compiles the sources (grammar + lexicon files) into automata for all scripts.</summary>
    public static LanguageData Compile(DataSources sources, string? hash = null, Action<string>? log = null)
    {
        hash ??= sources.Hash();
        var grammar = sources.ReadGrammar();
        var entries = sources.ReadEntries();
        var compiler = new MorphCompiler(grammar);
        var acceptors = new Dictionary<Script, Dfa>();
        var sw = Stopwatch.StartNew();
        foreach (var script in ScriptExtensions.All)
        {
            var dfa = compiler.Compile(entries, script, out var stats);
            acceptors[script] = WithHash(dfa, hash);
            log?.Invoke($"{script.Id()}: {stats.Entries} stems → NFA {stats.NfaStates} → DFA {stats.DfaStates} → minimal {stats.MinimalStates} states, {stats.Transitions} transitions ({stats.Elapsed.TotalSeconds:F1} s)");
        }

        return new LanguageData(acceptors, $"lexicon {entries.Count} entries, sources {hash[..12]}, compiled in {sw.Elapsed.TotalSeconds:F1} s");
    }

    /// <summary>Writes the automata as <c>uzimlo-&lt;script&gt;.dfa</c> into <paramref name="directory"/>.</summary>
    public void Save(string directory)
    {
        Directory.CreateDirectory(directory);
        foreach (var script in ScriptExtensions.All)
        {
            if (Acceptor(script) is not { } dfa)
            {
                continue;
            }

            string path = Path.Combine(directory, $"uzimlo-{script.Id()}.dfa");
            string tmp = path + ".tmp";
            using (var fs = File.Create(tmp))
            {
                dfa.Save(fs);
            }

            File.Move(tmp, path, overwrite: true);
        }
    }

    /// <summary>Builds data from plain word lists (one canonical word per line); `lat26` is derived (ADR 0003).</summary>
    public static LanguageData FromWordLists(IEnumerable<string> cyrillic, IEnumerable<string> latin95, string description)
    {
        var lat95 = latin95.Select(w => WordNormalizer.Normalize(w.Trim())).Where(w => w.Length > 0).ToList();
        var acceptors = new Dictionary<Script, Dfa>
        {
            [Script.Cyrillic] = Build(cyrillic.Select(w => WordNormalizer.Normalize(w.Trim())).Where(w => w.Length > 0), "cyr"),
            [Script.Latin95] = Build(lat95, "lat95"),
            [Script.Latin26] = Build(lat95.Select(LatinOrthography.ToLat26), "lat26"),
        };
        return new LanguageData(acceptors, description);
    }

    /// <summary>Loads the word lists in <c>{dataDir}/lexicon/mini/</c> (walking-skeleton data).</summary>
    public static LanguageData LoadMini(string dataDir)
    {
        string dir = Path.Combine(dataDir, "lexicon", "mini");
        return FromWordLists(
            ReadWordList(Path.Combine(dir, "cyr.txt")),
            ReadWordList(Path.Combine(dir, "lat95.txt")),
            $"mini word lists ({dir})");
    }

    /// <summary>
    /// Locates the <c>data</c> directory next to the executable or in a parent directory. A directory
    /// with compiled automata or with the grammar sources wins over one that only has the
    /// walking-skeleton word lists (as copied next to test binaries).
    /// </summary>
    public static string? FindDataDirectory(string? startDirectory = null)
    {
        string? dir = startDirectory ?? AppContext.BaseDirectory;
        string? fallback = null;
        for (int depth = 0; dir is not null && depth < 8; depth++)
        {
            string candidate = Path.Combine(dir, "data");
            if (Directory.Exists(Path.Combine(candidate, "lexicon")) || Directory.Exists(Path.Combine(candidate, "compiled")))
            {
                bool complete = File.Exists(Path.Combine(candidate, "morphology", "uzbek.morph"))
                    || File.Exists(Path.Combine(candidate, "compiled", "uzimlo-lat95.dfa"));
                if (complete)
                {
                    return candidate;
                }

                fallback ??= candidate;
            }

            dir = Path.GetDirectoryName(dir);
        }

        return fallback;
    }

    /// <summary>Reads a UTF-8 word list: one word per line, '#' starts a comment.</summary>
    public static IEnumerable<string> ReadWordList(string path) =>
        File.ReadLines(path)
            .Select(l => l.Split('#', 2)[0].Trim())
            .Where(l => l.Length > 0);

    /// <summary>Per-user cache directory for compiled automata.</summary>
    public static string DefaultCacheDirectory() =>
        Path.Combine(Path.GetTempPath(), "uzimlo-cache-" + Environment.UserName);

    private static bool TryLoadCompiled(string dir, string? hash, out LanguageData? data)
    {
        data = null;
        var acceptors = new Dictionary<Script, Dfa>();
        foreach (var script in ScriptExtensions.All)
        {
            string path = Path.Combine(dir, $"uzimlo-{script.Id()}.dfa");
            if (!File.Exists(path))
            {
                return false;
            }

            try
            {
                using var fs = File.OpenRead(path);
                var dfa = Dfa.Load(fs);
                if (hash is not null && !dfa.Metadata.Contains($"\"sources\":\"{hash}\"", StringComparison.Ordinal))
                {
                    return false;
                }

                acceptors[script] = dfa;
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                return false;
            }
        }

        data = new LanguageData(acceptors, $"compiled automata ({dir}{(hash is null ? string.Empty : ", sources " + hash[..12])})");
        return true;
    }

    private static Dfa WithHash(Dfa dfa, string hash)
    {
        // Record the source hash in the metadata (the DFA arrays are shared).
        return dfa.WithMetadata(dfa.Metadata.TrimEnd('}') + $",\"sources\":\"{hash}\"}}");
    }

    private static Dfa Build(IEnumerable<string> words, string script)
    {
        var builder = new DfaBuilder();
        int count = 0;
        foreach (string w in words.Distinct(StringComparer.Ordinal))
        {
            builder.AddWord(w);
            count++;
        }

        return builder.ToMinimalDfa($"{{\"script\":\"{script}\",\"words\":{count}}}");
    }
}

/// <summary>The source files from which the automata are compiled.</summary>
/// <param name="Grammar">Path of the grammar (<c>morphology/uzbek.morph</c>).</param>
/// <param name="LexiconFiles">Lexicon TSV files (<c>lexicon/*.tsv</c>).</param>
public sealed record DataSources(string Grammar, IReadOnlyList<string> LexiconFiles)
{
    /// <summary>Finds the sources under <paramref name="dataDir"/>, or null if there is no lexicon yet.</summary>
    public static DataSources? Find(string dataDir)
    {
        string grammar = Path.Combine(dataDir, "morphology", "uzbek.morph");
        string lexDir = Path.Combine(dataDir, "lexicon");
        if (!File.Exists(grammar) || !Directory.Exists(lexDir))
        {
            return null;
        }

        var files = Directory.GetFiles(lexDir, "*.tsv").Order(StringComparer.Ordinal).ToList();
        return files.Count == 0 ? null : new DataSources(grammar, files);
    }

    /// <summary>SHA-256 over the compiler version, grammar, lexicon files and orthography tables.</summary>
    public string Hash()
    {
        using var sha = SHA256.Create();
        void Add(string s)
        {
            byte[] b = Encoding.UTF8.GetBytes(s);
            sha.TransformBlock(b, 0, b.Length, null, 0);
        }

        Add(LanguageData.CompilerVersion);
        foreach (string f in LexiconFiles.Prepend(Grammar))
        {
            Add(Path.GetFileName(f));
            Add(File.ReadAllText(f, Encoding.UTF8));
        }

        foreach (string name in Orthography.OrthographyData.EmbeddedNames().Order(StringComparer.Ordinal))
        {
            Add(name);
        }

        var asm = typeof(LanguageData).Assembly;
        foreach (string res in asm.GetManifestResourceNames().Order(StringComparer.Ordinal))
        {
            using var s = asm.GetManifestResourceStream(res)!;
            using var r = new StreamReader(s, Encoding.UTF8);
            Add(r.ReadToEnd());
        }

        sha.TransformFinalBlock([], 0, 0);
        return Convert.ToHexStringLower(sha.Hash!);
    }

    /// <summary>Parses the grammar.</summary>
    public MorphGrammar ReadGrammar()
    {
        using var r = new StreamReader(Grammar, Encoding.UTF8);
        return MorphGrammar.Parse(r, Path.GetFileName(Grammar));
    }

    /// <summary>Reads all lexicon entries.</summary>
    public List<LexiconEntry> ReadEntries()
    {
        var all = new List<LexiconEntry>();
        foreach (string f in LexiconFiles)
        {
            using var r = new StreamReader(f, Encoding.UTF8);
            all.AddRange(LexiconEntry.ReadTsv(r, Path.GetFileNameWithoutExtension(f)));
        }

        return all;
    }
}
