using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Windows;
using ScreenChick.Localization;
using ScreenChick.UI;
using ScreenChick.Updating;
using Xunit;
using static ScreenChick.Tests.RenderingTests;

namespace ScreenChick.Tests;

/// <summary>Stands in for GitHub, so no test ever touches the network.</summary>
internal sealed class FakeGitHub(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
{
    public List<HttpRequestMessage> Requests { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
    {
        Requests.Add(request);
        cancel.ThrowIfCancellationRequested();
        return Task.FromResult(answer(request));
    }

    public static FakeGitHub Unreachable() => new(_ => throw new HttpRequestException("no network"));

    public static FakeGitHub Answering(byte[] body) => new(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(body) });

    public static FakeGitHub Answering(string body) => Answering(System.Text.Encoding.UTF8.GetBytes(body));
}

public class UpdateTests
{
    private const string Page = "https://github.com/EvgLans/ScreenChick/releases/tag/v9.8.7";
    private const string Url = "https://github.com/EvgLans/ScreenChick/releases/download/v9.8.7/ScreenChick-Setup-9.8.7.exe";
    private static readonly string Digest = new('a', 64);

    private static string Json(
        string tag = "v9.8.7", string page = Page, string name = "ScreenChick-Setup-9.8.7.exe", string url = Url,
        string? digest = null, string size = "1000") =>
        $$"""
        {"tag_name":"{{tag}}","html_url":"{{page}}","assets":[
          {"name":"notes.txt","size":5,"digest":"sha256:{{Digest}}","browser_download_url":"https://github.com/EvgLans/ScreenChick/releases/download/v9.8.7/notes.txt"},
          {"name":"{{name}}","size":{{size}},"digest":"{{digest ?? "sha256:" + Digest}}","browser_download_url":"{{url}}"}]}
        """;

    [Fact]
    public void A_release_is_read_with_its_installer()
    {
        var release = Release.Parse(Json());

        Assert.Equal(new Release(new Version(9, 8, 7), Page, new ReleaseInstaller("ScreenChick-Setup-9.8.7.exe", Url, Digest, 1000)), release);
    }

    [Theory]
    [InlineData("v1.2.3", "1.2.3")]
    [InlineData("1.2.3", "1.2.3")]
    [InlineData("v1.2", "1.2.0")]
    [InlineData("v1.10.0", "1.10.0")]
    public void Versions_are_read_in_one_form(string text, string expected) =>
        Assert.Equal(Version.Parse(expected), Release.ParseVersion(text));

    [Theory]
    [InlineData("")]
    [InlineData("latest")]
    [InlineData("v1.2.3-beta")]
    [InlineData("v1.2.3.4")]
    [InlineData("v1.2.3\n")]
    [InlineData("v1.999999999999.0")]
    public void A_tag_that_is_not_a_version_is_not_a_release(string tag)
    {
        Assert.Null(Release.ParseVersion(tag));
        Assert.Null(Release.Parse(Json(tag: tag.Replace("\n", "\\n"))));
    }

    [Fact]
    public void Versions_compare_by_number_not_by_text() =>
        Assert.True(Release.ParseVersion("v1.10.0") > Release.ParseVersion("v1.9.9"));

    [Theory]
    [InlineData("https://github.com/SomeoneElse/ScreenChick/releases/download/v9.8.7/ScreenChick-Setup-9.8.7.exe")]
    [InlineData("http://github.com/EvgLans/ScreenChick/releases/download/v9.8.7/ScreenChick-Setup-9.8.7.exe")]
    [InlineData("https://github.com.evil.example/EvgLans/ScreenChick/releases/download/v9.8.7/ScreenChick-Setup-9.8.7.exe")]
    [InlineData("https://github.com/EvgLans/ScreenChick/releases/download/../../../../SomeoneElse/x/ScreenChick-Setup-9.8.7.exe")]
    [InlineData("https://github.com/EvgLans/ScreenChick/releases/download/%2e%2e/%2e%2e/%2e%2e/ScreenChick-Setup-9.8.7.exe")]
    [InlineData("file:///C:/ScreenChick-Setup-9.8.7.exe")]
    [InlineData("")]
    public void An_installer_from_anywhere_else_is_not_offered(string url)
    {
        var release = Release.Parse(Json(url: url));

        Assert.NotNull(release);
        Assert.Null(release.Installer);
    }

    [Theory]
    [InlineData("")]
    [InlineData("sha256:")]
    [InlineData("sha256:abc")]
    [InlineData("md5:aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public void An_installer_without_a_checksum_is_not_offered(string digest) =>
        Assert.Null(Release.Parse(Json(digest: digest))!.Installer);

    [Theory]
    [InlineData("ScreenChick-Setup-9.8.6.exe", "1000")]   // another version's
    [InlineData("ScreenChick-Setup-9.8.7.msi", "1000")]
    [InlineData("ScreenChick-Setup-9.8.7.exe", "0")]
    [InlineData("ScreenChick-Setup-9.8.7.exe", "99999999999")]
    [InlineData("ScreenChick-Setup-9.8.7.exe", "\"big\"")]
    public void An_installer_that_does_not_fit_the_release_is_not_offered(string name, string size) =>
        Assert.Null(Release.Parse(Json(name: name, size: size))!.Installer);

    [Theory]
    [InlineData("")]
    [InlineData("<html>")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"tag_name":5,"html_url":null}""")]
    [InlineData("""{"tag_name":"v9.8.7","html_url":"https://evil.example/"}""")]
    public void Nonsense_is_not_a_release(string json) => Assert.Null(Release.Parse(json));

    [Theory]
    [InlineData("""{"tag_name":"v9.8.7","html_url":"https://github.com/EvgLans/ScreenChick/releases/tag/v9.8.7"}""")]
    [InlineData("""{"tag_name":"v9.8.7","html_url":"https://github.com/EvgLans/ScreenChick/releases/tag/v9.8.7","assets":"none"}""")]
    public void A_release_without_files_still_has_its_page(string json) => Assert.Equal(new Release(new Version(9, 8, 7), Page, null), Release.Parse(json));

    // ----- network

    private static void InFolder(Action<string> test)
    {
        var folder = Path.Combine(Path.GetTempPath(), "screenchick-tests-" + Guid.NewGuid().ToString("N"));
        try { test(folder); }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }

    private static T Run<T>(Task<T> task) => Task.Run(() => task).GetAwaiter().GetResult();

    [Fact]
    public void Checking_asks_github_once_and_says_nothing_about_the_user()
    {
        var github = FakeGitHub.Answering(Json());
        using var updater = new Updater(github);

        Assert.Equal(new Version(9, 8, 7), Run(updater.GetLatestAsync(default))!.Version);

        var request = Assert.Single(github.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("https://api.github.com/repos/EvgLans/ScreenChick/releases/latest", request.RequestUri!.AbsoluteUri);
        Assert.Null(request.Content);
        Assert.Equal("User-Agent: ScreenChick", request.Headers.ToString().Trim());
    }

    [Fact]
    public void Creating_the_updater_sends_nothing()
    {
        var github = FakeGitHub.Unreachable();
        using (new Updater(github)) { }
        Assert.Empty(github.Requests);
    }

    [Fact]
    public void No_connection_means_no_answer()
    {
        using var updater = new Updater(FakeGitHub.Unreachable());
        Assert.Null(Run(updater.GetLatestAsync(default)));
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public void An_error_is_not_an_answer(HttpStatusCode status)
    {
        using var updater = new Updater(new FakeGitHub(_ => new HttpResponseMessage(status) { Content = new StringContent(Json()) }));
        Assert.Null(Run(updater.GetLatestAsync(default)));
    }

    [Fact]
    public void An_endless_answer_is_dropped()
    {
        using var updater = new Updater(FakeGitHub.Answering(new byte[2 * 1024 * 1024]));
        Assert.Null(Run(updater.GetLatestAsync(default)));
    }

    private static readonly byte[] Setup = [.. Enumerable.Range(0, 300_000).Select(i => (byte)(i * 7))];

    private static ReleaseInstaller InstallerFor(byte[] content) =>
        new("ScreenChick-Setup-9.8.7.exe", Url, Convert.ToHexString(SHA256.HashData(content)), content.Length);

    [Fact]
    public void A_download_matching_its_checksum_is_kept() => InFolder(folder =>
    {
        using var updater = new Updater(FakeGitHub.Answering(Setup), folder);

        var path = Run(updater.DownloadAsync(InstallerFor(Setup), new Progress<double>(), default));

        Assert.Equal(Path.Combine(folder, "ScreenChick-Setup-9.8.7.exe"), path);
        Assert.Equal(Setup, File.ReadAllBytes(path!));
        Assert.Single(Directory.GetFiles(folder));
    });

    public static TheoryData<string> BadDownloads => ["tampered", "cut short", "too long", "empty"];

    [Theory]
    [MemberData(nameof(BadDownloads))]
    public void A_download_that_is_not_exactly_the_release_leaves_nothing_behind(string kind) => InFolder(folder =>
    {
        byte[] received = kind switch
        {
            "tampered" => [.. Setup[..^1], (byte)(Setup[^1] ^ 1)],
            "cut short" => Setup[..^1],
            "too long" => [.. Setup, 0],
            _ => [],
        };
        using var updater = new Updater(FakeGitHub.Answering(received), folder);

        Assert.Null(Run(updater.DownloadAsync(InstallerFor(Setup), new Progress<double>(), default)));

        Assert.Empty(Directory.GetFiles(folder));
    });

    [Fact]
    public void A_failed_download_means_no_update() => InFolder(folder =>
    {
        using var unreachable = new Updater(FakeGitHub.Unreachable(), folder);
        Assert.Null(Run(unreachable.DownloadAsync(InstallerFor(Setup), new Progress<double>(), default)));

        using var missing = new Updater(new FakeGitHub(_ => new HttpResponseMessage(HttpStatusCode.NotFound)), folder);
        Assert.Null(Run(missing.DownloadAsync(InstallerFor(Setup), new Progress<double>(), default)));
    });

    [Fact]
    public void Closing_the_window_cancels_the_download() => InFolder(folder =>
    {
        using var updater = new Updater(FakeGitHub.Answering(Setup), folder);
        Assert.ThrowsAny<OperationCanceledException>(() =>
            Run(updater.DownloadAsync(InstallerFor(Setup), new Progress<double>(), new CancellationToken(true))));
        Assert.Empty(Directory.GetFiles(folder));
    });

    [Fact]
    public void Only_downloaded_installers_are_cleaned_up() => InFolder(folder =>
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "ScreenChick-Setup-1.0.0.exe"), "");
        File.WriteAllText(Path.Combine(folder, "ScreenChick-Setup-1.1.0.exe.part"), "");
        File.WriteAllText(Path.Combine(folder, "other.txt"), "");
        using var updater = new Updater(FakeGitHub.Unreachable(), folder);

        updater.DeleteDownloads();

        Assert.Equal("other.txt", Path.GetFileName(Assert.Single(Directory.GetFiles(folder))));
    });

    // ----- installing

    [Fact]
    public void A_file_changed_after_the_check_is_not_started() => InFolder(folder =>
    {
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "ScreenChick-Setup-9.8.7.exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "where.exe"), path);

        Assert.False(InstallerLauncher.TryStart(new PendingUpdate(path, Digest)));
        Assert.False(InstallerLauncher.TryStart(new PendingUpdate(path + ".missing", Digest)));
    });

    [Fact]
    public void A_file_that_passes_the_check_is_started() => InFolder(folder =>
    {
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "ScreenChick-Setup-9.8.7.exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "where.exe"), path);

        Assert.True(InstallerLauncher.TryStart(new PendingUpdate(path, Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))))));

        // It exits at once on arguments it doesn't know; the folder can't be removed before that.
        SpinWait.SpinUntil(() => { try { File.Delete(path); return true; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; } }, 5000);
    });

    [Fact]
    public void The_installer_is_told_to_wait_for_the_app_and_to_leave_autostart_alone()
    {
        var arguments = InstallerLauncher.Arguments(4321, @"C:\Users\Иван Петров\ScreenChick.exe");

        Assert.Contains("/SILENT", arguments);
        Assert.Contains("/UPDATE=1", arguments);
        Assert.Contains("/WAITPID=4321", arguments);
        Assert.Contains(@"/WAITEXE=C:\Users\Иван Петров\ScreenChick.exe", arguments);
        Assert.DoesNotContain(arguments, a => a.Contains("TASKS", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(@"C:\Users\A\AppData\Local\Programs\ScreenChick\ScreenChick.exe", true)]
    [InlineData(@"c:\users\a\appdata\local\programs\screenchick\screenchick.exe", true)]
    [InlineData(@"C:\Users\A\AppData\Local\Programs\ScreenChick2\ScreenChick.exe", false)]
    [InlineData(@"C:\src\screencheck\bin\Debug\ScreenChick.exe", false)]
    [InlineData(null, false)]
    public void Only_the_installed_copy_updates_itself(string? process, bool expected) =>
        Assert.Equal(expected, InstallerLauncher.IsInside(process, @"C:\Users\A\AppData\Local\Programs\ScreenChick\"));

    [Fact]
    public void A_command_line_quotes_only_what_needs_it() => Assert.Equal(
        @"""C:\Users\Иван Петров\setup.exe"" /SILENT ""/WAITEXE=C:\Users\Иван Петров\ScreenChick.exe"" """"",
        DesktopUser.CommandLine([@"C:\Users\Иван Петров\setup.exe", "/SILENT", @"/WAITEXE=C:\Users\Иван Петров\ScreenChick.exe", ""]));

    [Theory]
    [InlineData("a\" /EVIL \"b")]
    [InlineData(@"C:\folder with space\")]
    public void An_argument_that_could_break_out_of_its_quotes_is_refused(string argument) =>
        Assert.Throws<ArgumentException>(() => DesktopUser.CommandLine(["setup.exe", argument]));

    // ----- check at start

    private static readonly TimeSpan[] NoDelays = [TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero];

    [Fact]
    public void The_check_at_start_reports_only_a_newer_version()
    {
        using var newer = new Updater(FakeGitHub.Answering(Json()));
        Assert.Equal(new Version(9, 8, 7), Run(newer.FindNewerAsync(NoDelays, default))!.Version);

        foreach (var version in new[] { Updater.CurrentVersion, new Version(1, 0, 0) })
        {
            var github = FakeGitHub.Answering(Json(tag: $"v{version}"));
            using var same = new Updater(github);
            Assert.Null(Run(same.FindNewerAsync(NoDelays, default)));
            Assert.Single(github.Requests);
        }
    }

    [Fact]
    public void The_check_at_start_tries_again_while_there_is_no_network_and_then_gives_up()
    {
        var github = FakeGitHub.Unreachable();
        using var updater = new Updater(github);

        Assert.Null(Run(updater.FindNewerAsync(NoDelays, default)));

        Assert.Equal(3, github.Requests.Count);
    }

    [Fact]
    public void The_check_at_start_succeeds_once_the_network_appears()
    {
        var tries = 0;
        using var updater = new Updater(new FakeGitHub(_ => ++tries < 2
            ? throw new HttpRequestException("no network")
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Json()) }));

        Assert.NotNull(Run(updater.FindNewerAsync(NoDelays, default)));
        Assert.Equal(2, tries);
    }

    [Fact]
    public void Closing_the_app_ends_the_wait()
    {
        var github = FakeGitHub.Unreachable();
        using var updater = new Updater(github);
        using var exiting = new CancellationTokenSource(50);

        Assert.ThrowsAny<OperationCanceledException>(() => Run(updater.FindNewerAsync([TimeSpan.FromMinutes(5)], exiting.Token)));
        Assert.Empty(github.Requests);
    }

    [Fact]
    public void Settings_from_before_neither_go_online_nor_raise_rights()
    {
        var old = System.Text.Json.JsonSerializer.Deserialize<Settings.AppSettings>(
            """{"Language":1,"HotkeyVk":121,"HotkeyMods":0,"PasteDelayMs":400,"SaveFolder":null}""")!;

        Assert.False(old.CheckUpdatesOnStart);
        Assert.False(old.RunAsAdmin);
        Assert.Equal(121, old.HotkeyVk);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Settings_show_the_start_choices(bool on) => OnSta(() =>
    {
        var window = new SettingsWindow(
            new Settings.AppSettings { RunAsAdmin = on, CheckUpdatesOnStart = on },
            new Input.KeyRouter(() => Input.PasteDecision.Pass), NoFiles, new Updater(FakeGitHub.Unreachable(), NoFiles.Folder));

        Assert.Equal(on, window.AdminBox.IsChecked);
        Assert.Equal(on, window.UpdateOnStartBox.IsChecked);
    });

    [Fact]
    public void A_copy_started_to_raise_rights_never_tries_again() =>
        Assert.False(Elevation.MayElevate(["--wait-for", "123"]));

    // ----- settings window

    private static SettingsWindow Settings(HttpMessageHandler github) =>
        new(new Settings.AppSettings(), new Input.KeyRouter(() => Input.PasteDecision.Pass), NoFiles, new Updater(github, NoFiles.Folder));

    [Fact]
    public void Opening_settings_asks_github_nothing() => OnSta(() =>
    {
        var github = FakeGitHub.Unreachable();
        var window = Settings(github);

        Assert.Empty(github.Requests);
        Assert.Equal(L.UpdateCurrent(Updater.CurrentVersion), window.UpdateStatus.Text);
        Assert.Equal(Visibility.Collapsed, window.ReleasePageButton.Visibility);
    });

    [Fact]
    public void Settings_tell_the_three_outcomes_of_a_check_apart() => OnSta(() =>
    {
        var window = Settings(FakeGitHub.Unreachable());

        window.ShowRelease(null);
        Assert.Equal(L.UpdateUnreachable, window.UpdateStatus.Text);

        window.ShowRelease(new Release(Updater.CurrentVersion, Page, null));
        Assert.Equal(L.UpdateLatest(Updater.CurrentVersion), window.UpdateStatus.Text);
        window.ShowRelease(new Release(new Version(1, 0, 0), Page, null));
        Assert.Equal(L.UpdateLatest(Updater.CurrentVersion), window.UpdateStatus.Text);
        Assert.Equal(Visibility.Collapsed, window.ReleasePageButton.Visibility);

        // The tests don't run from the installed copy, so there is only the page to offer.
        window.ShowRelease(Release.Parse(Json()));
        Assert.Equal(L.UpdateByHand(new Version(9, 8, 7)), window.UpdateStatus.Text);
        Assert.Equal(Visibility.Visible, window.ReleasePageButton.Visibility);
        Assert.Equal(L.UpdateCheck, window.UpdateButton.Content);
    });

    [Fact]
    public void The_app_version_matches_the_project() => Assert.True(Updater.CurrentVersion >= new Version(1, 5, 0));
}
