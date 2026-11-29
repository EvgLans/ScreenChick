using ScreenChick.Native;

namespace ScreenChick.Paste;

public enum TerminalKind { None, Console, WindowsTerminal }

/// <summary>
/// Recognizes terminals by window class. A terminal inside another app, such as VS Code's,
/// looks like any other window, so the strip has a button for those.
/// </summary>
public static class TerminalWindow
{
    internal static TerminalKind KindOf(nint window)
    {
        var name = new char[256];
        var length = NativeMethods.GetClassName(window, name, name.Length);
        return KindOfClass(new string(name, 0, length));
    }

    /// <summary>The active console window if the point is on its text, rather than on its title or scroll bar.</summary>
    internal static nint ActiveConsoleAt(int x, int y)
    {
        var point = new NativeMethods.POINT { X = x, Y = y };
        var window = NativeMethods.GetAncestor(NativeMethods.WindowFromPoint(point), NativeMethods.GA_ROOT);
        if (window == 0 || window != NativeMethods.GetForegroundWindow() || KindOf(window) != TerminalKind.Console) return 0;

        return NativeMethods.ScreenToClient(window, ref point) && NativeMethods.GetClientRect(window, out var client)
            && point.X >= 0 && point.Y >= 0 && point.X < client.Right && point.Y < client.Bottom
            ? window
            : 0;
    }

    public static TerminalKind KindOfClass(string className) => className switch
    {
        "ConsoleWindowClass" => TerminalKind.Console,
        "CASCADIA_HOSTING_WINDOW_CLASS" => TerminalKind.WindowsTerminal,
        _ => TerminalKind.None,
    };
}
