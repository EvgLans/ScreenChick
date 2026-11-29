using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace ScreenChick;

/// <summary>
/// Starts programs with the ordinary rights of the signed-in user, even from a copy running as administrator.
/// Otherwise the browser and the downloaded installer would inherit those rights.
/// </summary>
internal static class DesktopUser
{
    public static void OpenPage(string url)
    {
        if (!Elevation.IsElevated) Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        else TryStart(Path("explorer.exe"), [url], Environment.SystemDirectory);
    }

    private static string Path(string name) =>
        System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), name);

    /// <summary>Starts the app again after it has let go of everything, so it isn't left closed when an update fails.</summary>
    public static void TryRestart()
    {
        var program = Environment.ProcessPath!;
        try
        {
            if (Elevation.IsElevated) TryStart(program, [], System.IO.Path.GetDirectoryName(program)!);
            else Process.Start(program)?.Dispose();
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // Nothing more can be done from a program that is already closing.
        }
    }

    /// <summary>Borrows the rights of the desktop, which always runs as the user. False when there is no desktop to borrow from.</summary>
    public static bool TryStart(string program, IReadOnlyList<string> arguments, string folder)
    {
        nint process = 0, token = 0, primary = 0;
        try
        {
            GetWindowThreadProcessId(GetShellWindow(), out var shell);
            if (shell == 0) return false;

            process = OpenProcess(ProcessQueryLimitedInformation, false, shell);
            if (process == 0 || !OpenProcessToken(process, TokenDuplicate, out token)) return false;
            if (!DuplicateTokenEx(token, TokenForNewProcess, 0, SecurityImpersonation, TokenPrimary, out primary)) return false;

            var startup = new StartupInfo { Size = Marshal.SizeOf<StartupInfo>() };
            var command = new StringBuilder(CommandLine([program, .. arguments]));
            if (!CreateProcessWithTokenW(primary, 0, program, command, 0, 0, folder, ref startup, out var started)) return false;

            CloseHandle(started.Thread);
            CloseHandle(started.Process);
            return true;
        }
        finally
        {
            foreach (var handle in new[] { primary, token, process })
                if (handle != 0) CloseHandle(handle);
        }
    }

    /// <summary>Nothing passed here can contain a quote or end in a backslash, so quoting is all there is to it.</summary>
    internal static string CommandLine(IEnumerable<string> parts)
    {
        var all = parts.ToList();
        if (all.Any(p => p.Contains('"') || p.EndsWith('\\'))) throw new ArgumentException("Unsupported argument.", nameof(parts));
        return string.Join(' ', all.Select(p => p.Length == 0 || p.Any(char.IsWhiteSpace) ? $"\"{p}\"" : p));
    }

    private const uint ProcessQueryLimitedInformation = 0x1000;
    private const uint TokenDuplicate = 0x0002;
    // Query, duplicate, assign as primary, adjust default and session id: what CreateProcessWithTokenW needs.
    private const uint TokenForNewProcess = 0x0008 | 0x0002 | 0x0001 | 0x0080 | 0x0100;
    private const int SecurityImpersonation = 2;
    private const int TokenPrimary = 1;

    [StructLayout(LayoutKind.Sequential)]
    private struct StartupInfo
    {
        public int Size;
        public nint Reserved, Desktop, Title;
        public int X, Y, XSize, YSize, XCountChars, YCountChars, FillAttribute, Flags;
        public short ShowWindow, Reserved2Size;
        public nint Reserved2, StdInput, StdOutput, StdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInfo
    {
        public nint Process, Thread;
        public int ProcessId, ThreadId;
    }

    [DllImport("user32.dll")]
    private static extern nint GetShellWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out uint process);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint OpenProcess(uint access, bool inherit, uint process);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool OpenProcessToken(nint process, uint access, out nint token);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool DuplicateTokenEx(nint token, uint access, nint attributes, int level, int type, out nint copy);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CreateProcessWithTokenW(
        nint token, uint logonFlags, string application, StringBuilder commandLine, uint flags, nint environment,
        string folder, ref StartupInfo startup, out ProcessInfo process);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(nint handle);
}
