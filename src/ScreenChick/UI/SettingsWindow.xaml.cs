using System.Diagnostics;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using ScreenChick.Input;
using ScreenChick.Localization;
using ScreenChick.Paste;
using ScreenChick.Settings;
using ScreenChick.Updating;

namespace ScreenChick.UI;

public partial class SettingsWindow : Window
{
    private readonly AppSettings _settings;
    private readonly KeyRouter _router;
    private readonly TempShots _files;
    private Hotkey _hotkey;
    private string? _saveFolder;

    private readonly Updater _updater;
    private readonly CancellationTokenSource _closing = new();
    private Release? _release;

    public event Action? Saved;

    /// <summary>A new version is downloaded and checked; installing it means closing the app.</summary>
    public event Action<PendingUpdate>? UpdateReady;

    public SettingsWindow(AppSettings settings, KeyRouter router, TempShots files, Updater updater)
    {
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height;
        _settings = settings;
        _router = router;
        _files = files;
        _updater = updater;
        _hotkey = settings.Hotkey;
        _saveFolder = settings.SaveFolder;

        LanguageBox.SelectedIndex = (int)settings.Language;
        HotkeyText.Text = _hotkey.Display;
        DelaySlider.Minimum = AppSettings.MinPasteDelayMs;
        DelaySlider.Maximum = AppSettings.MaxPasteDelayMs;
        DelaySlider.Value = settings.PasteDelayMs;
        ShowSaveFolder(settings.EffectiveSaveFolder);
        TempFolderText.Text = files.Folder;
        ShowTempFiles();
        UpdateStatus.Text = L.UpdateCurrent(Updater.CurrentVersion);
        UpdateOnStartBox.IsChecked = settings.CheckUpdatesOnStart;
        AutostartBox.IsChecked = Autostart.IsEnabled;
        AdminBox.IsChecked = settings.RunAsAdmin;

        // Shots may have been pasted into a console while this window sat open.
        Activated += (_, _) => ShowTempFiles();
        Closed += (_, _) =>
        {
            _router.CancelRecording();
            _closing.Cancel();
        };
    }

    public void OnHotkeyRecorded(Hotkey hotkey)
    {
        if (hotkey.Vk != KeyRouter.VkEscape) _hotkey = hotkey;
        HotkeyText.Text = _hotkey.Display;
        RecordButton.IsEnabled = true;
    }

    private void OnRecord(object sender, RoutedEventArgs e)
    {
        HotkeyText.Text = L.HotkeyRecording;
        RecordButton.IsEnabled = false;
        _router.BeginRecording();
    }

    private void OnDelayChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (DelayText != null) DelayText.Text = L.Milliseconds((int)e.NewValue);
    }

    private void OnPickFolder(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = L.SaveFolderLabel };
        if (Directory.Exists(SaveFolderText.Text)) dialog.InitialDirectory = SaveFolderText.Text;
        if (dialog.ShowDialog(this) != true) return;
        _saveFolder = dialog.FolderName;
        ShowSaveFolder(_saveFolder);
    }

    private void ShowSaveFolder(string folder)
    {
        SaveFolderText.Text = folder;
        SaveFolderText.ToolTip = folder;
    }

    private void ShowTempFiles()
    {
        var (count, bytes) = _files.Measure();
        TempDeleteButton.IsEnabled = count > 0;
        TempFolderButton.IsEnabled = Directory.Exists(_files.Folder);
        TempStatus.Text = count == 0 ? L.TempNone : L.TempSize(count, bytes / 1024.0 / 1024.0);
    }

    private void OnOpenTemp(object sender, RoutedEventArgs e) => OpenFolder(_files.Folder);

    private void OnDeleteTemp(object sender, RoutedEventArgs e)
    {
        var (count, _) = _files.Measure();
        var left = _files.DeleteAll();
        ShowTempFiles();
        TempStatus.Text = left == 0 ? L.TempDeleted(count) : L.TempLeft(left);
    }

    private async void OnUpdate(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_release?.Installer is { } installer) await DownloadAsync(installer);
            else await CheckAsync();
        }
        catch (OperationCanceledException)
        {
            // The window was closed meanwhile.
        }
    }

    private async Task CheckAsync()
    {
        UpdateButton.IsEnabled = false;
        ReleasePageButton.Visibility = Visibility.Collapsed;
        UpdateStatus.Text = L.UpdateChecking;

        ShowRelease(await _updater.GetLatestAsync(_closing.Token));
        UpdateButton.IsEnabled = true;
    }

    /// <summary>Offers to install only what this copy can install itself; otherwise there is the release page.</summary>
    internal void ShowRelease(Release? latest)
    {
        if (latest == null)
        {
            UpdateStatus.Text = L.UpdateUnreachable;
            return;
        }
        if (latest.Version <= Updater.CurrentVersion)
        {
            UpdateStatus.Text = L.UpdateLatest(Updater.CurrentVersion);
            return;
        }

        _release = latest with { Installer = IsInstalled ? latest.Installer : null };
        ReleasePageButton.Visibility = Visibility.Visible;
        if (_release.Installer != null) UpdateButton.Content = L.UpdateInstall(latest.Version);
        UpdateStatus.Text = _release.Installer == null
            ? L.UpdateByHand(latest.Version)
            : L.UpdateAvailable(latest.Version, Updater.CurrentVersion);
    }

    private static bool IsInstalled => InstallerLauncher.IsInstalledCopy(Environment.ProcessPath);

    private async Task DownloadAsync(ReleaseInstaller installer)
    {
        UpdateButton.IsEnabled = false;
        UpdateProgress.Visibility = Visibility.Visible;
        UpdateStatus.Text = L.UpdateDownloading;

        var progress = new Progress<double>(done => UpdateProgress.Value = done);
        var path = await _updater.DownloadAsync(installer, progress, _closing.Token);

        UpdateProgress.Visibility = Visibility.Collapsed;
        UpdateButton.IsEnabled = true;
        if (path == null)
        {
            UpdateStatus.Text = L.UpdateDownloadFailed;
            return;
        }

        UpdateStatus.Text = L.UpdateDownloaded;
        UpdateReady?.Invoke(new PendingUpdate(path, installer.Sha256));
    }

    private void OnReleasePage(object sender, RoutedEventArgs e)
    {
        if (_release != null) DesktopUser.OpenPage(_release.PageUrl);
    }

    internal static void OpenFolder(string folder)
    {
        if (Directory.Exists(folder)) Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
    }

    /// <summary>
    /// IsCancel closes a window by itself only if it was opened as a dialog, and this one wasn't.
    /// Nothing is written before Save, so closing is all it takes to drop the changes.
    /// </summary>
    private void OnCancel(object sender, RoutedEventArgs e) => Close();

    private void OnSave(object sender, RoutedEventArgs e)
    {
        _settings.Language = (UiLanguage)LanguageBox.SelectedIndex;
        _settings.HotkeyVk = _hotkey.Vk;
        _settings.HotkeyMods = _hotkey.Mods;
        _settings.PasteDelayMs = (int)DelaySlider.Value;
        _settings.SaveFolder = _saveFolder;
        _settings.RunAsAdmin = AdminBox.IsChecked == true;
        _settings.CheckUpdatesOnStart = UpdateOnStartBox.IsChecked == true;
        _settings.Save();
        Autostart.IsEnabled = AutostartBox.IsChecked == true;
        Saved?.Invoke();
        Close();
    }
}
