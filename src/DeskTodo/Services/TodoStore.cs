using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using DeskTodo.Models;

namespace DeskTodo.Services;

/// <summary>待辦資料存在 %LocalAppData%\DeskTodo\data.json。</summary>
public sealed class TodoStore
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public string FilePath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DeskTodo", "data.json");

    public List<TodoItem> Items { get; private set; } = new();

    public event Action? Changed;

    public void Load()
    {
        try
        {
            if (File.Exists(FilePath))
                Items = JsonSerializer.Deserialize<List<TodoItem>>(File.ReadAllText(FilePath), Json) ?? new();
        }
        catch (Exception)
        {
            // 檔案壞掉時先備份，避免覆蓋掉使用者資料。
            File.Copy(FilePath, FilePath + ".broken-" + DateTime.Now.ToString("yyyyMMddHHmmss"), true);
            Items = new();
        }
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(Items, Json));
        File.Move(tmp, FilePath, true);
        Changed?.Invoke();
    }

    public TodoItem? Find(Guid id) => Items.FirstOrDefault(i => i.Id == id);
}
