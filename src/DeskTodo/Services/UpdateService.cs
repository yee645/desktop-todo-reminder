using Velopack;
using Velopack.Sources;

namespace DeskTodo.Services;

public enum UpdateCheckResult { UpToDate, Downloaded, Failed }

/// <summary>
/// 透過 GitHub Releases 自動更新：
/// - 程式一開啟就檢查，有新版就下載並立刻重新啟動成新版。
/// - 之後每 6 小時檢查一次，下載好後在系統匣提示，下次開啟時自動套用。
/// - 目前裝的是預覽版（版本號含 -preview）時，也會更新到新的預覽版。
/// </summary>
public sealed class UpdateService
{
    public const string RepoUrl = "https://github.com/yee645/desktop-todo-reminder";

    private readonly UpdateManager _manager = CreateManager();

    private static UpdateManager CreateManager()
    {
        var stable = new UpdateManager(new GithubSource(RepoUrl, null, false));
        try
        {
            if (stable.IsInstalled && stable.CurrentVersion?.IsPrerelease == true)
                return new UpdateManager(new GithubSource(RepoUrl, null, true));
        }
        catch (Exception ex)
        {
            Log.Error("判斷更新通道失敗，改用正式版通道", ex);
        }
        return stable;
    }
    private System.Threading.Timer? _timer;

    public bool IsInstalled => _manager.IsInstalled;

    public string CurrentVersion =>
        _manager.IsInstalled ? _manager.CurrentVersion?.ToString() ?? "?" : "開發版";

    /// <summary>已下載、等待重啟套用的版本。</summary>
    public UpdateInfo? Pending { get; private set; }

    /// <summary>新版本下載完成（在背景執行緒觸發）。</summary>
    public event Action<UpdateInfo>? UpdateReady;

    /// <summary>程式開啟時的檢查找到新版並下載完成（在背景執行緒觸發），應立刻套用並重新啟動。</summary>
    public event Action? StartupUpdateReady;

    public void Start()
    {
        if (!_manager.IsInstalled) return; // 用 dotnet run 執行時不檢查
        _ = Task.Run(async () =>
        {
            if (await CheckAsync() == UpdateCheckResult.Downloaded && Pending is not null)
                StartupUpdateReady?.Invoke();
        });
        _timer = new System.Threading.Timer(async _ => await CheckAsync(), null,
            TimeSpan.FromHours(6), TimeSpan.FromHours(6));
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
