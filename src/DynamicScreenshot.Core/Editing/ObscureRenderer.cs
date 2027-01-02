using DynamicScreenshot.Core.Imaging;

namespace DynamicScreenshot.Core.Editing;

/// <summary>
/// Renders blur/pixelate/redact annotations into pixels. Each effect is computed from the original
/// screenshot pixels and composited in z-order, both for the editor preview and for export, so what you
/// see is what gets saved. Exported pixels under an effect never contain the original content.
/// </summary>
public static class ObscureRenderer
{
    public static PixelRect TargetArea(ObscureAnnotation annotation, PixelBuffer image)
    {
        ArgumentNullException.ThrowIfNull(annotation);
        ArgumentNullException.ThrowIfNull(image);
        return annotation.Bounds.ToPixelRect().Intersect(image.Bounds);
    }

    /// <summary>Returns the replacement pixels for the annotation's area, or null when it is off-image.</summary>
    public static PixelBuffer? RenderPatch(ObscureAnnotation annotation, PixelBuffer image)
    {
        var area = TargetArea(annotation, image);
        if (area.IsEmpty)
        {
            return null;
        }

        var patch = annotation.Mode switch
        {
            ObscureMode.Blur => ImageEffects.Blur(image, area, annotation.Strength),
            ObscureMode.Pixelate => ImageEffects.Pixelate(image, area, annotation.Strength),
            ObscureMode.Redact => PixelBuffer.Solid(area.Width, area.Height, annotation.FillColor.WithAlpha(255).ToPixel()),
            _ => throw new ArgumentOutOfRangeException(nameof(annotation), annotation.Mode, "Unknown obscure mode."),
        };
        return annotation.Shape == ObscureShape.Rectangle ? patch : Masked(patch, Mask(annotation, area));
    }

    /// <summary>Whether a patch is cut to a shape: its pixels outside the shape are 0 (transparent); the effects themselves are always opaque.</summary>
    public static bool IsShaped(ObscureAnnotation annotation) => annotation.Shape != ObscureShape.Rectangle;

    /// <summary>Which pixels of the area the mark covers, row by row.</summary>
    public static bool[] Mask(ObscureAnnotation annotation, PixelRect area)
    {
        ArgumentNullException.ThrowIfNull(annotation);
        var mask = new bool[area.Width * area.Height];
        if (annotation.Shape == ObscureShape.Brush)
        {
            // Stamp each segment over its own little box only: long strokes stay fast.
            double r = annotation.BrushSize / 2, limit = r * r;
            var stroke = annotation.Stroke;
            for (int i = 0; i < stroke.Count; i++)
            {
                var a = stroke[i];
                var b = i + 1 < stroke.Count ? stroke[i + 1] : a;
                int x0 = Math.Max(area.X, (int)Math.Floor(Math.Min(a.X, b.X) - r)), x1 = Math.Min(area.X + area.Width, (int)Math.Ceiling(Math.Max(a.X, b.X) + r));
                int y0 = Math.Max(area.Y, (int)Math.Floor(Math.Min(a.Y, b.Y) - r)), y1 = Math.Min(area.Y + area.Height, (int)Math.Ceiling(Math.Max(a.Y, b.Y) + r));
                for (int y = y0; y < y1; y++)
                {
                    int row = (y - area.Y) * area.Width;
                    for (int x = x0; x < x1; x++)
                    {
                        if (!mask[row + x - area.X] && ObscureAnnotation.DistanceSquared(x + 0.5, y + 0.5, a, b) <= limit)
                        {
                            mask[row + x - area.X] = true;
                        }
                    }
                }
            }

            return mask;
        }

        for (int y = 0; y < area.Height; y++)
        {
            for (int x = 0; x < area.Width; x++)
            {
                mask[(y * area.Width) + x] = annotation.Covers(area.X + x + 0.5, area.Y + y + 0.5);
            }
        }

        return mask;
    }

    private static PixelBuffer Masked(PixelBuffer patch, bool[] mask)
    {
        var pixels = patch.ToArray();
        for (int i = 0; i < pixels.Length; i++)
        {
            if (!mask[i])
            {
                pixels[i] = 0; // transparent: what is under the mark shows through
            }
        }

        return PixelBuffer.Wrap(patch.Width, patch.Height, pixels);
    }

    /// <summary>Applies every obscure annotation of the document to its pixels, in z-order.</summary>
    public static PixelBuffer ApplyAll(EditorDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var result = document.Image;
        foreach (var annotation in document.Annotations.OfType<ObscureAnnotation>())
        {
            var patch = RenderPatch(annotation, document.Image);
            if (patch is null)
            {
                continue;
            }

            var area = TargetArea(annotation, document.Image);
            if (IsShaped(annotation))
            {
                // Outside the shape, keep what is already there (the picture, or an earlier mark).
                var pixels = patch.ToArray();
                for (int y = 0; y < area.Height; y++)
                {
                    var below = result.GetRow(area.Y + y).Slice(area.X, area.Width);
                    for (int x = 0; x < area.Width; x++)
                    {
                        int i = (y * area.Width) + x;
                        if (pixels[i] == 0)
                        {
                            pixels[i] = below[x];
                        }
                    }
                }

                patch = PixelBuffer.Wrap(area.Width, area.Height, pixels);
            }

            result = result.WithPatch(patch, area.X, area.Y);
        }

        return result;
    }
}
