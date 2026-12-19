using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.Json;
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

internal enum MovieMode
{
    Gif,
    YouTube,
}

/// <summary>
/// Renders both the brisk GitHub README GIF (MovieMode.Gif) and the extended YouTube showcase (MovieMode.YouTube).
/// All overlays, toolbars, strips, collages, settings, drawings, stickers, and pasted outputs are drawn by the app itself.
/// Frame filenames encode duration in ticks (40 ms / 25 fps) and fade markers: 00001_12[_f].png.
/// </summary>
internal sealed class Movie(bool english, string folder, MovieMode mode = MovieMode.Gif)
{
    public const int TickMilliseconds = 40;
    private bool IsYouTube => mode == MovieMode.YouTube;

    private readonly ParkPage _park = new(english, winter: true);
    private readonly Scenes _scenes = new(english);
    private readonly ShotQueue _queue = new();
    private readonly List<Task> _saving = [];
    private readonly List<(double Seconds, string Title)> _chapters = [];
    private readonly List<(double Seconds, string Sound)> _cues = [];

    private BitmapSource _page = null!;
    private OverlayWindow _overlay = null!;
    private int _frames;
    private double _snowPhase;

    // Stage state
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
    private double CurrentSeconds => Ticks * TickMilliseconds / 1000.0;

    private string T(string russian, string other) => english ? other : russian;

    /// <summary>Minimum hold duration in ticks so captions stay comfortably readable in YouTube videos.</summary>
    private int ReadHold(string text, int gifTicks, int minYoutubeTicks = 56)
    {
        if (!IsYouTube) return gifTicks;
        var byLength = (int)Math.Ceiling(text.Length * 1.42) + 22;
        return Math.Max(minYoutubeTicks, Math.Min(115, byLength));
    }

    private void Chapter(string title) => _chapters.Add((CurrentSeconds, title));
    private void Cue(string sound) { if (IsYouTube) _cues.Add((CurrentSeconds, sound)); }

    public void Shoot()
    {
        Directory.CreateDirectory(folder);
        foreach (var old in Directory.GetFiles(folder, "*.png")) File.Delete(old);

        var intro = new Intro(english, festive: true);
        Chapter(T("Вступление", "Intro"));
        Cue("swoosh");
        foreach (var (image, ticks) in intro.Play(extended: IsYouTube))
        {
            Emit(image, ticks);
            _snowPhase += ticks;
        }

        _page = _park.Draw();

        // 1. Core workflow: AI Chat & Console
        if (IsYouTube)
            ChapterCard(
                T("Задача 1 · Чат с ИИ", "Problem 1 · AI Chat"),
                T("Нужно объяснить ИИ, что именно поправить на экране", "Explaining to AI what to fix on screen"),
                T("Вместо длинных описаний — отметить прямо на снимке и вставить по Ctrl+V", "Skip long text descriptions: mark the spots directly and press Ctrl+V"));

        Chapter(T("Скриншоты с заметками для ИИ-чата", "Annotated screenshots for AI chat"));
        FirstShot();
        SecondShot();

        BitmapSource[] finals = [.. _queue.Shots.Select((shot, i) => ShotRenderer.RenderFinal(shot, i))];
        var states = _queue.Shots.Select(s => s.State).ToList();
        Chat(finals, MessageFormatter.Format(states));

        if (IsYouTube)
            ChapterCard(
                T("Задача 2 · Консоль и CLI-агенты", "Problem 2 · Console & CLI Agents"),
                T("Передать скриншоты в Claude Code прямо в терминале", "Sending screenshots to Claude Code in a terminal"),
                T("Без ручного сохранения файлов и копирования путей — работает тот же Ctrl+V", "No saving files or typing paths by hand — the exact same Ctrl+V works"));

        Chapter(T("Вставка в консоль (Claude Code)", "Pasting into a console (Claude Code)"));
        Terminal("[Image #1] [Image #2] " + TerminalMessage.FormatComments(states));

        // 2. Secondary tools: Arrows, Shapes, Text, Eyedropper, Watermarks
        if (IsYouTube)
            ChapterCard(
                T("Задача 3 · Наглядные правки и схемы", "Problem 3 · Visual Annotations"),
                T("Быстро оформить инструкцию, правку или схему", "Turn any capture into a clear visual note"),
                T("Изогнутые стрелки, фигуры, текст, цветовой квадрат, пипетка и ластик", "Curved arrows, shapes, custom text, color picker, pixel-loupe eyedropper & eraser"));

        Chapter(T("Стрелки, фигуры, текст и пипетка", "Arrows, shapes, text & eyedropper"));
        VisualToolsShowcase();

        if (IsYouTube)
            ChapterCard(
                T("Задача 4 · Защита водяным знаком", "Problem 4 · Watermarks"),
                T("Защитить макет, черновик или публикацию", "Protect a draft, mockup, or preview"),
                T("Одиночный штамп, сетка под 45° и размытие полос для защиты от удаления", "Badge stamps, 45° repeating grids, and blur stripes to deter removal"));

        Chapter(T("Водяные знаки и полосы размытия", "Watermarks & blur stripes"));
        WatermarkShowcase();

        // 3. Multi-shot Collage on Canvas
        if (IsYouTube)
            ChapterCard(
                T("Задача 5 · Несколько снимков на одном холсте", "Problem 5 · Multi-Shot Collage"),
                T("Объединить несколько скриншотов в один аккуратный кадр", "Combine several screenshots into one crisp image"),
                T("6 шаблонов расстановки, фирменный, новогодний и прозрачный PNG-фон", "6 smart layouts plus Brand, Holiday, and true transparent PNG backgrounds"));

        Chapter(T("Сборка коллажа на холсте", "Multi-shot collage on canvas"));
        CollageShowcase();

        // 4. Dockable UI & redesigned settings (YouTube only)
        if (IsYouTube)
        {
            Chapter(T("Удобный интерфейс и настройки", "Flexible interface & settings"));
            ShowSettings();
        }

        // 5. Cherry on top: Festive sticker scene!
        if (IsYouTube)
            ChapterCard(
                T("Финал · Праздничное настроение", "Finale · Holiday Cheer"),
                T("Стикеры, гирлянды и мишура прямо в редакторе", "Stickers, garlands, and tinsel right inside the editor"),
                T("Собираем новогоднюю открытку за пару кликов — и с наступающим праздником!", "Building a festive holiday card in seconds — happy holidays!"));

        Chapter(T("Новогодняя сцена со стикерами", "Festive sticker scene finale"));
        FestiveStickerFinale();

        Chapter(T("Заключение", "Outro"));
        Outro(intro);

        Task.WaitAll([.. _saving]);

        // Export chapter timestamps & audio cue markers for YouTube mastering
        var chapterLines = _chapters.Select(c =>
        {
            var ts = TimeSpan.FromSeconds(c.Seconds);
            return $"{(int)ts.TotalMinutes:D2}:{ts.Seconds:D2} {c.Title}";
        });
        File.WriteAllLines(Path.Combine(folder, "chapters.txt"), chapterLines);

        if (IsYouTube)
        {
            var cuePayload = _cues.Select(c => new { t = Math.Round(c.Seconds, 3), sound = c.Sound }).ToList();
            File.WriteAllText(Path.Combine(folder, "cues.json"), JsonSerializer.Serialize(cuePayload, new JsonSerializerOptions { WriteIndented = true }));
        }
    }

    // =========================================================================
    // ACT 1: Core workflow (Marks, Redaction, Blur, Crop, AI Chat, Console)
    // =========================================================================

    private void FirstShot()
    {
        _scene = _page;
        _pointerVisible = true;
        var cap0 = T("Любой экран, окно или страница", "Any screen, window or page");
        Say(null, cap0);
        Fade(IsYouTube ? 10 : 6, IsYouTube ? ReadHold(cap0, 14) : 14);

        var cap1 = T("Снимок одной клавишей", "One key freezes the screen");
        Say("Print Screen", cap1);
        Show(IsYouTube ? ReadHold(cap1, 12, 46) : 12);
        Cue("snap");

        Open(new Shot(AsCaptured(_page), Scale), 0);
        var cap2 = T("Прямоугольник: обвести область и добавить заметку", "Rectangle: highlight an area and type a note");
        Say("1", cap2);
        Fade(IsYouTube ? 6 : 4, IsYouTube ? 30 : 8);
        DragMark(ParkPage.AroundButton, MarkShape.Rectangle);
        Type(_park.Note(0));

        Press("1", T("Овал (с Shift — ровный круг)", "Oval (hold Shift for a circle)"), "PickMarkTool");
        DragMark(ParkPage.Ducks, MarkShape.Ellipse);
        Type(_park.Note(1));

        Press("1", T("Лассо: любая форма по точкам", "Lasso: any freeform shape, point by point"), "PickMarkTool");
        Lasso(ParkPage.AroundPond);
        Type(_park.Note(2));

        if (IsYouTube)
        {
            Press("1", T("Обычный клик ставит метку-точку", "A simple click drops a numbered pin"), "PickMarkTool");
            Pin(_park.Typo);
            Type(_park.Note(3));
        }
        else
        {
            // Keep GIF brisk: add the 4th mark directly before redaction so all 4 marks are present
            var at = ParkPage.Pixel(_park.Typo);
            Current.History.Apply(Current.State.AddMark(new Mark(new PixelRect(at.X, at.Y, 0, 0), _park.Note(3))));
            Refresh();
        }

        var capRedact = T("Замазка скрывает личные данные без возврата пикселей", "Redact hides private data with no pixels left behind");
        Say("2", capRedact);
        _overlay.RedactTool.IsChecked = true;
        Refresh();
        Fade(3, IsYouTube ? 24 : 5);
        Redact();

        var capBlur = T("Размытие всего вокруг меток", "Blur everything outside the marks");
        Say("4", capBlur);
        Invoke("SetBlur", true);
        Refresh();
        Cue("snap");
        Fade(IsYouTube ? 8 : 5, IsYouTube ? ReadHold(capBlur, 16, 48) : 14);

        if (IsYouTube)
        {
            BlurStrength();

            Say("Ctrl+Z", T("Неограниченная отмена действий", "Unlimited undo"));
            Invoke("Undo");
            Refresh();
            Cue("delete");
            Fade(5, 36);
            Say("Ctrl+Y", T("И возврат в один клик", "And instant redo"));
            Invoke("Redo");
            Refresh();
            Cue("snap");
            Fade(5, 36);

            SaveToDisk();
        }

        var capDone = T("Готово — снимок сохранён в боковой ленте", "Done — the shot waits in the side strip");
        Say("Enter", capDone);
        Show(IsYouTube ? 26 : 8);
        Cue("done");
        Keep();
    }

    private void SecondShot()
    {
        if (IsYouTube)
        {
            var cap = T("Ещё один снимок (в ленте до 26 снимков за раз)", "Take another shot (up to 26 shots in the strip)");
            Say("Print Screen", cap);
            Show(ReadHold(cap, 12, 46));
            Cue("snap");
        }
        Open(new Shot(AsCaptured(_page), Scale), 1);

        var capCrop = T("Обрезка выделяет нужный фрагмент", "Crop keeps only the relevant fragment");
        Say("3", capCrop);
        _overlay.CropTool.IsChecked = true;
        Refresh();
        Fade(4, IsYouTube ? 24 : 6);

        var crop = ParkPage.Pixels(Rect.Inflate(ParkPage.Today, 12, 12));
        Move(new Point(crop.X / Scale, crop.Y / Scale), IsYouTube ? 10 : 7);
        _overlay.Toolbar.Visibility = Visibility.Hidden;
        var steps = IsYouTube ? 14 : 9;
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
        Cue("snap");
        Say(null, T("Добавить метку B1 с заметкой", "Add mark B1 with a note"));
        Refresh();
        Fade(4, IsYouTube ? 20 : 6);

        DragMark(ParkPage.SecondItem, MarkShape.Rectangle);
        Type(_park.Note(4));

        var capReady = T("В ленте два снимка и пять заметок", "Two shots and five notes ready in the strip");
        Say("Enter", capReady);
        Show(IsYouTube ? 28 : 8);
        Cue("done");
        Keep();
        Show(IsYouTube ? 36 : 10);
    }

    private void Chat(IReadOnlyList<BitmapSource> finals, string message)
    {
        BitmapSource DrawChat(double first, double second, double text, double sent = 0, double reply = 0, int length = int.MaxValue) =>
            _scenes.Chat(finals, message, [first, second], text, sent, reply, length);

        _captionOnTop = true;
        _scene = DrawChat(0, 0, 0);
        var cap1 = T("Чат с ИИ: курсор в поле ввода", "AI chat: place cursor in the message box");
        Say(null, cap1);
        Fade(IsYouTube ? 10 : 6, IsYouTube ? ReadHold(cap1, 10, 44) : 10);
        Move(Scenes.ChatField, IsYouTube ? 14 : 9);

        var cap2 = T("Снимки и заметки вставляются одним Ctrl+V", "Shots and notes land in one Ctrl+V");
        Say("Ctrl+V", cap2);
        Show(IsYouTube ? 30 : 12);
        Cue("done");

        var steps = IsYouTube ? 9 : 6;
        for (var i = 1; i <= steps; i++) { _scene = DrawChat(Smooth((double)i / steps), 0, 0); Show(1); }
        Show(IsYouTube ? 8 : 4);
        for (var i = 1; i <= steps; i++) { _scene = DrawChat(1, Smooth((double)i / steps), 0); Show(1); }
        Show(IsYouTube ? 8 : 4);
        for (var i = 1; i <= steps; i++) { _scene = DrawChat(1, 1, Smooth((double)i / steps)); Show(1); }
        Show(IsYouTube ? 54 : 24);

        Move(Scenes.Send, IsYouTube ? 12 : 8);
        Show(IsYouTube ? 10 : 5);
        var cap3 = T("Ассистент видит оба снимка и каждую заметку", "The assistant sees both shots and every note");
        Say("✓", cap3);
        Cue("snap");
        for (var i = 1; i <= 8; i++)
        {
            var t = Smooth(i / 8.0);
            _scene = DrawChat(1 - t, 1 - t, 1 - t, t);
            _pointer = Between(Scenes.Send, new Point(Scenes.Send.X - 120, Scenes.Send.Y - 40), t);
            Show(1);
        }
        Show(IsYouTube ? 26 : 12);
        var stepChars = IsYouTube ? 3 : 6;
        for (var length = stepChars; length <= _scenes.Reply.Length; length += stepChars)
        {
            _scene = DrawChat(0, 0, 0, 1, 1, length);
            Show(1);
        }
        _scene = DrawChat(0, 0, 0, 1, 1);
        Show(IsYouTube ? 70 : 28);
        _captionOnTop = false;
    }

    private void Terminal(string line)
    {
        _scene = _scenes.Terminal(line, 0, false, 0);
        var cap1 = T("Консоль: Claude Code и другие CLI-агенты", "Console: Claude Code and other CLI agents");
        Say(null, cap1);
        _pointer = Scenes.Prompt;
        Fade(IsYouTube ? 10 : 6, IsYouTube ? ReadHold(cap1, 14, 48) : 14);

        var cap2 = T("Тот же Ctrl+V или правая кнопка мыши", "The same Ctrl+V or a right click");
        Say("Ctrl+V", cap2);
        Show(IsYouTube ? 30 : 12);
        Cue("done");
        for (var i = 1; i <= 6; i++) { _scene = _scenes.Terminal(line, Smooth(i / 6.0), false, 0); Show(1); }
        Show(IsYouTube ? 58 : 24);

        var cap3 = T("Снимки и заметки уже в консоли — агент готов к работе", "Shots and notes are pasted — the agent sees every point");
        Say("Enter", cap3);
        _scene = _scenes.Terminal(line, 1, true, 0);
        _pointer = new Point(900, 560);
        Cue("snap");
        Fade(5, IsYouTube ? 24 : 10);
        var charsPerTick = IsYouTube ? 5 : 10;
        for (var row = 1; row <= _scenes.TerminalReply.Length; row++)
        {
            for (var length = charsPerTick; length < _scenes.TerminalReply[row - 1].Length; length += charsPerTick)
            {
                _scene = _scenes.Terminal(line, 1, true, row, length);
                Show(1);
            }
            _scene = _scenes.Terminal(line, 1, true, row);
            Show(IsYouTube ? 5 : 2);
        }
        Show(IsYouTube ? 72 : 28);
    }

    // =========================================================================
    // ACT 2: Secondary visual tools (Curved Arrows, Shapes, Eyedropper, Text, Eraser)
    // =========================================================================

    private void VisualToolsShowcase()
    {
        var shot = new Shot(AsCaptured(_page), Scale);
        Open(shot, 0);
        _pointerVisible = true;

        // 1. Curved arrow with live drag of bend handle
        var capArrow = T("Стрелки: 4 стиля, прямые или плавно изогнутые", "Arrows: 4 styles, straight or smoothly curved");
        Say("6", capArrow);
        _overlay.ArrowTool.IsChecked = true;
        Refresh();
        Fade(IsYouTube ? 8 : 5, IsYouTube ? 28 : 10);

        var startPt = new Point(560, 286);
        var endPt = new Point(824, 368);
        var bendStart = new Point((startPt.X + endPt.X) / 2, (startPt.Y + endPt.Y) / 2);
        var bendTarget = new Point(708, 250);

        Move(startPt, IsYouTube ? 10 : 6);
        var arrowColor = new StrokeColor(0xF4, 0x51, 0x1E);
        var drawSteps = IsYouTube ? 14 : 9;
        for (var i = 1; i <= drawSteps; i++)
        {
            var t = Smooth((double)i / drawSteps);
            var cur = Between(startPt, endPt, t);
            _pointer = cur;
            _overlay.Surface.LiveDrawing = new DrawnArrow(ParkPage.Pixel(startPt), ParkPage.Pixel(cur), null, ArrowStyle.Classic, arrowColor, 7);
            Refresh();
            Show(1);
        }
        _overlay.Surface.LiveDrawing = null;
        var baseArrow = new DrawnArrow(ParkPage.Pixel(startPt), ParkPage.Pixel(endPt), null, ArrowStyle.Classic, arrowColor, 7);
        Current.History.Apply(Current.State.AddDrawing(baseArrow));
        Cue("draw");
        _overlay.Surface.ArrowEditHandles = new ArrowHandles(baseArrow.Start, baseArrow.End, null, ArrowHandleKind.None);
        Refresh();
        Show(IsYouTube ? 14 : 6);

        // Grab bend handle and curve it gracefully!
        if (IsYouTube) Say(null, T("Концы и изгиб стрелки легко поправить перетаскиванием", "Drag the start, end, or midpoint handle to bend"));
        Move(bendStart, IsYouTube ? 10 : 6);
        var bendSteps = IsYouTube ? 14 : 8;
        for (var i = 1; i <= bendSteps; i++)
        {
            var t = Smooth((double)i / bendSteps);
            var b = Between(bendStart, bendTarget, t);
            _pointer = b;
            var bent = baseArrow with { BendPoint = ParkPage.Pixel(b) };
            Current.History.Apply(Current.State.ReplaceDrawingAt(0, bent));
            _overlay.Surface.ArrowEditHandles = new ArrowHandles(bent.Start, bent.End, bent.BendPoint, ArrowHandleKind.Bend);
            Refresh();
            Show(1);
        }
        _overlay.Surface.ArrowEditHandles = null;
        Cue("snap");
        Refresh();
        Show(IsYouTube ? 30 : 12);

        // 2. Geometric shapes (outline + filled)
        var capShape = T("Геометрические фигуры: контур или заливка", "Geometric shapes: outline or filled");
        Say("F", capShape);
        _overlay.ShapeDrawTool.IsChecked = true;
        Refresh();
        Fade(4, IsYouTube ? 26 : 8);

        // Outline rounded highlight rectangle around header card
        var rectA = new Rect(820, 152, 396, 174);
        Move(rectA.TopLeft, IsYouTube ? 9 : 5);
        var shapeColor = new StrokeColor(0x1E, 0x88, 0xE5);
        var sSteps = IsYouTube ? 12 : 8;
        for (var i = 1; i <= sSteps; i++)
        {
            var t = Smooth((double)i / sSteps);
            var corner = Between(rectA.TopLeft, rectA.BottomRight, t);
            _pointer = corner;
            _overlay.Surface.LiveDrawing = new DrawnShape(ParkPage.Pixels(new Rect(rectA.TopLeft, corner)), GeometricKind.Rectangle, shapeColor, 6, Filled: false);
            Refresh();
            Show(1);
        }
        _overlay.Surface.LiveDrawing = null;
        Current.History.Apply(Current.State.AddDrawing(new DrawnShape(ParkPage.Pixels(rectA), GeometricKind.Rectangle, shapeColor, 6, Filled: false)));
        Cue("draw");
        Refresh();
        Show(IsYouTube ? 18 : 6);

        // Filled golden star accent
        var starRect = new Rect(640, 118, 92, 92);
        var starColor = new StrokeColor(0xFF, 0xC4, 0x00);
        Move(starRect.TopLeft, IsYouTube ? 8 : 5);
        for (var i = 1; i <= (IsYouTube ? 10 : 6); i++)
        {
            var t = Smooth((double)i / (IsYouTube ? 10 : 6));
            var corner = Between(starRect.TopLeft, starRect.BottomRight, t);
            _pointer = corner;
            _overlay.Surface.LiveDrawing = new DrawnShape(ParkPage.Pixels(new Rect(starRect.TopLeft, corner)), GeometricKind.Star, starColor, 5, Filled: true);
            Refresh();
            Show(1);
        }
        _overlay.Surface.LiveDrawing = null;
        Current.History.Apply(Current.State.AddDrawing(new DrawnShape(ParkPage.Pixels(starRect), GeometricKind.Star, starColor, 5, Filled: true)));
        Cue("stamp");
        Refresh();
        Show(IsYouTube ? 28 : 10);

        // 3. Eyedropper pixel loupe (YouTube highlight!)
        if (IsYouTube)
        {
            var capEye = T("Пипетка с пиксельной лупой и цветовой квадрат HEX / RGB", "Pixel-loupe eyedropper & 2D HEX / RGB color picker");
            Say(null, capEye);
            _overlay.BeginEyedropper();
            var samplePath = new[] { new Point(540, 260), new Point(620, 340), new Point(645, 344) };
            _pointer = samplePath[0];
            foreach (var target in samplePath.Skip(1))
            {
                var from = _pointer;
                for (var i = 1; i <= 14; i++)
                {
                    _pointer = Between(from, target, Smooth(i / 14.0));
                    Invoke("UpdateEyedropperAt", ParkPage.Pixel(_pointer));
                    Refresh();
                    Show(1);
                }
            }
            Show(26);
            _overlay.PickEyedropperAt(ParkPage.Pixel(_pointer));
            Cue("snap");
            Refresh();
            Show(20);
        }

        // 4. Text tool on screenshot
        var capText = T("Текст поверх снимка: шрифты, размер и любой цвет", "Text right on the shot: custom fonts, size & any color");
        Say("8", capText);
        _overlay.TextTool.IsChecked = true;
        Refresh();
        Fade(4, IsYouTube ? 24 : 8);

        var textPos = new Point(340, 206);
        Move(textPos, IsYouTube ? 10 : 6);
        var labelText = T("Сделать акцент!", "Highlight this!");
        var textColor = new StrokeColor(0xD9, 0x26, 0x26);
        var textStep = IsYouTube ? 1 : 2;
        for (var len = textStep; len <= labelText.Length; len += textStep)
        {
            var cur = labelText[..Math.Min(labelText.Length, len)];
            _overlay.Surface.LiveDrawing = new DrawnText(cur, ParkPage.Pixel(textPos), TextFont.Sans, 42, textColor, Bold: true);
            Refresh();
            Show(IsYouTube ? 2 : 1);
        }
        _overlay.Surface.LiveDrawing = null;
        Current.History.Apply(Current.State.AddDrawing(new DrawnText(labelText, ParkPage.Pixel(textPos), TextFont.Sans, 42, textColor, Bold: true)));
        Cue("stamp");
        Refresh();
        Show(IsYouTube ? 44 : 18);

        // 5. Eraser tool with red highlight (YouTube)
        if (IsYouTube)
        {
            var capDel = T("Ластик подсвечивает элемент и удаляет его одним кликом", "The eraser highlights any element and removes it in one click");
            Say("0", capDel);
            _overlay.DeleteTool.IsChecked = true;
            Refresh();
            Fade(4, 24);

            var starCenter = new Point(starRect.X + starRect.Width / 2, starRect.Y + starRect.Height / 2);
            Move(starCenter, 12);
            if (_overlay.FindDeletableAt(ParkPage.Pixel(starCenter)) is { } hit)
            {
                _overlay.Surface.DeleteHighlight = hit.Bounds;
                Refresh();
                Show(26);
                _overlay.TryDeleteAt(ParkPage.Pixel(starCenter));
                _overlay.Surface.DeleteHighlight = null;
                Cue("delete");
                Refresh();
                Show(34);
            }
        }
    }

    // =========================================================================
    // ACT 3: Watermarks (Stamp, Diagonal 45° Grid, Blur Stripes)
    // =========================================================================

    private void WatermarkShowcase()
    {
        var shot = new Shot(AsCaptured(_page), Scale);
        Open(shot, 0);
        _overlay.WatermarkTool.IsChecked = true;
        var wmText = T("ТИХИЙ ПРУД · ЧЕРНОВИК", "QUIET POND · DRAFT");
        _overlay.WatermarkTextBox.Text = wmText;
        Refresh();

        if (IsYouTube)
        {
            var cap1 = T("Водяной знак-штамп в круге, квадрате или треугольнике", "Watermark stamp inside a circle, square, or triangle");
            Say("9", cap1);
            Fade(6, 26);

            var stampPos = new Point(415, 255);
            Move(stampPos, 12);
            var stamp = new DrawnWatermarkStamp(
                T("ЧЕРНОВИК", "DRAFT"), ParkPage.Pixel(stampPos),
                WatermarkFrame.Circle, 28, new StrokeColor(0xF4, 0x51, 0x1E), 0.55);
            Current.History.Apply(Current.State.AddDrawing(stamp));
            Cue("stamp");
            Refresh();
            Show(46);
            Current.History.Apply(Current.State.RemoveDrawingAt(0));
            Refresh();
        }

        var capGrid = T("Водяной знак по всему снимку (сетка или 45°)", "Full-screen watermark (grid or 45° diagonal)");
        Say("9", capGrid);
        var wmDiag = new FullscreenWatermark(wmText, WatermarkMode.TileDiagonal, 34, new StrokeColor(0x16, 0x3D, 0x5A), 0.30, BlurStripes: false);
        Current.History.Apply(Current.State.WithWatermark(wmDiag));
        Cue("snap");
        Refresh();
        Fade(IsYouTube ? 7 : 5, IsYouTube ? ReadHold(capGrid, 16, 54) : 16);

        var capBlurStripes = T("Полосы размытия поверх водяного знака усложняют его удаление", "Blur stripes over the watermark make removal much harder");
        Say(null, capBlurStripes);
        Current.History.Apply(Current.State.WithWatermark(wmDiag with { BlurStripes = true }));
        Cue("snap");
        Refresh();
        Fade(IsYouTube ? 8 : 5, IsYouTube ? ReadHold(capBlurStripes, 20, 66) : 20);
    }

    // =========================================================================
    // ACT 4: Multi-shot Collage on Canvas (Brand, Holiday, Transparent PNG)
    // =========================================================================

    private void CollageShowcase()
    {
        // Build 3 crisp distinct shots for a rich collage
        var s1 = _park.FirstShot(_page, blur: 0);
        var s2 = _park.SecondShot(_page);
        var s3 = new Shot(AsCaptured(_page), Scale);
        s3.History.Apply(s3.State.ApplyCrop(ParkPage.Pixels(new Rect(48, 446, 480, 200))));
        List<Shot> shots = [s1, s2, s3];

        var win = new CollageWindow(shots);
        var root = (FrameworkElement)win.Content;
        win.Content = null;
        _strip = null;
        _cross = false;
        _pointerVisible = IsYouTube;

        BitmapSource RenderCollageUi() => Draw(root, Width, Height);

        if (IsYouTube)
        {
            // Step 1: Shot picker stage
            _scene = RenderCollageUi();
            var capPick = T("Сборка коллажа: выбрать нужные снимки из ленты", "Collage mode: pick which shots to combine");
            Say(null, capPick);
            Fade(8, ReadHold(capPick, 14, 52));

            Move(new Point(Width - 220, Height - 110), 14);
            Show(10);
            Cue("snap");
        }

        // Step 2: Interactive canvas stage
        win.OpenCanvasWithSelected();
        win.LayoutHeroLeft.IsChecked = true;
        win.BgBrand.IsChecked = true;
        _scene = RenderCollageUi();
        var capBrand = T("Холст коллажа: 6 шаблонов и фирменный фон ScreenChick", "Collage canvas: 6 layouts & ScreenChick Brand background");
        Say(null, capBrand);
        Cue("snap");
        Fade(IsYouTube ? 8 : 5, IsYouTube ? ReadHold(capBrand, 20, 62) : 20);

        if (IsYouTube)
        {
            // Show layout switch to Grid + Transparent PNG checkerboard
            win.LayoutGrid.IsChecked = true;
            win.BgTransparent.IsChecked = true;
            _scene = RenderCollageUi();
            var capTrans = T("Поддерживается и прозрачный фон PNG, и любой цвет HEX / RGB", "Supports true transparent PNGs as well as any HEX / RGB color");
            Say(null, capTrans);
            Cue("snap");
            Fade(7, ReadHold(capTrans, 16, 58));

            // Back to HeroLeft + Holiday theme
            win.LayoutHeroLeft.IsChecked = true;
        }

        win.BgHoliday.IsChecked = true;
        _scene = RenderCollageUi();
        var capHoliday = T("Новогодний зимний фон и высокое качество без потери чёткости", "Festive Holiday theme in crisp high resolution");
        Say(null, capHoliday);
        Cue("done");
        Fade(IsYouTube ? 8 : 5, IsYouTube ? ReadHold(capHoliday, 22, 62) : 20);

        if (IsYouTube)
        {
            // Show the crisp flattened result opened back in the editor!
            var rendered = win.RenderResult();
            var combined = new Shot(rendered, 1.0);
            var behind = _scene;
            var capFinal = T("Готовый коллаж сразу открывается для стрелок, заметок и Ctrl+V", "The finished collage opens right away for marks, arrows & Ctrl+V");
            Say(null, capFinal);
            _pointerVisible = false;
            for (var i = 1; i <= 8; i++)
            {
                _scene = Scenes.Photo(behind, rendered, Smooth(i / 8.0));
                Show(1);
            }
            Show(ReadHold(capFinal, 20, 62));
            _pointerVisible = true;
        }
    }

    // =========================================================================
    // ACT 5: Dockable UI & Redesigned Settings (YouTube)
    // =========================================================================

    private void ShowSettings()
    {
        // Quick glance at left-docked toolbar
        var shot = new Shot(AsCaptured(_page), Scale);
        Open(shot, 0);
        _overlay.ApplyToolbarDock(ToolbarDock.Left);
        _pointerVisible = false;
        Refresh();
        var capDock = T("Панель инструментов переносится к любому краю экрана", "Dock the toolbar to the top, bottom, left, or right edge");
        Say(null, capDock);
        Cue("snap");
        Fade(8, ReadHold(capDock, 16, 54));

        var settings = new Settings.AppSettings
        {
            SaveFolder = @"D:\" + T("Снимки", "Shots"),
            CheckUpdatesOnStart = true,
            SoundsEnabled = true,
            ToolbarDock = ToolbarDock.Top,
        };
        var files = new TempShots(@"C:\Users\anna\AppData\Local\ScreenChick\console");
        using var updater = new Updating.Updater(FakeGitHub.Unreachable(), files.Folder);
        var window = new SettingsWindow(settings, new Input.KeyRouter(() => Input.PasteDecision.Pass), files, updater);
        _strip = null;
        _pointerVisible = false;
        var picture = DrawContent(window);
        _scene = _scenes.Settings(picture, 0);
        var capSet1 = T("Настройки: горячая клавиша, панель, звуки отклика и свои стикеры", "Settings: hotkey, toolbar dock, feedback sounds & custom assets");
        Say(null, capSet1);
        Fade(8, ReadHold(capSet1, 20, 56));

        var capSet2 = T("Свои шрифты, обновления по кнопке и запуск от администратора", "Custom fonts, one-click updates & administrator console support");
        Say(null, capSet2);
        const int steps = 32;
        for (var i = 1; i <= steps; i++)
        {
            _scene = _scenes.Settings(picture, Smooth((double)i / steps));
            Show(1);
        }
        Show(ReadHold(capSet2, 24, 58));
    }

    // =========================================================================
    // ACT 6: Cherry on top — Festive Sticker Scene Finale!
    // =========================================================================

    private void FestiveStickerFinale()
    {
        // Render a rich full-HD Holiday winter canvas as our clean postcard backdrop!
        var backdrop = CollageRenderer.Render(1920, 1080, [], CollageBackground.Holiday, DrawingPalette.Dark, 0, false);
        var shot = new Shot(AsCaptured(backdrop), Scale);
        Open(shot, 0);
        _overlay.StickerTool.IsChecked = true;
        _overlay.HolidayCategory.IsChecked = true;
        _overlay.Toolbar.Visibility = Visibility.Visible;
        _cross = false;
        _pointerVisible = true;
        Refresh();

        var capIntro = IsYouTube
            ? T("Собираем новогоднюю сцену из стикеров: гирлянда, мишура, ёлка и подарки!", "Assembling a holiday scene: garland, tinsel, tree & gifts!")
            : T("И на десерт — стикеры, гирлянды и новогодний утёнок!", "And the cherry on top — stickers, garlands & Santa duck!");
        Say("7", capIntro);
        Fade(IsYouTube ? 8 : 5, IsYouTube ? 36 : 10);

        void PlaceSticker(StickerKind kind, double x, double y, int sizePx, int moveTicks, int holdAfter, string? sound = "stamp")
        {
            var pt = new Point(x, y);
            if (moveTicks > 0) Move(pt, moveTicks);
            else _pointer = pt;
            Current.History.Apply(Current.State.AddDrawing(new DrawnSticker(kind, ParkPage.Pixel(pt), sizePx)));
            if (sound != null) Cue(sound);
            Refresh();
            if (holdAfter > 0) Show(holdAfter);
        }

        // 1. Chain seamless glowing garland symmetrically across the entire top edge
        if (IsYouTube) Say(null, T("Гирлянда стыкуется в единую светящуюся ленту", "Garland segments snap cleanly into one glowing chain"));
        const int garlandSize = 230;
        var garlandStep = garlandSize * 0.92 / Scale;
        const int gCount = 8;
        var gxStart = (Width - (gCount - 1) * garlandStep) / 2.0;
        for (var i = 0; i < gCount; i++)
        {
            PlaceSticker(StickerKind.Garland, gxStart + i * garlandStep, 146, garlandSize, IsYouTube ? 4 : 2, IsYouTube ? 3 : 1, i % 2 == 0 ? "snap" : "stamp");
        }
        if (IsYouTube) Show(16);

        // 2. Shimmering tinsel garland centered cleanly beneath the lights
        if (IsYouTube) Say(null, T("Добавляем пушистую мишуру", "Draping shimmering holiday tinsel"));
        const int tinselSize = 210;
        var tinselStep = tinselSize * 0.90 / Scale;
        const int tCount = 6;
        var txStart = (Width - (tCount - 1) * tinselStep) / 2.0;
        for (var i = 0; i < tCount; i++)
        {
            PlaceSticker(StickerKind.Tinsel, txStart + i * tinselStep, 224, tinselSize, IsYouTube ? 4 : 2, IsYouTube ? 3 : 1, i % 2 == 0 ? "snap" : "stamp");
        }
        if (IsYouTube) Show(16);

        // 3. Lush Christmas tree right in the heart of the scene
        if (IsYouTube) Say(null, T("В центр — пушистую новогоднюю ёлку", "Right in the center — a festive Christmas tree"));
        PlaceSticker(StickerKind.Tree, 540, 445, 390, IsYouTube ? 12 : 6, IsYouTube ? 22 : 6);

        // 4. Colorful gift boxes arranged under the tree
        if (IsYouTube) Say(null, T("Под ёлку — подарки", "Presents stacked neatly under the tree"));
        PlaceSticker(StickerKind.Gift, 395, 530, 150, IsYouTube ? 8 : 4, IsYouTube ? 8 : 2);
        PlaceSticker(StickerKind.Gift, 480, 555, 130, IsYouTube ? 7 : 3, IsYouTube ? 8 : 2);
        PlaceSticker(StickerKind.Gift, 612, 545, 145, IsYouTube ? 7 : 3, IsYouTube ? 14 : 3);

        // 5. Snowflakes & golden sparkles framing the winter night (clear of greeting text!)
        if (IsYouTube) Say(null, T("Немного снежинок и звёздочек для уюта", "A sprinkle of snowflakes and sparkles"));
        (StickerKind Kind, double X, double Y, int Size)[] accents =
        [
            (StickerKind.Snowflake, 175, 330, 115),
            (StickerKind.Sparkles, 325, 355, 105),
            (StickerKind.Snowflake, 1125, 315, 120),
            (StickerKind.Sparkles, 1020, 415, 105),
            (StickerKind.Snowflake, 235, 510, 95),
            (StickerKind.Snowflake, 1085, 520, 105),
        ];
        foreach (var (k, ax, ay, sz) in accents)
        {
            PlaceSticker(k, ax, ay, sz, IsYouTube ? 5 : 2, IsYouTube ? 4 : 1);
        }

        // 6. Final grand chord — Santa Duckling right beside the tree!
        var capDuck = T("И финальный аккорд — утёнок в новогодней шапке!", "And the final accent — the duckling in a Santa hat!");
        Say("7", capDuck);
        if (IsYouTube) Show(16);
        PlaceSticker(StickerKind.SantaDuck, 800, 485, 255, IsYouTube ? 14 : 7, IsYouTube ? 18 : 6, "done");

        // Festive greeting text placed in clean open dark sky above the Santa duckling
        var greeting = T("С Новым годом!", "Happy Holidays!");
        Current.History.Apply(Current.State.AddDrawing(
            new DrawnText(greeting, ParkPage.Pixel(new Point(718, 294)), TextFont.Sans, 54, new StrokeColor(0xFF, 0xD5, 0x4F), Bold: true)));
        _overlay.Toolbar.Visibility = Visibility.Hidden;
        _pointerVisible = false;
        Refresh();
        Cue("done");
        Say(null, T("С Новым годом! Готово к отправке одним Ctrl+V", "Happy Holidays! Ready to paste anywhere with Ctrl+V"));
        Fade(IsYouTube ? 8 : 5, IsYouTube ? 84 : 34);
    }

    // =========================================================================
    // OUTRO
    // =========================================================================

    private void Outro(Intro intro)
    {
        Say(null, null);
        _strip = null;
        _pointerVisible = false;
        var logo = intro.Settled(_snowPhase);
        _scene = _scenes.Outro(logo, 0, festive: true);
        Fade(IsYouTube ? 10 : 6, 4);

        for (var i = 1; i <= 8; i++)
        {
            _snowPhase += 1;
            _scene = _scenes.Outro(intro.Settled(_snowPhase), Smooth(i / 8.0), festive: true);
            Show(1);
        }

        if (IsYouTube)
        {
            for (var i = 0; i < 96; i++)
            {
                _snowPhase += 1;
                _scene = _scenes.Outro(intro.Settled(_snowPhase), 1, festive: true);
                Show(1);
            }
        }
        else
        {
            // Static hold keeps GIF crisp & compact
            _scene = _scenes.Outro(intro.Settled(_snowPhase), 1, festive: true);
            Show(56);
        }
    }

    private void ChapterCard(string badge, string title, string subtitle)
    {
        Say(null, null);
        _strip = null;
        _pointerVisible = false;
        Cue("swoosh");

        // Fade in
        var from = _shown!;
        for (var i = 1; i <= 10; i++)
        {
            _snowPhase += 1;
            var t = Smooth(i / 10.0);
            var card = _scenes.ChapterCard(badge, title, subtitle, t, _snowPhase);
            Emit(Draw(dc =>
            {
                dc.DrawImage(from, Bounds);
                dc.PushOpacity(t);
                dc.DrawImage(card, Bounds);
                dc.Pop();
            }), 1, fade: true);
        }

        // Generous hold with gently falling snow (~3.4 s -> plenty of time to read)
        const int hold = 84;
        for (var i = 0; i < hold; i++)
        {
            _snowPhase += 1;
            Emit(_scenes.ChapterCard(badge, title, subtitle, 1.0, _snowPhase), 1);
        }
    }

    // =========================================================================
    // Hand & Overlay choreography helpers
    // =========================================================================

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
        Fade(IsYouTube ? 8 : 5, IsYouTube ? 26 : 12);
    }

    private void Press(string key, string caption, string method)
    {
        Say(key, caption);
        Invoke(method);
        Refresh();
        Fade(3, IsYouTube ? 18 : 6);
    }

    private void DragMark(Rect area, MarkShape shape)
    {
        Move(area.TopLeft, IsYouTube ? 12 : 7);
        _overlay.Toolbar.Visibility = Visibility.Hidden;
        var steps = IsYouTube ? 14 : 9;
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
        Cue("draw");
        Invoke("OpenEditor", Current.State.Marks.Count - 1, true);
        Refresh();
    }

    private void Lasso(IReadOnlyList<Point> points)
    {
        Move(points[0], IsYouTube ? 11 : 7);
        Invoke("OnLassoClick", ParkPage.Pixel(points[0]), 1);
        var segSteps = IsYouTube ? 5 : 3;
        foreach (var point in points.Skip(1).Append(points[0]))
        {
            var from = _pointer;
            for (var i = 1; i <= segSteps; i++)
            {
                _pointer = Between(from, point, Smooth((double)i / segSteps));
                Invoke("ShowLasso", ParkPage.Pixel(_pointer));
                Refresh();
                Show(1);
            }
            if (point == points[0]) Show(IsYouTube ? 8 : 4);
            Invoke("OnLassoClick", ParkPage.Pixel(point), 1);
            Refresh();
            Show(IsYouTube ? 2 : 1);
        }
        Cue("draw");
    }

    private void Pin(Point point)
    {
        Move(point, 12);
        var at = ParkPage.Pixel(point);
        Current.History.Apply(Current.State.AddMark(new PixelRect(at.X, at.Y, 0, 0)));
        Cue("stamp");
        Invoke("OpenEditor", Current.State.Marks.Count - 1, true);
        Refresh();
    }

    private void Type(string comment)
    {
        Show(IsYouTube ? 3 : 2);
        var step = IsYouTube ? 1 : 2;
        for (var length = step; length <= comment.Length; length += step)
        {
            var curLen = Math.Min(length, comment.Length);
            _overlay.CommentBox.Text = comment[..curLen];
            _overlay.CommentBox.CaretIndex = curLen;
            Refresh();
            var position = _overlay.CommentBox.GetRectFromCharacterIndex(curLen);
            var caret = _overlay.CommentBox.TransformToAncestor(_overlay.Root).TransformBounds(position);
            _caret = new Rect(caret.X, caret.Y, 1.5, caret.Height);
            Show(curLen == comment.Length ? (IsYouTube ? 18 : 8) : 1);
        }
        _caret = null;
        Invoke("CommitEditor");
        Cue("snap");
        Refresh();
        Fade(3, IsYouTube ? 12 : 5);
    }

    private void Redact()
    {
        var stroke = ParkPage.HideAddress;
        Move(ParkPage.Address.TopLeft, IsYouTube ? 11 : 7);
        _overlay.Toolbar.Visibility = Visibility.Hidden;
        var steps = IsYouTube ? 14 : 9;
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
        Cue("draw");
        _overlay.MarkTool.IsChecked = true;
        Invoke("RefreshControls");
        Refresh();
        Fade(3, IsYouTube ? 22 : 8);
    }

    private void BlurStrength()
    {
        Say(null, T("Силу размытия меняет ползунок или колесо мыши", "Adjust blur strength with the slider or mouse wheel"));
        _cross = false;
        Move(CenterOf(_overlay.BlurSlider), 12);
        foreach (var level in new[] { 6, 8, 10, 7, 4, 2, 4 })
        {
            _overlay.BlurSlider.Value = level;
            Refresh();
            Show(5);
        }
        Show(16);
    }

    private void SaveToDisk()
    {
        Say(null, T("Сохранение на диск: без заметок или с заметками на картинке", "Save to disk: clean image or with notes printed on it"));
        Move(CenterOf(_overlay.SaveButton), 10);
        var overlay = _scene;
        var corner = _overlay.SaveButton.TransformToAncestor(_overlay.Root).Transform(new Point(0, _overlay.SaveButton.ActualHeight + 4));
        _scene = _scenes.WithMenu(overlay, corner, -1);
        Show(14);
        var choice = new Point(corner.X + 110, corner.Y + 54);
        Move(choice, 6, () => _scenes.WithMenu(overlay, corner, 1));
        Show(12);

        _overlay.ShowToast(L.SavedTo(@"D:\" + T("Снимки", "Shots") + @"\ScreenChick A.png"));
        Cue("done");
        Refresh();
        _cross = true;
        Fade(3, 22);
        Say(null, T("Заметки аккуратно размещаются прямо на снимке", "Notes sit cleanly right beside their marks"));
        var saved = ShotRenderer.RenderWithComments(Current, 0);
        var behind = _scene;
        _pointerVisible = false;
        for (var i = 1; i <= 8; i++) { _scene = Scenes.Photo(behind, saved, Smooth(i / 8.0)); Show(1); }
        Show(56);
        _overlay.Toast.Visibility = Visibility.Collapsed;
        Refresh();
        _pointerVisible = true;
        Fade(6, 6);
    }

    private Point CenterOf(FrameworkElement element) =>
        element.TransformToAncestor(_overlay.Root).Transform(new Point(element.ActualWidth / 2, element.ActualHeight / 2));

    // =========================================================================
    // Frame composition & subtitles
    // =========================================================================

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

        var fontSize = IsYouTube ? 23.0 : 21.0;
        var text = Text(_caption, fontSize, White, FontWeights.SemiBold);
        var key = _key == null ? null : Text(_key, IsYouTube ? 20.0 : 19.0, Ink, FontWeights.Bold);
        var keyWidth = key == null ? 0 : key.Width + 26;
        var maxTextWidth = Width - 96 - keyWidth - (key == null ? 0 : 14);
        if (text.Width > maxTextWidth) text.MaxTextWidth = maxTextWidth;

        var height = Math.Max(52, text.Height + 20);
        var width = Math.Min(Width - 40, keyWidth + (key == null ? 0 : 14) + text.Width + 44);
        var y = _captionOnTop ? 8 : Height - height - 10;
        var pill = new Rect((Width - width) / 2, y, width, height);

        // High-contrast frosted dark subtitle bar with subtle warm golden border
        dc.DrawRoundedRectangle(Solid(0x16, 0x18, 0x20, 0xEA), Stroke(Solid(0xFF, 0xC4, 0x00, 0x66), 1.6), pill, 14, 14);
        var x = pill.X + 22;
        if (key != null)
        {
            var badgeY = pill.Y + (pill.Height - 34) / 2;
            dc.DrawRoundedRectangle(Yellow, null, new Rect(x, badgeY, keyWidth, 34), 8, 8);
            dc.DrawText(key, new Point(x + 13, badgeY + (34 - key.Height) / 2));
            x += keyWidth + 14;
        }
        dc.DrawText(text, new Point(x, pill.Y + (pill.Height - text.Height) / 2));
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
