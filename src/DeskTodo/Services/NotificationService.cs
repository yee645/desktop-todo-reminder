using System.IO;
using System.Media;
using DeskTodo.Models;
using Microsoft.Toolkit.Uwp.Notifications;

namespace DeskTodo.Services;

/// <summary>Windows Toast 通知 + 提示音。每個待辦只保留一則通知，新的會取代舊的。</summary>
public sealed class NotificationService
{
    public const string ActionDone = "done";
    public const string ActionSnooze = "snooze";
    public const string ActionOpen = "open";
    private const string Group = "todo";

    /// <summary>使用者點了通知或通知上的按鈕：(動作, 待辦 Id, 通知所屬那一輪的時間 ticks；0 = 不明)。</summary>
    public event Action<string, Guid, long>? Activated;

    private readonly object _gate = new();
    private readonly List<(string, Guid, long)> _pending = new();
    private bool _ready;

    public NotificationService()
    {
        // 程式沒開時點通知，Windows 會啟動程式並很早就送來點擊事件；先存起來，等資料讀好再處理。
        ToastNotificationManagerCompat.OnActivated += e =>
        {
            try
            {
                var args = ToastArguments.Parse(e.Argument);
                if (!args.TryGetValue("id", out var idText) || !Guid.TryParse(idText, out var id)) return;
                var action = args.TryGetValue("action", out var a) ? a : ActionOpen;
                var round = args.TryGetValue("round", out var r) && long.TryParse(r, out var ticks) ? ticks : 0;
                lock (_gate)
                {
                    if (!_ready) { _pending.Add((action, id, round)); return; }
                }
                Activated?.Invoke(action, id, round);
            }
            catch (Exception ex)
            {
                Log.Error("處理通知點擊失敗", ex);
            }
        };
    }

    /// <summary>程式準備好了：處理啟動期間累積的通知點擊。</summary>
    public void Ready()
    {
        List<(string, Guid, long)> queued;
        lock (_gate)
        {
            _ready = true;
            queued = _pending.ToList();
            _pending.Clear();
        }
        foreach (var (action, id, round) in queued) Activated?.Invoke(action, id, round);
    }

    private static string TagOf(Guid id) => id.ToString("N");

    public void Show(TodoItem item)
    {
        var preview = item.Message.Length > 60 ? item.Message[..60] + "…" : item.Message;
        var title = item.RepeatCount > 0 ? $"再次提醒（第 {item.RepeatCount + 1} 次）：{item.Title}" : item.Title;
        var id = item.Id.ToString();
        var round = (item.ActiveOccurrence?.Ticks ?? 0).ToString();

        var builder = new ToastContentBuilder()
            .AddArgument("action", ActionOpen)
            .AddArgument("id", id)
            .AddArgument("round", round)
            .AddText(title)
            .AddText(string.IsNullOrWhiteSpace(preview) ? "點這裡查看提醒" : preview)
            .AddButton(new ToastButton().SetContent("待辦完成")
                .AddArgument("action", ActionDone).AddArgument("id", id).AddArgument("round", round))
            .AddButton(new ToastButton().SetContent("10 分鐘後提醒")
                .AddArgument("action", ActionSnooze).AddArgument("id", id).AddArgument("round", round));

        var customWav = item.Sound is not ("default" or "none") && File.Exists(item.Sound);
        if (item.Sound == "none" || customWav)
            builder.AddAudio(new ToastAudio { Silent = true });

        builder.Show(toast =>
        {
            toast.Tag = TagOf(item.Id);
            toast.Group = Group;
        });

        if (customWav)
        {
            try { new SoundPlayer(item.Sound).Play(); } catch { /* 音檔壞掉就算了 */ }
        }
    }

    /// <summary>從通知中心移除這個待辦的通知（完成、刪除或改了排程時）。</summary>
    public void Remove(Guid id)
    {
        try
        {
            ToastNotificationManagerCompat.History.Remove(TagOf(id), Group);
        }
        catch (Exception ex)
        {
            Log.Error("移除通知失敗", ex);
        }
    }
}
