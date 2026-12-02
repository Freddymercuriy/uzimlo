using Avalonia;
using Avalonia.Media;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;
using UzImlo.Core.Checking;

namespace UzImlo.App.Editor;

/// <summary>
/// Draws wavy underlines under issues (F-02): red for spelling, purple for mixed-script letters,
/// blue for notices (apostrophes, old alphabet). Pure overlay: the document is never modified.
/// Issues are shifted immediately when the text is edited (an edit inside an issue removes it), so
/// underlines stay on their words while the next background check is pending.
/// </summary>
public sealed class SpellingRenderer : IBackgroundRenderer
{
    private const double Thickness = 1.25;
    private IPen _spellingPen = NewPen(Color.FromRgb(0xD9, 0x2D, 0x20));
    private IPen _homoglyphPen = NewPen(Color.FromRgb(0x8E, 0x44, 0xAD));
    private IPen _noticePen = NewPen(Color.FromRgb(0x1C, 0x71, 0xD8));

    private List<Issue> _issues = [];

    /// <inheritdoc />
    public KnownLayer Layer => KnownLayer.Selection;

    /// <summary>Number of issues currently drawn.</summary>
    public int Count => _issues.Count;

    /// <summary>The issues currently drawn, in document order.</summary>
    public IReadOnlyList<Issue> Issues => _issues;

    /// <summary>Sets the colours of the three kinds of marks (theme change); null keeps the current one.</summary>
    public void SetColors(IBrush? spelling, IBrush? homoglyph, IBrush? notice)
    {
        _spellingPen = spelling is null ? _spellingPen : NewPen(spelling);
        _homoglyphPen = homoglyph is null ? _homoglyphPen : NewPen(homoglyph);
        _noticePen = notice is null ? _noticePen : NewPen(notice);
    }

    /// <summary>Replaces the issues to draw (UI thread); invalidate the layer afterwards.</summary>
    public void SetIssues(IReadOnlyList<Issue> issues) => _issues = [.. issues];

    /// <summary>Moves the issues after an edit; drops those the edit touched.</summary>
    public void OnDocumentChanged(DocumentChangeEventArgs e)
    {
        int end = e.Offset + e.RemovalLength;
        int delta = e.InsertionLength - e.RemovalLength;
        string inserted = e.RemovalLength == 0 ? e.InsertedText.Text : string.Empty;
        bool joinsAfter = inserted.Length > 0 && IsWordChar(inserted[0]);
        bool joinsBefore = inserted.Length > 0 && IsWordChar(inserted[^1]);
        var kept = new List<Issue>(_issues.Count);
        foreach (var i in _issues)
        {
            // An edit inside a word, or text that joins it (a letter typed at its edge), drops the
            // underline until the word is checked again; anything else just moves it.
            if (i.End < e.Offset || (e.RemovalLength == 0 && i.End == e.Offset && !joinsAfter))
            {
                kept.Add(i);
            }
            else if (i.Start > end || (e.RemovalLength == 0 && i.Start == e.Offset && !joinsBefore))
            {
                kept.Add(i with { Start = i.Start + delta });
            }
        }

        _issues = kept;
    }

    /// <summary>The issue covering <paramref name="offset"/> (its end included), if any.</summary>
    public Issue? IssueAt(int offset)
    {
        int i = FirstEndingAtOrAfter(offset);
        return i < _issues.Count && _issues[i].Start <= offset ? _issues[i] : null;
    }

    /// <inheritdoc />
    public void Draw(TextView textView, DrawingContext drawingContext)
    {
        if (_issues.Count == 0 || !textView.VisualLinesValid || textView.VisualLines.Count == 0)
        {
            return;
        }

        int viewStart = textView.VisualLines[0].FirstDocumentLine.Offset;
        int viewEnd = textView.VisualLines[^1].LastDocumentLine.EndOffset;
        int docLength = textView.Document?.TextLength ?? 0;
        for (int k = FirstEndingAtOrAfter(viewStart); k < _issues.Count; k++)
        {
            var issue = _issues[k];
            if (issue.Start > viewEnd)
            {
                break;
            }

            if (issue.End > docLength)
            {
                continue;
            }

            var pen = issue.Kind switch
            {
                IssueKind.Spelling => _spellingPen,
                IssueKind.Homoglyph => _homoglyphPen,
                _ => _noticePen,
            };
            var segment = new TextSegment { StartOffset = issue.Start, Length = issue.Length };
            foreach (var rect in BackgroundGeometryBuilder.GetRectsForSegment(textView, segment))
            {
                DrawWave(drawingContext, pen, rect.BottomLeft, rect.Right);
            }
        }
    }

    private static Pen NewPen(Color color) => NewPen(new SolidColorBrush(color));

    private static Pen NewPen(IBrush brush) => new(brush, Thickness, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);

    private static bool IsWordChar(char c) =>
        char.IsLetterOrDigit(c) || c is '-' or '\'' or '`' or '\u2018' or '\u2019' or '\u02BB' or '\u02BC';

    private int FirstEndingAtOrAfter(int offset)
    {
        int lo = 0, hi = _issues.Count;
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            if (_issues[mid].End < offset)
            {
                lo = mid + 1;
            }
            else
            {
                hi = mid;
            }
        }

        return lo;
    }

    private static void DrawWave(DrawingContext dc, IPen pen, Point start, double right)
    {
        const double step = 2.0;
        const double amplitude = 1.6;
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            double y = start.Y - 1;
            ctx.BeginFigure(new Point(start.X, y), isFilled: false);
            bool up = true;
            for (double x = start.X + step; x <= right + 0.01; x += step)
            {
                ctx.LineTo(new Point(x, up ? y - amplitude : y));
                up = !up;
            }

            ctx.EndFigure(isClosed: false);
        }

        dc.DrawGeometry(null, pen, geometry);
    }
}
