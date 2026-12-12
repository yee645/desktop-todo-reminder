using System.Windows.Threading;
using DeskTodo.Models;

namespace DeskTodo.Services;

/// <summary>每 15 秒檢查一次有沒有到期的待辦。睡眠／關機期間錯過的提醒，醒來後會補提醒一次。</summary>
public sealed class ReminderScheduler
{
    private readonly TodoStore _store;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(15) };

    public event Action<TodoItem>? Fired;

    public ReminderScheduler(TodoStore store)
    {
        _store = store;
        _timer.Tick += (_, _) => Tick();
    }

    public void Start()
    {
        var now = DateTime.Now;
        foreach (var item in _store.Items.Where(i => i.Enabled && i.NextFireAt is null && !i.IsAlerting))
            Schedule.Reset(item, now);
        _store.Save();
        _timer.Start();
        Tick();
    }

    public void Tick()
    {
        var now = DateTime.Now;
        var due = _store.Items.Where(i => i.Enabled && i.NextFireAt <= now).ToList();
        if (due.Count == 0) return;

        foreach (var item in due)
        {
            Schedule.OnFired(item, now);
            Fired?.Invoke(item);
        }
        _store.Save();
    }
}
