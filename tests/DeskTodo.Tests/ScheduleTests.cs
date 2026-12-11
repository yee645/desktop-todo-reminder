using DeskTodo.Models;
using Xunit;

namespace DeskTodo.Tests;

public class ScheduleTests
{
    private static DateTime At(int day, int h, int m, int sec = 0) => new(2026, 12, day, h, m, sec);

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
    public void Missed_while_asleep_fires_and_keeps_reminding_until_todays_time()
    {
        var item = DailyTen();
        Schedule.Reset(item, At(7, 8, 0));             // 下一次 12/7 10:00
        Schedule.OnFired(item, At(9, 8, 0));           // 兩天後開機才補提醒
        Assert.True(item.IsAlerting);
        Assert.Equal(At(9, 8, 30), item.NextFireAt);   // 錯過的提醒今天照樣每 30 分鐘再提醒

        Schedule.OnFired(item, At(9, 9, 30));
        Assert.Equal(At(9, 10, 0), item.NextFireAt);   // 不會跨過今天 10:00 的正式提醒
        Assert.False(item.NextIsRepeat);

        Schedule.OnFired(item, At(9, 10, 0));          // 今天 10:00 是新的一輪
        Assert.Equal(0, item.RepeatCount);
        Assert.Equal(At(9, 10, 0), item.ActiveOccurrence);
        Assert.Equal(At(9, 10, 30), item.NextFireAt);
    }

    [Fact]
    public void Interval_rounds_are_not_pushed_back_by_repeats()
    {
        var item = new TodoItem { Kind = ScheduleKind.Interval, IntervalMinutes = 60, RepeatMinutes = 30 };
        Schedule.Reset(item, At(9, 9, 0));
        Assert.Equal(At(9, 10, 0), item.NextFireAt);

        Schedule.OnFired(item, At(9, 10, 0, 10));     // 計時器晚了 10 秒
        Assert.Equal(At(9, 10, 30, 10), item.NextFireAt);
        Assert.True(item.NextIsRepeat);

        Schedule.OnFired(item, At(9, 10, 30, 10));
        Assert.Equal(At(9, 11, 0), item.NextFireAt);   // 下一輪仍是 11:00 整，不漂移、不被往後推
        Assert.False(item.NextIsRepeat);

        Schedule.OnFired(item, At(9, 11, 0, 5));
        Assert.Equal(At(9, 11, 0), item.ActiveOccurrence);
        Assert.Equal(0, item.RepeatCount);
    }

    [Fact]
    public void Snooze_never_skips_the_next_regular_time()
    {
        var item = DailyTen();
        Schedule.Reset(item, At(8, 8, 0));
        Schedule.OnFired(item, At(8, 10, 0));          // 昨天的提醒一直沒按完成
        Schedule.Snooze(item, At(9, 9, 55));           // 今天 9:55 按稍後提醒
        Assert.Equal(At(9, 10, 0), item.NextFireAt);   // 今天 10:00 的提醒不會被跳過
        Assert.False(item.NextIsRepeat);

        Schedule.OnFired(item, At(9, 10, 0));
        Assert.Equal(At(9, 10, 0), item.ActiveOccurrence);
        Assert.Equal(At(9, 10, 30), item.NextFireAt);  // 而且今天照常重複提醒
    }

    [Fact]
    public void Same_schedule_detects_only_schedule_changes()
    {
        var item = DailyTen();
        Assert.True(Schedule.SameSchedule(item, ScheduleKind.Daily, new(10, 0, 0), new DateTime(2030, 1, 1), new List<DayOfWeek>(), 5));
        Assert.False(Schedule.SameSchedule(item, ScheduleKind.Daily, new(10, 30, 0), null, new List<DayOfWeek>(), 60));
        Assert.False(Schedule.SameSchedule(item, ScheduleKind.Interval, new(10, 0, 0), null, new List<DayOfWeek>(), 60));

        var weekly = new TodoItem { Kind = ScheduleKind.Weekly, Time = new(9, 0, 0), Days = { DayOfWeek.Monday, DayOfWeek.Friday } };
        Assert.True(Schedule.SameSchedule(weekly, ScheduleKind.Weekly, new(9, 0, 0), null, new[] { DayOfWeek.Friday, DayOfWeek.Monday }, 60));
        Assert.False(Schedule.SameSchedule(weekly, ScheduleKind.Weekly, new(9, 0, 0), null, new[] { DayOfWeek.Monday }, 60));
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

public sealed class DayHourMinuteTests
{
    [Theory]
    [InlineData(0, 0, 0, 0)]
    [InlineData(90, 0, 1, 30)]
    [InlineData(1500, 1, 1, 0)]
    public void Split(int total, int d, int h, int m) => Assert.Equal((d, h, m), DayHourMinute.Split(total));

    [Fact]
    public void Combine_and_text()
    {
        Assert.True(DayHourMinute.TryCombine("1", "2", "", out var t));
        Assert.Equal(24 * 60 + 120, t);
        Assert.False(DayHourMinute.TryCombine("-1", "0", "0", out _));
        Assert.False(DayHourMinute.TryCombine("x", "0", "0", out _));
        Assert.False(DayHourMinute.TryCombine("366", "0", "0", out _));
        Assert.Equal("1 天 2 小時", DayHourMinute.Text(24 * 60 + 120));
        Assert.Equal("30 分鐘", DayHourMinute.Text(30));
    }

    private static DateTime At(int day, int h, int m) => new(2026, 12, day, h, m, 0);

    [Fact]
    public void Day_long_repeat_crosses_midnight_until_completed()
    {
        var item = new TodoItem { Kind = ScheduleKind.Once, Date = new(2026, 12, 9), Time = new(10, 0, 0), RepeatMinutes = 24 * 60 };
        Schedule.Reset(item, At(9, 9, 0));
        Schedule.OnFired(item, At(9, 10, 0));
        Assert.Equal(At(10, 10, 0), item.NextFireAt);
        Schedule.OnFired(item, At(10, 10, 0));
        Assert.Equal(At(11, 10, 0), item.NextFireAt);
    }

    [Fact]
    public void Repeat_with_max_count_may_cross_midnight()
    {
        var item = new TodoItem { Kind = ScheduleKind.Once, Date = new(2026, 12, 9), Time = new(23, 50, 0), RepeatMinutes = 30, MaxRepeats = 2 };
        Schedule.Reset(item, At(9, 9, 0));
        Schedule.OnFired(item, At(9, 23, 50));
        Assert.Equal(new DateTime(2026, 12, 10, 0, 20, 0), item.NextFireAt);
    }
}
