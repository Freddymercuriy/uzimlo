using Avalonia;
using Avalonia.Media;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;
using UzImlo.Core.Checking;

namespace UzImlo.App.Editor;

/// <summary>
/// Draws red wavy underlines under misspelled words (F-02). Pure overlay: the document is never
/// modified. Homoglyph and old-alphabet issues are drawn in other colours.
/// </summary>
public sealed class SpellingRenderer : IBackgroundRenderer
{
    private static readonly IPen SpellingPen = new Pen(new SolidColorBrush(Color.FromRgb(0xE0, 0x1B, 0x24)), 1.2);
    private static readonly IPen HomoglyphPen = new Pen(new SolidColorBrush(Color.FromRgb(0x8E, 0x44, 0xAD)), 1.2);
    private static readonly IPen NoticePen = new Pen(new SolidColorBrush(Color.FromRgb(0x1C, 0x71, 0xD8)), 1.2);

    private IReadOnlyList<Issue> _issues = [];

    /// <inheritdoc />
    public KnownLayer Layer => KnownLayer.Selection;

    /// <summary>Number of issues currently drawn.</summary>
    public int Count => _issues.Count;

    /// <summary>Replaces the issues to draw (UI thread); call <see cref="TextView.InvalidateLayer"/> afterwards.</summary>
    public void SetIssues(IReadOnlyList<Issue> issues) => _issues = issues;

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

        foreach (var issue in _issues)
        {
            if (issue.End < viewStart || issue.Start > viewEnd || issue.End > docLength)
            {
                continue;
            }

            var pen = issue.Kind switch
            {
                IssueKind.Spelling => SpellingPen,
                IssueKind.Homoglyph => HomoglyphPen,
                _ => NoticePen,
            };
            var segment = new TextSegment { StartOffset = issue.Start, Length = issue.Length };
            foreach (var rect in BackgroundGeometryBuilder.GetRectsForSegment(textView, segment))
            {
                DrawWave(drawingContext, pen, rect.BottomLeft, rect.Right);
            }
        }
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
