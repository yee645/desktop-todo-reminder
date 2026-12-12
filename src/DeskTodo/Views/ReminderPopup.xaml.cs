using System.Windows;
using System.Windows.Input;
using DeskTodo.Models;
using DeskTodo.Services;

namespace DeskTodo.Views;

/// <summary>點通知後跳出的提醒卡（最上層），方便直接複製文字。</summary>
public partial class ReminderPopup : Window
{
    private static readonly Dictionary<Guid, ReminderPopup> Open = new();
    private readonly Guid _id;

    private ReminderPopup(TodoItem item)
    {
        InitializeComponent();
        _id = item.Id;
        TitleText.Text = item.Title;
        MessageText.Text = item.Message;
        Closed += (_, _) => Open.Remove(_id);
    }

    public static void ShowFor(TodoItem item)
    {
        if (!Open.TryGetValue(item.Id, out var w))
        {
            w = new ReminderPopup(item);
            Open[item.Id] = w;
            w.Show();
        }
        w.Activate();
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
    }

    private void OnSnooze(object sender, RoutedEventArgs e) => App.Instance.Snooze(_id);
    private void OnDone(object sender, RoutedEventArgs e) => App.Instance.Complete(_id);
    private void OnClose(object sender, RoutedEventArgs e) => Close();
}
