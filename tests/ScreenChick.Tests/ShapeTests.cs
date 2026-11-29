using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ScreenChick.Model;
using ScreenChick.Rendering;
using ScreenChick.UI;
using Xunit;
using static ScreenChick.Tests.RenderingTests;

namespace ScreenChick.Tests;

public class ShapeTests
{
    private static readonly Color Page = Color.FromRgb(200, 220, 240);
    private static readonly PixelRect View = new(0, 0, 400, 300);

    private static Mark Ellipse(int x, int y, int width, int height) => new(new PixelRect(x, y, width, height), "", MarkShape.Ellipse);

    private static Mark Lasso(params int[] xy) =>
        Mark.Lasso(xy.Chunk(2).Select(p => new PixelPoint(p[0], p[1])).ToList());

    // A "C" open to the right: its middle is inside the bounds but outside the shape.
    private static Mark OpenRight() => Lasso(100, 100, 200, 100, 200, 120, 120, 120, 120, 180, 200, 180, 200, 200, 100, 200);

    [Theory]
    [InlineData(150, 150, true)]
    [InlineData(100, 150, true)]
    [InlineData(102, 102, false)]
    [InlineData(199, 199, false)]
    [InlineData(250, 150, false)]
    public void An_ellipse_does_not_contain_the_corners_of_its_bounds(int x, int y, bool inside) =>
        Assert.Equal(inside, Ellipse(100, 100, 100, 100).Contains(new PixelPoint(x, y)));

    [Theory]
    [InlineData(110, 150, true)]
    [InlineData(190, 110, true)]
    [InlineData(160, 150, false)]
    [InlineData(199, 150, false)]
    [InlineData(50, 50, false)]
    public void A_lasso_contains_only_what_was_drawn_around(int x, int y, bool inside) =>
        Assert.Equal(inside, OpenRight().Contains(new PixelPoint(x, y)));

    [Theory]
    [InlineData(100, 100, 12, 12, false)]   // a corner of the bounds
    [InlineData(100, 100, 40, 40, true)]
    [InlineData(140, 140, 10, 10, true)]    // wholly inside
    [InlineData(0, 0, 400, 300, true)]      // wholly around
    [InlineData(300, 300, 20, 20, false)]
    public void An_ellipse_intersects_by_its_shape(int x, int y, int width, int height, bool expected) =>
        Assert.Equal(expected, Ellipse(100, 100, 100, 100).Intersects(new PixelRect(x, y, width, height)));

    [Theory]
    [InlineData(140, 140, 60, 20, false)]   // the hollow of the "C"
    [InlineData(140, 140, 60, 45, true)]    // the hollow and some of the lower arm
    [InlineData(104, 130, 8, 8, true)]      // wholly inside the back of the "C"
    [InlineData(0, 0, 400, 300, true)]
    [InlineData(90, 145, 200, 5, true)]     // a thin strip crossing it, with no corner of either inside the other
    public void A_lasso_intersects_by_its_shape(int x, int y, int width, int height, bool expected) =>
        Assert.Equal(expected, OpenRight().Intersects(new PixelRect(x, y, width, height)));

    [Fact]
    public void Intersection_agrees_with_testing_every_pixel()
    {
        var random = new Random(3);
        for (var round = 0; round < 150; round++)
        {
            var mark = round % 2 == 0
                ? Ellipse(random.Next(30), random.Next(30), random.Next(8, 50), random.Next(8, 50))
                : Mark.Lasso(Enumerable.Range(0, random.Next(3, 9)).Select(_ => new PixelPoint(random.Next(60), random.Next(60))).ToList());
            var rect = new PixelRect(random.Next(60), random.Next(60), random.Next(1, 25), random.Next(1, 25));

            var any = false;
            for (var x = rect.X; x <= rect.Right && !any; x++)
            for (var y = rect.Y; y <= rect.Bottom && !any; y++)
                any = mark.Contains(new PixelPoint(x, y));

            // Pixels can miss a sliver between them, so only a hit is certain.
            if (any) Assert.True(mark.Intersects(rect), $"round {round}: {mark.Shape} {mark.Area} and {rect}");
        }
    }

    [Fact]
    public void Crop_drops_a_shape_whose_bounds_reach_into_it_but_which_does_not()
    {
        var state = ShotState.Empty.AddMark(OpenRight()).AddMark(Ellipse(100, 100, 100, 100));

        var cropped = state.ApplyCrop(new PixelRect(140, 140, 50, 20));

        Assert.Equal(MarkShape.Ellipse, Assert.Single(cropped.Marks).Shape);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void A_lasso_of_very_few_points_is_still_a_mark(int points)
    {
        var mark = Mark.Lasso(Enumerable.Range(0, points).Select(i => new PixelPoint(10 + 20 * i, 10)).ToList());

        Assert.Equal(points, mark.Outline.Length);
        Assert.False(mark.Contains(new PixelPoint(300, 10)));
    }

    [Fact]
    public void Comments_keep_the_shape() =>
        Assert.Equal(MarkShape.Lasso, ShotState.Empty.AddMark(OpenRight()).WithComment(0, "текст").Marks[0].Shape);

    [Theory]
    [InlineData(MarkShape.Ellipse)]
    [InlineData(MarkShape.Lasso)]
    public void A_shape_is_outlined_without_hiding_anything_inside(MarkShape shape) => OnSta(() =>
    {
        var shot = new Shot(Solid(400, 300, Page), 1.0);
        var mark = shape == MarkShape.Ellipse ? Ellipse(100, 100, 120, 80) : OpenRight();
        shot.History.Apply(shot.State.AddMark(mark));

        var final = ShotRenderer.RenderFinal(shot, 0);

        var outline = shape == MarkShape.Ellipse ? (160, 100) : (150, 100);
        Assert.NotEqual(Page, PixelAt(final, outline.Item1, outline.Item2));

        // The corner of an ellipse's bounds and the hollow of the "C" are not outlined.
        var empty = shape == MarkShape.Ellipse ? (102, 178) : (160, 150);
        Assert.Equal(Page, PixelAt(final, empty.Item1, empty.Item2));
        var inside = shape == MarkShape.Ellipse ? (160, 140) : (110, 150);
        Assert.Equal(Page, PixelAt(final, inside.Item1, inside.Item2));
    });

    [Theory]
    [InlineData(MarkShape.Ellipse)]
    [InlineData(MarkShape.Lasso)]
    public void A_cropped_shape_is_closed_along_the_crop(MarkShape shape) => OnSta(() =>
    {
        var shot = new Shot(Solid(400, 300, Page), 1.0);
        shot.History.Apply(shot.State.AddMark(shape == MarkShape.Ellipse ? Ellipse(100, 50, 200, 200) : Lasso(100, 50, 300, 50, 300, 250, 100, 250)));
        shot.History.Apply(shot.State.ApplyCrop(new PixelRect(200, 100, 150, 100)));

        var final = ShotRenderer.RenderFinal(shot, 0);

        Assert.NotEqual(Page, PixelAt(final, 0, 50));
        Assert.Equal(Page, PixelAt(final, 40, 50));
    });

    [Fact]
    public void Clicking_the_hollow_of_a_lasso_does_not_open_it()
    {
        var state = ShotState.Empty.AddMark(OpenRight());

        Assert.Equal(-1, ShotRenderer.HitTest(state, 0, 1.0, View, new Point(160, 150)));
        Assert.Equal(0, ShotRenderer.HitTest(state, 0, 1.0, View, new Point(110, 150)));
    }

    [Theory]
    [InlineData(100, 100, 180, 130, 180, 180)]   // the longer side wins
    [InlineData(100, 100, 40, 90, 40, 40)]       // up and to the left
    [InlineData(100, 280, 200, 290, 120, 300)]   // not past the bottom edge
    [InlineData(10, 100, 5, 20, 0, 90)]          // not past the left edge
    [InlineData(100, 100, 100, 100, 100, 100)]
    public void Shift_makes_the_sides_equal_within_the_shot(int x, int y, int toX, int toY, int expectedX, int expectedY) => Assert.Equal(
        new PixelPoint(expectedX, expectedY),
        OverlayWindow.ToSquare(new PixelPoint(x, y), new PixelPoint(toX, toY), View));

    private static OverlayWindow Overlay(MarkShape shape) =>
        new(new Shot(Solid(400, 300, Page), 1.0), 0, new Capture.PixelBounds(0, 0, 400, 300), shape);

    private static object? Invoke(OverlayWindow overlay, string method, params object[] args) =>
        typeof(OverlayWindow).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(overlay, args);

    private static void SetField(OverlayWindow overlay, string field, object value) =>
        typeof(OverlayWindow).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(overlay, value);

    [Theory]
    [InlineData(MarkShape.Rectangle)]
    [InlineData(MarkShape.Ellipse)]
    public void Dragging_draws_the_chosen_shape(MarkShape shape) => OnSta(() =>
    {
        var overlay = Overlay(shape);
        SetField(overlay, "_dragStart", new PixelPoint(50, 60));

        var mark = (Mark?)Invoke(overlay, "DraggedMark", new PixelPoint(150, 140));

        Assert.Equal(new Mark(new PixelRect(50, 60, 100, 80), "", shape), mark);
    });

    [Theory]
    [InlineData(MarkShape.Rectangle)]
    [InlineData(MarkShape.Ellipse)]
    public void A_click_with_a_shaky_hand_is_still_a_click(MarkShape shape) => OnSta(() =>
    {
        var overlay = Overlay(shape);
        SetField(overlay, "_dragStart", new PixelPoint(50, 60));

        Assert.Null(Invoke(overlay, "DraggedMark", new PixelPoint(52, 62)));
    });

    // ----- lasso

    private static Shot ShotOf(OverlayWindow overlay) => overlay.Surface.Shot!;

    private static void Click(OverlayWindow overlay, int x, int y, int count = 1) =>
        Invoke(overlay, "OnLassoClick", new PixelPoint(x, y), count);

    private static void Press(OverlayWindow overlay, System.Windows.Input.Key key, bool ctrl = false) =>
        Invoke(overlay, "OnLassoKey", key, ctrl);

    private static OverlayWindow LassoThrough(params (int X, int Y)[] points)
    {
        var overlay = Overlay(MarkShape.Lasso);
        foreach (var (x, y) in points) Click(overlay, x, y);
        return overlay;
    }

    private static void AssertTriangle(OverlayWindow overlay)
    {
        var mark = Assert.Single(ShotOf(overlay).State.Marks);
        Assert.Equal(MarkShape.Lasso, mark.Shape);
        Assert.Equal<PixelPoint>([new(100, 50), new(300, 60), new(200, 200)], mark.Outline.ToArray());
        Assert.Equal(new PixelRect(100, 50, 200, 150), mark.Area);
        Assert.Null(overlay.Surface.Lasso);
        Assert.Equal(Visibility.Visible, overlay.Toolbar.Visibility);
        Assert.Equal(Visibility.Visible, overlay.Editor.Visibility);
    }

    [Fact]
    public void Clicks_add_points_and_make_no_mark_until_the_loop_is_closed() => OnSta(() =>
    {
        var overlay = LassoThrough((100, 50), (300, 60), (200, 200));

        Assert.Empty(ShotOf(overlay).State.Marks);
        Assert.Equal([new(100, 50), new(300, 60), new(200, 200)], overlay.Surface.Lasso!.Points);
        Assert.Equal(Visibility.Hidden, overlay.Toolbar.Visibility);
        Assert.Equal(Localization.L.LassoHint, overlay.ToastText.Text);
    });

    [Theory]
    [InlineData(100, 50)]
    [InlineData(107, 56)]
    [InlineData(92, 45)]
    public void A_click_on_or_near_the_first_point_closes_the_loop(int x, int y) => OnSta(() =>
    {
        var overlay = LassoThrough((100, 50), (300, 60), (200, 200));
        Click(overlay, x, y);
        AssertTriangle(overlay);
    });

    [Fact]
    public void A_double_click_places_the_last_point_and_closes() => OnSta(() =>
    {
        var overlay = LassoThrough((100, 50), (300, 60), (200, 200));
        Click(overlay, 200, 200, count: 2);
        AssertTriangle(overlay);
    });

    [Fact]
    public void Enter_closes_the_loop() => OnSta(() =>
    {
        var overlay = LassoThrough((100, 50), (300, 60), (200, 200));
        Press(overlay, System.Windows.Input.Key.Enter);
        AssertTriangle(overlay);
    });

    [Fact]
    public void Two_points_cannot_be_closed() => OnSta(() =>
    {
        var overlay = LassoThrough((100, 50), (300, 60));

        Press(overlay, System.Windows.Input.Key.Enter);
        Click(overlay, 300, 60, count: 2);
        Assert.Empty(ShotOf(overlay).State.Marks);
        Assert.NotNull(overlay.Surface.Lasso);

        // With two points the first one isn't a place to close at, just another point.
        Click(overlay, 102, 51);
        Assert.Empty(ShotOf(overlay).State.Marks);
        Assert.Equal(3, overlay.Surface.Lasso.Points.Count);
    });

    [Fact]
    public void A_tiny_loop_is_not_a_mark() => OnSta(() =>
    {
        var overlay = LassoThrough((100, 50), (102, 51), (101, 53));
        Press(overlay, System.Windows.Input.Key.Enter);

        Assert.Empty(ShotOf(overlay).State.Marks);
        Assert.NotNull(overlay.Surface.Lasso);
    });

    [Theory]
    [InlineData(System.Windows.Input.Key.Back, false)]
    [InlineData(System.Windows.Input.Key.Delete, false)]
    [InlineData(System.Windows.Input.Key.Z, true)]
    public void Points_can_be_taken_back_one_by_one(System.Windows.Input.Key key, bool ctrl) => OnSta(() =>
    {
        var overlay = LassoThrough((100, 50), (300, 60), (200, 200));

        Press(overlay, key, ctrl);
        Assert.Equal([new(100, 50), new(300, 60)], overlay.Surface.Lasso!.Points);
        Press(overlay, key, ctrl);
        Press(overlay, key, ctrl);

        Assert.Null(overlay.Surface.Lasso);
        Assert.Equal(Visibility.Visible, overlay.Toolbar.Visibility);
        Assert.Equal(Visibility.Collapsed, overlay.Toast.Visibility);
    });

    [Fact]
    public void Esc_drops_the_loop_but_not_the_shot() => OnSta(() =>
    {
        var overlay = LassoThrough((100, 50), (300, 60), (200, 200));
        var finished = false;
        overlay.Finished += _ => finished = true;

        Press(overlay, System.Windows.Input.Key.Escape);

        Assert.Null(overlay.Surface.Lasso);
        Assert.Empty(ShotOf(overlay).State.Marks);
        Assert.False(finished);
    });

    [Fact]
    public void A_click_on_a_badge_opens_that_mark_instead_of_starting_a_loop() => OnSta(() =>
    {
        var overlay = LassoThrough((100, 50), (300, 60), (200, 200), (100, 50));
        Invoke(overlay, "CommitEditor");
        var shot = ShotOf(overlay);
        var badge = ShotRenderer.BadgeRect(shot.State, 0, 0, 1.0, shot.VisibleBounds);

        Click(overlay, (int)(badge.X + badge.Width / 2), (int)(badge.Y + badge.Height / 2));
        Assert.Null(overlay.Surface.Lasso);
        Assert.Equal(Visibility.Visible, overlay.Editor.Visibility);
        Invoke(overlay, "CommitEditor");

        Click(overlay, 200, 100);
        Assert.NotNull(overlay.Surface.Lasso);
    });

    [Fact]
    public void The_line_follows_the_pointer_and_shows_when_a_click_would_close() => OnSta(() =>
    {
        var overlay = LassoThrough((100, 50), (300, 60), (200, 200));

        Invoke(overlay, "ShowLasso", new PixelPoint(150, 120));
        Assert.Equal((new PixelPoint(150, 120), false), (overlay.Surface.Lasso!.Pointer, overlay.Surface.Lasso.Closing));
        Invoke(overlay, "ShowLasso", new PixelPoint(104, 53));
        Assert.Equal((new PixelPoint(100, 50), true), (overlay.Surface.Lasso.Pointer, overlay.Surface.Lasso.Closing));
    });

    [Theory]
    [InlineData(200, 103, 200, 100)]     // nearly level
    [InlineData(97, 180, 100, 180)]      // nearly upright
    [InlineData(150, 154, 152, 152)]     // nearly diagonal
    [InlineData(60, 136, 62, 138)]       // the other diagonal
    [InlineData(390, 380, 300, 300)]     // cut at the bottom, still diagonal
    [InlineData(100, 100, 100, 100)]
    public void Shift_turns_the_line_to_the_nearest_45_degrees(int x, int y, int expectedX, int expectedY) => Assert.Equal(
        new PixelPoint(expectedX, expectedY),
        OverlayWindow.ToStraight(new PixelPoint(100, 100), new PixelPoint(x, y), View));

    [Fact]
    public void Pressing_1_returns_to_the_mark_tool_and_then_steps_through_the_shapes() => OnSta(() =>
    {
        var overlay = Overlay(MarkShape.Ellipse);
        overlay.RedactTool.IsChecked = true;

        Invoke(overlay, "PickMarkTool");
        Assert.True(overlay.MarkTool.IsChecked);
        Assert.Equal(MarkShape.Ellipse, overlay.Shape);

        Invoke(overlay, "PickMarkTool");
        Assert.Equal(MarkShape.Lasso, overlay.Shape);
        Invoke(overlay, "PickMarkTool");
        Assert.Equal(MarkShape.Rectangle, overlay.Shape);
    });
}
