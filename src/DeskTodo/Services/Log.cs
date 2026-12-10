using System.IO;

namespace DeskTodo.Services;

/// <summary>
/// 簡單的記錄檔：%AppData%\DeskTodo\logs\desktodo.log，超過 1 MB 就換一份（保留上一份 .old）。
/// 寫入失敗不會影響程式。
/// </summary>
public static class Log
{
    private const long MaxBytes = 1024 * 1024;
    private static readonly object Gate = new();

    public static string Dir { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DeskTodo", "logs");

    public static string FilePath => Path.Combine(Dir, "desktodo.log");

    public static void Info(string message) => Write("INFO ", message);

    public static void Error(string message, Exception? ex = null) =>
        Write("ERROR", ex is null ? message : $"{message}\n{ex}");

    private static void Write(string level, string message)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Dir);
                var path = FilePath;
                if (File.Exists(path) && new FileInfo(path).Length > MaxBytes)
                    File.Move(path, path + ".old", true);
                File.AppendAllText(path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {level} {message}{Environment.NewLine}");
            }
        }
        catch
        {
            // 記錄檔寫不進去也不能讓程式掛掉。
        }
    }
}
