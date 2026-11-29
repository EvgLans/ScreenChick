using System.Globalization;
using System.IO;
using System.Windows.Media.Imaging;
using ScreenChick.Model;
using ScreenChick.Paste;
using ScreenChick.Rendering;

namespace ScreenChick.Saving;

/// <summary>Writes shots where the user asked. They are drawn on the calling thread and encoded in the background.</summary>
public static class ShotSaver
{
    public static string FileName(DateTime when, int shotIndex) =>
        $"ScreenChick {when.ToString("yyyy-MM-dd HH-mm-ss", CultureInfo.InvariantCulture)} {ShotQueue.LetterOf(shotIndex)}.png";

    /// <summary>Replaces the file if there is one: the save dialog has already asked about that.</summary>
    public static async Task SaveToFileAsync(Shot shot, int shotIndex, bool withComments, string path)
    {
        var image = Render(shot, shotIndex, withComments);
        await Task.Run(() =>
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, ClipboardPayload.EncodePng(image));
        });
    }

    /// <summary>Nobody was asked about the files already in the folder, so none of them is replaced.</summary>
    public static async Task<string> SaveToFolderAsync(Shot shot, int shotIndex, bool withComments, string folder, DateTime when)
    {
        var image = Render(shot, shotIndex, withComments);
        return await Task.Run(() =>
        {
            Directory.CreateDirectory(folder);
            return WriteNew(Path.Combine(folder, FileName(when, shotIndex)), ClipboardPayload.EncodePng(image));
        });
    }

    private static BitmapSource Render(Shot shot, int shotIndex, bool withComments) =>
        withComments ? ShotRenderer.RenderWithComments(shot, shotIndex) : ShotRenderer.RenderClean(shot);

    /// <summary>Adds (2), (3) and so on rather than replacing a file that is already there.</summary>
    public static string WriteNew(string path, byte[] bytes)
    {
        var stem = Path.Combine(Path.GetDirectoryName(path)!, Path.GetFileNameWithoutExtension(path));
        var extension = Path.GetExtension(path);
        for (var n = 1; ; n++)
        {
            var candidate = n == 1 ? path : $"{stem} ({n}){extension}";
            FileStream file;
            try
            {
                file = new FileStream(candidate, FileMode.CreateNew);
            }
            catch (IOException) when (File.Exists(candidate))
            {
                continue;
            }
            using (file) file.Write(bytes);
            return candidate;
        }
    }
}
