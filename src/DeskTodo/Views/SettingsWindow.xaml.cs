using System.Windows;
using DeskTodo.Services;

namespace DeskTodo.Views;

public partial class SettingsWindow : Window
{
    private static SettingsWindow? _open;
    private readonly App _app = App.Instance;
    private bool _loading = true;

    public static void Open()
    {
        if (_open is null)
        {
            _open = new SettingsWindow();
            _open.Closed += (_, _) => _open = null;
            _open.Show();
        }
        _open.Activate();
    }

    private SettingsWindow()
    {
        InitializeComponent();
        var s = _app.Settings.Value;
        AutoStartBox.IsChecked = s.StartWithWindows;
        PopupBox.IsChecked = s.PopupOnFire;
        OpacitySlider.Value = s.PanelOpacity;
        VersionText.Text = $"目前版本：{_app.Updates.CurrentVersion}";
        DataPath.Text = TodoStore.DataDir;
        if (_app.Updates.Pending is { } p) ShowPending(p.TargetFullRelease.Version.ToString());
        _loading = false;
    }

    private void OnAutoStartChanged(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        var on = AutoStartBox.IsChecked == true;
        _app.SetAutoStart(on);
    }

    private void OnPopupChanged(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _app.Settings.Value.PopupOnFire = PopupBox.IsChecked == true;
        _app.Settings.Save();
    }

    private void OnOpenLogs(object sender, RoutedEventArgs e)
    {
        try
        {
            System.IO.Directory.CreateDirectory(Log.Dir);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Log.Dir) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log.Error("開啟記錄檔資料夾失敗", ex);
        }
    }

    private void OnOpacityChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        _app.Settings.Value.PanelOpacity = Math.Round(OpacitySlider.Value, 2);
        _app.Settings.Save();
    }

    private async void OnCheckUpdate(object sender, RoutedEventArgs e)
    {
        if (!_app.Updates.IsInstalled)
        {
            UpdateStatus.Text = "開發版不會檢查更新，請用安裝檔安裝的版本。";
            return;
        }
        CheckButton.IsEnabled = false;
        UpdateStatus.Text = "檢查中…（有新版本時會一併下載，約需一兩分鐘）";
        var result = await _app.Updates.CheckAsync();
        CheckButton.IsEnabled = true;
        UpdateStatus.Text = result switch
        {
            UpdateCheckResult.UpToDate => "已經是最新版本。",
            UpdateCheckResult.Downloaded => "",
            _ => $"檢查失敗：{_app.Updates.LastError ?? "原因不明"}（詳細內容在記錄檔）",
        };
        if (_app.Updates.Pending is { } p) ShowPending(p.TargetFullRelease.Version.ToString());
    }

    private void ShowPending(string version)
    {
        UpdateStatus.Text = $"新版本 {version} 已下載完成。";
        ApplyButton.Visibility = Visibility.Visible;
    }

    private void OnApplyUpdate(object sender, RoutedEventArgs e) => _app.Updates.ApplyNow();

    private void OnClose(object sender, RoutedEventArgs e) => Close();
}
