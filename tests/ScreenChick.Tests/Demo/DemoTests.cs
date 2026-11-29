using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ScreenChick.Localization;
using ScreenChick.Model;
using ScreenChick.Paste;
using ScreenChick.Rendering;
using ScreenChick.UI;
using Xunit;
using static ScreenChick.Tests.RenderingTests;

namespace ScreenChick.Tests.Demo;

/// <summary>These write pictures only when asked to; otherwise they check that the demo still fits the app.</summary>
public class DemoTests
{
    private static void InLanguage(bool english, Action action)
    {
        L.Use(english ? UiLanguage.English : UiLanguage.Russian);
        try { action(); }
        finally { L.Use(UiLanguage.Russian); }
    }

    private static string? Folder(string variable) =>
        Environment.GetEnvironmentVariable(variable) is { Length: > 0 } folder ? Directory.CreateDirectory(folder).FullName : null;

    private static void Save(BitmapSource image, string folder, string name) =>
        File.WriteAllBytes(Path.Combine(folder, name), ClipboardPayload.EncodePng(image));

    /// <summary>Set SCREENCHICK_PREVIEW_DIR to write the pictures from the READMEs and PNGs of the windows.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Writes_pictures_when_asked(bool english) => OnSta(() => InLanguage(english, () =>
    {
        if (Folder("SCREENCHICK_PREVIEW_DIR") is not { } folder) return;
        var suffix = english ? "-en" : "";

        var park = new ParkPage(english);
        var scenes = new Scenes(english);
        var page = park.Draw();
        Save(page, folder, $"page{suffix}.png");

        var overlay = new OverlayWindow(park.FirstShot(page), 0, new Capture.PixelBounds(0, 0, 1920, 1080));
        Save(Stage.Draw(overlay.Root, Stage.Width, Stage.Height), folder, $"overlay{suffix}.png");

        var first = park.FirstShot(page, blur: 4);
        var second = park.SecondShot(page);
        var blurred = new OverlayWindow(first, 0, new Capture.PixelBounds(0, 0, 1920, 1080), MarkShape.Lasso);
        Save(Stage.Draw(blurred.Root, Stage.Width, Stage.Height), folder, $"blur{suffix}.png");
        Save(ShotRenderer.RenderWithComments(first, 0), folder, $"saved{suffix}.png");

        var queue = new ShotQueue();
        queue.Add(first);
        queue.Add(second);
        BitmapSource Strip(string notice)
        {
            var strip = new StripWindow();
            strip.Refresh(queue);
            strip.SetStatus(L.Shots(2) + " · " + L.Comments(5) + notice, notice.Length == 0);
            return Stage.DrawContent(strip);
        }
        Save(Strip(""), folder, $"strip{suffix}.png");
        Save(Strip("\n" + L.StripCopiedInTerminal), folder, $"strip-terminal{suffix}.png");
        Save(Strip("\n" + L.StripCopiedNotice), folder, $"strip-copied{suffix}.png");

        BitmapSource[] finals = [ShotRenderer.RenderFinal(first, 0), ShotRenderer.RenderFinal(second, 1)];
        ShotState[] states = [first.State, second.State];
        Save(Scenes.Part(scenes.Chat(finals, MessageFormatter.Format(states), [0, 0], 0, sent: 1, replyIn: 1), new Rect(0, 0, 1088, 720)), folder, $"chat{suffix}.png");
        Save(scenes.Chat(finals, MessageFormatter.Format(states), [1, 1], 1), folder, $"chat-field{suffix}.png");
        var line = "[Image #1] [Image #2] " + TerminalMessage.FormatComments(states);
        Save(Scenes.Part(scenes.Terminal(line, 1, sent: true, replyLines: 6), new Rect(40, 34, 1016, 612)), folder, $"terminal{suffix}.png");
        Save(scenes.Terminal(line, 1, sent: false, replyLines: 0), folder, $"terminal-prompt{suffix}.png");

        var settings = new SettingsWindow(
            new Settings.AppSettings { SaveFolder = english ? @"D:\Shots" : @"D:\Снимки" }, new Input.KeyRouter(() => Input.PasteDecision.Pass),
            new TempShots(@"C:\Users\anna\AppData\Local\ScreenChick\console"), new Updating.Updater(FakeGitHub.Unreachable(), NoFiles.Folder));
        Save(Stage.DrawContent(settings), folder, $"settings{suffix}.png");
    }));

    /// <summary>Set SCREENCHICK_ANIMATION_DIR to write the demo's frames; installer\make-animation.ps1 turns them into GIFs.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Writes_animation_frames_when_asked(bool english) => OnSta(() => InLanguage(english, () =>
    {
        if (Folder("SCREENCHICK_ANIMATION_DIR") is not { } folder) return;
        new Movie(english, Path.Combine(folder, english ? "en" : "ru")).Shoot();
    }));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_demo_shows_five_notes_on_two_shots(bool english) => OnSta(() => InLanguage(english, () =>
    {
        var park = new ParkPage(english);
        var page = park.Draw();
        ShotState[] states = [park.FirstShot(page, blur: 4).State, park.SecondShot(page).State];

        Assert.Equal(new Size(1920, 1080), new Size(page.PixelWidth, page.PixelHeight));
        Assert.Equal((4, 1), (states[0].CommentCount, states[1].CommentCount));
        foreach (var label in new[] { "A1", "A2", "A3", "A4", "B1" })
        {
            Assert.Contains(label + " — ", MessageFormatter.Format(states));
            Assert.Contains(label + " — ", TerminalMessage.FormatComments(states));
        }
    }));

    /// <summary>People took a pricing page in the pictures for the app's own prices.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Nothing_in_the_demo_looks_like_a_price(bool english)
    {
        var park = new ParkPage(english);
        var scenes = new Scenes(english);
        var texts = Enumerable.Range(0, 5).Select(park.Note).Concat(scenes.TerminalReply).Append(scenes.Reply);
        foreach (var text in texts)
            Assert.DoesNotContain(text, t => t is '₽' or '$' or '€');
    }
}
