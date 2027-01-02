using System;
using System.IO;
using System.Text;

/// <summary>v148: 低层路径 / 命名 / 项分类工具，供窗口与领域服务复用，避免反向引用 DrawerWindow。</summary>
static class PathUtil
{
    public static string DesktopPath
    {
        get
        {
            // QA/dev only: isolate the desktop directory for automated tests
            string qa = Environment.GetEnvironmentVariable("DESKDRAWER_QA_DESKTOP");
            if (!string.IsNullOrEmpty(qa)) return qa;
            return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        }
    }

    public static bool IsAppItem(FileItem it)
    {
        if (it == null) return false;
        if (it.Virtual != null) return true;
        if (it.IsDir) return false;
        string ext = System.IO.Path.GetExtension(it.Path);
        return ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".url", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".exe", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".bat", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".cmd", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>v1.2.2: 基于路径的应用项判定（.lnk/.url/.exe/.bat/.cmd），供桌面新增监听过滤。</summary>
    internal static bool IsAppItemPath(string path)
    {
        if (string.IsNullOrEmpty(path)) return false;
        string ext = System.IO.Path.GetExtension(path);
        return ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".url", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".exe", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".bat", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".cmd", StringComparison.OrdinalIgnoreCase);
    }

    public static string ItemScope(FileItem it)
    {
        if (it == null) return null;
        if (it.Virtual != null) return CanvasStore.ScopeApp;   // v216: 虚拟项（此电脑/回收站/控制面板）归「应用」画布
        return IsAppItem(it) ? CanvasStore.ScopeApp : CanvasStore.ScopeFile;
    }

    public static string UniquePath(string dir, string name)
    {
        return Core.UniquePath(dir, name);
    }

    /// <summary>汉字转拼音首字母（GB2312 一级汉字码段法），非汉字原样大写保留。</summary>
    public static string PyInitialsOf(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        Encoding gb = null;
        try { gb = Encoding.GetEncoding(936); }
        catch { gb = null; }
        if (gb == null) return s.ToUpperInvariant();
        int[] start = { 0xB0A1, 0xB0C5, 0xB2C1, 0xB4EE, 0xB6EA, 0xB7A2, 0xB8C1, 0xB9FE, 0xBBF7, 0xBFA6,
                        0xC0AC, 0xC2E8, 0xC4C3, 0xC5B6, 0xC5BE, 0xC6DA, 0xC8BB, 0xC8F6, 0xCBFA, 0xCDDA,
                        0xCEF4, 0xD1B9, 0xD4D1, 0xD7FA };
        const string letters = "ABCDEFGHJKLMNOPQRSTWXYZ";
        StringBuilder sb = new StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c < 128) { sb.Append(char.ToUpperInvariant(c)); continue; }
            byte[] bs = gb.GetBytes(new char[] { c });
            if (bs.Length != 2) { sb.Append(c); continue; }
            int code = (bs[0] << 8) + bs[1];
            int idx = -1;
            for (int k = 0; k < start.Length - 1; k++)
                if (code >= start[k] && code < start[k + 1]) { idx = k; break; }
            sb.Append(idx >= 0 && idx < letters.Length ? letters[idx] : (char)0);
        }
        return sb.ToString().Replace("\0", "");
    }
}
