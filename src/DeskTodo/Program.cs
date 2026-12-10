using DeskTodo.Services;
using Microsoft.Toolkit.Uwp.Notifications;
using Velopack;

namespace DeskTodo;

public static class Program
{
    private const string ShowSignalName = @"Local\DeskTodo.ShowPanel";

    [STAThread]
    public static void Main(string[] args)
    {
        try
        {
            // Velopack 必須最先執行：處理安裝/更新/解除安裝的掛勾，並在啟動時套用已下載的更新。
            VelopackApp.Build()
                .OnBeforeUninstallFastCallback(_ =>
                {
                    ToastNotificationManagerCompat.Uninstall();
                    AutoStart.Remove();
                })
                .Run();

            // 只允許一個執行個體；第二次開啟時，請已經在執行的那一個把待辦視窗叫出來。
            using var mutex = new Mutex(true, @"Local\DeskTodo.SingleInstance", out var isFirst);
            using var showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, ShowSignalName);
            if (!isFirst)
            {
                showSignal.Set();
                return;
            }

            var app = new App();
            app.InitializeComponent();
            ThreadPool.RegisterWaitForSingleObject(showSignal, (_, _) =>
                app.Dispatcher.InvokeAsync(() => app.ShowPanel()), null, Timeout.Infinite, false);
            app.Run();
        }
        catch (Exception ex)
        {
            Log.Error("程式啟動或執行時發生嚴重錯誤", ex);
            throw;
        }
    }
}
