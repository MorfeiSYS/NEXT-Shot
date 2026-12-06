using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using NEXTShot.Helpers;
using NEXTShot.Resources;
using NEXTShot.Services;

namespace NEXTShot.Windows;

public partial class SettingsWindow : Window
{
    private readonly AppSettings _settings;
    private readonly Action? _onSaved;

    public SettingsWindow(AppSettings settings, Action? onSaved = null)
    {
        _settings = settings;
        _onSaved = onSaved;
        InitializeComponent();
        Foreground = (System.Windows.Media.Brush)FindResource("FlyoutText");
        Title = $"{SkrinshoterStrings.AppName} {GetVersionText()}";

        ChkAutostart.IsChecked = _settings.AutostartOn;
        ChkSilent.IsChecked = _settings.SilentMode;
        ChkDiagLog.IsChecked = _settings.DiagnosticLog;
        SelectUpdateCheckInterval(_settings.UpdateCheckInterval);
        ChkPlaySound.IsChecked = _settings.PlaySound;
        ChkAlwaysEditor.IsChecked = _settings.AlwaysShowEditor;
        ChkVideoCursor.IsChecked = _settings.CaptureCursor;
        ChkVideoClicks.IsChecked = _settings.HighlightMouseClicks;
        ChkVideoControlPanel.IsChecked = _settings.ShowVideoControlPanel;
        ChkVideoPanelIcons.IsChecked = _settings.VideoControlPanelUseIcons;
        ChkVideoStartImmediate.IsChecked = _settings.StartRecordingAfterSelection;
        CmbFormat.SelectedIndex = Math.Clamp(_settings.ScreenshotFileType, 0, 1);
        CmbMaxNestedCaptures.SelectedIndex = Math.Clamp(_settings.MaxNestedRegionCaptures, 1, 7) - 1;
        CmbVideoQuality.SelectedIndex = Math.Clamp(_settings.VideoQuality, 0, 2);
        TxtShotPath.Text = _settings.ScreenshotsPath;
        TxtVideoPath.Text = _settings.VideoSavePath;
        TxtHeaderAppName.Text = SkrinshoterStrings.AppName;
        ChkPromptScreenshotSavePath.IsChecked = _settings.PromptScreenshotSavePath;
        ApplyScreenshotPathControlsEnabled();
        LoadHotkeyFields();
        ChkDualMouseButtons.IsChecked = _settings.DualMouseButtonsEnabled;
        SelectDualMouseAction(_settings.DualMouseCaptureAction);
        ChkBlockDualMouseFullscreen.IsChecked = _settings.BlockDualMouseInFullscreen;

        NavList.SelectedIndex = 0;
        ShowPage("general");
    }

    private void ApplyScreenshotPathControlsEnabled()
    {
        var enabled = ChkPromptScreenshotSavePath.IsChecked != true;
        TxtShotPath.IsEnabled = enabled;
        BtnBrowseShotPath.IsEnabled = enabled;
    }

    private void PromptScreenshotSavePath_OnChanged(object sender, RoutedEventArgs e) => ApplyScreenshotPathControlsEnabled();

    private void LoadHotkeyFields()
    {
        SetHotkeyField(TxtHotkeyRegion, _settings.HotkeyRegionScreenshot);
        SetHotkeyField(TxtHotkeyWindow, _settings.HotkeyActiveWindowScreenshot);
        SetHotkeyField(TxtHotkeyFull, _settings.HotkeyFullScreenshot);
        SetHotkeyField(TxtHotkeyVideo, _settings.HotkeyVideoRecording);
    }

    private static void SetHotkeyField(TextBox box, string spec)
    {
        box.Tag = spec;
        box.Text = HotkeySpecHelper.FormatDisplay(spec);
    }

    private static string? GetHotkeySpec(TextBox box) => box.Tag as string;

    private void HotkeyField_GotFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox box)
            box.Text = "Нажмите сочетание клавиш…";
    }

    private void HotkeyField_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox box && box.Tag is string spec)
            box.Text = HotkeySpecHelper.FormatDisplay(spec);
    }

    private void HotkeyField_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox box) return;
        if (!HotkeySpecHelper.TryBuildFromKeyEvent(e, out var spec)) return;
        SetHotkeyField(box, spec);
        Keyboard.ClearFocus();
    }

    private void ResetHotkey_OnClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string id) return;
        var spec = id switch
        {
            "region" => HotkeySpecHelper.DefaultRegion,
            "window" => HotkeySpecHelper.DefaultActiveWindow,
            "full" => HotkeySpecHelper.DefaultFullScreen,
            "video" => HotkeySpecHelper.DefaultVideo,
            _ => null
        };
        if (spec is null) return;
        var box = id switch
        {
            "region" => TxtHotkeyRegion,
            "window" => TxtHotkeyWindow,
            "full" => TxtHotkeyFull,
            "video" => TxtHotkeyVideo,
            _ => null
        };
        if (box is not null) SetHotkeyField(box, spec);
    }

    private void SelectDualMouseAction(int action)
    {
        var target = Math.Clamp(action, 0, 1);
        for (var i = 0; i < CmbDualMouseAction.Items.Count; i++)
        {
            if (CmbDualMouseAction.Items[i] is ComboBoxItem item && item.Tag is string tag && int.TryParse(tag, out var v) && v == target)
            {
                CmbDualMouseAction.SelectedIndex = i;
                return;
            }
        }

        CmbDualMouseAction.SelectedIndex = 0;
    }

    private int ReadDualMouseAction()
    {
        if (CmbDualMouseAction.SelectedItem is ComboBoxItem item && item.Tag is string tag && int.TryParse(tag, out var v))
            return Math.Clamp(v, 0, 1);
        return 0;
    }

    private static string GetVersionText()
    {
        var v = Assembly.GetExecutingAssembly().GetName().Version;
        return v is null ? "1.0.0" : $"{v.Major}.{v.Minor}.{v.Build}";
    }

    private void NavList_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.AddedItems.Count == 0) return;
        if (NavList.SelectedItem is ListBoxItem item && item.Tag is string tag)
            ShowPage(tag);
    }

    private void SelectUpdateCheckInterval(int interval)
    {
        var target = (int)UpdateCheckIntervalExtensions.ClampInterval(interval);
        for (var i = 0; i < CmbUpdateCheck.Items.Count; i++)
        {
            if (CmbUpdateCheck.Items[i] is not ComboBoxItem item) continue;
            if (item.Tag is string tag && int.TryParse(tag, out var v) && v == target)
            {
                CmbUpdateCheck.SelectedIndex = i;
                return;
            }
        }

        CmbUpdateCheck.SelectedIndex = 1;
    }

    private int ReadUpdateCheckInterval()
    {
        if (CmbUpdateCheck.SelectedItem is ComboBoxItem item && item.Tag is string tag && int.TryParse(tag, out var v))
            return (int)UpdateCheckIntervalExtensions.ClampInterval(v);
        return (int)UpdateCheckIntervalKind.OnStartup;
    }

    private void Close_OnClick(object sender, RoutedEventArgs e) => Close();

    private void TitleBar_OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount > 1) return;
        try { DragMove(); } catch { /* drag race */ }
    }

    private void ShowPage(string tag)
    {
        PageGeneral.Visibility = tag == "general" ? Visibility.Visible : Visibility.Collapsed;
        PageHotkeys.Visibility = tag == "hotkeys" ? Visibility.Visible : Visibility.Collapsed;
        PageScreenshots.Visibility = tag == "screenshots" ? Visibility.Visible : Visibility.Collapsed;
        PageVideo.Visibility = tag == "video" ? Visibility.Visible : Visibility.Collapsed;
        PageAbout.Visibility = tag == "about" ? Visibility.Visible : Visibility.Collapsed;
    }

    private void BrowseShotPath_OnClick(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { InitialDirectory = TxtShotPath.Text };
        if (dlg.ShowDialog() == true) TxtShotPath.Text = dlg.FolderName;
    }

    private void BrowseVideoPath_OnClick(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { InitialDirectory = TxtVideoPath.Text };
        if (dlg.ShowDialog() == true) TxtVideoPath.Text = dlg.FolderName;
    }

    private async void CheckUpdates_OnClick(object sender, RoutedEventArgs e)
    {
        BtnCheckUpdates.IsEnabled = false;
        try
        {
            var current = GetCurrentVersion();
            var result = await UpdateCheckService.CheckAsync(current).ConfigureAwait(true);
            switch (result.Status)
            {
                case UpdateCheckStatus.UpToDate:
                    MessageBox.Show("Установлена последняя версия.", SkrinshoterStrings.AppName);
                    break;
                case UpdateCheckStatus.NewerFound:
                {
                    var msg = $"Доступна версия {result.LatestVersionText}.\nОткрыть страницу релиза?";
                    if (MessageBox.Show(msg, SkrinshoterStrings.AppName, MessageBoxButton.YesNo, MessageBoxImage.Information)
                        == MessageBoxResult.Yes)
                    {
                        var url = result.DownloadUrl ?? result.ReleasePageUrl;
                        if (!string.IsNullOrEmpty(url))
                            OpenUrl(url);
                    }
                    break;
                }
                case UpdateCheckStatus.NoReleases:
                    MessageBox.Show(result.Message ?? "Релизы в репозитории пока не опубликованы.", SkrinshoterStrings.AppName);
                    break;
                case UpdateCheckStatus.Error:
                    MessageBox.Show($"Не удалось проверить обновления:\n{result.Message}", SkrinshoterStrings.AppName);
                    break;
            }
        }
        finally
        {
            BtnCheckUpdates.IsEnabled = true;
        }
    }

    private static Version GetCurrentVersion()
    {
        var v = Assembly.GetExecutingAssembly().GetName().Version;
        return v is null ? new Version(1, 0, 0) : UpdateCheckService.NormalizeForCompare(v);
    }

    private static void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch
        {
            MessageBox.Show("Не удалось открыть ссылку в браузере.", SkrinshoterStrings.AppName);
        }
    }

    private void OpenDiagLog_OnClick(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(AppSettings.SettingsDirectory);
            Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + PerfLog.FilePath + "\"") { UseShellExecute = true });
        }
        catch { }
    }

    private void ReportBug_OnClick(object sender, RoutedEventArgs e) => OpenUrl(UpdateCheckService.IssuesUrl);

    private void SaveSettings()
    {
        _settings.AutostartOn = ChkAutostart.IsChecked == true;
        _settings.SilentMode = ChkSilent.IsChecked == true;
        _settings.DiagnosticLog = ChkDiagLog.IsChecked == true;
        _settings.UpdateCheckInterval = ReadUpdateCheckInterval();
        _settings.PlaySound = ChkPlaySound.IsChecked == true;
        _settings.AlwaysShowEditor = ChkAlwaysEditor.IsChecked == true;
        _settings.CaptureCursor = ChkVideoCursor.IsChecked == true;
        _settings.HighlightMouseClicks = ChkVideoClicks.IsChecked == true;
        _settings.ShowVideoControlPanel = ChkVideoControlPanel.IsChecked == true;
        _settings.VideoControlPanelUseIcons = ChkVideoPanelIcons.IsChecked == true;
        _settings.StartRecordingAfterSelection = ChkVideoStartImmediate.IsChecked == true;
        _settings.ScreenshotFileType = CmbFormat.SelectedIndex;
        _settings.MaxNestedRegionCaptures = Math.Clamp(CmbMaxNestedCaptures.SelectedIndex + 1, 1, 7);
        _settings.VideoQuality = Math.Clamp(CmbVideoQuality.SelectedIndex, 0, 2);
        _settings.ScreenshotsPath = TxtShotPath.Text.Trim();
        _settings.PromptScreenshotSavePath = ChkPromptScreenshotSavePath.IsChecked == true;
        _settings.VideoSavePath = TxtVideoPath.Text.Trim();
        if (GetHotkeySpec(TxtHotkeyRegion) is { } hkRegion) _settings.HotkeyRegionScreenshot = hkRegion;
        if (GetHotkeySpec(TxtHotkeyWindow) is { } hkWindow) _settings.HotkeyActiveWindowScreenshot = hkWindow;
        if (GetHotkeySpec(TxtHotkeyFull) is { } hkFull) _settings.HotkeyFullScreenshot = hkFull;
        if (GetHotkeySpec(TxtHotkeyVideo) is { } hkVideo) _settings.HotkeyVideoRecording = hkVideo;
        _settings.DualMouseButtonsEnabled = ChkDualMouseButtons.IsChecked == true;
        _settings.DualMouseCaptureAction = ReadDualMouseAction();
        _settings.BlockDualMouseInFullscreen = ChkBlockDualMouseFullscreen.IsChecked == true;
        _settings.Save();
        AutostartService.Apply(_settings.AutostartOn);
        _onSaved?.Invoke();
    }

    private void Window_OnClosing(object? sender, System.ComponentModel.CancelEventArgs e) => SaveSettings();
}
