using System.IO;
using System.Text;

namespace DeskTodo.Services;

/// <summary>
/// 安全寫檔：先寫到暫存檔並確實寫入磁碟，再一次替換正式檔，舊檔留成 .bak。
/// 斷電或當機時，正式檔不是舊版就是新版，不會變成半個檔案。
/// 防毒軟體、OneDrive 暫時鎖住檔案時會重試幾次。
/// </summary>
public static class AtomicFile
{
    public static string BackupPath(string path) => path + ".bak";

    public static void WriteAllText(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        Retry(() =>
        {
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                var bytes = new UTF8Encoding(false).GetBytes(text);
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true);
            }
            if (File.Exists(path))
                File.Replace(tmp, path, BackupPath(path), ignoreMetadataErrors: true);
            else
                File.Move(tmp, path);
        });
    }

    /// <summary>讀檔；檔案被暫時鎖住時重試。檔案不存在傳回 null。</summary>
    public static string? ReadAllText(string path)
    {
        string? result = null;
        Retry(() => result = File.Exists(path) ? File.ReadAllText(path) : null);
        return result;
    }

    private static void Retry(Action action)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                action();
                return;
            }
            catch (Exception ex) when (attempt < 5 && ex is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(100 * attempt);
            }
        }
    }
}
