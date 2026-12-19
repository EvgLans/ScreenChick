using System.Collections.Immutable;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using ScreenChick.Capture;
using ScreenChick.Input;
using ScreenChick.Localization;
using ScreenChick.Model;
using ScreenChick.Native;
using ScreenChick.Rendering;
using ScreenChick.Settings;

namespace ScreenChick.UI;

public partial class OverlayWindow : Window
{
    private const int ClickThreshold = 4;
    private const int MoveDragThreshold = 6;
    private const int MinCropSize = 16;
    private const int MinMarkResizeSize = 10;
    private const int MinBrush = 8;
    private const int MaxBrush = 160;
    private const int MinLineThickness = 2;
    private const int MaxLineThickness = 24;
    private const int MinArrowThickness = 2;
    private const int MaxArrowThickness = 20;
    private const int MinShapeThickness = 1;
    private const int MaxShapeThickness = 20;
    private const int MinStickerSize = 28;
    private const int MaxStickerSize = 160;
    private const int MinTextSize = 12;
    private const int MaxTextSize = 96;
    private const int MinWatermarkSize = 14;
    private const int MaxWatermarkSize = 96;
    private const int LassoCloseDistance = 10;
    private const int LassoMinPoints = 3;
    private const int HandleHitRadius = 14;
    internal const int DefaultBlurLevel = 4;

    private enum DragKind
    {
        None, Mark, MarkResize, Redact, Crop, CropResize, Line, Arrow, Shape,
        ArrowStart, ArrowEnd, ArrowBend,
        StickerNew, StickerMaybeMove,
        TextMaybeMove,
        WatermarkStampNew, WatermarkStampMaybeMove,
        WatermarkBandNew, WatermarkBandMaybeMove,
    }

    internal enum DeleteKind { Mark, Drawing, Redaction }
    internal readonly record struct DeleteTarget(DeleteKind Kind, int Index, Rect Bounds);

    private readonly Shot _shot;
    private readonly int _shotIndex;
    private readonly PixelBounds _monitor;
    private readonly ShotState _stateWhenOpened;
    private readonly Dictionary<StrokeColor, Border> _colorSwatches = [];
    private readonly Dictionary<StrokeColor, Border> _wmColorSwatches = [];

    private DragKind _drag;
    private PixelPoint _dragStart;
    private List<PixelPoint>? _strokePoints;
    private List<PixelPoint>? _lasso;
    private int _brush;

    // Drawing preferences
    private StrokeColor _color;
    private LineMode _lineMode;
    private int _lineThickness;
    private ArrowStyle _arrowStyle;
    private bool _arrowCurved;
    private int _arrowThickness;
    private GeometricKind _geoShapeKind;
    private bool _geoShapeFilled;
    private int _geoShapeThickness;
    private StickerKind _sticker;
    private string? _customStickerPath;
    private StickerCategory _stickerCategory;
    private int _stickerSize;
    private TextFont _textFont;
    private string? _customFontPath;
    private int _textSize;
    private bool _textBold;
    private string _watermarkText;
    private WatermarkMode _watermarkMode;
    private WatermarkFrame _watermarkFrame;
    private int _watermarkSize;
    private StrokeColor _watermarkColor;
    private double _watermarkOpacity;
    private bool _watermarkBlur;

    // Eyedropper state
    private bool _eyedropperActive;
    private byte[]? _eyedropperPixels;
    private int _eyedropperStride;
    private int _eyedropperW;
    private int _eyedropperH;
    private int _eyedropperOffX;
    private int _eyedropperOffY;

    // Crop & mark resize state
    private RectHandleKind _rectResizeHandle;
    private PixelRect _rectResizeOrigin;
    private int _markResizeIndex = -1;
    private bool _markResizeCommitted;

    // Interactive editing state
    private DrawnArrow? _activeArrow;
    private int _moveIndex = -1;
    private PixelPoint _moveGrabOffset;
    private DrawingItem? _moveOriginal;
    private bool _moveStarted;
    private PixelPoint? _lastHoverPoint;

    // Inline text editor state
    private bool _textEditorOpen;
    private PixelPoint _textEditPosition;
    private int _textEditIndex = -1;

    // Mark comment editor state
    private int _editIndex = -1;
    private bool _editIsNew;

    private bool _escapeArmed;
    private bool _finished;
    private bool _refreshing;
    private ShotState? _blurStep;
    private ShotState? _watermarkStep;

    /// <summary>The blur slider's position, kept for the next shot even while this one isn't blurred.</summary>
    public int BlurLevel { get; private set; }

    /// <summary>Toolbar edge placement, saved in settings.</summary>
    public ToolbarDock ToolbarDock { get; private set; }

    /// <summary>Current drawing tool preferences, carried over to the next shot.</summary>
    public DrawingOptions DrawingOptions => new(
        _color, _lineMode, _lineThickness, _arrowStyle, _arrowCurved, _arrowThickness,
        _sticker, _stickerSize, _textFont, _textSize, _textBold,
        _watermarkText, _watermarkMode, _watermarkFrame, _watermarkSize, _watermarkColor,
        _watermarkOpacity, _watermarkBlur, _customStickerPath, _customFontPath,
        _geoShapeKind, _geoShapeFilled, _geoShapeThickness);

    public event Action<bool>? Finished;
    public event Action<bool>? SaveRequested;

    internal OverlayWindow(
        Shot shot, int shotIndex, PixelBounds monitor, MarkShape shape = MarkShape.Rectangle,
        int blurLevel = DefaultBlurLevel, DrawingOptions? drawingOptions = null, ToolbarDock toolbarDock = ToolbarDock.Top)
    {
        InitializeComponent();
        RenderOptions.SetBitmapScalingMode(Surface, BitmapScalingMode.Fant);

        _shot = shot;
        _shotIndex = shotIndex;
        _monitor = monitor;
        _stateWhenOpened = shot.State;
        _brush = (int)(22 * shot.UiScale);

        var opts = drawingOptions ?? DrawingOptions.Default;
        _color = opts.Color;
        _lineMode = opts.LineMode;
        _lineThickness = Math.Clamp(opts.LineThickness, MinLineThickness, MaxLineThickness);
        _arrowStyle = opts.ArrowStyle;
        _arrowCurved = opts.ArrowCurved;
        _arrowThickness = Math.Clamp(opts.ArrowThickness, MinArrowThickness, MaxArrowThickness);
        _geoShapeKind = opts.ShapeKind;
        _geoShapeFilled = opts.ShapeFilled;
        _geoShapeThickness = Math.Clamp(opts.ShapeThickness, MinShapeThickness, MaxShapeThickness);
        _sticker = opts.Sticker;
        _customStickerPath = opts.CustomStickerPath;
        _stickerCategory = !string.IsNullOrWhiteSpace(_customStickerPath)
            ? StickerCategory.Custom
            : StickerCatalog.CategoryOf(opts.Sticker);
        _stickerSize = Math.Clamp(opts.StickerSize, MinStickerSize, MaxStickerSize);
        _textFont = opts.TextFont;
        _customFontPath = opts.CustomFontPath;
        _textSize = Math.Clamp(opts.TextSize, MinTextSize, MaxTextSize);
        _textBold = opts.TextBold;
        _watermarkText = opts.WatermarkText;
        _watermarkMode = opts.WatermarkMode;
        _watermarkFrame = opts.WatermarkFrame;
        _watermarkSize = Math.Clamp(opts.WatermarkSize, MinWatermarkSize, MaxWatermarkSize);
        _watermarkColor = opts.EffectiveWatermarkColor;
        _watermarkOpacity = Math.Clamp(opts.WatermarkOpacity, 0.10, 0.90);
        _watermarkBlur = opts.WatermarkBlur;

        if (shot.State.Watermark is { } existingWm)
        {
            _watermarkText = existingWm.Text;
            _watermarkMode = existingWm.Mode;
            _watermarkSize = Math.Clamp((int)Math.Round(existingWm.FontSize / Math.Max(0.5, shot.UiScale)), MinWatermarkSize, MaxWatermarkSize);
            _watermarkColor = existingWm.Color;
            _watermarkOpacity = Math.Clamp(existingWm.Opacity, 0.10, 0.90);
            _watermarkBlur = existingWm.BlurStripes;
        }

        Surface.Shot = shot;
        Surface.ShotIndex = shotIndex;
        Surface.BrushThickness = _brush;
        Shape = shape;
        BlurLevel = shot.State.Blur > 0 ? shot.State.Blur : blurLevel;

        ColorPickerPopup.ColorChanged += OnColorPickerColorChanged;
        ColorPickerPopup.ApplyRequested += CloseColorPicker;
        ColorPickerPopup.EyedropperRequested += BeginEyedropper;

        BuildColorPalette(ColorPalette, _colorSwatches, c => SelectColor(c));
        BuildColorPalette(WmColorPalette, _wmColorSwatches, c => SelectWatermarkColor(c));
        RebuildCustomFontButtons();
        SyncDrawingControls();
        ApplyToolbarDock(toolbarDock);
        RefreshControls();
    }

    public MarkShape Shape
    {
        get => EllipseShape.IsChecked == true ? MarkShape.Ellipse
            : LassoShape.IsChecked == true ? MarkShape.Lasso
            : MarkShape.Rectangle;
        private set => (value switch
        {
            MarkShape.Ellipse => EllipseShape,
            MarkShape.Lasso => LassoShape,
            _ => RectangleShape,
        }).IsChecked = true;
    }

    public void ShowOnMonitor()
    {
        var hwnd = new WindowInteropHelper(this).EnsureHandle();
        PlaceOnMonitor(hwnd);
        Show();
        PlaceOnMonitor(hwnd);
        InputInjector.TakeForeground(hwnd);
        Activate();
        Focus();
    }

    private void PlaceOnMonitor(nint hwnd) => NativeMethods.SetWindowPos(
        hwnd, NativeMethods.HWND_TOPMOST, _monitor.X, _monitor.Y, _monitor.Width, _monitor.Height, 0);

    private bool IsEditorOpen => _editIndex >= 0;
    private bool IsColorPickerOpen => ColorPickerPopup.Visibility == Visibility.Visible;
    private bool IsWatermarkColorContext => WatermarkTool.IsChecked == true;
    private StrokeColor ActiveColor => IsWatermarkColorContext ? _watermarkColor : _color;

    private int Scaled(int logical) => Math.Max(1, (int)Math.Round(logical * _shot.UiScale));

    private PixelPoint ToImagePoint(MouseEventArgs e, PixelRect bounds)
    {
        var p = e.GetPosition(Surface);
        return bounds.Clamp(new PixelPoint((int)Math.Round(p.X), (int)Math.Round(p.Y)));
    }

    private bool IsTextInputFocused() => Keyboard.FocusedElement is TextBox;

    // ---- Toolbar docking (Top, Bottom, Left, Right) ----

    internal void ApplyToolbarDock(ToolbarDock dock)
    {
        ToolbarDock = dock;
        var vertical = dock is ToolbarDock.Left or ToolbarDock.Right;

        PrimaryBarStack.Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal;
        foreach (var sep in new[] { Sep1, Sep2, Sep3 })
        {
            if (vertical)
            {
                sep.Width = double.NaN;
                sep.Height = 1;
                sep.Margin = new Thickness(4, 4, 4, 4);
            }
            else
            {
                sep.Width = 1;
                sep.Height = double.NaN;
                sep.Margin = new Thickness(5, 4, 5, 4);
            }
        }

        ToolOptionsBar.MaxWidth = vertical ? 350 : double.PositiveInfinity;

        switch (dock)
        {
            case ToolbarDock.Top:
                Toolbar.HorizontalAlignment = HorizontalAlignment.Center;
                Toolbar.VerticalAlignment = VerticalAlignment.Top;
                Toolbar.Margin = new Thickness(14, 12, 14, 0);
                PlaceInToolbarGrid(PrimaryBarHost, 0, 0, new Thickness(0));
                PlaceInToolbarGrid(OptionsBarHost, 1, 0, new Thickness(0, 5, 0, 0));
                PlaceInToolbarGrid(ColorPickerPopup, 2, 0, new Thickness(0, 6, 0, 0));
                break;

            case ToolbarDock.Bottom:
                Toolbar.HorizontalAlignment = HorizontalAlignment.Center;
                Toolbar.VerticalAlignment = VerticalAlignment.Bottom;
                Toolbar.Margin = new Thickness(14, 0, 14, 12);
                PlaceInToolbarGrid(ColorPickerPopup, 0, 0, new Thickness(0, 0, 0, 6));
                PlaceInToolbarGrid(OptionsBarHost, 1, 0, new Thickness(0, 0, 0, 5));
                PlaceInToolbarGrid(PrimaryBarHost, 2, 0, new Thickness(0));
                break;

            case ToolbarDock.Left:
                Toolbar.HorizontalAlignment = HorizontalAlignment.Left;
                Toolbar.VerticalAlignment = VerticalAlignment.Center;
                Toolbar.Margin = new Thickness(12, 14, 14, 14);
                PlaceInToolbarGrid(PrimaryBarHost, 0, 0, new Thickness(0));
                PlaceInToolbarGrid(OptionsBarHost, 0, 1, new Thickness(6, 0, 0, 0));
                PlaceInToolbarGrid(ColorPickerPopup, 0, 2, new Thickness(6, 0, 0, 0));
                break;

            case ToolbarDock.Right:
                Toolbar.HorizontalAlignment = HorizontalAlignment.Right;
                Toolbar.VerticalAlignment = VerticalAlignment.Center;
                Toolbar.Margin = new Thickness(14, 14, 12, 14);
                PlaceInToolbarGrid(ColorPickerPopup, 0, 0, new Thickness(0, 0, 6, 0));
                PlaceInToolbarGrid(OptionsBarHost, 0, 1, new Thickness(0, 0, 6, 0));
                PlaceInToolbarGrid(PrimaryBarHost, 0, 2, new Thickness(0));
                break;
        }

        DockTopItem.IsChecked = dock == ToolbarDock.Top;
        DockBottomItem.IsChecked = dock == ToolbarDock.Bottom;
        DockLeftItem.IsChecked = dock == ToolbarDock.Left;
        DockRightItem.IsChecked = dock == ToolbarDock.Right;
        UpdateToastPosition();
    }

    private static void PlaceInToolbarGrid(FrameworkElement element, int row, int col, Thickness margin)
    {
        Grid.SetRow(element, row);
        Grid.SetColumn(element, col);
        element.Margin = margin;
    }

    private void OnDockMenu(object sender, RoutedEventArgs e)
    {
        var menu = DockButton.ContextMenu!;
        menu.PlacementTarget = DockButton;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private void OnDockTop(object sender, RoutedEventArgs e) => ApplyToolbarDock(ToolbarDock.Top);
    private void OnDockBottom(object sender, RoutedEventArgs e) => ApplyToolbarDock(ToolbarDock.Bottom);
    private void OnDockLeft(object sender, RoutedEventArgs e) => ApplyToolbarDock(ToolbarDock.Left);
    private void OnDockRight(object sender, RoutedEventArgs e) => ApplyToolbarDock(ToolbarDock.Right);

    // ---- Color palette, ColorPickerControl & Eyedropper ----

    private static void BuildColorPalette(
        StackPanel container, Dictionary<StrokeColor, Border> map, Action<StrokeColor> onPick)
    {
        container.Children.Clear();
        map.Clear();

        foreach (var color in DrawingPalette.Colors)
        {
            var swatch = new Border
            {
                Width = 20,
                Height = 20,
                Margin = new Thickness(1.5, 0, 1.5, 0),
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(DrawingRenderer.ToMediaColor(color)),
                BorderThickness = new Thickness(1.2),
                Cursor = Cursors.Hand,
                Focusable = false,
            };
            var picked = color;
            swatch.MouseLeftButtonDown += (_, e) =>
            {
                onPick(picked);
                e.Handled = true;
            };
            map[color] = swatch;
            container.Children.Add(swatch);
        }
    }

    private void SelectColor(StrokeColor color)
    {
        _color = color;
        UpdateColorSwatches();
        if (IsColorPickerOpen && !IsWatermarkColorContext) ColorPickerPopup.SetColor(color);
        if (_textEditorOpen) ApplyTextEditorStyle();
        UpdateHoverPreview(_lastHoverPoint);
    }

    private void SelectWatermarkColor(StrokeColor color)
    {
        _watermarkColor = color;
        UpdateColorSwatches();
        if (IsColorPickerOpen && IsWatermarkColorContext) ColorPickerPopup.SetColor(color);
        ApplyLiveFullscreenWatermarkIfActive();
        UpdateHoverPreview(_lastHoverPoint);
    }

    private void OnColorPickerColorChanged(StrokeColor color)
    {
        if (IsWatermarkColorContext)
        {
            _watermarkColor = color;
            ApplyLiveFullscreenWatermarkIfActive();
        }
        else
        {
            _color = color;
            if (_textEditorOpen) ApplyTextEditorStyle();
        }
        UpdateColorSwatches();
        UpdateHoverPreview(_lastHoverPoint);
    }

    private void UpdateColorSwatches()
    {
        UpdateSwatchGroup(_colorSwatches, _color, CustomColorDot);
        UpdateSwatchGroup(_wmColorSwatches, _watermarkColor, WmCustomColorDot);
    }

    private static void UpdateSwatchGroup(Dictionary<StrokeColor, Border> map, StrokeColor active, Border customDot)
    {
        var selectedBorder = new SolidColorBrush(Color.FromRgb(0xFF, 0xC4, 0x00));
        var idleBorder = new SolidColorBrush(Color.FromArgb(0x88, 0xFF, 0xFF, 0xFF));
        foreach (var (color, border) in map)
        {
            var selected = color == active;
            border.BorderBrush = selected ? selectedBorder : idleBorder;
            border.BorderThickness = new Thickness(selected ? 2.5 : 1.2);
        }
        customDot.Background = new SolidColorBrush(DrawingRenderer.ToMediaColor(active));
        customDot.BorderBrush = DrawingPalette.Colors.Contains(active) ? idleBorder : selectedBorder;
    }

    private void OnToggleColorPicker(object sender, RoutedEventArgs e)
    {
        if (IsColorPickerOpen)
        {
            CloseColorPicker();
            return;
        }
        CancelEyedropper();
        ColorPickerPopup.SetColor(ActiveColor);
        ColorPickerPopup.Visibility = Visibility.Visible;
        UpdateToastPosition();
    }

    private void CloseColorPicker()
    {
        if (!IsColorPickerOpen) return;
        ColorPickerPopup.Visibility = Visibility.Collapsed;
        UpdateToastPosition();
        if (_textEditorOpen) TextOverlayBox.Focus();
        else Focus();
    }

    internal void SetColorFromSv(double s, double v) => ColorPickerPopup.SetFromSv(s, v);
    internal void SetColorFromHue(double h) => ColorPickerPopup.SetFromHue(h);

    private void OnStartEyedropper(object sender, RoutedEventArgs e) => BeginEyedropper();

    internal void BeginEyedropper()
    {
        CloseColorPicker();
        var visible = _shot.VisibleBounds;
        var rendered = ShotRenderer.RenderClean(_shot);
        var bgra = new FormatConvertedBitmap(rendered, PixelFormats.Bgra32, null, 0);
        _eyedropperW = bgra.PixelWidth;
        _eyedropperH = bgra.PixelHeight;
        _eyedropperStride = _eyedropperW * 4;
        _eyedropperPixels = new byte[_eyedropperStride * _eyedropperH];
        bgra.CopyPixels(_eyedropperPixels, _eyedropperStride, 0);
        _eyedropperOffX = visible.X;
        _eyedropperOffY = visible.Y;
        _eyedropperActive = true;

        UpdateEyedropperAt(_lastHoverPoint ?? new PixelPoint(visible.X + visible.Width / 2, visible.Y + visible.Height / 2));
        Surface.Cursor = Cursors.Cross;
        Surface.InvalidateVisual();
    }

    internal StrokeColor SampleEyedropperColor(PixelPoint p)
    {
        if (_eyedropperPixels == null) return ActiveColor;
        var sx = Math.Clamp(p.X - _eyedropperOffX, 0, Math.Max(0, _eyedropperW - 1));
        var sy = Math.Clamp(p.Y - _eyedropperOffY, 0, Math.Max(0, _eyedropperH - 1));
        var idx = sy * _eyedropperStride + sx * 4;
        if (idx + 3 >= _eyedropperPixels.Length) return ActiveColor;
        return new StrokeColor(_eyedropperPixels[idx + 2], _eyedropperPixels[idx + 1], _eyedropperPixels[idx]);
    }

    private void UpdateEyedropperAt(PixelPoint p)
    {
        if (!_eyedropperActive || _eyedropperPixels == null) return;
        var c = SampleEyedropperColor(p);
        Surface.Eyedropper = new EyedropperPreview(
            p, c, _eyedropperPixels, _eyedropperStride, _eyedropperW, _eyedropperH, _eyedropperOffX, _eyedropperOffY);
    }

    internal void PickEyedropperAt(PixelPoint p)
    {
        var picked = SampleEyedropperColor(p);
        CancelEyedropper();
        RecentColors.Record(picked);
        ColorPickerPopup.SetColor(picked);

        if (IsWatermarkColorContext) SelectWatermarkColor(picked);
        else SelectColor(picked);

        UiSounds.Play(UiSound.Stamp);
    }

    private void CancelEyedropper()
    {
        if (!_eyedropperActive) return;
        _eyedropperActive = false;
        _eyedropperPixels = null;
        Surface.Eyedropper = null;
        Surface.InvalidateVisual();
    }

    // ---- Custom stickers & fonts ----

    private void RebuildStickerButtons()
    {
        StickerButtons.Children.Clear();
        var tileStyle = (Style)FindResource("StickerTile");

        if (_stickerCategory == StickerCategory.Custom)
        {
            var custom = CustomAssets.ListStickers();
            if (custom.Count == 0)
            {
                StickerButtons.Children.Add(new TextBlock
                {
                    Text = L.CustomStickersEmpty,
                    Foreground = new SolidColorBrush(Color.FromArgb(0xB0, 0xFF, 0xFF, 0xFF)),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(4, 0, 4, 0),
                    FontSize = 12,
                });
                return;
            }

            if (string.IsNullOrWhiteSpace(_customStickerPath) || !custom.Any(c => c.FilePath == _customStickerPath))
                _customStickerPath = custom[0].FilePath;

            foreach (var asset in custom)
            {
                var bmp = CustomAssets.LoadStickerBitmap(asset.FilePath);
                if (bmp == null) continue;
                var path = asset.FilePath;
                var btn = new RadioButton
                {
                    GroupName = "StickerItem",
                    Style = tileStyle,
                    IsChecked = string.Equals(path, _customStickerPath, StringComparison.OrdinalIgnoreCase),
                    ToolTip = asset.Name,
                    Content = new Image { Source = bmp, Width = 24, Height = 24, Stretch = Stretch.Uniform },
                };
                btn.Checked += (_, _) =>
                {
                    _customStickerPath = path;
                    UpdateHoverPreview(_lastHoverPoint);
                };
                StickerButtons.Children.Add(btn);
            }
            return;
        }

        _customStickerPath = null;
        var list = StickerCatalog.Of(_stickerCategory);
        if (!list.Contains(_sticker)) _sticker = list[0];

        foreach (var kind in list)
        {
            var picked = kind;
            var btn = new RadioButton
            {
                GroupName = "StickerItem",
                Style = tileStyle,
                IsChecked = kind == _sticker,
                ToolTip = L.StickerName(kind),
                Content = new Image
                {
                    Source = StickerArt.ToImage(kind),
                    Width = 24,
                    Height = 24,
                },
            };
            btn.Checked += (_, _) =>
            {
                _sticker = picked;
                _customStickerPath = null;
                UpdateHoverPreview(_lastHoverPoint);
            };
            StickerButtons.Children.Add(btn);
        }
    }

    private void OnUploadSticker(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = L.UploadStickerTip,
            Multiselect = true,
            Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp",
        };
        if (dialog.ShowDialog(this) != true) return;

        string? lastImported = null;
        foreach (var file in dialog.FileNames)
        {
            if (CustomAssets.ImportSticker(file) is { } imported) lastImported = imported;
        }
        if (lastImported == null) return;

        _customStickerPath = lastImported;
        _stickerCategory = StickerCategory.Custom;
        _refreshing = true;
        CustomCategory.IsChecked = true;
        _refreshing = false;
        RebuildStickerButtons();
        UpdateHoverPreview(_lastHoverPoint);
    }

    private void RebuildCustomFontButtons()
    {
        CustomFontButtons.Children.Clear();
        var style = (Style)FindResource("ToolButton");

        foreach (var asset in CustomAssets.ListFonts())
        {
            var path = asset.FilePath;
            var btn = new RadioButton
            {
                GroupName = "TextFont",
                Style = style,
                Padding = new Thickness(7, 4, 7, 4),
                FontFamily = asset.Family,
                Content = asset.DisplayName,
                IsChecked = string.Equals(path, _customFontPath, StringComparison.OrdinalIgnoreCase),
            };
            btn.Checked += (_, _) =>
            {
                if (_refreshing) return;
                _customFontPath = path;
                if (_textEditorOpen) ApplyTextEditorStyle();
            };
            CustomFontButtons.Children.Add(btn);
        }
    }

    private void OnUploadFont(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = L.UploadFontTip,
            Multiselect = true,
            Filter = "Fonts|*.ttf;*.otf",
        };
        if (dialog.ShowDialog(this) != true) return;

        string? lastImported = null;
        foreach (var file in dialog.FileNames)
        {
            if (CustomAssets.ImportFont(file) is { } imported) lastImported = imported;
        }
        if (lastImported == null) return;

        _customFontPath = lastImported;
        RebuildCustomFontButtons();
        if (_textEditorOpen) ApplyTextEditorStyle();
    }

    // ---- Options synchronization ----

    private void SyncDrawingControls()
    {
        _refreshing = true;
        RedactBrushSlider.Value = Math.Clamp((int)Math.Round(_brush / Math.Max(0.5, _shot.UiScale)), MinBrush, MaxBrush);

        LineFreehandMode.IsChecked = _lineMode == LineMode.Freehand;
        LineStraightMode.IsChecked = _lineMode == LineMode.Straight;
        ArrowStraightMode.IsChecked = !_arrowCurved;
        ArrowCurvedMode.IsChecked = _arrowCurved;

        (_arrowStyle switch
        {
            ArrowStyle.Open => ArrowOpenStyle,
            ArrowStyle.Double => ArrowDoubleStyle,
            ArrowStyle.Block => ArrowBlockStyle,
            _ => ArrowClassicStyle,
        }).IsChecked = true;

        (_geoShapeKind switch
        {
            GeometricKind.Ellipse => GeoEllipseButton,
            GeometricKind.Triangle => GeoTriangleButton,
            GeometricKind.Diamond => GeoDiamondButton,
            GeometricKind.Star => GeoStarButton,
            _ => GeoRectButton,
        }).IsChecked = true;
        ShapeOutlineRadio.IsChecked = !_geoShapeFilled;
        ShapeFilledRadio.IsChecked = _geoShapeFilled;

        (_stickerCategory switch
        {
            StickerCategory.Cute => CuteCategory,
            StickerCategory.Holiday => HolidayCategory,
            StickerCategory.Custom => CustomCategory,
            _ => PopularCategory,
        }).IsChecked = true;

        if (string.IsNullOrWhiteSpace(_customFontPath))
        {
            (_textFont switch
            {
                TextFont.Serif => FontSerifButton,
                TextFont.Mono => FontMonoButton,
                TextFont.Handwriting => FontHandButton,
                TextFont.Display => FontDisplayButton,
                _ => FontSansButton,
            }).IsChecked = true;
        }
        TextBoldButton.IsChecked = _textBold;

        WatermarkTextBox.Text = _watermarkText;
        WatermarkPlaceholder.Visibility = string.IsNullOrEmpty(_watermarkText) ? Visibility.Visible : Visibility.Collapsed;
        (_watermarkMode switch
        {
            WatermarkMode.Band => WmBandMode,
            WatermarkMode.TileHorizontal => WmHorizontalMode,
            WatermarkMode.TileDiagonal => WmDiagonalMode,
            _ => WmSingleMode,
        }).IsChecked = true;
        (_watermarkFrame switch
        {
            WatermarkFrame.Circle => WmFrameCircle,
            WatermarkFrame.Triangle => WmFrameTriangle,
            WatermarkFrame.Square => WmFrameSquare,
            _ => WmFrameNone,
        }).IsChecked = true;
        WmSizeSlider.Value = _watermarkSize;
        var opacityPct = (int)Math.Round(_watermarkOpacity * 100);
        WmOpacitySlider.Value = opacityPct;
        WmOpacityLabel.Text = $"{opacityPct}%";
        WmBlurToggle.IsChecked = _watermarkBlur;
        WmFramePanel.Visibility = _watermarkMode == WatermarkMode.Single ? Visibility.Visible : Visibility.Collapsed;
        WmBlurToggle.Visibility = IsFullscreenWatermarkMode(_watermarkMode) ? Visibility.Visible : Visibility.Collapsed;

        StickerSizeSlider.Value = _stickerSize;
        UpdateThicknessSlider();
        UpdateColorSwatches();
        RebuildStickerButtons();
        UpdateOptionsBar();
        _refreshing = false;
    }

    private void UpdateThicknessSlider()
    {
        if (ArrowTool.IsChecked == true)
        {
            ThicknessPanel.Visibility = Visibility.Visible;
            ThicknessPanel.ToolTip = L.ThicknessTip;
            ThicknessSlider.Minimum = MinArrowThickness;
            ThicknessSlider.Maximum = MaxArrowThickness;
            ThicknessSlider.TickFrequency = 1;
            ThicknessSlider.Value = _arrowThickness;
        }
        else if (ShapeDrawTool.IsChecked == true)
        {
            ThicknessPanel.Visibility = _geoShapeFilled ? Visibility.Collapsed : Visibility.Visible;
            ThicknessPanel.ToolTip = L.ThicknessTip;
            ThicknessSlider.Minimum = MinShapeThickness;
            ThicknessSlider.Maximum = MaxShapeThickness;
            ThicknessSlider.TickFrequency = 1;
            ThicknessSlider.Value = _geoShapeThickness;
        }
        else if (TextTool.IsChecked == true)
        {
            ThicknessPanel.Visibility = Visibility.Visible;
            ThicknessPanel.ToolTip = L.TextSizeTip;
            ThicknessSlider.Minimum = MinTextSize;
            ThicknessSlider.Maximum = MaxTextSize;
            ThicknessSlider.TickFrequency = 2;
            ThicknessSlider.Value = _textSize;
        }
        else
        {
            ThicknessPanel.Visibility = Visibility.Visible;
            ThicknessPanel.ToolTip = L.ThicknessTip;
            ThicknessSlider.Minimum = MinLineThickness;
            ThicknessSlider.Maximum = MaxLineThickness;
            ThicknessSlider.TickFrequency = 1;
            ThicknessSlider.Value = _lineThickness;
        }
    }

    private void UpdateOptionsBar()
    {
        var isMark = MarkTool.IsChecked == true;
        var isRedact = RedactTool.IsChecked == true;
        var isLine = LineTool.IsChecked == true;
        var isArrow = ArrowTool.IsChecked == true;
        var isShape = ShapeDrawTool.IsChecked == true;
        var isSticker = StickerTool.IsChecked == true;
        var isText = TextTool.IsChecked == true;
        var isWatermark = WatermarkTool.IsChecked == true;

        ShapeTools.Visibility = isMark ? Visibility.Visible : Visibility.Collapsed;
        RedactOptionsPanel.Visibility = isRedact ? Visibility.Visible : Visibility.Collapsed;
        LineOptionsPanel.Visibility = isLine ? Visibility.Visible : Visibility.Collapsed;
        ArrowOptionsPanel.Visibility = isArrow ? Visibility.Visible : Visibility.Collapsed;
        ShapeDrawOptionsPanel.Visibility = isShape ? Visibility.Visible : Visibility.Collapsed;
        TextOptionsPanel.Visibility = isText ? Visibility.Visible : Visibility.Collapsed;
        ColorBarPanel.Visibility = isLine || isArrow || isShape || isText ? Visibility.Visible : Visibility.Collapsed;
        StickerOptionsPanel.Visibility = isSticker ? Visibility.Visible : Visibility.Collapsed;
        MainOptionsRow.Visibility = isWatermark ? Visibility.Collapsed : Visibility.Visible;
        WatermarkOptionsPanel.Visibility = isWatermark ? Visibility.Visible : Visibility.Collapsed;

        var anyOptions = isMark || isRedact || isLine || isArrow || isShape || isSticker || isText || isWatermark;
        ToolOptionsBar.Visibility = anyOptions ? Visibility.Visible : Visibility.Collapsed;
        WmClearButton.Visibility = _shot.State.Watermark != null ? Visibility.Visible : Visibility.Collapsed;
        UpdateToastPosition();
    }

    private void UpdateToastPosition()
    {
        if (Toolbar.Visibility != Visibility.Visible || ToolbarDock != ToolbarDock.Top)
        {
            Toast.Margin = new Thickness(0, 18, 0, 0);
            return;
        }
        var top = ToolOptionsBar.Visibility == Visibility.Visible
            ? (WatermarkOptionsPanel.Visibility == Visibility.Visible ? 156 : 114)
            : 66;
        if (IsColorPickerOpen) top += 390;
        Toast.Margin = new Thickness(0, top, 0, 0);
    }

    // ---- Crop & Mark edge resize / move helpers ----

    internal static RectHandleKind HitTestRectHandle(PixelRect rect, PixelPoint p, bool allowCenterMove, double uiScale)
    {
        var cornerR = 11.0 * uiScale;
        var edgeR = 8.0 * uiScale;

        bool Near(double x, double y, double r)
        {
            double dx = p.X - x, dy = p.Y - y;
            return Math.Sqrt(dx * dx + dy * dy) <= r;
        }

        if (allowCenterMove && rect.Width >= 48 * uiScale && rect.Height >= 48 * uiScale
            && Near(rect.X + rect.Width / 2.0, rect.Y + rect.Height / 2.0, 19.0 * uiScale))
            return RectHandleKind.Move;

        if (Near(rect.X, rect.Y, cornerR)) return RectHandleKind.TopLeft;
        if (Near(rect.Right, rect.Y, cornerR)) return RectHandleKind.TopRight;
        if (Near(rect.Right, rect.Bottom, cornerR)) return RectHandleKind.BottomRight;
        if (Near(rect.X, rect.Bottom, cornerR)) return RectHandleKind.BottomLeft;

        if (p.X >= rect.X && p.X <= rect.Right && Math.Abs(p.Y - rect.Y) <= edgeR) return RectHandleKind.Top;
        if (p.X >= rect.X && p.X <= rect.Right && Math.Abs(p.Y - rect.Bottom) <= edgeR) return RectHandleKind.Bottom;
        if (p.Y >= rect.Y && p.Y <= rect.Bottom && Math.Abs(p.X - rect.X) <= edgeR) return RectHandleKind.Left;
        if (p.Y >= rect.Y && p.Y <= rect.Bottom && Math.Abs(p.X - rect.Right) <= edgeR) return RectHandleKind.Right;

        return RectHandleKind.None;
    }

    internal static PixelRect ApplyRectHandle(PixelRect orig, RectHandleKind handle, int dx, int dy, PixelRect bounds, int minSize)
    {
        if (handle == RectHandleKind.Move)
        {
            var nx = Math.Clamp(orig.X + dx, bounds.X, Math.Max(bounds.X, bounds.Right - orig.Width));
            var ny = Math.Clamp(orig.Y + dy, bounds.Y, Math.Max(bounds.Y, bounds.Bottom - orig.Height));
            return new PixelRect(nx, ny, orig.Width, orig.Height);
        }

        var left = orig.X;
        var top = orig.Y;
        var right = orig.Right;
        var bottom = orig.Bottom;

        if (handle is RectHandleKind.Left or RectHandleKind.TopLeft or RectHandleKind.BottomLeft)
            left = Math.Clamp(orig.X + dx, bounds.X, right - minSize);
        if (handle is RectHandleKind.Right or RectHandleKind.TopRight or RectHandleKind.BottomRight)
            right = Math.Clamp(orig.Right + dx, left + minSize, bounds.Right);
        if (handle is RectHandleKind.Top or RectHandleKind.TopLeft or RectHandleKind.TopRight)
            top = Math.Clamp(orig.Y + dy, bounds.Y, bottom - minSize);
        if (handle is RectHandleKind.Bottom or RectHandleKind.BottomLeft or RectHandleKind.BottomRight)
            bottom = Math.Clamp(orig.Bottom + dy, top + minSize, bounds.Bottom);

        return new PixelRect(left, top, Math.Max(minSize, right - left), Math.Max(minSize, bottom - top));
    }

    private static Cursor CursorForRectHandle(RectHandleKind handle) => handle switch
    {
        RectHandleKind.TopLeft or RectHandleKind.BottomRight => Cursors.SizeNWSE,
        RectHandleKind.TopRight or RectHandleKind.BottomLeft => Cursors.SizeNESW,
        RectHandleKind.Top or RectHandleKind.Bottom => Cursors.SizeNS,
        RectHandleKind.Left or RectHandleKind.Right => Cursors.SizeWE,
        RectHandleKind.Move => Cursors.SizeAll,
        _ => Cursors.Cross,
    };

    private (int Index, RectHandleKind Handle) FindMarkResizeHandle(PixelPoint p)
    {
        var marks = _shot.State.Marks;
        for (var i = marks.Count - 1; i >= 0; i--)
        {
            var m = marks[i];
            if (m.Area.IsPoint || m.Shape == MarkShape.Lasso) continue;
            var h = HitTestRectHandle(m.Area, p, allowCenterMove: false, _shot.UiScale);
            if (h != RectHandleKind.None) return (i, h);
        }
        return (-1, RectHandleKind.None);
    }

    // ---- Surface mouse interaction ----

    private void OnSurfaceRightDown(object sender, MouseButtonEventArgs e)
    {
        if (_eyedropperActive)
        {
            CancelEyedropper();
            e.Handled = true;
        }
    }

    private void OnSurfaceDown(object sender, MouseButtonEventArgs e)
    {
        if (_eyedropperActive)
        {
            PickEyedropperAt(ToImagePoint(e, _shot.VisibleBounds));
            e.Handled = true;
            return;
        }

        if (IsColorPickerOpen) CloseColorPicker();
        if (IsEditorOpen) CommitEditor();
        if (_textEditorOpen)
        {
            CommitTextEditor();
            return;
        }

        _escapeArmed = false;
        Toast.Visibility = Visibility.Collapsed;
        var visiblePos = ToImagePoint(e, _shot.VisibleBounds);

        if (DeleteTool.IsChecked == true)
        {
            TryDeleteAt(visiblePos);
            return;
        }

        if (MarkTool.IsChecked == true && Shape == MarkShape.Lasso)
        {
            ClearArrowHandles();
            OnLassoClick(visiblePos, e.ClickCount);
            return;
        }

        if (ArrowTool.IsChecked == true && _activeArrow != null)
        {
            var handle = HitTestArrowHandle(visiblePos);
            if (handle != ArrowHandleKind.None)
            {
                _drag = handle switch
                {
                    ArrowHandleKind.Start => DragKind.ArrowStart,
                    ArrowHandleKind.End => DragKind.ArrowEnd,
                    _ => DragKind.ArrowBend,
                };
                Toolbar.Visibility = Visibility.Hidden;
                Surface.CaptureMouse();
                Surface.InvalidateVisual();
                return;
            }
            ClearArrowHandles();
        }
        else
        {
            ClearArrowHandles();
        }

        if (CropTool.IsChecked == true)
        {
            var fullPos = ToImagePoint(e, _shot.FullBounds);
            if (_shot.State.Crop is { } existingCrop)
            {
                var h = HitTestRectHandle(existingCrop, fullPos, allowCenterMove: true, _shot.UiScale);
                if (h == RectHandleKind.None && Keyboard.Modifiers.HasFlag(ModifierKeys.Control) && existingCrop.Contains(fullPos))
                    h = RectHandleKind.Move;

                if (h != RectHandleKind.None)
                {
                    _drag = DragKind.CropResize;
                    _dragStart = fullPos;
                    _rectResizeHandle = h;
                    _rectResizeOrigin = existingCrop;
                    Surface.LiveCrop = existingCrop;
                    Surface.RectEdit = new RectEditOverlay(existingCrop, h, ShowMoveCenter: true, IsCrop: true);
                    Toolbar.Visibility = Visibility.Hidden;
                    Surface.CaptureMouse();
                    Surface.InvalidateVisual();
                    return;
                }
            }
            _drag = DragKind.Crop;
            _dragStart = fullPos;
        }
        else if (RedactTool.IsChecked == true)
        {
            _drag = DragKind.Redact;
            _dragStart = visiblePos;
            _strokePoints = [_dragStart];
            Surface.LiveStroke = new RedactionStroke([.. _strokePoints], _brush);
        }
        else if (LineTool.IsChecked == true)
        {
            _drag = DragKind.Line;
            _dragStart = visiblePos;
            _strokePoints = [_dragStart];
            Surface.LiveDrawing = MakeLine(_dragStart, shift: Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
        }
        else if (ArrowTool.IsChecked == true)
        {
            _drag = DragKind.Arrow;
            _dragStart = visiblePos;
        }
        else if (ShapeDrawTool.IsChecked == true)
        {
            _drag = DragKind.Shape;
            _dragStart = visiblePos;
        }
        else if (StickerTool.IsChecked == true)
        {
            BeginStickerInteraction(visiblePos);
            if (_drag == DragKind.None) return;
        }
        else if (TextTool.IsChecked == true)
        {
            BeginTextInteraction(visiblePos);
            if (_drag == DragKind.None) return;
        }
        else if (WatermarkTool.IsChecked == true)
        {
            BeginWatermarkInteraction(visiblePos);
            if (_drag == DragKind.None) return;
        }
        else
        {
            // Mark tool: check if grabbing an edge/corner handle of an existing rectangle/ellipse mark first
            var (idx, handle) = FindMarkResizeHandle(visiblePos);
            if (idx >= 0)
            {
                _drag = DragKind.MarkResize;
                _dragStart = visiblePos;
                _markResizeIndex = idx;
                _rectResizeHandle = handle;
                _rectResizeOrigin = _shot.State.Marks[idx].Area;
                _markResizeCommitted = false;
            }
            else
            {
                _drag = DragKind.Mark;
                _dragStart = visiblePos;
            }
        }

        Toolbar.Visibility = Visibility.Hidden;
        Surface.CaptureMouse();
        Surface.InvalidateVisual();
    }

    // ---- Delete tool ----

    internal DeleteTarget? FindDeletableAt(PixelPoint p)
    {
        var visible = _shot.VisibleBounds;

        var markIdx = ShotRenderer.HitTest(_shot.State, _shotIndex, _shot.UiScale, visible, new Point(p.X, p.Y));
        if (markIdx >= 0)
        {
            var mark = _shot.State.Marks[markIdx];
            var badge = ShotRenderer.BadgeRect(_shot.State, _shotIndex, markIdx, _shot.UiScale, visible);
            var bounds = mark.Area.IsPoint
                ? badge
                : Rect.Union(badge, new Rect(mark.Area.X, mark.Area.Y, mark.Area.Width, mark.Area.Height));
            return new DeleteTarget(DeleteKind.Mark, markIdx, bounds);
        }

        var drawings = _shot.State.Drawings;
        for (var i = drawings.Count - 1; i >= 0; i--)
        {
            if (DrawingRenderer.HitTestDrawing(drawings[i], p, visible, out var bounds))
                return new DeleteTarget(DeleteKind.Drawing, i, bounds);
        }

        var redactions = _shot.State.Redactions;
        for (var i = redactions.Count - 1; i >= 0; i--)
        {
            if (DrawingRenderer.HitTestRedaction(redactions[i], p, out var bounds))
                return new DeleteTarget(DeleteKind.Redaction, i, bounds);
        }

        return null;
    }

    internal bool TryDeleteAt(PixelPoint p)
    {
        if (FindDeletableAt(p) is not { } target) return false;

        var next = target.Kind switch
        {
            DeleteKind.Mark => _shot.State.RemoveMark(target.Index),
            DeleteKind.Drawing => _shot.State.RemoveDrawingAt(target.Index),
            _ => _shot.State.RemoveRedactionAt(target.Index),
        };

        _shot.History.Apply(next);
        UiSounds.Play(UiSound.Delete);
        RefreshControls();
        UpdateHoverPreview(p);
        Surface.InvalidateVisual();
        return true;
    }

    // ---- Sticker / Text / Watermark interactions ----

    private DrawnSticker? MakeCurrentSticker(PixelPoint pos, int excludeIndex = -1)
    {
        if (_stickerCategory == StickerCategory.Custom)
        {
            if (string.IsNullOrWhiteSpace(_customStickerPath)) return null;
            return new DrawnSticker(_sticker, pos, Scaled(_stickerSize), _customStickerPath);
        }

        var snapped = SnapChainSticker(_sticker, Scaled(_stickerSize), pos, excludeIndex);
        return new DrawnSticker(_sticker, snapped, Scaled(_stickerSize));
    }

    private void BeginStickerInteraction(PixelPoint pos)
    {
        var hitIdx = FindStickerAt(pos);
        if (hitIdx >= 0)
        {
            var existing = (DrawnSticker)_shot.State.Drawings[hitIdx];
            _drag = DragKind.StickerMaybeMove;
            _dragStart = pos;
            _moveIndex = hitIdx;
            _moveOriginal = existing;
            _moveGrabOffset = new PixelPoint(existing.Center.X - pos.X, existing.Center.Y - pos.Y);
            _moveStarted = false;
            return;
        }

        if (MakeCurrentSticker(pos) is not { } sticker) return;
        _drag = DragKind.StickerNew;
        Surface.HoverPreview = null;
        Surface.LiveDrawing = sticker;
    }

    private void BeginTextInteraction(PixelPoint pos)
    {
        var hitIdx = FindTextAt(pos);
        if (hitIdx >= 0)
        {
            var existing = (DrawnText)_shot.State.Drawings[hitIdx];
            _drag = DragKind.TextMaybeMove;
            _dragStart = pos;
            _moveIndex = hitIdx;
            _moveOriginal = existing;
            _moveGrabOffset = new PixelPoint(existing.Position.X - pos.X, existing.Position.Y - pos.Y);
            _moveStarted = false;
            return;
        }

        OpenTextEditor(pos, editIndex: -1);
    }

    private void BeginWatermarkInteraction(PixelPoint pos)
    {
        if (IsFullscreenWatermarkMode(_watermarkMode))
        {
            if (string.IsNullOrWhiteSpace(_watermarkText))
            {
                ShowToast(L.WatermarkNeedText);
                WatermarkTextBox.Focus();
            }
            else
            {
                ApplyFullscreenWatermark(_watermarkMode);
            }
            return;
        }

        if (_watermarkMode == WatermarkMode.Single)
        {
            var hitIdx = FindWatermarkStampAt(pos);
            if (hitIdx >= 0)
            {
                var existing = (DrawnWatermarkStamp)_shot.State.Drawings[hitIdx];
                _drag = DragKind.WatermarkStampMaybeMove;
                _dragStart = pos;
                _moveIndex = hitIdx;
                _moveOriginal = existing;
                _moveGrabOffset = new PixelPoint(existing.Center.X - pos.X, existing.Center.Y - pos.Y);
                _moveStarted = false;
                return;
            }

            if (string.IsNullOrWhiteSpace(_watermarkText))
            {
                ShowToast(L.WatermarkNeedText);
                WatermarkTextBox.Focus();
                return;
            }

            _drag = DragKind.WatermarkStampNew;
            Surface.HoverPreview = null;
            Surface.LiveDrawing = MakeWatermarkStamp(pos);
        }
        else if (_watermarkMode == WatermarkMode.Band)
        {
            var hitIdx = FindWatermarkBandAt(pos.Y);
            if (hitIdx >= 0)
            {
                var existing = (DrawnWatermarkBand)_shot.State.Drawings[hitIdx];
                _drag = DragKind.WatermarkBandMaybeMove;
                _dragStart = pos;
                _moveIndex = hitIdx;
                _moveOriginal = existing;
                _moveGrabOffset = new PixelPoint(0, existing.Y - pos.Y);
                _moveStarted = false;
                return;
            }

            if (string.IsNullOrWhiteSpace(_watermarkText))
            {
                ShowToast(L.WatermarkNeedText);
                WatermarkTextBox.Focus();
                return;
            }

            _drag = DragKind.WatermarkBandNew;
            Surface.HoverPreview = null;
            Surface.LiveDrawing = MakeWatermarkBand(pos.Y);
        }
    }

    private void OnSurfaceMove(object sender, MouseEventArgs e)
    {
        var visiblePos = ToImagePoint(e, _shot.VisibleBounds);
        _lastHoverPoint = visiblePos;

        if (_eyedropperActive)
        {
            UpdateEyedropperAt(visiblePos);
            Surface.InvalidateVisual();
            return;
        }

        var shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);

        switch (_drag)
        {
            case DragKind.Mark:
                Surface.DragMark = DraggedMark(visiblePos);
                break;
            case DragKind.MarkResize:
                var resizedMark = ApplyRectHandle(
                    _rectResizeOrigin, _rectResizeHandle, visiblePos.X - _dragStart.X, visiblePos.Y - _dragStart.Y,
                    _shot.VisibleBounds, MinMarkResizeSize);
                var nextState = _shot.State.ResizeMark(_markResizeIndex, resizedMark);
                if (!_markResizeCommitted) { _shot.History.Apply(nextState); _markResizeCommitted = true; }
                else _shot.History.ReplaceCurrent(nextState);
                Surface.RectEdit = new RectEditOverlay(resizedMark, _rectResizeHandle, ShowMoveCenter: false, IsCrop: false);
                break;
            case DragKind.Crop:
                Surface.DragRect = PixelRect.FromCorners(_dragStart, ToImagePoint(e, _shot.FullBounds));
                break;
            case DragKind.CropResize:
                var fullPos = ToImagePoint(e, _shot.FullBounds);
                var resizedCrop = ApplyRectHandle(
                    _rectResizeOrigin, _rectResizeHandle, fullPos.X - _dragStart.X, fullPos.Y - _dragStart.Y,
                    _shot.FullBounds, MinCropSize);
                Surface.LiveCrop = resizedCrop;
                Surface.RectEdit = new RectEditOverlay(resizedCrop, _rectResizeHandle, ShowMoveCenter: true, IsCrop: true);
                break;
            case DragKind.Redact:
                _strokePoints!.Add(visiblePos);
                Surface.LiveStroke = new RedactionStroke([.. _strokePoints], _brush);
                break;
            case DragKind.Line:
                if (_lineMode == LineMode.Freehand && !shift && _strokePoints![^1] != visiblePos)
                    _strokePoints.Add(visiblePos);
                Surface.LiveDrawing = MakeLine(visiblePos, shift);
                break;
            case DragKind.Arrow:
                Surface.LiveDrawing = MakeArrow(visiblePos, shift);
                break;
            case DragKind.Shape:
                Surface.LiveDrawing = MakeGeometricShape(visiblePos, shift);
                break;
            case DragKind.ArrowStart:
                UpdateArrowHandle(ArrowHandleKind.Start, visiblePos, shift);
                break;
            case DragKind.ArrowEnd:
                UpdateArrowHandle(ArrowHandleKind.End, visiblePos, shift);
                break;
            case DragKind.ArrowBend:
                UpdateArrowHandle(ArrowHandleKind.Bend, visiblePos, shift);
                break;
            case DragKind.StickerNew:
                Surface.LiveDrawing = MakeCurrentSticker(visiblePos);
                break;
            case DragKind.StickerMaybeMove:
                UpdateStickerMove(visiblePos);
                break;
            case DragKind.TextMaybeMove:
                UpdateTextMove(visiblePos);
                break;
            case DragKind.WatermarkStampNew:
                Surface.LiveDrawing = MakeWatermarkStamp(visiblePos);
                break;
            case DragKind.WatermarkStampMaybeMove:
                UpdateWatermarkStampMove(visiblePos);
                break;
            case DragKind.WatermarkBandNew:
                Surface.LiveDrawing = MakeWatermarkBand(visiblePos.Y);
                break;
            case DragKind.WatermarkBandMaybeMove:
                UpdateWatermarkBandMove(visiblePos);
                break;
        }

        if (_lasso != null) ShowLasso(visiblePos);

        if (_drag == DragKind.None)
        {
            UpdateHoverPreview(CropTool.IsChecked == true ? ToImagePoint(e, _shot.FullBounds) : visiblePos);
        }
        else
        {
            Surface.BrushHover = RedactTool.IsChecked == true ? ToImagePoint(e, _shot.FullBounds) : null;
            Surface.HoverPreview = null;
            Surface.HoverOutline = null;
            Surface.DeleteHighlight = null;
        }

        Surface.InvalidateVisual();
    }

    private void OnSurfaceUp(object sender, MouseButtonEventArgs e)
    {
        if (_drag == DragKind.None) return;

        var kind = _drag;
        _drag = DragKind.None;
        Surface.ReleaseMouseCapture();
        Toolbar.Visibility = Visibility.Visible;
        UpdateToastPosition();
        Surface.DragRect = null;
        Surface.DragMark = null;
        Surface.LiveStroke = null;
        Surface.LiveDrawing = null;

        var visiblePos = ToImagePoint(e, _shot.VisibleBounds);
        var shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);

        switch (kind)
        {
            case DragKind.Mark:
                FinishMark(visiblePos);
                break;
            case DragKind.MarkResize:
                if (_markResizeCommitted) UiSounds.Play(UiSound.Draw);
                _markResizeIndex = -1;
                _markResizeCommitted = false;
                break;
            case DragKind.Redact:
                _shot.History.Apply(_shot.State.AddRedaction(new RedactionStroke([.. _strokePoints!], _brush)));
                _strokePoints = null;
                UiSounds.Play(UiSound.Draw);
                break;
            case DragKind.Crop:
                FinishCrop(ToImagePoint(e, _shot.FullBounds));
                break;
            case DragKind.CropResize:
                if (Surface.LiveCrop is { } finalCrop && finalCrop != _rectResizeOrigin)
                {
                    _shot.History.Apply(_shot.State.ApplyCrop(finalCrop));
                    UiSounds.Play(UiSound.Draw);
                }
                Surface.LiveCrop = null;
                break;
            case DragKind.Line:
                var line = MakeLine(visiblePos, shift);
                _strokePoints = null;
                _shot.History.Apply(_shot.State.AddDrawing(line));
                UiSounds.Play(UiSound.Draw);
                break;
            case DragKind.Arrow:
                if (MakeArrow(visiblePos, shift) is { } arrow)
                {
                    _shot.History.Apply(_shot.State.AddDrawing(arrow));
                    _activeArrow = arrow;
                    Surface.ArrowEditHandles = new ArrowHandles(arrow.Start, arrow.End, arrow.BendPoint, ArrowHandleKind.None);
                    ShowToast(L.ArrowEditHint);
                    UiSounds.Play(UiSound.Draw);
                }
                break;
            case DragKind.Shape:
                if (MakeGeometricShape(visiblePos, shift) is { } geo)
                {
                    _shot.History.Apply(_shot.State.AddDrawing(geo));
                    UiSounds.Play(UiSound.Draw);
                }
                break;
            case DragKind.ArrowStart:
                UpdateArrowHandle(ArrowHandleKind.Start, visiblePos, shift);
                break;
            case DragKind.ArrowEnd:
                UpdateArrowHandle(ArrowHandleKind.End, visiblePos, shift);
                break;
            case DragKind.ArrowBend:
                UpdateArrowHandle(ArrowHandleKind.Bend, visiblePos, shift);
                break;
            case DragKind.StickerNew:
                if (MakeCurrentSticker(visiblePos) is { } placed)
                {
                    _shot.History.Apply(_shot.State.AddDrawing(placed));
                    UiSounds.Play(!placed.IsCustom && StickerCatalog.IsChainable(placed.Kind) && placed.Center != visiblePos ? UiSound.Snap : UiSound.Stamp);
                }
                break;
            case DragKind.StickerMaybeMove:
                if (!_moveStarted && MakeCurrentSticker(visiblePos) is { } onTop)
                {
                    _shot.History.Apply(_shot.State.AddDrawing(onTop));
                    UiSounds.Play(!onTop.IsCustom && StickerCatalog.IsChainable(onTop.Kind) && onTop.Center != visiblePos ? UiSound.Snap : UiSound.Stamp);
                }
                ResetMoveState();
                break;
            case DragKind.TextMaybeMove:
                if (!_moveStarted)
                {
                    var editIdx = _moveIndex;
                    ResetMoveState();
                    var existing = (DrawnText)_shot.State.Drawings[editIdx];
                    OpenTextEditor(existing.Position, editIdx);
                }
                else
                {
                    ResetMoveState();
                }
                break;
            case DragKind.WatermarkStampNew:
                if (!string.IsNullOrWhiteSpace(_watermarkText))
                {
                    _shot.History.Apply(_shot.State.AddDrawing(MakeWatermarkStamp(visiblePos)));
                    UiSounds.Play(UiSound.Stamp);
                }
                break;
            case DragKind.WatermarkStampMaybeMove:
                if (!_moveStarted && !string.IsNullOrWhiteSpace(_watermarkText))
                {
                    _shot.History.Apply(_shot.State.AddDrawing(MakeWatermarkStamp(visiblePos)));
                    UiSounds.Play(UiSound.Stamp);
                }
                ResetMoveState();
                break;
            case DragKind.WatermarkBandNew:
                if (!string.IsNullOrWhiteSpace(_watermarkText))
                {
                    _shot.History.Apply(_shot.State.AddDrawing(MakeWatermarkBand(visiblePos.Y)));
                    UiSounds.Play(UiSound.Stamp);
                }
                break;
            case DragKind.WatermarkBandMaybeMove:
                if (!_moveStarted && !string.IsNullOrWhiteSpace(_watermarkText))
                {
                    _shot.History.Apply(_shot.State.AddDrawing(MakeWatermarkBand(visiblePos.Y)));
                    UiSounds.Play(UiSound.Stamp);
                }
                ResetMoveState();
                break;
        }

        UpdateHoverPreview(CropTool.IsChecked == true ? ToImagePoint(e, _shot.FullBounds) : visiblePos);
        RefreshControls();
        Surface.InvalidateVisual();
    }

    // ---- Dragging existing stickers, text, and watermarks ----

    private bool ExceedsMoveThreshold(PixelPoint pos)
    {
        double dx = pos.X - _dragStart.X, dy = pos.Y - _dragStart.Y;
        return Math.Sqrt(dx * dx + dy * dy) > MoveDragThreshold * _shot.UiScale;
    }

    private void CommitMovedDrawing(DrawingItem updated)
    {
        var next = _shot.State.ReplaceDrawingAt(_moveIndex, updated);
        if (!_moveStarted)
        {
            _moveStarted = true;
            _shot.History.Apply(next);
        }
        else
        {
            _shot.History.ReplaceCurrent(next);
        }
    }

    private void UpdateStickerMove(PixelPoint pos)
    {
        if (!_moveStarted && !ExceedsMoveThreshold(pos)) return;
        var orig = (DrawnSticker)_moveOriginal!;
        var raw = _shot.VisibleBounds.Clamp(new PixelPoint(pos.X + _moveGrabOffset.X, pos.Y + _moveGrabOffset.Y));
        var snapped = orig.IsCustom ? raw : SnapChainSticker(orig.Kind, orig.Size, raw, excludeIndex: _moveIndex);
        CommitMovedDrawing(orig with { Center = snapped });
    }

    private void UpdateTextMove(PixelPoint pos)
    {
        if (!_moveStarted && !ExceedsMoveThreshold(pos)) return;
        var orig = (DrawnText)_moveOriginal!;
        var moved = _shot.VisibleBounds.Clamp(new PixelPoint(pos.X + _moveGrabOffset.X, pos.Y + _moveGrabOffset.Y));
        CommitMovedDrawing(orig with { Position = moved });
    }

    private void UpdateWatermarkStampMove(PixelPoint pos)
    {
        if (!_moveStarted && !ExceedsMoveThreshold(pos)) return;
        var orig = (DrawnWatermarkStamp)_moveOriginal!;
        var moved = _shot.VisibleBounds.Clamp(new PixelPoint(pos.X + _moveGrabOffset.X, pos.Y + _moveGrabOffset.Y));
        CommitMovedDrawing(orig with { Center = moved });
    }

    private void UpdateWatermarkBandMove(PixelPoint pos)
    {
        if (!_moveStarted && !ExceedsMoveThreshold(pos)) return;
        var orig = (DrawnWatermarkBand)_moveOriginal!;
        var newY = Math.Clamp(pos.Y + _moveGrabOffset.Y, _shot.VisibleBounds.Y, _shot.VisibleBounds.Bottom);
        CommitMovedDrawing(orig with { Y = newY });
    }

    private void ResetMoveState()
    {
        _moveIndex = -1;
        _moveOriginal = null;
        _moveStarted = false;
    }

    internal int FindStickerAt(PixelPoint p)
    {
        var list = _shot.State.Drawings;
        for (var i = list.Count - 1; i >= 0; i--)
        {
            if (list[i] is DrawnSticker s && s.Contains(p)) return i;
        }
        return -1;
    }

    internal int FindTextAt(PixelPoint p)
    {
        var pt = new Point(p.X, p.Y);
        var list = _shot.State.Drawings;
        for (var i = list.Count - 1; i >= 0; i--)
        {
            if (list[i] is DrawnText t && DrawingRenderer.TextBounds(t).Contains(pt)) return i;
        }
        return -1;
    }

    internal int FindWatermarkStampAt(PixelPoint p)
    {
        var pt = new Point(p.X, p.Y);
        var list = _shot.State.Drawings;
        for (var i = list.Count - 1; i >= 0; i--)
        {
            if (list[i] is DrawnWatermarkStamp s && DrawingRenderer.WatermarkStampBounds(s).Contains(pt)) return i;
        }
        return -1;
    }

    internal int FindWatermarkBandAt(int y)
    {
        var list = _shot.State.Drawings;
        for (var i = list.Count - 1; i >= 0; i--)
        {
            if (list[i] is DrawnWatermarkBand b && DrawingRenderer.WatermarkBandContainsY(b, y)) return i;
        }
        return -1;
    }

    internal PixelPoint SnapChainSticker(StickerKind kind, int size, PixelPoint target, int excludeIndex)
    {
        if (!StickerCatalog.IsChainable(kind) || Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)) return target;

        var threshold = Math.Max(18.0, size * 0.34);
        var bestDist = threshold;
        var best = target;
        var list = _shot.State.Drawings;

        for (var i = 0; i < list.Count; i++)
        {
            if (i == excludeIndex || list[i] is not DrawnSticker other || other.IsCustom || other.Kind != kind) continue;
            var step = (int)Math.Round((other.Size + size) / 2.0);
            PixelPoint[] candidates = [new(other.Center.X + step, other.Center.Y), new(other.Center.X - step, other.Center.Y)];
            foreach (var c in candidates)
            {
                double dx = target.X - c.X, dy = target.Y - c.Y;
                var d = Math.Sqrt(dx * dx + dy * dy);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = _shot.VisibleBounds.Clamp(c);
                }
            }
        }
        return best;
    }

    // ---- Lines, arrows & geometric shapes ----

    internal DrawnLine MakeLine(PixelPoint end, bool shift)
    {
        var thickness = Scaled(_lineThickness);
        if (_lineMode == LineMode.Straight)
        {
            var snapped = shift ? ToStraight(_dragStart, end, _shot.VisibleBounds) : end;
            return new DrawnLine([_dragStart, snapped], _color, thickness);
        }

        if (shift) return new DrawnLine([_dragStart, end], _color, thickness);

        var points = _strokePoints is { Count: > 0 } list ? list : [_dragStart];
        return new DrawnLine([.. points], _color, thickness);
    }

    internal DrawnArrow? MakeArrow(PixelPoint end, bool shift)
    {
        if (!_arrowCurved && shift) end = ToStraight(_dragStart, end, _shot.VisibleBounds);
        double dx = end.X - _dragStart.X, dy = end.Y - _dragStart.Y;
        if (Math.Sqrt(dx * dx + dy * dy) <= ClickThreshold) return null;

        PixelPoint? bend = _arrowCurved ? DrawnArrow.DefaultBendPoint(_dragStart, end, _shot.VisibleBounds) : null;
        return new DrawnArrow(_dragStart, end, bend, _arrowStyle, _color, Scaled(_arrowThickness));
    }

    internal DrawnShape? MakeGeometricShape(PixelPoint end, bool shift)
    {
        if (shift) end = ToSquare(_dragStart, end, _shot.VisibleBounds);
        var bounds = PixelRect.FromCorners(_dragStart, end);
        if (bounds.Width <= ClickThreshold && bounds.Height <= ClickThreshold) return null;
        return new DrawnShape(bounds, _geoShapeKind, _color, Scaled(_geoShapeThickness), _geoShapeFilled);
    }

    internal void UpdateArrowHandle(ArrowHandleKind handle, PixelPoint point, bool shift)
    {
        if (_activeArrow == null) return;
        DrawnArrow updated;
        switch (handle)
        {
            case ArrowHandleKind.Start:
                if (!_activeArrow.IsCurved && shift) point = ToStraight(_activeArrow.End, point, _shot.VisibleBounds);
                updated = _activeArrow.MoveStart(point, _shot.VisibleBounds);
                break;
            case ArrowHandleKind.End:
                if (!_activeArrow.IsCurved && shift) point = ToStraight(_activeArrow.Start, point, _shot.VisibleBounds);
                updated = _activeArrow.MoveEnd(point, _shot.VisibleBounds);
                break;
            default:
                updated = _activeArrow with { BendPoint = point };
                break;
        }

        _activeArrow = updated;
        _shot.History.ReplaceCurrent(_shot.State.ReplaceLastDrawing(updated));
        Surface.ArrowEditHandles = new ArrowHandles(updated.Start, updated.End, updated.BendPoint, handle);
    }

    internal ArrowHandleKind HitTestArrowHandle(PixelPoint point)
    {
        if (_activeArrow == null) return ArrowHandleKind.None;
        var limit = HandleHitRadius * _shot.UiScale;

        bool Near(PixelPoint target)
        {
            double dx = point.X - target.X, dy = point.Y - target.Y;
            return Math.Sqrt(dx * dx + dy * dy) <= limit;
        }

        if (_activeArrow.BendPoint is { } bend && Near(bend)) return ArrowHandleKind.Bend;
        if (Near(_activeArrow.End)) return ArrowHandleKind.End;
        if (Near(_activeArrow.Start)) return ArrowHandleKind.Start;
        return ArrowHandleKind.None;
    }

    private void ClearArrowHandles()
    {
        if (_activeArrow == null) return;
        _activeArrow = null;
        Surface.ArrowEditHandles = null;
        Surface.Cursor = Cursors.Cross;
        if (ToastText.Text == L.ArrowEditHint) Toast.Visibility = Visibility.Collapsed;
    }

    // ---- Inline text overlay editor ----

    internal void OpenTextEditor(PixelPoint imagePos, int editIndex)
    {
        _textEditorOpen = true;
        _textEditIndex = editIndex;
        _textEditPosition = imagePos;

        if (editIndex >= 0 && _shot.State.Drawings[editIndex] is DrawnText existing)
        {
            _textFont = existing.Font;
            _customFontPath = existing.CustomFontPath;
            _textBold = existing.Bold;
            _textSize = Math.Clamp((int)Math.Round(existing.FontSize / Math.Max(0.5, _shot.UiScale)), MinTextSize, MaxTextSize);
            _color = existing.Color;
            RebuildCustomFontButtons();
            SyncDrawingControls();
            TextOverlayBox.Text = existing.Text;
            Surface.HiddenDrawingIndex = editIndex;
        }
        else
        {
            TextOverlayBox.Text = "";
            Surface.HiddenDrawingIndex = -1;
        }

        ApplyTextEditorStyle();
        TextEditor.Visibility = Visibility.Visible;
        Root.UpdateLayout();

        var pt = Surface.TranslatePoint(new Point(imagePos.X, imagePos.Y), Root);
        var x = Math.Clamp(pt.X - 6, 8, Math.Max(8, Root.ActualWidth - 160));
        var y = Math.Clamp(pt.Y - 4, 8, Math.Max(8, Root.ActualHeight - 80));
        Canvas.SetLeft(TextEditor, x);
        Canvas.SetTop(TextEditor, y);

        TextOverlayBox.CaretIndex = TextOverlayBox.Text.Length;
        TextOverlayBox.Focus();
        Keyboard.Focus(TextOverlayBox);
        Surface.InvalidateVisual();
    }

    private void ApplyTextEditorStyle()
    {
        var family = (!string.IsNullOrWhiteSpace(_customFontPath) ? CustomAssets.LoadFontFamily(_customFontPath) : null)
            ?? new FontFamily(TextFontCatalog.FamilyName(_textFont));
        TextOverlayBox.FontFamily = family;
        TextOverlayBox.FontWeight = _textBold ? FontWeights.Bold : FontWeights.Normal;
        TextOverlayBox.FontSize = Math.Max(10, _textSize);
        TextOverlayBox.Foreground = new SolidColorBrush(DrawingRenderer.ToMediaColor(_color));

        var luma = 0.299 * _color.R + 0.587 * _color.G + 0.114 * _color.B;
        TextEditor.Background = new SolidColorBrush(luma > 160 ? Color.FromArgb(0x66, 0x10, 0x10, 0x14) : Color.FromArgb(0x55, 0xFF, 0xFF, 0xFF));
    }

    internal void CommitTextEditor()
    {
        if (!_textEditorOpen) return;
        var text = TextOverlayBox.Text.TrimEnd();
        var editIdx = _textEditIndex;
        var pos = _textEditPosition;
        CloseTextEditor();

        if (string.IsNullOrWhiteSpace(text))
        {
            if (editIdx >= 0) _shot.History.Apply(_shot.State.RemoveDrawingAt(editIdx));
        }
        else
        {
            var item = new DrawnText(text, pos, _textFont, Scaled(_textSize), _color, _textBold, _customFontPath);
            if (editIdx >= 0) _shot.History.Apply(_shot.State.ReplaceDrawingAt(editIdx, item));
            else _shot.History.Apply(_shot.State.AddDrawing(item));
            UiSounds.Play(UiSound.Stamp);
        }
        RefreshControls();
        Surface.InvalidateVisual();
    }

    private void CancelTextEditor()
    {
        if (!_textEditorOpen) return;
        CloseTextEditor();
    }

    private void CloseTextEditor()
    {
        _textEditorOpen = false;
        _textEditIndex = -1;
        Surface.HiddenDrawingIndex = -1;
        TextEditor.Visibility = Visibility.Collapsed;
        Focus();
        Surface.InvalidateVisual();
    }

    private void OnTextOverlayKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
        {
            CommitTextEditor();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            CancelTextEditor();
            e.Handled = true;
        }
    }

    // ---- Watermark helpers ----

    private static bool IsFullscreenWatermarkMode(WatermarkMode mode) =>
        mode is WatermarkMode.TileHorizontal or WatermarkMode.TileDiagonal;

    private DrawnWatermarkStamp MakeWatermarkStamp(PixelPoint center) =>
        new(_watermarkText.Trim(), center, _watermarkFrame, Scaled(_watermarkSize), _watermarkColor, _watermarkOpacity);

    private DrawnWatermarkBand MakeWatermarkBand(int y) =>
        new(_watermarkText.Trim(), y, Scaled(_watermarkSize), _watermarkColor, _watermarkOpacity);

    private void ApplyFullscreenWatermark(WatermarkMode mode)
    {
        var text = _watermarkText.Trim();
        var wm = text.Length == 0
            ? null
            : new FullscreenWatermark(text, mode, Scaled(_watermarkSize), _watermarkColor, _watermarkOpacity, _watermarkBlur);

        var next = _shot.State.WithWatermark(wm);
        if (ReferenceEquals(_shot.State, _watermarkStep)) _shot.History.ReplaceCurrent(next);
        else _shot.History.Apply(next);
        _watermarkStep = next;
        RefreshControls();
        Surface.InvalidateVisual();
    }

    private void ApplyLiveFullscreenWatermarkIfActive()
    {
        if (IsFullscreenWatermarkMode(_watermarkMode) && !string.IsNullOrWhiteSpace(_watermarkText))
            ApplyFullscreenWatermark(_watermarkMode);
        else if (_shot.State.Watermark != null && IsFullscreenWatermarkMode(_watermarkMode))
            ApplyFullscreenWatermark(_watermarkMode);
    }

    // ---- Hover preview & cursor ----

    private void UpdateHoverPreview(PixelPoint? point)
    {
        Surface.BrushHover = null;
        Surface.BrushHoverColor = null;
        Surface.HoverPreview = null;
        Surface.HoverOutline = null;
        Surface.DeleteHighlight = null;
        Surface.RectEdit = null;
        Surface.Cursor = Cursors.Cross;

        if (_activeArrow != null)
        {
            var hot = point is { } pt ? HitTestArrowHandle(pt) : ArrowHandleKind.None;
            Surface.ArrowEditHandles = new ArrowHandles(_activeArrow.Start, _activeArrow.End, _activeArrow.BendPoint, hot);
            if (hot != ArrowHandleKind.None) Surface.Cursor = Cursors.SizeAll;
        }

        if (CropTool.IsChecked == true && _shot.State.Crop is { } activeCrop)
        {
            var hot = point is { } pt ? HitTestRectHandle(activeCrop, pt, allowCenterMove: true, _shot.UiScale) : RectHandleKind.None;
            Surface.RectEdit = new RectEditOverlay(activeCrop, hot, ShowMoveCenter: true, IsCrop: true);
            Surface.Cursor = CursorForRectHandle(hot);
            Surface.InvalidateVisual();
            return;
        }

        if (point is not { } p)
        {
            Surface.InvalidateVisual();
            return;
        }

        if (MarkTool.IsChecked == true && Shape != MarkShape.Lasso)
        {
            var (idx, hot) = FindMarkResizeHandle(p);
            if (idx >= 0)
            {
                Surface.RectEdit = new RectEditOverlay(_shot.State.Marks[idx].Area, hot, ShowMoveCenter: false, IsCrop: false);
                Surface.Cursor = CursorForRectHandle(hot);
            }
        }
        else if (DeleteTool.IsChecked == true)
        {
            if (FindDeletableAt(p) is { } target)
            {
                Surface.DeleteHighlight = target.Bounds;
                Surface.Cursor = Cursors.Hand;
            }
        }
        else if (RedactTool.IsChecked == true)
        {
            Surface.BrushHover = p;
            Surface.BrushThickness = _brush;
        }
        else if (LineTool.IsChecked == true)
        {
            Surface.BrushHover = p;
            Surface.BrushThickness = Scaled(_lineThickness);
            Surface.BrushHoverColor = _color;
        }
        else if (StickerTool.IsChecked == true)
        {
            var hitIdx = FindStickerAt(p);
            if (hitIdx >= 0 && _shot.State.Drawings[hitIdx] is DrawnSticker hit)
            {
                var half = hit.Size / 2.0;
                Surface.HoverOutline = new Rect(hit.Center.X - half, hit.Center.Y - half, hit.Size, hit.Size);
            }
            Surface.HoverPreview = MakeCurrentSticker(p);
        }
        else if (TextTool.IsChecked == true && !_textEditorOpen)
        {
            var hitIdx = FindTextAt(p);
            if (hitIdx >= 0 && _shot.State.Drawings[hitIdx] is DrawnText hit)
            {
                Surface.HoverOutline = DrawingRenderer.TextBounds(hit);
                Surface.Cursor = Cursors.SizeAll;
            }
            else
            {
                Surface.Cursor = Cursors.IBeam;
            }
        }
        else if (WatermarkTool.IsChecked == true)
        {
            if (_watermarkMode == WatermarkMode.Single)
            {
                var hitIdx = FindWatermarkStampAt(p);
                if (hitIdx >= 0 && _shot.State.Drawings[hitIdx] is DrawnWatermarkStamp hit)
                {
                    Surface.HoverOutline = DrawingRenderer.WatermarkStampBounds(hit);
                    Surface.Cursor = Cursors.SizeAll;
                }
                if (!string.IsNullOrWhiteSpace(_watermarkText))
                    Surface.HoverPreview = MakeWatermarkStamp(p);
            }
            else if (_watermarkMode == WatermarkMode.Band)
            {
                var hitIdx = FindWatermarkBandAt(p.Y);
                if (hitIdx >= 0) Surface.Cursor = Cursors.SizeNS;
                if (!string.IsNullOrWhiteSpace(_watermarkText))
                    Surface.HoverPreview = MakeWatermarkBand(p.Y);
            }
        }

        Surface.InvalidateVisual();
    }

    // ---- Marks, crop & lasso ----

    private void FinishMark(PixelPoint end)
    {
        if (DraggedMark(end) is { } mark)
        {
            _shot.History.Apply(_shot.State.AddMark(mark));
            UiSounds.Play(UiSound.Draw);
            OpenEditor(_shot.State.Marks.Count - 1, isNew: true);
            return;
        }

        var existing = ShotRenderer.HitTest(
            _shot.State, _shotIndex, _shot.UiScale, _shot.VisibleBounds, new Point(end.X, end.Y));
        if (existing >= 0)
        {
            OpenEditor(existing, isNew: false);
            return;
        }

        _shot.History.Apply(_shot.State.AddMark(new PixelRect(end.X, end.Y, 0, 0)));
        UiSounds.Play(UiSound.Draw);
        OpenEditor(_shot.State.Marks.Count - 1, isNew: true);
    }

    private void FinishCrop(PixelPoint end)
    {
        var crop = PixelRect.FromCorners(_dragStart, end);
        if (crop.Width < MinCropSize || crop.Height < MinCropSize) return;

        _shot.History.Apply(_shot.State.ApplyCrop(crop));
        UiSounds.Play(UiSound.Draw);
        ShowToast(L.CropEditHint);
    }

    private Mark? DraggedMark(PixelPoint end)
    {
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) end = ToSquare(_dragStart, end, _shot.VisibleBounds);
        var mark = new Mark(PixelRect.FromCorners(_dragStart, end), "", Shape);
        return IsTooSmall(mark) ? null : mark;
    }

    private static bool IsTooSmall(Mark mark) => mark.Area.Width <= ClickThreshold && mark.Area.Height <= ClickThreshold;

    private void OnLassoClick(PixelPoint point, int clickCount)
    {
        if (_lasso == null)
        {
            var existing = ShotRenderer.BadgeAt(
                _shot.State, _shotIndex, _shot.UiScale, _shot.VisibleBounds, new Point(point.X, point.Y));
            if (existing >= 0)
            {
                OpenEditor(existing, isNew: false);
                return;
            }

            _lasso = [point];
            Toolbar.Visibility = Visibility.Hidden;
        }
        else if (clickCount > 1 || IsOnFirstPoint(point))
        {
            if (TryCloseLasso()) return;
        }
        else
        {
            var next = LassoPoint(point);
            if (next != _lasso[^1]) _lasso.Add(next);
        }

        ShowToast(L.LassoHint);
        ShowLasso(point);
    }

    private bool IsOnFirstPoint(PixelPoint p)
    {
        double dx = p.X - _lasso![0].X, dy = p.Y - _lasso[0].Y;
        return _lasso.Count >= LassoMinPoints && Math.Sqrt(dx * dx + dy * dy) <= LassoCloseDistance * _shot.UiScale;
    }

    private PixelPoint LassoPoint(PixelPoint p) =>
        Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? ToStraight(_lasso![^1], p, _shot.VisibleBounds) : p;

    private void ShowLasso(PixelPoint pointer)
    {
        var closing = IsOnFirstPoint(pointer);
        Surface.Lasso = new LassoInProgress([.. _lasso!], closing ? _lasso![0] : LassoPoint(pointer), closing);
        Surface.InvalidateVisual();
    }

    private bool TryCloseLasso()
    {
        if (_lasso!.Count < LassoMinPoints) return false;
        var mark = Mark.Lasso(_lasso);
        if (IsTooSmall(mark)) return false;

        EndLasso();
        _shot.History.Apply(_shot.State.AddMark(mark));
        UiSounds.Play(UiSound.Draw);
        OpenEditor(_shot.State.Marks.Count - 1, isNew: true);
        RefreshControls();
        return true;
    }

    private void EndLasso()
    {
        _lasso = null;
        Surface.Lasso = null;
        Toast.Visibility = Visibility.Collapsed;
        Toolbar.Visibility = Visibility.Visible;
        UpdateToastPosition();
        Surface.InvalidateVisual();
    }

    private void RemoveLassoPoint()
    {
        if (_lasso!.Count == 1)
        {
            EndLasso();
            return;
        }

        _lasso.RemoveAt(_lasso.Count - 1);
        ShowLasso(_shot.VisibleBounds.Clamp(Surface.Lasso!.Pointer));
    }

    private void OnLassoKey(Key key, bool ctrl)
    {
        if (key == Key.Enter) TryCloseLasso();
        else if (key == Key.Escape) EndLasso();
        else if (key is Key.Back or Key.Delete || (ctrl && key == Key.Z)) RemoveLassoPoint();
    }

    internal static PixelPoint ToStraight(PixelPoint from, PixelPoint to, PixelRect bounds)
    {
        double dx = to.X - from.X, dy = to.Y - from.Y;
        if (dx == 0 && dy == 0) return to;

        var angle = Math.Round(Math.Atan2(dy, dx) / (Math.PI / 4)) * (Math.PI / 4);
        int stepX = Math.Sign(Math.Round(Math.Cos(angle), 6)), stepY = Math.Sign(Math.Round(Math.Sin(angle), 6));
        var along = Math.Abs(dx * stepX + dy * stepY) / (stepX != 0 && stepY != 0 ? 2 : 1);
        var length = (int)Math.Round(along);
        if (stepX != 0) length = Math.Min(length, stepX < 0 ? from.X - bounds.X : bounds.Right - from.X);
        if (stepY != 0) length = Math.Min(length, stepY < 0 ? from.Y - bounds.Y : bounds.Bottom - from.Y);
        return new PixelPoint(from.X + stepX * length, from.Y + stepY * length);
    }

    internal static PixelPoint ToSquare(PixelPoint start, PixelPoint end, PixelRect bounds)
    {
        int dx = end.X - start.X, dy = end.Y - start.Y;
        var roomX = dx < 0 ? start.X - bounds.X : bounds.Right - start.X;
        var roomY = dy < 0 ? start.Y - bounds.Y : bounds.Bottom - start.Y;
        var side = Math.Min(Math.Max(Math.Abs(dx), Math.Abs(dy)), Math.Min(roomX, roomY));
        return new PixelPoint(start.X + (dx < 0 ? -side : side), start.Y + (dy < 0 ? -side : side));
    }

    private void OnSurfaceLeave(object sender, MouseEventArgs e)
    {
        if (_drag != DragKind.None) return;
        _lastHoverPoint = null;
        UpdateHoverPreview(null);
    }

    private void OnSurfaceWheel(object sender, MouseWheelEventArgs e)
    {
        var delta = Math.Sign(e.Delta);
        if (delta == 0) return;

        if (RedactTool.IsChecked == true)
        {
            _brush = Math.Clamp(_brush + delta * (int)(4 * _shot.UiScale), MinBrush, MaxBrush);
            _refreshing = true;
            RedactBrushSlider.Value = Math.Clamp((int)Math.Round(_brush / Math.Max(0.5, _shot.UiScale)), MinBrush, MaxBrush);
            _refreshing = false;
            Surface.BrushThickness = _brush;
            Surface.InvalidateVisual();
        }
        else if (LineTool.IsChecked == true)
        {
            _lineThickness = Math.Clamp(_lineThickness + delta, MinLineThickness, MaxLineThickness);
            _refreshing = true;
            ThicknessSlider.Value = _lineThickness;
            _refreshing = false;
            UpdateHoverPreview(_lastHoverPoint);
        }
        else if (ArrowTool.IsChecked == true)
        {
            _arrowThickness = Math.Clamp(_arrowThickness + delta, MinArrowThickness, MaxArrowThickness);
            _refreshing = true;
            ThicknessSlider.Value = _arrowThickness;
            _refreshing = false;
        }
        else if (ShapeDrawTool.IsChecked == true && !_geoShapeFilled)
        {
            _geoShapeThickness = Math.Clamp(_geoShapeThickness + delta, MinShapeThickness, MaxShapeThickness);
            _refreshing = true;
            ThicknessSlider.Value = _geoShapeThickness;
            _refreshing = false;
        }
        else if (StickerTool.IsChecked == true)
        {
            _stickerSize = Math.Clamp(_stickerSize + delta * 8, MinStickerSize, MaxStickerSize);
            _refreshing = true;
            StickerSizeSlider.Value = _stickerSize;
            _refreshing = false;
            UpdateHoverPreview(_lastHoverPoint);
        }
        else if (TextTool.IsChecked == true)
        {
            _textSize = Math.Clamp(_textSize + delta * 2, MinTextSize, MaxTextSize);
            _refreshing = true;
            ThicknessSlider.Value = _textSize;
            _refreshing = false;
            if (_textEditorOpen) ApplyTextEditorStyle();
        }
        else if (WatermarkTool.IsChecked == true)
        {
            _watermarkSize = Math.Clamp(_watermarkSize + delta * 2, MinWatermarkSize, MaxWatermarkSize);
            _refreshing = true;
            WmSizeSlider.Value = _watermarkSize;
            _refreshing = false;
            ApplyLiveFullscreenWatermarkIfActive();
            UpdateHoverPreview(_lastHoverPoint);
        }
    }

    // ---- Toolbar event handlers ----

    private void OnToolChanged(object sender, RoutedEventArgs e)
    {
        if (!IsInitialized) return;
        CancelEyedropper();
        if (IsEditorOpen) CommitEditor();
        if (_textEditorOpen && TextTool.IsChecked != true) CommitTextEditor();
        CloseColorPicker();
        ClearArrowHandles();

        _refreshing = true;
        UpdateThicknessSlider();
        UpdateOptionsBar();
        _refreshing = false;

        if (WatermarkTool.IsChecked == true && string.IsNullOrWhiteSpace(_watermarkText))
            WatermarkTextBox.Focus();

        UpdateHoverPreview(_lastHoverPoint);
        Surface.InvalidateVisual();
    }

    private void OnShapeClick(object sender, RoutedEventArgs e) => MarkTool.IsChecked = true;

    private void OnRedactBrushChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_refreshing || !IsInitialized) return;
        _brush = Math.Clamp(Scaled((int)Math.Round(e.NewValue)), MinBrush, MaxBrush);
        Surface.BrushThickness = _brush;
        Surface.InvalidateVisual();
    }

    private void OnRedactBrushWheel(object sender, MouseWheelEventArgs e)
    {
        RedactBrushSlider.Value += Math.Sign(e.Delta) * 4;
        e.Handled = true;
    }

    private void OnLineModeChanged(object sender, RoutedEventArgs e)
    {
        if (_refreshing || !IsInitialized) return;
        _lineMode = LineStraightMode.IsChecked == true ? LineMode.Straight : LineMode.Freehand;
    }

    private void OnArrowCurveChanged(object sender, RoutedEventArgs e)
    {
        if (_refreshing || !IsInitialized) return;
        _arrowCurved = ArrowCurvedMode.IsChecked == true;
    }

    private void OnArrowStyleChanged(object sender, RoutedEventArgs e)
    {
        if (_refreshing || !IsInitialized) return;
        _arrowStyle = ArrowOpenStyle.IsChecked == true ? ArrowStyle.Open
            : ArrowDoubleStyle.IsChecked == true ? ArrowStyle.Double
            : ArrowBlockStyle.IsChecked == true ? ArrowStyle.Block
            : ArrowStyle.Classic;
    }

    private void OnGeoShapeChanged(object sender, RoutedEventArgs e)
    {
        if (_refreshing || !IsInitialized) return;
        _geoShapeKind = GeoEllipseButton.IsChecked == true ? GeometricKind.Ellipse
            : GeoTriangleButton.IsChecked == true ? GeometricKind.Triangle
            : GeoDiamondButton.IsChecked == true ? GeometricKind.Diamond
            : GeoStarButton.IsChecked == true ? GeometricKind.Star
            : GeometricKind.Rectangle;
    }

    private void OnGeoFillChanged(object sender, RoutedEventArgs e)
    {
        if (_refreshing || !IsInitialized) return;
        _geoShapeFilled = ShapeFilledRadio.IsChecked == true;
        _refreshing = true;
        UpdateThicknessSlider();
        _refreshing = false;
    }

    private void OnTextFontChanged(object sender, RoutedEventArgs e)
    {
        if (_refreshing || !IsInitialized) return;
        _customFontPath = null;
        _textFont = FontSerifButton.IsChecked == true ? TextFont.Serif
            : FontMonoButton.IsChecked == true ? TextFont.Mono
            : FontHandButton.IsChecked == true ? TextFont.Handwriting
            : FontDisplayButton.IsChecked == true ? TextFont.Display
            : TextFont.Sans;
        if (_textEditorOpen) ApplyTextEditorStyle();
    }

    private void OnTextBoldChanged(object sender, RoutedEventArgs e)
    {
        if (_refreshing || !IsInitialized) return;
        _textBold = TextBoldButton.IsChecked == true;
        if (_textEditorOpen) ApplyTextEditorStyle();
    }

    private void OnThicknessChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_refreshing || !IsInitialized) return;
        var val = (int)Math.Round(e.NewValue);
        if (ArrowTool.IsChecked == true) _arrowThickness = Math.Clamp(val, MinArrowThickness, MaxArrowThickness);
        else if (ShapeDrawTool.IsChecked == true) _geoShapeThickness = Math.Clamp(val, MinShapeThickness, MaxShapeThickness);
        else if (TextTool.IsChecked == true)
        {
            _textSize = Math.Clamp(val, MinTextSize, MaxTextSize);
            if (_textEditorOpen) ApplyTextEditorStyle();
        }
        else _lineThickness = Math.Clamp(val, MinLineThickness, MaxLineThickness);
        UpdateHoverPreview(_lastHoverPoint);
    }

    private void OnThicknessWheel(object sender, MouseWheelEventArgs e)
    {
        var step = TextTool.IsChecked == true ? 2 : 1;
        ThicknessSlider.Value += Math.Sign(e.Delta) * step;
        e.Handled = true;
    }

    private void OnStickerCategoryChanged(object sender, RoutedEventArgs e)
    {
        if (_refreshing || !IsInitialized) return;
        _stickerCategory = CuteCategory.IsChecked == true ? StickerCategory.Cute
            : HolidayCategory.IsChecked == true ? StickerCategory.Holiday
            : CustomCategory.IsChecked == true ? StickerCategory.Custom
            : StickerCategory.Popular;
        RebuildStickerButtons();
        UpdateHoverPreview(_lastHoverPoint);
    }

    private void OnStickerSizeChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_refreshing || !IsInitialized) return;
        _stickerSize = Math.Clamp((int)Math.Round(e.NewValue), MinStickerSize, MaxStickerSize);
        UpdateHoverPreview(_lastHoverPoint);
    }

    private void OnStickerSizeWheel(object sender, MouseWheelEventArgs e)
    {
        StickerSizeSlider.Value += Math.Sign(e.Delta) * 8;
        e.Handled = true;
    }

    private void OnWatermarkTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_refreshing || !IsInitialized) return;
        _watermarkText = WatermarkTextBox.Text;
        WatermarkPlaceholder.Visibility = string.IsNullOrEmpty(_watermarkText) ? Visibility.Visible : Visibility.Collapsed;
        ApplyLiveFullscreenWatermarkIfActive();
        UpdateHoverPreview(_lastHoverPoint);
    }

    private void OnWatermarkTextKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Escape)
        {
            Focus();
            e.Handled = true;
        }
    }

    private void OnWatermarkModeChanged(object sender, RoutedEventArgs e)
    {
        if (_refreshing || !IsInitialized) return;
        _watermarkMode = WmBandMode.IsChecked == true ? WatermarkMode.Band
            : WmHorizontalMode.IsChecked == true ? WatermarkMode.TileHorizontal
            : WmDiagonalMode.IsChecked == true ? WatermarkMode.TileDiagonal
            : WatermarkMode.Single;

        WmFramePanel.Visibility = _watermarkMode == WatermarkMode.Single ? Visibility.Visible : Visibility.Collapsed;
        WmBlurToggle.Visibility = IsFullscreenWatermarkMode(_watermarkMode) ? Visibility.Visible : Visibility.Collapsed;

        if (IsFullscreenWatermarkMode(_watermarkMode))
        {
            if (string.IsNullOrWhiteSpace(_watermarkText))
            {
                ShowToast(L.WatermarkNeedText);
                WatermarkTextBox.Focus();
            }
            else
            {
                ApplyFullscreenWatermark(_watermarkMode);
            }
        }
        UpdateHoverPreview(_lastHoverPoint);
    }

    private void OnWatermarkBlurToggled(object sender, RoutedEventArgs e)
    {
        if (_refreshing || !IsInitialized) return;
        _watermarkBlur = WmBlurToggle.IsChecked == true;
        ApplyLiveFullscreenWatermarkIfActive();
    }

    private void OnWatermarkFrameChanged(object sender, RoutedEventArgs e)
    {
        if (_refreshing || !IsInitialized) return;
        _watermarkFrame = WmFrameCircle.IsChecked == true ? WatermarkFrame.Circle
            : WmFrameTriangle.IsChecked == true ? WatermarkFrame.Triangle
            : WmFrameSquare.IsChecked == true ? WatermarkFrame.Square
            : WatermarkFrame.None;
        UpdateHoverPreview(_lastHoverPoint);
    }

    private void OnWatermarkSizeChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_refreshing || !IsInitialized) return;
        _watermarkSize = Math.Clamp((int)Math.Round(e.NewValue), MinWatermarkSize, MaxWatermarkSize);
        ApplyLiveFullscreenWatermarkIfActive();
        UpdateHoverPreview(_lastHoverPoint);
    }

    private void OnWatermarkSizeWheel(object sender, MouseWheelEventArgs e)
    {
        WmSizeSlider.Value += Math.Sign(e.Delta) * 2;
        e.Handled = true;
    }

    private void OnWatermarkOpacityChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_refreshing || !IsInitialized) return;
        var pct = (int)Math.Round(e.NewValue);
        _watermarkOpacity = Math.Clamp(pct / 100.0, 0.10, 0.90);
        WmOpacityLabel.Text = $"{pct}%";
        ApplyLiveFullscreenWatermarkIfActive();
        UpdateHoverPreview(_lastHoverPoint);
    }

    private void OnWatermarkOpacityWheel(object sender, MouseWheelEventArgs e)
    {
        WmOpacitySlider.Value += Math.Sign(e.Delta) * 5;
        e.Handled = true;
    }

    private void OnWatermarkClear(object sender, RoutedEventArgs e)
    {
        if (_shot.State.Watermark == null) return;
        _shot.History.Apply(_shot.State.WithWatermark(null));
        _watermarkStep = null;
        UiSounds.Play(UiSound.Delete);
        RefreshControls();
        Surface.InvalidateVisual();
    }

    // ---- Hotkey pickers ----

    private void PickMarkTool()
    {
        if (MarkTool.IsChecked != true) MarkTool.IsChecked = true;
        else Shape = (MarkShape)(((int)Shape + 1) % 3);
    }

    private void PickLineTool()
    {
        if (LineTool.IsChecked != true) LineTool.IsChecked = true;
        else
        {
            _lineMode = _lineMode == LineMode.Freehand ? LineMode.Straight : LineMode.Freehand;
            SyncDrawingControls();
        }
    }

    private void PickArrowTool()
    {
        if (ArrowTool.IsChecked != true) ArrowTool.IsChecked = true;
        else
        {
            _arrowCurved = !_arrowCurved;
            SyncDrawingControls();
        }
    }

    private void PickStickerTool()
    {
        if (StickerTool.IsChecked != true) StickerTool.IsChecked = true;
        else
        {
            _stickerCategory = (StickerCategory)(((int)_stickerCategory + 1) % 4);
            SyncDrawingControls();
            UpdateHoverPreview(_lastHoverPoint);
        }
    }

    // ---- Mark comment editor ----

    private void OpenEditor(int index, bool isNew)
    {
        _editIndex = index;
        _editIsNew = isNew;
        EditorLabel.Text = ShotQueue.LabelOf(_shotIndex, index);
        CommentBox.Text = _shot.State.Marks[index].Comment;
        CommentBox.CaretIndex = CommentBox.Text.Length;
        Surface.HiddenCommentIndex = index;

        Editor.Visibility = Visibility.Visible;
        Root.UpdateLayout();
        PositionEditor(_shot.State.Marks[index].Area);
        CommentBox.Focus();
        Keyboard.Focus(CommentBox);
    }

    private void PositionEditor(PixelRect area)
    {
        const double gap = 10;
        var below = Surface.TranslatePoint(new Point(area.X, area.Bottom), Root);
        var above = Surface.TranslatePoint(new Point(area.X, area.Y), Root);
        var width = Editor.ActualWidth;
        var height = Editor.ActualHeight;

        var x = Math.Clamp(below.X, gap, Math.Max(gap, Root.ActualWidth - width - gap));
        var y = below.Y + gap;
        if (y + height > Root.ActualHeight - gap) y = above.Y - height - gap;
        y = Math.Clamp(y, gap, Math.Max(gap, Root.ActualHeight - height - gap));

        Canvas.SetLeft(Editor, x);
        Canvas.SetTop(Editor, y);
    }

    private void CommitEditor()
    {
        var index = _editIndex;
        var isNew = _editIsNew;
        var text = CommentBox.Text.Trim();
        CloseEditor();

        var next = _shot.State.WithComment(index, text);
        if (isNew) _shot.History.ReplaceCurrent(next);
        else if (text != _shot.State.Marks[index].Comment) _shot.History.Apply(next);
    }

    private void CancelEditor()
    {
        var isNew = _editIsNew;
        CloseEditor();
        if (isNew) _shot.History.DropCurrent();
    }

    private void CloseEditor()
    {
        _editIndex = -1;
        _editIsNew = false;
        Surface.HiddenCommentIndex = -1;
        Editor.Visibility = Visibility.Collapsed;
        Focus();
        RefreshControls();
        Surface.InvalidateVisual();
    }

    private void OnDeleteMark(object sender, RoutedEventArgs e)
    {
        var index = _editIndex;
        var isNew = _editIsNew;
        CloseEditor();
        if (isNew) _shot.History.DropCurrent();
        else _shot.History.Apply(_shot.State.RemoveMark(index));
        UiSounds.Play(UiSound.Delete);
        RefreshControls();
        Surface.InvalidateVisual();
    }

    private void OnCommentKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
        {
            CommitEditor();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            CancelEditor();
            e.Handled = true;
        }
    }

    // ---- Keyboard shortcuts ----

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Handled) return;

        if (_eyedropperActive && e.Key == Key.Escape)
        {
            CancelEyedropper();
            e.Handled = true;
            return;
        }

        var ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        var shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);

        if (ctrl && e.Key == Key.S && _drag == DragKind.None && _lasso == null)
        {
            if (!e.IsRepeat) RequestSave(withComments: shift);
            e.Handled = true;
            return;
        }

        if (IsEditorOpen || _textEditorOpen || IsTextInputFocused()) return;

        if (IsColorPickerOpen)
        {
            if (e.Key is Key.Escape or Key.Enter)
            {
                CloseColorPicker();
                e.Handled = true;
            }
            return;
        }

        if (_lasso != null)
        {
            OnLassoKey(e.Key, ctrl);
            e.Handled = true;
            return;
        }

        if (ctrl && e.Key == Key.Z && !shift) Undo();
        else if (ctrl && (e.Key == Key.Y || (e.Key == Key.Z && shift))) Redo();
        else if (e.Key == Key.D1 || e.Key == Key.NumPad1) PickMarkTool();
        else if (e.Key == Key.D2 || e.Key == Key.NumPad2) RedactTool.IsChecked = true;
        else if (e.Key == Key.D3 || e.Key == Key.NumPad3) CropTool.IsChecked = true;
        else if (e.Key == Key.D4 || e.Key == Key.NumPad4) SetBlur(_shot.State.Blur == 0);
        else if (e.Key == Key.D5 || e.Key == Key.NumPad5) PickLineTool();
        else if (e.Key == Key.D6 || e.Key == Key.NumPad6) PickArrowTool();
        else if (e.Key == Key.D7 || e.Key == Key.NumPad7) PickStickerTool();
        else if (e.Key == Key.D8 || e.Key == Key.NumPad8) TextTool.IsChecked = true;
        else if (e.Key == Key.D9 || e.Key == Key.NumPad9) WatermarkTool.IsChecked = true;
        else if (e.Key == Key.D0 || e.Key == Key.NumPad0) DeleteTool.IsChecked = true;
        else if (e.Key == Key.F) ShapeDrawTool.IsChecked = true;
        else if (e.Key == Key.Enter && _activeArrow != null) { ClearArrowHandles(); Surface.InvalidateVisual(); }
        else if (e.Key == Key.Enter) Finish(keep: true);
        else if (e.Key == Key.Escape) RequestCancel();
        else return;

        e.Handled = true;
    }

    // ---- Blur, undo/redo, save, finish ----

    private void OnBlurClick(object sender, RoutedEventArgs e) => SetBlur(BlurButton.IsChecked == true);

    private void SetBlur(bool on)
    {
        if (IsEditorOpen) CommitEditor();
        if (_textEditorOpen) CommitTextEditor();
        ClearArrowHandles();
        _shot.History.Apply(_shot.State.WithBlur(on ? BlurLevel : 0));
        _blurStep = _shot.State;
        RefreshControls();
        Surface.InvalidateVisual();
        if (on && _shot.State.Marks.IsEmpty) ShowToast(L.BlurNeedsMark);
    }

    private void OnBlurLevel(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_refreshing || !IsInitialized) return;

        BlurLevel = (int)Math.Round(e.NewValue);
        if (_shot.State.Blur == 0) return;

        var next = _shot.State.WithBlur(BlurLevel);
        if (ReferenceEquals(_shot.State, _blurStep)) _shot.History.ReplaceCurrent(next);
        else _shot.History.Apply(next);
        _blurStep = next;
        RefreshControls();
        Surface.InvalidateVisual();
    }

    private void OnBlurWheel(object sender, MouseWheelEventArgs e)
    {
        BlurSlider.Value += Math.Sign(e.Delta);
        e.Handled = true;
    }

    private void OnUndo(object sender, RoutedEventArgs e) => Undo();
    private void OnRedo(object sender, RoutedEventArgs e) => Redo();

    private void OnDone(object sender, RoutedEventArgs e)
    {
        if (IsEditorOpen) CommitEditor();
        if (_textEditorOpen) CommitTextEditor();
        ClearArrowHandles();
        Finish(keep: true);
    }

    private void OnCancel(object sender, RoutedEventArgs e)
    {
        if (IsEditorOpen) CancelEditor();
        if (_textEditorOpen) CancelTextEditor();
        ClearArrowHandles();
        RequestCancel();
    }

    private void Undo()
    {
        CancelEyedropper();
        if (IsEditorOpen) CommitEditor();
        if (_textEditorOpen) CommitTextEditor();
        ClearArrowHandles();
        _watermarkStep = null;
        _shot.History.Undo();
        RefreshControls();
        UpdateHoverPreview(_lastHoverPoint);
        Surface.InvalidateVisual();
    }

    private void Redo()
    {
        CancelEyedropper();
        if (IsEditorOpen) CommitEditor();
        if (_textEditorOpen) CommitTextEditor();
        ClearArrowHandles();
        _watermarkStep = null;
        _shot.History.Redo();
        RefreshControls();
        UpdateHoverPreview(_lastHoverPoint);
        Surface.InvalidateVisual();
    }

    private void OnSaveMenu(object sender, RoutedEventArgs e)
    {
        var menu = SaveButton.ContextMenu!;
        menu.PlacementTarget = SaveButton;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private void OnSaveClean(object sender, RoutedEventArgs e) => RequestSave(withComments: false);
    private void OnSaveWithComments(object sender, RoutedEventArgs e) => RequestSave(withComments: true);

    private void RequestSave(bool withComments)
    {
        CancelEyedropper();
        if (IsEditorOpen) CommitEditor();
        if (_textEditorOpen) CommitTextEditor();
        CloseColorPicker();
        ClearArrowHandles();
        SaveRequested?.Invoke(withComments);
    }

    public void ShowToast(string text)
    {
        _escapeArmed = false;
        UpdateToastPosition();
        ToastText.Text = text;
        Toast.Visibility = Visibility.Visible;
    }

    private void RequestCancel()
    {
        CancelEyedropper();
        CloseColorPicker();
        ClearArrowHandles();
        if (ReferenceEquals(_shot.State, _stateWhenOpened) || _escapeArmed)
        {
            Finish(keep: false);
            return;
        }

        ShowToast(L.DiscardWarning);
        _escapeArmed = true;
    }

    private void Finish(bool keep)
    {
        if (_finished) return;
        _finished = true;
        CancelEyedropper();
        CloseColorPicker();
        ClearArrowHandles();
        if (!keep) _shot.History.Apply(_stateWhenOpened);
        else UiSounds.Play(UiSound.Done);
        Close();
        Finished?.Invoke(keep);
    }

    private void RefreshControls()
    {
        _refreshing = true;
        UndoButton.IsEnabled = _shot.History.CanUndo;
        RedoButton.IsEnabled = _shot.History.CanRedo;

        var blur = _shot.State.Blur;
        if (blur > 0) BlurLevel = blur;
        BlurButton.IsChecked = blur > 0;
        BlurSlider.Value = BlurLevel;
        BlurPanel.Visibility = blur > 0 ? Visibility.Visible : Visibility.Collapsed;
        WmClearButton.Visibility = _shot.State.Watermark != null ? Visibility.Visible : Visibility.Collapsed;
        _refreshing = false;
    }
}
