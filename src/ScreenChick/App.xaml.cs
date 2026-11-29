using System.Windows;
using ScreenChick.Localization;
using ScreenChick.Settings;
using ScreenChick.Updating;

namespace ScreenChick;

public partial class App : Application
{
    private Mutex? _singleInstance;
    private AppController? _controller;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        Elevation.WaitForPrevious(e.Args);
        if (!TryBecomeSingleInstance())
        {
            Shutdown();
            return;
        }

        var settings = AppSettings.Load();
        if (settings.RunAsAdmin && Elevation.MayElevate(e.Args) && Elevation.TryStartElevated())
        {
            Shutdown();
            return;
        }

        _controller = new AppController(settings);
    }

    private bool TryBecomeSingleInstance()
    {
        try
        {
            _singleInstance = new Mutex(true, @"Local\ScreenChick.SingleInstance", out var isFirst);
            return isFirst;
        }
        catch (UnauthorizedAccessException)
        {
            // A copy running as administrator owns it.
            return false;
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _controller?.Dispose();
        _singleInstance?.Dispose();
        base.OnExit(e);

        // Only now: the installer refuses to run while the mutex shows the app is open.
        if (_controller?.PendingUpdate is { } update && !InstallerLauncher.TryStart(update))
        {
            MessageBox.Show(L.UpdateStartFailed, "ScreenChick", MessageBoxButton.OK, MessageBoxImage.Warning);
            DesktopUser.TryRestart();
        }
    }
}
