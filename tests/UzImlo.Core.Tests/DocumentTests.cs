using System.Diagnostics;
using System.Text;
using UzImlo.Core.Documents;

namespace UzImlo.Core.Tests;

public sealed class DocumentTests
{
    private static readonly string[] SampleLines =
    [
        "Oʻzbekiston Respublikasi Konstitutsiyasi.",
        "Бу китоб жуда яхши, қўшиқ ҳам ғалати.",
        "Ikkinchi qator: qalin va qiya soʻzlar.",
        "Bir\tIkki",
        "Уч\tТўрт",
        "Oxirgi xatboshi — tire va «qoʻshtirnoq».",
    ];

    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "fixtures", "documents", name);

    private static string[] Lines(string text) => text.Split('\n').Select(l => l.TrimEnd()).Where(l => l.Length > 0).ToArray();

    [Theory]
    [InlineData("libreoffice.docx", DocumentFormat.Docx)]
    [InlineData("libreoffice.rtf", DocumentFormat.Rtf)]
    public void ReadsDocumentsWrittenByAnOfficeSuite(string file, DocumentFormat format)
    {
        var doc = DocumentFile.Open(Fixture(file));
        Assert.Equal(format, doc.Format);
        Assert.Equal(SampleLines, Lines(doc.Text));
    }

    [Fact]
    public void ReadsLegacyRtfWithCyrillicCharsetAndUnicodeEscapes()
    {
        var doc = DocumentFile.Open(Fixture("legacy-1251.rtf"));
        Assert.Equal(["Бу китоб", "Latin été\tend", "link text", "қҳ"], Lines(doc.Text));
    }

    [Fact]
    public void DetectsWindows1251()
    {
        var doc = DocumentFile.Open(Fixture("cp1251.txt"));
        Assert.Equal("windows-1251", doc.Encoding);
        Assert.Equal("Бу китоб жуда яхши.\nЎзбекистон\n", doc.Text);
        Assert.Equal("\r\n", doc.NewLine);
    }

    [Fact]
    public void DetectsUtf16WithoutBom()
    {
        var doc = DocumentFile.Open(Fixture("utf16le-nobom.txt"));
        Assert.Equal("utf-16le", doc.Encoding);
        Assert.Equal("Oʻzbek tili. Ўзбек тили.\n", doc.Text);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DecodesUtf8WithAndWithoutBom(bool bom)
    {
        byte[] bytes = new UTF8Encoding(bom).GetPreamble().Concat(Encoding.UTF8.GetBytes("Qoʻshiq — қўшиқ")).ToArray();
        var doc = DocumentFile.Read(bytes, DocumentFormat.Text);
        Assert.Equal(("Qoʻshiq — қўшиқ", "utf-8", bom), (doc.Text, doc.Encoding, doc.HadBom));
    }

    [Fact]
    public void DocxRoundTrip()
    {
        const string text = "Birinchi qator\tustun <a> & \"b\"\n\nБу китоб\nOxirgi";
        using var ms = new MemoryStream();
        DocumentFile.Write(ms, text, DocumentFormat.Docx);
        ms.Position = 0;
        var doc = DocumentFile.Read(ms.ToArray(), DocumentFormat.Docx);
        Assert.Equal(text, doc.Text);
    }

    [Fact]
    public void ContentDecidesTheFormat()
    {
        using var ms = new MemoryStream();
        DocumentFile.Write(ms, "matn", DocumentFormat.Docx);
        Assert.Equal(DocumentFormat.Docx, DocumentFile.Read(ms.ToArray(), DocumentFormat.Text).Format);
        Assert.Equal(DocumentFormat.Rtf, DocumentFile.Read(Encoding.ASCII.GetBytes("{\\rtf1 hi\\par}"), DocumentFormat.Text).Format);
        Assert.Throws<InvalidDataException>(() => DocumentFile.Read(Encoding.ASCII.GetBytes("plain"), DocumentFormat.Docx));
    }

    [Fact]
    public void SavesTextAsUtf8WithBomAndCrlf()
    {
        string dir = Directory.CreateTempSubdirectory("uzimlo-doc").FullName;
        try
        {
            string path = Path.Combine(dir, "a.txt");
            DocumentFile.Save(path, "bir\nikki");
            Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }.Concat(Encoding.UTF8.GetBytes("bir\r\nikki")), File.ReadAllBytes(path));
            DocumentFile.Save(path, "uch", SaveOptions.Default with { Utf8Bom = false, NewLine = "\n" });
            Assert.Equal("uch", File.ReadAllText(path));
            Assert.Single(Directory.GetFiles(dir)); // no temporary file left behind
            Assert.Throws<NotSupportedException>(() => DocumentFile.Write(new MemoryStream(), "x", DocumentFormat.Rtf));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    /// <summary>The .docx UzImlo writes must open in a real office suite (skipped when LibreOffice is absent).</summary>
    [Fact]
    public void WrittenDocxOpensInLibreOffice()
    {
        string? soffice = new[] { "/usr/bin/soffice", "/usr/local/bin/soffice", @"C:\Program Files\LibreOffice\program\soffice.exe" }.FirstOrDefault(File.Exists);
        Assert.SkipWhen(soffice is null, "LibreOffice is not installed");
        string dir = Directory.CreateTempSubdirectory("uzimlo-lo").FullName;
        try
        {
            string text = string.Join("\n", SampleLines);
            DocumentFile.Save(Path.Combine(dir, "out.docx"), text);
            var psi = new ProcessStartInfo(soffice!, ["--headless", $"-env:UserInstallation=file://{dir}/profile", "--convert-to", "txt:Text (encoded):UTF8", "--outdir", dir, Path.Combine(dir, "out.docx")])
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            using (var p = Process.Start(psi)!)
            {
                Assert.True(p.WaitForExit(120_000), "LibreOffice timed out");
            }

            string converted = File.ReadAllText(Path.Combine(dir, "out.txt")).TrimStart('\uFEFF');
            Assert.Equal(SampleLines, Lines(converted.Replace("\r", string.Empty, StringComparison.Ordinal)));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }
}
