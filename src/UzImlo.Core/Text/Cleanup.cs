using System.Text;

namespace UzImlo.Core.Text;

/// <summary>A replacement of <see cref="Length"/> characters at <see cref="Start"/>.</summary>
/// <param name="Start">Offset in the original text.</param>
/// <param name="Length">Number of characters replaced.</param>
/// <param name="Replacement">New text.</param>
public readonly record struct TextEdit(int Start, int Length, string Replacement);

/// <summary>
/// Clean-up commands (F-10, F-15, F-16). Each returns minimal, non-overlapping edits in document
/// order, so that an editor can apply them as one undo step and keep the caret; <see cref="Apply"/>
/// applies them to a string. Thread-safe.
/// </summary>
public static class Cleanup
{
    /// <summary>
    /// Removes extra spaces (F-10): runs of spaces/tabs between words become one space, spaces at the
    /// end of lines are removed, as are spaces before , . ; : ! ? ) ] » and after ( [ «. Line breaks
    /// and indentation at the start of a line are kept; lines are never joined.
    /// </summary>
    public static IReadOnlyList<TextEdit> RemoveExtraSpaces(string text)
    {
        var edits = new List<TextEdit>();
        int i = 0;
        while (i < text.Length)
        {
            if (!IsSpace(text[i]))
            {
                i++;
                continue;
            }

            int start = i;
            while (i < text.Length && IsSpace(text[i]))
            {
                i++;
            }

            bool atLineStart = start == 0 || text[start - 1] is '\n' or '\r';
            bool atLineEnd = i == text.Length || text[i] is '\n' or '\r';
            if (atLineStart && !atLineEnd)
            {
                continue; // indentation is the author's choice
            }

            char before = start > 0 ? text[start - 1] : '\0';
            char after = i < text.Length ? text[i] : '\0';
            string replacement;
            if (atLineEnd)
            {
                replacement = string.Empty;
            }
            else if (after is ',' or '.' or ';' or ':' or '!' or '?' or ')' or ']' or '»' or '”' or '%' || before is '(' or '[' or '«' or '“')
            {
                replacement = string.Empty;
            }
            else
            {
                replacement = " ";
            }

            if (replacement.Length != i - start || (replacement.Length == 1 && text[start] != ' '))
            {
                edits.Add(new TextEdit(start, i - start, replacement));
            }
        }

        return edits;
    }

    /// <summary>
    /// Replaces apostrophe variants inside Latin words with the canonical characters (F-15): U+02BB in
    /// oʻ/gʻ, U+02BC for the tutuq belgisi. Quotes around words are not touched.
    /// </summary>
    public static IReadOnlyList<TextEdit> NormalizeApostrophes(string text)
    {
        var edits = new List<TextEdit>();
        foreach (var t in Tokenizer.Tokenize(text))
        {
            if (t.Kind is not (TokenKind.Word or TokenKind.NumberWithSuffix or TokenKind.Abbreviation or TokenKind.Initial))
            {
                continue;
            }

            for (int k = t.Start; k < t.End; k++)
            {
                char c = text[k];
                if (!Tokenizer.IsApostrophe(c))
                {
                    continue;
                }

                char prev = k > t.Start ? text[k - 1] : '\0';
                if (!ScriptDetector.IsLatin(prev))
                {
                    continue;
                }

                char canonical = prev is 'o' or 'O' or 'g' or 'G' ? WordNormalizer.Okina : WordNormalizer.Tutuq;
                if (c != canonical)
                {
                    edits.Add(new TextEdit(k, 1, canonical.ToString()));
                }
            }
        }

        return edits;
    }

    /// <summary>Repairs words that mix Latin and Cyrillic look-alike letters (F-16).</summary>
    public static IReadOnlyList<TextEdit> FixHomoglyphs(string text)
    {
        var edits = new List<TextEdit>();
        foreach (var t in Tokenizer.Tokenize(text))
        {
            if (t.Kind is TokenKind.Url or TokenKind.Email or TokenKind.CodeLike)
            {
                continue;
            }

            var span = text.AsSpan(t.Start, t.Length);
            if (ScriptDetector.FixHomoglyphs(span) is { } fixedWord && !span.SequenceEqual(fixedWord))
            {
                edits.Add(new TextEdit(t.Start, t.Length, fixedWord));
            }
        }

        return edits;
    }

    /// <summary>Applies non-overlapping edits (any order) to <paramref name="text"/>.</summary>
    public static string Apply(string text, IEnumerable<TextEdit> edits)
    {
        var sorted = edits.OrderBy(e => e.Start).ToList();
        var sb = new StringBuilder(text.Length);
        int pos = 0;
        foreach (var e in sorted)
        {
            if (e.Start < pos)
            {
                throw new ArgumentException("Edits overlap.", nameof(edits));
            }

            sb.Append(text, pos, e.Start - pos).Append(e.Replacement);
            pos = e.Start + e.Length;
        }

        sb.Append(text, pos, text.Length - pos);
        return sb.ToString();
    }

    private static bool IsSpace(char c) => c is ' ' or '\t' or '\u00A0';
}
