using System.Windows;
using DynamicScreenshot.App.Capture;
using DynamicScreenshot.App.Interop;
using DynamicScreenshot.Core.Settings;

namespace DynamicScreenshot.App.Diagnostics;

/// <summary>
/// The stress test for the overlay's controls: areas against every screen edge, in every corner, tiny, and almost the
/// whole screen. The tool bar, the action bar, the color panel and the save panel must stay outside the area whenever
/// some side has room for them, stay on screen, and never cover one another. Nothing is saved or copied.
/// </summary>
internal static partial class UiFlowTests
{
    public static async Task<(bool Passed, string Details)> BarsOutsideAsync(string folder)
    {
        var check = new Checklist();
        var primary = Monitors.GetAll().FirstOrDefault(m => m.IsPrimary);
        if (primary is null)
        {
            return (false, "No primary display was found.");
        }

        var s = primary.Bounds;
        // Areas as (left, top, right, bottom) in pixels from the display's edges; the overlay covers the display.
        var cases = new (string Name, int L, int T, int R, int B)[]
        {
            ("middle", 500, 250, s.Width - 700, s.Height - 350),
            ("right edge", s.Width - 520, 200, s.Width - 1, 700),
            ("left edge", 1, 200, 520, 700),
            ("top edge", 400, 1, 1300, 380),
            ("bottom edge", 400, s.Height - 380, 1300, s.Height - 1),
            ("top-right corner", s.Width - 600, 1, s.Width - 1, 420),
            ("bottom-right corner", s.Width - 600, s.Height - 420, s.Width - 1, s.Height - 1),
            ("bottom-left corner", 1, s.Height - 420, 600, s.Height - 1),
            ("top-left corner", 1, 1, 600, 420),
            ("tiny", 900, 500, 930, 520),
            ("tall, right edge", s.Width - 420, 1, s.Width - 1, s.Height - 1),
            ("wide, bottom", 1, s.Height - 300, s.Width - 1, s.Height - 1),
            ("almost the whole screen", 30, 30, s.Width - 30, s.Height - 30),
        };

        var coordinator = new CaptureCoordinator();
        var notes = new List<string>();
        try
        {
            foreach (var (name, l, t, r, b) in cases)
            {
                coordinator.Start(new AppSettings());
                await Task.Delay(700);
                var overlay = Overlays().FirstOrDefault(o => o.Monitor.IsPrimary);
                if (overlay is null)
                {
                    check.Expect(false, $"{name}: the overlay opens");
                    continue;
                }

                await InputDriver.DragAsync(new Point(s.X + l, s.Y + t), new Point(s.X + r, s.Y + b));
                await Task.Delay(250);
                var picked = overlay.SelectedArea;
                var area = new Rect(s.X + picked.X, s.Y + picked.Y, picked.Width, picked.Height);
                var display = new Rect(s.X, s.Y, s.Width, s.Height);
                var tools = ScreenRect(overlay.ToolPanel);
                var actions = ScreenRect(overlay.ActionPanel);
                var keys = ScreenRect(overlay.DirectionPanel);
                double gap = 8 * primary.Scale;
                bool toolsOk = !Covers(tools, area) || !HasRoom(area, tools.Size, display, gap);
                bool actionsOk = !Covers(actions, area) || !HasRoom(area, actions.Size, display, gap);
                check.Expect(
                    overlay.ToolPanel.IsVisible && overlay.ActionPanel.IsVisible && toolsOk && actionsOk
                    && Inside(tools, display) && Inside(actions, display) && !Covers(tools, actions) && !Covers(keys, actions),
                    $"{name}: the bars stay outside the area when there's room, on screen, apart (area {area}; tools {tools}; actions {actions})");

                // The color panel of the pen, then the save panel.
                await InputDriver.KeysAsync((byte)'P');
                if (overlay.ColorButton is { } color)
                {
                    await InputDriver.ClickAsync(Center(color));
                }

                var options = ScreenRect(overlay.OptionsCard);
                check.Expect(
                    overlay.OptionsCard.IsVisible && Inside(options, display) && !Covers(options, tools) && !Covers(options, actions)
                    && (!Covers(options, area) || !HasRoomBeside(area, tools, options.Size, display, gap)),
                    $"{name}: the color panel opens outside the area when there's room (panel {options}; tools {tools})");
                await EscapeUntilAsync(() => !overlay.OptionsCard.IsVisible, 2);
                await EscapeUntilAsync(() => overlay.ActiveTool is null, 1);

                await InputDriver.ClickAsync(Center(overlay.SaveButton));
                await WaitUntil(() => overlay.OutputCard.IsVisible, TimeSpan.FromSeconds(1));
                var save = ScreenRect(overlay.OutputCard);
                check.Expect(
                    overlay.OutputCard.IsVisible && Inside(save, display) && !Covers(save, actions) && !Covers(save, tools)
                    && (!Covers(save, area) || !HasRoomBeside(area, actions, save.Size, display, gap)),
                    $"{name}: the save panel opens outside the area when there's room (panel {save}; actions {actions})");
                notes.Add($"{name}: tools {Side(tools, area)}, actions {Side(actions, area)}, colors {Side(options, area)}, save {Side(save, area)}");

                await EscapeUntilAsync(() => !overlay.OutputCard.IsVisible, 1);
                coordinator.Cancel();
                await WaitUntil(() => !coordinator.IsActive, TimeSpan.FromSeconds(2));
                await Task.Delay(250);
            }
        }
        finally
        {
            coordinator.Cancel();
            await Task.Delay(300);
        }

        System.IO.File.WriteAllLines(System.IO.Path.Combine(folder, "bars-outside.txt"), notes);
        return check.Result(string.Join("; ", notes));
    }

    private static bool Covers(Rect a, Rect b)
    {
        var inner = a;
        inner.Inflate(-1, -1); // a pixel of rounding is not covering
        return !inner.IsEmpty && inner.IntersectsWith(b);
    }

    private static bool Inside(Rect a, Rect display) => a.Left >= display.Left - 1 && a.Top >= display.Top - 1 && a.Right <= display.Right + 1 && a.Bottom <= display.Bottom + 1;

    /// <summary>Whether any side of the area has room for a piece of this size (with the gap and the screen margin).</summary>
    private static bool HasRoom(Rect area, Size size, Rect display, double gap) =>
        area.Left - display.Left >= size.Width + (2 * gap) || display.Right - area.Right >= size.Width + (2 * gap)
        || area.Top - display.Top >= size.Height + (2 * gap) || display.Bottom - area.Bottom >= size.Height + (2 * gap);

    /// <summary>Whether a panel fits outside the area next to its bar (when the bar itself is outside).</summary>
    private static bool HasRoomBeside(Rect area, Rect bar, Size size, Rect display, double gap) =>
        !Covers(bar, area) && HasRoom(area, size, display, gap)
        && (display.Right - bar.Right >= size.Width + (2 * gap) || bar.Left - display.Left >= size.Width + (2 * gap)
            || display.Bottom - bar.Bottom >= size.Height + (2 * gap) || bar.Top - display.Top >= size.Height + (2 * gap));

    private static string Side(Rect piece, Rect area) =>
        Covers(piece, area) ? "inside"
        : piece.Left >= area.Right ? "right"
        : piece.Right <= area.Left ? "left"
        : piece.Top >= area.Bottom ? "below"
        : "above";
}
