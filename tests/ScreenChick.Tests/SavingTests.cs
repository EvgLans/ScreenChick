using System.IO;
using System.Windows;
using System.Windows.Media;
using ScreenChick.Model;
using ScreenChick.Rendering;
using ScreenChick.Saving;
using ScreenChick.Settings;
using ScreenChick.UI;
using Xunit;
using static ScreenChick.Tests.RenderingTests;

namespace ScreenChick.Tests;

public class SavingTests
{
    private static readonly Color Page = Color.FromRgb(200, 220, 240);
    private static readonly Color Ink = Color.FromRgb(0x20, 0x21, 0x24);
    private static readonly DateTime Now = new(2026, 11, 29, 14, 30, 5);

    private static Shot Commented(int width, int height, double scale, params (PixelRect Area, string Comment)[] marks)
    {
        var shot = new Shot(Solid(width, height, Page), scale);
        foreach (var (area, comment) in marks)
        {
            var state = shot.State.AddMark(area);
            shot.History.Apply(state.WithComment(state.Marks.Count - 1, comment));
        }
        return shot;
    }

    [Fact]
    public void Clean_picture_has_the_crop_and_redactions_but_no_marks() => OnSta(() =>
    {
        var shot = Commented(400, 300, 1.0, (new PixelRect(150, 100, 100, 80), "Комментарий"));
        shot.History.Apply(shot.State.AddRedaction(new RedactionStroke([new PixelPoint(100, 250), new PixelPoint(300, 250)], 20)));
        shot.History.Apply(shot.State.ApplyCrop(new PixelRect(50, 40, 300, 240)));

        var clean = ShotRenderer.RenderClean(shot);

        Assert.Equal((300, 240), (clean.PixelWidth, clean.PixelHeight));
        Assert.Equal(Ink, PixelAt(clean, 150, 210));
        for (var y = 0; y < 195; y++)
        for (var x = 0; x < 300; x++)
            Assert.Equal(Page, PixelAt(clean, x, y));
    });

    [Fact]
    public void A_comment_with_room_beside_its_mark_does_not_enlarge_the_picture() => OnSta(() =>
    {
        var shot = Commented(800, 600, 1.0, (new PixelRect(300, 200, 100, 60), "Кнопку ярче"));

        var picture = ShotRenderer.RenderWithComments(shot, 0);
        var layout = ShotRenderer.LayoutComments(shot, 0);

        Assert.Equal((800, 600), (picture.PixelWidth, picture.PixelHeight));
        Assert.Empty(layout.Below);
        var bubble = Assert.Single(layout.Bubbles).Rect;
        Assert.Equal(Colors.White, PixelAt(picture, (int)bubble.X + 3, (int)(bubble.Y + bubble.Height / 2)));
    });

    [Fact]
    public void Marks_without_comments_get_no_bubble() => OnSta(() =>
    {
        var layout = ShotRenderer.LayoutComments(Commented(800, 600, 1.0, (new PixelRect(300, 200, 100, 60), " ")), 0);

        Assert.Empty(layout.Bubbles);
        Assert.Empty(layout.Below);
    });

    [Fact]
    public void A_bubble_at_its_own_badge_has_no_label_but_one_between_two_badges_does() => OnSta(() =>
    {
        var alone = ShotRenderer.LayoutComments(Commented(800, 600, 1.0, (new PixelRect(300, 200, 0, 0), "Опечатка")), 0);
        Assert.False(Assert.Single(alone.Bubbles).Labeled);

        // Neighbors on every side, so wherever the bubble lands, another badge is as close as its own.
        var pins = Enumerable.Range(0, 49).Select(i => (new PixelRect(250 + i % 7 * 45, 150 + i / 7 * 45, 0, 0), i == 24 ? "Опечатка" : "")).ToArray();
        var crowded = ShotRenderer.LayoutComments(Commented(800, 600, 1.0, pins), 0);
        Assert.All(crowded.Bubbles, b => Assert.True(b.Labeled));
        Assert.Equal(1, crowded.Bubbles.Count + crowded.Below.Count);
    });

    [Theory]
    [InlineData(1.0)]
    [InlineData(1.5)]
    [InlineData(2.0)]
    public void Comments_never_cover_marks_badges_the_letter_or_each_other(double scale) => OnSta(() =>
    {
        var random = new Random(7);
        for (var round = 0; round < 60; round++)
        {
            var marks = Enumerable.Range(0, random.Next(1, 9)).Select(_ =>
            {
                var pin = random.Next(3) == 0;
                var area = new PixelRect(random.Next(700), random.Next(500), pin ? 0 : random.Next(5, 100), pin ? 0 : random.Next(5, 100));
                return (area, string.Join(' ', Enumerable.Repeat("слово", random.Next(1, 40))));
            }).ToArray();
            var shot = Commented(800, 600, scale, marks);
            var view = shot.VisibleBounds;

            var layout = ShotRenderer.LayoutComments(shot, 0);

            var taken = new List<Rect> { ShotRenderer.LetterRect(shot.State, 0, scale, view) };
            for (var m = 0; m < marks.Length; m++)
            {
                taken.Add(ShotRenderer.BadgeRect(shot.State, 0, m, scale, view));
                var area = marks[m].area.ClampTo(view);
                if (!marks[m].area.IsPoint) taken.Add(new Rect(area.X, area.Y, area.Width, area.Height));
            }
            foreach (var (mark, bubble, _) in layout.Bubbles)
            {
                Assert.All(taken, t => Assert.False(Overlaps(bubble, t), $"round {round}, mark {mark}: {bubble} over {t}"));
                Assert.True(Inside(bubble, view), $"round {round}, mark {mark}: {bubble}");
                taken.Add(bubble);
            }

            // Every comment is somewhere, exactly once.
            Assert.Equal(Enumerable.Range(0, marks.Length), layout.Bubbles.Select(b => b.Mark).Concat(layout.Below).Order());
        }
    });

    [Fact]
    public void A_comment_with_no_room_goes_below_and_the_picture_itself_stays_untouched() => OnSta(() =>
    {
        var shot = Commented(400, 300, 1.0, (new PixelRect(0, 0, 400, 300), "Весь экран переделать"));

        var picture = ShotRenderer.RenderWithComments(shot, 0);

        Assert.Equal([0], ShotRenderer.LayoutComments(shot, 0).Below);
        Assert.Equal(400, picture.PixelWidth);
        Assert.True(picture.PixelHeight > 300);
        Assert.Equal(Page, PixelAt(picture, 200, 150));
        Assert.Equal(Colors.White, PixelAt(picture, 399, picture.PixelHeight - 1));
        Assert.Contains(Enumerable.Range(0, 100), x => PixelAt(picture, x, 300 + 16) != Colors.White);
    });

    [Fact]
    public void A_long_comment_is_kept_in_full_below_the_picture() => OnSta(() =>
    {
        (PixelRect, string) Mark(int words) => (new PixelRect(100, 100, 50, 50), string.Join(' ', Enumerable.Repeat("слово", words)));

        var shorter = ShotRenderer.RenderWithComments(Commented(400, 300, 1.0, Mark(400)), 0);
        var longer = ShotRenderer.RenderWithComments(Commented(400, 300, 1.0, Mark(800)), 0);

        Assert.True(longer.PixelHeight - 300 > 1.8 * (shorter.PixelHeight - 300));
    });

    [Fact]
    public void Below_a_tiny_crop_the_comment_still_has_a_readable_width() => OnSta(() =>
    {
        var shot = Commented(400, 300, 1.0, (new PixelRect(100, 100, 20, 20), "Иконка не та"));
        shot.History.Apply(shot.State.ApplyCrop(new PixelRect(100, 100, 20, 20)));

        var picture = ShotRenderer.RenderWithComments(shot, 0);

        Assert.Equal(320, picture.PixelWidth);
        Assert.Equal(Colors.White, PixelAt(picture, 300, 5));
    });

    [Fact]
    public void A_redaction_reaching_past_the_crop_does_not_spill_onto_the_comments() => OnSta(() =>
    {
        var shot = Commented(400, 300, 1.0, (new PixelRect(0, 0, 400, 200), "Весь экран"));
        shot.History.Apply(shot.State.AddRedaction(new RedactionStroke([new PixelPoint(300, 150), new PixelPoint(300, 290)], 60)));
        shot.History.Apply(shot.State.ApplyCrop(new PixelRect(0, 0, 400, 200)));

        var picture = ShotRenderer.RenderWithComments(shot, 0);

        Assert.Equal(Ink, PixelAt(picture, 300, 190));
        Assert.Equal(Colors.White, PixelAt(picture, 300, 201));
    });

    private static void InFolder(Action<string> test)
    {
        var folder = Path.Combine(Path.GetTempPath(), "screenchick-tests-" + Guid.NewGuid().ToString("N"));
        try { test(folder); }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }

    [Fact]
    public void Saving_creates_the_folder_and_names_the_file_after_the_shot() => InFolder(folder => OnSta(() =>
    {
        var target = Path.Combine(folder, "new", "deeper");

        var path = ShotSaver.SaveToFolderAsync(new Shot(Solid(64, 32, Page), 1.0), 1, false, target, Now).GetAwaiter().GetResult();

        Assert.Equal(Path.Combine(target, "ScreenChick 2026-11-29 14-30-05 B.png"), path);
        Assert.True(new FileInfo(path).Length > 0);
    }));

    [Fact]
    public void Saving_again_never_replaces_an_existing_file() => InFolder(folder =>
    {
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, ShotSaver.FileName(Now, 0));

        Assert.Equal(path, ShotSaver.WriteNew(path, [1]));
        Assert.Equal(Path.Combine(folder, "ScreenChick 2026-11-29 14-30-05 A (2).png"), ShotSaver.WriteNew(path, [2]));
        Assert.Equal(Path.Combine(folder, "ScreenChick 2026-11-29 14-30-05 A (3).png"), ShotSaver.WriteNew(path, [3]));

        Assert.Equal([1], File.ReadAllBytes(path));
    });

    [Fact]
    public void A_file_chosen_in_the_dialog_is_replaced() => InFolder(folder => OnSta(() =>
    {
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "мой снимок.png");
        File.WriteAllText(path, "old");

        ShotSaver.SaveToFileAsync(new Shot(Solid(64, 32, Page), 1.0), 0, false, path).GetAwaiter().GetResult();

        Assert.Equal([0x89, (byte)'P', (byte)'N', (byte)'G'], File.ReadAllBytes(path)[..4]);
        Assert.Single(Directory.GetFiles(folder));
    }));

    [Fact]
    public void The_suggested_folder_exists_while_the_dialog_is_open_and_leaves_no_trace_if_unused() => InFolder(folder =>
    {
        Assert.True(SaveDialogs.StartingIn(folder, () => Directory.Exists(folder)));
        Assert.False(Directory.Exists(folder));
    });

    [Fact]
    public void The_suggested_folder_stays_if_something_was_put_there_or_it_was_there_before() => InFolder(folder =>
    {
        SaveDialogs.StartingIn(folder, () => { File.WriteAllText(Path.Combine(folder, "x.txt"), ""); return 0; });
        Assert.True(Directory.Exists(folder));

        File.Delete(Path.Combine(folder, "x.txt"));
        SaveDialogs.StartingIn(folder, () => 0);
        Assert.True(Directory.Exists(folder));
    });

    [Theory]
    [InlineData("Q:\\нет такого диска\\папка")]
    [InlineData("bad\0name")]
    [InlineData("")]
    public void A_bad_suggested_folder_does_not_stop_the_dialog(string folder) =>
        Assert.Equal(1, SaveDialogs.StartingIn(folder, () => 1));

    [Theory]
    [InlineData]
    [InlineData("--wait-for", "not a number")]
    [InlineData("--wait-for", "2147483647")]
    [InlineData("--other")]
    public void Starting_does_not_depend_on_the_previous_copy_being_there(params string[] args) => Elevation.WaitForPrevious(args);

    [Fact]
    public void Shots_are_saved_to_pictures_until_another_folder_is_picked()
    {
        var pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);

        Assert.Equal(Path.Combine(pictures, "ScreenChick"), new AppSettings().EffectiveSaveFolder);
        Assert.Equal(@"D:\Shots", new AppSettings { SaveFolder = @"D:\Shots" }.EffectiveSaveFolder);
    }
}
