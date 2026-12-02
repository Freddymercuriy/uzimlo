using System.Text;
using UzImlo.Core.Automata;
using UzImlo.Core.Suggestions;

namespace UzImlo.Core.Orthography;

/// <summary>
/// Lexicon-based Latin → Cyrillic choices (L-07): the `lat95` alphabet does not record ц, ь, э, ё/я/ю
/// after consonants or ъ/ь, so the rule tables alone write <c>prinsip → принсип</c>,
/// <c>kabel → кабел</c>. When the rule output is not a Cyrillic word of the lexicon, this speller
/// searches the Cyrillic automaton for the closest spelling reachable by those orthographic
/// alternations only (с→ц, тс→ц, е↔э, а/у/о→я/ю/ё after a consonant, йо→ё …, ъ↔ь, inserted ь),
/// at most <see cref="MaxEdits"/> of them; ties go to the more frequent word. Words it cannot
/// place keep the rule spelling, so misspellings and unknown names are never "corrected".
/// Thread-safe.
/// </summary>
public sealed class LexiconCyrillicSpeller : ICyrillicSpeller
{
    /// <summary>Most alternations applied to one word.</summary>
    public const int MaxEdits = 3;

    /// <summary>Shorter words are left to the rules: too ambiguous (la → ля, not the particle -ла).</summary>
    public const int MinLength = 4;

    private static readonly (char From, char To)[] Substitutions =
    [
        ('с', 'ц'), ('е', 'э'), ('э', 'е'), ('ъ', 'ь'), ('ь', 'ъ'),
    ];

    private static readonly (char From, char To)[] AfterConsonant =
    [
        ('а', 'я'), ('у', 'ю'), ('о', 'ё'),
    ];

    private static readonly (string From, char To)[] Contractions =
    [
        ("тс", 'ц'), ("йо", 'ё'), ("йе", 'е'), ("йу", 'ю'), ("йа", 'я'),
    ];

    private readonly Dfa _cyrillic;
    private readonly RuleTransliterator _rules;
    private readonly FrequencyTable? _frequencies;

    /// <summary>Creates a speller over the Cyrillic acceptor and the `lat95` → `cyr` rules.</summary>
    public LexiconCyrillicSpeller(Dfa cyrillic, RuleTransliterator latinToCyrillic, FrequencyTable? frequencies = null)
    {
        _cyrillic = cyrillic;
        _rules = latinToCyrillic;
        _frequencies = frequencies;
    }

    /// <inheritdoc />
    public string? ToCyrillic(string lowerLatin95)
    {
        if (lowerLatin95.Length < MinLength)
        {
            return null;
        }

        string ruled = _rules.Convert(lowerLatin95);
        if (ruled.Length == 0 || _cyrillic.Accepts(Title(ruled)))
        {
            return null;
        }

        if (_cyrillic.Accepts(ruled))
        {
            // Both spellings may be in the lexicon (факултет / факультет): a variant wins only if the
            // Cyrillic corpus uses it more often than the rule spelling.
            if (_frequencies is null)
            {
                return null;
            }

            var alternatives = new Search(this, ruled, excludeInput: true);
            alternatives.Run();
            int ruledFrequency = _frequencies.Get(Script.Cyrillic, ruled);
            return alternatives.Best is { } frequent && alternatives.BestFrequency > ruledFrequency ? frequent : null;
        }

        foreach (string form in new[] { ruled, Title(ruled) })
        {
            var search = new Search(this, form, excludeInput: false);
            search.Run();
            if (search.Best is { } best)
            {
                return best.ToLowerInvariant();
            }
        }

        return null;
    }

    private static string Title(string s) =>
        s.Length == 0 ? s : string.Concat(char.ToUpperInvariant(s[0]).ToString(), s.AsSpan(1));

    private static bool IsConsonant(char c) =>
        char.IsLetter(c) && "аеёиоуэюяўАЕЁИОУЭЮЯЎьъЬЪ".IndexOf(c, StringComparison.Ordinal) < 0;

    private sealed class Search
    {
        private readonly LexiconCyrillicSpeller _s;
        private readonly string _input;
        private readonly StringBuilder _out = new();
        private readonly bool _excludeInput;
        private int _bestEdits = MaxEdits + 1;

        public Search(LexiconCyrillicSpeller speller, string input, bool excludeInput)
        {
            _s = speller;
            _input = input;
            _excludeInput = excludeInput;
        }

        public string? Best { get; private set; }

        public int BestFrequency { get; private set; } = -1;

        public void Run() => Walk(0, 0, 0);

        private void Walk(int i, int state, int edits)
        {
            if (edits > MaxEdits || (!_excludeInput && edits > _bestEdits))
            {
                return;
            }

            char prev = _out.Length > 0 ? _out[^1] : '\0';
            if (i == _input.Length)
            {
                if (_s._cyrillic.IsFinal(state))
                {
                    Record(edits);
                }

                if (IsConsonant(prev))
                {
                    Step('ь', i, state, edits + 1); // final soft sign: kabel → кабель
                }

                return;
            }

            char ch = _input[i];
            Step(ch, i + 1, state, edits);

            // Between two valid spellings (_excludeInput) only the loanword letters ь and ц may be
            // added: е/э, а/я … distinguish real words (етган "reached" / этган "did").
            foreach (var (from, to) in Substitutions)
            {
                if (char.ToLowerInvariant(ch) == from && (!_excludeInput || to == 'ц'))
                {
                    Step(Same(ch, to), i + 1, state, edits + 1);
                }
            }

            if (IsConsonant(prev))
            {
                if (!_excludeInput)
                {
                    foreach (var (from, to) in AfterConsonant)
                    {
                        if (char.ToLowerInvariant(ch) == from)
                        {
                            Step(Same(ch, to), i + 1, state, edits + 1);
                        }
                    }
                }

                if (IsConsonant(ch) && prev is not ('ь' or 'ъ'))
                {
                    Step('ь', i, state, edits + 1); // soft sign before a consonant: festival → фестиваль-
                }
            }

            foreach (var (from, to) in Contractions)
            {
                if ((!_excludeInput || to == 'ц') && i + from.Length <= _input.Length
                    && string.Compare(_input, i, from, 0, from.Length, StringComparison.OrdinalIgnoreCase) == 0)
                {
                    Step(Same(ch, to), i + from.Length, state, edits + 1);
                }
            }
        }

        private void Step(char c, int nextInput, int state, int edits)
        {
            int next = _s._cyrillic.Next(state, c);
            if (next < 0)
            {
                return;
            }

            _out.Append(c);
            Walk(nextInput, next, edits);
            _out.Length--;
        }

        private void Record(int edits)
        {
            string word = _out.ToString();
            int freq = _s._frequencies?.Get(Script.Cyrillic, word.ToLowerInvariant()) ?? 0;
            bool better = _excludeInput
                ? edits > 0 && (freq > BestFrequency || (freq == BestFrequency && edits < _bestEdits))
                : edits < _bestEdits || (edits == _bestEdits && freq > BestFrequency);
            if (better)
            {
                Best = word;
                _bestEdits = edits;
                BestFrequency = freq;
            }
        }

        private static char Same(char model, char c) => char.IsUpper(model) ? char.ToUpperInvariant(c) : c;
    }
}
