using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ScreenChick.Localization;
using ScreenChick.Model;
using ScreenChick.Rendering;

namespace ScreenChick.UI;

public partial class CollageWindow : Window
{
    private static readonly StrokeColor[] CanvasSwatches =
    [
        new(0xF3, 0xF4, 0xF8),
        new(0xFF, 0xFF, 0xFF),
        new(0x20, 0x21, 0x24),
        new(0x16, 0x24, 0x47),
        new(0xFF, 0xF6, 0xD6),
        new(0xE8, 0xF5, 0xE9),
        new(0xF4, 0x51, 0x1E),
        new(0xFF, 0xC4, 0x00),
    ];

    private sealed record SourceEntry(int Index, string Letter, BitmapSource CleanImage, BitmapSource Thumb);

    private readonly List<SourceEntry> _sources = [];
    private readonly List<CheckBox> _pickBoxes = [];
    private readonly Dictionary<StrokeColor, Border> _bgSwatches = [];

    private CollageLayout _layout = CollageLayout.Row;
    private int _appliedBrandFooter;

    // Interactive drag / resize
    private bool _draggingItem;
    private bool _resizingItem;
    private Point _dragOrigin;
    private double _origX, _origY, _origW, _origH;

    public BitmapSource? ResultImage { get; private set; }
    public bool ResultHasTransparency { get; private set; }

    public CollageWindow(IReadOnlyList<Shot> shots)
    {
        InitializeComponent();

        for (var i = 0; i < shots.Count; i++)
        {
            var clean = ShotRenderer.RenderClean(shots[i]);
            var thumb = ShotRenderer.RenderThumbnail(shots[i], i, 200, 130);
            _sources.Add(new SourceEntry(i, ShotQueue.LetterOf(i).ToString(), clean, thumb));
        }

        BuildShotPicker();
        BuildBgPalette();
        BgColorPicker.ColorChanged += c => SetSolidColor(c, syncPicker: false);
        BgColorPicker.ApplyRequested += () => BgColorPicker.Visibility = Visibility.Collapsed;
        SetSolidColor(CanvasSwatches[0], syncPicker: true);
    }

    private void BuildShotPicker()
    {
        ShotPickerList.Children.Clear();
        _pickBoxes.Clear();

        foreach (var src in _sources)
        {
            var check = new CheckBox
            {
                IsChecked = true,
                Foreground = Brushes.White,
                FontWeight = FontWeights.SemiBold,
                Content = $"{L.ShotHeading} {src.Letter}",
                Margin = new Thickness(0, 0, 0, 6),
                Focusable = false,
            };
            check.Checked += (_, _) => UpdatePickState();
            check.Unchecked += (_, _) => UpdatePickState();
            _pickBoxes.Add(check);

            var img = new Image
            {
                Source = src.Thumb,
                Width = 176,
                Height = 110,
                Stretch = Stretch.Uniform,
            };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.Fant);

            var card = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x2D, 0x2F, 0x36)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0xC4, 0x00)),
                BorderThickness = new Thickness(1.5),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(8),
                Margin = new Thickness(0, 0, 10, 10),
                Cursor = Cursors.Hand,
                Child = new StackPanel
                {
                    Children =
                    {
                        check,
                        new Border
                        {
                            Background = new SolidColorBrush(Color.FromRgb(0x18, 0x19, 0x1D)),
                            CornerRadius = new CornerRadius(6),
                            Padding = new Thickness(4),
                            Child = img,
                        },
                    },
                },
            };

            check.Checked += (_, _) => card.BorderBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0xC4, 0x00));
            check.Unchecked += (_, _) => card.BorderBrush = new SolidColorBrush(Color.FromRgb(0x42, 0x45, 0x50));
            card.MouseLeftButtonDown += (_, e) =>
            {
                if (e.OriginalSource is not CheckBox)
                {
                    check.IsChecked = !(check.IsChecked == true);
                    e.Handled = true;
                }
            };

            ShotPickerList.Children.Add(card);
        }

        UpdatePickState();
    }

    private void UpdatePickState()
    {
        var count = _pickBoxes.Count(b => b.IsChecked == true);
        PickCountText.Text = L.Shots(count);
        OpenCanvasButton.IsEnabled = count >= 2;
    }

    private void BuildBgPalette()
    {
        BgColorPalette.Children.Clear();
        _bgSwatches.Clear();

        foreach (var color in CanvasSwatches)
        {
            var picked = color;
            var dot = new Border
            {
                Width = 20,
                Height = 20,
                Margin = new Thickness(1.5, 0, 1.5, 0),
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(DrawingRenderer.ToMediaColor(color)),
                BorderThickness = new Thickness(1.2),
                Cursor = Cursors.Hand,
            };
            dot.MouseLeftButtonDown += (_, e) =>
            {
                SetSolidColor(picked, syncPicker: true);
                e.Handled = true;
            };
            _bgSwatches[color] = dot;
            BgColorPalette.Children.Add(dot);
        }
    }

    private void SetSolidColor(StrokeColor color, bool syncPicker)
    {
        CanvasSurface.SolidColor = color;
        var selected = new SolidColorBrush(Color.FromRgb(0xFF, 0xC4, 0x00));
        var idle = new SolidColorBrush(Color.FromArgb(0x88, 0xFF, 0xFF, 0xFF));
        foreach (var (c, border) in _bgSwatches)
        {
            border.BorderBrush = c == color ? selected : idle;
            border.BorderThickness = new Thickness(c == color ? 2.4 : 1.2);
        }
        BgCustomColorDot.Background = new SolidColorBrush(DrawingRenderer.ToMediaColor(color));
        BgCustomColorDot.BorderBrush = CanvasSwatches.Contains(color) ? idle : selected;
        if (syncPicker && BgColorPicker.Visibility == Visibility.Visible) BgColorPicker.SetColor(color);
        CanvasSurface.InvalidateVisual();
    }

    private void OnToggleBgColorPicker(object sender, RoutedEventArgs e)
    {
        if (BgColorPicker.Visibility == Visibility.Visible)
        {
            BgColorPicker.Visibility = Visibility.Collapsed;
            return;
        }
        BgColorPicker.SetColor(CanvasSurface.SolidColor);
        BgColorPicker.Visibility = Visibility.Visible;
    }

    internal void OpenCanvasWithSelected()
    {
        CanvasSurface.Items.Clear();
        for (var i = 0; i < _sources.Count; i++)
        {
            if (_pickBoxes[i].IsChecked == true)
                CanvasSurface.Items.Add(new CollageItem(_sources[i].CleanImage, _sources[i].Letter));
        }

        if (CanvasSurface.Items.Count < 2) return;

        CanvasSurface.SelectedIndex = -1;
        ApplyCurrentLayout();
        PickerStage.Visibility = Visibility.Collapsed;
        CanvasStage.Visibility = Visibility.Visible;
        UiSounds.Play(UiSound.Snap);
    }

    private void OnProceedToCanvas(object sender, RoutedEventArgs e) => OpenCanvasWithSelected();

    private void OnBackToPicker(object sender, RoutedEventArgs e)
    {
        CanvasStage.Visibility = Visibility.Collapsed;
        PickerStage.Visibility = Visibility.Visible;
    }

    private void ApplyCurrentLayout()
    {
        var gap = (int)Math.Round(GapSlider.Value);
        var (w, h) = CollageLayoutEngine.Apply(CanvasSurface.Items, _layout, gap);
        _appliedBrandFooter = 0;
        CanvasSurface.CanvasWidth = w;
        CanvasSurface.CanvasHeight = h;
        SyncBrandFooter();
        CanvasSurface.InvalidateMeasure();
        CanvasSurface.InvalidateVisual();
        UpdateCanvasSizeLabel();
    }

    private void SyncBrandFooter()
    {
        var baseHeight = Math.Max(120, CanvasSurface.CanvasHeight - _appliedBrandFooter);
        var desired = CanvasSurface.BackgroundKind == CollageBackground.Brand
            ? CollageRenderer.BrandFooterHeight(CanvasSurface.CanvasWidth, baseHeight)
            : 0;
        if (desired == _appliedBrandFooter) return;
        CanvasSurface.CanvasHeight = baseHeight + desired;
        _appliedBrandFooter = desired;
        CanvasSurface.InvalidateMeasure();
        UpdateCanvasSizeLabel();
    }

    private void UpdateCanvasSizeLabel() =>
        CanvasSizeText.Text = $"{CanvasSurface.CanvasWidth} × {CanvasSurface.CanvasHeight} px";

    private void OnLayoutChanged(object sender, RoutedEventArgs e)
    {
        if (!IsInitialized) return;
        _layout = LayoutColumn.IsChecked == true ? CollageLayout.Column
            : LayoutGrid.IsChecked == true ? CollageLayout.Grid
            : LayoutHeroLeft.IsChecked == true ? CollageLayout.HeroLeft
            : LayoutHeroTop.IsChecked == true ? CollageLayout.HeroTop
            : LayoutCascade.IsChecked == true ? CollageLayout.Cascade
            : CollageLayout.Row;

        if (CanvasSurface.Items.Count > 0)
        {
            ApplyCurrentLayout();
            UiSounds.Play(UiSound.Snap);
        }
    }

    private void OnBackgroundChanged(object sender, RoutedEventArgs e)
    {
        if (!IsInitialized) return;
        CanvasSurface.BackgroundKind = BgTransparent.IsChecked == true ? CollageBackground.Transparent
            : BgBrand.IsChecked == true ? CollageBackground.Brand
            : BgHoliday.IsChecked == true ? CollageBackground.Holiday
            : CollageBackground.Solid;

        SolidColorPanel.Visibility = CanvasSurface.BackgroundKind == CollageBackground.Solid
            ? Visibility.Visible
            : Visibility.Collapsed;
        if (CanvasSurface.BackgroundKind != CollageBackground.Solid)
            BgColorPicker.Visibility = Visibility.Collapsed;
        SyncBrandFooter();
        CanvasSurface.InvalidateVisual();
    }

    private void OnGapChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!IsInitialized || CanvasSurface.Items.Count == 0) return;
        ApplyCurrentLayout();
    }

    private void OnStyleChanged(object sender, RoutedEventArgs e)
    {
        if (!IsInitialized) return;
        CanvasSurface.CornerRadius = (int)Math.Round(RadiusSlider.Value);
        CanvasSurface.Shadow = ShadowToggle.IsChecked == true;
        CanvasSurface.InvalidateVisual();
    }

    private void OnFitCanvas(object sender, RoutedEventArgs e)
    {
        var pad = (int)Math.Round(GapSlider.Value);
        var (w, h) = CollageLayoutEngine.FitToContent(CanvasSurface.Items, pad);
        _appliedBrandFooter = 0;
        CanvasSurface.CanvasWidth = w;
        CanvasSurface.CanvasHeight = h;
        SyncBrandFooter();
        CanvasSurface.InvalidateMeasure();
        CanvasSurface.InvalidateVisual();
        UpdateCanvasSizeLabel();
        UiSounds.Play(UiSound.Snap);
    }

    // ---- Interactive canvas dragging & resizing ----

    private void OnCanvasDown(object sender, MouseButtonEventArgs e)
    {
        if (BgColorPicker.Visibility == Visibility.Visible)
            BgColorPicker.Visibility = Visibility.Collapsed;
        var pos = e.GetPosition(CanvasSurface);

        if (CanvasSurface.IsOnResizeHandle(pos))
        {
            var item = CanvasSurface.Items[CanvasSurface.SelectedIndex];
            _resizingItem = true;
            _dragOrigin = pos;
            _origW = item.Width;
            _origH = item.Height;
            CanvasSurface.CaptureMouse();
            e.Handled = true;
            return;
        }

        var hit = CanvasSurface.HitTestItem(pos);
        if (hit >= 0)
        {
            // Bring clicked shot to front so overlapping layouts feel natural.
            var item = CanvasSurface.Items[hit];
            if (hit < CanvasSurface.Items.Count - 1)
            {
                CanvasSurface.Items.RemoveAt(hit);
                CanvasSurface.Items.Add(item);
                hit = CanvasSurface.Items.Count - 1;
            }
            CanvasSurface.SelectedIndex = hit;
            _draggingItem = true;
            _dragOrigin = pos;
            _origX = item.X;
            _origY = item.Y;
            CanvasSurface.CaptureMouse();
        }
        else
        {
            CanvasSurface.SelectedIndex = -1;
        }

        CanvasSurface.InvalidateVisual();
    }

    private void OnCanvasMove(object sender, MouseEventArgs e)
    {
        var pos = e.GetPosition(CanvasSurface);

        if (_resizingItem && CanvasSurface.SelectedIndex >= 0)
        {
            var item = CanvasSurface.Items[CanvasSurface.SelectedIndex];
            var newW = Math.Max(80, _origW + (pos.X - _dragOrigin.X));
            item.Width = Math.Round(newW);
            item.Height = Math.Round(newW / item.Aspect);
            CanvasSurface.InvalidateVisual();
            return;
        }

        if (_draggingItem && CanvasSurface.SelectedIndex >= 0)
        {
            var item = CanvasSurface.Items[CanvasSurface.SelectedIndex];
            var rawX = _origX + (pos.X - _dragOrigin.X);
            var rawY = _origY + (pos.Y - _dragOrigin.Y);
            SnapItemPosition(item, CanvasSurface.SelectedIndex, rawX, rawY);
            CanvasSurface.InvalidateVisual();
            return;
        }

        CanvasSurface.Cursor = CanvasSurface.IsOnResizeHandle(pos) ? Cursors.SizeNWSE
            : CanvasSurface.HitTestItem(pos) >= 0 ? Cursors.SizeAll
            : Cursors.Arrow;
    }

    private void OnCanvasUp(object sender, MouseButtonEventArgs e)
    {
        if (!_draggingItem && !_resizingItem) return;
        _draggingItem = false;
        _resizingItem = false;
        CanvasSurface.VerticalGuide = null;
        CanvasSurface.HorizontalGuide = null;
        CanvasSurface.ReleaseMouseCapture();
        CanvasSurface.InvalidateVisual();
    }

    private void OnCanvasWheel(object sender, MouseWheelEventArgs e)
    {
        var pos = e.GetPosition(CanvasSurface);
        var idx = CanvasSurface.SelectedIndex >= 0 ? CanvasSurface.SelectedIndex : CanvasSurface.HitTestItem(pos);
        if (idx < 0) return;

        CanvasSurface.SelectedIndex = idx;
        var item = CanvasSurface.Items[idx];
        var factor = e.Delta > 0 ? 1.07 : 1.0 / 1.07;
        var newW = Math.Clamp(item.Width * factor, 80, CanvasSurface.CanvasWidth * 1.4);
        var newH = newW / item.Aspect;
        var cx = item.X + item.Width / 2.0;
        var cy = item.Y + item.Height / 2.0;
        item.Width = Math.Round(newW);
        item.Height = Math.Round(newH);
        item.X = Math.Round(cx - item.Width / 2.0);
        item.Y = Math.Round(cy - item.Height / 2.0);
        CanvasSurface.InvalidateVisual();
        e.Handled = true;
    }

    private void SnapItemPosition(CollageItem item, int idx, double x, double y)
    {
        const double snapDist = 10.0;
        double? vGuide = null, hGuide = null;
        var snappedX = x;
        var snappedY = y;

        for (var i = 0; i < CanvasSurface.Items.Count; i++)
        {
            if (i == idx) continue;
            var o = CanvasSurface.Items[i];

            // Snap left/right/center vertically
            (double Target, double Apply)[] xs =
            [
                (o.X, o.X),
                (o.X + o.Width, o.X + o.Width - item.Width),
                (o.X + o.Width / 2, o.X + o.Width / 2 - item.Width / 2),
            ];
            foreach (var (guide, val) in xs)
            {
                if (Math.Abs(x - val) <= snapDist) { snappedX = val; vGuide = guide; break; }
            }

            // Snap top/bottom/middle horizontally
            (double Target, double Apply)[] ys =
            [
                (o.Y, o.Y),
                (o.Y + o.Height, o.Y + o.Height - item.Height),
                (o.Y + o.Height / 2, o.Y + o.Height / 2 - item.Height / 2),
            ];
            foreach (var (guide, val) in ys)
            {
                if (Math.Abs(y - val) <= snapDist) { snappedY = val; hGuide = guide; break; }
            }
        }

        item.X = Math.Round(snappedX);
        item.Y = Math.Round(snappedY);
        CanvasSurface.VerticalGuide = vGuide;
        CanvasSurface.HorizontalGuide = hGuide;
    }

    internal BitmapSource RenderResult() => CollageRenderer.Render(
        CanvasSurface.CanvasWidth,
        CanvasSurface.CanvasHeight,
        CanvasSurface.Items,
        CanvasSurface.BackgroundKind,
        CanvasSurface.SolidColor,
        CanvasSurface.CornerRadius,
        CanvasSurface.Shadow);

    private void OnFinishCollage(object sender, RoutedEventArgs e)
    {
        ResultImage = RenderResult();
        ResultHasTransparency = CanvasSurface.BackgroundKind == CollageBackground.Transparent;
        UiSounds.Play(UiSound.Done);
        DialogResult = true;
        Close();
    }

    private void OnCancel(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.FocusedElement is TextBox) return;
        if (e.Key == Key.Escape)
        {
            OnCancel(this, new RoutedEventArgs());
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && CanvasStage.Visibility == Visibility.Visible)
        {
            OnFinishCollage(this, new RoutedEventArgs());
            e.Handled = true;
        }
    }
}
