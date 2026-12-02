using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace UzImlo.App.Controls;

/// <summary>
/// A vector icon drawn from geometry designed on a 20 × 20 grid (<c>Styles/Icons.axaml</c>). Unlike
/// <c>PathIcon</c> it keeps the empty space of that grid, so a chevron stays a small chevron and
/// one-pixel strokes land on whole pixels at 100 % scale. The colour is the inherited text colour.
/// </summary>
public sealed class Icon : Control
{
    /// <summary>Size of the design grid.</summary>
    public const double Grid = 20;

    /// <summary>The geometry to draw.</summary>
    public static readonly StyledProperty<Geometry?> DataProperty =
        AvaloniaProperty.Register<Icon, Geometry?>(nameof(Data));

    /// <summary>The fill; inherited from the surrounding text colour.</summary>
    public static readonly StyledProperty<IBrush?> ForegroundProperty =
        TextElement.ForegroundProperty.AddOwner<Icon>();

    static Icon()
    {
        AffectsRender<Icon>(DataProperty, ForegroundProperty);
        IsHitTestVisibleProperty.OverrideDefaultValue<Icon>(false);
    }

    /// <summary>The geometry to draw.</summary>
    public Geometry? Data
    {
        get => GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    /// <summary>The fill.</summary>
    public IBrush? Foreground
    {
        get => GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    /// <inheritdoc />
    public override void Render(DrawingContext context)
    {
        if (Data is not { } data || Foreground is not { } brush)
        {
            return;
        }

        double scale = Math.Min(Bounds.Width, Bounds.Height) / Grid;
        using (context.PushTransform(Matrix.CreateScale(scale, scale)))
        {
            context.DrawGeometry(brush, null, data);
        }
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize) => new(Grid, Grid);
}
