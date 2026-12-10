using Microsoft.Win32;

namespace DeskTodo.Services;

/// <summary>用目前使用者的「執行」登錄機碼做開機自動啟動（不需要系統管理員權限）。</summary>
public static class AutoStart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "DeskTodo";

    public static void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true)
                        ?? Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled && Environment.ProcessPath is { } exe)
            key.SetValue(Name, $"\"{exe}\"");
        else
            key.DeleteValue(Name, throwOnMissingValue: false);
    }

    public static bool IsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(Name) is not null;
        }
        catch
        {
            return false;
        }
    }

    public static void Remove() => Set(false);
}
