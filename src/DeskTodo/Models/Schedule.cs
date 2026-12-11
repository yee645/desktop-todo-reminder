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

        // 下一個正式排程以「這一輪的排程時間」為基準，重複提醒不會把它往後推，也不會累積誤差。
        // 睡眠／關機太久導致基準時間已經過去時，才改從現在起算。
        var nextRegular = NextOccurrence(item, item.ActiveOccurrence.Value);
        if (nextRegular is { } r && r <= now) nextRegular = NextOccurrence(item, now);

        var repeatAt = now.AddMinutes(item.RepeatMinutes);
        var canRepeat = item.RepeatMinutes > 0
            && (item.MaxRepeats == 0 || item.RepeatCount < item.MaxRepeats)
            // 沒設次數上限時，間隔不到一天的重複提醒只到當天結束；間隔一天以上則一直提醒到按完成
            && (item.MaxRepeats > 0 || item.RepeatMinutes >= DayHourMinute.MinutesPerDay || repeatAt.Date == now.Date)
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

    /// <summary>稍後提醒（貪睡）。如果下一個正式排程比較早，就以正式排程為準，不會把它跳過。</summary>
    public static void Snooze(TodoItem item, DateTime now, int minutes = 10)
    {
        item.ActiveOccurrence ??= now;
        var snoozeAt = now.AddMinutes(minutes);
        var nextRegular = NextOccurrence(item, now);
        if (nextRegular is { } r && r <= snoozeAt)
        {
            item.NextFireAt = r;
            item.NextIsRepeat = false; // 到時候開始新的一輪
        }
        else
        {
            item.NextFireAt = snoozeAt;
            item.NextIsRepeat = true;
        }
    }

    /// <summary>
    /// 編輯待辦時，排程相關欄位有沒有改變。沒改（例如只改了提醒文字）就不重設進行中的提醒。
    /// </summary>
    public static bool SameSchedule(TodoItem item, ScheduleKind kind, TimeSpan time, DateTime? date,
        IReadOnlyCollection<DayOfWeek> days, int intervalMinutes) =>
        item.Kind == kind && kind switch
        {
            ScheduleKind.Once => item.Time == time && item.Date?.Date == date?.Date,
            ScheduleKind.Daily => item.Time == time,
            ScheduleKind.Weekly => item.Time == time && item.Days.ToHashSet().SetEquals(days),
            ScheduleKind.Interval => item.IntervalMinutes == intervalMinutes,
            _ => false,
        };
}
