using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using DeskTodo.Models;
using Microsoft.Win32;

namespace DeskTodo.Views;

public partial class EditTodoWindow : Window
{
    private static EditTodoWindow? _open;
    private readonly TodoItem? _editing;
    private string _customSound = "";

    private EditTodoWindow(TodoItem? editing, Guid? defaultGroup)
    {
        InitializeComponent();
        _editing = editing;
        Load(editing ?? new TodoItem { Date = DateTime.Today, GroupId = defaultGroup });

        // 在「管理群組」裡新增或改名後，下拉選單跟著更新
        App.Instance.Settings.Changed += OnSettingsChanged;
        Closed += (_, _) => App.Instance.Settings.Changed -= OnSettingsChanged;

        Clock.Confirmed += t => { TimeBox.Text = t.ToString(@"hh\:mm"); ClockPopup.IsOpen = false; };
        Clock.Cancelled += () => ClockPopup.IsOpen = false;
    }

    private void OnOpenClock(object sender, RoutedEventArgs e)
    {
        Clock.Value = TryParseTime(TimeBox.Text, out var t) ? t : new TimeSpan(10, 0, 0);
        ClockPopup.IsOpen = true;
    }

    private static bool TryParseTime(string text, out TimeSpan time) =>
        TimeSpan.TryParseExact(text.Trim(), new[] { @"h\:mm", @"hh\:mm" }, CultureInfo.InvariantCulture, out time)
        && time < TimeSpan.FromDays(1);

    /// <summary>開啟編輯視窗；item 為 null 代表新增。同時只開一個。</summary>
    public static void Open(TodoItem? item, Guid? defaultGroup = null)
    {
        _open?.Close();
        _open = new EditTodoWindow(item, defaultGroup);
        _open.Closed += (_, _) => _open = null;
        _open.Show();
        _open.Activate();
    }

    private void OnSettingsChanged() => FillGroups(SelectedGroup);

    private void OnManageGroups(object sender, RoutedEventArgs e) => GroupsWindow.Open();

    private Guid? SelectedGroup => (GroupBox.SelectedItem as ComboBoxItem)?.Tag as Guid?;

    private void FillGroups(Guid? select)
    {
        GroupBox.Items.Clear();
        GroupBox.Items.Add(new ComboBoxItem { Content = "（不分組）", Tag = null });
        GroupBox.SelectedIndex = 0;
        foreach (var g in App.Instance.Settings.Value.Groups)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            Brush fill = Brushes.Gray;
            try { if (TodoGroup.IsValidColor(g.Color)) fill = (Brush)new BrushConverter().ConvertFromString(g.Color)!; }
            catch { }
            row.Children.Add(new Ellipse { Width = 10, Height = 10, Fill = fill, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(new TextBlock { Text = g.Name });
            var cbi = new ComboBoxItem { Content = row, Tag = g.Id };
            GroupBox.Items.Add(cbi);
            if (g.Id == select) GroupBox.SelectedItem = cbi;
        }
    }

    private CheckBox DayBox(DayOfWeek d) => d switch
    {
        DayOfWeek.Sunday => Day0, DayOfWeek.Monday => Day1, DayOfWeek.Tuesday => Day2,
        DayOfWeek.Wednesday => Day3, DayOfWeek.Thursday => Day4, DayOfWeek.Friday => Day5, _ => Day6,
    };

    private void Load(TodoItem i)
    {
        Title = _editing is null ? "新增待辦" : "編輯待辦";
        TitleBox.Text = i.Title;
        MessageBox_.Text = i.Message;
        FillGroups(i.GroupId);
        TimeBox.Text = i.Time.ToString(@"hh\:mm");
        DateBox.SelectedDate = i.Date ?? DateTime.Today;
        SetDuration(IntervalDays, IntervalHours, IntervalMinutes, i.IntervalMinutes);
        SetDuration(RepeatDays, RepeatHours, RepeatMinutes, i.RepeatMinutes);
        MaxRepeatBox.Text = i.MaxRepeats.ToString();
        foreach (var d in Enum.GetValues<DayOfWeek>()) DayBox(d).IsChecked = i.Days.Contains(d);

        (i.Kind switch
        {
            ScheduleKind.Once => KindOnce,
            ScheduleKind.Weekly => KindWeekly,
            ScheduleKind.Interval => KindInterval,
            _ => KindDaily,
        }).IsChecked = true;

        if (i.Sound is "default" or "none")
            SoundBox.SelectedIndex = i.Sound == "none" ? 1 : 0;
        else
        {
            _customSound = i.Sound;
            SoundPath.Text = System.IO.Path.GetFileName(i.Sound);
            SoundBox.SelectedIndex = 2;
        }
        UpdateRows();
    }

    private static void SetDuration(TextBox days, TextBox hours, TextBox minutes, int total)
    {
        var (d, h, m) = DayHourMinute.Split(total);
        days.Text = d.ToString();
        hours.Text = h.ToString();
        minutes.Text = m.ToString();
    }

    private ScheduleKind SelectedKind =>
        KindOnce.IsChecked == true ? ScheduleKind.Once
        : KindWeekly.IsChecked == true ? ScheduleKind.Weekly
        : KindInterval.IsChecked == true ? ScheduleKind.Interval
        : ScheduleKind.Daily;

    private void OnKindChanged(object sender, RoutedEventArgs e) => UpdateRows();

    private void UpdateRows()
    {
        if (TimeRow is null) return; // InitializeComponent 期間
        var k = SelectedKind;
        TimeRow.Visibility = k == ScheduleKind.Interval ? Visibility.Collapsed : Visibility.Visible;
        DateRow.Visibility = k == ScheduleKind.Once ? Visibility.Visible : Visibility.Collapsed;
        DaysRow.Visibility = k == ScheduleKind.Weekly ? Visibility.Visible : Visibility.Collapsed;
        IntervalRow.Visibility = k == ScheduleKind.Interval ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnSoundChanged(object sender, SelectionChangedEventArgs e)
    {
        if ((SoundBox.SelectedItem as ComboBoxItem)?.Tag as string != "custom") { SoundPath.Text = ""; return; }
        if (!IsLoaded && _customSound != "") return; // 載入既有設定時不跳檔案選擇
        var dlg = new OpenFileDialog { Filter = "WAV 音效檔 (*.wav)|*.wav" };
        if (dlg.ShowDialog(this) == true)
        {
            _customSound = dlg.FileName;
            SoundPath.Text = System.IO.Path.GetFileName(dlg.FileName);
        }
        else if (_customSound == "")
        {
            SoundBox.SelectedIndex = 0;
        }
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        string? error = null;
        var kind = SelectedKind;

        if (string.IsNullOrWhiteSpace(TitleBox.Text)) error = "請輸入標題。";

        var time = TimeSpan.Zero;
        if (error is null && kind != ScheduleKind.Interval &&
            !TryParseTime(TimeBox.Text, out time))
            error = "時間格式要像 10:00 或 9:30，也可以按「選時間」用時鐘選。";

        var days = Enum.GetValues<DayOfWeek>().Where(d => DayBox(d).IsChecked == true).ToList();
        if (error is null && kind == ScheduleKind.Weekly && days.Count == 0) error = "請至少勾選一天。";
        if (error is null && kind == ScheduleKind.Once && DateBox.SelectedDate is null) error = "請選擇日期。";

        int interval = 60, repeat = 0, maxRepeat = 0;
        if (error is null && kind == ScheduleKind.Interval &&
            (!DayHourMinute.TryCombine(IntervalDays.Text, IntervalHours.Text, IntervalMinutes.Text, out interval) || interval < 1))
            error = "提醒間隔的天、時、分要填 0 以上的整數，合計至少 1 分鐘、最多 365 天。";
        if (error is null && !DayHourMinute.TryCombine(RepeatDays.Text, RepeatHours.Text, RepeatMinutes.Text, out repeat))
            error = "再提醒間隔的天、時、分要填 0 以上的整數，合計最多 365 天。";
        if (error is null && (!int.TryParse(MaxRepeatBox.Text, out maxRepeat) || maxRepeat < 0))
            error = "最多次數要是 0 以上的整數。";

        if (error is not null) { ErrorText.Text = error; return; }

        var app = App.Instance;
        var store = app.Store;
        TodoItem item;
        if (_editing is null)
        {
            item = new TodoItem();
        }
        else if (store.Find(_editing.Id) is { } existing)
        {
            item = existing;
        }
        else
        {
            ErrorText.Text = "這個待辦已經被刪除了，請關閉視窗。";
            return;
        }

        var date = DateBox.SelectedDate?.Date;
        // 只改提醒文字、標題等內容時，不要取消正在進行的提醒。
        var scheduleChanged = _editing is null || !item.Enabled ||
                              !Schedule.SameSchedule(item, kind, time, date, days, interval);
        if (scheduleChanged && kind == ScheduleKind.Once && date!.Value + time <= DateTime.Now)
        {
            ErrorText.Text = "單次提醒的時間已經過了。";
            return;
        }

        item.Title = TitleBox.Text.Trim();
        item.Message = MessageBox_.Text;
        item.GroupId = SelectedGroup;
        item.Kind = kind;
        item.Time = time;
        item.Date = date;
        item.Days = days;
        item.IntervalMinutes = interval;
        item.RepeatMinutes = repeat;
        item.MaxRepeats = maxRepeat;
        item.Sound = ((SoundBox.SelectedItem as ComboBoxItem)?.Tag as string) switch
        {
            "none" => "none",
            "custom" when _customSound != "" => _customSound,
            _ => "default",
        };
        item.Enabled = true;

        if (scheduleChanged || (item.NextFireAt is null && !item.IsAlerting))
        {
            Schedule.Reset(item, DateTime.Now);
            app.Notifications.Remove(item.Id);
            ReminderPopup.CloseFor(item.Id);
        }
        else
        {
            ReminderPopup.UpdateFor(item);
        }

        if (_editing is null) store.Items.Add(item);
        store.Save();
        Close();
    }
}
