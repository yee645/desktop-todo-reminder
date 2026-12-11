using DeskTodo.Models;
using Xunit;

namespace DeskTodo.Tests;

public sealed class TodoOrderTests
{
    private static readonly DateTime T10 = new(2026, 12, 11, 10, 0, 0);

    private static TodoItem Item(string title, DateTime? next, bool enabled = true) =>
        new() { Title = title, NextFireAt = next, Enabled = enabled };

    private static List<string> Titles(params TodoItem[] items) =>
        TodoOrder.Sort(items).Select(i => i.Title).ToList();

    [Fact]
    public void Time_first_then_title()
    {
        var result = Titles(
            Item("b", T10),
            Item("a", T10.AddHours(1)),
            Item("a", T10));
        Assert.Equal(new[] { "a", "b", "a" }, result);
    }

    [Fact]
    public void Same_minute_counts_as_same_time()
    {
        var result = Titles(Item("B", T10), Item("A", T10.AddSeconds(30)));
        Assert.Equal(new[] { "A", "B" }, result);
    }

    [Fact]
    public void Numbers_sort_by_value()
    {
        var result = Titles(Item("客戶10", T10), Item("客戶2", T10), Item("客戶1", T10), Item("2號", T10), Item("10號", T10));
        Assert.Equal(new[] { "2號", "10號", "客戶1", "客戶2", "客戶10" }, result);
    }

    [Fact]
    public void Disabled_and_unscheduled_go_last()
    {
        var result = Titles(Item("off", T10, enabled: false), Item("none", null), Item("on", T10.AddDays(1)));
        Assert.Equal(new[] { "on", "none", "off" }, result);
    }

    [Theory]
    [InlineData("a2", "a10", -1)]
    [InlineData("a10", "a2", 1)]
    [InlineData("A1", "a1", -1)]   // 看起來一樣時用原字串排序，結果穩定
    [InlineData("x99999999999999999999", "x100000000000000000000", -1)] // 超過 long 也不會溢位
    [InlineData("item２", "item10", -1)] // 全形數字
    [InlineData("abc", "abd", -1)]
    public void Natural_compare(string x, string y, int sign) =>
        Assert.Equal(sign, Math.Sign(NaturalComparer.Instance.Compare(x, y)));

    [Fact]
    public void Next_color_avoids_used_colors()
    {
        var groups = new[] { new TodoGroup { Color = TodoGroup.Palette[0] } };
        Assert.Equal(TodoGroup.Palette[1], TodoGroup.NextColor(groups));
        Assert.True(TodoGroup.IsValidColor("#A1b2C3"));
        Assert.False(TodoGroup.IsValidColor("red"));
    }
}
