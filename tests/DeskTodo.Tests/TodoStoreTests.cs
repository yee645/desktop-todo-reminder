using DeskTodo.Models;
using DeskTodo.Services;
using Xunit;

namespace DeskTodo.Tests;

public sealed class TodoStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "DeskTodoTests-" + Guid.NewGuid().ToString("N"));
    private string DataFile => Path.Combine(_dir, "data.json");

    public TodoStoreTests()
    {
        Directory.CreateDirectory(_dir);
        Log.Dir = Path.Combine(_dir, "logs");
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch { }
    }

    private TodoStore SaveTwo()
    {
        var store = new TodoStore(DataFile);
        store.Load();
        store.Items.Add(new TodoItem { Title = "A" });
        store.Save();
        store.Items.Add(new TodoItem { Title = "B" });
        store.Save(); // 第二次存檔時，第一次的內容變成 .bak
        return store;
    }

    [Fact]
    public void Save_and_load_round_trip_and_keep_backup()
    {
        SaveTwo();
        Assert.True(File.Exists(DataFile + ".bak"));

        var again = new TodoStore(DataFile);
        again.Load();
        Assert.Equal(new[] { "A", "B" }, again.Items.Select(i => i.Title));
        Assert.False(again.LoadFailed);
    }

    [Fact]
    public void Corrupt_file_is_restored_from_backup_and_kept_aside()
    {
        SaveTwo();
        File.WriteAllText(DataFile, "{ not json");

        var store = new TodoStore(DataFile);
        store.Load();
        Assert.True(store.RestoredFromBackup);
        Assert.Equal(new[] { "A" }, store.Items.Select(i => i.Title));
        Assert.Single(Directory.GetFiles(_dir, "data.json.broken-*"));
    }

    [Fact]
    public void Corrupt_file_without_backup_starts_empty_but_keeps_a_copy()
    {
        File.WriteAllText(DataFile, "garbage");
        var store = new TodoStore(DataFile);
        store.Load();
        Assert.Empty(store.Items);
        Assert.NotNull(store.BrokenCopyPath);
        Assert.Equal("garbage", File.ReadAllText(store.BrokenCopyPath!));
    }

    [Fact]
    public void Locked_file_does_not_get_overwritten()
    {
        SaveTwo();
        var before = File.ReadAllText(DataFile);
        using (new FileStream(DataFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            var store = new TodoStore(DataFile);
            store.Load();
            Assert.True(store.LoadFailed);
            store.Save();
        }
        Assert.Equal(before, File.ReadAllText(DataFile));
    }
}
