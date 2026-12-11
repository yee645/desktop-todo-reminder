namespace DeskTodo.Models;

/// <summary>使用者自訂的顏色群組。</summary>
public sealed class TodoGroup
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    /// <summary>#RRGGBB。</summary>
    public string Color { get; set; } = Palette[0];

    /// <summary>建立群組時可直接點選的顏色。</summary>
    public static readonly string[] Palette =
    {
        "#E74C3C", "#E67E22", "#F1C40F", "#2ECC71", "#1ABC9C",
        "#3498DB", "#9B59B6", "#E84393", "#95A5A6", "#8D6E63",
    };

    /// <summary>新群組預設用還沒被用過的顏色。</summary>
    public static string NextColor(IEnumerable<TodoGroup> existing)
    {
        var used = existing.Select(g => g.Color.ToUpperInvariant()).ToHashSet();
        return Palette.FirstOrDefault(c => !used.Contains(c)) ?? Palette[used.Count % Palette.Length];
    }

    public static bool IsValidColor(string? color) =>
        color is { Length: 7 } && color[0] == '#' &&
        color.Skip(1).All(Uri.IsHexDigit);
}
