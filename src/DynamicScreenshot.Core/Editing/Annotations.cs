using System.Collections.Immutable;

namespace DynamicScreenshot.Core.Editing;

/// <summary>
/// Base type of every editor annotation. Annotations are immutable and stored in image pixel coordinates;
/// they stay separate from the screenshot pixels until export flattens them.
/// </summary>
public abstract record Annotation
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public abstract Annotation Offset(double dx, double dy);
}

public enum StrokeKind
{
    Pen,
    Highlighter,
}

public sealed record StrokeAnnotation(ImmutableArray<PointD> Points, ArgbColor Color, double Thickness, StrokeKind Kind) : Annotation
{
    public override StrokeAnnotation Offset(double dx, double dy) =>
        this with { Points = Points.Select(p => p.Offset(dx, dy)).ToImmutableArray() };
}

public enum LineKind
{
    Line,
    Arrow,
}

public sealed record LineAnnotation(PointD Start, PointD End, ArgbColor Color, double Thickness, LineKind Kind) : Annotation
{
    public bool Dashed { get; init; }

    /// <summary>Arrows only: draw a head at the start as well as the end.</summary>
    public bool DoubleHeaded { get; init; }

    public override LineAnnotation Offset(double dx, double dy) =>
        this with { Start = Start.Offset(dx, dy), End = End.Offset(dx, dy) };
}

public enum ShapeKind
{
    Rectangle,
    Ellipse,
}

public sealed record ShapeAnnotation(RectD Bounds, ArgbColor Color, double Thickness, ShapeKind Kind, bool Filled) : Annotation
{
    public bool Dashed { get; init; }

    public override ShapeAnnotation Offset(double dx, double dy) => this with { Bounds = Bounds.Offset(dx, dy) };
}

/// <summary>How text stands out from the screenshot behind it.</summary>
public enum TextStyle
{
    /// <summary>Colored text with a soft contrasting halo.</summary>
    Plain,

    /// <summary>Contrasting text on a rounded label in the chosen color.</summary>
    Label,

    /// <summary>Colored text with a bold contrasting outline.</summary>
    Outline,

    /// <summary>Colored text with a soft drop shadow.</summary>
    Shadow,
}

/// <summary>New text placed over the screenshot (not recognition of existing text).</summary>
public sealed record TextAnnotation(PointD Origin, string Text, ArgbColor Color, double FontSize, bool Bold, TextStyle Style) : Annotation
{
    public const string DefaultFont = "Segoe UI";

    public string FontFamily { get; init; } = DefaultFont;

    public bool Italic { get; init; }

    public bool HasBackground => Style == TextStyle.Label;

    public override TextAnnotation Offset(double dx, double dy) => this with { Origin = Origin.Offset(dx, dy) };
}

/// <summary>A numbered step marker (1, 2, 3…).</summary>
public sealed record StepAnnotation(PointD Center, int Number, ArgbColor Color, double Diameter) : Annotation
{
    public override StepAnnotation Offset(double dx, double dy) => this with { Center = Center.Offset(dx, dy) };
}

/// <summary>The symbols available as stickers.</summary>
public enum StampSymbol
{
    Check,
    Cross,
    Exclamation,
    Question,
    Star,
    Heart,
    ThumbsUp,
    ThumbsDown,
    Idea,
    Flag,
    Pin,
    Smile,
}

/// <summary>A round sticker with a symbol (check, cross, star, …).</summary>
public sealed record StampAnnotation(PointD Center, StampSymbol Symbol, ArgbColor Color, double Size) : Annotation
{
    public override StampAnnotation Offset(double dx, double dy) => this with { Center = Center.Offset(dx, dy) };
}

/// <summary>
/// Keeps an area bright and dims everything else. Several spotlights combine into one dimmed layer
/// with several bright areas; <see cref="Dim"/> is the darkening (0..1) outside them.
/// </summary>
public sealed record SpotlightAnnotation(RectD Bounds, ShapeKind Shape, double Dim) : Annotation
{
    public const double MinDim = 0.15;
    public const double MaxDim = 0.9;

    public override SpotlightAnnotation Offset(double dx, double dy) => this with { Bounds = Bounds.Offset(dx, dy) };
}

public enum ObscureMode
{
    Blur,
    Pixelate,
    Redact,
}

/// <summary>The outline a blur, pixelation or redaction covers.</summary>
public enum ObscureShape
{
    Rectangle,
    Ellipse,
    Brush,
}

/// <summary>
/// Blur, pixelate or solid redaction of an area: a rectangle, an ellipse inside <see cref="Bounds"/>, or a brush
/// stroke (<see cref="Stroke"/>, <see cref="BrushSize"/> wide). On export the original pixels under it are replaced.
/// </summary>
public sealed record ObscureAnnotation(RectD Bounds, ObscureMode Mode, int Strength, ArgbColor FillColor) : Annotation
{
    public const double MinBrushSize = 6;
    public const double MaxBrushSize = 160;

    public ObscureShape Shape { get; init; } = ObscureShape.Rectangle;

    /// <summary>The brush stroke's points (only for <see cref="ObscureShape.Brush"/>).</summary>
    public IReadOnlyList<PointD> Stroke { get; init; } = [];

    /// <summary>The brush's width (only for <see cref="ObscureShape.Brush"/>).</summary>
    public double BrushSize { get; init; } = 28;

    /// <summary>A brush stroke through the points, as wide as the brush; its bounds wrap the whole stroke.</summary>
    public static ObscureAnnotation Brushed(IReadOnlyList<PointD> stroke, double brushSize, ObscureMode mode, int strength, ArgbColor fill)
    {
        ArgumentNullException.ThrowIfNull(stroke);
        if (stroke.Count == 0)
        {
            throw new ArgumentException("A brush stroke needs at least one point.", nameof(stroke));
        }

        double size = Math.Clamp(brushSize, MinBrushSize, MaxBrushSize);
        double r = size / 2;
        double left = stroke.Min(p => p.X) - r, top = stroke.Min(p => p.Y) - r;
        double right = stroke.Max(p => p.X) + r, bottom = stroke.Max(p => p.Y) + r;
        return new ObscureAnnotation(new RectD(left, top, right - left, bottom - top), mode, strength, fill)
        {
            Shape = ObscureShape.Brush,
            Stroke = stroke.ToArray(),
            BrushSize = size,
        };
    }

    public override ObscureAnnotation Offset(double dx, double dy) =>
        this with { Bounds = Bounds.Offset(dx, dy), Stroke = Stroke.Count == 0 ? Stroke : Stroke.Select(p => p.Offset(dx, dy)).ToArray() };

    /// <summary>Resized to new bounds; a brush stroke is stretched with them.</summary>
    public ObscureAnnotation WithBounds(RectD bounds)
    {
        if (Shape != ObscureShape.Brush || Stroke.Count == 0)
        {
            return this with { Bounds = bounds };
        }

        double r = BrushSize / 2;
        var from = new RectD(Bounds.X + r, Bounds.Y + r, Math.Max(0, Bounds.Width - BrushSize), Math.Max(0, Bounds.Height - BrushSize));
        var to = new RectD(bounds.X + r, bounds.Y + r, Math.Max(0, bounds.Width - BrushSize), Math.Max(0, bounds.Height - BrushSize));
        var stroke = Stroke.Select(p => new PointD(
            to.X + (from.Width > 0 ? (p.X - from.X) / from.Width * to.Width : to.Width / 2),
            to.Y + (from.Height > 0 ? (p.Y - from.Y) / from.Height * to.Height : to.Height / 2))).ToArray();
        return this with { Bounds = bounds, Stroke = stroke };
    }

    /// <summary>Whether the mark covers the point (a pixel's centre, in image units).</summary>
    public bool Covers(double x, double y)
    {
        switch (Shape)
        {
            case ObscureShape.Ellipse:
                double rx = Bounds.Width / 2, ry = Bounds.Height / 2;
                if (rx <= 0 || ry <= 0)
                {
                    return false;
                }

                double nx = (x - (Bounds.X + rx)) / rx, ny = (y - (Bounds.Y + ry)) / ry;
                return (nx * nx) + (ny * ny) <= 1;
            case ObscureShape.Brush:
                double limit = BrushSize / 2 * (BrushSize / 2);
                for (int i = 0; i < Stroke.Count; i++)
                {
                    var a = Stroke[i];
                    var b = i + 1 < Stroke.Count ? Stroke[i + 1] : a;
                    if (DistanceSquared(x, y, a, b) <= limit)
                    {
                        return true;
                    }
                }

                return false;
            default:
                return x >= Bounds.X && x < Bounds.Right && y >= Bounds.Y && y < Bounds.Bottom;
        }
    }

    /// <summary>The squared distance from a point to the segment a–b.</summary>
    internal static double DistanceSquared(double x, double y, PointD a, PointD b)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y;
        double length = (dx * dx) + (dy * dy);
        double t = length <= 0 ? 0 : Math.Clamp((((x - a.X) * dx) + ((y - a.Y) * dy)) / length, 0, 1);
        double px = a.X + (t * dx) - x, py = a.Y + (t * dy) - y;
        return (px * px) + (py * py);
    }
}
