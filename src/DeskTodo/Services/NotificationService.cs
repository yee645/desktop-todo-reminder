using System.IO;
using System.Media;
using DeskTodo.Models;
using Microsoft.Toolkit.Uwp.Notifications;

namespace DeskTodo.Services;

/// <summary>Windows Toast 通知 + 提示音。</summary>
public sealed class NotificationService
{
    public const string ActionDone = "done";
    public const string ActionSnooze = "snooze";
    public const string ActionOpen = "open";

    /// <summary>使用者點了通知或通知上的按鈕：(動作, 待辦 Id)。在背景執行緒觸發。</summary>
    public event Action<string, Guid>? Activated;

    public NotificationService()
    {
        ToastNotificationManagerCompat.OnActivated += e =>
        {
            var args = ToastArguments.Parse(e.Argument);
            if (args.TryGetValue("id", out var idText) && Guid.TryParse(idText, out var id))
            {
                var action = args.TryGetValue("action", out var a) ? a : ActionOpen;
                Activated?.Invoke(action, id);
            }
        };
    }

    public void Show(TodoItem item)
    {
        var preview = item.Message.Length > 60 ? item.Message[..60] + "…" : item.Message;
        var title = item.RepeatCount > 0 ? $"再次提醒（第 {item.RepeatCount + 1} 次）：{item.Title}" : item.Title;

        var builder = new ToastContentBuilder()
            .AddArgument("action", ActionOpen)
            .AddArgument("id", item.Id.ToString())
            .AddText(title)
            .AddText(string.IsNullOrWhiteSpace(preview) ? "點這裡查看提醒" : preview)
            .AddButton(new ToastButton().SetContent("待辦完成")
                .AddArgument("action", ActionDone).AddArgument("id", item.Id.ToString()))
            .AddButton(new ToastButton().SetContent("10 分鐘後提醒")
                .AddArgument("action", ActionSnooze).AddArgument("id", item.Id.ToString()));

        var customWav = item.Sound is not ("default" or "none") && File.Exists(item.Sound);
        if (item.Sound == "none" || customWav)
            builder.AddAudio(new ToastAudio { Silent = true });

        builder.Show();

        if (customWav)
        {
            try { new SoundPlayer(item.Sound).Play(); } catch { /* 音檔壞掉就算了 */ }
        }
    }
}
