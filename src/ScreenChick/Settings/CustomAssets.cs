using System.Collections.Concurrent;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ScreenChick.Settings;

public sealed record CustomStickerAsset(string Name, string FilePath);
public sealed record CustomFontAsset(string DisplayName, string FilePath, FontFamily Family);

/// <summary>
/// Manages user-imported stickers (PNG/JPG/BMP/GIF/WEBP) and fonts (TTF/OTF) stored in %APPDATA%\ScreenChick.
/// Custom fonts load directly via WPF Fonts.GetFontFamilies without needing Windows installation or admin rights.
/// </summary>
public static class CustomAssets
{
    public static readonly string[] StickerExtensions = [".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp"];
    public static readonly string[] FontExtensions = [".ttf", ".otf"];

    private static readonly ConcurrentDictionary<string, BitmapSource?> StickerBitmapCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, FontFamily?> FontFamilyCache = new(StringComparer.OrdinalIgnoreCase);

    public static string RootFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ScreenChick");

    public static string StickersFolder => Path.Combine(RootFolder, "stickers");
    public static string FontsFolder => Path.Combine(RootFolder, "fonts");

    public static IReadOnlyList<CustomStickerAsset> ListStickers(string? folder = null)
    {
        var dir = folder ?? StickersFolder;
        if (!Directory.Exists(dir)) return [];

        return Directory.EnumerateFiles(dir)
            .Where(f => StickerExtensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
            .OrderBy(f => Path.GetFileName(f), StringComparer.CurrentCultureIgnoreCase)
            .Select(f => new CustomStickerAsset(Path.GetFileNameWithoutExtension(f), f))
            .ToList();
    }

    public static IReadOnlyList<CustomFontAsset> ListFonts(string? folder = null)
    {
        var dir = folder ?? FontsFolder;
        if (!Directory.Exists(dir)) return [];

        var result = new List<CustomFontAsset>();
        foreach (var file in Directory.EnumerateFiles(dir)
            .Where(f => FontExtensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
            .OrderBy(f => Path.GetFileName(f), StringComparer.CurrentCultureIgnoreCase))
        {
            if (LoadFontFamily(file) is { } family)
            {
                var name = Path.GetFileNameWithoutExtension(file);
                result.Add(new CustomFontAsset(name, file, family));
            }
        }
        return result;
    }

    public static string? ImportSticker(string sourceFile, string? targetFolder = null) =>
        ImportFile(sourceFile, targetFolder ?? StickersFolder, StickerExtensions);

    public static string? ImportFont(string sourceFile, string? targetFolder = null) =>
        ImportFile(sourceFile, targetFolder ?? FontsFolder, FontExtensions);

    private static string? ImportFile(string sourceFile, string targetDir, string[] allowedExtensions)
    {
        if (!File.Exists(sourceFile)) return null;
        var ext = Path.GetExtension(sourceFile);
        if (!allowedExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase)) return null;

        Directory.CreateDirectory(targetDir);
        var baseName = Path.GetFileNameWithoutExtension(sourceFile);
        var dest = Path.Combine(targetDir, baseName + ext);
        for (var n = 2; File.Exists(dest); n++)
            dest = Path.Combine(targetDir, $"{baseName} ({n}){ext}");

        File.Copy(sourceFile, dest);
        StickerBitmapCache.TryRemove(dest, out _);
        FontFamilyCache.TryRemove(dest, out _);
        return dest;
    }

    public static BitmapSource? LoadStickerBitmap(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return null;
        return StickerBitmapCache.GetOrAdd(filePath, static path =>
        {
            try
            {
                if (!File.Exists(path)) return null;
                var bytes = File.ReadAllBytes(path);
                using var stream = new MemoryStream(bytes);
                var img = new BitmapImage();
                img.BeginInit();
                img.CacheOption = BitmapCacheOption.OnLoad;
                img.StreamSource = stream;
                img.EndInit();
                img.Freeze();
                return img;
            }
            catch
            {
                return null;
            }
        });
    }

    public static FontFamily? LoadFontFamily(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return null;
        return FontFamilyCache.GetOrAdd(filePath, static path =>
        {
            try
            {
                if (!File.Exists(path)) return null;
                var dir = Path.GetDirectoryName(path);
                if (string.IsNullOrEmpty(dir)) return null;
                var fileUri = new Uri(path, UriKind.Absolute);
                // Match the family contained specifically in this font file via GlyphTypeface family name.
                var glyph = new GlyphTypeface(fileUri);
                var familyName = glyph.Win32FamilyNames.Values.FirstOrDefault()
                    ?? glyph.FamilyNames.Values.FirstOrDefault();
                if (string.IsNullOrWhiteSpace(familyName)) return null;

                var baseUri = new Uri(dir.EndsWith(Path.DirectorySeparatorChar) ? dir : dir + Path.DirectorySeparatorChar);
                return new FontFamily(baseUri, $"./#{familyName}");
            }
            catch
            {
                return null;
            }
        });
    }
}
