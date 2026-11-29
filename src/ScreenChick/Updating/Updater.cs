using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;

namespace ScreenChick.Updating;

/// <summary>
/// The only network code in the app. Nothing here runs until the user presses the button in settings
/// or turns on the check at start, and the requests carry nothing about them.
/// </summary>
public sealed class Updater : IDisposable
{
    private const int MaxAnswerBytes = 1024 * 1024;
    private static readonly TimeSpan AnswerTimeout = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan StallTimeout = TimeSpan.FromSeconds(30);

    private readonly HttpClient _http;
    private readonly string _folder;

    public Updater(HttpMessageHandler? handler = null, string? folder = null)
    {
        _folder = folder ?? DefaultFolder;
        _http = new HttpClient(handler ?? new SocketsHttpHandler()) { Timeout = Timeout.InfiniteTimeSpan };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("ScreenChick");
    }

    private static string DefaultFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ScreenChick", "update");

    public static Version CurrentVersion
    {
        get
        {
            var version = Assembly.GetExecutingAssembly().GetName().Version!;
            return new Version(version.Major, version.Minor, version.Build);
        }
    }

    /// <summary>Null when there is no connection or the answer makes no sense.</summary>
    public async Task<Release?> GetLatestAsync(CancellationToken cancel)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timeout.CancelAfter(AnswerTimeout);
        try
        {
            using var answer = await _http.GetAsync(Release.LatestUrl, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!answer.IsSuccessStatusCode || answer.Content.Headers.ContentLength > MaxAnswerBytes) return null;

            await answer.Content.LoadIntoBufferAsync(MaxAnswerBytes, timeout.Token);
            return Release.Parse(await answer.Content.ReadAsStringAsync(timeout.Token));
        }
        catch (Exception e) when (e is HttpRequestException or IOException
            || (e is OperationCanceledException && !cancel.IsCancellationRequested))
        {
            return null;
        }
    }

    /// <summary>
    /// For the check at start, which the user has to turn on. Right after signing in there may be no network yet,
    /// so it waits before each try and gives up quietly after the last one.
    /// </summary>
    public async Task<Release?> FindNewerAsync(IEnumerable<TimeSpan> delays, CancellationToken cancel)
    {
        foreach (var delay in delays)
        {
            await Task.Delay(delay, cancel);
            if (await GetLatestAsync(cancel) is { } release) return release.Version > CurrentVersion ? release : null;
        }
        return null;
    }

    /// <summary>Returns the installer's path once its checksum matches the release, or null when it could not be had.</summary>
    public async Task<string?> DownloadAsync(ReleaseInstaller installer, IProgress<double> progress, CancellationToken cancel)
    {
        var path = Path.Combine(_folder, installer.Name);
        var partial = path + ".part";
        try
        {
            Directory.CreateDirectory(_folder);
            if (!await TryFetchAsync(installer, partial, progress, cancel)) return null;

            File.Move(partial, path, overwrite: true);
            return path;
        }
        catch (Exception e) when (e is HttpRequestException or IOException or UnauthorizedAccessException
            || (e is OperationCanceledException && !cancel.IsCancellationRequested))
        {
            return null;
        }
        finally
        {
            TryDelete(partial);
        }
    }

    private async Task<bool> TryFetchAsync(
        ReleaseInstaller installer, string path, IProgress<double> progress, CancellationToken cancel)
    {
        using var stall = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        stall.CancelAfter(StallTimeout);

        using var answer = await _http.GetAsync(installer.Url, HttpCompletionOption.ResponseHeadersRead, stall.Token);
        if (!answer.IsSuccessStatusCode) return false;

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await using var body = await answer.Content.ReadAsStreamAsync(stall.Token);
        await using var file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);

        var buffer = new byte[128 * 1024];
        long total = 0;
        int read;
        while ((read = await body.ReadAsync(buffer, stall.Token)) > 0)
        {
            total += read;
            if (total > installer.Size) return false;

            hash.AppendData(buffer, 0, read);
            await file.WriteAsync(buffer.AsMemory(0, read), stall.Token);
            progress.Report((double)total / installer.Size);
            stall.CancelAfter(StallTimeout);
        }

        return total == installer.Size
            && Convert.ToHexString(hash.GetHashAndReset()).Equals(installer.Sha256, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The installer is no use once it has run. One that is still running can't be deleted yet, which is fine.</summary>
    public void DeleteDownloads()
    {
        try
        {
            var folder = new DirectoryInfo(_folder);
            if (!folder.Exists || folder.LinkTarget != null) return;
            foreach (var file in folder.EnumerateFiles("ScreenChick-Setup-*")) TryDelete(file.FullName);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    public void Dispose() => _http.Dispose();
}
