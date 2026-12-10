using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using DeskTodo.Models;
using DeskTodo.Services;

namespace DeskTodo.Views;

/// <summary>提醒卡（最上層），方便直接複製文字。點通知時會開啟；提醒時間到時也會自動跳出（不搶焦點）。</summary>
public partial class ReminderPopup : Window
{
    private static readonly Dictionary<Guid, ReminderPopup> Open = new();
    private readonly Guid _id;
    private readonly DispatcherTimer _copyReset = new() { Interval = TimeSpan.FromSeconds(1.5) };

    private ReminderPopup(TodoItem item)
    {
        InitializeComponent();
        _id = item.Id;
        Fill(item);
        Closed += (_, _) => Open.Remove(_id);
        _copyReset.Tick += (_, _) => { _copyReset.Stop(); CopyButton.Content = "複製提醒文字"; };
    }

    private void Fill(TodoItem item)
    {
        TitleText.Text = item.Title;
        MessageText.Text = item.Message;
    }

    public static int OpenCount => Open.Count;

    /// <param name="activate">true：使用者主動開啟（置中並取得焦點）；false：自動跳出（右下角、不打斷正在打字的視窗）。</param>
    public static void ShowFor(TodoItem item, bool activate = true)
    {
        if (!Open.TryGetValue(item.Id, out var w))
        {
            w = new ReminderPopup(item);
            if (!activate)
            {
                w.ShowActivated = false;
                w.WindowStartupLocation = WindowStartupLocation.Manual;
                var offset = Open.Count * 28;
                var area = SystemParameters.WorkArea;
                w.Left = area.Right - w.Width - 16 - offset;
                w.Top = area.Bottom - 200 - offset;
                w.SizeChanged += (_, _) =>
                    w.Top = Math.Max(area.Top, SystemParameters.WorkArea.Bottom - w.ActualHeight - 16 - offset);
            }
            Open[item.Id] = w;
            w.Show();
        }
        else
        {
            w.Fill(item);
        }
        if (activate) w.Activate();
    }

    /// <summary>待辦內容被修改時，更新已開啟的提醒卡。</summary>
    public static void UpdateFor(TodoItem item)
    {
        if (Open.TryGetValue(item.Id, out var w)) w.Fill(item);
    }

    public static void CloseFor(Guid id)
    {
        if (Open.TryGetValue(id, out var w)) w.Close();
    }

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private void OnCopy(object sender, RoutedEventArgs e)
    {
        CopyButton.Content = ClipboardHelper.TryCopy(MessageText.Text) ? "已複製 ✓" : "複製失敗";
        _copyReset.Stop();
        _copyReset.Start();
    }

    private void OnSnooze(object sender, RoutedEventArgs e) => App.Instance.Snooze(_id);
    private void OnDone(object sender, RoutedEventArgs e) => App.Instance.Complete(_id);
    private void OnClose(object sender, RoutedEventArgs e) => Close();
}
