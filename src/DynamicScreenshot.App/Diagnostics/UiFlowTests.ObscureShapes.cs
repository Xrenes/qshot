using System.Windows;
using System.Windows.Controls;
using DynamicScreenshot.App.Capture;
using DynamicScreenshot.App.Interop;
using DynamicScreenshot.Core.Editing;
using DynamicScreenshot.Core.Settings;

namespace DynamicScreenshot.App.Diagnostics;

/// <summary>
/// Blur, pixelate and redact as a rectangle, a circle or a brush, picked in the tool's panel on the overlay: each
/// mark is drawn in the chosen shape and only covers that shape. Nothing is saved, copied or written to the report:
/// the overlay shows the real desktop, which may hold the user's own windows.
/// </summary>
internal static partial class UiFlowTests
{
    public static async Task<(bool Passed, string Details)> ObscureShapesAsync(string folder)
    {
        var check = new Checklist();
        var primary = Monitors.GetAll().FirstOrDefault(m => m.IsPrimary);
        if (primary is null)
        {
            return (false, "No primary display was found.");
        }

        var s = primary.Bounds;
        var coordinator = new CaptureCoordinator();
        try
        {
            coordinator.Start(new AppSettings());
            await Task.Delay(700);
            var overlay = Overlays().FirstOrDefault(o => o.Monitor.IsPrimary);
            if (overlay is null)
            {
                return (false, "The overlay didn't open.");
            }

            await InputDriver.DragAsync(new Point(s.X + 400, s.Y + 200), new Point(s.X + 1300, s.Y + 800));
            await Task.Delay(250);
            Point At(int x, int y) => new(s.X + x, s.Y + y);

            // Blur as a circle.
            await Pick(overlay, "Blur", "Circle");
            check.Expect(overlay.Options.ObscureShape == ObscureShape.Ellipse, "Circle in the blur panel picks the circle");
            await InputDriver.DragAsync(At(450, 250), At(650, 450));
            await Task.Delay(200);
            var circle = overlay.Document.Annotations.LastOrDefault() as ObscureAnnotation;
            check.Expect(circle is { Shape: ObscureShape.Ellipse, Mode: not ObscureMode.Redact }, $"dragging blurs a circle ({Describe(circle)})");
            check.Expect(circle is not null && circle.Covers(circle.Bounds.Center.X, circle.Bounds.Center.Y) && !circle.Covers(circle.Bounds.X + 3, circle.Bounds.Y + 3),
                "the circle covers its middle, not its box's corners");

            // Pixelate with the brush.
            await Pick(overlay, "Blur", "Pixelate", "Brush");
            check.Expect(overlay.Options is { ObscureShape: ObscureShape.Brush, BlurMode: ObscureMode.Pixelate }, "Pixelate and Brush are picked");
            await InputDriver.DragAsync(At(700, 300), At(1200, 380), steps: 24);
            await Task.Delay(200);
            var brushed = overlay.Document.Annotations.LastOrDefault() as ObscureAnnotation;
            check.Expect(brushed is { Shape: ObscureShape.Brush, Mode: ObscureMode.Pixelate } && brushed.Stroke.Count > 5,
                $"dragging brushes a pixelated stroke ({Describe(brushed)})");

            // Redact with the brush.
            await Pick(overlay, "Redact", "Brush");
            await InputDriver.DragAsync(At(500, 600), At(1200, 700), steps: 24);
            await Task.Delay(200);
            var redacted = overlay.Document.Annotations.LastOrDefault() as ObscureAnnotation;
            check.Expect(redacted is { Shape: ObscureShape.Brush, Mode: ObscureMode.Redact }, $"the redact brush covers a stroke ({Describe(redacted)})");

            // Redact as a rectangle still works.
            await Pick(overlay, "Redact", "Rectangle");
            await InputDriver.DragAsync(At(1000, 450), At(1250, 550));
            await Task.Delay(200);
            var box = overlay.Document.Annotations.LastOrDefault() as ObscureAnnotation;
            check.Expect(box is { Shape: ObscureShape.Rectangle, Mode: ObscureMode.Redact }, $"Rectangle redacts a box as before ({Describe(box)})");

            check.Expect(overlay.Document.Annotations.Count == 4, $"four marks were drawn ({overlay.Document.Annotations.Count})");
        }
        finally
        {
            coordinator.Cancel();
            await Task.Delay(300);
        }

        return check.Result("circle blur, pixelate brush, redact brush and redact box drawn on the overlay");
    }

    /// <summary>Opens the tool's panel (double-click on its button), clicks the named choices, and closes the panel.</summary>
    private static async Task Pick(CaptureOverlayWindow overlay, string tool, params string[] choices)
    {
        if (overlay.ToolButton(tool) is not { } button)
        {
            return;
        }

        await InputDriver.DoubleClickAsync(Center(button));
        await WaitUntil(() => overlay.OptionsCard.IsVisible, TimeSpan.FromSeconds(1));
        await Task.Delay(150);
        foreach (string choice in choices)
        {
            var segment = Descendants<RadioButton>(overlay.OptionsCard).FirstOrDefault(r => Equals(r.Content, choice));
            if (segment is not null)
            {
                await InputDriver.ClickAsync(Center(segment));
                await Task.Delay(120);
            }
        }

        await EscapeUntilAsync(() => !overlay.OptionsCard.IsVisible, 2); // the tool stays picked
    }

    private static string Describe(ObscureAnnotation? mark) =>
        mark is null ? "no mark" : $"{mark.Mode} {mark.Shape}, {mark.Bounds.Width:0}×{mark.Bounds.Height:0}, {mark.Stroke.Count} points";
}
