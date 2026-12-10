using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using DeskTodo.Services;

namespace DeskTodo.Native;

/// <summary>
/// 讓視窗固定在所有應用程式之下（桌面圖示之上），且不出現在 Alt+Tab。
///
/// 按 Win+D（顯示桌面）時，Windows 會把一般視窗藏起來或蓋住。為了讓使用者「回到桌面就看得到待辦」，
/// 當桌面成為前景時，暫時把待辦視窗提到最上層；一切回其他程式時，再放回最底層。
/// </summary>
public static class DesktopLayer
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_APPWINDOW = 0x00040000;
    private const int WM_WINDOWPOSCHANGING = 0x0046;
    private const int SW_SHOWNOACTIVATE = 4;
    private const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
    private const uint WINEVENT_OUTOFCONTEXT = 0x0000;
    private static readonly IntPtr HWND_BOTTOM = new(1);
    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private static readonly IntPtr HWND_NOTOPMOST = new(-2);
    private const uint SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002, SWP_NOZORDER = 0x0004, SWP_NOACTIVATE = 0x0010;

    [StructLayout(LayoutKind.Sequential)]
    private struct WINDOWPOS
    {
        public IntPtr hwnd, hwndInsertAfter;
        public int x, y, cx, cy;
        public uint flags;
    }

    private delegate void WinEventProc(IntPtr hook, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr hmod, WinEventProc proc,
        uint idProcess, uint idThread, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder name, int maxCount);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int cmd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    private static readonly List<IntPtr> Attached = new();
    private static WinEventProc? _proc; // 必須保留參考，否則會被回收
    private static bool _desktopInFront;

    public static void Attach(Window window)
    {
        var hwnd = new WindowInteropHelper(window).Handle;

        var ex = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
        ex = (ex | WS_EX_TOOLWINDOW) & ~WS_EX_APPWINDOW;
        SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(ex));

        SetWindowPos(hwnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);

        HwndSource.FromHwnd(hwnd)?.AddHook(Hook);
        Attached.Add(hwnd);
        window.Closed += (_, _) => Attached.Remove(hwnd);

        if (_proc is null)
        {
            _proc = OnForegroundChanged;
            if (SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, _proc, 0, 0,
                    WINEVENT_OUTOFCONTEXT) == IntPtr.Zero)
                Log.Error("無法監看前景視窗，Win+D 時待辦視窗可能會被藏起來");
            OnForegroundChanged(IntPtr.Zero, 0, GetForegroundWindow(), 0, 0, 0, 0);
        }
    }

    private static bool IsDesktop(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return false;
        var sb = new StringBuilder(64);
        GetClassName(hwnd, sb, sb.Capacity);
        var name = sb.ToString();
        return name is "Progman" or "WorkerW";
    }

    private static bool IsOurs(IntPtr hwnd)
    {
        GetWindowThreadProcessId(hwnd, out var pid);
        return pid == (uint)Environment.ProcessId;
    }

    private static void OnForegroundChanged(IntPtr hook, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
    {
        try
        {
            // 點自己的視窗（例如待辦視窗或提醒卡）時維持現狀，避免點一下就沉下去。
            if (hwnd == IntPtr.Zero || IsOurs(hwnd)) return;

            var desktop = IsDesktop(hwnd);
            if (desktop == _desktopInFront) return;
            _desktopInFront = desktop;

            foreach (var w in Attached)
            {
                if (desktop)
                {
                    if (IsIconic(w)) ShowWindow(w, SW_SHOWNOACTIVATE);
                    SetWindowPos(w, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
                }
                else
                {
                    SetWindowPos(w, HWND_NOTOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
                    SetWindowPos(w, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error("調整待辦視窗層級失敗", ex);
        }
    }

    private static IntPtr Hook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        // 桌面在前景時允許提到最上層；其他時候一律放在最底層。
        if (msg == WM_WINDOWPOSCHANGING && !_desktopInFront)
        {
            var pos = Marshal.PtrToStructure<WINDOWPOS>(lParam);
            if ((pos.flags & SWP_NOZORDER) == 0)
            {
                pos.hwndInsertAfter = HWND_BOTTOM;
                Marshal.StructureToPtr(pos, lParam, false);
            }
        }
        return IntPtr.Zero;
    }
}
