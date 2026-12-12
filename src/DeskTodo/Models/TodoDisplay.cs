namespace DeskTodo.Models;

/// <summary>畫面顯示用的文字。</summary>
public static class TodoDisplay
{
    private static readonly string[] DayNames = { "日", "一", "二", "三", "四", "五", "六" };

    public static string ScheduleText(TodoItem i) => i.Kind switch
    {
        ScheduleKind.Once => $"{i.Date:yyyy/MM/dd} {i.Time:hh\\:mm}",
        ScheduleKind.Daily => $"每天 {i.Time:hh\\:mm}",
        ScheduleKind.Weekly => $"每週{string.Join("、", i.Days.OrderBy(d => (int)d).Select(d => DayNames[(int)d]))} {i.Time:hh\\:mm}",
        ScheduleKind.Interval => $"每 {i.IntervalMinutes} 分鐘",
        _ => "",
    };

    public static string NextText(TodoItem i)
    {
        if (!i.Enabled) return i.Kind == ScheduleKind.Once && i.LastCompletedAt is not null ? "已完成" : "已停用";
        if (i.NextFireAt is not { } next) return "沒有下一次";
        var day = next.Date == DateTime.Today ? "今天"
            : next.Date == DateTime.Today.AddDays(1) ? "明天"
            : next.ToString("MM/dd");
        var prefix = i.IsAlerting ? "未完成，將於" : "下次";
        var suffix = i.IsAlerting ? "再提醒" : "";
        return $"{prefix} {day} {next:HH:mm} {suffix}".TrimEnd();
    }
}

public sealed record TodoRow(Guid Id, string Title, string Message, string Schedule, string Next, bool IsAlerting)
{
    public static TodoRow From(TodoItem i) =>
        new(i.Id, i.Title, i.Message, TodoDisplay.ScheduleText(i), TodoDisplay.NextText(i), i.IsAlerting);
}
