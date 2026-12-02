using System.Globalization;

namespace UzImlo.Core.Morphology;

/// <summary>Phonological context of the end of a segment (stem or suffix), as bit flags.</summary>
[Flags]
public enum PhonContext : ushort
{
    /// <summary>No flags.</summary>
    None = 0,

    /// <summary>Ends in a vowel (a e i o u oʻ).</summary>
    V = 1,

    /// <summary>Ends in a consonant.</summary>
    C = 2,

    /// <summary>Ends in k.</summary>
    K = 4,

    /// <summary>Ends in q.</summary>
    Q = 8,

    /// <summary>Ends in a.</summary>
    A = 16,

    /// <summary>Ends in i.</summary>
    I = 32,

    /// <summary>Ends in l.</summary>
    L = 64,

    /// <summary>Ends in z.</summary>
    Z = 128,

    /// <summary>One syllable ending in a voiced consonant (quv, kul, yon).</summary>
    VM = 256,

    /// <summary>Ends in iy (dohiy, vodiy: 3rd person possessive -si, rule 35.3).</summary>
    IY = 512,

    /// <summary>Matches anything.</summary>
    Any = 0x8000,
}

/// <summary>One alternative of a suffix: the context it needs and its text.</summary>
/// <param name="Context">Context the preceding segment must have (<see cref="PhonContext.Any"/> = always).</param>
/// <param name="Text">Suffix text in `lat95`, without markers.</param>
/// <param name="TriggersAlternation">'!' — the preceding segment uses its alternate form (k→g, vowel drop).</param>
/// <param name="TriggersVowelChange">'^' — the preceding segment changes its final a→o, i→u.</param>
public sealed record Allomorph(PhonContext Context, string Text, bool TriggersAlternation, bool TriggersVowelChange);

/// <summary>An edge of a continuation class: a suffix (with allomorphs) or an empty transition.</summary>
/// <param name="Tag">Grammatical tag (PL, P1SG …), empty for an empty edge.</param>
/// <param name="Allomorphs">Alternatives in priority order; empty for an empty edge.</param>
/// <param name="Target">Index of the target class.</param>
/// <param name="AlternatesKq">'~kq' — the suffix itself alternates k→g / q→gʻ before '!' suffixes.</param>
/// <param name="Only">'TAG@cyr' — the edge exists only in this script (<see cref="Script.Unknown"/> = all).</param>
public sealed record MorphEdge(string Tag, IReadOnlyList<Allomorph> Allomorphs, int Target, bool AlternatesKq, Script Only = Script.Unknown)
{
    /// <summary>True for an empty (ε) edge.</summary>
    public bool IsEmpty => Allomorphs.Count == 0;

    /// <summary>True if the edge exists in <paramref name="script"/>.</summary>
    public bool AppliesTo(Script script) => Only == Script.Unknown || Only == script;

    /// <summary>The first allomorph whose context matches <paramref name="ctx"/>, or null.</summary>
    public Allomorph? Select(PhonContext ctx)
    {
        foreach (var a in Allomorphs)
        {
            if (a.Context == PhonContext.Any || (a.Context & ctx) != 0)
            {
                return a;
            }
        }

        return null;
    }
}

/// <summary>A continuation class.</summary>
/// <param name="Name">Class name (N, V.Fin …).</param>
/// <param name="Final">True if a word may end in this class.</param>
public sealed record MorphClass(string Name, bool Final)
{
    /// <summary>Outgoing edges.</summary>
    public List<MorphEdge> Edges { get; } = [];
}

/// <summary>
/// The morphotactics of <c>data/morphology/*.morph</c> (see the header of that file for the syntax).
/// Immutable after parsing; validated to be acyclic.
/// </summary>
public sealed class MorphGrammar
{
    private readonly Dictionary<string, int> _index;

    private MorphGrammar(List<MorphClass> classes, Dictionary<string, int> index)
    {
        Classes = classes;
        _index = index;
        EpsilonClosures = classes.Select((_, i) => ComputeClosure(i)).ToArray();
    }

    /// <summary>All classes.</summary>
    public IReadOnlyList<MorphClass> Classes { get; }

    /// <summary>For each class, the classes reachable through empty edges (including itself).</summary>
    public IReadOnlyList<int[]> EpsilonClosures { get; }

    /// <summary>Index of a class by name.</summary>
    public int IndexOf(string name) =>
        _index.TryGetValue(name, out int i) ? i : throw new KeyNotFoundException($"Unknown morphology class '{name}'.");

    /// <summary>True if a class with this name exists.</summary>
    public bool Contains(string name) => _index.ContainsKey(name);

    /// <summary>True if any class in the empty-edge closure of <paramref name="cls"/> is final.</summary>
    public bool IsFinalClosure(int cls) => EpsilonClosures[cls].Any(c => Classes[c].Final);

    /// <summary>Parses a grammar file.</summary>
    public static MorphGrammar Parse(TextReader reader, string name = "grammar")
    {
        var classes = new List<MorphClass>();
        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        var pending = new List<(int Class, string Tag, string Allos, string Target, int Line)>();
        MorphClass? current = null;
        int currentIndex = -1;
        int lineNo = 0;
        while (reader.ReadLine() is { } raw)
        {
            lineNo++;
            string line = raw.Split('#', 2)[0].Trim();
            if (line.Length == 0)
            {
                continue;
            }

            if (line.StartsWith("class ", StringComparison.Ordinal))
            {
                string[] p = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (p.Length < 2 || p.Length > 3 || (p.Length == 3 && p[2] != "final"))
                {
                    throw Error(name, lineNo, "expected 'class NAME [final]'");
                }

                if (index.ContainsKey(p[1]))
                {
                    throw Error(name, lineNo, $"class '{p[1]}' defined twice");
                }

                current = new MorphClass(p[1], p.Length == 3);
                currentIndex = classes.Count;
                index[p[1]] = currentIndex;
                classes.Add(current);
                continue;
            }

            if (current is null)
            {
                throw Error(name, lineNo, "edge outside a class");
            }

            int gt = line.IndexOf('>', StringComparison.Ordinal);
            if (gt < 0)
            {
                throw Error(name, lineNo, "expected '> TARGET'");
            }

            string target = line[(gt + 1)..].Trim();
            string[] left = line[..gt].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (left.Length == 0)
            {
                pending.Add((currentIndex, string.Empty, string.Empty, target, lineNo));
            }
            else if (left.Length == 2)
            {
                pending.Add((currentIndex, left[0], left[1], target, lineNo));
            }
            else
            {
                throw Error(name, lineNo, "expected 'TAG ALLOMORPHS > TARGET' or '> TARGET'");
            }
        }

        foreach (var (cls, tag, allos, target, line) in pending)
        {
            if (!index.TryGetValue(target, out int t))
            {
                throw Error(name, line, $"unknown target class '{target}'");
            }

            string edgeTag = tag;
            var only = Script.Unknown;
            int at = tag.IndexOf('@', StringComparison.Ordinal);
            if (at >= 0)
            {
                if (!ScriptExtensions.TryParse(tag[(at + 1)..], out only))
                {
                    throw Error(name, line, $"unknown script in '{tag}'");
                }

                edgeTag = tag[..at];
            }

            bool kq = allos.EndsWith("~kq", StringComparison.Ordinal);
            string body = kq ? allos[..^3] : allos;
            var alternatives = new List<Allomorph>();
            if (body.Length > 0)
            {
                foreach (string alt in body.Split('|'))
                {
                    alternatives.Add(ParseAllomorph(alt, name, line));
                }
            }

            classes[cls].Edges.Add(new MorphEdge(edgeTag, alternatives, t, kq, only));
        }

        var grammar = new MorphGrammar(classes, index);
        grammar.CheckAcyclic(name);
        return grammar;
    }

    private static Allomorph ParseAllomorph(string text, string file, int line)
    {
        PhonContext ctx = PhonContext.Any;
        int colon = text.IndexOf(':', StringComparison.Ordinal);
        if (colon >= 0)
        {
            ctx = text[..colon] switch
            {
                "V" => PhonContext.V,
                "C" => PhonContext.C,
                "K" => PhonContext.K,
                "Q" => PhonContext.Q,
                "A" => PhonContext.A,
                "I" => PhonContext.I,
                "L" => PhonContext.L,
                "Z" => PhonContext.Z,
                "VM" => PhonContext.VM,
                "IY" => PhonContext.IY,
                "*" => PhonContext.Any,
                _ => throw Error(file, line, $"unknown context '{text[..colon]}'"),
            };
            text = text[(colon + 1)..];
        }

        bool alt = false, vch = false;
        while (text.Length > 0 && text[0] is '!' or '^')
        {
            alt |= text[0] == '!';
            vch |= text[0] == '^';
            text = text[1..];
        }

        if (text.Length == 0)
        {
            throw Error(file, line, "empty suffix text");
        }

        return new Allomorph(ctx, Text.WordNormalizer.Normalize(text), alt, vch);
    }

    private int[] ComputeClosure(int start)
    {
        var seen = new List<int> { start };
        var stack = new Stack<int>();
        stack.Push(start);
        while (stack.Count > 0)
        {
            foreach (var e in Classes[stack.Pop()].Edges)
            {
                if (e.IsEmpty && !seen.Contains(e.Target))
                {
                    seen.Add(e.Target);
                    stack.Push(e.Target);
                }
            }
        }

        return [.. seen];
    }

    private void CheckAcyclic(string file)
    {
        var state = new byte[Classes.Count];
        for (int i = 0; i < Classes.Count; i++)
        {
            Visit(i);
        }

        void Visit(int c)
        {
            if (state[c] == 2)
            {
                return;
            }

            if (state[c] == 1)
            {
                throw new InvalidDataException($"{file}: the class graph has a cycle through '{Classes[c].Name}'.");
            }

            state[c] = 1;
            foreach (var e in Classes[c].Edges)
            {
                Visit(e.Target);
            }

            state[c] = 2;
        }
    }

    private static InvalidDataException Error(string file, int line, string message) =>
        new(string.Create(CultureInfo.InvariantCulture, $"{file}:{line}: {message}"));
}
