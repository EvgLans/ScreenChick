using System.Globalization;
using System.IO;
using ScreenChick.Model;

namespace ScreenChick.Paste;

/// <summary>
/// A terminal accepts only text, so shots reach it as files. They live here, apart from anything
/// the user saves, and only long enough for the program in the terminal to read them.
/// </summary>
public sealed class TempShots(string folder)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(24);

    public static TempShots Default { get; } = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ScreenChick", "console"));

    public string Folder => folder;

    public string Write(byte[] png, DateTime when, int shotIndex)
    {
        Directory.CreateDirectory(folder);
        var name = when.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
        var path = Path.Combine(folder, $"{name}-{ShotQueue.LetterOf(shotIndex)}.png");
        File.WriteAllBytes(path, png);
        return path;
    }

    public (int Count, long Bytes) Measure()
    {
        var files = Files();
        return (files.Count, files.Sum(f => f.Length));
    }

    public void DeleteExpired(DateTime now)
    {
        foreach (var file in Files().Where(f => now - f.LastWriteTime > Lifetime)) TryDelete(file);
    }

    /// <summary>Returns how many files could not be deleted.</summary>
    public int DeleteAll() => Files().Count(f => !TryDelete(f));

    private List<FileInfo> Files()
    {
        try
        {
            var directory = new DirectoryInfo(folder);
            // A link here would make the cleanup delete somebody else's pictures.
            return directory.LinkTarget != null ? [] : [.. directory.EnumerateFiles("*.png")];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static bool TryDelete(FileInfo file)
    {
        try
        {
            file.Delete();
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
