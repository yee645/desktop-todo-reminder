using Velopack;
using Velopack.Sources;

namespace DeskTodo.Services;

public enum UpdateCheckResult { UpToDate, Downloaded, Failed }

/// <summary>
/// 透過 GitHub Releases 自動更新：啟動時與每 6 小時檢查一次，背景下載，下次啟動時自動套用。
/// </summary>
public sealed class UpdateService
{
    public const string RepoUrl = "https://github.com/yee645/desktop-todo-reminder";

    private readonly UpdateManager _manager = new(new GithubSource(RepoUrl, null, false));
    private System.Threading.Timer? _timer;

    public bool IsInstalled => _manager.IsInstalled;

    public string CurrentVersion =>
        _manager.IsInstalled ? _manager.CurrentVersion?.ToString() ?? "?" : "開發版";

    /// <summary>已下載、等待重啟套用的版本。</summary>
    public UpdateInfo? Pending { get; private set; }

    /// <summary>新版本下載完成（在背景執行緒觸發）。</summary>
    public event Action<UpdateInfo>? UpdateReady;

    public void Start()
    {
        if (!_manager.IsInstalled) return; // 用 dotnet run 執行時不檢查
        _timer = new System.Threading.Timer(async _ => await CheckAsync(), null,
            TimeSpan.FromSeconds(10), TimeSpan.FromHours(6));
    }

    public async Task<UpdateCheckResult> CheckAsync()
    {
        try
        {
            var info = await _manager.CheckForUpdatesAsync();
            if (info is null) return Pending is null ? UpdateCheckResult.UpToDate : UpdateCheckResult.Downloaded;
            await _manager.DownloadUpdatesAsync(info);
            Pending = info;
            UpdateReady?.Invoke(info);
            return UpdateCheckResult.Downloaded;
        }
        catch (Exception ex)
        {
            Log.Error("檢查更新失敗", ex);
            return UpdateCheckResult.Failed;
        }
    }

    /// <summary>套用更新、程式即將重新啟動前要做的收尾（存檔、收掉系統匣圖示）。</summary>
    public Action? BeforeRestart { get; set; }

    /// <summary>套用已下載的更新並重新啟動。</summary>
    public void ApplyNow()
    {
        if (Pending is null) return;
        try
        {
            BeforeRestart?.Invoke();
            _manager.ApplyUpdatesAndRestart(Pending.TargetFullRelease);
        }
        catch (Exception ex)
        {
            Log.Error("套用更新失敗", ex);
        }
    }
}
