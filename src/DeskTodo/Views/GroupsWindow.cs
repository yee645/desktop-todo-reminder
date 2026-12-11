using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DeskTodo.Models;
using DeskTodo.Services;
using Forms = System.Windows.Forms;

namespace DeskTodo.Views;

/// <summary>管理顏色群組：新增、改名、換顏色、刪除。按「儲存」才會套用。</summary>
public sealed class GroupsWindow : Window
{
    private static GroupsWindow? _open;
    private readonly App _app = App.Instance;
    private readonly List<TodoGroup> _work;
    private readonly StackPanel _rows = new();
    private readonly TextBlock _error = new() { Foreground = Brushes.Firebrick, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };

    public static void Open()
    {
        if (_open is null)
        {
            _open = new GroupsWindow();
            _open.Closed += (_, _) => _open = null;
            _open.Show();
        }
        _open.Activate();
    }

    private GroupsWindow()
    {
        Title = "顏色群組";
        Width = 560;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Topmost = true;
        try { Icon = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/Assets/app.ico")); } catch { }

        _work = _app.Settings.Value.Groups
            .Select(g => new TodoGroup { Id = g.Id, Name = g.Name, Color = TodoGroup.IsValidColor(g.Color) ? g.Color : TodoGroup.Palette[0] })
            .ToList();

        var root = new StackPanel { Margin = new Thickness(16) };
        root.Children.Add(new TextBlock
        {
            Text = "替待辦分組並標上顏色。群組名稱可以自己取，例如「客戶催件」「公司內部」。",
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10),
        });
        root.Children.Add(new ScrollViewer
        {
            Content = _rows, MaxHeight = 420, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        });

        var add = new Button { Content = "＋ 新增群組", Padding = new Thickness(10, 3, 10, 3), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 6, 0, 0) };
        add.Click += (_, _) =>
        {
            _work.Add(new TodoGroup { Name = "", Color = TodoGroup.NextColor(_work) });
            Rebuild(focusLast: true);
        };
        root.Children.Add(add);
        root.Children.Add(_error);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        var cancel = new Button { Content = "取消", Width = 80, Margin = new Thickness(0, 0, 8, 0), IsCancel = true };
        var save = new Button { Content = "儲存", Width = 80, IsDefault = true };
        save.Click += (_, _) => Save();
        buttons.Children.Add(cancel);
        buttons.Children.Add(save);
        root.Children.Add(buttons);

        Content = root;
        if (_work.Count == 0) _work.Add(new TodoGroup { Name = "", Color = TodoGroup.Palette[0] });
        Rebuild(focusLast: _work.Count == 1 && _work[0].Name == "");
    }

    private static Brush BrushOf(string color)
    {
        try { return (Brush)new BrushConverter().ConvertFromString(color)!; }
        catch { return Brushes.Gray; }
    }

    private void Rebuild(bool focusLast = false)
    {
        _rows.Children.Clear();
        TextBox? last = null;
        for (var index = 0; index < _work.Count; index++)
        {
            var g = _work[index];
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };

            var preview = new Border
            {
                Width = 22, Height = 22, CornerRadius = new CornerRadius(11), Background = BrushOf(g.Color),
                BorderBrush = Brushes.DimGray, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            row.Children.Add(preview);

            var name = new TextBox { Text = g.Name, Width = 140, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0), MaxLength = 30 };
            name.TextChanged += (_, _) => g.Name = name.Text;
            row.Children.Add(name);
            last = name;

            var del = new Button { Content = "刪除", Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(6, 0, 0, 0) };
            del.Click += (_, _) =>
            {
                var used = _app.Store.Items.Count(i => i.GroupId == g.Id);
                if (used > 0 && MessageBox.Show(this,
                        $"「{(g.Name == "" ? "未命名" : g.Name)}」裡有 {used} 個待辦。刪除群組後，這些待辦會變成「不分組」（待辦本身不會被刪除）。",
                        "刪除群組", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
                _work.Remove(g);
                Rebuild();
            };
            DockPanel.SetDock(del, Dock.Right);
            row.Children.Insert(0, del);

            var more = new Button { Content = "其他顏色…", Padding = new Thickness(6, 2, 6, 2), Margin = new Thickness(4, 0, 0, 0) };
            more.Click += (_, _) =>
            {
                using var dlg = new Forms.ColorDialog { FullOpen = true, AnyColor = true };
                try
                {
                    var c = (Color)ColorConverter.ConvertFromString(g.Color);
                    dlg.Color = System.Drawing.Color.FromArgb(c.R, c.G, c.B);
                }
                catch { }
                // 本視窗是最上層，顏色對話框要指定擁有者才不會被蓋住
                var owner = new Forms.NativeWindow();
                owner.AssignHandle(new System.Windows.Interop.WindowInteropHelper(this).Handle);
                Forms.DialogResult result;
                try { result = dlg.ShowDialog(owner); }
                finally { owner.ReleaseHandle(); }
                if (result != Forms.DialogResult.OK) return;
                g.Color = $"#{dlg.Color.R:X2}{dlg.Color.G:X2}{dlg.Color.B:X2}";
                Rebuild();
            };
            DockPanel.SetDock(more, Dock.Right);
            row.Children.Insert(1, more);

            var swatches = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
            foreach (var color in TodoGroup.Palette)
            {
                var selected = string.Equals(color, g.Color, StringComparison.OrdinalIgnoreCase);
                var sw = new Button
                {
                    Width = 18, Height = 18, Margin = new Thickness(1), Cursor = System.Windows.Input.Cursors.Hand,
                    Background = BrushOf(color), BorderThickness = new Thickness(selected ? 2.5 : 0.5),
                    BorderBrush = selected ? Brushes.Black : Brushes.DimGray, ToolTip = color,
                };
                sw.Click += (_, _) => { g.Color = color; Rebuild(); };
                swatches.Children.Add(sw);
            }
            row.Children.Add(swatches);

            _rows.Children.Add(row);
        }
        if (_work.Count == 0)
            _rows.Children.Add(new TextBlock { Text = "還沒有群組。", Foreground = Brushes.Gray, Margin = new Thickness(0, 0, 0, 8) });
        if (focusLast && last is not null)
            Dispatcher.BeginInvoke(() => { last.Focus(); last.SelectAll(); });
    }

    private void Save()
    {
        foreach (var g in _work) g.Name = g.Name.Trim();
        if (_work.Any(g => g.Name == ""))
        {
            _error.Text = "每個群組都要有名稱（不要的群組請按「刪除」）。";
            return;
        }
        var dup = _work.GroupBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase).FirstOrDefault(x => x.Count() > 1);
        if (dup is not null)
        {
            _error.Text = $"群組名稱「{dup.Key}」重複了。";
            return;
        }

        // 被刪掉的群組：底下的待辦改成不分組
        var ids = _work.Select(g => g.Id).ToHashSet();
        var orphans = _app.Store.Items.Where(i => i.GroupId is { } id && !ids.Contains(id)).ToList();
        foreach (var i in orphans) i.GroupId = null;

        _app.Settings.Value.Groups = _work;
        _app.Settings.Save();
        _app.Settings.Flush();
        if (orphans.Count > 0) _app.Store.Save();
        Close();
    }
}
