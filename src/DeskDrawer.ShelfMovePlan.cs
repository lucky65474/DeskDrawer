using System;
using System.Collections.Generic;
using System.IO;

/// <summary>1.2.0 (L1): 收纳盒迁移前的条目清点与默认勾选规则，纯文件层可自检。</summary>
internal sealed class ShelfMoveEntry
{
    public string Name;
    public bool IsDirectory;
    public int ChildCount;
    public bool IsDefaultChecked;
}

internal static class ShelfMovePlan
{
    public static bool IsFixedShelfPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        string leaf = "";
        try { leaf = Path.GetFileName(path.Trim().TrimEnd('\\', '/')); } catch { return false; }
        return string.Equals(leaf, ShelfNaming.FixedName, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsBroadLocation(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        try
        {
            string full = Path.GetFullPath(path.Trim());
            string trimmed = full.Length > 3 ? full.TrimEnd('\\', '/') : full;
            string root = Path.GetPathRoot(full);
            if (!string.IsNullOrEmpty(root) && string.Equals(trimmed.TrimEnd('\\'), root.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return true;
            string user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string desk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string pub = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
            if (Same(trimmed, user) || Same(trimmed, desk) || Same(trimmed, pub)) return true;
            string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            if (!string.IsNullOrEmpty(win) && trimmed.StartsWith(win.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
        catch { return false; }
    }

    public static List<ShelfMoveEntry> Scan(string oldShelf, string newShelf, out bool broad)
    {
        broad = IsBroadLocation(oldShelf);
        List<ShelfMoveEntry> list = new List<ShelfMoveEntry>();
        string oldFull = null, newFull = null;
        try { oldFull = Path.GetFullPath(oldShelf ?? "").TrimEnd('\\', '/'); } catch { return list; }
        try { newFull = Path.GetFullPath(newShelf ?? "").TrimEnd('\\', '/'); } catch { newFull = null; }
        if (!Directory.Exists(oldFull)) return list;
        FileSystemInfo[] entries;
        try { entries = new DirectoryInfo(oldFull).GetFileSystemInfos(); }
        catch { return list; }
        Array.Sort(entries, delegate(FileSystemInfo a, FileSystemInfo b) { return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase); });
        for (int i = 0; i < entries.Length; i++)
        {
            FileSystemInfo e = entries[i];
            try
            {
                FileAttributes at = e.Attributes;
                if ((at & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint)) != 0) continue;
            }
            catch { continue; }
            // 新收纳盒若位于旧位置内部（如 D:\ → D:\DeskDrawer收纳盒），不能把目标自身/其祖先搬走。
            if (!string.IsNullOrEmpty(newFull) && (IsSameOrAncestor(e.FullName, newFull) || IsSameOrAncestor(newFull, e.FullName))) continue;
            ShelfMoveEntry it = new ShelfMoveEntry();
            it.Name = e.Name;
            DirectoryInfo di = e as DirectoryInfo;
            it.IsDirectory = di != null;
            if (di != null)
            {
                try { it.ChildCount = di.GetFileSystemInfos().Length; } catch { it.ChildCount = 0; }
            }
            it.IsDefaultChecked = !broad;
            list.Add(it);
        }
        return list;
    }

    public static string Summary(ShelfMoveEntry it)
    {
        if (it == null) return "";
        return it.IsDirectory ? ("文件夹 · " + it.ChildCount + " 项") : "文件";
    }

    static bool Same(string a, string b)
    {
        if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
        return string.Equals(a.TrimEnd('\\', '/'), b.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
    }

    static bool IsSameOrAncestor(string a, string b)
    {
        if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
        string aa = a.TrimEnd('\\', '/') + "\\";
        string bb = b.TrimEnd('\\', '/') + "\\";
        return bb.StartsWith(aa, StringComparison.OrdinalIgnoreCase);
    }
}
