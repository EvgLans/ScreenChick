using System.Collections.Immutable;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using ScreenChick.Capture;
using ScreenChick.Input;
using ScreenChick.Localization;
using ScreenChick.Model;
using ScreenChick.Native;
using ScreenChick.Rendering;

namespace ScreenChick.UI;

public partial class OverlayWindow : Window
{
    private const int ClickThreshold = 4;
    private const int MinCropSize = 16;
    private const int MinBrush = 8;
    private const int MaxBrush = 160;
    private const int LassoCloseDistance = 10;
    private const int LassoMinPoints = 3;
    internal const int DefaultBlurLevel = 4;

    private enum DragKind { None, Mark, Redact, Crop }

    private readonly Shot _shot;
    private readonly int _shotIndex;
    private readonly PixelBounds _monitor;
    private readonly ShotState _stateWhenOpened;

    private DragKind _drag;
    private PixelPoint _dragStart;
    private List<PixelPoint>? _strokePoints;
    private List<PixelPoint>? _lasso;
    private int _brush;

    private int _editIndex = -1;
    private bool _editIsNew;
    private bool _escapeArmed;
    private bool _finished;
    private bool _refreshing;
    private ShotState? _blurStep;

    /// <summary>The blur slider's position, kept for the next shot even while this one isn't blurred.</summary>
    public int BlurLevel { get; private set; }

    /// <summary>Raised once. True means keep the shot; false means the edits were discarded.</summary>
    public event Action<bool>? Finished;

    /// <summary>The shot should be written to disk as it looks now; true means with comments on it.</summary>
    public event Action<bool>? SaveRequested;

    internal OverlayWindow(
        Shot shot, int shotIndex, PixelBounds monitor, MarkShape shape = MarkShape.Rectangle, int blurLevel = DefaultBlurLevel)
    {
        InitializeComponent();
        _shot = shot;
        _shotIndex = shotIndex;
        _monitor = monitor;
        _stateWhenOpened = shot.State;
        _brush = (int)(22 * shot.UiScale);

        Surface.Shot = shot;
        Surface.ShotIndex = shotIndex;
        Surface.BrushThickness = _brush;
        Shape = shape;
        BlurLevel = shot.State.Blur > 0 ? shot.State.Blur : blurLevel;
        RefreshControls();
    }

    /// <summary>What the mark tool draws. The controller hands it on to the next shot.</summary>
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
        // The first move can cross into a monitor with a different DPI, and WPF then resizes
        // from its suggested rectangle. Placing it again settles on the exact pixel bounds.
        PlaceOnMonitor(hwnd);
        InputInjector.TakeForeground(hwnd);
        Activate();
        Focus();
    }

    private void PlaceOnMonitor(nint hwnd) => NativeMethods.SetWindowPos(
        hwnd, NativeMethods.HWND_TOPMOST, _monitor.X, _monitor.Y, _monitor.Width, _monitor.Height, 0);

    private bool IsEditorOpen => _editIndex >= 0;

    private PixelPoint ToImagePoint(MouseEventArgs e, PixelRect bounds)
    {
        var p = e.GetPosition(Surface);
        return bounds.Clamp(new PixelPoint((int)Math.Round(p.X), (int)Math.Round(p.Y)));
    }

    private void OnSurfaceDown(object sender, MouseButtonEventArgs e)
    {
        if (IsEditorOpen) CommitEditor();
        _escapeArmed = false;
        Toast.Visibility = Visibility.Collapsed;

        if (MarkTool.IsChecked == true && Shape == MarkShape.Lasso)
        {
            OnLassoClick(ToImagePoint(e, _shot.VisibleBounds), e.ClickCount);
            return;
        }

        if (CropTool.IsChecked == true)
        {
            _drag = DragKind.Crop;
            _dragStart = ToImagePoint(e, _shot.FullBounds);
        }
        else if (RedactTool.IsChecked == true)
        {
            _drag = DragKind.Redact;
            _dragStart = ToImagePoint(e, _shot.VisibleBounds);
            _strokePoints = [_dragStart];
            Surface.LiveStroke = new RedactionStroke([.. _strokePoints], _brush);
        }
        else
        {
            _drag = DragKind.Mark;
            _dragStart = ToImagePoint(e, _shot.VisibleBounds);
        }

        Toolbar.Visibility = Visibility.Hidden;
        Surface.CaptureMouse();
        Surface.InvalidateVisual();
    }

    private void OnSurfaceMove(object sender, MouseEventArgs e)
    {
        switch (_drag)
        {
            case DragKind.Mark:
                Surface.DragMark = DraggedMark(ToImagePoint(e, _shot.VisibleBounds));
                break;
            case DragKind.Crop:
                Surface.DragRect = PixelRect.FromCorners(_dragStart, ToImagePoint(e, _shot.FullBounds));
                break;
            case DragKind.Redact:
                _strokePoints!.Add(ToImagePoint(e, _shot.VisibleBounds));
                Surface.LiveStroke = new RedactionStroke([.. _strokePoints], _brush);
                break;
        }

        if (_lasso != null) ShowLasso(ToImagePoint(e, _shot.VisibleBounds));

        Surface.BrushHover = RedactTool.IsChecked == true ? ToImagePoint(e, _shot.FullBounds) : null;
        Surface.InvalidateVisual();
    }

    private void OnSurfaceUp(object sender, MouseButtonEventArgs e)
    {
        if (_drag == DragKind.None) return;

        var kind = _drag;
        _drag = DragKind.None;
        Surface.ReleaseMouseCapture();
        Toolbar.Visibility = Visibility.Visible;
        Surface.DragRect = null;
        Surface.DragMark = null;
        Surface.LiveStroke = null;

        switch (kind)
        {
            case DragKind.Mark:
                FinishMark(ToImagePoint(e, _shot.VisibleBounds));
                break;
            case DragKind.Redact:
                _shot.History.Apply(_shot.State.AddRedaction(new RedactionStroke([.. _strokePoints!], _brush)));
                _strokePoints = null;
                break;
            case DragKind.Crop:
                FinishCrop(ToImagePoint(e, _shot.FullBounds));
                break;
        }

        RefreshControls();
        Surface.InvalidateVisual();
    }

    private void FinishMark(PixelPoint end)
    {
        if (DraggedMark(end) is { } mark)
        {
            _shot.History.Apply(_shot.State.AddMark(mark));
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
        OpenEditor(_shot.State.Marks.Count - 1, isNew: true);
    }

    private void FinishCrop(PixelPoint end)
    {
        var crop = PixelRect.FromCorners(_dragStart, end);
        if (crop.Width < MinCropSize || crop.Height < MinCropSize) return;

        _shot.History.Apply(_shot.State.ApplyCrop(crop));
        MarkTool.IsChecked = true;
    }

    /// <summary>The mark being drawn, or null while the movement is too small to be anything but a click.</summary>
    private Mark? DraggedMark(PixelPoint end)
    {
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) end = ToSquare(_dragStart, end, _shot.VisibleBounds);
        var mark = new Mark(PixelRect.FromCorners(_dragStart, end), "", Shape);
        return IsTooSmall(mark) ? null : mark;
    }

    private static bool IsTooSmall(Mark mark) => mark.Area.Width <= ClickThreshold && mark.Area.Height <= ClickThreshold;

    /// <summary>
    /// The lasso works like the polygonal one in image editors: each click adds a point, and a click on
    /// the first point, a double click or Enter closes the loop.
    /// </summary>
    private void OnLassoClick(PixelPoint point, int clickCount)
    {
        if (_lasso == null)
        {
            // Inside another mark a click starts a lasso, so existing marks open by their badges only.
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

    /// <summary>Until the loop is closed or dropped, keys belong to it, so a stray Enter can't finish the whole shot.</summary>
    private void OnLassoKey(Key key, bool ctrl)
    {
        if (key == Key.Enter) TryCloseLasso();
        else if (key == Key.Escape) EndLasso();
        else if (key is Key.Back or Key.Delete || (ctrl && key == Key.Z)) RemoveLassoPoint();
    }

    /// <summary>Turns the line to the nearest multiple of 45°, cut short rather than bent where the shot ends.</summary>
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

    /// <summary>Moves the corner so the sides are equal, without leaving the visible part of the shot.</summary>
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
        Surface.BrushHover = null;
        Surface.InvalidateVisual();
    }

    private void OnSurfaceWheel(object sender, MouseWheelEventArgs e)
    {
        if (RedactTool.IsChecked != true) return;
        _brush = Math.Clamp(_brush + Math.Sign(e.Delta) * (int)(4 * _shot.UiScale), MinBrush, MaxBrush);
        Surface.BrushThickness = _brush;
        Surface.InvalidateVisual();
    }

    private void OnToolChanged(object sender, RoutedEventArgs e)
    {
        if (!IsInitialized) return;
        if (IsEditorOpen) CommitEditor();
        if (RedactTool.IsChecked != true) Surface.BrushHover = null;
        ShapeTools.Opacity = MarkTool.IsChecked == true ? 1 : 0.45;
        Surface.InvalidateVisual();
    }

    private void OnShapeClick(object sender, RoutedEventArgs e) => MarkTool.IsChecked = true;

    /// <summary>The same key picks the mark tool and then steps through its shapes.</summary>
    private void PickMarkTool()
    {
        if (MarkTool.IsChecked != true) MarkTool.IsChecked = true;
        else Shape = (MarkShape)(((int)Shape + 1) % 3);
    }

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

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Handled) return;

        var ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        var shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);

        // Unlike the other keys, this one means nothing to the comment box, so it works while typing too.
        if (ctrl && e.Key == Key.S && _drag == DragKind.None && _lasso == null)
        {
            if (!e.IsRepeat) RequestSave(withComments: shift);
            e.Handled = true;
            return;
        }

        if (IsEditorOpen) return;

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
        else if (e.Key == Key.Enter) Finish(keep: true);
        else if (e.Key == Key.Escape) RequestCancel();
        else return;

        e.Handled = true;
    }

    private void OnBlurClick(object sender, RoutedEventArgs e) => SetBlur(BlurButton.IsChecked == true);

    private void SetBlur(bool on)
    {
        if (IsEditorOpen) CommitEditor();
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

        // Dragging the slider passes through many levels, and undo should take all of them back at once.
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
        Finish(keep: true);
    }

    private void OnCancel(object sender, RoutedEventArgs e)
    {
        if (IsEditorOpen) CancelEditor();
        RequestCancel();
    }

    private void Undo()
    {
        if (IsEditorOpen) CommitEditor();
        _shot.History.Undo();
        RefreshControls();
        Surface.InvalidateVisual();
    }

    private void Redo()
    {
        if (IsEditorOpen) CommitEditor();
        _shot.History.Redo();
        RefreshControls();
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
        if (IsEditorOpen) CommitEditor();
        SaveRequested?.Invoke(withComments);
    }

    public void ShowToast(string text)
    {
        _escapeArmed = false;
        ToastText.Text = text;
        Toast.Visibility = Visibility.Visible;
    }

    /// <summary>Marked-up work should not vanish on a stray Esc, so it takes a second press.</summary>
    private void RequestCancel()
    {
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
        if (!keep) _shot.History.Apply(_stateWhenOpened);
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
        _refreshing = false;
    }
}
