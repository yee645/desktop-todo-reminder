namespace DeskTodo.Models;

/// <summary>排程計算：純函式，方便測試。</summary>
public static class Schedule
{
    /// <summary>傳回嚴格晚於 <paramref name="after"/> 的下一個排程時間；沒有就傳回 null。</summary>
    public static DateTime? NextOccurrence(TodoItem item, DateTime after)
    {
        switch (item.Kind)
        {
            case ScheduleKind.Once:
                if (item.Date is null) return null;
                var at = item.Date.Value.Date + item.Time;
                return at > after ? at : null;

            case ScheduleKind.Daily:
            {
                var t = after.Date + item.Time;
                return t > after ? t : t.AddDays(1);
            }

            case ScheduleKind.Weekly:
            {
                if (item.Days.Count == 0) return null;
                for (var i = 0; i <= 7; i++)
                {
                    var t = after.Date.AddDays(i) + item.Time;
                    if (t > after && item.Days.Contains(t.DayOfWeek)) return t;
                }
                return null;
            }

            case ScheduleKind.Interval:
                return after.AddMinutes(Math.Max(1, item.IntervalMinutes));
        }
        return null;
    }

    /// <summary>新增或修改設定後，重新計算下一次提醒並清掉進行中的提醒。</summary>
    public static void Reset(TodoItem item, DateTime now)
    {
        item.ActiveOccurrence = null;
        item.RepeatCount = 0;
        item.NextIsRepeat = false;
        item.NextFireAt = item.Enabled ? NextOccurrence(item, now) : null;
    }

    /// <summary>提醒時間到：標記為提醒中，並排好下一次（重複提醒或下一個排程）。</summary>
    public static void OnFired(TodoItem item, DateTime now)
    {
        if (item.ActiveOccurrence is null || !item.NextIsRepeat)
        {
            // 新的一輪（就算上一輪還沒按完成，也以這次的排程時間重新計算）。
            item.ActiveOccurrence = item.NextFireAt ?? now;
            item.RepeatCount = 0;
        }
        else
        {
            item.RepeatCount++;
        }

        var nextRegular = NextOccurrence(item, now);
        var repeatAt = now.AddMinutes(item.RepeatMinutes);
        var canRepeat = item.RepeatMinutes > 0
            && (item.MaxRepeats == 0 || item.RepeatCount < item.MaxRepeats)
            && repeatAt.Date == item.ActiveOccurrence.Value.Date
            && (nextRegular is null || repeatAt < nextRegular);

        item.NextFireAt = canRepeat ? repeatAt : nextRegular;
        item.NextIsRepeat = canRepeat;
    }

    /// <summary>按下「待辦完成」。</summary>
    public static void Complete(TodoItem item, DateTime now)
    {
        item.LastCompletedAt = now;
        item.ActiveOccurrence = null;
        item.RepeatCount = 0;
        item.NextIsRepeat = false;
        item.NextFireAt = item.Enabled ? NextOccurrence(item, now) : null;
        if (item.Kind == ScheduleKind.Once) item.Enabled = false;
    }

    /// <summary>稍後提醒（貪睡）。</summary>
    public static void Snooze(TodoItem item, DateTime now, int minutes = 10)
    {
        item.ActiveOccurrence ??= now;
        item.NextFireAt = now.AddMinutes(minutes);
        item.NextIsRepeat = true;
    }
}
