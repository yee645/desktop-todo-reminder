using Microsoft.Toolkit.Uwp.Notifications;
using Velopack;

namespace DeskTodo;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // Velopack 必須最先執行：處理安裝/更新/解除安裝的掛勾，並在啟動時套用已下載的更新。
        VelopackApp.Build()
            .OnBeforeUninstallFastCallback(_ =>
            {
                ToastNotificationManagerCompat.Uninstall();
                Services.AutoStart.Remove();
            })
            .Run();

        // 只允許一個執行個體。
        using var mutex = new Mutex(true, @"Local\DeskTodo.SingleInstance", out var isFirst);
        if (!isFirst) return;

        var app = new App();
        app.InitializeComponent();
        app.Run();
    }
}
