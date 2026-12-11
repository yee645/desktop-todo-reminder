namespace DeskTodo.Models;

public enum ScheduleKind
{
    Once,      // 單次：指定日期 + 時間
    Daily,     // 每天
    Weekly,    // 每週指定星期幾
    Interval,  // 每隔 N 分鐘
}

public sealed class TodoItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "";
    /// <summary>時間到時顯示、可一鍵複製的提醒文字。</summary>
    public string Message { get; set; } = "";

    public ScheduleKind Kind { get; set; } = ScheduleKind.Daily;
    /// <summary>單次提醒的日期。</summary>
    public DateTime? Date { get; set; }
    /// <summary>每日／每週／單次的時間（當天 0 點起算）。</summary>
    public TimeSpan Time { get; set; } = new(10, 0, 0);
    public List<DayOfWeek> Days { get; set; } = new();
    public int IntervalMinutes { get; set; } = 60;

    /// <summary>未完成時隔幾分鐘再提醒，0 = 不重複。</summary>
    public int RepeatMinutes { get; set; } = 30;
    /// <summary>最多重複提醒幾次，0 = 直到當天結束。</summary>
    public int MaxRepeats { get; set; } = 0;

    /// <summary>"default"、"none" 或 .wav 檔路徑。</summary>
    public string Sound { get; set; } = "default";
    public bool Enabled { get; set; } = true;
    /// <summary>所屬的顏色群組，null = 不分組。</summary>
    public Guid? GroupId { get; set; }

    // ---- 執行狀態 ----
    /// <summary>下一次要跳提醒的時間（可能是正式排程，也可能是重複提醒或稍後提醒）。</summary>
    public DateTime? NextFireAt { get; set; }
    /// <summary>目前這一輪提醒對應的排程時間；null 代表沒有進行中的提醒。</summary>
    public DateTime? ActiveOccurrence { get; set; }
    public int RepeatCount { get; set; }
    /// <summary>NextFireAt 是「同一輪的再提醒／稍後提醒」，而不是新的排程。</summary>
    public bool NextIsRepeat { get; set; }
    public DateTime? LastCompletedAt { get; set; }

    public bool IsAlerting => ActiveOccurrence is not null;
}
