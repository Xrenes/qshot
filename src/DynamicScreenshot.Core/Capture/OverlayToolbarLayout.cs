using DynamicScreenshot.Core.Editing;

namespace DynamicScreenshot.Core.Capture;

public readonly record struct BarSize(double Width, double Height);

/// <summary>Where the overlay's two bars go: the vertical tool bar and the horizontal action bar.</summary>
public sealed record ToolbarPlacement(RectD Tools, RectD Actions);

/// <summary>
/// Places the capture overlay's bars so they meet at one corner of the area, as Lightshot does: the tool bar beside
/// the area and the action bar along its top or bottom edge, both lined up with that corner. The bottom-right corner
/// comes first, then bottom-left, top-right and top-left: the first corner where both bars fit outside the area wins,
/// so they never cover what is being captured while there is room. Without such a corner, the one that keeps the most
/// outside wins, and a bar that can't be outside goes inside along its edge. The bars stay on screen and apart.
/// </summary>
public static class OverlayToolbarLayout
{
    private static readonly (bool Right, bool Below)[] Corners = [(true, true), (false, true), (true, false), (false, false)];

    public static ToolbarPlacement Place(RectD area, BarSize tools, BarSize actions, RectD screen, double gap, double margin)
    {
        ToolbarPlacement? best = null;
        int bestOutside = -1;
        foreach (bool nextToEachOther in new[] { false, true })
        foreach (var (right, below) in Corners)
        {
            var toolBar = Clamp(new RectD(right ? area.Right + gap : area.X - gap - tools.Width, below ? area.Bottom - tools.Height : area.Y, tools.Width, tools.Height), screen, margin);
            var actionBar = Clamp(new RectD(right ? area.Right - actions.Width : area.X, below ? area.Bottom + gap : area.Y - gap - actions.Height, actions.Width, actions.Height), screen, margin);
            bool toolsOut = Fits(tools, screen, margin) && !toolBar.IntersectsWith(area);
            bool actionsOut = Fits(actions, screen, margin) && !actionBar.IntersectsWith(area);
            if (nextToEachOther && !actionsOut && toolsOut)
            {
                // No room above or below: the actions sit outside next to the tool bar, lined up with the same corner.
                var next = Clamp(new RectD(right ? toolBar.Right + gap : toolBar.X - gap - actions.Width, below ? area.Bottom - actions.Height : area.Y, actions.Width, actions.Height), screen, margin);
                if (Fits(actions, screen, margin) && !next.IntersectsWith(area) && !next.IntersectsWith(toolBar))
                {
                    actionBar = next;
                    actionsOut = true;
                }
            }

            if (!actionsOut)
            {
                actionBar = Clamp(new RectD(actionBar.X, below ? area.Bottom - gap - actions.Height : area.Y + gap, actions.Width, actions.Height), screen, margin);
            }

            if (nextToEachOther && !toolsOut && actionsOut)
            {
                // No room beside the area: the tools sit outside next to the action bar, past the same edge.
                var next = Clamp(new RectD(right ? actionBar.X - gap - tools.Width : actionBar.Right + gap, below ? area.Bottom + gap : area.Y - gap - tools.Height, tools.Width, tools.Height), screen, margin);
                if (Fits(tools, screen, margin) && !next.IntersectsWith(area) && !next.IntersectsWith(actionBar))
                {
                    toolBar = next;
                    toolsOut = true;
                }
            }

            if (!toolsOut)
            {
                toolBar = Clamp(toolBar with { X = right ? area.Right - gap - tools.Width : area.X + gap }, screen, margin);
            }

            toolBar = Separate(toolBar, actionBar, screen, gap, margin);
            int outside = (toolsOut && !toolBar.IntersectsWith(area) ? 1 : 0) + (actionsOut ? 1 : 0);
            if (outside == 2)
            {
                return new ToolbarPlacement(toolBar, actionBar);
            }

            if (outside > bestOutside)
            {
                best = new ToolbarPlacement(toolBar, actionBar);
                bestOutside = outside;
            }
        }

        return best!;
    }

    /// <summary>When the tools land on the actions (both in the same corner), they stack on the far side, or the near one.</summary>
    private static RectD Separate(RectD bar, RectD actions, RectD screen, double gap, double margin)
    {
        if (!bar.IntersectsWith(actions))
        {
            return bar;
        }

        double above = actions.Y - gap - bar.Height;
        double below = actions.Bottom + gap;
        bool aboveFirst = actions.Center.Y >= bar.Center.Y;
        var first = Clamp(bar with { Y = aboveFirst ? above : below }, screen, margin);
        if (!first.IntersectsWith(actions))
        {
            return first;
        }

        var second = Clamp(bar with { Y = aboveFirst ? below : above }, screen, margin);
        return second.IntersectsWith(actions) ? first : second;
    }

    private static bool Fits(BarSize bar, RectD screen, double margin) =>
        bar.Width <= screen.Width - (2 * margin) && bar.Height <= screen.Height - (2 * margin);

    private static RectD Clamp(RectD bar, RectD screen, double margin)
    {
        double x = Math.Clamp(bar.X, screen.X + margin, Math.Max(screen.X + margin, screen.Right - margin - bar.Width));
        double y = Math.Clamp(bar.Y, screen.Y + margin, Math.Max(screen.Y + margin, screen.Bottom - margin - bar.Height));
        return bar with { X = x, Y = y };
    }
}
