using System.Windows;
using DeskTodo.Models;
using DeskTodo.Services;
using DeskTodo.Views;

namespace DeskTodo;

public partial class App : Application
{
    public UpdateService Updates { get; } = new();
    public TodoStore Store { get; } = new();
    public NotificationService Notifications { get; } = new();
    public ReminderScheduler Scheduler { get; private set; } = null!;

    public static App Instance => (App)Current;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        Store.Load();
        Scheduler = new ReminderScheduler(Store);
        Scheduler.Fired += item => Notifications.Show(item);
        Notifications.Activated += (action, id) => Dispatcher.Invoke(() => HandleToastAction(action, id));

        MainWindow = new MainWindow();
        MainWindow.Show();

        Scheduler.Start();
        Updates.Start();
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
