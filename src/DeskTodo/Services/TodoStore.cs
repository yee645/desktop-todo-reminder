using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using DeskTodo.Models;

namespace DeskTodo.Services;

/// <summary>待辦資料存在 %AppData%\DeskTodo\data.json（和安裝目錄分開，解除安裝或更新都不會動到）。</summary>
public sealed class TodoStore
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public static string DataDir { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DeskTodo");

    public TodoStore(string? filePath = null)
    {
        FilePath = filePath ?? Path.Combine(DataDir, "data.json");
    }

    public string FilePath { get; }

    public List<TodoItem> Items { get; private set; } = new();

    /// <summary>資料檔讀不到（例如被其他程式鎖住）。為了不覆蓋原本的資料，這次執行期間不存檔。</summary>
    public bool LoadFailed { get; private set; }

    /// <summary>資料檔損毀，已從備份 .bak 還原。</summary>
    public bool RestoredFromBackup { get; private set; }

    /// <summary>資料檔損毀且沒有可用的備份，已把壞掉的檔案另存一份。</summary>
    public string? BrokenCopyPath { get; private set; }

    public event Action? Changed;

    public void Load()
    {
        LoadFailed = false;
        RestoredFromBackup = false;
        BrokenCopyPath = null;

        string? text;
        try
        {
            text = AtomicFile.ReadAllText(FilePath);
        }
        catch (Exception ex)
        {
            Log.Error("讀取待辦資料失敗，本次執行不存檔以免覆蓋資料", ex);
            Items = new();
            LoadFailed = true;
            return;
        }

        if (text is null)
        {
            // 正式檔不存在：如果有備份（例如替換到一半被中斷）就用備份。
            Items = TryReadBackup() ?? new();
            return;
        }

        try
        {
            Items = Parse(text);
            return;
        }
        catch (JsonException ex)
        {
            Log.Error("待辦資料檔損毀", ex);
        }

        var backup = TryReadBackup();
        if (backup is not null)
        {
            Items = backup;
            RestoredFromBackup = true;
            Log.Info("已從備份還原待辦資料");
        }
        else
        {
            Items = new();
        }

        try
        {
            var broken = FilePath + ".broken-" + DateTime.Now.ToString("yyyyMMddHHmmss");
            File.Copy(FilePath, broken, true);
            if (!RestoredFromBackup) BrokenCopyPath = broken;
        }
        catch (Exception ex)
        {
            Log.Error("無法另存損毀的資料檔", ex);
            if (!RestoredFromBackup) LoadFailed = true; // 連備份都做不到時，寧可不存檔
        }
    }

    private static List<TodoItem> Parse(string text) =>
        JsonSerializer.Deserialize<List<TodoItem>>(text, Json) ?? new();

    private List<TodoItem>? TryReadBackup()
    {
        try
        {
            var text = AtomicFile.ReadAllText(AtomicFile.BackupPath(FilePath));
            return text is null ? null : Parse(text);
        }
        catch (Exception ex)
        {
            Log.Error("備份檔也無法使用", ex);
            return null;
        }
    }

    /// <summary>存檔。不會丟出例外：失敗時記錄下來，資料仍留在記憶體，下次存檔再試。</summary>
    public bool Save()
    {
        var ok = false;
        if (LoadFailed)
        {
            Log.Error("資料檔先前讀取失敗，略過存檔以免覆蓋原本資料");
        }
        else
        {
            try
            {
                AtomicFile.WriteAllText(FilePath, JsonSerializer.Serialize(Items, Json));
                ok = true;
            }
            catch (Exception ex)
            {
                Log.Error("儲存待辦資料失敗", ex);
            }
        }
        Changed?.Invoke();
        return ok;
    }

    public TodoItem? Find(Guid id) => Items.FirstOrDefault(i => i.Id == id);
}
