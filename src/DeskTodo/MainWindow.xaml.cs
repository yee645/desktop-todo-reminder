using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using DeskTodo.Models;
using DeskTodo.Native;
using DeskTodo.Services;
using DeskTodo.Views;

namespace DeskTodo;

public partial class MainWindow : Window
{
    private readonly App _app = App.Instance;
    private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(30) };

    public MainWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => DesktopLayer.Attach(this);
        VersionText.Text = $"版本 {_app.Updates.CurrentVersion}";

        _app.Store.Changed += Refresh;
        _clock.Tick += (_, _) => Refresh();
        _clock.Start();
        Refresh();
    }

    private void Refresh()
    {
        var items = _app.Store.Items;
        AlertList.ItemsSource = items.Where(i => i.IsAlerting).Select(TodoRow.From).ToList();
        TodoList.ItemsSource = items
            .OrderBy(i => i.Enabled ? 0 : 1)
            .ThenBy(i => i.NextFireAt ?? DateTime.MaxValue)
            .Select(TodoRow.From).ToList();
        EmptyHint.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static Guid IdOf(object sender) => (Guid)((FrameworkElement)sender).Tag;

    private void OnDragArea(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed && e.OriginalSource is not Button) DragMove();
    }

    private void OnAdd(object sender, RoutedEventArgs e) => EditTodoWindow.Open(null);

    private void OnEdit(object sender, RoutedEventArgs e) => EditTodoWindow.Open(_app.Store.Find(IdOf(sender)));

    private void OnDelete(object sender, RoutedEventArgs e)
    {
        var item = _app.Store.Find(IdOf(sender));
        if (item is null) return;
        if (MessageBox.Show($"確定刪除「{item.Title}」？", "刪除待辦", MessageBoxButton.YesNo, MessageBoxImage.Question,
                MessageBoxResult.No, MessageBoxOptions.DefaultDesktopOnly) != MessageBoxResult.Yes) return;
        _app.Store.Items.Remove(item);
        _app.Store.Save();
    }

    private void OnCopy(object sender, RoutedEventArgs e)
    {
        var item = _app.Store.Find(IdOf(sender));
        if (item is null || sender is not Button button) return;
        var ok = ClipboardHelper.TryCopy(string.IsNullOrEmpty(item.Message) ? item.Title : item.Message);
        var original = button.Content;
        button.Content = ok ? "已複製 ✓" : "複製失敗";
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
        t.Tick += (_, _) => { button.Content = original; t.Stop(); };
        t.Start();
    }

    private void OnExit(object sender, RoutedEventArgs e) => Application.Current.Shutdown();

    private void OnDone(object sender, RoutedEventArgs e) => _app.Complete(IdOf(sender));

    private void OnSnooze(object sender, RoutedEventArgs e) => _app.Snooze(IdOf(sender));
}
