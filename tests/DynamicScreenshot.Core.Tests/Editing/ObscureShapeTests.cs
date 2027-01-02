using DynamicScreenshot.Core.Editing;
using DynamicScreenshot.Core.Imaging;

namespace DynamicScreenshot.Core.Tests.Editing;

/// <summary>Blur, pixelate and redact as a circle or a brush stroke: only the shape is covered, the rest stays as it was.</summary>
public sealed class ObscureShapeTests
{
    private static readonly ArgbColor Red = new(255, 255, 0, 0);
    private static readonly int White = TestImages.White;
    private static readonly int RedPixel = Red.ToPixel();

    [Fact]
    public void ACircle_RedactsInsideTheCircle_AndLeavesTheCornersAlone()
    {
        var image = PixelBuffer.Solid(100, 100, White);
        var circle = new ObscureAnnotation(new RectD(10, 10, 80, 80), ObscureMode.Redact, 0, Red) { Shape = ObscureShape.Ellipse };

        var flattened = ObscureRenderer.ApplyAll(EditorDocument.Create(image).Add(circle));

        Assert.Equal(RedPixel, flattened.GetPixel(50, 50)); // centre
        Assert.Equal(RedPixel, flattened.GetPixel(12, 50)); // near the left edge, level with the centre
        Assert.Equal(White, flattened.GetPixel(12, 12));    // the box's corner is outside the circle
        Assert.Equal(White, flattened.GetPixel(87, 87));
    }

    [Fact]
    public void ABrushStroke_CoversOnlyAlongTheStroke()
    {
        var image = PixelBuffer.Solid(200, 100, White);
        var stroke = ObscureAnnotation.Brushed([new PointD(20, 50), new PointD(180, 50)], 20, ObscureMode.Redact, 0, Red);

        var flattened = ObscureRenderer.ApplyAll(EditorDocument.Create(image).Add(stroke));

        Assert.Equal(new RectD(10, 40, 180, 20), stroke.Bounds);
        Assert.Equal(RedPixel, flattened.GetPixel(100, 50));
        Assert.Equal(RedPixel, flattened.GetPixel(100, 41));
        Assert.Equal(White, flattened.GetPixel(100, 30));  // above the brush
        Assert.Equal(White, flattened.GetPixel(11, 41));   // the rounded end leaves the box's corner alone
    }

    [Fact]
    public void ASingleClick_BrushesADot()
    {
        var dot = ObscureAnnotation.Brushed([new PointD(50, 50)], 30, ObscureMode.Redact, 0, Red);
        var flattened = ObscureRenderer.ApplyAll(EditorDocument.Create(PixelBuffer.Solid(100, 100, White)).Add(dot));

        Assert.Equal(RedPixel, flattened.GetPixel(50, 50));
        Assert.Equal(RedPixel, flattened.GetPixel(62, 50));
        Assert.Equal(White, flattened.GetPixel(37, 37));
    }

    [Fact]
    public void AroundACircle_AnEarlierMarkStillShows()
    {
        var black = new ArgbColor(255, 0, 0, 0);
        var document = EditorDocument.Create(PixelBuffer.Solid(100, 100, White))
            .Add(new ObscureAnnotation(new RectD(0, 0, 100, 100), ObscureMode.Redact, 0, black))
            .Add(new ObscureAnnotation(new RectD(10, 10, 80, 80), ObscureMode.Redact, 0, Red) { Shape = ObscureShape.Ellipse });

        var flattened = ObscureRenderer.ApplyAll(document);

        Assert.Equal(RedPixel, flattened.GetPixel(50, 50));
        Assert.Equal(black.ToPixel(), flattened.GetPixel(12, 12)); // not the original white: the first redaction stays
    }

    [Fact]
    public void ABlurredBrushStroke_ChangesOnlyPixelsUnderTheBrush()
    {
        var image = TestImages.Document(200, 120);
        var stroke = ObscureAnnotation.Brushed([new PointD(20, 60), new PointD(100, 60), new PointD(180, 60)], 24, ObscureMode.Pixelate, 10, Red);

        var flattened = ObscureRenderer.ApplyAll(EditorDocument.Create(image).Add(stroke));

        Assert.True(flattened.Crop(new PixelRect(0, 0, 200, 40)).ContentEquals(image.Crop(new PixelRect(0, 0, 200, 40))));
        Assert.True(flattened.Crop(new PixelRect(0, 80, 200, 40)).ContentEquals(image.Crop(new PixelRect(0, 80, 200, 40))));
        Assert.False(flattened.Crop(new PixelRect(20, 52, 160, 16)).ContentEquals(image.Crop(new PixelRect(20, 52, 160, 16))));
    }

    [Fact]
    public void MovingABrushStroke_MovesItsPoints()
    {
        var stroke = ObscureAnnotation.Brushed([new PointD(20, 50), new PointD(80, 50)], 20, ObscureMode.Blur, 8, Red);

        var moved = stroke.Offset(10, 5);

        Assert.Equal([new PointD(30, 55), new PointD(90, 55)], moved.Stroke);
        Assert.Equal(stroke.Bounds.Offset(10, 5), moved.Bounds);
    }

    [Fact]
    public void ResizingABrushStroke_StretchesItWithTheBox()
    {
        var stroke = ObscureAnnotation.Brushed([new PointD(20, 50), new PointD(80, 50)], 20, ObscureMode.Blur, 8, Red);

        var wider = stroke.WithBounds(new RectD(10, 40, 130, 20)); // was 80 wide, now 130

        Assert.Equal([new PointD(20, 50), new PointD(130, 50)], wider.Stroke);
        Assert.True(wider.Covers(125, 50));
    }

    [Fact]
    public void TheBrushSize_StaysInItsRange()
    {
        Assert.Equal(ObscureAnnotation.MinBrushSize, ObscureAnnotation.Brushed([new PointD(5, 5)], 1, ObscureMode.Blur, 8, Red).BrushSize);
        Assert.Equal(ObscureAnnotation.MaxBrushSize, ObscureAnnotation.Brushed([new PointD(5, 5)], 999, ObscureMode.Blur, 8, Red).BrushSize);
    }
}
