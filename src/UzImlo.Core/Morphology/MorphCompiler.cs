using System.Diagnostics;
using System.Globalization;
using UzImlo.Core.Automata;
using UzImlo.Core.Orthography;

namespace UzImlo.Core.Morphology;

/// <summary>Restriction on the first suffix after a segment (stem alternations, blocked tags).</summary>
internal readonly record struct FirstRule(bool RequireAlt, bool ForbidAlt, bool RequireVch, bool ForbidVch, char RequireFirst, char ForbidFirst, string Blocked)
{
    public static FirstRule None => new(false, false, false, false, '\0', '\0', string.Empty);

    public bool AllowsEnd => !RequireAlt && !RequireVch && RequireFirst == '\0';

    public bool Allows(MorphEdge edge, Allomorph a)
    {
        if ((RequireAlt && !a.TriggersAlternation) || (ForbidAlt && a.TriggersAlternation))
        {
            return false;
        }

        if ((RequireVch && !a.TriggersVowelChange) || (ForbidVch && a.TriggersVowelChange))
        {
            return false;
        }

        if ((RequireFirst != '\0' && a.Text[0] != RequireFirst) || (ForbidFirst != '\0' && a.Text[0] == ForbidFirst))
        {
            return false;
        }

        return Blocked.Length == 0 || !Blocked.Contains("," + edge.Tag + ",", StringComparison.Ordinal);
    }
}

/// <summary>The `lat95` surface variants of a stem with their first-suffix rules (shared by compiler and analyser).</summary>
internal static class StemVariants
{
    /// <summary>(lat95 surface, rule, kind) — kind: base, kq, drop, vch, gem.</summary>
    public static List<(string Lat95, FirstRule Rule, string Kind)> Of(LexiconEntry entry)
    {
        string lemma = entry.Lemma;
        string blocked = entry.BlockedTags.Any() ? "," + string.Join(",", entry.BlockedTags) + "," : string.Empty;
        var baseRule = FirstRule.None with { Blocked = blocked };
        var result = new List<(string, FirstRule, string)>();
        string? alt = entry.Has("kq") ? Phonology.AlternateKq(lemma) : entry.Has("drop") ? Phonology.DropLastVowel(lemma) : null;
        if (alt is not null)
        {
            result.Add((alt, baseRule with { RequireAlt = true }, entry.Has("kq") ? "kq" : "drop"));
            baseRule = baseRule with { ForbidAlt = true };
        }

        if (entry.Class.StartsWith('V') && Phonology.ChangeFinalVowel(lemma) is { } vch)
        {
            result.Add((vch, baseRule with { RequireVch = true, ForbidAlt = false }, "vch"));
            baseRule = baseRule with { ForbidVch = true };
        }

        char gem = Phonology.GeminateFinal(lemma);
        if (gem != '\0')
        {
            result.Add((lemma[..^1], baseRule with { RequireFirst = gem, ForbidAlt = false }, "gem"));
            baseRule = baseRule with { ForbidFirst = gem };
        }

        result.Add((lemma, baseRule, "base"));
        return result;
    }
}

/// <summary>Statistics of one compilation.</summary>
public sealed record CompileStats(Script Script, int Entries, int SkippedEntries, int NfaStates, int DfaStates, int MinimalStates, int Transitions, TimeSpan Elapsed);

/// <summary>
/// Compiles the grammar and the stem lexicon into one minimal acyclic DFA per script (ADR 0004):
/// stems form a trie; each stem end is joined by ε to the entry state of its continuation class
/// for its phonological context; suffix chains are shared; subset construction + minimisation
/// produce the acceptor. Stem alternations (k→g, vowel drop, a→o, geminates) are stem variants with
/// a rule on the first suffix; Cyrillic stem-final й/ь are emitted lazily so that they merge with or
/// drop before the next suffix (қўй + а → қўя, медаль + лар → медаллар).
/// </summary>
public sealed class MorphCompiler
{
    private readonly MorphGrammar _grammar;
    private readonly Transliterator _translit;
    private readonly RuleTransliterator _toCyr;
    private readonly RuleTransliterator _toLat26;

    /// <summary>Creates a compiler for <paramref name="grammar"/>.</summary>
    public MorphCompiler(MorphGrammar grammar, Transliterator? transliterator = null)
    {
        _grammar = grammar;
        _translit = transliterator ?? new Transliterator();
        _toCyr = _translit.Data.Direction(Script.Latin95, Script.Cyrillic);
        _toLat26 = _translit.Data.Direction(Script.Latin95, Script.Latin26);
    }

    /// <summary>The grammar.</summary>
    public MorphGrammar Grammar => _grammar;

    /// <summary>Compiles the acceptor of <paramref name="script"/>.</summary>
    public Dfa Compile(IEnumerable<LexiconEntry> entries, Script script, out CompileStats stats)
    {
        var sw = Stopwatch.StartNew();
        var job = new Job(this, script);
        int count = 0, skipped = 0;
        foreach (var entry in entries)
        {
            if (job.AddStem(entry))
            {
                count++;
            }
            else
            {
                skipped++;
            }
        }

        int nfaStates = job.Nfa.StateCount;
        var builder = job.Nfa.Determinize();
        int dfaStates = builder.StateCount;
        string meta = string.Create(CultureInfo.InvariantCulture,
            $"{{\"script\":\"{script.Id()}\",\"stems\":{count},\"built\":\"{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ssZ}\"}}");
        var dfa = builder.ToMinimalDfa(meta);
        stats = new CompileStats(script, count, skipped, nfaStates, dfaStates, dfa.StateCount, dfa.TransitionCount, sw.Elapsed);
        return dfa;
    }

    /// <summary>The surface variants of a stem in a script (diagnostics and tests).</summary>
    public IReadOnlyList<string> StemSurfaces(LexiconEntry entry, Script script) =>
        new Job(this, script).Variants(entry).Select(v => v.Surface + (v.Pending == Pending.None ? string.Empty : "(" + v.Pending + ")")).ToList();

    private enum Pending : byte
    {
        None,
        SoftSign,
        Y,
    }

    private sealed record Variant(string Surface, PhonContext Context, FirstRule Rule, Pending Pending);

    private sealed class Job
    {
        private readonly MorphCompiler _c;
        private readonly Script _script;
        private readonly Dictionary<(int Cls, PhonContext Ctx, FirstRule Rule, Pending Pending), int> _entries = [];
        private readonly Dictionary<string, string> _morphCache = new(StringComparer.Ordinal);

        public Job(MorphCompiler compiler, Script script)
        {
            _c = compiler;
            _script = script;
        }

        public Nfa Nfa { get; } = new();

        public bool AddStem(LexiconEntry entry)
        {
            if (!_c._grammar.Contains(entry.Class))
            {
                return false;
            }

            int cls = _c._grammar.IndexOf(entry.Class);
            foreach (var v in Variants(entry))
            {
                int end = Nfa.AddTriePath(0, v.Surface);
                Nfa.AddEpsilon(end, Entry(cls, v.Context, v.Rule, v.Pending));
            }

            // Proper nouns: the lower-case demonym in -lik (toshkentlik) uses class NPL.
            if (entry.Class == "NP" && _c._grammar.Contains("NPL"))
            {
                var lower = entry with { Lemma = entry.Lemma.ToLowerInvariant(), Cyrillic = entry.Cyrillic?.ToLowerInvariant(), Class = "NPL" };
                int npl = _c._grammar.IndexOf("NPL");
                foreach (var v in Variants(lower))
                {
                    int end = Nfa.AddTriePath(0, v.Surface);
                    Nfa.AddEpsilon(end, Entry(npl, v.Context, v.Rule, v.Pending));
                }
            }

            return true;
        }

        public List<Variant> Variants(LexiconEntry entry)
        {
            string lemma = entry.Lemma;
            string? cyrBase = _script == Script.Cyrillic
                ? entry.Cyrillic ?? _c._translit.ConvertWord(lemma, Script.Latin95, Script.Cyrillic)
                : null;
            var result = new List<(string Lat95, string? Cyr, FirstRule Rule)>();
            foreach (var (lat95, rule, kind) in StemVariants.Of(entry))
            {
                string? cyr = cyrBase is null ? null : kind switch
                {
                    "kq" => Phonology.AlternateKqCyrillic(cyrBase) ?? _c._translit.ConvertWord(lat95, Script.Latin95, Script.Cyrillic),
                    "drop" => Phonology.DropLastVowelCyrillic(cyrBase) ?? _c._translit.ConvertWord(lat95, Script.Latin95, Script.Cyrillic),
                    "vch" => Phonology.ChangeFinalVowel(cyrBase) ?? _c._translit.ConvertWord(lat95, Script.Latin95, Script.Cyrillic),
                    "gem" => Phonology.GeminateFinal(cyrBase) != '\0' ? cyrBase[..^1] : null,
                    _ => cyrBase,
                };
                if (kind == "gem" && cyrBase is not null && cyr is null)
                {
                    continue; // Cyrillic spelling has no geminate: no reduced variant
                }

                result.Add((lat95, cyr, rule));
            }

            var variants = new List<Variant>(result.Count);
            foreach (var (lat95, cyr, rule) in result)
            {
                var ctx = Phonology.ContextOf(lat95.ToLowerInvariant());
                switch (_script)
                {
                    case Script.Latin95:
                        variants.Add(new Variant(lat95, ctx, rule, Pending.None));
                        break;
                    case Script.Latin26:
                        variants.Add(new Variant(_c._toLat26.Convert(lat95), ctx, rule, Pending.None));
                        break;
                    case Script.Cyrillic:
                        string surface = cyr!;
                        var pending = Pending.None;
                        if (surface.Length > 1 && surface[^1] is 'ь' or 'Ь')
                        {
                            pending = Pending.SoftSign;
                            surface = surface[..^1];
                        }
                        else if (surface.Length > 1 && surface[^1] is 'й' or 'Й' && lat95.EndsWith('y'))
                        {
                            pending = Pending.Y;
                            surface = surface[..^1];
                        }

                        variants.Add(new Variant(surface, ctx, rule, pending));
                        break;
                }
            }

            return variants;
        }

        private int Entry(int cls, PhonContext ctx, FirstRule rule, Pending pending)
        {
            var key = (cls, ctx, rule, pending);
            if (_entries.TryGetValue(key, out int existing))
            {
                return existing;
            }

            int s = Nfa.AddState();
            _entries[key] = s;
            var closure = _c._grammar.EpsilonClosures[cls];
            if (rule.AllowsEnd && _c._grammar.IsFinalClosure(cls))
            {
                if (pending == Pending.None)
                {
                    Nfa.SetFinal(s);
                }
                else
                {
                    int f = Nfa.AddState(final: true);
                    Nfa.AddChain(s, pending == Pending.Y ? "й" : "ь", f);
                }
            }

            foreach (int c in closure)
            {
                foreach (var edge in _c._grammar.Classes[c].Edges)
                {
                    if (edge.IsEmpty || !edge.AppliesTo(_script))
                    {
                        continue;
                    }

                    var a = edge.Select(ctx);
                    if (a is null || !rule.Allows(edge, a))
                    {
                        continue;
                    }

                    if (edge.AlternatesKq && Phonology.AlternateKq(a.Text) is { } altText)
                    {
                        Emit(s, altText, Entry(edge.Target, Phonology.ContextOf(altText), FirstRule.None with { RequireAlt = true }, Pending.None), pending);
                        Emit(s, a.Text, Entry(edge.Target, Phonology.ContextOf(a.Text), FirstRule.None with { ForbidAlt = true }, Pending.None), pending);
                    }
                    else
                    {
                        Emit(s, a.Text, Entry(edge.Target, Phonology.ContextOf(a.Text), FirstRule.None, Pending.None), pending);
                    }
                }
            }

            return s;
        }

        private void Emit(int from, string lat95, int to, Pending pending)
        {
            string text = _script switch
            {
                Script.Latin95 => lat95,
                Script.Latin26 => Cached(lat95, _c._toLat26),
                _ => pending switch
                {
                    Pending.Y when lat95[0] is 'a' or 'o' or 'u' or 'e' => Cached("y" + lat95, _c._toCyr),
                    Pending.Y => "й" + Cached(lat95, _c._toCyr),
                    _ => Cached(lat95, _c._toCyr),
                },
            };
            Nfa.AddChain(from, text, to);
        }

        private string Cached(string text, RuleTransliterator t)
        {
            string key = t.Table.Name + "\u0001" + text;
            if (!_morphCache.TryGetValue(key, out string? value))
            {
                value = t.Convert(text);
                _morphCache[key] = value;
            }

            return value;
        }
    }
}
