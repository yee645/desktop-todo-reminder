using DeskTodo.Models;
using Xunit;

namespace DeskTodo.Tests;

public class ScheduleTests
{
    private static DateTime At(int day, int h, int m) => new(2026, 12, day, h, m, 0);

    private static TodoItem DailyTen(int repeat = 30, int max = 0) =>
        new() { Kind = ScheduleKind.Daily, Time = new(10, 0, 0), RepeatMinutes = repeat, MaxRepeats = max };

    [Fact]
    public void Daily_before_time_is_today_after_time_is_tomorrow()
    {
        var item = DailyTen();
        Assert.Equal(At(9, 10, 0), Schedule.NextOccurrence(item, At(9, 9, 0)));
        Assert.Equal(At(10, 10, 0), Schedule.NextOccurrence(item, At(9, 10, 0)));
    }

    [Fact]
    public void Example_scenario_repeats_every_30_minutes_until_done()
    {
        var item = DailyTen();
        Schedule.Reset(item, At(9, 8, 0));
        Assert.Equal(At(9, 10, 0), item.NextFireAt);

        Schedule.OnFired(item, At(9, 10, 0));
        Assert.True(item.IsAlerting);
        Assert.Equal(At(9, 10, 30), item.NextFireAt);

        Schedule.OnFired(item, At(9, 10, 30));
        Assert.Equal(1, item.RepeatCount);
        Assert.Equal(At(9, 11, 0), item.NextFireAt);

        Schedule.Complete(item, At(9, 10, 45));
        Assert.False(item.IsAlerting);
        Assert.Equal(At(10, 10, 0), item.NextFireAt);
    }

    [Fact]
    public void Max_repeats_stops_and_moves_to_next_day()
    {
        var item = DailyTen(repeat: 30, max: 1);
        Schedule.Reset(item, At(9, 8, 0));
        Schedule.OnFired(item, At(9, 10, 0));   // 第一次
        Schedule.OnFired(item, At(9, 10, 30));  // 重複 1 次（上限）
        Assert.Equal(At(10, 10, 0), item.NextFireAt);
        Assert.True(item.IsAlerting); // 還沒按完成，提醒卡繼續留著

        // 隔天 10:00 是新的一輪，又可以重複提醒
        Schedule.OnFired(item, At(10, 10, 0));
        Assert.Equal(0, item.RepeatCount);
        Assert.Equal(At(10, 10, 30), item.NextFireAt);
    }

    [Fact]
    public void Repeats_do_not_cross_midnight()
    {
        var item = new TodoItem { Kind = ScheduleKind.Daily, Time = new(23, 50, 0), RepeatMinutes = 30 };
        Schedule.Reset(item, At(9, 20, 0));
        Schedule.OnFired(item, At(9, 23, 50));
        Assert.Equal(At(10, 23, 50), item.NextFireAt);
    }

    [Fact]
    public void Weekly_picks_next_selected_day()
    {
        // 2026-12-09 是星期三
        var item = new TodoItem { Kind = ScheduleKind.Weekly, Time = new(9, 0, 0), Days = { DayOfWeek.Monday, DayOfWeek.Friday } };
        Assert.Equal(At(11, 9, 0), Schedule.NextOccurrence(item, At(9, 12, 0)));
        Assert.Equal(At(14, 9, 0), Schedule.NextOccurrence(item, At(11, 9, 0)));
    }

    [Fact]
    public void Once_in_the_past_has_no_next_and_completes_disables()
    {
        var item = new TodoItem { Kind = ScheduleKind.Once, Date = new(2026, 12, 9), Time = new(15, 0, 0), RepeatMinutes = 0 };
        Schedule.Reset(item, At(9, 14, 0));
        Schedule.OnFired(item, At(9, 15, 0));
        Assert.Null(item.NextFireAt);
        Assert.True(item.IsAlerting);
        Schedule.Complete(item, At(9, 15, 5));
        Assert.False(item.Enabled);
    }

    [Fact]
    public void Missed_while_asleep_fires_once_then_schedules_next_regular()
    {
        var item = DailyTen();
        Schedule.Reset(item, At(7, 8, 0));             // 下一次 12/7 10:00
        Schedule.OnFired(item, At(9, 8, 0));           // 兩天後開機才補提醒
        Assert.True(item.IsAlerting);
        Assert.Equal(At(9, 10, 0), item.NextFireAt);   // 不在舊日期上重複，直接排今天 10:00

        Schedule.OnFired(item, At(9, 10, 0));          // 今天 10:00 正常提醒並可重複
        Assert.Equal(At(9, 10, 30), item.NextFireAt);
    }

    [Fact]
    public void Snooze_delays_ten_minutes()
    {
        var item = DailyTen();
        Schedule.Reset(item, At(9, 8, 0));
        Schedule.OnFired(item, At(9, 10, 0));
        Schedule.Snooze(item, At(9, 10, 2));
        Assert.Equal(At(9, 10, 12), item.NextFireAt);
    }
}
