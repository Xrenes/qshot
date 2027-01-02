using System.Windows.Media;
using DynamicScreenshot.Core.Editing;

namespace DynamicScreenshot.App.Editor;

/// <summary>One stroke or filled shape of a sticker symbol, on a 24 × 24 grid centred on (12, 12).</summary>
internal sealed record StampSymbolPart(Geometry Shape, bool Filled);

/// <summary>
/// QShot's own sticker symbols, drawn as vector shapes on a 24-unit grid so they stay crisp at every size: rounded
/// strokes for line symbols (check, cross, marks) and filled shapes for solid ones (star, heart, thumbs, pin, flag).
/// </summary>
internal static class StampSymbols
{
    private const double Stroke = 2.3; // line symbols' weight, in grid units
    private const double FillEdge = 0.7; // a thin matching edge that rounds the filled shapes' corners

    private static readonly Dictionary<StampSymbol, StampSymbolPart[]> Parts = new()
    {
        [StampSymbol.Check] = [Line("M6.6 12.6 L10.4 16.3 L17.6 8.4")],
        [StampSymbol.Cross] = [Line("M8.1 8.1 L15.9 15.9 M15.9 8.1 L8.1 15.9")],
        [StampSymbol.Exclamation] = [Line("M12 6.6 L12 13.2"), Solid("M12 15.6 A1.45 1.45 0 1 1 11.99 15.6 Z")],
        [StampSymbol.Question] = [Line("M9.3 9.5 A2.8 2.8 0 1 1 13.5 12 C12.5 12.6 12 13.2 12 14.1"), Solid("M12 16.2 A1.4 1.4 0 1 1 11.99 16.2 Z")],
        [StampSymbol.Star] = [Solid("M12 5.4 L14 9.6 L18.6 10.2 L15.2 13.4 L16.1 18 L12 15.7 L7.9 18 L8.8 13.4 L5.4 10.2 L10 9.6 Z")],
        [StampSymbol.Heart] = [Solid("M12 18.1 C7.4 15 5.6 12.7 5.6 10.3 C5.6 8.2 7.2 6.7 9.1 6.7 C10.4 6.7 11.4 7.4 12 8.5 C12.6 7.4 13.6 6.7 14.9 6.7 C16.8 6.7 18.4 8.2 18.4 10.3 C18.4 12.7 16.6 15 12 18.1 Z")],
        [StampSymbol.ThumbsUp] = [Solid(ThumbPath)],
        [StampSymbol.ThumbsDown] = [Solid(ThumbPath, flip: true)],
        [StampSymbol.Idea] = [Line("M9.7 15.3 C8.3 14.3 7.4 12.8 7.4 11.1 A4.6 4.6 0 0 1 16.6 11.1 C16.6 12.8 15.7 14.3 14.3 15.3 L14.3 16.3 L9.7 16.3 Z"), Line("M10.2 18.8 L13.8 18.8")],
        [StampSymbol.Flag] = [Line("M7.8 18.8 L7.8 5.6"), Solid("M7.8 6.1 L16.8 6.1 L14.7 9.2 L16.8 12.3 L7.8 12.3 Z")],
        [StampSymbol.Pin] = [Solid("M12 18.9 C9.1 15.4 7.3 12.8 7.3 10.6 A4.7 4.7 0 0 1 16.7 10.6 C16.7 12.8 14.9 15.4 12 18.9 Z M12 8.8 A1.8 1.8 0 1 0 12.01 8.8 Z", evenOdd: true)],
        [StampSymbol.Smile] = [Line("M8.9 13.5 C9.7 15 10.7 15.7 12 15.7 C13.3 15.7 14.3 15 15.1 13.5"), Solid("M9.7 8.9 A1.3 1.3 0 1 1 9.69 8.9 Z M14.3 8.9 A1.3 1.3 0 1 1 14.29 8.9 Z")],
    };

    private const string ThumbPath = "M6.4 11.2 L8.9 11.2 L8.9 18.2 L6.4 18.2 Z M10.2 11.2 L12.7 6.3 C13.8 6.3 14.6 7.2 14.4 8.3 L14 10.5 L17.1 10.5 C18.1 10.5 18.8 11.4 18.6 12.4 L17.7 16.8 C17.5 17.6 16.8 18.2 16 18.2 L10.2 18.2 Z";

    public static IReadOnlyList<StampSymbolPart> For(StampSymbol symbol) => Parts.TryGetValue(symbol, out var parts) ? parts : Parts[StampSymbol.Check];

    /// <summary>The pen for one part: rounded, heavier for line symbols, a hairline edge for filled ones.</summary>
    public static Pen PenFor(Brush ink, bool filled)
    {
        var pen = new Pen(ink, filled ? FillEdge : Stroke) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        pen.Freeze();
        return pen;
    }

    private static StampSymbolPart Line(string data) => new(Parse(data, false, false), false);

    private static StampSymbolPart Solid(string data, bool flip = false, bool evenOdd = false) => new(Parse(data, flip, evenOdd), true);

    private static Geometry Parse(string data, bool flip, bool evenOdd)
    {
        var geometry = PathGeometry.CreateFromGeometry(Geometry.Parse(data));
        geometry.FillRule = evenOdd ? FillRule.EvenOdd : FillRule.Nonzero;
        if (flip)
        {
            geometry.Transform = new MatrixTransform(1, 0, 0, -1, 0, 24.4); // thumbs down: thumbs up turned over
        }

        geometry.Freeze();
        return geometry;
    }
}
