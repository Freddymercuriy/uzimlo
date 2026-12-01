namespace UzImlo.Core.Automata;

/// <summary>
/// Nondeterministic automaton with ε-transitions, used while compiling the lexicon (not
/// thread-safe). Stored in flat arrays; <see cref="Determinize"/> performs the subset construction
/// into a <see cref="DfaBuilder"/>, which then minimises it.
/// </summary>
public sealed class Nfa
{
    private int[] _first = new int[1024];      // state → first labelled edge (linked list)
    private int[] _firstEps = new int[1024];   // state → first ε edge
    private ulong[] _final = new ulong[16];
    private char[] _label = new char[1024];
    private int[] _target = new int[1024];
    private int[] _next = new int[1024];
    private int _states;
    private int _edges;

    /// <summary>Creates an automaton with one (start) state, index 0.</summary>
    public Nfa() => AddState();

    /// <summary>Number of states.</summary>
    public int StateCount => _states;

    /// <summary>Number of edges (labelled and ε).</summary>
    public int EdgeCount => _edges;

    /// <summary>Adds a state.</summary>
    public int AddState(bool final = false)
    {
        if (_states == _first.Length)
        {
            Array.Resize(ref _first, _states * 2);
            Array.Resize(ref _firstEps, _states * 2);
        }

        if ((_states >> 6) >= _final.Length)
        {
            Array.Resize(ref _final, _final.Length * 2);
        }

        int s = _states++;
        _first[s] = -1;
        _firstEps[s] = -1;
        if (final)
        {
            SetFinal(s);
        }

        return s;
    }

    /// <summary>Marks a state final.</summary>
    public void SetFinal(int s) => _final[s >> 6] |= 1UL << (s & 63);

    /// <summary>True if the state is final.</summary>
    public bool IsFinal(int s) => (_final[s >> 6] & (1UL << (s & 63))) != 0;

    /// <summary>Adds a labelled edge.</summary>
    public void AddEdge(int from, char label, int to) => _first[from] = NewEdge(label, to, _first[from]);

    /// <summary>Adds an ε edge.</summary>
    public void AddEpsilon(int from, int to) => _firstEps[from] = NewEdge('\0', to, _firstEps[from]);

    /// <summary>Target of an existing labelled edge, or -1 (for trie-style prefix sharing).</summary>
    public int FindEdge(int from, char label)
    {
        for (int e = _first[from]; e >= 0; e = _next[e])
        {
            if (_label[e] == label)
            {
                return _target[e];
            }
        }

        return -1;
    }

    /// <summary>Follows or creates a path for <paramref name="text"/> (trie insertion) and returns its end.</summary>
    public int AddTriePath(int from, ReadOnlySpan<char> text)
    {
        int s = from;
        foreach (char c in text)
        {
            int t = FindEdge(s, c);
            if (t < 0)
            {
                t = AddState();
                AddEdge(s, c, t);
            }

            s = t;
        }

        return s;
    }

    /// <summary>Adds a fresh chain of states spelling <paramref name="text"/> from <paramref name="from"/> to <paramref name="to"/>.</summary>
    public void AddChain(int from, ReadOnlySpan<char> text, int to)
    {
        if (text.IsEmpty)
        {
            AddEpsilon(from, to);
            return;
        }

        int s = from;
        for (int i = 0; i < text.Length - 1; i++)
        {
            int t = AddState();
            AddEdge(s, text[i], t);
            s = t;
        }

        AddEdge(s, text[^1], to);
    }

    /// <summary>Subset construction from state 0. The result is acyclic if this automaton is.</summary>
    public DfaBuilder Determinize()
    {
        var builder = new DfaBuilder();
        var index = new Dictionary<StateSet, int>(1 << 16);
        var queue = new Queue<(int[] Set, int Id)>();
        var start = Closure([0]);
        index[new StateSet(start)] = 0;
        builder.SetFinal(0, AnyFinal(start));
        queue.Enqueue((start, 0));

        var moves = new Dictionary<char, List<int>>();
        var buffer = new List<int>();
        while (queue.Count > 0)
        {
            var (set, id) = queue.Dequeue();
            foreach (var list in moves.Values)
            {
                list.Clear();
            }

            foreach (int s in set)
            {
                for (int e = _first[s]; e >= 0; e = _next[e])
                {
                    if (!moves.TryGetValue(_label[e], out var list))
                    {
                        moves[_label[e]] = list = new List<int>(4);
                    }

                    list.Add(_target[e]);
                }
            }

            foreach (var (label, targets) in moves)
            {
                if (targets.Count == 0)
                {
                    continue;
                }

                buffer.Clear();
                buffer.AddRange(targets);
                int[] next = Closure(buffer);
                var key = new StateSet(next);
                if (!index.TryGetValue(key, out int nid))
                {
                    nid = builder.AddState(AnyFinal(next));
                    index[key] = nid;
                    queue.Enqueue((next, nid));
                }

                builder.SetTransition(id, label, nid);
            }

            // Drop empty buckets now and then to keep the dictionary small.
            if (moves.Count > 512)
            {
                moves.Clear();
            }
        }

        return builder;
    }

    private bool AnyFinal(int[] set)
    {
        foreach (int s in set)
        {
            if (IsFinal(s))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>ε-closure, sorted and without duplicates.</summary>
    private int[] Closure(List<int> states)
    {
        if (states.Count == 1 && _firstEps[states[0]] < 0)
        {
            return [states[0]]; // fast path: most trie states
        }

        var result = new List<int>(states.Count + 2);
        var stack = new Stack<int>();
        var seen = new HashSet<int>();
        foreach (int s in states)
        {
            if (seen.Add(s))
            {
                stack.Push(s);
            }
        }

        while (stack.Count > 0)
        {
            int s = stack.Pop();
            result.Add(s);
            for (int e = _firstEps[s]; e >= 0; e = _next[e])
            {
                if (seen.Add(_target[e]))
                {
                    stack.Push(_target[e]);
                }
            }
        }

        result.Sort();
        return [.. result];
    }

    private int NewEdge(char label, int to, int next)
    {
        if (_edges == _label.Length)
        {
            int n = _edges * 2;
            Array.Resize(ref _label, n);
            Array.Resize(ref _target, n);
            Array.Resize(ref _next, n);
        }

        int e = _edges++;
        _label[e] = label;
        _target[e] = to;
        _next[e] = next;
        return e;
    }

    private readonly struct StateSet : IEquatable<StateSet>
    {
        private readonly int[] _states;
        private readonly int _hash;

        public StateSet(int[] states)
        {
            _states = states;
            var h = new HashCode();
            foreach (int s in states)
            {
                h.Add(s);
            }

            _hash = h.ToHashCode();
        }

        public bool Equals(StateSet other) => _hash == other._hash && _states.AsSpan().SequenceEqual(other._states);

        public override bool Equals(object? obj) => obj is StateSet o && Equals(o);

        public override int GetHashCode() => _hash;
    }
}
