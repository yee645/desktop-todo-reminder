namespace DeskTodo.Models;

/// <summary>分鐘數和「天、時、分」之間的轉換。</summary>
public static class DayHourMinute
{
    public const int MinutesPerDay = 24 * 60;

    public static (int Days, int Hours, int Minutes) Split(int totalMinutes)
    {
        totalMinutes = Math.Max(0, totalMinutes);
        return (totalMinutes / MinutesPerDay, totalMinutes % MinutesPerDay / 60, totalMinutes % 60);
    }

    /// <summary>空白當成 0；每一格都要是 0 以上的整數。總長上限 365 天。</summary>
    public static bool TryCombine(string days, string hours, string minutes, out int total)
    {
        total = 0;
        if (!TryPart(days, out var d) || !TryPart(hours, out var h) || !TryPart(minutes, out var m)) return false;
        var sum = (long)d * MinutesPerDay + (long)h * 60 + m;
        if (sum > 365L * MinutesPerDay) return false;
        total = (int)sum;
        return true;
    }

    private static bool TryPart(string text, out int value)
    {
        text = text.Trim();
        if (text == "") { value = 0; return true; }
        return int.TryParse(text, out value) && value >= 0;
    }

    /// <summary>例如 90 → "1 小時 30 分鐘"、1440 → "1 天"。</summary>
    public static string Text(int totalMinutes)
    {
        var (d, h, m) = Split(totalMinutes);
        var parts = new List<string>();
        if (d > 0) parts.Add($"{d} 天");
        if (h > 0) parts.Add($"{h} 小時");
        if (m > 0 || parts.Count == 0) parts.Add($"{m} 分鐘");
        return string.Join(" ", parts);
    }
}
