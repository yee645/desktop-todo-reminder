using System.Windows;
using System.Windows.Threading;
using DeskTodo.Models;
using DeskTodo.Services;
using DeskTodo.Views;

namespace DeskTodo;

public partial class App : Application
{
    public UpdateService Updates { get; } = new();
    public TodoStore Store { get; } = new();
    public SettingsStore Settings { get; } = new();
    public NotificationService Notifications { get; } = new();
    public ReminderScheduler Scheduler { get; private set; } = null!;
    private TrayIcon? _tray;

    public static App Instance => (App)Current;

    public bool PanelVisible => MainWindow?.IsVisible == true;

    public App()
    {
        // 任何沒被攔到的錯誤都先記錄下來；畫面上的錯誤不讓整個程式關掉，提醒才不會停。
        DispatcherUnhandledException += (_, e) =>
        {
            Log.Error("未處理的錯誤（程式繼續執行）", e.Exception);
            e.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Log.Error("嚴重錯誤，程式即將結束", e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Log.Error("背景工作發生錯誤", e.Exception);
            e.SetObserved();
        };
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Log.Info($"啟動，版本 {Updates.CurrentVersion}");

        Settings.Load();
        if (!Settings.Value.Initialized)
        {
            Settings.Value.Initialized = true;
            Settings.Save();
            if (Settings.Value.StartWithWindows) TrySetAutoStart(true);
        }
        else if (Settings.Value.StartWithWindows)
        {
            TrySetAutoStart(true); // 更新後路徑可能變動，每次啟動重寫一次
        }

        Store.Load();
        WarnAboutData();

        Scheduler = new ReminderScheduler(Store);
        Scheduler.Fired += OnFired;
        Notifications.Activated += (action, id, round) =>
            Dispatcher.InvokeAsync(() => HandleToastAction(action, id, round));

        MainWindow = new MainWindow();
        if (Settings.Value.PanelVisible) MainWindow.Show();

        _tray = new TrayIcon(this);
        Store.Changed += UpdateTray;
        UpdateTray();
        Updates.UpdateReady += info => Dispatcher.Invoke(() =>
            _tray?.ShowUpdateReady(info.TargetFullRelease.Version.ToString()));
        Updates.BeforeRestart = PrepareForExit;
        Updates.StartupUpdateReady += () => Dispatcher.InvokeAsync(() =>
        {
            Log.Info($"開啟時發現新版本 {Updates.Pending?.TargetFullRelease.Version}，自動更新並重新啟動");
            Updates.ApplyNow();
        });

        Scheduler.Start();
        Notifications.Ready();
        Updates.Start();
    }

    private void WarnAboutData()
    {
        string? message = null;
        if (Store.LoadFailed)
            message = "讀不到待辦資料檔（可能被防毒軟體或同步程式暫時鎖住）。\n\n" +
                      "為了不覆蓋你原本的資料，這次執行期間的修改不會存檔。請結束程式後再重新開啟。";
        else if (Store.RestoredFromBackup)
            message = "待辦資料檔損毀，已自動從備份還原。最近一次的修改可能需要重做。";
        else if (Store.BrokenCopyPath is { } broken)
            message = $"待辦資料檔損毀且沒有備份，已另存一份在：\n{broken}\n\n目前從空白清單開始。";
        if (message is not null)
            MessageBox.Show(message, "桌布待辦提醒器", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        PrepareForExit();
        Log.Info("結束");
        base.OnExit(e);
    }

    /// <summary>結束或套用更新前：把設定寫入磁碟並收掉系統匣圖示。</summary>
    private void PrepareForExit()
    {
        try { Settings.Flush(); } catch (Exception ex) { Log.Error("結束前存設定失敗", ex); }
        _tray?.Dispose();
        _tray = null;
    }

    private static void TrySetAutoStart(bool on)
    {
        try { AutoStart.Set(on); }
        catch (Exception ex) { Log.Error("設定開機啟動失敗", ex); }
    }

    public void SetAutoStart(bool on)
    {
        Settings.Value.StartWithWindows = on;
        Settings.Save();
        TrySetAutoStart(on);
    }

    private void OnFired(TodoItem item)
    {
        Log.Info($"提醒：{item.Title}（第 {item.RepeatCount + 1} 次）");
        try { Notifications.Show(item); }
        catch (Exception ex) { Log.Error("顯示 Windows 通知失敗", ex); }
        // 開勿擾模式或全螢幕時看不到通知，所以同時在右下角跳出提醒卡（不搶焦點）。
        if (Settings.Value.PopupOnFire) ReminderPopup.ShowFor(item, activate: false);
    }

    private void UpdateTray()
    {
        var alerting = Store.Items.Count(i => i.IsAlerting);
        _tray?.SetAlertCount(alerting);
    }

    public void ShowPanel()
    {
        if (MainWindow is null || MainWindow.IsVisible) return;
        TogglePanel();
    }

    public void TogglePanel()
    {
        if (MainWindow is null) return;
        if (MainWindow.IsVisible) MainWindow.Hide();
        else MainWindow.Show();
        Settings.Value.PanelVisible = MainWindow.IsVisible;
        Settings.Save();
    }

    public void Complete(Guid id)
    {
        var item = Store.Find(id);
        if (item is null) return;
        Schedule.Complete(item, DateTime.Now);
        Store.Save();
        ReminderPopup.CloseFor(id);
        Notifications.Remove(id);
    }

    public void Snooze(Guid id)
    {
        var item = Store.Find(id);
        if (item is null) return;
        Schedule.Snooze(item, DateTime.Now);
        Store.Save();
        ReminderPopup.CloseFor(id);
        Notifications.Remove(id);
    }

    public void Delete(Guid id)
    {
        var item = Store.Find(id);
        if (item is null) return;
        Store.Items.Remove(item);
        Store.Save();
        ReminderPopup.CloseFor(id);
        Notifications.Remove(id);
    }

    private void HandleToastAction(string action, Guid id, long round)
    {
        var item = Store.Find(id);
        if (item is null) { Notifications.Remove(id); return; }

        // 舊通知（已完成的那一輪、或之前的某一天）上的按鈕不能動到現在的提醒。
        var stale = round != 0 && item.ActiveOccurrence?.Ticks != round;
        if (stale && action is NotificationService.ActionDone or NotificationService.ActionSnooze)
        {
            Log.Info($"忽略舊通知的操作：{item.Title} {action}");
            if (item.IsAlerting) ReminderPopup.ShowFor(item);
            return;
        }

        switch (action)
        {
            case NotificationService.ActionDone: Complete(id); break;
            case NotificationService.ActionSnooze: Snooze(id); break;
            default: ReminderPopup.ShowFor(item); break;
        }
    }
}
