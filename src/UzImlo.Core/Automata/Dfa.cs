using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;

namespace UzImlo.Core.Automata;

/// <summary>
/// Immutable deterministic finite automaton over characters, stored as compressed sparse rows.
/// State 0 is the start state. Lookup costs one transition step per character, so it depends
/// only on the length of the word (ADR 0004). Instances are thread-safe.
/// </summary>
public sealed class Dfa
{
    /// <summary>Returned by <see cref="Next"/> when there is no transition.</summary>
    public const int NoState = -1;

    private const int DirectMapSize = 0x0500; // Basic Latin … Cyrillic: every Uzbek letter.
    private static readonly byte[] Magic = "UZDFA\0\0\u0001"u8.ToArray();
    private const int FormatVersion = 1;

    private readonly char[] _alphabet;   // symbol → char, ascending
    private readonly byte[] _symbolOf;   // char (< DirectMapSize) → symbol + 1; 0 = not in alphabet
    private readonly int[] _offsets;     // state → first transition; length = StateCount + 1
    private readonly byte[] _symbols;    // transition → symbol (ascending within a state)
    private readonly int[] _targets;     // transition → target state
    private readonly ulong[] _final;     // bitset of final states

    internal Dfa(char[] alphabet, int[] offsets, byte[] symbols, int[] targets, ulong[] final, string metadata)
    {
        if (alphabet.Length > 255)
        {
            throw new ArgumentException("An automaton supports at most 255 distinct characters.", nameof(alphabet));
        }

        _alphabet = alphabet;
        _offsets = offsets;
        _symbols = symbols;
        _targets = targets;
        _final = final;
        Metadata = metadata;
        _symbolOf = new byte[DirectMapSize];
        for (int i = 0; i < alphabet.Length; i++)
        {
            if (alphabet[i] < DirectMapSize)
            {
                _symbolOf[alphabet[i]] = (byte)(i + 1);
            }
        }
    }

    /// <summary>Number of states.</summary>
    public int StateCount => _offsets.Length - 1;

    /// <summary>Number of transitions.</summary>
    public int TransitionCount => _symbols.Length;

    /// <summary>The characters that label transitions, ascending.</summary>
    public ReadOnlySpan<char> Alphabet => _alphabet;

    /// <summary>Free-form metadata stored with the automaton (JSON by convention).</summary>
    public string Metadata { get; }

    /// <summary>The same automaton with different metadata (arrays are shared).</summary>
    public Dfa WithMetadata(string metadata) => new(_alphabet, _offsets, _symbols, _targets, _final, metadata);

    /// <summary>Approximate memory footprint in bytes.</summary>
    public long SizeInBytes =>
        (_offsets.Length * 4L) + _symbols.Length + (_targets.Length * 4L) + (_final.Length * 8L) + _symbolOf.Length + (_alphabet.Length * 2L);

    /// <summary>The symbol index of <paramref name="c"/>, or -1 if the character never occurs.</summary>
    public int SymbolOf(char c)
    {
        if (c < DirectMapSize)
        {
            return _symbolOf[c] - 1;
        }

        int i = Array.BinarySearch(_alphabet, c);
        return i >= 0 ? i : -1;
    }

    /// <summary>The character for a symbol index.</summary>
    public char CharOf(int symbol) => _alphabet[symbol];

    /// <summary>True if <paramref name="state"/> accepts.</summary>
    public bool IsFinal(int state) => (_final[state >> 6] & (1UL << (state & 63))) != 0;

    /// <summary>Follows the transition labelled <paramref name="c"/>, or returns <see cref="NoState"/>.</summary>
    public int Next(int state, char c)
    {
        int symbol = SymbolOf(c);
        return symbol < 0 ? NoState : NextBySymbol(state, symbol);
    }

    /// <summary>Follows the transition with the given symbol index, or returns <see cref="NoState"/>.</summary>
    public int NextBySymbol(int state, int symbol)
    {
        int lo = _offsets[state];
        int hi = _offsets[state + 1] - 1;
        while (lo <= hi)
        {
            int mid = (lo + hi) >> 1;
            int s = _symbols[mid];
            if (s == symbol)
            {
                return _targets[mid];
            }

            if (s < symbol)
            {
                lo = mid + 1;
            }
            else
            {
                hi = mid - 1;
            }
        }

        return NoState;
    }

    /// <summary>Walks <paramref name="text"/> from <paramref name="state"/>; returns the end state or <see cref="NoState"/>.</summary>
    public int Walk(int state, ReadOnlySpan<char> text)
    {
        foreach (char c in text)
        {
            state = Next(state, c);
            if (state < 0)
            {
                return NoState;
            }
        }

        return state;
    }

    /// <summary>True if the automaton accepts <paramref name="word"/> exactly.</summary>
    public bool Accepts(ReadOnlySpan<char> word)
    {
        int state = Walk(0, word);
        return state >= 0 && IsFinal(state);
    }

    /// <summary>The outgoing transitions of a state: symbol indices and target states, aligned.</summary>
    public (ReadOnlyMemory<byte> Symbols, ReadOnlyMemory<int> Targets) Transitions(int state)
    {
        int start = _offsets[state];
        int count = _offsets[state + 1] - start;
        return (new ReadOnlyMemory<byte>(_symbols, start, count), new ReadOnlyMemory<int>(_targets, start, count));
    }

    /// <summary>Index of the first transition of <paramref name="state"/> (for allocation-free iteration).</summary>
    public int FirstTransition(int state) => _offsets[state];

    /// <summary>One past the last transition of <paramref name="state"/>.</summary>
    public int EndTransition(int state) => _offsets[state + 1];

    /// <summary>Symbol index of transition <paramref name="t"/>.</summary>
    public int TransitionSymbol(int t) => _symbols[t];

    /// <summary>Target state of transition <paramref name="t"/>.</summary>
    public int TransitionTarget(int t) => _targets[t];

    /// <summary>Counts accepted strings (exact for acyclic automata; may be very large).</summary>
    public System.Numerics.BigInteger CountWords()
    {
        // States are numbered in BFS order, which is not a topological order in general,
        // so compute path counts with an explicit post-order traversal.
        var count = new System.Numerics.BigInteger[StateCount];
        var state = new byte[StateCount]; // 0 = new, 1 = on stack, 2 = done
        var stack = new Stack<(int State, int Next)>();
        stack.Push((0, _offsets[0]));
        state[0] = 1;
        while (stack.Count > 0)
        {
            var (s, next) = stack.Pop();
            if (next < _offsets[s + 1])
            {
                stack.Push((s, next + 1));
                int t = _targets[next];
                if (state[t] == 0)
                {
                    state[t] = 1;
                    stack.Push((t, _offsets[t]));
                }
                else if (state[t] == 1)
                {
                    throw new InvalidOperationException("The automaton has a cycle; the language is infinite.");
                }

                continue;
            }

            System.Numerics.BigInteger total = IsFinal(s) ? 1 : 0;
            for (int i = _offsets[s]; i < _offsets[s + 1]; i++)
            {
                total += count[_targets[i]];
            }

            count[s] = total;
            state[s] = 2;
        }

        return count[0];
    }

    /// <summary>Enumerates accepted strings in lexicographic symbol order (testing and diagnostics).</summary>
    public IEnumerable<string> Enumerate(int limit = int.MaxValue)
    {
        var sb = new StringBuilder();
        var stack = new Stack<(int State, int Next, int Depth)>();
        stack.Push((0, _offsets[0], 0));
        int produced = 0;
        if (IsFinal(0))
        {
            produced++;
            yield return string.Empty;
        }

        while (stack.Count > 0 && produced < limit)
        {
            var (s, next, depth) = stack.Pop();
            if (next >= _offsets[s + 1])
            {
                continue;
            }

            stack.Push((s, next + 1, depth));
            sb.Length = depth;
            sb.Append(_alphabet[_symbols[next]]);
            int t = _targets[next];
            if (IsFinal(t))
            {
                produced++;
                yield return sb.ToString();
            }

            stack.Push((t, _offsets[t], depth + 1));
        }
    }

    /// <summary>Writes the automaton in the UzImlo binary format (little-endian, versioned).</summary>
    public void Save(Stream stream)
    {
        using var w = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        w.Write(Magic);
        w.Write(FormatVersion);
        w.Write(_alphabet.Length);
        foreach (char c in _alphabet)
        {
            w.Write((ushort)c);
        }

        w.Write(StateCount);
        w.Write(TransitionCount);
        WriteInts(w, _offsets);
        w.Write(_symbols);
        WriteInts(w, _targets);
        w.Write(_final.Length);
        foreach (ulong bits in _final)
        {
            w.Write(bits);
        }

        byte[] meta = Encoding.UTF8.GetBytes(Metadata);
        w.Write(meta.Length);
        w.Write(meta);
    }

    /// <summary>Reads an automaton written by <see cref="Save"/>.</summary>
    public static Dfa Load(Stream stream)
    {
        using var r = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        byte[] magic = r.ReadBytes(Magic.Length);
        if (!magic.AsSpan().SequenceEqual(Magic))
        {
            throw new InvalidDataException("Not a UzImlo automaton file.");
        }

        int version = r.ReadInt32();
        if (version != FormatVersion)
        {
            throw new InvalidDataException($"Unsupported automaton format version {version}.");
        }

        int alphabetLength = r.ReadInt32();
        var alphabet = new char[alphabetLength];
        for (int i = 0; i < alphabetLength; i++)
        {
            alphabet[i] = (char)r.ReadUInt16();
        }

        int stateCount = r.ReadInt32();
        int transitionCount = r.ReadInt32();
        int[] offsets = ReadInts(r, stateCount + 1);
        byte[] symbols = r.ReadBytes(transitionCount);
        int[] targets = ReadInts(r, transitionCount);
        int finalLength = r.ReadInt32();
        var final = new ulong[finalLength];
        for (int i = 0; i < finalLength; i++)
        {
            final[i] = r.ReadUInt64();
        }

        int metaLength = r.ReadInt32();
        string metadata = Encoding.UTF8.GetString(r.ReadBytes(metaLength));
        if (symbols.Length != transitionCount || offsets[^1] != transitionCount)
        {
            throw new InvalidDataException("Truncated automaton file.");
        }

        return new Dfa(alphabet, offsets, symbols, targets, final, metadata);
    }

    private static void WriteInts(BinaryWriter w, int[] values)
    {
        if (BitConverter.IsLittleEndian)
        {
            w.Write(MemoryMarshal.AsBytes(values.AsSpan()));
            return;
        }

        foreach (int v in values)
        {
            w.Write(v);
        }
    }

    private static int[] ReadInts(BinaryReader r, int count)
    {
        var values = new int[count];
        Span<byte> bytes = MemoryMarshal.AsBytes(values.AsSpan());
        int read = r.Read(bytes);
        while (read < bytes.Length)
        {
            int n = r.Read(bytes[read..]);
            if (n == 0)
            {
                throw new InvalidDataException("Truncated automaton file.");
            }

            read += n;
        }

        if (!BitConverter.IsLittleEndian)
        {
            for (int i = 0; i < values.Length; i++)
            {
                values[i] = BinaryPrimitives.ReverseEndianness(values[i]);
            }
        }

        return values;
    }
}
