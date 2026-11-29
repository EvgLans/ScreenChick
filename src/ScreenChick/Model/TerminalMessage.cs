using System.Text;
using ScreenChick.Localization;

namespace ScreenChick.Model;

/// <summary>
/// What goes into a terminal. A line break there can act as Enter, sending a half-written message
/// or running a comment as a command, so every piece stays on one line and free of control characters.
/// </summary>
public static class TerminalMessage
{
    /// <summary>Paths and comments are separate pastes: Claude Code turns paths into images only when nothing else is on the line.</summary>
    public static IReadOnlyList<string> Build(IReadOnlyList<string> paths, IReadOnlyList<ShotState> shots)
    {
        var line = string.Join(' ', paths.Select(p => p.Contains(' ') ? $"\"{p}\"" : p));
        var comments = FormatComments(shots);
        return comments.Length == 0 ? [line] : [line, $" {comments} "];
    }

    public static string FormatComments(IReadOnlyList<ShotState> shots)
    {
        var parts = new List<string>();
        for (var s = 0; s < shots.Count; s++)
        {
            if (shots[s].CommentCount == 0) continue;

            var comments = shots[s].Marks
                .Select((mark, m) => (Label: ShotQueue.LabelOf(s, m), Text: OneLine(mark.Comment)))
                .Where(c => c.Text.Length > 0)
                .Select(c => $"{c.Label} — {c.Text}");
            parts.Add($"{L.ShotHeading} {ShotQueue.LetterOf(s)}: {string.Join("; ", comments)}");
        }
        return string.Join(" | ", parts);
    }

    private static string OneLine(string comment)
    {
        var text = new StringBuilder(comment.Length);
        foreach (var c in comment)
        {
            var blank = char.IsControl(c) || char.IsWhiteSpace(c);
            if (!blank) text.Append(c);
            else if (text.Length > 0 && text[^1] != ' ') text.Append(' ');
        }
        return text.ToString().TrimEnd();
    }
}
