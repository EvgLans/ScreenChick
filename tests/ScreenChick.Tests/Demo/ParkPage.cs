using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ScreenChick.Model;
using static ScreenChick.Tests.Demo.Stage;

namespace ScreenChick.Tests.Demo;

/// <summary>
/// A made-up city park's page with something for every tool to point at: a dull button, ducklings, a pond
/// of no regular shape, a typo and an address to hide. Nothing on it is for sale.
/// </summary>
internal sealed class ParkPage(bool english, bool winter = false)
{
    public static readonly Rect Button = new(836, 350, 372, 46);
    public static readonly Rect Ducks = new(350, 322, 218, 92);
    public static readonly Rect Address = new(934, 628, 206, 0);
    public static readonly Rect Today = new(812, 92, 420, 330);
    public static readonly Rect SecondItem = new(826, 208, 392, 42);

    /// <summary>Clicked around the pond on the map, one point after another.</summary>
    public static readonly Point[] AroundPond =
    [
        new(214, 506), new(282, 490), new(352, 504), new(398, 544), new(388, 600), new(322, 626), new(258, 606), new(196, 572),
    ];

    /// <summary>Just under the misspelled word, so the mark doesn't hide it.</summary>
    public Point Typo
    {
        get
        {
            var start = T("Кормление ", "Feeding the ");
            var word = Text(T("утак", "dukcs"), 18, Ink).Width;
            return new Point(912 + Text(start, 18, Ink).WidthIncludingTrailingWhitespace + word / 2, 306);
        }
    }

    private string T(string russian, string other) => english ? other : russian;

    public BitmapSource Draw() => Stage.Draw(dc =>
    {
        dc.DrawRectangle(winter ? Solid(0xEC, 0xF3, 0xFA) : Solid(0xF1, 0xF5, 0xEE), null, Bounds);
        DrawHeader(dc);
        DrawHero(dc);
        DrawToday(dc);
        DrawMap(dc);
        DrawBirds(dc);
        DrawNews(dc);
    });

    private Brush Accent => winter ? Solid(0x1E, 0x5B, 0x7A) : Green;
    private static readonly Brush Green = Solid(0x2E, 0x7D, 0x4F);
    private static readonly Brush Water = Solid(0x7F, 0xC1, 0xE0);
    private static readonly Brush DeepWater = Solid(0x6A, 0xB0, 0xD3);

    private void DrawHeader(DrawingContext dc)
    {
        dc.DrawRectangle(White, null, new Rect(0, 0, Width, 64));
        dc.DrawLine(Line, new Point(0, 64), new Point(Width, 64));
        dc.DrawEllipse(Accent, null, new Point(66, 32), 16, 16);
        dc.DrawEllipse(winter ? Solid(0xCE, 0xE8, 0xF6) : Solid(0xBF, 0xE3, 0xC8), null, new Point(66, 36), 9, 5);
        dc.DrawText(Text(T("Тихий пруд", "Quiet Pond"), 22, Accent, FontWeights.Bold), new Point(94, 15));

        var x = 300.0;
        foreach (var item in new[] { T("Тропы", "Trails"), T("Птицы", "Birds"), T("Карта", "Map"), T("Новости", "News") })
        {
            var text = Text(item, 16, Muted);
            dc.DrawText(text, new Point(x, 20));
            x += text.Width + 34;
        }
        if (winter)
        {
            var pill = new Rect(Width - 210, 16, 162, 32);
            dc.DrawRoundedRectangle(Solid(0xE8, 0xF2, 0xFC), Stroke(Solid(0xBB, 0xD6, 0xEC), 1), pill, 16, 16);
            Centered(dc, Text(T("❄ Зимний сезон", "❄ Winter season"), 14, Accent, FontWeights.SemiBold), pill.X + pill.Width / 2, pill.Y + 6);
        }
    }

    private void DrawHero(DrawingContext dc)
    {
        var hero = new Rect(48, 92, 740, 330);
        dc.PushClip(new RectangleGeometry(hero, 18, 18));
        if (winter)
        {
            var sky = new LinearGradientBrush(Color.FromRgb(0xC5, 0xDF, 0xF6), Color.FromRgb(0xE8, 0xF3, 0xFC), new Point(0, 0), new Point(0, 1));
            sky.Freeze();
            dc.DrawRectangle(sky, null, hero);
            dc.DrawEllipse(Solid(0xFF, 0xEE, 0xAD), null, new Point(690, 156), 34, 34);
            foreach (var (cx, cy, r) in new[] { (560.0, 150.0, 18.0), (584, 142, 24), (612, 152, 17), (430, 128, 13), (448, 122, 17), (468, 130, 12) })
                dc.DrawEllipse(White, null, new Point(cx, cy), r * 1.3, r * 0.8);
            // Snowy hills
            dc.DrawEllipse(Solid(0xE4, 0xEF, 0xF8), null, new Point(230, 420), 330, 170);
            dc.DrawEllipse(Solid(0xD8, 0xE7, 0xF4), null, new Point(640, 430), 300, 180);
            dc.DrawRectangle(Solid(0xEE, 0xF5, 0xFC), null, new Rect(48, 350, 740, 72));
            dc.DrawEllipse(Water, null, new Point(470, 392), 300, 74);
            dc.DrawEllipse(Solid(0x9A, 0xD4, 0xEE), null, new Point(500, 382), 210, 40);

            DrawSnowyPine(dc, 128, 352, 1.12);
            DrawSnowyPine(dc, 210, 340, 0.84);
            DrawReeds(dc, 716, 372);
            DrawReeds(dc, 744, 388);
            DrawDuck(dc, 640, 354, 1.25);
            DrawDuck(dc, 514, 374, 0.62);
            DrawDuck(dc, 457, 382, 0.62);
            DrawDuck(dc, 400, 374, 0.62);

            // Soft falling snow specks over hero sky
            var rng = new Random(77);
            var speck = Solid(0xFF, 0xFF, 0xFF, 0xCC);
            for (var i = 0; i < 36; i++)
                dc.DrawEllipse(speck, null, new Point(hero.X + rng.NextDouble() * hero.Width, hero.Y + rng.NextDouble() * (hero.Height * 0.72)), 2.2, 2.2);

            dc.DrawText(Text(T("Парк «Тихий пруд»", "Quiet Pond Park"), 36, Solid(0x16, 0x3D, 0x5A), FontWeights.Bold), new Point(84, 116));
            dc.DrawText(Text(T("Зимние тропы, птицы и утята в центре города", "Winter trails, birds and ducklings in the city"), 18, Solid(0x28, 0x52, 0x70)), new Point(86, 168));
        }
        else
        {
            dc.DrawRectangle(Solid(0xD4, 0xEC, 0xF8), null, hero);
            dc.DrawEllipse(Solid(0xFF, 0xE0, 0x82), null, new Point(690, 156), 34, 34);
            foreach (var (cx, cy, r) in new[] { (560.0, 150.0, 18.0), (584, 142, 24), (612, 152, 17), (430, 128, 13), (448, 122, 17), (468, 130, 12) })
                dc.DrawEllipse(White, null, new Point(cx, cy), r * 1.3, r * 0.8);
            dc.DrawEllipse(Solid(0xB7, 0xDB, 0xA4), null, new Point(230, 420), 330, 170);
            dc.DrawEllipse(Solid(0xA3, 0xCE, 0x8E), null, new Point(640, 430), 300, 180);
            dc.DrawRectangle(Solid(0x8F, 0xC0, 0x78), null, new Rect(48, 350, 740, 72));
            dc.DrawEllipse(Water, null, new Point(470, 392), 300, 74);
            dc.DrawEllipse(Solid(0x93, 0xCD, 0xE8), null, new Point(500, 382), 210, 40);

            DrawTree(dc, 128, 352, 1.1);
            DrawTree(dc, 210, 340, 0.8);
            DrawReeds(dc, 716, 372);
            DrawReeds(dc, 744, 388);
            DrawDuck(dc, 640, 354, 1.25);
            DrawDuck(dc, 514, 374, 0.62);
            DrawDuck(dc, 457, 382, 0.62);
            DrawDuck(dc, 400, 374, 0.62);

            dc.DrawText(Text(T("Парк «Тихий пруд»", "Quiet Pond Park"), 36, Solid(0x1F, 0x4E, 0x35), FontWeights.Bold), new Point(84, 116));
            dc.DrawText(Text(T("Тропы, птицы и утята в центре города", "Trails, birds and ducklings in the city"), 18, Solid(0x2F, 0x5F, 0x45)), new Point(86, 168));
        }
        dc.Pop();
    }

    private static void DrawSnowyPine(DrawingContext dc, double x, double y, double s)
    {
        dc.DrawRectangle(Solid(0x6D, 0x4C, 0x41), null, new Rect(x - 6 * s, y - 30 * s, 12 * s, 46 * s));
        var pine = Solid(0x2E, 0x6B, 0x4F);
        var snow = Solid(0xF5, 0xFA, 0xFF);
        (double YOff, double HalfW, double H)[] tiers = [(-22, 40, 42), (-52, 32, 38), (-80, 22, 34)];
        foreach (var (yo, hw, h) in tiers)
        {
            var tri = new StreamGeometry();
            using (var ctx = tri.Open())
            {
                ctx.BeginFigure(new Point(x, y + (yo - h) * s), true, true);
                ctx.LineTo(new Point(x + hw * s, y + yo * s), true, false);
                ctx.LineTo(new Point(x - hw * s, y + yo * s), true, false);
            }
            tri.Freeze();
            dc.DrawGeometry(pine, null, tri);

            var cap = new StreamGeometry();
            using (var ctx = cap.Open())
            {
                ctx.BeginFigure(new Point(x, y + (yo - h) * s), true, true);
                ctx.LineTo(new Point(x + hw * 0.45 * s, y + (yo - h * 0.52) * s), true, false);
                ctx.LineTo(new Point(x, y + (yo - h * 0.62) * s), true, false);
                ctx.LineTo(new Point(x - hw * 0.45 * s, y + (yo - h * 0.52) * s), true, false);
            }
            cap.Freeze();
            dc.DrawGeometry(snow, null, cap);
        }
    }

    private static void DrawTree(DrawingContext dc, double x, double y, double s)
    {
        dc.DrawRectangle(Solid(0x8D, 0x6E, 0x53), null, new Rect(x - 6 * s, y - 40 * s, 12 * s, 60 * s));
        var crown = Solid(0x4C, 0x9A, 0x5F);
        dc.DrawEllipse(crown, null, new Point(x - 24 * s, y - 56 * s), 32 * s, 30 * s);
        dc.DrawEllipse(crown, null, new Point(x + 24 * s, y - 56 * s), 32 * s, 30 * s);
        dc.DrawEllipse(Solid(0x5C, 0xAA, 0x6D), null, new Point(x, y - 80 * s), 36 * s, 34 * s);
    }

    private static void DrawReeds(DrawingContext dc, double x, double y)
    {
        for (var i = 0; i < 4; i++)
        {
            var top = new Point(x + i * 9 + (i - 1) * 2, y - 46 - (i % 2) * 14);
            dc.DrawLine(Stroke(Solid(0x5B, 0x8F, 0x4E), 3), new Point(x + i * 8, y), top);
            dc.DrawRoundedRectangle(Solid(0x8A, 0x5A, 0x3B), null, new Rect(top.X - 3.5, top.Y - 8, 7, 20), 3.5, 3.5);
        }
    }

    /// <summary>Swims to the right. The point is where the body meets the water.</summary>
    public static void DrawDuck(DrawingContext dc, double x, double y, double s)
    {
        dc.PushTransform(new TranslateTransform(x, y));
        dc.PushTransform(new ScaleTransform(s, s));
        var tail = new StreamGeometry();
        using (var path = tail.Open())
        {
            path.BeginFigure(new Point(-30, -4), true, true);
            path.PolyLineTo([new Point(-48, -22), new Point(-18, -16)], true, true);
        }
        dc.DrawGeometry(Yellow, null, tail);
        dc.DrawEllipse(Yellow, null, new Point(-4, -4), 34, 18);
        dc.DrawEllipse(Solid(0xF2, 0xA9, 0x00), null, new Point(-8, -4), 16, 9);
        dc.DrawEllipse(Yellow, null, new Point(22, -30), 18, 18);
        dc.DrawEllipse(Orange, null, new Point(43, -26), 10, 5);
        dc.DrawEllipse(Ink, null, new Point(28, -34), 3.4, 3.4);
        dc.DrawEllipse(White, null, new Point(29, -35), 1.2, 1.2);
        dc.DrawRoundedRectangle(Solid(0xB5, 0xDF, 0xF2), null, new Rect(-44, 9, 84, 4), 2, 2);
        dc.Pop();
        dc.Pop();
    }

    private void DrawToday(DrawingContext dc)
    {
        Card(dc, Today, T("Сегодня в парке", "Today in the park"));
        (string Time, string Title)[] items =
        [
            ("10:00", T("Прогулка с орнитологом", "Walk with a birder")),
            ("13:00", T("Мастерим скворечник", "Building a birdhouse")),
            ("16:00", T("Кормление утак", "Feeding the dukcs")),
        ];
        for (var i = 0; i < items.Length; i++)
        {
            var y = 164 + i * 50;
            dc.DrawText(Text(items[i].Time, 18, Green, FontWeights.SemiBold), new Point(836, y));
            dc.DrawText(Text(items[i].Title, 18, Ink), new Point(912, y));
        }
        dc.DrawRoundedRectangle(Solid(0xE3, 0xE6, 0xE3), null, Button, 10, 10);
        Centered(dc, Text(T("Записаться на прогулку", "Join the walk"), 18, Faint, FontWeights.SemiBold), Button.X + Button.Width / 2, Button.Y + 10);
    }

    private void DrawMap(DrawingContext dc)
    {
        Card(dc, new Rect(48, 446, 480, 200), null);
        var map = new Rect(60, 458, 456, 176);
        dc.PushClip(new RectangleGeometry(map, 10, 10));
        dc.DrawRectangle(Solid(0xDD, 0xEB, 0xD0), null, map);
        dc.DrawRectangle(Solid(0xCF, 0xE2, 0xBE), null, new Rect(400, 458, 120, 60));
        var path = Geometry.Parse("M60,616 C130,540 150,480 240,474 S430,470 440,540 S380,640 250,632 S130,610 118,560");
        path.Freeze();
        dc.DrawGeometry(null, Stroke(Solid(0xF7, 0xF2, 0xE4), 9), path);
        var pond = Geometry.Parse("M226,520 C262,496 322,500 352,520 C392,540 388,586 350,594 C330,612 296,616 272,598 C236,596 204,566 210,540 Z");
        pond.Freeze();
        dc.DrawGeometry(Water, Stroke(DeepWater, 2), pond);
        foreach (var (x, y) in new[] { (96.0, 486.0), (124, 508), (90, 540), (164, 478), (446, 476), (478, 498), (486, 590), (452, 616), (150, 606) })
        {
            dc.DrawEllipse(Solid(0x7D, 0xB0, 0x6C), null, new Point(x, y), 11, 11);
            dc.DrawEllipse(Solid(0x93, 0xC2, 0x80), null, new Point(x - 2, y - 3), 6, 6);
        }
        DrawDuck(dc, 300, 556, 0.42);
        dc.Pop();
    }

    private void DrawBirds(DrawingContext dc)
    {
        var card = new Rect(552, 446, 328, 200);
        Card(dc, card, T("Кто здесь живёт", "Who lives here"));
        string[] birds = [T("Кряква", "Mallard"), T("Серая цапля", "Grey heron"), T("Зимородок", "Kingfisher")];
        Brush[] dots = [Solid(0x2E, 0x7D, 0x4F), Solid(0x78, 0x86, 0x92), Solid(0x1E, 0x88, 0xE5)];
        for (var i = 0; i < birds.Length; i++)
        {
            dc.DrawEllipse(dots[i], null, new Point(card.X + 34, 518 + i * 38), 7, 7);
            dc.DrawText(Text(birds[i], 18, Ink), new Point(card.X + 54, 505 + i * 38));
        }
    }

    private void DrawNews(DrawingContext dc)
    {
        var card = new Rect(904, 446, 328, 200);
        Card(dc, card, T("Новости", "News"));
        string[] news = [T("Открыта дорожка у мостика", "The path by the bridge is open"), T("Вылупились шесть утят", "Six ducklings have hatched"), T("Поставили новые кормушки", "New bird feeders are up")];
        for (var i = 0; i < news.Length; i++) dc.DrawText(Text(news[i], 17, Ink), new Point(card.X + 24, 500 + i * 36));
        dc.DrawText(Text("anna.petrova@example.com", 17, Muted), new Point(card.X + 30, 615));
    }

    private static void Card(DrawingContext dc, Rect card, string? title)
    {
        dc.DrawRoundedRectangle(White, Line, card, 16, 16);
        if (title != null) dc.DrawText(Text(title, 21, Ink, FontWeights.SemiBold), new Point(card.X + 24, card.Y + 16));
    }

    // ----- what the demo marks, in the captured picture's own pixels

    public static PixelPoint Pixel(Point p) => new((int)Math.Round(p.X * Scale), (int)Math.Round(p.Y * Scale));

    public static PixelRect Pixels(Rect r) => PixelRect.FromCorners(Pixel(r.TopLeft), Pixel(r.BottomRight));

    public static Rect AroundButton => Rect.Inflate(Button, 10, 10);

    public string Note(int index) => index switch
    {
        0 => T("Кнопку сделать ярче", "Make the button brighter"),
        1 => T("Утят нарисовать крупнее", "Draw the ducklings bigger"),
        2 => T("Подписать пруд на карте", "Label the pond on the map"),
        3 => T("Опечатка: «уток»", "Typo: “ducks”"),
        _ => T("Перенести на 14:00", "Move to 14:00"),
    };

    public static RedactionStroke HideAddress => new([Pixel(Address.TopLeft), Pixel(Address.TopRight)], 34);

    public Shot FirstShot(BitmapSource page, int blur = 0)
    {
        var shot = new Shot(AsCaptured(page), Scale);
        shot.History.Apply(shot.State
            .AddMark(new Mark(Pixels(AroundButton), Note(0)))
            .AddMark(new Mark(Pixels(Ducks), Note(1), MarkShape.Ellipse))
            .AddMark(Mark.Lasso([.. AroundPond.Select(Pixel)]) with { Comment = Note(2) })
            .AddMark(new Mark(PixelRect.FromCorners(Pixel(Typo), Pixel(Typo)), Note(3)))
            .AddRedaction(HideAddress)
            .WithBlur(blur));
        return shot;
    }

    public Shot SecondShot(BitmapSource page)
    {
        var shot = new Shot(AsCaptured(page), Scale);
        shot.History.Apply(shot.State
            .ApplyCrop(Pixels(Rect.Inflate(Today, 12, 12)))
            .AddMark(new Mark(Pixels(SecondItem), Note(4))));
        return shot;
    }
}
