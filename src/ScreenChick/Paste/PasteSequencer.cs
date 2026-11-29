using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using ScreenChick.Input;
using ScreenChick.Model;
using ScreenChick.Native;
using ScreenChick.Rendering;

namespace ScreenChick.Paste;

internal enum PasteOutcome { Completed, FocusLost, ClipboardBusy, ConsoleElevated, ConsoleUnavailable, FilesFailed }

/// <summary>
/// Chats accept one image per clipboard read, so "one Ctrl+V" is really a rapid series:
/// each shot goes through the clipboard into the field, then the comments.
/// Terminals take no images at all, so they get paths to files, then the comments on one line.
/// Nothing is ever sent; the user presses Send.
/// </summary>
internal static class PasteSequencer
{
    private const int MaxWaitForKeyReleaseMs = 1000;
    private const int ClipboardSettleMs = 30;
    private const int TextSettleMs = 120;

    public static async Task<PasteOutcome> RunAsync(
        IReadOnlyList<Shot> shots, int delayBetweenPastesMs, bool toTerminal, TempShots files)
    {
        await WaitForKeysReleasedAsync();

        // The target is whatever has focus now. If that changes mid-way we stop,
        // rather than dropping private screenshots into some other chat.
        var target = NativeMethods.GetForegroundWindow();
        var terminal = TerminalWindow.KindOf(target);

        return toTerminal || terminal != TerminalKind.None
            ? await PasteIntoTerminalAsync(target, terminal, shots, delayBetweenPastesMs, files)
            : await PasteIntoChatAsync(target, shots, delayBetweenPastesMs);
    }

    private static async Task<PasteOutcome> PasteIntoChatAsync(nint target, IReadOnlyList<Shot> shots, int delayMs)
    {
        for (var i = 0; i < shots.Count; i++)
        {
            var final = ShotRenderer.RenderFinal(shots[i], i);
            var (png, dib) = await Task.Run(() =>
                (ClipboardPayload.EncodePng(final), ClipboardPayload.EncodeDib(final)));

            var outcome = await PasteAsync(target, ClipboardPayload.ForImage(png, dib), delayMs);
            if (outcome != PasteOutcome.Completed) return outcome;
        }

        var text = MessageFormatter.Format(shots.Select(s => s.State).ToList());
        return text.Length == 0
            ? PasteOutcome.Completed
            : await PasteAsync(target, ClipboardPayload.ForText(text), TextSettleMs);
    }

    private static async Task<PasteOutcome> PasteIntoTerminalAsync(
        nint target, TerminalKind terminal, IReadOnlyList<Shot> shots, int delayMs, TempShots files)
    {
        var now = DateTime.Now;
        var paths = new List<string>();
        try
        {
            for (var i = 0; i < shots.Count; i++)
            {
                var index = i;
                var final = ShotRenderer.RenderFinal(shots[i], i);
                paths.Add(await Task.Run(() => files.Write(ClipboardPayload.EncodePng(final), now, index)));
            }
            await Task.Run(() => files.DeleteExpired(now));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return PasteOutcome.FilesFailed;
        }

        var pastes = TerminalMessage.Build(paths, shots.Select(s => s.State).ToList());
        if (NativeMethods.GetForegroundWindow() != target) return PasteOutcome.FocusLost;

        if (terminal == TerminalKind.Console) return await Task.Run(() => ConsoleInput.Paste(target, pastes));

        foreach (var paste in pastes)
        {
            var outcome = await PasteAsync(target, ClipboardPayload.ForText(paste), delayMs);
            if (outcome != PasteOutcome.Completed) return outcome;
        }
        return PasteOutcome.Completed;
    }

    private static async Task<PasteOutcome> PasteAsync(nint target, DataObject data, int delayAfterMs)
    {
        if (NativeMethods.GetForegroundWindow() != target) return PasteOutcome.FocusLost;
        if (!TrySetClipboard(data)) return PasteOutcome.ClipboardBusy;

        await Task.Delay(ClipboardSettleMs);
        if (NativeMethods.GetForegroundWindow() != target) return PasteOutcome.FocusLost;
        InputInjector.SendCtrlV();
        await Task.Delay(delayAfterMs);
        return PasteOutcome.Completed;
    }

    /// <summary>Injecting while the user still holds Ctrl would leave their keyboard state confused.</summary>
    private static async Task WaitForKeysReleasedAsync()
    {
        var waited = 0;
        while (waited < MaxWaitForKeyReleaseMs &&
               (InputInjector.IsKeyHeld(NativeMethods.VK_CONTROL) || InputInjector.IsKeyHeld(KeyRouter.VkV)))
        {
            await Task.Delay(15);
            waited += 15;
        }
    }

    private static bool TrySetClipboard(DataObject data)
    {
        try
        {
            Clipboard.SetDataObject(data, true);
            return true;
        }
        catch (ExternalException)
        {
            return false;
        }
    }
}
