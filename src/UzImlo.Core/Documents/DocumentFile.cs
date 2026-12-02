using System.Text;

namespace UzImlo.Core.Documents;

/// <summary>File formats UzImlo opens and saves (F-19).</summary>
public enum DocumentFormat
{
    /// <summary>Plain text (.txt): UTF-8, UTF-16 or Windows-1251 on input, UTF-8 on output.</summary>
    Text,

    /// <summary>Word document (.docx): text of the main body.</summary>
    Docx,

    /// <summary>Rich Text Format (.rtf): opened as text only.</summary>
    Rtf,
}

/// <summary>A document read from disk.</summary>
/// <param name="Text">The text, with <c>\n</c> line breaks.</param>
/// <param name="Format">The format it was read as.</param>
/// <param name="Encoding">For plain text: the encoding detected (utf-8, utf-16le, utf-16be, windows-1251).</param>
/// <param name="HadBom">For plain text: the file started with a byte-order mark.</param>
/// <param name="NewLine">The line break the file used (<c>\r\n</c> or <c>\n</c>).</param>
public sealed record LoadedDocument(string Text, DocumentFormat Format, string Encoding, bool HadBom, string NewLine);

/// <summary>Options for saving.</summary>
public sealed record SaveOptions
{
    /// <summary>Default options (UTF-8 with BOM, CRLF, Times New Roman 12 pt for .docx).</summary>
    public static readonly SaveOptions Default = new();

    /// <summary>Write a UTF-8 byte-order mark in .txt files (old Notepad needs it).</summary>
    public bool Utf8Bom { get; init; } = true;

    /// <summary>Line break for .txt files.</summary>
    public string NewLine { get; init; } = "\r\n";

    /// <summary>Font family for .docx.</summary>
    public string FontFamily { get; init; } = "Times New Roman";

    /// <summary>Font size in points for .docx.</summary>
    public double FontSize { get; init; } = 12;
}

/// <summary>Opens and saves .txt, .docx and .rtf files (F-19). No OS dependencies.</summary>
public static class DocumentFile
{
    /// <summary>Extensions offered in open dialogs.</summary>
    public static readonly string[] OpenExtensions = [".txt", ".docx", ".rtf"];

    /// <summary>Extensions offered in save dialogs.</summary>
    public static readonly string[] SaveExtensions = [".txt", ".docx"];

    /// <summary>The format implied by a file name (.docx, .rtf, anything else = text).</summary>
    public static DocumentFormat FormatOf(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".docx" => DocumentFormat.Docx,
        ".rtf" => DocumentFormat.Rtf,
        _ => DocumentFormat.Text,
    };

    /// <summary>Reads a file; the content decides when the extension is misleading (RTF saved as .doc …).</summary>
    public static LoadedDocument Open(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        return Read(bytes, FormatOf(path));
    }

    /// <summary>Reads a document from bytes.</summary>
    public static LoadedDocument Read(byte[] bytes, DocumentFormat hint)
    {
        if (IsZip(bytes))
        {
            using var ms = new MemoryStream(bytes, writable: false);
            string docx = DocxFormat.Read(ms);
            return new LoadedDocument(docx, DocumentFormat.Docx, "utf-8", false, "\n");
        }

        if (StartsWith(bytes, "{\\rtf"))
        {
            string rtf = RtfReader.ToText(Encoding.Latin1.GetString(bytes));
            return new LoadedDocument(rtf, DocumentFormat.Rtf, "rtf", false, "\n");
        }

        if (hint == DocumentFormat.Docx)
        {
            throw new InvalidDataException("The file is not a .docx document.");
        }

        var (text, encoding, bom) = TextCodec.Decode(bytes);
        string newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        text = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        return new LoadedDocument(text, DocumentFormat.Text, encoding, bom, newline);
    }

    /// <summary>Saves <paramref name="text"/> as .txt (UTF-8) or .docx, by the file's extension.</summary>
    public static void Save(string path, string text, SaveOptions? options = null)
    {
        options ??= SaveOptions.Default;
        string temp = path + ".uzimlo-tmp";
        using (var stream = File.Create(temp))
        {
            Write(stream, text, FormatOf(path), options);
        }

        File.Move(temp, path, overwrite: true); // never leave a half-written file in place
    }

    /// <summary>Writes a document to a stream.</summary>
    public static void Write(Stream stream, string text, DocumentFormat format, SaveOptions? options = null)
    {
        options ??= SaveOptions.Default;
        switch (format)
        {
            case DocumentFormat.Docx:
                DocxFormat.Write(stream, text, options);
                break;
            case DocumentFormat.Rtf:
                throw new NotSupportedException("UzImlo saves .txt and .docx; RTF files are opened as text.");
            default:
                string normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", options.NewLine, StringComparison.Ordinal);
                var utf8 = new UTF8Encoding(options.Utf8Bom);
                byte[] preamble = utf8.GetPreamble();
                stream.Write(preamble);
                stream.Write(utf8.GetBytes(normalized));
                break;
        }
    }

    private static bool IsZip(byte[] b) => b.Length > 4 && b[0] == 'P' && b[1] == 'K' && b[2] == 3 && b[3] == 4;

    private static bool StartsWith(byte[] b, string ascii)
    {
        int skip = b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF ? 3 : 0;
        if (b.Length < skip + ascii.Length)
        {
            return false;
        }

        for (int i = 0; i < ascii.Length; i++)
        {
            if (b[skip + i] != ascii[i])
            {
                return false;
            }
        }

        return true;
    }
}

/// <summary>Decodes plain-text files: BOM, strict UTF-8, BOM-less UTF-16, else Windows-1251.</summary>
public static class TextCodec
{
    static TextCodec() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    /// <summary>Windows-1251 (Cyrillic), the usual legacy encoding of Uzbek text files.</summary>
    public static Encoding Windows1251 => Encoding.GetEncoding(1251);

    /// <summary>Decodes <paramref name="bytes"/>; returns the text, the encoding name and whether a BOM was present.</summary>
    public static (string Text, string Encoding, bool Bom) Decode(byte[] bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            return (new UTF8Encoding(false).GetString(bytes, 3, bytes.Length - 3), "utf-8", true);
        }

        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
        {
            return (Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2), "utf-16le", true);
        }

        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
        {
            return (Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2), "utf-16be", true);
        }

        if (LooksLikeUtf16(bytes, littleEndian: true))
        {
            return (Encoding.Unicode.GetString(bytes), "utf-16le", false);
        }

        if (LooksLikeUtf16(bytes, littleEndian: false))
        {
            return (Encoding.BigEndianUnicode.GetString(bytes), "utf-16be", false);
        }

        try
        {
            return (new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes), "utf-8", false);
        }
        catch (DecoderFallbackException)
        {
            return (Windows1251.GetString(bytes), "windows-1251", false);
        }
    }

    private static bool LooksLikeUtf16(byte[] b, bool littleEndian)
    {
        if (b.Length < 4 || b.Length % 2 != 0)
        {
            return false;
        }

        // Text in UTF-16 has many zero high bytes (ASCII) or a constant high byte 0x04 (Cyrillic).
        int n = Math.Min(b.Length, 4096) / 2, zeros = 0, cyr = 0;
        for (int i = 0; i < n; i++)
        {
            byte hi = littleEndian ? b[(2 * i) + 1] : b[2 * i];
            byte lo = littleEndian ? b[2 * i] : b[(2 * i) + 1];
            if (hi == 0 && lo != 0)
            {
                zeros++;
            }
            else if (hi == 0x04)
            {
                cyr++;
            }
        }

        return zeros + cyr > n * 0.6 && zeros > 0;
    }
}
