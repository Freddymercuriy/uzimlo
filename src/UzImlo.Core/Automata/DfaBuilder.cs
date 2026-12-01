namespace UzImlo.Core.Automata;

/// <summary>
/// Mutable deterministic automaton used while compiling data (not thread-safe). State 0 is the
/// start state. Edges are kept in per-state linked lists in flat arrays so that tries with millions
/// of states stay compact. <see cref="ToMinimalDfa"/> minimises acyclic automata by registering
/// states bottom-up by their signature (Daciuk et al. 2000; Revuz 1992).
/// </summary>
public sealed class DfaBuilder
{
    private int[] _firstEdge = new int[1024];
    private ulong[] _final = new ulong[16];
    private char[] _edgeChar = new char[1024];
    private int[] _edgeTarget = new int[1024];
    private int[] _edgeNext = new int[1024];
    private int _stateCount;
    private int _edgeCount;

    /// <summary>Creates a builder containing only the (non-final) start state.</summary>
    public DfaBuilder() => AddState();

    /// <summary>Number of states created so far.</summary>
    public int StateCount => _stateCount;

    /// <summary>Number of edges created so far.</summary>
    public int EdgeCount => _edgeCount;

    /// <summary>Adds a new state and returns its index.</summary>
    public int AddState(bool final = false)
    {
        if (_stateCount == _firstEdge.Length)
        {
            Array.Resize(ref _firstEdge, _stateCount * 2);
        }

        if ((_stateCount >> 6) >= _final.Length)
        {
            Array.Resize(ref _final, _final.Length * 2);
        }

        int s = _stateCount++;
        _firstEdge[s] = -1;
        SetFinal(s, final);
        return s;
    }

    /// <summary>Marks a state final or non-final.</summary>
    public void SetFinal(int state, bool final)
    {
        ulong bit = 1UL << (state & 63);
        if (final)
        {
            _final[state >> 6] |= bit;
        }
        else
        {
            _final[state >> 6] &= ~bit;
        }
    }

    /// <summary>True if the state is final.</summary>
    public bool IsFinal(int state) => (_final[state >> 6] & (1UL << (state & 63))) != 0;

    /// <summary>Target of the edge labelled <paramref name="c"/>, or -1.</summary>
    public int GetTransition(int state, char c)
    {
        for (int e = _firstEdge[state]; e >= 0; e = _edgeNext[e])
        {
            if (_edgeChar[e] == c)
            {
                return _edgeTarget[e];
            }
        }

        return -1;
    }

    /// <summary>Adds or replaces the edge labelled <paramref name="c"/>.</summary>
    public void SetTransition(int state, char c, int target)
    {
        for (int e = _firstEdge[state]; e >= 0; e = _edgeNext[e])
        {
            if (_edgeChar[e] == c)
            {
                _edgeTarget[e] = target;
                return;
            }
        }

        if (_edgeCount == _edgeChar.Length)
        {
            int n = _edgeCount * 2;
            Array.Resize(ref _edgeChar, n);
            Array.Resize(ref _edgeTarget, n);
            Array.Resize(ref _edgeNext, n);
        }

        int ne = _edgeCount++;
        _edgeChar[ne] = c;
        _edgeTarget[ne] = target;
        _edgeNext[ne] = _firstEdge[state];
        _firstEdge[state] = ne;
    }

    /// <summary>Enumerates the edges of a state (unordered).</summary>
    public IEnumerable<(char Label, int Target)> Edges(int state)
    {
        for (int e = _firstEdge[state]; e >= 0; e = _edgeNext[e])
        {
            yield return (_edgeChar[e], _edgeTarget[e]);
        }
    }

    /// <summary>Inserts <paramref name="word"/> as a trie path from the start state.</summary>
    public void AddWord(ReadOnlySpan<char> word) => AddPath(0, word, final: true);

    /// <summary>
    /// Follows/creates a trie path for <paramref name="text"/> starting at <paramref name="from"/>
    /// and returns the last state. New states are created for missing edges.
    /// </summary>
    public int AddPath(int from, ReadOnlySpan<char> text, bool final)
    {
        int s = from;
        foreach (char c in text)
        {
            int t = GetTransition(s, c);
            if (t < 0)
            {
                t = AddState();
                SetTransition(s, c, t);
            }

            s = t;
        }

        if (final)
        {
            SetFinal(s, true);
        }

        return s;
    }

    /// <summary>
    /// Produces the minimal equivalent <see cref="Dfa"/>. The automaton must be acyclic
    /// (a finite language); a cycle raises <see cref="InvalidOperationException"/>.
    /// </summary>
    public Dfa ToMinimalDfa(string metadata = "")
    {
        int[] order = PostOrder();
        var canonical = new int[_stateCount];
        Array.Fill(canonical, -1);
        var register = new Dictionary<Signature, int>(order.Length / 2 + 16);
        var edgeBuffer = new List<(char Label, int Target)>(64);

        foreach (int s in order)
        {
            edgeBuffer.Clear();
            for (int e = _firstEdge[s]; e >= 0; e = _edgeNext[e])
            {
                edgeBuffer.Add((_edgeChar[e], canonical[_edgeTarget[e]]));
            }

            edgeBuffer.Sort(static (a, b) => a.Label.CompareTo(b.Label));
            var data = new int[1 + (edgeBuffer.Count * 2)];
            data[0] = IsFinal(s) ? 1 : 0;
            for (int i = 0; i < edgeBuffer.Count; i++)
            {
                data[1 + (2 * i)] = edgeBuffer[i].Label;
                data[2 + (2 * i)] = edgeBuffer[i].Target;
            }

            var sig = new Signature(data);
            if (register.TryGetValue(sig, out int existing))
            {
                canonical[s] = existing;
            }
            else
            {
                register.Add(sig, s);
                canonical[s] = s;
            }
        }

        return Emit(canonical, metadata);
    }

    private Dfa Emit(int[] canonical, string metadata)
    {
        // Renumber canonical states in BFS order from the start state.
        var newId = new Dictionary<int, int>();
        var queue = new Queue<int>();
        int start = canonical[0];
        newId[start] = 0;
        queue.Enqueue(start);
        var orderOld = new List<int>();
        var alphabetSet = new SortedSet<char>();
        while (queue.Count > 0)
        {
            int s = queue.Dequeue();
            orderOld.Add(s);
            for (int e = _firstEdge[s]; e >= 0; e = _edgeNext[e])
            {
                alphabetSet.Add(_edgeChar[e]);
                int t = canonical[_edgeTarget[e]];
                if (!newId.ContainsKey(t))
                {
                    newId[t] = newId.Count;
                    queue.Enqueue(t);
                }
            }
        }

        char[] alphabet = [.. alphabetSet];
        if (alphabet.Length > 255)
        {
            throw new InvalidOperationException($"Alphabet too large ({alphabet.Length} characters).");
        }

        var symbolOf = new Dictionary<char, byte>(alphabet.Length);
        for (int i = 0; i < alphabet.Length; i++)
        {
            symbolOf[alphabet[i]] = (byte)i;
        }

        int n = orderOld.Count;
        var offsets = new int[n + 1];
        var symbols = new List<byte>(n * 2);
        var targets = new List<int>(n * 2);
        var final = new ulong[(n + 63) / 64 + 1];
        var buffer = new List<(byte Symbol, int Target)>(64);
        for (int i = 0; i < n; i++)
        {
            int s = orderOld[i];
            offsets[i] = symbols.Count;
            if (IsFinal(s))
            {
                final[i >> 6] |= 1UL << (i & 63);
            }

            buffer.Clear();
            for (int e = _firstEdge[s]; e >= 0; e = _edgeNext[e])
            {
                buffer.Add((symbolOf[_edgeChar[e]], newId[canonical[_edgeTarget[e]]]));
            }

            buffer.Sort(static (a, b) => a.Symbol.CompareTo(b.Symbol));
            foreach (var (sym, target) in buffer)
            {
                symbols.Add(sym);
                targets.Add(target);
            }
        }

        offsets[n] = symbols.Count;
        return new Dfa(alphabet, offsets, [.. symbols], [.. targets], final, metadata);
    }

    /// <summary>Post-order (children before parents) of states reachable from the start.</summary>
    private int[] PostOrder()
    {
        var mark = new byte[_stateCount]; // 0 = unseen, 1 = on stack, 2 = done
        var result = new List<int>(_stateCount);
        var stack = new Stack<(int State, int Edge)>();
        stack.Push((0, _firstEdge[0]));
        mark[0] = 1;
        while (stack.Count > 0)
        {
            var (s, e) = stack.Pop();
            if (e >= 0)
            {
                stack.Push((s, _edgeNext[e]));
                int t = _edgeTarget[e];
                if (mark[t] == 0)
                {
                    mark[t] = 1;
                    stack.Push((t, _firstEdge[t]));
                }
                else if (mark[t] == 1)
                {
                    throw new InvalidOperationException("The automaton has a cycle; only finite languages can be minimised here.");
                }

                continue;
            }

            mark[s] = 2;
            result.Add(s);
        }

        return [.. result];
    }

    /// <summary>Structural key of a state: finality and (label, canonical target) pairs.</summary>
    private readonly struct Signature : IEquatable<Signature>
    {
        private readonly int[] _data;
        private readonly int _hash;

        public Signature(int[] data)
        {
            _data = data;
            var h = new HashCode();
            foreach (int v in data)
            {
                h.Add(v);
            }

            _hash = h.ToHashCode();
        }

        public bool Equals(Signature other) => _hash == other._hash && _data.AsSpan().SequenceEqual(other._data);

        public override bool Equals(object? obj) => obj is Signature other && Equals(other);

        public override int GetHashCode() => _hash;
    }
}
