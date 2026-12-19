using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ScreenChick.Model;
using ScreenChick.Rendering;
using ScreenChick.Settings;
using ScreenChick.UI;
using Xunit;
using static ScreenChick.Tests.RenderingTests;

namespace ScreenChick.Tests;

public class DrawingTests
{
    private static readonly Color Page = Color.FromRgb(235, 240, 248);

    private static OverlayWindow Overlay(DrawingOptions? options = null) =>
        new(new Shot(Solid(500, 400, Page), 1.0), 0, new Capture.PixelBounds(0, 0, 500, 400),
            MarkShape.Rectangle, OverlayWindow.DefaultBlurLevel, options);

    private static object? Invoke(OverlayWindow overlay, string method, params object[] args) =>
        typeof(OverlayWindow).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(overlay, args);

    private static void SetField(OverlayWindow overlay, string field, object value) =>
        typeof(OverlayWindow).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(overlay, value);

    private static int CountNonBackground(BitmapSource image, Color background)
    {
        var converted = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
        var pixels = new byte[image.PixelWidth * image.PixelHeight * 4];
        converted.CopyPixels(pixels, image.PixelWidth * 4, 0);
        var changed = 0;
        for (var i = 0; i < pixels.Length; i += 4)
        {
            if (pixels[i] != background.B || pixels[i + 1] != background.G || pixels[i + 2] != background.R)
                changed++;
        }
        return changed;
    }

    private static BitmapSource Stripes(int width, int height)
    {
        var pixels = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var c = x % 2 == 0 ? Colors.Black : Colors.White;
            var i = (y * width + x) * 4;
            (pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]) = (c.B, c.G, c.R, 255);
        }
        var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
        bitmap.Freeze();
        return bitmap;
    }

    [Fact]
    public void Freehand_and_straight_lines_draw_with_their_color_and_thickness() => OnSta(() =>
    {
        var shot = new Shot(Solid(400, 300, Page), 1.0);
        var blue = DrawingPalette.Blue;
        var green = DrawingPalette.Green;

        shot.History.Apply(shot.State.AddDrawing(new DrawnLine([new(40, 60), new(200, 60)], blue, 4)));
        shot.History.Apply(shot.State.AddDrawing(new DrawnLine([new(40, 140), new(120, 170), new(200, 140)], green, 14)));

        var final = ShotRenderer.RenderFinal(shot, 0);

        Assert.Equal(DrawingRenderer.ToMediaColor(blue), PixelAt(final, 120, 60));
        Assert.Equal(Page, PixelAt(final, 120, 65));
        Assert.Equal(DrawingRenderer.ToMediaColor(green), PixelAt(final, 120, 170));
        Assert.Equal(DrawingRenderer.ToMediaColor(green), PixelAt(final, 120, 175));
    });

    [Fact]
    public void Single_point_line_still_leaves_a_dot() => OnSta(() =>
    {
        var shot = new Shot(Solid(200, 200, Page), 1.0);
        shot.History.Apply(shot.State.AddDrawing(new DrawnLine([new(100, 100)], DrawingPalette.Red, 16)));

        var final = ShotRenderer.RenderFinal(shot, 0);

        Assert.Equal(DrawingRenderer.ToMediaColor(DrawingPalette.Red), PixelAt(final, 100, 100));
    });

    [Theory]
    [InlineData(ArrowStyle.Classic, false)]
    [InlineData(ArrowStyle.Classic, true)]
    [InlineData(ArrowStyle.Open, false)]
    [InlineData(ArrowStyle.Open, true)]
    [InlineData(ArrowStyle.Double, false)]
    [InlineData(ArrowStyle.Double, true)]
    [InlineData(ArrowStyle.Block, false)]
    [InlineData(ArrowStyle.Block, true)]
    public void Every_arrow_style_renders_straight_and_curved(ArrowStyle style, bool curved) => OnSta(() =>
    {
        var shot = new Shot(Solid(400, 300, Page), 1.0);
        var start = new PixelPoint(60, 180);
        var end = new PixelPoint(340, 180);
        PixelPoint? bend = curved ? new PixelPoint(200, 90) : null;
        shot.History.Apply(shot.State.AddDrawing(new DrawnArrow(start, end, bend, style, DrawingPalette.Orange, 6)));

        var final = ShotRenderer.RenderFinal(shot, 0);

        Assert.True(CountNonBackground(final, Page) > 400, $"{style}, curved={curved}");
        if (curved)
        {
            Assert.NotEqual(Page, PixelAt(final, 200, 90));
            Assert.Equal(Page, PixelAt(final, 200, 180));
        }
        else
        {
            Assert.NotEqual(Page, PixelAt(final, 200, 180));
            Assert.Equal(Page, PixelAt(final, 200, 90));
        }
    });

    [Fact]
    public void Arrow_start_end_and_bend_handles_move_and_undo_in_one_step() => OnSta(() =>
    {
        var overlay = Overlay(DrawingOptions.Default with { ArrowCurved = true });
        var shot = overlay.Surface.Shot!;
        SetField(overlay, "_dragStart", new PixelPoint(60, 200));

        var arrow = overlay.MakeArrow(new PixelPoint(300, 200), shift: false)!;
        shot.History.Apply(shot.State.AddDrawing(arrow));
        SetField(overlay, "_activeArrow", arrow);

        Assert.Equal(ArrowHandleKind.Start, overlay.HitTestArrowHandle(new PixelPoint(62, 198)));
        Assert.Equal(ArrowHandleKind.End, overlay.HitTestArrowHandle(new PixelPoint(298, 202)));
        Assert.Equal(ArrowHandleKind.Bend, overlay.HitTestArrowHandle(arrow.BendPoint!.Value));

        overlay.UpdateArrowHandle(ArrowHandleKind.Start, new PixelPoint(100, 240), shift: false);
        overlay.UpdateArrowHandle(ArrowHandleKind.End, new PixelPoint(360, 160), shift: false);
        overlay.UpdateArrowHandle(ArrowHandleKind.Bend, new PixelPoint(230, 80), shift: false);

        var updated = Assert.IsType<DrawnArrow>(Assert.Single(shot.State.Drawings));
        Assert.Equal(new PixelPoint(100, 240), updated.Start);
        Assert.Equal(new PixelPoint(360, 160), updated.End);
        Assert.Equal(new PixelPoint(230, 80), updated.BendPoint);

        Invoke(overlay, "Undo");
        Assert.Empty(shot.State.Drawings);
        Assert.Null(overlay.Surface.ArrowEditHandles);
    });

    [Theory]
    [InlineData("#F4511E", 0xF4, 0x51, 0x1E)]
    [InlineData("1E88E5", 0x1E, 0x88, 0xE5)]
    [InlineData("#0f8", 0x00, 0xFF, 0x88)]
    public void Hex_color_parsing_accepts_short_and_full_codes(string input, byte r, byte g, byte b)
    {
        Assert.True(StrokeColor.TryParseHex(input, out var color));
        Assert.Equal(new StrokeColor(r, g, b), color);
        Assert.Equal($"#{r:X2}{g:X2}{b:X2}", color.ToHex());
    }

    [Fact]
    public void Hex_and_rgb_picker_updates_active_color_in_both_directions() => OnSta(() =>
    {
        var overlay = Overlay();
        overlay.LineTool.IsChecked = true;
        Invoke(overlay, "OnToggleColorPicker", overlay, new RoutedEventArgs());

        overlay.ColorPickerPopup.HexBox.Text = "#12AB34";
        Assert.Equal(new StrokeColor(0x12, 0xAB, 0x34), overlay.DrawingOptions.Color);
        Assert.Equal(0x12, (int)overlay.ColorPickerPopup.RedSlider.Value);
        Assert.Equal("171", overlay.ColorPickerPopup.GreenBox.Text);
        Assert.Equal(0x34, (int)overlay.ColorPickerPopup.BlueSlider.Value);

        overlay.ColorPickerPopup.RedSlider.Value = 200;
        Assert.Equal("#C8AB34", overlay.ColorPickerPopup.HexBox.Text);
        Assert.Equal(new StrokeColor(200, 0xAB, 0x34), overlay.DrawingOptions.Color);
    });

    [Fact]
    public void Every_sticker_renders_non_empty_color_pixels_and_belongs_to_a_category() => OnSta(() =>
    {
        var all = Enum.GetValues<StickerKind>();
        Assert.Equal(all.Length, StickerCatalog.Popular.Length + StickerCatalog.Cute.Length + StickerCatalog.Holiday.Length);

        foreach (var kind in all)
        {
            var shot = new Shot(Solid(120, 120, Page), 1.0);
            shot.History.Apply(shot.State.AddDrawing(new DrawnSticker(kind, new(60, 60), 72)));

            var final = ShotRenderer.RenderFinal(shot, 0);
            var changed = CountNonBackground(final, Page);
            Assert.True(changed > 250, $"Sticker {kind} drew only {changed} pixels");
        }
    });

    [Fact]
    public void Garland_and_tinsel_snap_edge_to_edge_to_form_a_chain() => OnSta(() =>
    {
        var overlay = Overlay();
        var shot = overlay.Surface.Shot!;
        shot.History.Apply(shot.State.AddDrawing(new DrawnSticker(StickerKind.Garland, new(120, 100), 80)));

        // Aiming near the right edge of the first garland snaps seamlessly to (200, 100).
        var snapped = overlay.SnapChainSticker(StickerKind.Garland, 80, new PixelPoint(208, 106), excludeIndex: -1);
        Assert.Equal(new PixelPoint(200, 100), snapped);

        // Aiming far away does not snap.
        var far = overlay.SnapChainSticker(StickerKind.Garland, 80, new PixelPoint(350, 250), excludeIndex: -1);
        Assert.Equal(new PixelPoint(350, 250), far);
    });

    [Fact]
    public void Dragging_a_sticker_moves_it_while_clicking_places_a_new_one_on_top() => OnSta(() =>
    {
        var overlay = Overlay(DrawingOptions.Default with { Sticker = StickerKind.SantaHat, StickerSize = 60 });
        var shot = overlay.Surface.Shot!;
        shot.History.Apply(shot.State.AddDrawing(new DrawnSticker(StickerKind.DuckLogo, new(200, 200), 80)));

        // Hit test finds the duck
        Assert.Equal(0, overlay.FindStickerAt(new PixelPoint(200, 200)));

        // Dragging > 6px moves the duck
        SetField(overlay, "_dragStart", new PixelPoint(200, 200));
        SetField(overlay, "_moveIndex", 0);
        SetField(overlay, "_moveOriginal", shot.State.Drawings[0]);
        SetField(overlay, "_moveGrabOffset", new PixelPoint(0, 0));
        SetField(overlay, "_moveStarted", false);

        Invoke(overlay, "UpdateStickerMove", new PixelPoint(260, 210));
        var moved = Assert.IsType<DrawnSticker>(Assert.Single(shot.State.Drawings));
        Assert.Equal(new PixelPoint(260, 210), moved.Center);

        // Undo returns it to its original position
        Invoke(overlay, "Undo");
        var back = Assert.IsType<DrawnSticker>(Assert.Single(shot.State.Drawings));
        Assert.Equal(new PixelPoint(200, 200), back.Center);
    });

    [Theory]
    [InlineData(TextFont.Sans, false)]
    [InlineData(TextFont.Serif, true)]
    [InlineData(TextFont.Mono, false)]
    [InlineData(TextFont.Handwriting, false)]
    [InlineData(TextFont.Display, true)]
    public void Text_renders_in_all_fonts_with_custom_hex_color(TextFont font, bool bold) => OnSta(() =>
    {
        var shot = new Shot(Solid(400, 200, Page), 1.0);
        var custom = new StrokeColor(0x0D, 0x94, 0x88);
        shot.History.Apply(shot.State.AddDrawing(new DrawnText("Привет ScreenChick!", new(40, 60), font, 28, custom, bold)));

        var final = ShotRenderer.RenderFinal(shot, 0);
        Assert.True(CountNonBackground(final, Page) > 150, $"{font}");

        var clean = ShotRenderer.RenderClean(shot);
        Assert.True(CountNonBackground(clean, Page) > 150, $"{font} clean");
    });

    [Fact]
    public void Inline_text_editor_adds_edits_and_deletes_when_cleared() => OnSta(() =>
    {
        var overlay = Overlay(DrawingOptions.Default with { TextFont = TextFont.Mono, TextSize = 26, TextBold = true });
        var shot = overlay.Surface.Shot!;

        overlay.OpenTextEditor(new PixelPoint(80, 90), editIndex: -1);
        overlay.TextOverlayBox.Text = "Первая строка";
        overlay.CommitTextEditor();

        var added = Assert.IsType<DrawnText>(Assert.Single(shot.State.Drawings));
        Assert.Equal("Первая строка", added.Text);
        Assert.Equal(TextFont.Mono, added.Font);
        Assert.True(added.Bold);

        // Reopen and edit
        overlay.OpenTextEditor(added.Position, editIndex: 0);
        overlay.TextOverlayBox.Text = "Обновлено";
        overlay.CommitTextEditor();
        Assert.Equal("Обновлено", Assert.IsType<DrawnText>(Assert.Single(shot.State.Drawings)).Text);

        // Clear text removes the item
        overlay.OpenTextEditor(added.Position, editIndex: 0);
        overlay.TextOverlayBox.Text = "   ";
        overlay.CommitTextEditor();
        Assert.Empty(shot.State.Drawings);
    });

    [Theory]
    [InlineData(WatermarkFrame.None)]
    [InlineData(WatermarkFrame.Circle)]
    [InlineData(WatermarkFrame.Triangle)]
    [InlineData(WatermarkFrame.Square)]
    public void Watermark_stamps_render_in_all_frames_and_survive_clean_save(WatermarkFrame frame) => OnSta(() =>
    {
        var shot = new Shot(Solid(400, 300, Page), 1.0);
        shot.History.Apply(shot.State.AddDrawing(
            new DrawnWatermarkStamp("CONFIDENTIAL", new(200, 150), frame, 24, DrawingPalette.Red, 0.55)));

        var final = ShotRenderer.RenderFinal(shot, 0);
        var clean = ShotRenderer.RenderClean(shot);

        Assert.True(CountNonBackground(final, Page) > 300, $"{frame}");
        Assert.True(CountNonBackground(clean, Page) > 300, $"{frame} clean");
    });

    [Fact]
    public void Watermark_band_and_fullscreen_modes_all_render() => OnSta(() =>
    {
        var bandShot = new Shot(Solid(400, 200, Page), 1.0);
        bandShot.History.Apply(bandShot.State.AddDrawing(new DrawnWatermarkBand("DEMO", 100, 22, DrawingPalette.Dark, 0.45)));
        Assert.True(CountNonBackground(ShotRenderer.RenderClean(bandShot), Page) > 400);

        foreach (var mode in new[] { WatermarkMode.TileHorizontal, WatermarkMode.TileDiagonal })
        foreach (var blur in new[] { false, true })
        {
            var shot = new Shot(Solid(400, 300, Page), 1.0);
            shot.History.Apply(shot.State.WithWatermark(new FullscreenWatermark("ScreenChick", mode, 24, DrawingPalette.Dark, 0.40, blur)));
            Assert.True(CountNonBackground(ShotRenderer.RenderClean(shot), Page) > 800, $"{mode} blur={blur}");
        }
    });

    [Theory]
    [InlineData(WatermarkMode.TileHorizontal)]
    [InlineData(WatermarkMode.TileDiagonal)]
    public void Blurred_stripes_watermark_works_for_both_horizontal_and_diagonal_modes(WatermarkMode mode) => OnSta(() =>
    {
        var shot = new Shot(Stripes(400, 320), 1.0);
        shot.History.Apply(shot.State.WithWatermark(
            new FullscreenWatermark("PROTECTED", mode, 24, DrawingPalette.White, 0.25, BlurStripes: true)));

        var final = ShotRenderer.RenderClean(shot);

        var grey = 0;
        var sharp = 0;
        for (var y = 10; y < 310; y += 5)
        {
            var c = PixelAt(final, 120, y);
            if (c.R is > 60 and < 200) grey++;
            else if (c == Colors.Black) sharp++;
        }

        Assert.True(grey >= 4, $"{mode}: expected blurred stripes, found {grey}");
        Assert.True(sharp >= 4, $"{mode}: expected clear stripes between blurred ones, found {sharp}");
    });

    [Fact]
    public void Delete_tool_highlights_and_removes_marks_drawings_and_redactions() => OnSta(() =>
    {
        var overlay = Overlay();
        var shot = overlay.Surface.Shot!;
        shot.History.Apply(shot.State
            .AddRedaction(new RedactionStroke([new(20, 320), new(180, 320)], 20))
            .AddDrawing(new DrawnLine([new(30, 50), new(200, 50)], DrawingPalette.Blue, 8))
            .AddDrawing(new DrawnArrow(new(30, 120), new(220, 120), null, ArrowStyle.Classic, DrawingPalette.Orange, 6))
            .AddDrawing(new DrawnSticker(StickerKind.DuckLogo, new(340, 100), 70))
            .AddDrawing(new DrawnText("Hello", new(300, 220), TextFont.Sans, 28, DrawingPalette.Dark))
            .AddMark(new PixelRect(260, 300, 90, 50)));

        // Delete mark
        Assert.True(overlay.TryDeleteAt(new PixelPoint(300, 325)));
        Assert.Empty(shot.State.Marks);

        // Delete sticker, line, arrow, text
        Assert.True(overlay.TryDeleteAt(new PixelPoint(340, 100)));
        Assert.True(overlay.TryDeleteAt(new PixelPoint(110, 50)));
        Assert.True(overlay.TryDeleteAt(new PixelPoint(120, 120)));
        Assert.True(overlay.TryDeleteAt(new PixelPoint(320, 232)));
        Assert.Empty(shot.State.Drawings);

        // Delete redaction
        Assert.True(overlay.TryDeleteAt(new PixelPoint(100, 320)));
        Assert.Empty(shot.State.Redactions);

        // Undo restores the deleted redaction
        Invoke(overlay, "Undo");
        Assert.Single(shot.State.Redactions);
    });

    [Fact]
    public void Hsv_color_square_and_hue_bar_sync_with_hex_and_rgb() => OnSta(() =>
    {
        var overlay = Overlay();
        overlay.LineTool.IsChecked = true;
        Invoke(overlay, "OnToggleColorPicker", overlay, new RoutedEventArgs());

        overlay.SetColorFromHue(120); // Pure green hue
        overlay.SetColorFromSv(1.0, 1.0);
        Assert.Equal(new StrokeColor(0, 255, 0), overlay.DrawingOptions.Color);
        Assert.Equal("#00FF00", overlay.ColorPickerPopup.HexBox.Text);

        overlay.SetColorFromSv(0.0, 0.5); // Mid grey
        Assert.Equal(new StrokeColor(128, 128, 128), overlay.DrawingOptions.Color);
    });

    [Fact]
    public void Eyedropper_samples_exact_pixel_and_records_recent_color() => OnSta(() =>
    {
        RecentColors.Clear();
        var targetColor = new StrokeColor(0xFC, 0xCA, 0x00);
        var shot = new Shot(Solid(300, 200, Page), 1.0);
        shot.History.Apply(shot.State.AddDrawing(new DrawnShape(new PixelRect(100, 60, 80, 80), GeometricKind.Rectangle, targetColor, 4, Filled: true)));

        var overlay = new OverlayWindow(shot, 0, new Capture.PixelBounds(0, 0, 300, 200));
        overlay.LineTool.IsChecked = true;
        overlay.BeginEyedropper();
        overlay.PickEyedropperAt(new PixelPoint(140, 100));

        Assert.Equal(targetColor, overlay.DrawingOptions.Color);
        Assert.Contains(targetColor, RecentColors.All);
        Assert.Null(overlay.Surface.Eyedropper);
    });

    [Theory]
    [InlineData(GeometricKind.Rectangle, false)]
    [InlineData(GeometricKind.Rectangle, true)]
    [InlineData(GeometricKind.Ellipse, false)]
    [InlineData(GeometricKind.Ellipse, true)]
    [InlineData(GeometricKind.Triangle, false)]
    [InlineData(GeometricKind.Triangle, true)]
    [InlineData(GeometricKind.Diamond, false)]
    [InlineData(GeometricKind.Diamond, true)]
    [InlineData(GeometricKind.Star, false)]
    [InlineData(GeometricKind.Star, true)]
    public void Geometric_shapes_render_both_outline_and_filled(GeometricKind kind, bool filled) => OnSta(() =>
    {
        var shot = new Shot(Solid(240, 240, Page), 1.0);
        var color = DrawingPalette.Blue;
        shot.History.Apply(shot.State.AddDrawing(new DrawnShape(new PixelRect(40, 40, 160, 160), kind, color, 6, filled)));

        var final = ShotRenderer.RenderClean(shot);
        Assert.True(CountNonBackground(final, Page) > 400, $"{kind} filled={filled}");

        var center = PixelAt(final, 120, 120);
        if (filled) Assert.Equal(DrawingRenderer.ToMediaColor(color), center);
        else Assert.Equal(Page, center);
    });

    [Fact]
    public void Rect_handles_resize_and_move_crop_and_marks_within_bounds()
    {
        var bounds = new PixelRect(0, 0, 500, 400);
        var rect = new PixelRect(100, 80, 200, 150);

        Assert.Equal(RectHandleKind.TopLeft, OverlayWindow.HitTestRectHandle(rect, new(102, 82), true, 1.0));
        Assert.Equal(RectHandleKind.BottomRight, OverlayWindow.HitTestRectHandle(rect, new(298, 228), true, 1.0));
        Assert.Equal(RectHandleKind.Right, OverlayWindow.HitTestRectHandle(rect, new(300, 150), true, 1.0));
        Assert.Equal(RectHandleKind.Move, OverlayWindow.HitTestRectHandle(rect, new(200, 155), true, 1.0));
        Assert.Equal(RectHandleKind.None, OverlayWindow.HitTestRectHandle(rect, new(200, 155), false, 1.0));

        // Resize right edge wider
        var wider = OverlayWindow.ApplyRectHandle(rect, RectHandleKind.Right, 50, 0, bounds, 16);
        Assert.Equal(new PixelRect(100, 80, 250, 150), wider);

        // Move whole crop clamped inside bounds
        var moved = OverlayWindow.ApplyRectHandle(rect, RectHandleKind.Move, 300, 300, bounds, 16);
        Assert.Equal(new PixelRect(300, 250, 200, 150), moved);

        // Resizing a mark keeps its comment and shape
        var state = ShotState.Empty.AddMark(new Mark(rect, "Важно", MarkShape.Ellipse));
        var resizedState = state.ResizeMark(0, wider);
        Assert.Equal(wider, resizedState.Marks[0].Area);
        Assert.Equal("Важно", resizedState.Marks[0].Comment);
        Assert.Equal(MarkShape.Ellipse, resizedState.Marks[0].Shape);
    }

    [Theory]
    [InlineData(ToolbarDock.Top, Orientation.Horizontal, VerticalAlignment.Top, HorizontalAlignment.Center)]
    [InlineData(ToolbarDock.Bottom, Orientation.Horizontal, VerticalAlignment.Bottom, HorizontalAlignment.Center)]
    [InlineData(ToolbarDock.Left, Orientation.Vertical, VerticalAlignment.Center, HorizontalAlignment.Left)]
    [InlineData(ToolbarDock.Right, Orientation.Vertical, VerticalAlignment.Center, HorizontalAlignment.Right)]
    public void Toolbar_can_dock_horizontally_or_vertically_on_all_four_edges(
        ToolbarDock dock, Orientation expectedOrientation, VerticalAlignment expectedV, HorizontalAlignment expectedH) => OnSta(() =>
    {
        var overlay = Overlay();
        overlay.ApplyToolbarDock(dock);

        Assert.Equal(dock, overlay.ToolbarDock);
        Assert.Equal(expectedOrientation, overlay.PrimaryBarStack.Orientation);
        Assert.Equal(expectedV, overlay.Toolbar.VerticalAlignment);
        Assert.Equal(expectedH, overlay.Toolbar.HorizontalAlignment);
    });

    [Fact]
    public void Custom_sticker_import_and_rendering_work_end_to_end() => OnSta(() =>
    {
        var folder = Path.Combine(Path.GetTempPath(), "screenchick-custom-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(folder);
            var srcFile = Path.Combine(folder, "my-duck.png");
            File.WriteAllBytes(srcFile, Paste.ClipboardPayload.EncodePng(Solid(40, 40, Colors.Magenta)));

            var targetDir = Path.Combine(folder, "imported");
            var imported = CustomAssets.ImportSticker(srcFile, targetDir);
            Assert.NotNull(imported);
            Assert.Single(CustomAssets.ListStickers(targetDir));

            var shot = new Shot(Solid(120, 120, Page), 1.0);
            shot.History.Apply(shot.State.AddDrawing(new DrawnSticker(StickerKind.DuckLogo, new(60, 60), 60, imported)));
            var rendered = ShotRenderer.RenderClean(shot);
            Assert.Equal(Colors.Magenta, PixelAt(rendered, 60, 60));
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    });

    [Fact]
    public void Overlay_hotkeys_5_to_9_select_new_tools_and_cycle_modes() => OnSta(() =>
    {
        var overlay = Overlay();

        Invoke(overlay, "PickLineTool");
        Assert.True(overlay.LineTool.IsChecked);
        Assert.Equal(LineMode.Freehand, overlay.DrawingOptions.LineMode);
        Invoke(overlay, "PickLineTool");
        Assert.Equal(LineMode.Straight, overlay.DrawingOptions.LineMode);

        Invoke(overlay, "PickArrowTool");
        Assert.True(overlay.ArrowTool.IsChecked);
        Assert.False(overlay.DrawingOptions.ArrowCurved);
        Invoke(overlay, "PickArrowTool");
        Assert.True(overlay.DrawingOptions.ArrowCurved);

        Invoke(overlay, "PickStickerTool");
        Assert.True(overlay.StickerTool.IsChecked);
        Assert.Equal(StickerCategory.Popular, StickerCatalog.CategoryOf(overlay.DrawingOptions.Sticker));
        Invoke(overlay, "PickStickerTool");
        Assert.Equal(StickerCategory.Cute, StickerCatalog.CategoryOf(overlay.DrawingOptions.Sticker));
        Invoke(overlay, "PickStickerTool");
        Assert.Equal(StickerCategory.Holiday, StickerCatalog.CategoryOf(overlay.DrawingOptions.Sticker));

        overlay.TextTool.IsChecked = true;
        Assert.Equal(Visibility.Visible, overlay.TextOptionsPanel.Visibility);
        Assert.Equal(Visibility.Visible, overlay.ColorBarPanel.Visibility);

        overlay.WatermarkTool.IsChecked = true;
        Assert.Equal(Visibility.Visible, overlay.WatermarkOptionsPanel.Visibility);
    });

    [Fact]
    public void Drawing_options_carry_over_to_the_next_overlay() => OnSta(() =>
    {
        var saved = new DrawingOptions(
            new StrokeColor(0x12, 0x34, 0x56), LineMode.Straight, 12, ArrowStyle.Block, true, 9,
            StickerKind.Garland, 96, TextFont.Handwriting, 36, true,
            "© Studio", WatermarkMode.TileDiagonal, WatermarkFrame.Circle, 30, new StrokeColor(0xAA, 0xBB, 0xCC), 0.55, WatermarkBlur: true);

        var overlay = Overlay(saved);

        Assert.Equal(saved, overlay.DrawingOptions);
        Assert.True(overlay.LineStraightMode.IsChecked);
        Assert.True(overlay.ArrowCurvedMode.IsChecked);
        Assert.True(overlay.ArrowBlockStyle.IsChecked);
        Assert.True(overlay.HolidayCategory.IsChecked);
        Assert.True(overlay.FontHandButton.IsChecked);
        Assert.True(overlay.TextBoldButton.IsChecked);
        Assert.Equal("© Studio", overlay.WatermarkTextBox.Text);
        Assert.True(overlay.WmDiagonalMode.IsChecked);
        Assert.True(overlay.WmBlurToggle.IsChecked);
        Assert.True(overlay.WmFrameCircle.IsChecked);
    });
}
