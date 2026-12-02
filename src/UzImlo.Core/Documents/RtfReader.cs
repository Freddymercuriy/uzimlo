using System.Globalization;
using System.Text;

namespace UzImlo.Core.Documents;

/// <summary>
/// Extracts plain text from RTF (F-19): paragraphs, line breaks, tabs, table cells, Unicode escapes
/// (<c>\uN</c> with <c>\ucN</c> fallbacks), <c>\'hh</c> bytes decoded with the code page of the current
/// font's charset (e.g. 204 → Windows-1251) or of <c>\ansicpg</c>. Ignorable destinations, font and
/// colour tables, pictures, objects, headers, footers, footnotes and field instructions are skipped.
/// </summary>
public static class RtfReader
{
    private static readonly HashSet<string> SkippedDestinations = new(StringComparer.Ordinal)
    {
        "fonttbl", "colortbl", "stylesheet", "info", "pict", "object", "header", "headerl", "headerr", "headerf",
        "footer", "footerl", "footerr", "footerf", "footnote", "fldinst", "themedata", "colorschememapping",
        "datastore", "latentstyles", "listtable", "listoverridetable", "rsidtbl", "generator", "xmlnstbl",
        "mmathPr", "filetbl", "revtbl", "pgdsctbl", "bkmkstart", "bkmkend", "nonshppict", "shppict", "comment",
    };

    static RtfReader() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    /// <summary>Converts RTF source (read as Latin-1 so that every byte is one char) to text.</summary>
    public static string ToText(string rtf)
    {
        var p = new Parser(rtf);
        p.Run();
        return p.Result;
    }

    private sealed class Parser
    {
        private readonly string _s;
        private readonly StringBuilder _out = new();
        private readonly List<byte> _bytes = [];
        private readonly Dictionary<int, int> _fontCodePages = [];
        private readonly Stack<State> _stack = new();
        private State _state = new(Skip: false, Uc: 1, Font: -1, InFontTable: false);
        private int _defaultCodePage = 1252;
        private int _pendingSkip;
        private int _i;
        private int _fontNumber = -1;

        public Parser(string s) => _s = s;

        public string Result => _out.ToString().Replace("\r", string.Empty, StringComparison.Ordinal).TrimEnd('\n');

        public void Run()
        {
            while (_i < _s.Length)
            {
                char c = _s[_i];
                switch (c)
                {
                    case '{':
                        Flush();
                        _stack.Push(_state);
                        _i++;
                        break;
                    case '}':
                        Flush();
                        if (_state.InFontTable && !(_stack.Count > 0 && _stack.Peek().InFontTable))
                        {
                            _fontNumber = -1;
                        }

                        _state = _stack.Count > 0 ? _stack.Pop() : _state;
                        _i++;
                        break;
                    case '\\':
                        ControlWord();
                        break;
                    case '\r' or '\n':
                        _i++;
                        break;
                    default:
                        if (_pendingSkip > 0)
                        {
                            _pendingSkip--;
                        }
                        else if (!_state.Skip && c >= 0x80)
                        {
                            _bytes.Add((byte)c); // raw 8-bit text: a byte of the current code page
                        }
                        else if (!_state.Skip)
                        {
                            Flush();
                            _out.Append(c);
                        }

                        _i++;
                        break;
                }
            }

            Flush();
        }

        private void ControlWord()
        {
            _i++; // backslash
            if (_i >= _s.Length)
            {
                return;
            }

            char c = _s[_i];
            if (!char.IsAsciiLetter(c))
            {
                _i++;
                ControlSymbol(c);
                return;
            }

            int start = _i;
            while (_i < _s.Length && char.IsAsciiLetter(_s[_i]))
            {
                _i++;
            }

            string word = _s[start.._i];
            int? param = null;
            int numStart = _i;
            if (_i < _s.Length && (_s[_i] == '-' || char.IsAsciiDigit(_s[_i])))
            {
                _i++;
                while (_i < _s.Length && char.IsAsciiDigit(_s[_i]))
                {
                    _i++;
                }

                if (int.TryParse(_s.AsSpan(numStart, _i - numStart), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int n))
                {
                    param = n;
                }
            }

            if (_i < _s.Length && _s[_i] == ' ')
            {
                _i++; // the delimiter space belongs to the control word
            }

            Apply(word, param);
        }

        private void ControlSymbol(char c)
        {
            switch (c)
            {
                case '\'':
                    if (_i + 2 <= _s.Length && byte.TryParse(_s.AsSpan(_i, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte b))
                    {
                        _i += 2;
                        if (_pendingSkip > 0)
                        {
                            _pendingSkip--;
                        }
                        else if (!_state.Skip)
                        {
                            _bytes.Add(b);
                        }
                    }

                    break;
                case '*':
                    _state = _state with { Skip = true }; // ignorable destination we do not know
                    break;
                case '~':
                    Emit("\u00A0");
                    break;
                case '_':
                    Emit("-");
                    break;
                case '-':
                    break; // optional hyphen
                case '\\' or '{' or '}':
                    Emit(c.ToString());
                    break;
                case '\r' or '\n':
                    Emit("\n"); // \<newline> = \par
                    break;
            }
        }

        private void Apply(string word, int? param)
        {
            if (SkippedDestinations.Contains(word))
            {
                // The font table is skipped as text but read for each font's charset.
                _state = _state with { Skip = true, InFontTable = word == "fonttbl" };
                return;
            }

            switch (word)
            {
                case "ansicpg" when param is int cp:
                    _defaultCodePage = cp;
                    break;
                case "f" when param is int f:
                    if (_state.InFontTable)
                    {
                        _fontNumber = f;
                    }
                    else
                    {
                        Flush();
                        _state = _state with { Font = f };
                    }

                    break;
                case "fcharset" when param is int charset && _state.InFontTable && _fontNumber >= 0:
                    if (CodePageOfCharset(charset) is int fontCp)
                    {
                        _fontCodePages[_fontNumber] = fontCp;
                    }

                    break;
                case "uc" when param is int uc:
                    _state = _state with { Uc = uc };
                    break;
                case "u" when param is int u:
                    Emit(((char)(u < 0 ? u + 65536 : u)).ToString());
                    _pendingSkip = _state.Uc;
                    break;
                case "par" or "line" or "sect" or "page" or "row":
                    Emit("\n");
                    break;
                case "tab" or "cell":
                    Emit("\t");
                    break;
                case "emdash":
                    Emit("—");
                    break;
                case "endash":
                    Emit("–");
                    break;
                case "bullet":
                    Emit("•");
                    break;
                case "lquote":
                    Emit("‘");
                    break;
                case "rquote":
                    Emit("’");
                    break;
                case "ldblquote":
                    Emit("“");
                    break;
                case "rdblquote":
                    Emit("”");
                    break;
                case "bin" when param is int length:
                    _i = Math.Min(_s.Length, _i + Math.Max(0, length));
                    break;
            }
        }

        private void Emit(string text)
        {
            if (_state.Skip)
            {
                return;
            }

            Flush();
            _out.Append(text);
        }

        private void Flush()
        {
            if (_bytes.Count == 0)
            {
                return;
            }

            int cp = _state.Font >= 0 && _fontCodePages.TryGetValue(_state.Font, out int fcp) ? fcp : _defaultCodePage;
            Encoding enc;
            try
            {
                enc = Encoding.GetEncoding(cp);
            }
            catch (ArgumentException)
            {
                enc = Encoding.GetEncoding(1252);
            }
            catch (NotSupportedException)
            {
                enc = Encoding.GetEncoding(1252);
            }

            _out.Append(enc.GetString([.. _bytes]));
            _bytes.Clear();
        }

        private static int? CodePageOfCharset(int charset) => charset switch
        {
            0 => 1252,
            128 => 932,
            129 => 949,
            134 => 936,
            136 => 950,
            161 => 1253,
            162 => 1254,
            163 => 1258,
            177 => 1255,
            178 => 1256,
            186 => 1257,
            204 => 1251,
            222 => 874,
            238 => 1250,
            _ => null,
        };

        private readonly record struct State(bool Skip, int Uc, int Font, bool InFontTable);
    }
}
