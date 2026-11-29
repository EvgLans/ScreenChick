using System.Diagnostics;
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

public class BlurTests
{
    /// <summary>One-pixel stripes: anything that has been blurred at all turns grey.</summary>
    private static BitmapSource Stripes(int width, int height, Func<int, int, Color?>? except = null)
    {
        var pixels = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var color = except?.Invoke(x, y) ?? (x % 2 == 0 ? Colors.Black : Colors.White);
            var i = (y * width + x) * 4;
            (pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]) = (color.B, color.G, color.R, 255);
        }
        var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
        bitmap.Freeze();
        return bitmap;
    }

    private static byte[] Pixels(BitmapSource image)
    {
        var pixels = new byte[image.PixelWidth * image.PixelHeight * 4];
        new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0).CopyPixels(pixels, image.PixelWidth * 4, 0);
        return pixels;
    }

    private static bool IsSharp(BitmapSource image, int x, int y) =>
        PixelAt(image, x, y) == (x % 2 == 0 ? Colors.Black : Colors.White);

    // Edges repeat their last pixel, so right next to them the grey leans to black or white.
    private static bool IsGrey(BitmapSource image, int x, int y) => PixelAt(image, x, y).R is > 80 and < 175;

    private static Shot Striped(int blur, params Mark[] marks)
    {
        var shot = new Shot(Stripes(400, 300), 1.0);
        foreach (var mark in marks) shot.History.Apply(shot.State.AddMark(mark));
        shot.History.Apply(shot.State.WithBlur(blur));
        return shot;
    }

    private static readonly Mark Area = new(new PixelRect(100, 100, 120, 80), "");

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(10)]
    public void Everything_outside_the_area_is_blurred_and_everything_inside_is_untouched(int level) => OnSta(() =>
    {
        var final = ShotRenderer.RenderFinal(Striped(level, Area), 0);

        for (var y = 104; y < 176; y++)
        for (var x = 104; x < 216; x++)
            Assert.True(IsSharp(final, x, y), $"({x},{y}) inside");

        foreach (var (x, y) in new[] { (50, 150), (300, 150), (160, 50), (160, 250), (399, 299), (399, 0), (0, 299), (97, 190) })
            Assert.True(IsGrey(final, x, y), $"({x},{y}) outside is {PixelAt(final, x, y)}");
    });

    [Fact]
    public void Several_areas_all_stay_clear() => OnSta(() =>
    {
        var final = ShotRenderer.RenderFinal(Striped(5, Area, new Mark(new PixelRect(280, 200, 80, 60), "")), 0);

        Assert.True(IsSharp(final, 160, 140));
        Assert.True(IsSharp(final, 320, 230));
        Assert.True(IsGrey(final, 250, 190));
    });

    [Fact]
    public void An_oval_and_a_lasso_stay_clear_by_their_shape() => OnSta(() =>
    {
        var oval = ShotRenderer.RenderFinal(Striped(5, Area with { Shape = MarkShape.Ellipse }), 0);
        Assert.True(IsSharp(oval, 160, 140));
        Assert.True(IsGrey(oval, 103, 177));

        var triangle = Mark.Lasso([new(100, 100), new(300, 100), new(100, 280)]);
        var lasso = ShotRenderer.RenderFinal(Striped(5, triangle), 0);
        Assert.True(IsSharp(lasso, 130, 140));
        Assert.True(IsGrey(lasso, 290, 270));
    });

    [Fact]
    public void A_pin_keeps_a_spot_around_it_clear() => OnSta(() =>
    {
        var final = ShotRenderer.RenderFinal(Striped(5, new Mark(new PixelRect(200, 150, 0, 0), "")), 0);

        Assert.True(IsSharp(final, 200, 180));
        Assert.True(IsGrey(final, 200, 200));
    });

    [Fact]
    public void Without_marks_there_is_nothing_to_stand_out_so_nothing_is_blurred() => OnSta(() =>
    {
        var final = ShotRenderer.RenderFinal(Striped(10), 0);

        Assert.True(IsSharp(final, 200, 150));
        Assert.True(IsSharp(final, 201, 150));
    });

    [Fact]
    public void A_saved_picture_without_notes_keeps_the_blur() => OnSta(() =>
    {
        var clean = ShotRenderer.RenderClean(Striped(5, Area));

        Assert.True(IsSharp(clean, 160, 140));
        Assert.True(IsSharp(clean, 101, 140));
        Assert.True(IsGrey(clean, 300, 150));
    });

    [Fact]
    public void Nothing_under_a_redaction_seeps_into_the_blur() => OnSta(() =>
    {
        BitmapSource With(Color secret)
        {
            var shot = new Shot(Stripes(400, 300, (x, y) => x is >= 240 and < 260 && y is >= 140 and < 160 ? secret : null), 1.0);
            shot.History.Apply(shot.State.AddMark(Area));
            shot.History.Apply(shot.State.AddRedaction(new RedactionStroke([new PixelPoint(230, 150), new PixelPoint(270, 150)], 60)));
            shot.History.Apply(shot.State.WithBlur(10));
            return ShotRenderer.RenderFinal(shot, 0);
        }

        Assert.Equal(Pixels(With(Colors.Red)), Pixels(With(Colors.Lime)));
    });

    [Fact]
    public void Nothing_cropped_away_seeps_into_the_blur() => OnSta(() =>
    {
        BitmapSource With(Color outside)
        {
            var shot = new Shot(Stripes(400, 300, (x, _) => x >= 300 ? outside : null), 1.0);
            shot.History.Apply(shot.State.AddMark(Area));
            shot.History.Apply(shot.State.ApplyCrop(new PixelRect(50, 50, 250, 200)));
            shot.History.Apply(shot.State.WithBlur(10));
            return ShotRenderer.RenderFinal(shot, 0);
        }

        Assert.Equal(Pixels(With(Colors.Red)), Pixels(With(Colors.Lime)));
    });

    [Fact]
    public void A_later_redaction_crop_or_level_is_not_hidden_by_the_cached_blur() => OnSta(() =>
    {
        var shot = Striped(3, Area);
        var before = Pixels(ShotRenderer.RenderFinal(shot, 0));

        shot.History.Apply(shot.State.WithBlur(10));
        var stronger = ShotRenderer.RenderFinal(shot, 0);
        Assert.NotEqual(before, Pixels(stronger));

        shot.History.Apply(shot.State.AddRedaction(new RedactionStroke([new PixelPoint(300, 250)], 40)));
        var redacted = ShotRenderer.RenderFinal(shot, 0);
        // Just outside the redaction its darkness has spread, so the blur was made again.
        Assert.True(PixelAt(redacted, 300, 274).R < PixelAt(stronger, 300, 274).R - 10);

        shot.History.Apply(shot.State.ApplyCrop(new PixelRect(90, 90, 200, 150)));
        Assert.Equal(200, ShotRenderer.RenderFinal(shot, 0).PixelWidth);

        shot.History.Undo();
        shot.History.Undo();
        shot.History.Undo();
        Assert.Equal(before, Pixels(ShotRenderer.RenderFinal(shot, 0)));
    });

    public static TheoryData<string> LaterEdits => ["crop", "recrop", "redaction", "level"];

    [Theory]
    [MemberData(nameof(LaterEdits))]
    public void An_already_drawn_shot_looks_the_same_as_one_drawn_for_the_first_time(string edit) => OnSta(() =>
    {
        ShotState Edit(ShotState state) => edit switch
        {
            "crop" => state.ApplyCrop(new PixelRect(90, 90, 200, 150)),
            "recrop" => state.ApplyCrop(new PixelRect(20, 20, 350, 250)).ApplyCrop(new PixelRect(60, 80, 350, 200)),
            "redaction" => state.AddRedaction(new RedactionStroke([new PixelPoint(300, 250)], 40)),
            _ => state.WithBlur(9),
        };

        var drawn = Striped(5, Area);
        ShotRenderer.RenderFinal(drawn, 0);
        if (edit == "recrop")
        {
            drawn.History.Apply(drawn.State.ApplyCrop(new PixelRect(20, 20, 350, 250)));
            ShotRenderer.RenderFinal(drawn, 0);
        }
        drawn.History.Apply(Edit(drawn.State));

        var fresh = Striped(5, Area);
        fresh.History.Apply(Edit(fresh.State));

        Assert.Equal(Pixels(ShotRenderer.RenderFinal(fresh, 0)), Pixels(ShotRenderer.RenderFinal(drawn, 0)));
    });

    [Theory]
    [InlineData(0, 0)]
    [InlineData(7, 7)]
    [InlineData(25, 10)]
    [InlineData(-3, 0)]
    public void The_level_stays_within_its_range(int asked, int expected) =>
        Assert.Equal(expected, ShotState.Empty.WithBlur(asked).Blur);

    [Theory]
    [InlineData(2)]
    [InlineData(7.5)]
    [InlineData(20)]
    [InlineData(40)]
    public void Three_boxes_spread_as_much_as_the_gaussian(double sigma)
    {
        var variance = GaussianBlur.BoxRadii(sigma).Sum(r => ((2 * r + 1) * (2 * r + 1) - 1) / 12.0);
        Assert.InRange(Math.Sqrt(variance), sigma * 0.9, sigma * 1.1);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(3, 200)]
    [InlineData(200, 3)]
    [InlineData(97, 61)]
    public void A_plain_picture_of_any_size_stays_as_it_is_up_to_the_edges(int width, int height)
    {
        var color = Color.FromRgb(200, 120, 40);
        var blurred = GaussianBlur.Apply(Solid(width, height, color), 20);

        Assert.Equal((width, height), (blurred.PixelWidth, blurred.PixelHeight));
        foreach (var (x, y) in new[] { (0, 0), (width - 1, 0), (0, height - 1), (width - 1, height - 1), (width / 2, height / 2) })
            Assert.Equal(color, PixelAt(blurred, x, y));
    }

    [Fact]
    public void Blur_spreads_evenly_in_all_directions()
    {
        var dot = GaussianBlur.Apply(Stripes(101, 101, (x, y) => x is >= 45 and <= 55 && y is >= 45 and <= 55 ? Colors.White : Colors.Black), 6);

        var (left, right, up, down) = (PixelAt(dot, 38, 50).R, PixelAt(dot, 62, 50).R, PixelAt(dot, 50, 38).R, PixelAt(dot, 50, 62).R);
        Assert.True(left > 20);
        Assert.Equal(left, right);
        Assert.Equal(up, down);
        Assert.InRange(Math.Abs(left - up), 0, 1);
    }

    [Fact]
    public void A_4k_screen_blurs_fast_enough_to_drag_a_slider()
    {
        var screen = Stripes(3840, 2160);
        GaussianBlur.Apply(screen, 5);

        var watch = Stopwatch.StartNew();
        GaussianBlur.Apply(screen, 40);
        Assert.True(watch.ElapsedMilliseconds < 1500, $"{watch.ElapsedMilliseconds} ms");
    }

    // ----- overlay

    private static OverlayWindow Overlay(Shot shot, int level = OverlayWindow.DefaultBlurLevel) =>
        new(shot, 0, new Capture.PixelBounds(0, 0, 400, 300), MarkShape.Rectangle, level);

    private static void Invoke(OverlayWindow overlay, string method, params object[] args) =>
        typeof(OverlayWindow).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(overlay, args);

    [Fact]
    public void Dragging_the_slider_is_one_step_to_undo() => OnSta(() =>
    {
        var shot = new Shot(Solid(400, 300, Colors.White), 1.0);
        shot.History.Apply(shot.State.AddMark(Area));
        var overlay = Overlay(shot);

        Invoke(overlay, "SetBlur", true);
        Assert.Equal(OverlayWindow.DefaultBlurLevel, shot.State.Blur);
        for (var level = 5; level <= 9; level++) overlay.BlurSlider.Value = level;
        Assert.Equal(9, shot.State.Blur);

        Invoke(overlay, "Undo");
        Assert.Equal(0, shot.State.Blur);
        Assert.Single(shot.State.Marks);
        Assert.False(overlay.BlurButton.IsChecked);
        Assert.Equal(Visibility.Collapsed, overlay.BlurPanel.Visibility);

        Invoke(overlay, "Redo");
        Assert.Equal(9, shot.State.Blur);
        Assert.Equal(9, overlay.BlurSlider.Value);
        Assert.Equal(Visibility.Visible, overlay.BlurPanel.Visibility);
    });

    [Fact]
    public void Changing_the_level_after_other_work_does_not_swallow_that_work() => OnSta(() =>
    {
        var shot = new Shot(Solid(400, 300, Colors.White), 1.0);
        var overlay = Overlay(shot);
        Invoke(overlay, "SetBlur", true);
        shot.History.Apply(shot.State.AddMark(Area));

        overlay.BlurSlider.Value = 8;
        Invoke(overlay, "Undo");

        Assert.Single(shot.State.Marks);
        Assert.Equal(OverlayWindow.DefaultBlurLevel, shot.State.Blur);
    });

    [Fact]
    public void The_level_carries_over_but_each_shot_starts_without_blur() => OnSta(() =>
    {
        var first = Overlay(new Shot(Solid(400, 300, Colors.White), 1.0));
        Invoke(first, "SetBlur", true);
        first.BlurSlider.Value = 9;

        var second = Overlay(new Shot(Solid(400, 300, Colors.White), 1.0), first.BlurLevel);
        Assert.False(second.BlurButton.IsChecked);
        Invoke(second, "SetBlur", true);
        Assert.Equal(9, second.BlurSlider.Value);
    });

    [Fact]
    public void Reopening_a_blurred_shot_shows_its_own_level() => OnSta(() =>
    {
        var overlay = Overlay(Striped(7, Area), level: 2);

        Assert.True(overlay.BlurButton.IsChecked);
        Assert.Equal(7, overlay.BlurSlider.Value);
    });

    [Fact]
    public void Turning_blur_on_with_nothing_marked_says_what_to_do() => OnSta(() =>
    {
        var overlay = Overlay(new Shot(Solid(400, 300, Colors.White), 1.0));
        Invoke(overlay, "SetBlur", true);

        Assert.Equal(Visibility.Visible, overlay.Toast.Visibility);
        Assert.Equal(Localization.L.BlurNeedsMark, overlay.ToastText.Text);
    });
}
