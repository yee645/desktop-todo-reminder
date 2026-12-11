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

    // 開啟時的自動檢查可能正在下載（約 80 MB），這時手動按「檢查更新」要等它做完，
    // 不能同時再跑一次（Velopack 會因為更新鎖而丟出例外，看起來就像「檢查失敗」）。
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>最近一次檢查失敗的原因（給使用者看的簡短說明）。</summary>
    public string? LastError { get; private set; }

    public async Task<UpdateCheckResult> CheckAsync()
    {
        await _gate.WaitAsync();
        try
        {
            if (Pending is not null) return UpdateCheckResult.Downloaded;
            var info = await _manager.CheckForUpdatesAsync();
            LastError = null;
            if (info is null) return UpdateCheckResult.UpToDate;
            await _manager.DownloadUpdatesAsync(info);
            Pending = info;
            UpdateReady?.Invoke(info);
            return UpdateCheckResult.Downloaded;
        }
        catch (Exception ex)
        {
            Log.Error("檢查更新失敗", ex);
            LastError = Describe(ex);
            return UpdateCheckResult.Failed;
        }
        finally
        {
            _gate.Release();
        }
    }

    private static string Describe(Exception ex)
    {
        var text = ex.ToString();
        if (text.Contains("rate limit", StringComparison.OrdinalIgnoreCase) || text.Contains("403") || text.Contains("429"))
            return "GitHub 暫時限制了查詢次數（同一個網路一小時最多 60 次），請過一小時再試。";
        if (ex is System.Net.Http.HttpRequestException || ex.InnerException is System.Net.Http.HttpRequestException ||
            ex is TaskCanceledException || text.Contains("SocketException"))
            return "連不上 GitHub，請確認網路連線（公司網路可能擋住 github.com）。";
        return $"{ex.GetType().Name}: {ex.Message}";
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
