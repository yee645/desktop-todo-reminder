using System.Diagnostics;
using Velopack;
using Velopack.Sources;

namespace DeskTodo.Services;

/// <summary>
/// 透過 GitHub Releases 自動更新：啟動時與每 6 小時檢查一次，背景下載，下次啟動時套用。
/// </summary>
public sealed class UpdateService
{
    public const string RepoUrl = "https://github.com/yee645/desktop-todo-reminder";

    private readonly UpdateManager _manager = new(new GithubSource(RepoUrl, null, false));
    private System.Threading.Timer? _timer;

    public string CurrentVersion =>
        _manager.IsInstalled ? _manager.CurrentVersion?.ToString() ?? "?" : "開發版";

    /// <summary>已下載、等待重啟套用的版本。</summary>
    public UpdateInfo? Pending { get; private set; }

    public event Action<UpdateInfo>? UpdateReady;

    public void Start()
    {
        if (!_manager.IsInstalled) return; // 用 dotnet run 執行時不檢查
        _timer = new System.Threading.Timer(async _ => await CheckAsync(), null,
            TimeSpan.FromSeconds(10), TimeSpan.FromHours(6));
    }

    public async Task CheckAsync()
    {
        try
        {
            var info = await _manager.CheckForUpdatesAsync();
            if (info is null) return;
            await _manager.DownloadUpdatesAsync(info);
            Pending = info;
            UpdateReady?.Invoke(info);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Update check failed: {ex}");
        }
    }

    /// <summary>使用者按「立即更新」時呼叫：套用更新並重新啟動。</summary>
    public void ApplyNow()
    {
        if (Pending is not null) _manager.ApplyUpdatesAndRestart(Pending);
    }
}
