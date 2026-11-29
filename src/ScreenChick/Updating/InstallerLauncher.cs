using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using Microsoft.Win32;

namespace ScreenChick.Updating;

/// <summary>A checked installer waiting to be started when the app has closed.</summary>
public sealed record PendingUpdate(string Path, string Sha256);

public static class InstallerLauncher
{
    private const string UninstallKey =
        @"Software\Microsoft\Windows\CurrentVersion\Uninstall\{CFC88BFF-BFF3-4B95-9C85-95751FA85EC1}_is1";

    /// <summary>Only a copy put here by the installer can be replaced by one; a build from source can't.</summary>
    public static bool IsInstalledCopy(string? processPath)
    {
        using var key = Registry.CurrentUser.OpenSubKey(UninstallKey);
        return key?.GetValue("InstallLocation") is string location && IsInside(processPath, location);
    }

    internal static bool IsInside(string? processPath, string folder) =>
        processPath != null && folder.Length > 0 && string.Equals(
            Path.TrimEndingDirectorySeparator(Path.GetDirectoryName(processPath) ?? ""),
            Path.TrimEndingDirectorySeparator(folder), StringComparison.OrdinalIgnoreCase);

    internal static IReadOnlyList<string> Arguments(int processId, string processPath) =>
        ["/SILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/UPDATE=1", $"/WAITPID={processId}", $"/WAITEXE={processPath}"];

    /// <summary>
    /// The file has been sitting in a folder other programs can write to, so it is checked once more
    /// and kept from being replaced until it has started. It always runs with the user's ordinary rights, which is
    /// all it needs; as administrator it would hand those rights to anything that tampered with it.
    /// </summary>
    public static bool TryStart(PendingUpdate update)
    {
        try
        {
            using var file = new FileStream(update.Path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (!Convert.ToHexString(SHA256.HashData(file)).Equals(update.Sha256, StringComparison.OrdinalIgnoreCase)) return false;

            var arguments = Arguments(Environment.ProcessId, Environment.ProcessPath!);
            var folder = Path.GetDirectoryName(update.Path)!;
            if (Elevation.IsElevated) return DesktopUser.TryStart(update.Path, arguments, folder);

            var start = new ProcessStartInfo(update.Path) { UseShellExecute = false, WorkingDirectory = folder };
            foreach (var argument in arguments) start.ArgumentList.Add(argument);
            using var process = Process.Start(start);
            return process != null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or Win32Exception)
        {
            return false;
        }
    }
}
