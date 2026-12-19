using System.Windows.Media.Imaging;

namespace ScreenChick.Model;

public enum CollageLayout
{
    Row,
    Column,
    Grid,
    HeroLeft,
    HeroTop,
    Cascade,
}

public enum CollageBackground
{
    Solid,
    Transparent,
    Brand,
    Holiday,
}

public sealed class CollageItem(BitmapSource image, string label)
{
    public BitmapSource Image { get; } = image;
    public string Label { get; } = label;
    public double Aspect => Image.PixelHeight > 0 ? (double)Image.PixelWidth / Image.PixelHeight : 1.0;

    public double X { get; set; }
    public double Y { get; set; }
    public double Width { get; set; } = image.PixelWidth;
    public double Height { get; set; } = image.PixelHeight;
}

/// <summary>Computes clean, balanced preset layouts and canvas fitting for multi-shot collages.</summary>
public static class CollageLayoutEngine
{
    private const double MaxSingleHeight = 1440;
    private const double MaxSingleWidth = 1920;

    public static (int Width, int Height) Apply(IReadOnlyList<CollageItem> items, CollageLayout layout, int gap)
    {
        if (items.Count == 0) return (800, 500);
        var pad = gap == 0 ? 0 : Math.Max(gap, 16);

        return layout switch
        {
            CollageLayout.Column => ArrangeColumn(items, gap, pad),
            CollageLayout.Grid => ArrangeGrid(items, gap, pad),
            CollageLayout.HeroLeft => ArrangeHeroLeft(items, gap, pad),
            CollageLayout.HeroTop => ArrangeHeroTop(items, gap, pad),
            CollageLayout.Cascade => ArrangeCascade(items, gap, pad),
            _ => ArrangeRow(items, gap, pad),
        };
    }

    private static (int, int) ArrangeRow(IReadOnlyList<CollageItem> items, int gap, int pad)
    {
        var baseH = Math.Min(MaxSingleHeight, items.Max(i => (double)i.Image.PixelHeight));
        baseH = Math.Max(220, baseH);

        double x = pad;
        foreach (var item in items)
        {
            item.Height = Math.Round(baseH);
            item.Width = Math.Round(baseH * item.Aspect);
            item.X = Math.Round(x);
            item.Y = pad;
            x += item.Width + gap;
        }

        var totalW = x - gap + pad;
        var totalH = baseH + pad * 2;
        return ClampCanvas(items, totalW, totalH);
    }

    private static (int, int) ArrangeColumn(IReadOnlyList<CollageItem> items, int gap, int pad)
    {
        var baseW = Math.Min(MaxSingleWidth, items.Max(i => (double)i.Image.PixelWidth));
        baseW = Math.Max(320, baseW);

        double y = pad;
        foreach (var item in items)
        {
            item.Width = Math.Round(baseW);
            item.Height = Math.Round(baseW / item.Aspect);
            item.X = pad;
            item.Y = Math.Round(y);
            y += item.Height + gap;
        }

        var totalW = baseW + pad * 2;
        var totalH = y - gap + pad;
        return ClampCanvas(items, totalW, totalH);
    }

    private static (int, int) ArrangeGrid(IReadOnlyList<CollageItem> items, int gap, int pad)
    {
        var n = items.Count;
        var cols = (int)Math.Ceiling(Math.Sqrt(n));
        var rows = (int)Math.Ceiling((double)n / cols);

        var cellW = Math.Clamp(items.Max(i => (double)i.Image.PixelWidth), 400, 1600);
        var cellH = Math.Clamp(items.Max(i => (double)i.Image.PixelHeight), 300, 1080);

        for (var i = 0; i < n; i++)
        {
            var r = i / cols;
            var c = i % cols;
            var item = items[i];
            var scale = Math.Min(1.0, Math.Min(cellW / item.Image.PixelWidth, cellH / item.Image.PixelHeight));
            item.Width = Math.Round(item.Image.PixelWidth * scale);
            item.Height = Math.Round(item.Image.PixelHeight * scale);
            var cellX = pad + c * (cellW + gap);
            var cellY = pad + r * (cellH + gap);
            item.X = Math.Round(cellX + (cellW - item.Width) / 2.0);
            item.Y = Math.Round(cellY + (cellH - item.Height) / 2.0);
        }

        var totalW = pad * 2 + cols * cellW + (cols - 1) * gap;
        var totalH = pad * 2 + rows * cellH + (rows - 1) * gap;
        return ClampCanvas(items, totalW, totalH);
    }

    private static (int, int) ArrangeHeroLeft(IReadOnlyList<CollageItem> items, int gap, int pad)
    {
        if (items.Count == 1) return ArrangeRow(items, gap, pad);

        var hero = items[0];
        var side = items.Skip(1).ToList();

        var heroW = Math.Clamp((double)hero.Image.PixelWidth, 640, 1600);
        var heroH = Math.Round(heroW / hero.Aspect);
        hero.X = pad;
        hero.Y = pad;
        hero.Width = Math.Round(heroW);
        hero.Height = heroH;

        var slotH = Math.Max(120, (heroH - gap * (side.Count - 1)) / side.Count);
        var maxSideW = 0.0;
        foreach (var item in side)
            maxSideW = Math.Max(maxSideW, slotH * item.Aspect);
        var sideColW = Math.Clamp(maxSideW, 240, heroW * 0.72);

        double y = pad;
        var sideX = pad + hero.Width + gap;
        foreach (var item in side)
        {
            var scale = Math.Min(sideColW / item.Image.PixelWidth, slotH / item.Image.PixelHeight);
            item.Width = Math.Round(item.Image.PixelWidth * scale);
            item.Height = Math.Round(item.Image.PixelHeight * scale);
            item.X = Math.Round(sideX + (sideColW - item.Width) / 2.0);
            item.Y = Math.Round(y + (slotH - item.Height) / 2.0);
            y += slotH + gap;
        }

        var totalW = sideX + sideColW + pad;
        var totalH = heroH + pad * 2;
        return ClampCanvas(items, totalW, totalH);
    }

    private static (int, int) ArrangeHeroTop(IReadOnlyList<CollageItem> items, int gap, int pad)
    {
        if (items.Count == 1) return ArrangeColumn(items, gap, pad);

        var hero = items[0];
        var bottom = items.Skip(1).ToList();

        var heroW = Math.Clamp((double)hero.Image.PixelWidth, 720, 1800);
        var heroH = Math.Round(heroW / hero.Aspect);
        hero.X = pad;
        hero.Y = pad;
        hero.Width = Math.Round(heroW);
        hero.Height = heroH;

        var slotW = Math.Max(140, (heroW - gap * (bottom.Count - 1)) / bottom.Count);
        var rowH = Math.Clamp(bottom.Average(i => slotW / i.Aspect), 160, heroH * 0.72);

        double x = pad;
        var rowY = pad + heroH + gap;
        foreach (var item in bottom)
        {
            var scale = Math.Min(slotW / item.Image.PixelWidth, rowH / item.Image.PixelHeight);
            item.Width = Math.Round(item.Image.PixelWidth * scale);
            item.Height = Math.Round(item.Image.PixelHeight * scale);
            item.X = Math.Round(x + (slotW - item.Width) / 2.0);
            item.Y = Math.Round(rowY + (rowH - item.Height) / 2.0);
            x += slotW + gap;
        }

        var totalW = heroW + pad * 2;
        var totalH = rowY + rowH + pad;
        return ClampCanvas(items, totalW, totalH);
    }

    private static (int, int) ArrangeCascade(IReadOnlyList<CollageItem> items, int gap, int pad)
    {
        var baseW = Math.Clamp(items.Max(i => (double)i.Image.PixelWidth), 480, 1360);
        var stepX = Math.Max(70, Math.Round(baseW * 0.24) + gap);
        var stepY = Math.Max(55, Math.Round(baseW * 0.16) + gap);
        var outer = Math.Max(pad, 24);

        double maxRight = 0, maxBottom = 0;
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            item.Width = Math.Round(baseW);
            item.Height = Math.Round(baseW / item.Aspect);
            item.X = outer + i * stepX;
            item.Y = outer + i * stepY;
            maxRight = Math.Max(maxRight, item.X + item.Width);
            maxBottom = Math.Max(maxBottom, item.Y + item.Height);
        }

        return ClampCanvas(items, maxRight + outer, maxBottom + outer);
    }

    /// <summary>Trims or expands canvas bounds around the current freeform placement with clean margins.</summary>
    public static (int Width, int Height) FitToContent(IReadOnlyList<CollageItem> items, int pad)
    {
        if (items.Count == 0) return (800, 500);
        var minX = items.Min(i => i.X);
        var minY = items.Min(i => i.Y);
        var maxX = items.Max(i => i.X + i.Width);
        var maxY = items.Max(i => i.Y + i.Height);

        var shiftX = pad - minX;
        var shiftY = pad - minY;
        foreach (var item in items)
        {
            item.X = Math.Round(item.X + shiftX);
            item.Y = Math.Round(item.Y + shiftY);
        }

        var w = Math.Max(120, (int)Math.Ceiling((maxX - minX) + pad * 2));
        var h = Math.Max(120, (int)Math.Ceiling((maxY - minY) + pad * 2));
        return (w, h);
    }

    private static (int, int) ClampCanvas(IReadOnlyList<CollageItem> items, double w, double h)
    {
        const double maxDim = 4200;
        if (w > maxDim || h > maxDim)
        {
            var scale = Math.Min(maxDim / w, maxDim / h);
            foreach (var item in items)
            {
                item.X = Math.Round(item.X * scale);
                item.Y = Math.Round(item.Y * scale);
                item.Width = Math.Max(40, Math.Round(item.Width * scale));
                item.Height = Math.Max(40, Math.Round(item.Height * scale));
            }
            w *= scale;
            h *= scale;
        }
        return (Math.Max(120, (int)Math.Ceiling(w)), Math.Max(120, (int)Math.Ceiling(h)));
    }
}
