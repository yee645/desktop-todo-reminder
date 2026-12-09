using System.IO;
using System.Text.Json;

namespace DeskTodo.Services;

public sealed class AppSettings
{
    public bool StartWithWindows { get; set; } = true;
    /// <summary>背景不透明度 0.2–1。</summary>
    public double PanelOpacity { get; set; } = 0.7;
    public double? Left { get; set; }
    public double? Top { get; set; }
    public double? Width { get; set; }
    public double? Height { get; set; }
    public bool PanelVisible { get; set; } = true;
    /// <summary>第一次執行時套用預設的開機自動啟動。</summary>
    public bool Initialized { get; set; }
}

public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private readonly string _path = Path.Combine(TodoStore.DataDir, "settings.json");

    public AppSettings Value { get; private set; } = new();

    public event Action? Changed;

    public void Load()
    {
        try
        {
            if (File.Exists(_path))
                Value = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_path), Json) ?? new();
        }
        catch (Exception)
        {
            Value = new();
        }
    }

    public void Save()
    {
        Directory.CreateDirectory(TodoStore.DataDir);
        File.WriteAllText(_path, JsonSerializer.Serialize(Value, Json));
        Changed?.Invoke();
    }
}
