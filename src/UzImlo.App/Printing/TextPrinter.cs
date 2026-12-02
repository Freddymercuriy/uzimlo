using System.Drawing;
using System.Drawing.Printing;
using System.Globalization;
using System.Runtime.Versioning;

namespace UzImlo.App.Printing;

/// <summary>
/// Prints plain text on Windows through GDI+ (F-01): word-wrapped pages within the printer's
/// margins, page number in the footer. Can print to a file (CI smoke test with a virtual printer).
/// </summary>
[SupportedOSPlatform("windows")]
public static class TextPrinter
{
    /// <summary>Installed printers.</summary>
    public static IReadOnlyList<string> Printers() => PrinterSettings.InstalledPrinters.Cast<string>().ToList();

    /// <summary>The default printer, if any.</summary>
    public static string? DefaultPrinter()
    {
        var s = new PrinterSettings();
        return s.IsValid ? s.PrinterName : null;
    }

    /// <summary>Prints <paramref name="text"/>; returns the number of pages.</summary>
    public static int Print(string text, string title, string printer, int copies, string fontFamily, float fontSizePoints, string? toFile = null)
    {
        using var document = new PrintDocument { DocumentName = title, PrintController = new StandardPrintController() };
        document.PrinterSettings.PrinterName = printer;
        document.PrinterSettings.Copies = (short)Math.Clamp(copies, 1, 99);
        if (toFile is not null)
        {
            document.PrinterSettings.PrintToFile = true;
            document.PrinterSettings.PrintFileName = toFile;
        }

        if (!document.PrinterSettings.IsValid)
        {
            throw new InvalidOperationException($"Printer not available: {printer}");
        }

        string body = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\t", "    ", StringComparison.Ordinal);
        using var font = new Font(fontFamily, fontSizePoints, GraphicsUnit.Point);
        using var footerFont = new Font(fontFamily, Math.Max(7, fontSizePoints - 3), GraphicsUnit.Point);
        using var format = new StringFormat(StringFormatFlags.LineLimit) { Trimming = StringTrimming.Word };
        using var footerFormat = new StringFormat { Alignment = StringAlignment.Center };
        int position = 0, pages = 0;
        document.BeginPrint += (_, _) =>
        {
            position = 0;
            pages = 0;
        };
        document.PrintPage += (_, e) =>
        {
            var g = e.Graphics!;
            var area = e.MarginBounds;
            var footer = new RectangleF(area.Left, area.Bottom + (footerFont.GetHeight(g) / 2), area.Width, footerFont.GetHeight(g) * 1.5f);
            if (body.Length == 0)
            {
                e.HasMorePages = false;
                pages = 1;
                return;
            }

            // Measure at most a page's worth of text (measuring the whole remainder is quadratic).
            string chunk = body.Substring(position, Math.Min(12_000, body.Length - position));
            g.MeasureString(chunk, font, area.Size, format, out int fitted, out int _);
            fitted = Math.Max(1, fitted);
            g.DrawString(chunk[..fitted], font, Brushes.Black, area, format);
            pages++;
            g.DrawString(pages.ToString(CultureInfo.InvariantCulture), footerFont, Brushes.Gray, footer, footerFormat);
            position += fitted;
            e.HasMorePages = position < body.Length;
        };
        document.Print();
        return pages;
    }
}
