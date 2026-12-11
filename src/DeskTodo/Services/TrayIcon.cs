using System.Windows;
using DeskTodo.Views;
using Forms = System.Windows.Forms;

namespace DeskTodo.Services;

/// <summary>右下角系統匣圖示與選單。</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private readonly Forms.ToolStripMenuItem _toggle;
    private readonly Forms.ToolStripMenuItem _update;

    public TrayIcon(App app)
    {
        var stream = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/app.ico"))!.Stream;
        var menu = new Forms.ContextMenuStrip();

        _toggle = new Forms.ToolStripMenuItem("隱藏待辦視窗", null, (_, _) => Safe(app.TogglePanel));
        menu.Items.Add(_toggle);
        menu.Items.Add("新增待辦…", null, (_, _) => Safe(() => EditTodoWindow.Open(null)));
        menu.Items.Add("顏色群組…", null, (_, _) => Safe(GroupsWindow.Open));
        menu.Items.Add("紓壓小沙包 🥊", null, (_, _) => Safe(SandbagWindow.Toggle));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("設定…", null, (_, _) => Safe(SettingsWindow.Open));
        _update = new Forms.ToolStripMenuItem("新版本已下載，立即更新並重新啟動", null, (_, _) => Safe(app.Updates.ApplyNow))
        {
            Visible = false,
            Font = new System.Drawing.Font(menu.Font, System.Drawing.FontStyle.Bold),
        };
        menu.Items.Add(_update);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("結束", null, (_, _) => Safe(app.Shutdown));
        menu.Opening += (_, _) => _toggle.Text = app.PanelVisible ? "隱藏待辦視窗" : "顯示待辦視窗";

        _icon = new Forms.NotifyIcon
        {
            Icon = new System.Drawing.Icon(stream),
            Text = "桌布待辦提醒器",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _icon.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) Safe(app.TogglePanel); };
        _icon.MouseDoubleClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) Safe(SandbagWindow.Toggle); };
    }

    /// <summary>
    /// 系統匣是 WinForms 的元件，這裡丟出的例外不會被 WPF 攔到，會跳出當機視窗，所以每個動作都包起來。
    /// </summary>
    private static void Safe(Action action)
    {
        try { action(); }
        catch (Exception ex) { Log.Error("系統匣動作失敗", ex); }
    }

    /// <summary>滑鼠移到圖示上時顯示還有幾件提醒沒完成。</summary>
    public void SetAlertCount(int count)
    {
        _icon.Text = count > 0 ? $"桌布待辦提醒器：{count} 件提醒未完成" : "桌布待辦提醒器";
    }

    public void ShowUpdateReady(string version)
    {
        _update.Text = $"新版本 {version} 已下載，立即更新並重新啟動";
        _update.Visible = true;
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }
}
