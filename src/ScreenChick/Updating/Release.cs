using System.Text.Json;
using System.Text.RegularExpressions;

namespace ScreenChick.Updating;

/// <summary>
/// A published release. The installer is null when there is none this app would trust itself to run:
/// it must come from this repository and have a checksum to compare the download with.
/// </summary>
public sealed partial record Release(Version Version, string PageUrl, ReleaseInstaller? Installer)
{
    public const string LatestUrl = "https://api.github.com/repos/EvgLans/ScreenChick/releases/latest";
    private const string PageUrlPrefix = "https://github.com/EvgLans/ScreenChick/releases/";
    private const string DownloadUrlPrefix = PageUrlPrefix + "download/";
    private const string DigestPrefix = "sha256:";

    /// <summary>Null when the answer isn't a release whose version makes sense.</summary>
    public static Release? Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (ParseVersion(Text(root, "tag_name")) is not { } version) return null;

            var page = Text(root, "html_url");
            if (!page.StartsWith(PageUrlPrefix, StringComparison.Ordinal)) return null;

            return new Release(version, page, FindInstaller(root, version));
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    private static ReleaseInstaller? FindInstaller(JsonElement root, Version version)
    {
        if (!root.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array) return null;

        var name = $"ScreenChick-Setup-{version}.exe";
        foreach (var asset in assets.EnumerateArray())
        {
            if (Text(asset, "name") != name) continue;

            var url = Text(asset, "browser_download_url");
            var digest = Text(asset, "digest");
            var size = asset.TryGetProperty("size", out var s) && s.ValueKind == JsonValueKind.Number && s.TryGetInt64(out var bytes) ? bytes : 0;
            if (url.StartsWith(DownloadUrlPrefix, StringComparison.Ordinal)
                && Uri.TryCreate(url, UriKind.Absolute, out var parsed) && parsed.AbsoluteUri == url
                && digest.StartsWith(DigestPrefix, StringComparison.Ordinal)
                && Sha256Pattern().IsMatch(digest[DigestPrefix.Length..])
                && size is > 0 and <= ReleaseInstaller.MaxSize)
            {
                return new ReleaseInstaller(name, url, digest[DigestPrefix.Length..], size);
            }
        }
        return null;
    }

    /// <summary>Takes "v1.2" and "1.2.0" alike, always as three numbers, so equal versions compare equal.</summary>
    public static Version? ParseVersion(string text)
    {
        var match = VersionPattern().Match(text);
        if (!match.Success) return null;

        int Part(int group) => match.Groups[group].Success ? int.Parse(match.Groups[group].Value) : 0;
        return new Version(Part(1), Part(2), Part(3));
    }

    private static string Text(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "";

    [GeneratedRegex(@"^v?(\d{1,5})\.(\d{1,5})(?:\.(\d{1,5}))?\z")]
    private static partial Regex VersionPattern();

    [GeneratedRegex(@"^[0-9a-f]{64}\z", RegexOptions.IgnoreCase)]
    private static partial Regex Sha256Pattern();
}

public sealed record ReleaseInstaller(string Name, string Url, string Sha256, long Size)
{
    public const long MaxSize = 500L * 1024 * 1024;
}
