using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace UzImlo.Core.Text;

/// <summary>
/// Cleans text pasted from web pages, Word or PDF viewers (F-12, L-06), so that users never have to
/// pass it through Notepad first: HTML markup and entities, non-breaking and exotic spaces,
/// zero-width characters, soft hyphens, bidirectional controls and stray control characters.
/// Letters, punctuation and line structure are kept. Thread-safe.
/// </summary>
public static partial class TextSanitizer
{
    private static readonly Dictionary<string, string> NamedEntities = new(StringComparer.Ordinal)
    {
        ["nbsp"] = " ", ["amp"] = "&", ["lt"] = "<", ["gt"] = ">", ["quot"] = "\"", ["apos"] = "'",
        ["laquo"] = "«", ["raquo"] = "»", ["ldquo"] = "“", ["rdquo"] = "”", ["bdquo"] = "„",
        ["lsquo"] = "‘", ["rsquo"] = "’", ["sbquo"] = "‚", ["ndash"] = "–", ["mdash"] = "—",
        ["hellip"] = "…", ["shy"] = string.Empty, ["zwj"] = string.Empty, ["zwnj"] = string.Empty,
        ["lrm"] = string.Empty, ["rlm"] = string.Empty, ["thinsp"] = " ", ["ensp"] = " ", ["emsp"] = " ",
        ["copy"] = "©", ["reg"] = "®", ["deg"] = "°", ["minus"] = "−", ["times"] = "×",
        ["middot"] = "·", ["bull"] = "•", ["euro"] = "€", ["sect"] = "§", ["para"] = "¶", ["numero"] = "№",
    };

    /// <summary>True if <paramref name="text"/> looks like HTML markup rather than plain text.</summary>
    public static bool LooksLikeHtml(string text)
    {
        if (text.Contains("<!--StartFragment", StringComparison.OrdinalIgnoreCase)
            || text.Contains("<html", StringComparison.OrdinalIgnoreCase)
            || text.Contains("<!DOCTYPE", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return HtmlTagRegex().Count(text) >= 2;
    }

    /// <summary>
    /// Returns cleaned text. HTML is converted to text when <paramref name="isHtml"/> is true or the
    /// input looks like HTML.
    /// </summary>
    public static string Sanitize(string text, bool? isHtml = null)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        if (isHtml ?? LooksLikeHtml(text))
        {
            text = HtmlToText(text);
        }

        var sb = new StringBuilder(text.Length);
        foreach (char c in text)
        {
            switch (c)
            {
                case '\u00A0' or '\u202F' or '\u2007' or '\u3000' or (>= '\u2000' and <= '\u200A') or '\u205F':
                    sb.Append(' '); // non-breaking and typographic spaces
                    break;
                case '\u200B' or '\u200C' or '\u200D' or '\u2060' or '\uFEFF' or '\u00AD' or '\u180E':
                    break; // zero-width characters, BOM, soft hyphen
                case '\u200E' or '\u200F' or (>= '\u202A' and <= '\u202E') or (>= '\u2066' and <= '\u2069'):
                    break; // bidirectional controls
                case '\u2028' or '\u2029':
                    sb.Append('\n');
                    break;
                case '\t' or '\n' or '\r':
                    sb.Append(c);
                    break;
                default:
                    if (char.IsControl(c))
                    {
                        break; // stray control characters (e.g. \v, \f, \0 from PDF copies)
                    }

                    sb.Append(c);
                    break;
            }
        }

        string result = sb.ToString();
        return result.IsNormalized(NormalizationForm.FormC) ? result : result.Normalize(NormalizationForm.FormC);
    }

    /// <summary>Converts HTML (a page or a clipboard fragment) to plain text.</summary>
    public static string HtmlToText(string html)
    {
        // Windows clipboard HTML (CF_HTML) wraps the fragment in markers.
        int fs = html.IndexOf("<!--StartFragment-->", StringComparison.OrdinalIgnoreCase);
        int fe = html.IndexOf("<!--EndFragment-->", StringComparison.OrdinalIgnoreCase);
        if (fs >= 0 && fe > fs)
        {
            html = html[(fs + "<!--StartFragment-->".Length)..fe];
        }
        else
        {
            int body = html.IndexOf("<body", StringComparison.OrdinalIgnoreCase);
            if (body >= 0)
            {
                int gt = html.IndexOf('>', body);
                html = gt >= 0 ? html[(gt + 1)..] : html;
            }
        }

        html = CommentRegex().Replace(html, string.Empty);
        html = ScriptStyleRegex().Replace(html, string.Empty);
        // Source line breaks inside HTML are not text line breaks.
        html = html.Replace("\r\n", " ", StringComparison.Ordinal).Replace('\n', ' ').Replace('\r', ' ');
        // <br> is an explicit line break; block boundaries (</p><div>) collapse into one break.
        html = BrRegex().Replace(html, "\u2028");
        html = BlockBreakRegex().Replace(html, "\n");
        html = CellRegex().Replace(html, "\t");
        html = HtmlTagRegex().Replace(html, string.Empty);
        html = DecodeEntities(html);
        var lines = html.Split('\n')
            .Select(l => MultiSpaceRegex().Replace(l, " ").Trim())
            .Where(l => l.Length > 0)
            .Select(l => string.Join("\n", l.Split('\u2028').Select(part => part.Trim())));
        return string.Join("\n", lines);
    }

    /// <summary>Decodes named (common) and numeric character references.</summary>
    public static string DecodeEntities(string text) =>
        EntityRegex().Replace(text, m =>
        {
            string body = m.Groups[1].Value;
            if (body.StartsWith('#'))
            {
                bool hex = body.Length > 1 && (body[1] is 'x' or 'X');
                bool ok = hex
                    ? int.TryParse(body.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code)
                    : int.TryParse(body.AsSpan(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out code);
                return ok && code is > 0 and <= 0x10FFFF and not (>= 0xD800 and <= 0xDFFF) ? char.ConvertFromUtf32(code) : m.Value;
            }

            return NamedEntities.TryGetValue(body, out string? value) ? value : m.Value;
        });

    [GeneratedRegex(@"</?[a-zA-Z][a-zA-Z0-9:-]*(\s[^<>]*)?/?>")]
    private static partial Regex HtmlTagRegex();

    [GeneratedRegex(@"<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex CommentRegex();

    [GeneratedRegex(@"<(script|style|head|title|noscript)\b.*?</\1\s*>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex ScriptStyleRegex();

    [GeneratedRegex(@"<\s*br\s*/?\s*>", RegexOptions.IgnoreCase)]
    private static partial Regex BrRegex();

    [GeneratedRegex(@"<\s*(/p|/div|/li|/tr|/h[1-6]|/blockquote|/pre|/table|/ul|/ol|p|div|li|tr|h[1-6])\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex BlockBreakRegex();

    [GeneratedRegex(@"</t[dh]\s*>", RegexOptions.IgnoreCase)]
    private static partial Regex CellRegex();

    [GeneratedRegex(@"&(#\d{1,7}|#[xX][0-9a-fA-F]{1,6}|[a-zA-Z]{2,8});")]
    private static partial Regex EntityRegex();

    [GeneratedRegex(@"[ \t]{2,}")]
    private static partial Regex MultiSpaceRegex();

}
