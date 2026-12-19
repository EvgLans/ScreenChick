using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ScreenChick.Model;
using ScreenChick.Rendering;
using ScreenChick.UI;
using Xunit;
using static ScreenChick.Tests.RenderingTests;

namespace ScreenChick.Tests;

public class CollageAndSoundTests
{
    [Fact]
    public void Every_ui_sound_synthesizes_quiet_variations_with_single_done_chime()
    {
        Assert.True(UiSounds.VariationCount(UiSound.Stamp) >= 3);
        Assert.True(UiSounds.VariationCount(UiSound.Draw) >= 3);
        Assert.True(UiSounds.VariationCount(UiSound.Snap) >= 2);
        Assert.True(UiSounds.VariationCount(UiSound.Delete) >= 2);
        Assert.Equal(1, UiSounds.VariationCount(UiSound.Done));

        foreach (var sound in Enum.GetValues<UiSound>())
        for (var v = 0; v < UiSounds.VariationCount(sound); v++)
        {
            var wav = UiSounds.BuildWav(sound, v);
            Assert.True(wav.Length > 44, $"{sound}[{v}]");
            Assert.Equal("RIFF"u8.ToArray(), wav[0..4]);
            Assert.Equal("WAVE"u8.ToArray(), wav[8..12]);

            short maxAmp = 0;
            for (var i = 44; i + 1 < wav.Length; i += 2)
            {
                var sample = Math.Abs(BitConverter.ToInt16(wav, i));
                if (sample > maxAmp) maxAmp = (short)sample;
            }
            Assert.InRange(maxAmp, (short)400, (short)(short.MaxValue * 0.20));
        }
    }

    [Fact]
    public void High_res_grid_collage_preserves_crisp_resolution() => OnSta(() =>
    {
        List<CollageItem> items =
        [
            new(Solid(1920, 1080, Colors.White), "A"),
            new(Solid(1920, 1080, Colors.White), "B"),
            new(Solid(1920, 1080, Colors.White), "C"),
            new(Solid(1920, 1080, Colors.White), "D"),
        ];

        var (w, h) = CollageLayoutEngine.Apply(items, CollageLayout.Grid, gap: 20);
        Assert.True(w >= 3000, $"Expected high-res canvas >= 3000 px wide, got {w}x{h}");
        Assert.True(items[0].Width >= 1400, $"Expected each shot >= 1400 px wide, got {items[0].Width}");
    });

    [Theory]
    [InlineData(CollageLayout.Row)]
    [InlineData(CollageLayout.Column)]
    [InlineData(CollageLayout.Grid)]
    [InlineData(CollageLayout.HeroLeft)]
    [InlineData(CollageLayout.HeroTop)]
    [InlineData(CollageLayout.Cascade)]
    public void Every_collage_layout_places_all_items_inside_the_canvas(CollageLayout layout) => OnSta(() =>
    {
        List<CollageItem> items =
        [
            new(Solid(600, 400, Colors.SteelBlue), "A"),
            new(Solid(400, 500, Colors.MediumSeaGreen), "B"),
            new(Solid(500, 300, Colors.Coral), "C"),
        ];

        var (w, h) = CollageLayoutEngine.Apply(items, layout, gap: 16);

        Assert.True(w >= 120 && h >= 120);
        foreach (var item in items)
        {
            Assert.True(item.Width >= 40 && item.Height >= 40, $"{layout} {item.Label}");
            Assert.True(item.X >= 0 && item.Y >= 0, $"{layout} {item.Label}");
            Assert.True(item.X + item.Width <= w + 1 && item.Y + item.Height <= h + 1, $"{layout} {item.Label}");
        }
    });

    [Fact]
    public void Transparent_collage_produces_real_alpha_zero_background_pixels() => OnSta(() =>
    {
        List<CollageItem> items =
        [
            new(Solid(160, 120, Colors.CornflowerBlue), "A"),
            new(Solid(160, 120, Colors.OrangeRed), "B"),
        ];
        var (w, h) = CollageLayoutEngine.Apply(items, CollageLayout.Row, gap: 24);

        var rendered = CollageRenderer.Render(w, h, items, CollageBackground.Transparent, DrawingPalette.White, cornerRadius: 0, shadow: false);

        var converted = new FormatConvertedBitmap(rendered, PixelFormats.Bgra32, null, 0);
        var corner = new byte[4];
        converted.CopyPixels(new Int32Rect(2, 2, 1, 1), corner, 4, 0);
        Assert.Equal(0, corner[3]); // transparent corner

        var inside = new byte[4];
        converted.CopyPixels(new Int32Rect((int)(items[0].X + 40), (int)(items[0].Y + 40), 1, 1), inside, 4, 0);
        Assert.Equal(255, inside[3]); // opaque screenshot pixel
    });

    [Theory]
    [InlineData(CollageBackground.Solid)]
    [InlineData(CollageBackground.Transparent)]
    [InlineData(CollageBackground.Brand)]
    [InlineData(CollageBackground.Holiday)]
    public void Collage_window_builds_a_shot_ready_for_overlay_editing(CollageBackground bg) => OnSta(() =>
    {
        List<Shot> shots =
        [
            new(Solid(320, 200, Color.FromRgb(0x3B, 0x82, 0xF6)), 1.0),
            new(Solid(240, 260, Color.FromRgb(0x10, 0xB9, 0x81)), 1.0),
            new(Solid(280, 180, Color.FromRgb(0xF5, 0x9E, 0x0B)), 1.0),
        ];

        var win = new CollageWindow(shots);
        win.OpenCanvasWithSelected();
        win.CanvasSurface.BackgroundKind = bg;
        var image = win.RenderResult();

        Assert.True(image.PixelWidth > 200 && image.PixelHeight > 150);

        // Resulting image opens cleanly as an ordinary Shot with full annotation support.
        var combined = new Shot(image, 1.0, hasTransparency: bg == CollageBackground.Transparent);
        combined.History.Apply(combined.State.AddDrawing(new DrawnArrow(new(30, 30), new(180, 120), null, ArrowStyle.Classic, DrawingPalette.Red, 6)));
        var final = ShotRenderer.RenderFinal(combined, 0);
        Assert.Equal(image.PixelWidth, final.PixelWidth);
        Assert.Equal(image.PixelHeight, final.PixelHeight);
    });

    [Fact]
    public void Strip_shows_collage_button_only_when_two_or_more_shots_are_in_the_queue() => OnSta(() =>
    {
        var strip = new StripWindow();
        var queue = new ShotQueue();

        queue.Add(new Shot(Solid(100, 80, Colors.White), 1.0));
        strip.Refresh(queue);
        Assert.Equal(Visibility.Collapsed, strip.CollageButton.Visibility);

        queue.Add(new Shot(Solid(100, 80, Colors.LightGray), 1.0));
        strip.Refresh(queue);
        Assert.Equal(Visibility.Visible, strip.CollageButton.Visibility);
    });

    [Fact]
    public void Side_dock_sticker_bar_does_not_clip_upload_button() => OnSta(() =>
    {
        var overlay = new OverlayWindow(
            new Shot(Solid(500, 400, Colors.White), 1.0), 0, new Capture.PixelBounds(0, 0, 500, 400),
            MarkShape.Rectangle, OverlayWindow.DefaultBlurLevel, null, ToolbarDock.Left);
        overlay.StickerTool.IsChecked = true;

        var bar = overlay.ToolOptionsBar;
        bar.Measure(new Size(overlay.ToolOptionsBar.MaxWidth, 600));
        bar.Arrange(new Rect(bar.DesiredSize));

        var plusRect = overlay.UploadStickerButton.TransformToAncestor(bar).TransformBounds(new Rect(overlay.UploadStickerButton.RenderSize));
        Assert.True(plusRect.Right <= bar.DesiredSize.Width + 0.5, $"Upload button clipped: right={plusRect.Right}, barWidth={bar.DesiredSize.Width}");
    });
}
