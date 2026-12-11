using System.IO;
using System.Text.Json;
using System.Windows.Threading;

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
    /// <summary>提醒時間到時，除了 Windows 通知，也直接跳出提醒卡（開勿擾模式時也看得到）。</summary>
    public bool PopupOnFire { get; set; } = true;
    /// <summary>第一次執行時套用預設的開機自動啟動。</summary>
    public bool Initialized { get; set; }
    /// <summary>使用者自訂的顏色群組（依建立順序）。</summary>
    public List<DeskTodo.Models.TodoGroup> Groups { get; set; } = new();
}

public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private readonly string _path = Path.Combine(TodoStore.DataDir, "settings.json");
    private readonly DispatcherTimer _debounce = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private bool _dirty;

    public SettingsStore()
    {
        _debounce.Tick += (_, _) => Flush();
    }

    public AppSettings Value { get; private set; } = new();

    public event Action? Changed;

    public void Load()
    {
        if (TryRead(_path) is { } value) { Value = value; return; }
        if (TryRead(AtomicFile.BackupPath(_path)) is { } backup) { Value = backup; return; }

        Value = new();
        if (File.Exists(_path))
        {
            // 設定檔壞掉：不要當成第一次執行，否則會擅自把開機啟動打開。
            Value.Initialized = true;
            Value.StartWithWindows = AutoStart.IsEnabled();
            Log.Error("設定檔損毀，改用預設設定");
        }
    }

    private static AppSettings? TryRead(string path)
    {
        try
        {
            var text = AtomicFile.ReadAllText(path);
            return text is null ? null : JsonSerializer.Deserialize<AppSettings>(text, Json);
        }
        catch (Exception ex)
        {
            Log.Error($"讀取設定檔失敗：{path}", ex);
            return null;
        }
    }

    /// <summary>設定改變：馬上通知畫面，稍後再寫檔（拖拉滑桿時不會一直寫檔）。</summary>
    public void Save()
    {
        _dirty = true;
        _debounce.Stop();
        _debounce.Start();
        Changed?.Invoke();
    }

    /// <summary>立刻把尚未寫入的設定存檔（結束程式或更新前呼叫）。</summary>
    public void Flush()
    {
        _debounce.Stop();
        if (!_dirty) return;
        try
        {
            AtomicFile.WriteAllText(_path, JsonSerializer.Serialize(Value, Json));
            _dirty = false;
        }
        catch (Exception ex)
        {
            Log.Error("儲存設定失敗", ex);
        }
    }
}
