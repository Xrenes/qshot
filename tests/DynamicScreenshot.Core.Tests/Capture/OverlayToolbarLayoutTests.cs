using DynamicScreenshot.Core.Capture;
using DynamicScreenshot.Core.Editing;

namespace DynamicScreenshot.Core.Tests.Capture;

/// <summary>
/// The Lightshot arrangement: the tool bar stands beside the area's right edge, the action bar lies under it,
/// both meeting at the bottom-right corner, and both move out of the way of the screen edges.
/// </summary>
public sealed class OverlayToolbarLayoutTests
{
    private const double Gap = 8;
    private const double Margin = 6;
    private static readonly RectD Screen = new(0, 0, 1920, 1080);
    private static readonly BarSize Tools = new(44, 400);
    private static readonly BarSize Actions = new(260, 44);

    [Fact]
    public void WithRoomAround_ToolsStandRightOfTheArea_AndActionsLieBelowIt()
    {
        var area = new RectD(400, 200, 600, 500);

        var placement = Place(area);

        Assert.Equal(area.Right + Gap, placement.Tools.X);
        Assert.Equal(area.Bottom, placement.Tools.Bottom);
        Assert.Equal(area.Bottom + Gap, placement.Actions.Y);
        Assert.Equal(area.Right, placement.Actions.Right);
    }

    [Fact]
    public void AtTheRightScreenEdge_ToolsMoveToTheLeft_OutsideTheArea()
    {
        var area = new RectD(1300, 200, 610, 500);

        var placement = Place(area);

        Assert.Equal(area.X - Gap, placement.Tools.Right);
        Assert.False(placement.Tools.IntersectsWith(area));
    }

    [Fact]
    public void AtTheBottomScreenEdge_ActionsMoveAboveTheArea()
    {
        var area = new RectD(400, 500, 600, 575);

        var placement = Place(area);

        Assert.Equal(area.Y - Gap, placement.Actions.Bottom);
        Assert.False(placement.Actions.IntersectsWith(area));
    }

    [Fact]
    public void WithNoRoomOnAnySide_BothBarsGoInside()
    {
        var area = new RectD(40, 40, 1840, 1000); // too little room everywhere for either bar

        var placement = Place(area);

        Assert.True(placement.Tools.IntersectsWith(area) && placement.Actions.IntersectsWith(area));
        Assert.False(placement.Tools.IntersectsWith(placement.Actions));
    }

    /// <summary>
    /// The stress test: areas of many sizes all over the screen. A bar may only cover the area when no side of it
    /// had room for that bar; the bars always stay on screen and never cover each other.
    /// </summary>
    [Fact]
    public void StressTest_BarsCoverTheAreaOnlyWhenNoSideHasRoom()
    {
        var sizes = new (double W, double H)[] { (8, 8), (60, 40), (200, 150), (420, 300), (700, 500), (1100, 700), (1500, 900), (1900, 1060), (1920, 200), (120, 1080) };
        int checkedAreas = 0;
        foreach (var (w, h) in sizes)
        {
            for (double x = 0; x + w <= Screen.Right; x += 37)
            {
                for (double y = 0; y + h <= Screen.Bottom; y += 29)
                {
                    var area = new RectD(x, y, w, h);
                    var placement = Place(area);
                    checkedAreas++;
                    AssertOnScreen(placement.Tools);
                    AssertOnScreen(placement.Actions);
                    Assert.False(placement.Tools.IntersectsWith(placement.Actions), $"{area}: the bars cover each other");
                    if (placement.Actions.IntersectsWith(area))
                    {
                        Assert.False(HasRoom(area, Actions), $"{area}: the action bar covers the area though a side had room");
                    }

                    if (placement.Tools.IntersectsWith(area))
                    {
                        // The tools may also have been kept off a side by the action bar standing there.
                        Assert.False(FreeToolSpot(area, placement.Actions), $"{area}: the tool bar covers the area though a side had room");
                    }
                }
            }
        }

        Assert.True(checkedAreas > 5000, $"only {checkedAreas} areas");
    }

    private static bool HasRoom(RectD area, BarSize bar)
    {
        double usableW = Screen.Width - (2 * Margin);
        double usableH = Screen.Height - (2 * Margin);
        bool wide = bar.Width <= usableW;
        bool tall = bar.Height <= usableH;
        return (tall && area.X - Gap - bar.Width >= Screen.X + Margin) // left
            || (tall && area.Right + Gap + bar.Width <= Screen.Right - Margin) // right
            || (wide && area.Y - Gap - bar.Height >= Screen.Y + Margin) // above
            || (wide && area.Bottom + Gap + bar.Height <= Screen.Bottom - Margin); // below
    }

    /// <summary>Whether a side has room for the tool bar that the action bar doesn't already take.</summary>
    private static bool FreeToolSpot(RectD area, RectD actions)
    {
        var spots = new[]
        {
            new RectD(area.Right + Gap, area.Bottom - Tools.Height, Tools.Width, Tools.Height),
            new RectD(area.X - Gap - Tools.Width, area.Bottom - Tools.Height, Tools.Width, Tools.Height),
            new RectD(area.Right - Tools.Width, area.Bottom + Gap, Tools.Width, Tools.Height),
            new RectD(area.Right - Tools.Width, area.Y - Gap - Tools.Height, Tools.Width, Tools.Height),
        };
        foreach (var spot in spots)
        {
            // Along the side the spot may slide to stay on screen; across it, the room must really be there.
            double x = Math.Clamp(spot.X, Screen.X + Margin, Screen.Right - Margin - spot.Width);
            double y = Math.Clamp(spot.Y, Screen.Y + Margin, Screen.Bottom - Margin - spot.Height);
            var moved = spot with { X = x, Y = y };
            if (!moved.IntersectsWith(area) && !moved.IntersectsWith(actions))
            {
                return true;
            }
        }

        return false;
    }

    [Fact]
    public void ForTheWholeScreen_BothBarsGoInside_ToolsAboveActions()
    {
        var placement = Place(Screen);

        Assert.Equal(Screen.Right - Gap, placement.Tools.Right);
        Assert.Equal(Screen.Bottom - Gap, placement.Actions.Bottom);
        Assert.Equal(placement.Actions.Y - Gap, placement.Tools.Bottom);
    }

    [Fact]
    public void NearTheLeftScreenEdge_TheActionsStayOnScreen()
    {
        var area = new RectD(2, 300, 80, 200);

        var placement = Place(area);

        Assert.Equal(Screen.X + Margin, placement.Actions.X);
    }

    [Theory]
    [InlineData(0, 0, 1920, 1080)]
    [InlineData(1800, 1000, 120, 80)]
    [InlineData(1800, 2, 100, 60)]
    [InlineData(0, 1000, 150, 80)]
    [InlineData(2, 2, 60, 40)]
    [InlineData(955, 535, 10, 10)]
    [InlineData(300, 100, 1300, 900)]
    [InlineData(1500, 300, 420, 300)]
    [InlineData(0, 0, 1920, 120)]
    [InlineData(1870, 0, 50, 1080)]
    [InlineData(50, 50, 200, 150)] // the action bar reaches past the area's right edge, and there's no room above it
    public void BarsStayOnScreen_AndNeverCoverEachOther(double x, double y, double width, double height)
    {
        var placement = Place(new RectD(x, y, width, height));

        AssertOnScreen(placement.Tools);
        AssertOnScreen(placement.Actions);
        Assert.False(placement.Tools.IntersectsWith(placement.Actions), $"{placement.Tools} overlaps {placement.Actions}");
    }

    private static ToolbarPlacement Place(RectD area) => OverlayToolbarLayout.Place(area, Tools, Actions, Screen, Gap, Margin);

    private static void AssertOnScreen(RectD bar)
    {
        Assert.True(bar.X >= Screen.X + Margin - 0.001 && bar.Right <= Screen.Right - Margin + 0.001, $"{bar} is off screen horizontally");
        Assert.True(bar.Y >= Screen.Y + Margin - 0.001 && bar.Bottom <= Screen.Bottom - Margin + 0.001, $"{bar} is off screen vertically");
    }
}
