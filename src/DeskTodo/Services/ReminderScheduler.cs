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
        var changed = false;
        foreach (var item in _store.Items.Where(i => i.Enabled && i.NextFireAt is null && !i.IsAlerting))
        {
            Schedule.Reset(item, now);
            changed = true;
        }
        if (changed) _store.Save();
        _timer.Start();
        Tick();
    }

    public void Tick()
    {
        try
        {
            var now = DateTime.Now;
            var due = _store.Items.Where(i => i.Enabled && i.NextFireAt <= now).ToList();
            if (due.Count == 0) return;

            foreach (var item in due)
            {
                // 一個待辦出問題（例如通知送不出去），不能影響其他待辦。
                try
                {
                    Schedule.OnFired(item, now);
                    Fired?.Invoke(item);
                }
                catch (Exception ex)
                {
                    Log.Error($"提醒「{item.Title}」時發生錯誤", ex);
                }
            }
            _store.Save();
        }
        catch (Exception ex)
        {
            Log.Error("檢查提醒時發生錯誤", ex);
        }
    }
}
