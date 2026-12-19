using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ScreenChick.Model;
using ScreenChick.Rendering;

namespace ScreenChick.UI;

public partial class ColorPickerControl : UserControl
{
    private StrokeColor _color = DrawingPalette.Orange;
    private double _hue;
    private double _sat = 1;
    private double _val = 1;
    private bool _syncing;
    private bool _draggingSv;
    private bool _draggingHue;

    public StrokeColor SelectedColor => _color;

    public bool ShowEyedropper
    {
        get => EyedropperButton.Visibility == Visibility.Visible;
        set => EyedropperButton.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
    }

    public event Action<StrokeColor>? ColorChanged;
    public event Action? ApplyRequested;
    public event Action? EyedropperRequested;

    public ColorPickerControl()
    {
        InitializeComponent();
        SetColor(_color);
    }

    public void SetColor(StrokeColor color)
    {
        _color = color;
        SyncFields(color, updateHex: true, updateRgbBoxes: true, updateHsvFromRgb: true);
        RefreshRecentColors();
    }

    public void RefreshRecentColors()
    {
        RecentSwatches.Children.Clear();
        var list = RecentColors.All;
        RecentSection.Visibility = list.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        foreach (var c in list)
        {
            var picked = c;
            var dot = new Border
            {
                Width = 22,
                Height = 22,
                Margin = new Thickness(0, 0, 5, 2),
                CornerRadius = new CornerRadius(11),
                Background = new SolidColorBrush(DrawingRenderer.ToMediaColor(c)),
                BorderBrush = new SolidColorBrush(c == _color ? Color.FromRgb(0xFF, 0xC4, 0x00) : Color.FromArgb(0x88, 0xFF, 0xFF, 0xFF)),
                BorderThickness = new Thickness(c == _color ? 2.2 : 1.2),
                Cursor = Cursors.Hand,
                ToolTip = c.ToHex(),
            };
            dot.MouseLeftButtonDown += (_, e) =>
            {
                ApplyInternal(picked, updateHex: true, updateRgbBoxes: true, updateHsvFromRgb: true);
                e.Handled = true;
            };
            RecentSwatches.Children.Add(dot);
        }
    }

    public void SetFromSv(double s, double v)
    {
        _sat = Math.Clamp(s, 0, 1);
        _val = Math.Clamp(v, 0, 1);
        ApplyInternal(StrokeColor.FromHsv(_hue, _sat, _val), updateHex: true, updateRgbBoxes: true, updateHsvFromRgb: false);
    }

    public void SetFromHue(double hueDegrees)
    {
        _hue = Math.Clamp(hueDegrees, 0, 359.9);
        ApplyInternal(StrokeColor.FromHsv(_hue, _sat, _val), updateHex: true, updateRgbBoxes: true, updateHsvFromRgb: false);
    }

    private void SyncFields(StrokeColor color, bool updateHex, bool updateRgbBoxes, bool updateHsvFromRgb)
    {
        _syncing = true;
        if (updateHsvFromRgb)
        {
            var (h, s, v) = color.ToHsv();
            if (s > 0.001) _hue = h;
            _sat = s;
            _val = v;
        }

        var pureHue = StrokeColor.FromHsv(_hue, 1.0, 1.0);
        SvHueLayer.Background = new SolidColorBrush(DrawingRenderer.ToMediaColor(pureHue));
        Canvas.SetLeft(SvThumb, _sat * SvSquare.Width - SvThumb.Width / 2.0);
        Canvas.SetTop(SvThumb, (1.0 - _val) * SvSquare.Height - SvThumb.Height / 2.0);
        Canvas.SetLeft(HueThumb, Math.Clamp(_hue / 360.0, 0, 1) * HueBar.Width - HueThumb.Width / 2.0);

        PickerPreview.Background = new SolidColorBrush(DrawingRenderer.ToMediaColor(color));
        RedSlider.Value = color.R;
        GreenSlider.Value = color.G;
        BlueSlider.Value = color.B;
        if (updateHex) HexBox.Text = color.ToHex();
        if (updateRgbBoxes)
        {
            RedBox.Text = color.R.ToString();
            GreenBox.Text = color.G.ToString();
            BlueBox.Text = color.B.ToString();
        }
        _syncing = false;
    }

    private void ApplyInternal(StrokeColor color, bool updateHex, bool updateRgbBoxes, bool updateHsvFromRgb)
    {
        _color = color;
        SyncFields(color, updateHex, updateRgbBoxes, updateHsvFromRgb);
        ColorChanged?.Invoke(color);
    }

    private void OnSvDown(object sender, MouseButtonEventArgs e)
    {
        _draggingSv = true;
        SvSquare.CaptureMouse();
        var pos = e.GetPosition(SvSquare);
        SetFromSv(pos.X / Math.Max(1, SvSquare.Width), 1.0 - pos.Y / Math.Max(1, SvSquare.Height));
        e.Handled = true;
    }

    private void OnSvMove(object sender, MouseEventArgs e)
    {
        if (!_draggingSv) return;
        var pos = e.GetPosition(SvSquare);
        SetFromSv(pos.X / Math.Max(1, SvSquare.Width), 1.0 - pos.Y / Math.Max(1, SvSquare.Height));
    }

    private void OnSvUp(object sender, MouseButtonEventArgs e)
    {
        if (!_draggingSv) return;
        _draggingSv = false;
        SvSquare.ReleaseMouseCapture();
        var pos = e.GetPosition(SvSquare);
        SetFromSv(pos.X / Math.Max(1, SvSquare.Width), 1.0 - pos.Y / Math.Max(1, SvSquare.Height));
        e.Handled = true;
    }

    private void OnHueDown(object sender, MouseButtonEventArgs e)
    {
        _draggingHue = true;
        HueBar.CaptureMouse();
        var pos = e.GetPosition(HueBar);
        SetFromHue(Math.Clamp(pos.X / Math.Max(1, HueBar.Width), 0, 1) * 359.9);
        e.Handled = true;
    }

    private void OnHueMove(object sender, MouseEventArgs e)
    {
        if (!_draggingHue) return;
        var pos = e.GetPosition(HueBar);
        SetFromHue(Math.Clamp(pos.X / Math.Max(1, HueBar.Width), 0, 1) * 359.9);
    }

    private void OnHueUp(object sender, MouseButtonEventArgs e)
    {
        if (!_draggingHue) return;
        _draggingHue = false;
        HueBar.ReleaseMouseCapture();
        var pos = e.GetPosition(HueBar);
        SetFromHue(Math.Clamp(pos.X / Math.Max(1, HueBar.Width), 0, 1) * 359.9);
        e.Handled = true;
    }

    private void OnHexChanged(object sender, TextChangedEventArgs e)
    {
        if (_syncing) return;
        if (StrokeColor.TryParseHex(HexBox.Text, out var parsed))
            ApplyInternal(parsed, updateHex: false, updateRgbBoxes: true, updateHsvFromRgb: true);
    }

    private void OnRgbSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_syncing || !IsInitialized) return;
        var c = new StrokeColor(
            (byte)Math.Round(RedSlider.Value),
            (byte)Math.Round(GreenSlider.Value),
            (byte)Math.Round(BlueSlider.Value));
        ApplyInternal(c, updateHex: true, updateRgbBoxes: true, updateHsvFromRgb: true);
    }

    private void OnRgbBoxChanged(object sender, TextChangedEventArgs e)
    {
        if (_syncing) return;
        if (!byte.TryParse(RedBox.Text, out var r)
            || !byte.TryParse(GreenBox.Text, out var g)
            || !byte.TryParse(BlueBox.Text, out var b))
            return;
        ApplyInternal(new StrokeColor(r, g, b), updateHex: true, updateRgbBoxes: false, updateHsvFromRgb: true);
    }

    private void OnInputKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Escape)
        {
            if (e.Key == Key.Enter) RecentColors.Record(_color);
            ApplyRequested?.Invoke();
            e.Handled = true;
        }
    }

    private void OnApplyClick(object sender, RoutedEventArgs e)
    {
        RecentColors.Record(_color);
        RefreshRecentColors();
        ApplyRequested?.Invoke();
    }

    private void OnEyedropperClick(object sender, RoutedEventArgs e) => EyedropperRequested?.Invoke();
}
