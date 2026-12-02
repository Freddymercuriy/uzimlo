using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace UzImlo.Core.Documents;

/// <summary>
/// Minimal .docx support without third-party code: reads the text of the main document part
/// (paragraphs, tabs, line breaks, tables, fields' results; deleted revisions and field codes are
/// skipped) and writes a valid WordprocessingML package with one paragraph per line.
/// </summary>
public static class DocxFormat
{
    private const string W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private const string Mc = "http://schemas.openxmlformats.org/markup-compatibility/2006";

    /// <summary>Reads the body text of a .docx package; paragraphs are separated by <c>\n</c>.</summary>
    public static string Read(Stream stream)
    {
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
        var entry = zip.GetEntry("word/document.xml")
            ?? zip.Entries.FirstOrDefault(e => e.FullName.EndsWith("/document.xml", StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidDataException("The .docx package has no word/document.xml.");
        using var xml = XmlReader.Create(entry.Open(), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, IgnoreComments = true });
        var sb = new StringBuilder();
        bool inBody = false, inText = false, cellStarted = false;
        int skipDepth = -1;
        while (xml.Read())
        {
            if (skipDepth >= 0)
            {
                if (xml.NodeType == XmlNodeType.EndElement && xml.Depth == skipDepth)
                {
                    skipDepth = -1;
                }

                continue;
            }

            switch (xml.NodeType)
            {
                case XmlNodeType.Element when xml.NamespaceURI == Mc && xml.LocalName == "Fallback":
                    SkipElement(xml, ref skipDepth); // duplicate of mc:Choice
                    break;
                case XmlNodeType.Element when xml.NamespaceURI == W:
                    switch (xml.LocalName)
                    {
                        case "body":
                            inBody = true;
                            break;
                        case "t" when inBody && !xml.IsEmptyElement:
                            inText = true;
                            break;
                        case "tab" when inBody:
                            sb.Append('\t');
                            break;
                        case "br" or "cr" when inBody:
                            sb.Append('\n');
                            break;
                        case "noBreakHyphen" when inBody:
                            sb.Append('-');
                            break;
                        case "tc" when inBody:
                            cellStarted = true;
                            break;
                        case "delText" or "instrText" or "del" or "moveFrom" or "sectPr":
                            SkipElement(xml, ref skipDepth); // deleted revisions, field codes
                            break;
                    }

                    break;
                case XmlNodeType.Text or XmlNodeType.SignificantWhitespace or XmlNodeType.Whitespace or XmlNodeType.CDATA when inText:
                    sb.Append(xml.Value);
                    break;
                case XmlNodeType.EndElement when xml.NamespaceURI == W && inBody:
                    switch (xml.LocalName)
                    {
                        case "t":
                            inText = false;
                            break;
                        case "p":
                            sb.Append('\n');
                            break;
                        case "tc" when cellStarted && sb.Length > 0 && sb[^1] == '\n':
                            sb[^1] = '\t'; // cells of a row are tab-separated
                            break;
                        case "tr":
                            if (sb.Length > 0 && sb[^1] == '\t')
                            {
                                sb[^1] = '\n';
                            }

                            cellStarted = false;
                            break;
                        case "body":
                            inBody = false;
                            break;
                    }

                    break;
            }
        }

        return sb.ToString().TrimEnd('\n');
    }

    /// <summary>Writes <paramref name="text"/> as a .docx package (one paragraph per line, tabs kept).</summary>
    public static void Write(Stream stream, string text, SaveOptions options)
    {
        using var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true);
        Add(zip, "[Content_Types].xml", """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/><Override PartName="/word/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.styles+xml"/></Types>
            """);
        Add(zip, "_rels/.rels", """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="word/document.xml"/></Relationships>
            """);
        Add(zip, "word/_rels/document.xml.rels", """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/></Relationships>
            """);
        string font = SecurityElementEscape(options.FontFamily);
        string halfPoints = ((int)Math.Round(options.FontSize * 2)).ToString(CultureInfo.InvariantCulture);
        Add(zip, "word/styles.xml", $"""
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <w:styles xmlns:w="{W}"><w:docDefaults><w:rPrDefault><w:rPr><w:rFonts w:ascii="{font}" w:hAnsi="{font}" w:cs="{font}" w:eastAsia="{font}"/><w:sz w:val="{halfPoints}"/><w:szCs w:val="{halfPoints}"/><w:lang w:val="uz-Latn-UZ"/></w:rPr></w:rPrDefault><w:pPrDefault><w:pPr><w:spacing w:after="0" w:line="276" w:lineRule="auto"/></w:pPr></w:pPrDefault></w:docDefaults><w:style w:type="paragraph" w:default="1" w:styleId="Normal"><w:name w:val="Normal"/><w:qFormat/></w:style></w:styles>
            """);

        var body = new StringBuilder();
        body.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
        body.Append("<w:document xmlns:w=\"").Append(W).Append("\"><w:body>");
        foreach (string line in text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
        {
            body.Append("<w:p>");
            if (line.Length > 0)
            {
                body.Append("<w:r>");
                string[] parts = line.Split('\t');
                for (int i = 0; i < parts.Length; i++)
                {
                    if (i > 0)
                    {
                        body.Append("<w:tab/>");
                    }

                    if (parts[i].Length > 0)
                    {
                        body.Append("<w:t xml:space=\"preserve\">").Append(SecurityElementEscape(parts[i])).Append("</w:t>");
                    }
                }

                body.Append("</w:r>");
            }

            body.Append("</w:p>");
        }

        body.Append("<w:sectPr><w:pgSz w:w=\"11906\" w:h=\"16838\"/><w:pgMar w:top=\"1134\" w:right=\"850\" w:bottom=\"1134\" w:left=\"1701\" w:header=\"708\" w:footer=\"708\" w:gutter=\"0\"/></w:sectPr>");
        body.Append("</w:body></w:document>");
        Add(zip, "word/document.xml", body.ToString());
    }

    private static void SkipElement(XmlReader xml, ref int skipDepth)
    {
        if (!xml.IsEmptyElement)
        {
            skipDepth = xml.Depth;
        }
    }

    private static void Add(ZipArchive zip, string name, string content)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        using var w = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        w.Write(content.Trim());
    }

    /// <summary>Escapes XML special characters and drops characters XML 1.0 cannot carry.</summary>
    private static string SecurityElementEscape(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (char c in s)
        {
            switch (c)
            {
                case '<': sb.Append("&lt;"); break;
                case '>': sb.Append("&gt;"); break;
                case '&': sb.Append("&amp;"); break;
                case '"': sb.Append("&quot;"); break;
                default:
                    if (c >= 0x20 || c == '\t')
                    {
                        sb.Append(c);
                    }

                    break;
            }
        }

        return sb.ToString();
    }
}
