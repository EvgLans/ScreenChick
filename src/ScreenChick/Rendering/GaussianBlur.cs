using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ScreenChick.Rendering;

/// <summary>
/// A Gaussian blur as three box blurs, whose cost doesn't grow with the radius. WPF's own blur effect
/// fades the picture's edges to transparent and is far slower when drawn without a graphics card.
/// </summary>
internal static class GaussianBlur
{
    private const int Passes = 3;

    public static BitmapSource Apply(BitmapSource source, double sigma)
    {
        var width = source.PixelWidth;
        var height = source.PixelHeight;
        var pixels = new uint[width * height];
        new FormatConvertedBitmap(source, PixelFormats.Bgr32, null, 0).CopyPixels(pixels, width * 4, 0);

        var other = new uint[pixels.Length];
        var radii = BoxRadii(sigma);
        foreach (var radius in radii) { BlurRows(pixels, other, width, height, radius); (pixels, other) = (other, pixels); }
        Transpose(pixels, other, width, height);
        (pixels, other) = (other, pixels);
        foreach (var radius in radii) { BlurRows(pixels, other, height, width, radius); (pixels, other) = (other, pixels); }
        Transpose(pixels, other, height, width);

        var result = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr32, null, other, width * 4);
        result.Freeze();
        return result;
    }

    /// <summary>Box sizes whose combined variance is closest to the Gaussian's.</summary>
    internal static int[] BoxRadii(double sigma)
    {
        var smaller = (int)Math.Floor(Math.Sqrt(12 * sigma * sigma / Passes + 1));
        if (smaller % 2 == 0) smaller--;
        var smallerCount = (int)Math.Round(
            (12 * sigma * sigma - Passes * smaller * smaller - 4 * Passes * smaller - 3 * Passes) / (-4.0 * smaller - 4));
        return [.. Enumerable.Range(0, Passes).Select(i => ((i < smallerCount ? smaller : smaller + 2) - 1) / 2)];
    }

    /// <summary>Beyond an edge the edge pixel repeats, so borders keep their brightness.</summary>
    private static void BlurRows(uint[] from, uint[] to, int width, int height, int radius) => Parallel.For(0, height, y =>
    {
        var row = from.AsSpan(y * width, width);
        var result = to.AsSpan(y * width, width);
        var size = 2 * radius + 1;
        int r = 0, g = 0, b = 0;

        for (var i = -radius; i <= radius; i++)
        {
            var p = row[Math.Clamp(i, 0, width - 1)];
            r += (int)(p >> 16 & 255);
            g += (int)(p >> 8 & 255);
            b += (int)(p & 255);
        }

        for (var x = 0; x < width; x++)
        {
            result[x] = 0xFF000000u | (uint)((r + radius) / size) << 16 | (uint)((g + radius) / size) << 8 | (uint)((b + radius) / size);

            var add = row[Math.Min(x + radius + 1, width - 1)];
            var drop = row[Math.Max(x - radius, 0)];
            r += (int)(add >> 16 & 255) - (int)(drop >> 16 & 255);
            g += (int)(add >> 8 & 255) - (int)(drop >> 8 & 255);
            b += (int)(add & 255) - (int)(drop & 255);
        }
    });

    private static void Transpose(uint[] from, uint[] to, int width, int height)
    {
        const int block = 32;
        Parallel.For(0, (height + block - 1) / block, band =>
        {
            var bottom = Math.Min(height, (band + 1) * block);
            for (var left = 0; left < width; left += block)
            for (var y = band * block; y < bottom; y++)
            for (var x = left; x < Math.Min(width, left + block); x++)
                to[x * height + y] = from[y * width + x];
        });
    }
}
