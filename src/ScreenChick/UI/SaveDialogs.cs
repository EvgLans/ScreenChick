using System.IO;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;
using ScreenChick.Input;
using ScreenChick.Localization;

namespace ScreenChick.UI;

/// <summary>Asks where to save. The dialogs start in the suggested folder every time.</summary>
internal static class SaveDialogs
{
    public static string? AskFile(Window owner, string folder, string fileName) => StartingIn(folder, () =>
    {
        var dialog = new SaveFileDialog
        {
            Title = L.SaveFileTitle,
            InitialDirectory = folder,
            FileName = fileName,
            DefaultExt = ".png",
            Filter = "PNG|*.png",
        };
        return dialog.ShowDialog(owner) == true ? dialog.FileName : null;
    });

    public static string? AskFolder(Window owner, string folder, int shots) => StartingIn(folder, () =>
    {
        var dialog = new OpenFolderDialog { Title = L.SaveFolderTitle(shots), InitialDirectory = folder };
        return dialog.ShowDialog(owner) == true ? dialog.FolderName : null;
    });

    /// <summary>The strip never takes focus, so it cannot own a dialog. An invisible window in the middle of the screen does.</summary>
    public static T WithOwner<T>(Func<Window, T> ask)
    {
        var owner = new Window
        {
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Opacity = 0,
            ShowInTaskbar = false,
            Topmost = true,
            Width = 1,
            Height = 1,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
        };
        owner.Show();
        try
        {
            InputInjector.TakeForeground(new WindowInteropHelper(owner).Handle);
            return ask(owner);
        }
        finally
        {
            owner.Close();
        }
    }

    /// <summary>A dialog ignores a starting folder that doesn't exist, so it is there while the dialog is open.</summary>
    internal static T StartingIn<T>(string folder, Func<T> ask)
    {
        var created = TryCreate(folder);
        try
        {
            return ask();
        }
        finally
        {
            if (created) TryDeleteEmpty(folder);
        }
    }

    private static bool TryCreate(string folder)
    {
        try
        {
            if (Directory.Exists(folder)) return false;
            Directory.CreateDirectory(folder);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    private static void TryDeleteEmpty(string folder)
    {
        try
        {
            // Without the recursive flag this refuses to delete a folder that has anything in it.
            Directory.Delete(folder);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }
}
