using System.IO;
using ScreenChick.Model;
using ScreenChick.Paste;
using Xunit;

namespace ScreenChick.Tests;

public class TerminalTests
{
    private static ShotState WithComments(params string[] comments)
    {
        var state = ShotState.Empty;
        for (var i = 0; i < comments.Length; i++)
            state = state.AddMark(new PixelRect(i * 10, 0, 5, 5)).WithComment(i, comments[i]);
        return state;
    }

    [Theory]
    [InlineData("ConsoleWindowClass", TerminalKind.Console)]
    [InlineData("CASCADIA_HOSTING_WINDOW_CLASS", TerminalKind.WindowsTerminal)]
    [InlineData("Chrome_WidgetWin_1", TerminalKind.None)]
    [InlineData("", TerminalKind.None)]
    public void Terminals_are_told_apart_from_chats(string windowClass, TerminalKind expected) =>
        Assert.Equal(expected, TerminalWindow.KindOfClass(windowClass));

    [Fact]
    public void Paths_and_comments_are_separate_pastes() => Assert.Equal(
        [@"C:\t\A.png C:\t\B.png", " Снимок A: A1 — Кнопку ярче; A2 — Цену больше | Снимок B: B1 — Убрать "],
        TerminalMessage.Build([@"C:\t\A.png", @"C:\t\B.png"], [WithComments("Кнопку ярче", "Цену больше"), WithComments("Убрать")]));

    [Fact]
    public void Without_comments_only_the_paths_are_pasted() =>
        Assert.Equal([@"C:\t\A.png"], TerminalMessage.Build([@"C:\t\A.png"], [WithComments("")]));

    [Fact]
    public void A_path_with_spaces_is_quoted() => Assert.Equal(
        ["\"C:\\Users\\Иван Петров\\A.png\" C:\\t\\B.png"],
        TerminalMessage.Build([@"C:\Users\Иван Петров\A.png", @"C:\t\B.png"], [ShotState.Empty, ShotState.Empty]));

    [Fact]
    public void Labels_match_the_images_even_when_some_marks_have_no_comment() => Assert.Equal(
        "Снимок B: B2 — Вторая",
        TerminalMessage.FormatComments([ShotState.Empty, WithComments("", "Вторая")]));

    [Theory]
    [InlineData("rm -rf /\r\nвторая строка")]
    [InlineData("a\nb")]
    [InlineData("a\u2028b\u2029c\u0085d")]
    [InlineData("\u001b[201~\rвырваться из вставки")]
    [InlineData("\u009b201~\t\u0003\u0000")]
    public void Nothing_in_a_comment_can_press_enter_or_end_the_paste(string comment)
    {
        var text = string.Concat(TerminalMessage.Build([@"C:\t\A.png"], [WithComments(comment)]));

        Assert.DoesNotContain(text, c => char.IsControl(c) || c is '\u2028' or '\u2029');
    }

    [Fact]
    public void Line_breaks_in_a_comment_become_single_spaces() => Assert.Equal(
        "Снимок A: A1 — первая вторая 🐥",
        TerminalMessage.FormatComments([WithComments("  первая\r\n\r\n  вторая\t🐥\n")]));

    [Fact]
    public void Each_paste_gets_its_own_markers_only_when_the_program_reads_them()
    {
        string[] pastes = ["A", " B"];

        Assert.Equal("\u001b[200~A\u001b[201~\u001b[200~ B\u001b[201~", ConsoleInput.Compose(pastes, marked: true));
        Assert.Equal("A B", ConsoleInput.Compose(pastes, marked: false));
    }

    [Theory]
    // Nothing copied since: the shots, everywhere Ctrl+V goes, and a right click in a console.
    [InlineData(PasteGesture.CtrlV, TerminalKind.None, CopiedSince.Nothing, false, true)]
    [InlineData(PasteGesture.CtrlV, TerminalKind.None, CopiedSince.Nothing, true, true)]
    [InlineData(PasteGesture.CtrlV, TerminalKind.Console, CopiedSince.Nothing, true, true)]
    [InlineData(PasteGesture.CtrlV, TerminalKind.WindowsTerminal, CopiedSince.Nothing, false, true)]
    [InlineData(PasteGesture.RightClick, TerminalKind.Console, CopiedSince.Nothing, false, true)]
    [InlineData(PasteGesture.RightClick, TerminalKind.Console, CopiedSince.Nothing, true, true)]
    // Copied in a terminal, perhaps by itself: in a terminal Ctrl+V still means the shots.
    [InlineData(PasteGesture.CtrlV, TerminalKind.Console, CopiedSince.InTerminal, false, true)]
    [InlineData(PasteGesture.CtrlV, TerminalKind.Console, CopiedSince.InTerminal, true, true)]
    [InlineData(PasteGesture.CtrlV, TerminalKind.WindowsTerminal, CopiedSince.InTerminal, true, true)]
    [InlineData(PasteGesture.CtrlV, TerminalKind.None, CopiedSince.InTerminal, false, false)]
    // A right click pastes selected text again once the shots have been pasted.
    [InlineData(PasteGesture.RightClick, TerminalKind.Console, CopiedSince.InTerminal, false, true)]
    [InlineData(PasteGesture.RightClick, TerminalKind.Console, CopiedSince.InTerminal, true, false)]
    // Copied elsewhere on purpose: that, everywhere.
    [InlineData(PasteGesture.CtrlV, TerminalKind.Console, CopiedSince.Elsewhere, false, false)]
    [InlineData(PasteGesture.CtrlV, TerminalKind.None, CopiedSince.Elsewhere, false, false)]
    [InlineData(PasteGesture.RightClick, TerminalKind.Console, CopiedSince.Elsewhere, false, false)]
    // A right click anywhere else is never touched.
    [InlineData(PasteGesture.RightClick, TerminalKind.None, CopiedSince.Nothing, false, false)]
    [InlineData(PasteGesture.RightClick, TerminalKind.WindowsTerminal, CopiedSince.Nothing, false, false)]
    [InlineData(PasteGesture.RightClick, TerminalKind.WindowsTerminal, CopiedSince.InTerminal, false, false)]
    public void Shots_or_clipboard(PasteGesture gesture, TerminalKind target, CopiedSince copied, bool alreadyPasted, bool shots) =>
        Assert.Equal(shots, PastePolicy.ShotsWin(gesture, target, copied, alreadyPasted));

    private static void InFolder(Action<TempShots, string> test)
    {
        var folder = Path.Combine(Path.GetTempPath(), "screenchick-tests-" + Guid.NewGuid().ToString("N"));
        try { test(new TempShots(folder), folder); }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }

    private static readonly DateTime Now = new(2026, 11, 29, 14, 30, 5, 7);

    [Fact]
    public void Temporary_shots_are_written_under_names_that_sort_and_have_no_spaces() => InFolder((files, folder) =>
    {
        var path = files.Write([1, 2, 3], Now, 1);

        Assert.Equal(Path.Combine(folder, "20261129-143005-007-B.png"), path);
        Assert.Equal([1, 2, 3], File.ReadAllBytes(path));
        Assert.Equal((1, 3L), files.Measure());
    });

    [Fact]
    public void Only_shots_older_than_a_day_expire() => InFolder((files, _) =>
    {
        var old = files.Write([1], Now, 0);
        var fresh = files.Write([1], Now, 1);
        File.SetLastWriteTime(old, Now.AddHours(-24).AddMinutes(-1));
        File.SetLastWriteTime(fresh, Now.AddHours(-23));

        files.DeleteExpired(Now);

        Assert.False(File.Exists(old));
        Assert.True(File.Exists(fresh));
    });

    [Fact]
    public void Deleting_all_leaves_anything_that_is_not_a_shot_alone() => InFolder((files, folder) =>
    {
        files.Write([1], Now, 0);
        files.Write([1], Now, 1);
        var other = Path.Combine(folder, "notes.txt");
        var nested = Path.Combine(folder, "nested", "picture.png");
        File.WriteAllText(other, "");
        Directory.CreateDirectory(Path.GetDirectoryName(nested)!);
        File.WriteAllText(nested, "");

        Assert.Equal(0, files.DeleteAll());

        Assert.Equal((0, 0L), files.Measure());
        Assert.True(File.Exists(other));
        Assert.True(File.Exists(nested));
    });

    [Fact]
    public void A_file_in_use_is_reported_and_does_not_stop_the_rest() => InFolder((files, _) =>
    {
        var locked = files.Write([1], Now, 0);
        var free = files.Write([1], Now, 1);

        using (File.Open(locked, FileMode.Open, FileAccess.Read, FileShare.Read))
            Assert.Equal(1, files.DeleteAll());

        Assert.False(File.Exists(free));
    });

    [Fact]
    public void A_link_in_place_of_the_folder_is_not_followed() => InFolder((files, folder) =>
    {
        var elsewhere = folder + "-elsewhere";
        Directory.CreateDirectory(elsewhere);
        var picture = Path.Combine(elsewhere, "family.png");
        File.WriteAllText(picture, "");
        try
        {
            using (var mklink = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{folder}\" \"{elsewhere}\"") { CreateNoWindow = true })!)
                mklink.WaitForExit();
            Assert.True(File.Exists(Path.Combine(folder, "family.png")));

            files.DeleteAll();
            files.DeleteExpired(DateTime.Now.AddYears(1));

            Assert.True(File.Exists(picture));
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder);
            Directory.Delete(elsewhere, true);
        }
    });

    [Fact]
    public void A_folder_that_was_never_created_counts_as_empty() => InFolder((files, _) =>
    {
        Assert.Equal((0, 0L), files.Measure());
        Assert.Equal(0, files.DeleteAll());
        files.DeleteExpired(Now);
    });
}
