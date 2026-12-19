using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static ScreenChick.Tests.Demo.Stage;

namespace ScreenChick.Tests.Demo;

/// <summary>
/// The places shots get pasted into. They are made up, but the pictures and texts in them are exactly
/// what the app pastes: its own final images, message and terminal line.
/// </summary>
internal sealed class Scenes(bool english)
{
    private const double ChatLeft = 48, ChatRight = 1040;
    private const double Padding = 18;

    public static readonly Point Send = new(ChatRight - 34, 664);
    public static readonly Point ChatField = new(360, 664);
    public static readonly Point Prompt = new(300, 360);

    private string T(string russian, string other) => english ? other : russian;

    public string Reply => T(
        "Вижу оба снимка и все 5 заметок. Начинаю с A1: делаю кнопку ярче.",
        "I can see both shots and all 5 notes. Starting with A1: a brighter button.");

    public string[] TerminalReply =>
    [
        T("Вижу оба снимка и все 5 заметок:", "I can see both shots and all 5 notes:"),
        T("  A1  кнопка записи: сделаю ярче", "  A1  the sign-up button: making it brighter"),
        T("  A2  утята: увеличу", "  A2  the ducklings: making them bigger"),
        T("  A3  пруд на карте: добавлю подпись", "  A3  the pond on the map: adding a label"),
        T("  A4  «утак»: исправлю на «уток»", "  A4  “dukcs”: changing it to “ducks”"),
        T("  B1  скворечник: перенесу на 14:00", "  B1  the birdhouse: moving it to 14:00"),
    ];

    /// <summary>The field grows as pictures and text land in it; sending moves them into the conversation.</summary>
    public BitmapSource Chat(
        IReadOnlyList<BitmapSource> images, string message, IReadOnlyList<double> imagesIn, double textIn,
        double sent = 0, double replyIn = 0, int replyLength = int.MaxValue) => Draw(dc =>
    {
        dc.DrawRectangle(Backdrop, null, Bounds);
        dc.DrawRectangle(White, null, new Rect(0, 0, Width, 56));
        dc.DrawLine(Line, new Point(0, 56), new Point(Width, 56));
        dc.DrawText(Text(T("Чат с ИИ-ассистентом", "AI assistant chat"), 21, Ink, FontWeights.SemiBold), new Point(ChatLeft, 13));

        var question = Text(T("Что поправить на странице парка?", "What should be fixed on the park page?"), 18, Ink);
        Bubble(dc, new Rect(ChatLeft, 72, question.Width + 36, question.Height + 22), White, 1);
        dc.DrawText(question, new Point(ChatLeft + 18, 83));

        var text = Message(message, 560);
        const double sentHeight = 196;
        var widths = images.Select(i => sentHeight * i.PixelWidth / i.PixelHeight).ToList();
        var bubble = new Rect(0, 132, Math.Max(widths.Sum() + 12 * (images.Count - 1), text.Width) + 2 * Padding, Padding + sentHeight + 12 + text.Height + Padding);
        bubble.X = ChatRight - bubble.Width;

        if (sent > 0)
        {
            dc.PushOpacity(sent);
            dc.PushTransform(new TranslateTransform(0, 40 * (1 - sent)));
            Bubble(dc, bubble, Solid(0xFF, 0xF1, 0xC4), 1);
            var x = bubble.X + Padding;
            for (var i = 0; i < images.Count; i++)
            {
                Picture(dc, images[i], new Rect(x, bubble.Y + Padding, widths[i], sentHeight));
                x += widths[i] + 12;
            }
            dc.DrawText(text, new Point(bubble.X + Padding, bubble.Y + Padding + sentHeight + 12));
            dc.Pop();
            dc.Pop();
        }

        if (replyIn > 0)
        {
            var reply = Text(Reply[..Math.Min(Reply.Length, replyLength)], 19, Ink, FontWeights.SemiBold);
            reply.MaxTextWidth = 290;
            var full = Text(Reply, 19, Ink, FontWeights.SemiBold);
            full.MaxTextWidth = 290;
            dc.PushOpacity(replyIn);
            var at = new Rect(ChatLeft, bubble.Bottom - full.Height - 24, full.Width + 36, full.Height + 24);
            if (at.Right > bubble.X - 14) at.X = ChatLeft;
            Bubble(dc, at, White, 1);
            dc.DrawText(reply, new Point(at.X + 18, at.Y + 12));
            dc.Pop();
        }

        DrawField(dc, images, message, imagesIn, textIn);
    });

    private void DrawField(DrawingContext dc, IReadOnlyList<BitmapSource> images, string message, IReadOnlyList<double> imagesIn, double textIn)
    {
        const double bottom = 696, emptyHeight = 64, imageHeight = 232;
        var text = Message(message, ChatRight - ChatLeft - 2 * Padding - 60);
        var height = emptyHeight + (Padding + imageHeight + Padding - emptyHeight) * imagesIn[0] + (text.Height + Padding) * textIn;
        var field = new Rect(ChatLeft, bottom - height, ChatRight - ChatLeft, height);

        dc.DrawRoundedRectangle(White, Line, field, 20, 20);
        dc.PushClip(new RectangleGeometry(field, 20, 20));
        dc.PushOpacity(1 - imagesIn[0]);
        dc.DrawText(Text(T("Напишите сообщение…", "Write a message…"), 18, Faint), new Point(ChatLeft + Padding, bottom - emptyHeight + 20));
        dc.Pop();

        var x = ChatLeft + Padding;
        for (var i = 0; i < images.Count; i++)
        {
            var slot = new Rect(x, field.Y + Padding, imageHeight * images[i].PixelWidth / images[i].PixelHeight, imageHeight);
            dc.PushOpacity(imagesIn[i]);
            Picture(dc, images[i], slot);
            dc.Pop();
            x += slot.Width + 12;
        }
        dc.PushOpacity(textIn);
        dc.DrawText(text, new Point(ChatLeft + Padding, field.Y + Padding + imageHeight + 12));
        dc.Pop();
        dc.Pop();

        dc.DrawEllipse(Yellow, null, Send, 21, 21);
        Centered(dc, Text("↑", 22, Ink, FontWeights.Bold), Send.X, Send.Y - 16);
    }

    private static FormattedText Message(string message, double width)
    {
        var text = Text(message, 17, Ink);
        text.MaxTextWidth = width;
        text.LineHeight = 22;
        return text;
    }

    private static void Bubble(DrawingContext dc, Rect bubble, Brush fill, double opacity)
    {
        dc.PushOpacity(opacity);
        dc.DrawRoundedRectangle(fill, Line, bubble, 18, 18);
        dc.Pop();
    }

    private static void Picture(DrawingContext dc, BitmapSource image, Rect slot)
    {
        dc.PushClip(new RectangleGeometry(slot, 3, 3));
        dc.DrawImage(image, slot);
        dc.Pop();
        dc.DrawRoundedRectangle(null, Line, slot, 3, 3);
    }

    /// <summary>The line is the app's own. Claude Code shows the paths in it as [Image #1], [Image #2].</summary>
    public BitmapSource Terminal(string line, double lineIn, bool sent, int replyLines, int lastLineLength = int.MaxValue) => Draw(dc =>
    {
        const string mono = "Consolas";
        dc.DrawRectangle(Solid(0x2B, 0x3A, 0x42), null, Bounds);
        var window = new Rect(40, 34, 1016, 612);
        dc.DrawRoundedRectangle(Solid(0x12, 0x14, 0x18), null, window, 12, 12);
        dc.DrawRoundedRectangle(Solid(0x2A, 0x2D, 0x33), null, new Rect(window.X, window.Y, window.Width, 42), 12, 12);
        dc.DrawRectangle(Solid(0x2A, 0x2D, 0x33), null, new Rect(window.X, window.Y + 22, window.Width, 20));
        dc.DrawText(Text(T("Консоль: ИИ-агент", "Console: AI agent"), 17, Solid(0xE8, 0xEA, 0xED), FontWeights.SemiBold), new Point(window.X + 20, window.Y + 9));

        var light = Solid(0xE8, 0xEA, 0xED);
        var dim = Solid(0x8A, 0x90, 0x99);
        var left = window.X + 26;
        var text = Text(line, 23, light, font: mono);
        text.MaxTextWidth = window.Width - 90;
        text.LineHeight = 31;
        foreach (var token in new[] { "[Image #1]", "[Image #2]" })
        {
            var at = line.IndexOf(token, StringComparison.Ordinal);
            if (at < 0) continue;
            text.SetForegroundBrush(Yellow, at, token.Length);
            text.SetFontWeight(FontWeights.Bold, at, token.Length);
        }

        var y = window.Y + 62;
        if (sent)
        {
            dc.DrawRoundedRectangle(Solid(0x2A, 0x2D, 0x33), null, new Rect(left - 8, y - 6, window.Width - 36, text.Height + 12), 6, 6);
            dc.DrawText(Text(">", 23, dim, font: mono), new Point(left, y));
            dc.DrawText(text, new Point(left + 28, y));
            y += text.Height + 20;
            dc.DrawText(Text(T("⎿ [Image #1] снимок A    ⎿ [Image #2] снимок B", "⎿ [Image #1] shot A    ⎿ [Image #2] shot B"), 20, dim, font: mono), new Point(left + 28, y));
            y += 42;
            for (var i = 0; i < Math.Min(replyLines, TerminalReply.Length); i++)
            {
                var reply = TerminalReply[i];
                if (i == replyLines - 1) reply = reply[..Math.Min(reply.Length, lastLineLength)];
                if (i == 0) dc.DrawEllipse(Solid(0x57, 0xC7, 0x84), null, new Point(left + 6, y + 15), 6, 6);
                dc.DrawText(Text(reply, 23, i == 0 ? light : Solid(0x9B, 0xE3, 0xB5), font: mono), new Point(left + 28, y));
                y += 34;
            }
            y = window.Bottom - 72;
        }

        var boxHeight = sent ? 48 : 48 + (text.Height - 31) * lineIn;
        dc.DrawLine(Stroke(Solid(0x4A, 0x4F, 0x57), 1.5), new Point(left - 8, y), new Point(window.Right - 18, y));
        dc.DrawLine(Stroke(Solid(0x4A, 0x4F, 0x57), 1.5), new Point(left - 8, y + boxHeight), new Point(window.Right - 18, y + boxHeight));
        dc.DrawText(Text(">", 23, light, font: mono), new Point(left, y + 11));
        if (!sent && lineIn > 0)
        {
            dc.PushOpacity(lineIn);
            dc.DrawText(text, new Point(left + 28, y + 11));
            dc.Pop();
        }
        else
        {
            dc.DrawRectangle(light, null, new Rect(left + 28, y + 11, 11, 25));
        }
    });

    /// <summary>The picture with comments on it, shown as a printed photo over the dimmed page.</summary>
    public static BitmapSource Photo(BitmapSource behind, BitmapSource photo, double amount) => Draw(dc =>
    {
        dc.DrawImage(behind, Bounds);
        dc.PushOpacity(amount);
        dc.DrawRectangle(Solid(0x12, 0x14, 0x18, 0xB0), null, Bounds);
        dc.Pop();
        var width = 900.0;
        var height = width * photo.PixelHeight / photo.PixelWidth;
        var frame = new Rect((Width - width) / 2, 60 + 60 * (1 - amount), width, height);
        dc.PushOpacity(amount);
        dc.DrawRoundedRectangle(White, null, Rect.Inflate(frame, 12, 12), 8, 8);
        dc.DrawImage(photo, frame);
        dc.Pop();
    });

    /// <summary>A menu can't be drawn outside its window, so this one is drawn by hand where the real one opens.</summary>
    public BitmapSource WithMenu(BitmapSource behind, Point at, int highlighted) => Draw(dc =>
    {
        dc.DrawImage(behind, Bounds);
        var menu = new Rect(at.X, at.Y, 250, 76);
        dc.DrawRectangle(Solid(0xF2, 0xF2, 0xF2), Stroke(Solid(0xA0, 0xA0, 0xA0), 1), menu);
        (string Name, string Key)[] items =
        [
            (Localization.L.SaveClean, "Ctrl+S"), (Localization.L.SaveWithComments, "Ctrl+Shift+S"),
        ];
        for (var i = 0; i < items.Length; i++)
        {
            var row = new Rect(menu.X + 3, menu.Y + 4 + i * 34, menu.Width - 6, 33);
            if (i == highlighted) dc.DrawRectangle(Solid(0xFF, 0xE4, 0x8A), null, row);
            dc.DrawText(Text(items[i].Name, 15, Ink), new Point(row.X + 14, row.Y + 6));
            var key = Text(items[i].Key, 14, Muted);
            dc.DrawText(key, new Point(row.Right - key.Width - 12, row.Y + 7));
        }
    });

    /// <summary>The settings window is taller than the stage at a readable size, so the view slides down it.</summary>
    public BitmapSource Settings(BitmapSource window, double slide) => Draw(dc =>
    {
        dc.DrawRectangle(Solid(0x16, 0x20, 0x36), null, Bounds);
        const double width = 620, viewHeight = 628;
        var height = width * window.PixelHeight / window.PixelWidth;
        var view = new Rect((Width - width) / 2, 16, width, viewHeight);
        dc.DrawRoundedRectangle(Solid(0x20, 0x22, 0x2A), Stroke(Solid(0xFF, 0xC4, 0x00, 0x55), 2), Rect.Inflate(view, 8, 6), 14, 14);
        dc.PushClip(new RectangleGeometry(view, 10, 10));
        var travel = Math.Max(0, height - viewHeight);
        dc.DrawImage(window, new Rect(view.X, view.Y - travel * slide, width, height));
        dc.Pop();
    });

    /// <summary>A clean festive problem/chapter title card used in the extended YouTube video.</summary>
    public BitmapSource ChapterCard(string badge, string title, string subtitle, double amount, double snowPhase) => Draw(dc =>
    {
        Intro.DrawFestiveBackdrop(dc, snowPhase);

        // Centered frosted winter card
        var card = new Rect(150, 185, Width - 300, 340);
        dc.PushOpacity(amount);
        dc.PushTransform(new TranslateTransform(0, 26 * (1 - amount)));

        dc.DrawRoundedRectangle(Solid(0x14, 0x1B, 0x2D, 0xD8), Stroke(Solid(0xFF, 0xC4, 0x00, 0x70), 2.0), card, 24, 24);

        // Badge pill
        var badgeText = Text(badge.ToUpperInvariant(), 18, Ink, FontWeights.Bold);
        var pillW = badgeText.Width + 36;
        var pill = new Rect((Width - pillW) / 2, card.Y + 40, pillW, 38);
        dc.DrawRoundedRectangle(Yellow, null, pill, 19, 19);
        Centered(dc, badgeText, Width / 2.0, pill.Y + 7);

        // Main headline (wraps neatly)
        var titleText = Text(title, 38, White, FontWeights.Bold);
        titleText.MaxTextWidth = card.Width - 110;
        titleText.TextAlignment = TextAlignment.Center;
        titleText.LineHeight = 48;
        dc.DrawText(titleText, new Point(card.X + 55, card.Y + 106));

        // Supporting detail line
        var subText = Text(subtitle, 22, Solid(0xCE, 0xDC, 0xEE));
        subText.MaxTextWidth = card.Width - 130;
        subText.TextAlignment = TextAlignment.Center;
        subText.LineHeight = 32;
        dc.DrawText(subText, new Point(card.X + 65, card.Y + 106 + titleText.Height + 22));

        dc.Pop();
        dc.Pop();
    });

    public BitmapSource Outro(BitmapSource logoFrame, double amount, bool festive = true) => Draw(dc =>
    {
        dc.DrawImage(logoFrame, Bounds);
        dc.PushOpacity(amount);
        var line1 = festive
            ? T("С Новым годом! · Бесплатно · Открытый код · Windows 10 и 11", "Happy Holidays! · Free · Open source · Windows 10 and 11")
            : T("Бесплатно · Открытый код · Windows 10 и 11", "Free · Open source · Windows 10 and 11");
        Centered(dc, Text(line1, 26, White, FontWeights.SemiBold), Width / 2.0, 514);
        Centered(dc, Text("github.com/EvgLans/ScreenChick", 28, Yellow, FontWeights.SemiBold), Width / 2.0, 562);
        dc.Pop();
    });

    /// <summary>The part of a chat or terminal worth showing on its own, without the empty space kept for the strip.</summary>
    public static BitmapSource Part(BitmapSource scene, Rect part)
    {
        var cropped = new CroppedBitmap(scene, new Int32Rect(
            (int)(part.X * Scale), (int)(part.Y * Scale), (int)(part.Width * Scale), (int)(part.Height * Scale)));
        cropped.Freeze();
        return cropped;
    }

    public static string DocsFolder()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "docs", "banner.png"))) folder = folder.Parent!;
        return Path.Combine(folder.FullName, "docs");
    }
}
