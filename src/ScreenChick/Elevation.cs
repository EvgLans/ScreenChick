using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;

namespace ScreenChick;

/// <summary>
/// Windows hides key presses in administrator windows from ordinary programs and refuses their input there.
/// The only way in is to run as administrator too, and Windows asks the user to confirm that each time.
/// It is never made silent: the app lives in a folder any program can write to, so starting it
/// as administrator without a prompt would let whatever replaced its file in with those rights.
/// </summary>
internal static class Elevation
{
    private const string WaitForArgument = "--wait-for";
    private const int WaitForPreviousMs = 10_000;

    public static bool IsElevated { get; } = Check();

    private static bool Check()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    /// <summary>
    /// False for a copy that was itself started this way. Where rights can't be raised at all, it would
    /// otherwise start itself over and over.
    /// </summary>
    public static bool MayElevate(string[] args) => !IsElevated && !args.Contains(WaitForArgument);

    /// <summary>False when the user declined the Windows prompt. On true the caller has to exit, as the new copy waits for that.</summary>
    public static bool TryStartElevated()
    {
        try
        {
            using var started = Process.Start(new ProcessStartInfo(Environment.ProcessPath!)
            {
                ArgumentList = { WaitForArgument, Environment.ProcessId.ToString() },
                UseShellExecute = true,
                Verb = "runas",
            });
            return true;
        }
        catch (Win32Exception)
        {
            return false;
        }
    }

    public static void WaitForPrevious(string[] args)
    {
        if (args is not [WaitForArgument, var id] || !int.TryParse(id, out var processId)) return;
        try
        {
            using var previous = Process.GetProcessById(processId);
            previous.WaitForExit(WaitForPreviousMs);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or Win32Exception)
        {
            // It is already gone.
        }
    }
}
