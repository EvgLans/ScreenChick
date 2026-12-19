using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ScreenChick.Capture;
using ScreenChick.Input;
using ScreenChick.Localization;
using ScreenChick.Model;
using ScreenChick.Native;
using ScreenChick.Paste;
using ScreenChick.Saving;
using ScreenChick.Settings;
using ScreenChick.UI;
using ScreenChick.Updating;
using Forms = System.Windows.Forms;

namespace ScreenChick;

/// <summary>Wires the tray, keyboard hook, overlay, strip and paste sequence together.</summary>
internal sealed class AppController : IDisposable
{
    private static readonly TimeSpan[] UpdateCheckDelays = [TimeSpan.FromSeconds(5), TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5)];

    private readonly AppSettings _settings;
    private readonly CancellationTokenSource _exiting = new();
    private readonly ShotQueue _queue = new();
    private readonly TempShots _tempShots = TempShots.Default;
    private readonly Updater _updater = new();
    private readonly DispatcherTimer _clipboardWatch = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private readonly DispatcherTimer _tempCleanup = new() { Interval = TimeSpan.FromHours(1) };
    private readonly Forms.NotifyIcon _tray;
    private readonly KeyRouter _router;
    private readonly KeyboardHook _hook;
    private readonly ClipboardListener _clipboard;
    private readonly uint _ownProcessId = (uint)Environment.ProcessId;

    private StripWindow _strip;
    private OverlayWindow? _overlay;
    private SettingsWindow? _settingsWindow;
    private Action? _onBalloonClick;
    private MarkShape _markShape;
    private int _blurLevel = OverlayWindow.DefaultBlurLevel;
    private DrawingOptions _drawingOptions = DrawingOptions.Default;
    private bool _saveDialogOpen;
    private bool _collageOpen;
    private bool _runAsAdmin;

    // Read from the hook thread.
    private volatile int _queueCount;
    private volatile bool _overlayOpen;
    private int _pasting;
    private uint _clipboardBaseline;
    private volatile bool _copiedInTerminal;
    private volatile bool _alreadyPasted;

    public AppController(AppSettings settings)
    {
        _settings = settings;
        _runAsAdmin = settings.RunAsAdmin;

        // Before any window is created, because they read their text once.
        L.Use(settings.Language);
        UiSounds.Enabled = settings.SoundsEnabled;

        _tray = CreateTray();

        _strip = CreateStrip();
        _queue.Changed += OnQueueChanged;

        _clipboardWatch.Tick += (_, _) => RefreshStripStatus();

        _tempCleanup.Tick += (_, _) => DeleteExpiredTempShots();
        _tempCleanup.Start();
        DeleteExpiredTempShots();

        _router = new KeyRouter(DecideCtrlV) { Hotkey = _settings.Hotkey };
        _hook = new KeyboardHook(_router, new RightClickRouter(DecideRightClick), OnKeyAction);
        _clipboard = new ClipboardListener(OnClipboardChanged);

        _tray.ShowBalloonTip(3000, L.StartedTitle, L.StartedBody(_settings.Hotkey.Display), Forms.ToolTipIcon.None);
        if (_settings.CheckUpdatesOnStart) _ = CheckUpdatesAsync();
    }

    private StripWindow CreateStrip()
    {
        var strip = new StripWindow();
        strip.NewShotRequested += StartNewShot;
        strip.CollageRequested += StartCollage;
        strip.PasteRequested += () => OnPasteButton(toTerminal: false);
        strip.TerminalPasteRequested += () => OnPasteButton(toTerminal: true);
        strip.SaveRequested += withComments => _ = SaveStripAsync(withComments);
        strip.ClearRequested += _queue.Clear;
        strip.EditRequested += EditShot;
        strip.RemoveRequested += _queue.RemoveAt;
        return strip;
    }

    private PasteDecision DecideCtrlV() => DecidePaste(PasteGesture.CtrlV, NativeMethods.GetForegroundWindow());

    private PasteDecision DecideRightClick(int x, int y) =>
        TerminalWindow.ActiveConsoleAt(x, y) is var console and not 0
            ? DecidePaste(PasteGesture.RightClick, console)
            : PasteDecision.Pass;

    private PasteDecision DecidePaste(PasteGesture gesture, nint target)
    {
        if (Volatile.Read(ref _pasting) != 0) return PasteDecision.Swallow;
        if (_overlayOpen || _queueCount == 0) return PasteDecision.Pass;
        if (!PastePolicy.ShotsWin(gesture, TerminalWindow.KindOf(target), Copied, _alreadyPasted)) return PasteDecision.Pass;
        if (IsOwnWindowForeground()) return PasteDecision.Pass;

        return Interlocked.CompareExchange(ref _pasting, 1, 0) == 0 ? PasteDecision.Trigger : PasteDecision.Swallow;
    }

    private CopiedSince Copied =>
        NativeMethods.GetClipboardSequenceNumber() == Volatile.Read(ref _clipboardBaseline) ? CopiedSince.Nothing
        : _copiedInTerminal ? CopiedSince.InTerminal
        : CopiedSince.Elsewhere;

    /// <summary>Whoever is in front when the clipboard changes is taken to be where the copying happened.</summary>
    private void OnClipboardChanged()
    {
        // Pasting goes through the clipboard too, and that is not the user copying.
        if (Volatile.Read(ref _pasting) != 0) return;
        _copiedInTerminal = TerminalWindow.KindOf(NativeMethods.GetForegroundWindow()) != TerminalKind.None;
    }

    private bool IsOwnWindowForeground()
    {
        NativeMethods.GetWindowThreadProcessId(NativeMethods.GetForegroundWindow(), out var pid);
        return pid == _ownProcessId;
    }

    private void OnKeyAction(KeyAction action)
    {
        Application.Current.Dispatcher.BeginInvoke(() =>
        {
            switch (action)
            {
                case KeyAction.Capture:
                    StartNewShot();
                    break;
                case KeyAction.Paste:
                    _ = RunPasteAsync(toTerminal: false);
                    break;
                case KeyAction.RightClickPaste:
                    _ = RightClickPasteAsync();
                    break;
                case KeyAction.Recorded:
                    if (_router.LastRecorded is { } hotkey) _settingsWindow?.OnHotkeyRecorded(hotkey);
                    break;
            }
        });
    }

    /// <summary>
    /// Whether text is selected in the console takes too long to find out inside the hook, so the click is kept
    /// first and given back if it was meant to copy that text.
    /// </summary>
    private async Task RightClickPasteAsync()
    {
        var console = NativeMethods.GetForegroundWindow();
        if (await Task.Run(() => ConsoleInput.HasSelection(console)))
        {
            Volatile.Write(ref _pasting, 0);
            InputInjector.SendRightClick();
            return;
        }
        await RunPasteAsync(toTerminal: false);
    }

    private bool IsBusy => _overlay != null || _saveDialogOpen || _collageOpen || Volatile.Read(ref _pasting) != 0;

    private void StartCollage()
    {
        if (IsBusy || _queue.Count < 2) return;
        if (_queue.IsFull)
        {
            Notify(L.StripFull(ShotQueue.MaxShots));
            return;
        }

        var previous = NativeMethods.GetForegroundWindow();
        _strip.Hide();
        _clipboardWatch.Stop();
        _collageOpen = true;
        _overlayOpen = true;

        BitmapSource? resultImage = null;
        var hasTransparency = false;
        var uiScale = _queue.Shots[0].UiScale;
        try
        {
            var dialog = new CollageWindow(_queue.Shots.ToList());
            if (dialog.ShowDialog() == true && dialog.ResultImage is { } img)
            {
                resultImage = img;
                hasTransparency = dialog.ResultHasTransparency;
            }
        }
        finally
        {
            _collageOpen = false;
            _overlayOpen = false;
        }

        if (resultImage != null)
        {
            var shot = new Shot(resultImage, uiScale, hasTransparency);
            OpenOverlay(shot, _queue.Count, CurrentMonitorBounds(), previous, keep =>
            {
                if (keep) _queue.Add(shot);
            });
            return;
        }

        RestoreForeground(previous);
        RefreshStripVisibility();
    }

    private void StartNewShot()
    {
        if (IsBusy) return;

        if (_queue.IsFull)
        {
            Notify(L.StripFull(ShotQueue.MaxShots));
            return;
        }

        var previous = NativeMethods.GetForegroundWindow();
        if (_strip.IsVisible)
        {
            _strip.Hide();
            ScreenCapture.WaitForRedraw();
        }
        var snapshot = ScreenCapture.CaptureMonitorUnderCursor();
        var shot = new Shot(snapshot.Image, snapshot.UiScale);

        OpenOverlay(shot, _queue.Count, snapshot.Bounds, previous, keep =>
        {
            if (keep) _queue.Add(shot);
        });
    }

    private void EditShot(int index)
    {
        if (IsBusy) return;

        var previous = NativeMethods.GetForegroundWindow();
        var shot = _queue.Shots[index];
        var snapshotBounds = CurrentMonitorBounds();

        OpenOverlay(shot, index, snapshotBounds, previous, _ => _queue.NotifyEdited());
    }

    private static PixelBounds CurrentMonitorBounds()
    {
        NativeMethods.GetCursorPos(out var cursor);
        var b = Forms.Screen.FromPoint(new System.Drawing.Point(cursor.X, cursor.Y)).Bounds;
        return new PixelBounds(b.X, b.Y, b.Width, b.Height);
    }

    private void OpenOverlay(Shot shot, int index, PixelBounds bounds, nint previous, Action<bool> onFinished)
    {
        _strip.Hide();
        _clipboardWatch.Stop();
        _overlayOpen = true;

        _overlay = new OverlayWindow(shot, index, bounds, _markShape, _blurLevel, _drawingOptions, _settings.ToolbarDock);
        _overlay.Finished += keep =>
        {
            _markShape = _overlay.Shape;
            _blurLevel = _overlay.BlurLevel;
            _drawingOptions = _overlay.DrawingOptions;
            if (_settings.ToolbarDock != _overlay.ToolbarDock)
            {
                _settings.ToolbarDock = _overlay.ToolbarDock;
                _settings.Save();
            }
            _overlay = null;
            _overlayOpen = false;
            onFinished(keep);
            ArmClipboard();
            RestoreForeground(previous);
            RefreshStripVisibility();
        };
        _overlay.SaveRequested += withComments => _ = SaveFromOverlayAsync(shot, index, withComments);
        _overlay.ShowOnMonitor();
    }

    /// <summary>Notifications would appear under the overlay, so it reports the result itself.</summary>
    private async Task SaveFromOverlayAsync(Shot shot, int index, bool withComments)
    {
        if (_overlay is not { } overlay || _saveDialogOpen) return;

        var name = ShotSaver.FileName(DateTime.Now, index);
        var path = InSaveDialog(() => SaveDialogs.AskFile(overlay, _settings.EffectiveSaveFolder, name));
        overlay.Focus();
        if (path == null) return;

        var saved = await TrySaveAsync(() => ShotSaver.SaveToFileAsync(shot, index, withComments, path));
        overlay.ShowToast(saved ? L.SavedTo(path) : L.SaveFailed(path));
    }

    /// <summary>One shot gets a file name to confirm; several get a folder, with names given by the app.</summary>
    private async Task SaveStripAsync(bool withComments)
    {
        var shots = _queue.Shots.ToList();
        if (IsBusy || shots.Count == 0) return;

        var now = DateTime.Now;
        var suggested = _settings.EffectiveSaveFolder;
        var previous = NativeMethods.GetForegroundWindow();
        var path = InSaveDialog(() => SaveDialogs.WithOwner(owner => shots.Count == 1
            ? SaveDialogs.AskFile(owner, suggested, ShotSaver.FileName(now, 0))
            : SaveDialogs.AskFolder(owner, suggested, shots.Count)));
        RestoreForeground(previous);
        if (path == null) return;

        var saved = await TrySaveAsync(async () =>
        {
            if (shots.Count == 1) await ShotSaver.SaveToFileAsync(shots[0], 0, withComments, path);
            else for (var i = 0; i < shots.Count; i++) await ShotSaver.SaveToFolderAsync(shots[i], i, withComments, path, now);
        });

        var folder = shots.Count == 1 ? Path.GetDirectoryName(path)! : path;
        if (saved) Notify(L.SavedShots(shots.Count), () => SettingsWindow.OpenFolder(folder));
        else Notify(L.SaveFailed(path));
    }

    private T InSaveDialog<T>(Func<T> ask)
    {
        _saveDialogOpen = true;
        try { return ask(); }
        finally { _saveDialogOpen = false; }
    }

    private static async Task<bool> TrySaveAsync(Func<Task> save)
    {
        try
        {
            await save();
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    private void DeleteExpiredTempShots() => Task.Run(() =>
    {
        _tempShots.DeleteExpired(DateTime.Now);
        // While a settings window is open, the file there may be a download in progress.
        if (_settingsWindow == null) _updater.DeleteDownloads();
    });

    private static void RestoreForeground(nint window)
    {
        if (window != 0) InputInjector.TakeForeground(window);
    }

    private void OnQueueChanged()
    {
        _queueCount = _queue.Count;
        _alreadyPasted = false;
        _hook.WatchRightClicks = _queue.Count > 0;
        if (_overlay == null) RefreshStripVisibility();
    }

    private void RefreshStripVisibility()
    {
        if (_queue.Count == 0)
        {
            _strip.Hide();
            _clipboardWatch.Stop();
            return;
        }

        _strip.Refresh(_queue);
        RefreshStripStatus();
        if (!_strip.IsVisible) _strip.Show();
        _clipboardWatch.Start();
    }

    private void RefreshStripStatus()
    {
        var copied = Copied;
        var comments = _queue.Shots.Sum(s => s.State.CommentCount);
        var summary = L.Shots(_queue.Count) + " · " + L.Comments(comments);

        var notice = copied switch
        {
            CopiedSince.InTerminal => "\n" + L.StripCopiedInTerminal,
            CopiedSince.Elsewhere => "\n" + L.StripCopiedNotice,
            _ => "",
        };
        _strip.SetStatus(summary + notice, armed: copied == CopiedSince.Nothing);
    }

    private void ArmClipboard() =>
        Volatile.Write(ref _clipboardBaseline, NativeMethods.GetClipboardSequenceNumber());

    private void OnPasteButton(bool toTerminal)
    {
        // The strip never takes focus from a click, but a screen reader can give it some.
        if (IsOwnWindowForeground()) return;
        if (Interlocked.CompareExchange(ref _pasting, 1, 0) != 0) return;
        _ = RunPasteAsync(toTerminal);
    }

    /// <summary>Shots stay in the strip after pasting, so they can go into several chats until the user clears them.</summary>
    private async Task RunPasteAsync(bool toTerminal)
    {
        try
        {
            var outcome = await PasteSequencer.RunAsync(_queue.Shots.ToList(), _settings.PasteDelayMs, toTerminal, _tempShots);
            switch (outcome)
            {
                case PasteOutcome.Completed:
                    _alreadyPasted = true;
                    break;
                case PasteOutcome.ConsoleElevated when !Elevation.IsElevated:
                    Notify(L.PasteConsoleElevated, RestartElevated);
                    break;
                case PasteOutcome.ConsoleElevated:
                case PasteOutcome.ConsoleUnavailable:
                    Notify(L.PasteConsoleUnavailable);
                    break;
                case PasteOutcome.FilesFailed:
                    Notify(L.PasteFilesFailed);
                    break;
                case PasteOutcome.FocusLost:
                    Notify(L.PasteStoppedFocus);
                    break;
                case PasteOutcome.ClipboardBusy:
                    Notify(L.PasteStoppedClipboard);
                    break;
            }
        }
        finally
        {
            ArmClipboard();
            Volatile.Write(ref _pasting, 0);
        }
    }

    private Forms.ContextMenuStrip CreateMenu()
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add(L.MenuNewShot, null, (_, _) => StartNewShot());
        menu.Items.Add(L.MenuClear, null, (_, _) => _queue.Clear());
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(L.MenuSettings, null, (_, _) => OpenSettings());
        if (!Elevation.IsElevated) menu.Items.Add(L.MenuElevate, null, (_, _) => RestartElevated());
        menu.Items.Add(L.MenuExit, null, (_, _) => Application.Current.Shutdown());
        return menu;
    }

    private Forms.NotifyIcon CreateTray()
    {
        var icon = new Forms.NotifyIcon
        {
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!),
            Text = Elevation.IsElevated ? L.TrayElevated : "ScreenChick",
            ContextMenuStrip = CreateMenu(),
            Visible = true,
        };
        icon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left) StartNewShot();
        };
        icon.BalloonTipClicked += (_, _) => _onBalloonClick?.Invoke();
        return icon;
    }

    /// <summary>The shots live only in memory, so a restart loses them and the user decides.</summary>
    private void RestartElevated()
    {
        if (IsBusy) return;
        if (_queue.Count > 0 && MessageBox.Show(
                L.RestartLosesShots(_queue.Count), "ScreenChick", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            return;
        }

        if (Elevation.TryStartElevated()) Application.Current.Shutdown();
    }

    /// <summary>Only tells about a new version. Downloading and installing it stays the user's decision.</summary>
    private async Task CheckUpdatesAsync()
    {
        try
        {
            if (await _updater.FindNewerAsync(UpdateCheckDelays, _exiting.Token) is { } release)
                Notify(L.UpdateNotice(release.Version), () => OpenSettings(release));
        }
        catch (OperationCanceledException)
        {
            // The app is closing.
        }
    }

    private void OpenSettings(Release? release = null)
    {
        if (_settingsWindow != null)
        {
            if (release != null) _settingsWindow.ShowRelease(release);
            _settingsWindow.Activate();
            return;
        }

        _settingsWindow = new SettingsWindow(_settings, _router, _tempShots, _updater);
        _settingsWindow.UpdateReady += InstallUpdate;
        _settingsWindow.Saved += OnSettingsSaved;
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        if (release != null) _settingsWindow.ShowRelease(release);
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    /// <summary>The installer can only replace the app once it has closed, so it starts on the way out.</summary>
    private async void InstallUpdate(PendingUpdate update)
    {
        // A download can finish while a shot is being made or pasted, and that has to end first.
        while (IsBusy) await Task.Delay(300);

        if (_queue.Count > 0 && MessageBox.Show(
                L.UpdateLosesShots(_queue.Count), "ScreenChick", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            return;
        }

        PendingUpdate = update;
        Application.Current.Shutdown();
    }

    public PendingUpdate? PendingUpdate { get; private set; }

    private void OnSettingsSaved()
    {
        _router.Hotkey = _settings.Hotkey;
        UiSounds.Enabled = _settings.SoundsEnabled;

        // Turned on just now, so it should take effect now. The settings window closes first.
        var elevate = _settings.RunAsAdmin && !_runAsAdmin && !Elevation.IsElevated;
        _runAsAdmin = _settings.RunAsAdmin;
        if (elevate) Application.Current.Dispatcher.BeginInvoke(RestartElevated);

        if (!L.Use(_settings.Language)) return;

        // The shots live in the queue, so swapping the strip loses nothing.
        _strip.Close();
        _strip = CreateStrip();
        var oldMenu = _tray.ContextMenuStrip;
        _tray.ContextMenuStrip = CreateMenu();
        oldMenu?.Dispose();
        if (Elevation.IsElevated) _tray.Text = L.TrayElevated;
        if (_overlay == null) RefreshStripVisibility();
    }

    private void Notify(string message, Action? onClick = null)
    {
        _onBalloonClick = onClick;
        _tray.ShowBalloonTip(4000, "ScreenChick", message, Forms.ToolTipIcon.None);
    }

    public void Dispose()
    {
        _exiting.Cancel();
        _clipboard.Dispose();
        _hook.Dispose();
        _tray.Visible = false;
        _tray.Dispose();
        _updater.Dispose();
    }
}
