using System.Runtime.InteropServices;
using ScreenChick.Native;

namespace ScreenChick.Paste;

/// <summary>
/// Types straight into a classic console window. Its own Ctrl+V is no use here: in Windows 10
/// the console never marks pasted text as pasted, and Claude Code then takes image paths for typing.
/// </summary>
internal static class ConsoleInput
{
    private const int AccessDenied = 5;
    private const nint UnassignedKey = 0xE8;
    private const string PasteStart = "\u001b[200~";
    private const string PasteEnd = "\u001b[201~";
    private const int RecordsPerWrite = 4096;

    public static PasteOutcome Paste(nint window, IReadOnlyList<string> pastes)
    {
        NativeMethods.GetWindowThreadProcessId(window, out var process);
        if (!NativeMethods.AttachConsole(process))
        {
            // Windows refuses this to an ordinary program when the console runs as administrator.
            return Marshal.GetLastWin32Error() == AccessDenied ? PasteOutcome.ConsoleElevated : PasteOutcome.ConsoleUnavailable;
        }

        try
        {
            // While attached, a Ctrl+C pressed in that console would end this app too.
            NativeMethods.SetConsoleCtrlHandler(0, true);

            if (IsSelecting()) EndSelection(window);

            using var input = NativeMethods.CreateFile(
                "CONIN$", NativeMethods.GENERIC_READ | NativeMethods.GENERIC_WRITE,
                NativeMethods.FILE_SHARE_READ | NativeMethods.FILE_SHARE_WRITE, 0, NativeMethods.OPEN_EXISTING, 0, 0);
            if (input.IsInvalid || !NativeMethods.GetConsoleMode(input, out var mode)) return PasteOutcome.ConsoleUnavailable;

            var marked = (mode & NativeMethods.ENABLE_VIRTUAL_TERMINAL_INPUT) != 0;
            return Write(input, ToRecords(Compose(pastes, marked))) ? PasteOutcome.Completed : PasteOutcome.ConsoleUnavailable;
        }
        finally
        {
            NativeMethods.FreeConsole();
        }
    }

    /// <summary>With text selected, a right click copies it instead of pasting.</summary>
    public static bool HasSelection(nint window)
    {
        NativeMethods.GetWindowThreadProcessId(window, out var process);
        if (!NativeMethods.AttachConsole(process)) return false;
        try
        {
            NativeMethods.SetConsoleCtrlHandler(0, true);
            return IsSelecting();
        }
        finally
        {
            NativeMethods.FreeConsole();
        }
    }

    private static bool IsSelecting() =>
        NativeMethods.GetConsoleSelectionInfo(out var info) && (info.Flags & NativeMethods.CONSOLE_SELECTION_IN_PROGRESS) != 0;

    /// <summary>
    /// While text is selected the console shows nothing new, so the paste would seem not to have worked. Any key ends
    /// the selection; this one means nothing to Windows and never reaches the program in the console.
    /// </summary>
    private static void EndSelection(nint window)
    {
        NativeMethods.PostMessage(window, NativeMethods.WM_KEYDOWN, UnassignedKey, 1);
        NativeMethods.PostMessage(window, NativeMethods.WM_KEYUP, UnassignedKey, unchecked((nint)0xC0000001));
    }

    /// <summary>A shell prompt reads plain keys, so paste markers would show up there as stray characters.</summary>
    public static string Compose(IReadOnlyList<string> pastes, bool marked) =>
        string.Concat(marked ? pastes.Select(p => PasteStart + p + PasteEnd) : pastes);

    private static NativeMethods.INPUT_RECORD[] ToRecords(string text)
    {
        var records = new NativeMethods.INPUT_RECORD[text.Length * 2];
        for (var i = 0; i < text.Length; i++)
        {
            var key = new NativeMethods.INPUT_RECORD
            {
                EventType = NativeMethods.KEY_EVENT,
                KeyDown = 1,
                RepeatCount = 1,
                Char = text[i],
            };
            records[2 * i] = key;
            records[2 * i + 1] = key with { KeyDown = 0 };
        }
        return records;
    }

    private static bool Write(SafeHandle input, NativeMethods.INPUT_RECORD[] records)
    {
        foreach (var chunk in records.Chunk(RecordsPerWrite))
        {
            if (!NativeMethods.WriteConsoleInput(input, chunk, (uint)chunk.Length, out var written)) return false;
            if (written != chunk.Length) return false;
        }
        return true;
    }
}
