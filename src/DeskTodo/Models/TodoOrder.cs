using System.Globalization;

namespace DeskTodo.Models;

/// <summary>待辦清單的排序：先依提醒時間，同一時間再依標題（數字照大小排）。</summary>
public static class TodoOrder
{
    public static IEnumerable<TodoItem> Sort(IEnumerable<TodoItem> items) => items
        .OrderBy(i => i.Enabled ? 0 : 1)
        .ThenBy(i => i.NextFireAt is { } t ? TruncateToMinute(t) : DateTime.MaxValue)
        .ThenBy(i => i.Title, NaturalComparer.Instance)
        .ThenBy(i => i.Id);

    // 畫面只顯示到「分」，秒數不同不該影響排序
    private static DateTime TruncateToMinute(DateTime t) =>
        new(t.Year, t.Month, t.Day, t.Hour, t.Minute, 0, t.Kind);
}

/// <summary>自然排序：「客戶2」排在「客戶10」前面；文字部分不分大小寫，全形數字也當數字。</summary>
public sealed class NaturalComparer : IComparer<string?>
{
    public static readonly NaturalComparer Instance = new();

    private static readonly CompareInfo Culture = CultureInfo.CurrentCulture.CompareInfo;

    public int Compare(string? x, string? y)
    {
        if (ReferenceEquals(x, y)) return 0;
        if (x is null) return -1;
        if (y is null) return 1;

        int i = 0, j = 0;
        while (i < x.Length && j < y.Length)
        {
            if (IsDigit(x[i]) && IsDigit(y[j]))
            {
                var a = ReadNumber(x, ref i);
                var b = ReadNumber(y, ref j);
                var c = CompareNumbers(a, b);
                if (c != 0) return c;
            }
            else
            {
                var a = ReadText(x, ref i);
                var b = ReadText(y, ref j);
                var c = Culture.Compare(a, b, CompareOptions.IgnoreCase | CompareOptions.IgnoreWidth);
                if (c != 0) return c;
            }
        }
        if (i < x.Length) return 1;
        if (j < y.Length) return -1;
        // 看起來一樣（例如 "01" 和 "1"），再用原字串決定順序，讓結果穩定
        return string.CompareOrdinal(x, y);
    }

    private static bool IsDigit(char c) => c is >= '0' and <= '9' or >= '０' and <= '９';

    private static string ReadNumber(string s, ref int i)
    {
        var start = i;
        while (i < s.Length && IsDigit(s[i])) i++;
        var digits = new string(s[start..i].Select(c => c >= '０' ? (char)(c - '０' + '0') : c).ToArray());
        var trimmed = digits.TrimStart('0');
        return trimmed.Length == 0 ? "0" : trimmed;
    }

    private static string ReadText(string s, ref int i)
    {
        var start = i;
        while (i < s.Length && !IsDigit(s[i])) i++;
        return s[start..i];
    }

    // 已去掉前導 0：位數多的比較大，位數一樣就逐字比（不會溢位）
    private static int CompareNumbers(string a, string b) =>
        a.Length != b.Length ? a.Length.CompareTo(b.Length) : string.CompareOrdinal(a, b);
}
