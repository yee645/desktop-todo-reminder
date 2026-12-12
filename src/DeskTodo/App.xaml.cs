using System.Windows;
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

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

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
        Scheduler = new ReminderScheduler(Store);
        Scheduler.Fired += item => Notifications.Show(item);
        Notifications.Activated += (action, id) => Dispatcher.Invoke(() => HandleToastAction(action, id));

        MainWindow = new MainWindow();
        if (Settings.Value.PanelVisible) MainWindow.Show();

        _tray = new TrayIcon(this);
        Updates.UpdateReady += info => Dispatcher.Invoke(() =>
            _tray?.ShowUpdateReady(info.TargetFullRelease.Version.ToString()));

        Scheduler.Start();
        Updates.Start();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        base.OnExit(e);
    }

    private static void TrySetAutoStart(bool on)
    {
        try { AutoStart.Set(on); } catch { /* 登錄機碼寫不進去就算了 */ }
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
    }

    public void Snooze(Guid id)
    {
        var item = Store.Find(id);
        if (item is null) return;
        Schedule.Snooze(item, DateTime.Now);
        Store.Save();
        ReminderPopup.CloseFor(id);
    }

    private void HandleToastAction(string action, Guid id)
    {
        switch (action)
        {
            case NotificationService.ActionDone: Complete(id); break;
            case NotificationService.ActionSnooze: Snooze(id); break;
            default:
                var item = Store.Find(id);
                if (item is not null) ReminderPopup.ShowFor(item);
                break;
        }
    }
}
