using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ScreenChick.Localization;
using ScreenChick.Model;
using ScreenChick.Paste;
using ScreenChick.Rendering;
using ScreenChick.UI;
using static ScreenChick.Tests.Demo.Stage;

namespace ScreenChick.Tests.Demo;

/// <summary>
/// The demo from the READMEs and the video: every feature once, then both places the shots get sent to.
/// The overlay, strip, settings and everything pasted are the app's own; the page, chat and terminal are drawn here.
/// A frame's file name says how many ticks it lasts and whether it is part of a fade.
/// </summary>
internal sealed class Movie(bool english, string folder)
{
    public const int TickMilliseconds = 40;

    private readonly ParkPage _park = new(english);
    private readonly Scenes _scenes = new(english);
    private readonly ShotQueue _queue = new();
    private readonly List<Task> _saving = [];

    private BitmapSource _page = null!;
    private OverlayWindow _overlay = null!;
    private int _frames;

    // What is on the stage now.
    private BitmapSource _scene = null!;
    private BitmapSource? _shown;
    private BitmapSource? _strip;
    private Point _pointer = new(300, 560);
    private bool _cross;
    private bool _pointerVisible = true;
    private Rect? _caret;
    private string? _key;
    private string? _caption;
    private bool _captionOnTop;

    public int Ticks { get; private set; }

    private string T(string russian, string other) => english ? other : russian;

    public void Shoot()
    {
        Directory.CreateDirectory(folder);
        foreach (var old in Directory.GetFiles(folder, "*.png")) File.Delete(old);

        var intro = new Intro(english);
        foreach (var (image, ticks) in intro.Play()) Emit(image, ticks);

        _page = _park.Draw();
        FirstShot();
        SecondShot();
        BitmapSource[] finals = [.. _queue.Shots.Select((shot, i) => ShotRenderer.RenderFinal(shot, i))];
        var states = _queue.Shots.Select(s => s.State).ToList();
        Chat(finals, MessageFormatter.Format(states));
        Terminal("[Image #1] [Image #2] " + TerminalMessage.FormatComments(states));
        ShowSettings();
        Outro(intro);

        Task.WaitAll([.. _saving]);
    }

    // ----- acts

    private void FirstShot()
    {
        _scene = _page;
        Say(null, T("Любой экран, окно или страница", "Any screen, window or page"));
        Fade(8, 24);
        Say("Print Screen", T("снимок одной клавишей", "one key takes the shot"));
        Show(18);

        Open(new Shot(AsCaptured(_page), Scale), 0);
        Say(null, T("Прямоугольник: обвести и написать заметку", "Rectangle: circle it and type a note"));
        Fade(5, 8);
        DragMark(ParkPage.AroundButton, MarkShape.Rectangle);
        Type(_park.Note(0));

        Press("1", T("овал (с Shift круг)", "oval (a circle with Shift)"), "PickMarkTool");
        DragMark(ParkPage.Ducks, MarkShape.Ellipse);
        Type(_park.Note(1));

        Press("1", T("лассо: любая форма, точка за точкой", "lasso: any shape, point by point"), "PickMarkTool");
        Lasso(ParkPage.AroundPond);
        Type(_park.Note(2));

        Press("1", T("а просто клик ставит метку-точку", "and a plain click drops a pin"), "PickMarkTool");
        Pin(_park.Typo);
        Type(_park.Note(3));

        Say("2", T("замазать личное: исходных пикселей не останется", "redact: no original pixels are left"));
        _overlay.RedactTool.IsChecked = true;
        Refresh();
        Fade(3, 6);
        Redact();

        Say("4", T("размыть всё, кроме меток", "blur everything except the marks"));
        Invoke("SetBlur", true);
        Refresh();
        Fade(8, 20);
        BlurStrength();

        Say("Ctrl+Z", T("отмена без ограничений", "unlimited undo"));
        Invoke("Undo");
        Refresh();
        Fade(5, 14);
        Say("Ctrl+Y", T("и возврат", "and redo"));
        Invoke("Redo");
        Refresh();
        Fade(5, 16);

        SaveToDisk();

        Say("Enter", T("готово, снимок ждёт в ленте", "done, the shot waits in the strip"));
        Show(10);
        Keep();
    }

    private void SecondShot()
    {
        Say("Print Screen", T("ещё один снимок (до 26 за раз)", "one more shot (up to 26 at a time)"));
        Show(16);
        Open(new Shot(AsCaptured(_page), Scale), 1);
        Say("3", T("обрезать лишнее", "crop the rest away"));
        _overlay.CropTool.IsChecked = true;
        Refresh();
        Fade(4, 8);

        var crop = ParkPage.Pixels(Rect.Inflate(ParkPage.Today, 12, 12));
        Move(new Point(crop.X / Scale, crop.Y / Scale), 10);
        _overlay.Toolbar.Visibility = Visibility.Hidden;
        const int steps = 14;
        for (var i = 1; i <= steps; i++)
        {
            var t = Smooth((double)i / steps);
            _overlay.Surface.DragRect = new PixelRect(crop.X, crop.Y, (int)(crop.Width * t), (int)(crop.Height * t));
            _pointer = new Point((crop.X + crop.Width * t) / Scale, (crop.Y + crop.Height * t) / Scale);
            Refresh();
            Show(1);
        }
        _overlay.Surface.DragRect = null;
        _overlay.Toolbar.Visibility = Visibility.Visible;
        Current.History.Apply(Current.State.ApplyCrop(crop));
        _overlay.MarkTool.IsChecked = true;
        Say(null, T("и отметить, что нужно", "and mark what matters"));
        Refresh();
        Fade(5, 8);

        DragMark(ParkPage.SecondItem, MarkShape.Rectangle);
        Type(_park.Note(4));
        Say("Enter", T("в ленте два снимка и пять заметок", "two shots and five notes in the strip"));
        Show(10);
        Keep();
        Show(16);
    }

    private void Chat(IReadOnlyList<BitmapSource> finals, string message)
    {
        BitmapSource Draw(double first, double second, double text, double sent = 0, double reply = 0, int length = int.MaxValue) =>
            _scenes.Chat(finals, message, [first, second], text, sent, reply, length);

        _captionOnTop = true;
        _scene = Draw(0, 0, 0);
        Say(null, T("Чат: поставить курсор в поле", "A chat: put the cursor in the field"));
        Fade(10, 10);
        Move(Scenes.ChatField, 14);
        Say("Ctrl+V", T("и снимки с заметками уже в чате", "and the shots with notes are in the chat"));
        Show(16);

        const int steps = 9;
        for (var i = 1; i <= steps; i++) { _scene = Draw(Smooth((double)i / steps), 0, 0); Show(1); }
        Show(6);
        for (var i = 1; i <= steps; i++) { _scene = Draw(1, Smooth((double)i / steps), 0); Show(1); }
        Show(6);
        for (var i = 1; i <= steps; i++) { _scene = Draw(1, 1, Smooth((double)i / steps)); Show(1); }
        Show(50);

        Move(Scenes.Send, 12);
        Show(8);
        var full = Draw(1, 1, 1);
        Say("✓", T("отправлено: оба снимка и все заметки", "sent: both shots and every note"));
        for (var i = 1; i <= 10; i++)
        {
            var t = Smooth(i / 10.0);
            _scene = Draw(1 - t, 1 - t, 1 - t, t);
            _pointer = Between(Scenes.Send, new Point(Scenes.Send.X - 120, Scenes.Send.Y - 40), t);
            Show(1);
        }
        Show(36);
        for (var length = 2; length <= _scenes.Reply.Length; length += 3) { _scene = Draw(0, 0, 0, 1, 1, length); Show(1); }
        _scene = Draw(0, 0, 0, 1, 1);
        Show(60);
        _captionOnTop = false;
    }

    private void Terminal(string line)
    {
        _scene = _scenes.Terminal(line, 0, false, 0);
        Say(null, T("Консоль: Claude Code и другие программы", "A console: Claude Code and other programs"));
        _pointer = Scenes.Prompt;
        Fade(10, 24);
        Say("Ctrl+V", T("или правая кнопка мыши: то же самое в консоли", "or a right click does the same in a console"));
        Show(18);
        for (var i = 1; i <= 6; i++) { _scene = _scenes.Terminal(line, Smooth(i / 6.0), false, 0); Show(1); }
        Show(56);

        Say("Enter", T("отправлено: оба снимка и все заметки", "sent: both shots and every note"));
        _scene = _scenes.Terminal(line, 1, true, 0);
        _pointer = new Point(900, 560);
        Fade(6, 24);
        for (var row = 1; row <= _scenes.TerminalReply.Length; row++)
        {
            for (var length = 3; length < _scenes.TerminalReply[row - 1].Length; length += 5)
            {
                _scene = _scenes.Terminal(line, 1, true, row, length);
                Show(1);
            }
            _scene = _scenes.Terminal(line, 1, true, row);
            Show(5);
        }
        Show(64);
    }

    private void ShowSettings()
    {
        var settings = new Settings.AppSettings { SaveFolder = @"D:\" + T("Снимки", "Shots"), CheckUpdatesOnStart = true };
        var files = new TempShots(@"C:\Users\anna\AppData\Local\ScreenChick\console");
        using var updater = new Updating.Updater(FakeGitHub.Unreachable(), files.Folder);
        var window = new SettingsWindow(settings, new Input.KeyRouter(() => Input.PasteDecision.Pass), files, updater);
        _strip = null;
        _pointerVisible = false;
        var picture = DrawContent(window);
        _scene = _scenes.Settings(picture, 0);
        Say(null, T("Настройки: язык, клавиша, папка для снимков", "Settings: language, key, folder for shots"));
        Fade(8, 34);
        Say(null, T("обновления по кнопке и запуск от администратора", "updates at a button press, running as administrator"));
        const int steps = 26;
        for (var i = 1; i <= steps; i++) { _scene = _scenes.Settings(picture, Smooth((double)i / steps)); Show(1); }
        Show(46);
    }

    private void Outro(Intro intro)
    {
        Say(null, null);
        var logo = intro.Settled();
        _scene = _scenes.Outro(logo, 0);
        Fade(10, 4);
        for (var i = 1; i <= 8; i++) { _scene = _scenes.Outro(logo, Smooth(i / 8.0)); Show(1); }
        Show(88);
    }

    // ----- what the hand does

    private Shot Current => _overlay.Surface.Shot!;

    private void Open(Shot shot, int index)
    {
        _overlay = new OverlayWindow(shot, index, new Capture.PixelBounds(0, 0, 1920, 1080));
        _strip = null;
        _cross = true;
        Refresh();
    }

    private void Keep()
    {
        _queue.Add(Current);
        var strip = new StripWindow();
        strip.Refresh(_queue);
        strip.SetStatus(L.Shots(_queue.Count) + " · " + L.Comments(_queue.Shots.Sum(s => s.State.CommentCount)), true);
        _strip = DrawContent(strip);
        _scene = _page;
        _cross = false;
        Fade(8, 24);
    }

    private void Press(string key, string caption, string method)
    {
        Say(key, caption);
        Invoke(method);
        Refresh();
        Fade(3, 10);
    }

    private void DragMark(Rect area, MarkShape shape)
    {
        Move(area.TopLeft, 12);
        _overlay.Toolbar.Visibility = Visibility.Hidden;
        const int steps = 14;
        for (var i = 1; i <= steps; i++)
        {
            var corner = Between(area.TopLeft, area.BottomRight, Smooth((double)i / steps));
            _overlay.Surface.DragMark = new Mark(ParkPage.Pixels(new Rect(area.TopLeft, corner)), "", shape);
            _pointer = corner;
            Refresh();
            Show(1);
        }
        _overlay.Surface.DragMark = null;
        _overlay.Toolbar.Visibility = Visibility.Visible;
        Current.History.Apply(Current.State.AddMark(new Mark(ParkPage.Pixels(area), "", shape)));
        Invoke("OpenEditor", Current.State.Marks.Count - 1, true);
        Refresh();
    }

    private void Lasso(IReadOnlyList<Point> points)
    {
        Move(points[0], 12);
        Invoke("OnLassoClick", ParkPage.Pixel(points[0]), 1);
        foreach (var point in points.Skip(1).Append(points[0]))
        {
            var from = _pointer;
            const int steps = 5;
            for (var i = 1; i <= steps; i++)
            {
                _pointer = Between(from, point, Smooth((double)i / steps));
                Invoke("ShowLasso", ParkPage.Pixel(_pointer));
                Refresh();
                Show(1);
            }
            if (point == points[0]) Show(10);
            Invoke("OnLassoClick", ParkPage.Pixel(point), 1);
            Refresh();
            Show(2);
        }
    }

    private void Pin(Point point)
    {
        Move(point, 12);
        var at = ParkPage.Pixel(point);
        Current.History.Apply(Current.State.AddMark(new PixelRect(at.X, at.Y, 0, 0)));
        Invoke("OpenEditor", Current.State.Marks.Count - 1, true);
        Refresh();
    }

    private void Type(string comment)
    {
        Show(3);
        for (var length = 1; length <= comment.Length; length++)
        {
            _overlay.CommentBox.Text = comment[..length];
            _overlay.CommentBox.CaretIndex = length;
            Refresh();
            var position = _overlay.CommentBox.GetRectFromCharacterIndex(length);
            var caret = _overlay.CommentBox.TransformToAncestor(_overlay.Root).TransformBounds(position);
            _caret = new Rect(caret.X, caret.Y, 1.5, caret.Height);
            Show(length == comment.Length ? 12 : 1);
        }
        _caret = null;
        Invoke("CommitEditor");
        Refresh();
        Fade(3, 8);
    }

    private void Redact()
    {
        var stroke = ParkPage.HideAddress;
        Move(ParkPage.Address.TopLeft, 12);
        _overlay.Toolbar.Visibility = Visibility.Hidden;
        const int steps = 14;
        for (var i = 1; i <= steps; i++)
        {
            _pointer = Between(ParkPage.Address.TopLeft, ParkPage.Address.TopRight, Smooth((double)i / steps));
            _overlay.Surface.LiveStroke = new RedactionStroke([stroke.Points[0], ParkPage.Pixel(_pointer)], stroke.Thickness);
            Refresh();
            Show(1);
        }
        _overlay.Surface.LiveStroke = null;
        _overlay.Toolbar.Visibility = Visibility.Visible;
        Current.History.Apply(Current.State.AddRedaction(stroke));
        _overlay.MarkTool.IsChecked = true;
        Invoke("RefreshControls");
        Refresh();
        Fade(3, 14);
    }

    private void BlurStrength()
    {
        Say(null, T("силу размытия меняет ползунок или колесо мыши", "the slider or the mouse wheel sets the strength"));
        _cross = false;
        Move(CenterOf(_overlay.BlurSlider), 12);
        foreach (var level in new[] { 6, 8, 10, 7, 4, 2, 4 })
        {
            _overlay.BlurSlider.Value = level;
            Refresh();
            Show(5);
        }
        Show(12);
    }

    private void SaveToDisk()
    {
        Say(null, T("сохранить на диск: без заметок или с заметками", "save to disk: with or without notes"));
        Move(CenterOf(_overlay.SaveButton), 10);
        var overlay = _scene;
        var corner = _overlay.SaveButton.TransformToAncestor(_overlay.Root).Transform(new Point(0, _overlay.SaveButton.ActualHeight + 4));
        _scene = _scenes.WithMenu(overlay, corner, -1);
        Show(12);
        var choice = new Point(corner.X + 110, corner.Y + 54);
        Move(choice, 6, () => _scenes.WithMenu(overlay, corner, 1));
        Show(10);

        _overlay.ShowToast(L.SavedTo(@"D:\" + T("Снимки", "Shots") + @"\ScreenChick A.png"));
        Refresh();
        _cross = true;
        Fade(3, 20);
        Say(null, T("заметки прямо на картинке", "the notes are on the picture"));
        var saved = ShotRenderer.RenderWithComments(Current, 0);
        var behind = _scene;
        _pointerVisible = false;
        for (var i = 1; i <= 8; i++) { _scene = Scenes.Photo(behind, saved, Smooth(i / 8.0)); Show(1); }
        Show(46);
        _overlay.Toast.Visibility = Visibility.Collapsed;
        Refresh();
        _pointerVisible = true;
        Fade(6, 4);
    }

    private Point CenterOf(FrameworkElement element) =>
        element.TransformToAncestor(_overlay.Root).Transform(new Point(element.ActualWidth / 2, element.ActualHeight / 2));

    // ----- frames

    private void Invoke(string method, params object[] args) => typeof(OverlayWindow)
        .GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(_overlay, args);

    private void Refresh()
    {
        _overlay.Surface.InvalidateVisual();
        _scene = Draw(_overlay.Root, Width, Height);
    }

    private void Say(string? key, string? caption) => (_key, _caption) = (key, caption);

    private void Show(int ticks) => Emit(Compose(), ticks);

    private void Move(Point to, int ticks, Func<BitmapSource>? scene = null)
    {
        var from = _pointer;
        for (var i = 1; i <= ticks; i++)
        {
            _pointer = Between(from, to, Smooth((double)i / ticks));
            if (scene != null) _scene = scene();
            Show(1);
        }
    }

    /// <summary>Arrives by fading, so nothing on the stage changes abruptly.</summary>
    private void Fade(int steps, int hold)
    {
        var from = _shown!;
        var to = Compose();
        for (var i = 1; i <= steps; i++)
        {
            var amount = Smooth((double)i / (steps + 1));
            Emit(Draw(dc =>
            {
                dc.DrawImage(from, Bounds);
                dc.PushOpacity(amount);
                dc.DrawImage(to, Bounds);
                dc.Pop();
            }), 1, fade: true);
        }
        Emit(to, hold);
    }

    private BitmapSource Compose()
    {
        var (scene, strip, caret, pointer) = (_scene, _strip, _caret, _pointer);
        return Draw(dc =>
        {
            dc.DrawImage(scene, Bounds);
            if (strip != null)
            {
                double width = strip.PixelWidth / Scale, height = strip.PixelHeight / Scale;
                dc.DrawImage(strip, new Rect(Width - width - 8, (Height - height) / 2, width, height));
            }
            if (caret is { } line) dc.DrawRectangle(Ink, null, line);
            DrawCaption(dc);
            if (!_pointerVisible) return;
            if (_cross) DrawCrosshair(dc, pointer);
            else DrawArrow(dc, pointer);
        });
    }

    private void DrawCaption(DrawingContext dc)
    {
        if (_caption == null) return;

        var text = Text(_caption, 22, White, FontWeights.SemiBold);
        var key = _key == null ? null : Text(_key, 21, Ink, FontWeights.Bold);
        var keyWidth = key == null ? 0 : key.Width + 26;
        var width = keyWidth + (key == null ? 0 : 14) + text.Width + 40;
        var pill = new Rect((Width - width) / 2, _captionOnTop ? 4 : 660, width, 50);
        dc.DrawRoundedRectangle(Solid(0x20, 0x21, 0x24), null, pill, 14, 14);
        var x = pill.X + 20;
        if (key != null)
        {
            dc.DrawRoundedRectangle(Yellow, null, new Rect(x, pill.Y + 8, keyWidth, 34), 8, 8);
            dc.DrawText(key, new Point(x + 13, pill.Y + 10));
            x += keyWidth + 14;
        }
        dc.DrawText(text, new Point(x, pill.Y + 9));
    }

    internal static void DrawCrosshair(DrawingContext dc, Point p)
    {
        const double reach = 12;
        foreach (var (pen, extra) in new[] { (Stroke(White, 4), 1.0), (Stroke(Ink, 1.6), 0.0) })
        {
            dc.DrawLine(pen, new Point(p.X - reach - extra, p.Y), new Point(p.X + reach + extra, p.Y));
            dc.DrawLine(pen, new Point(p.X, p.Y - reach - extra), new Point(p.X, p.Y + reach + extra));
        }
    }

    private static void DrawArrow(DrawingContext dc, Point p)
    {
        Point At(double x, double y) => new(p.X + x * 1.4, p.Y + y * 1.4);
        var arrow = new StreamGeometry();
        using (var path = arrow.Open())
        {
            path.BeginFigure(At(0, 0), isFilled: true, isClosed: true);
            path.PolyLineTo([At(0, 18), At(4.5, 14), At(7.5, 21), At(10.5, 20), At(7.5, 13), At(13, 13)], isStroked: true, isSmoothJoin: false);
        }
        dc.DrawGeometry(White, Stroke(Ink, 1.25), arrow);
    }

    private void Emit(BitmapSource image, int ticks, bool fade = false)
    {
        var path = Path.Combine(folder, $"{_frames++:D5}_{ticks}{(fade ? "_f" : "")}.png");
        Ticks += ticks;
        _shown = image;
        _saving.RemoveAll(t => t.IsCompletedSuccessfully);
        if (_saving.Count >= 8) Task.WaitAny([.. _saving]);
        _saving.Add(Task.Run(() => File.WriteAllBytes(path, ClipboardPayload.EncodePng(image))));
    }
}
