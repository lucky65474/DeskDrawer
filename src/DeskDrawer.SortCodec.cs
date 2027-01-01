using System;

/// <summary>
/// v146 架构解耦：排序配置串（"name:1" 等）的纯解析/规范化。
/// 放在最底层让 Settings 的 ini 读写不必引用 SortSpec（SortSpec 依赖 FileItem / Core）。
/// </summary>
static class SortCodec
{
    public static SortMode Parse(string s)
    {
        SortMode m = new SortMode();
        if (string.IsNullOrEmpty(s)) return m;
        int c = s.IndexOf(':');
        m.Kind = (c > 0 ? s.Substring(0, c) : s).Trim().ToLowerInvariant();
        if (c > 0) m.Desc = s.Substring(c + 1) == "0";
        if (m.Kind != "name" && m.Kind != "type" && m.Kind != "size" && m.Kind != "time" && m.Kind != "recent") m.Kind = "name";
        return m;
    }

    public static string Normalize(string s)
    {
        SortMode m = Parse(s);
        return m.Kind + (m.Desc ? ":0" : ":1");
    }
}
