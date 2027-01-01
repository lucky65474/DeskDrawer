// v156: 视图/排序控制器（L4，只经 ISortViewHost 访问装配壳）。
// 负责排序与视图的读写、菜单构建、底栏视图标签/图标同步，以及卡片行/列表的大小与时间文案。
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;

sealed class SortViewController
{
    readonly ISortViewHost _h;

    internal SortViewController(ISortViewHost h)
    {
        _h = h;
    }

    internal int EffectiveViewMode()
    {
        Settings s = _h.Settings;
        if (s == null) return 0;
        return _h.Tab == 2 ? s.ViewForShelf(_h.ShelfDir) : s.ViewForTab(_h.Tab);
    }

    internal SortMode CurrentSort()
    {
        Settings s = _h.Settings;
        string v = _h.Tab == 0 ? s.Sort0 : (_h.Tab == 1 ? s.Sort1 : s.Sort2);
        return SortSpec.Parse(v);
    }

    internal void SetSort(string kind, bool desc)
    {
        string v = SortSpec.Normalize(kind + ":" + (desc ? "0" : "1"));
        Settings s = _h.Settings;
        if (_h.Tab == 0) s.Sort0 = v;
        else if (_h.Tab == 1) s.Sort1 = v;
        else s.Sort2 = v;
        s.Save();
        Log.Write("sort tab=" + _h.Tab + " " + v);
        _h.GraceAfterMenu();
        _h.ScrollTop();
        _h.PulseSortButton();
        _h.RefreshAfterSort();
    }

    internal void OpenSortMenu()
    {
        _h.SetFlyCheckBottom(true);
        OpenSortMenuAt(_h.MouseToScreen());
    }

    internal void SetView(int mode)
    {
        int m = Math.Max(0, Math.Min(3, mode));
        _h.SetViewMode(m);
        Settings s = _h.Settings;
        if (s != null)
        {
            if (_h.Tab == 2) s.SetViewForShelf(_h.ShelfDir, m);
            else s.SetViewForTab(_h.Tab, m);
            s.Save();
        }
        ApplyViewMode(true);
        _h.Grace(4000);
        Log.Write("view mode=" + m + " tab=" + _h.Tab);
    }

    internal void OpenViewMenuAt(Point sc)
    {
        ContextMenu cm = Ui.NewMenu();
        string[] names = { "网格（4 列大图标）", "单行（一屏十来个）", "双行（名称 + 大小时间）", "紧凑（一行 5 个）" };
        string[] codes = { "\uE80A", "\uE71D", "\uE8FD", "\uF0E2" };
        int curView = _h.ViewMode;
        for (int i = 0; i < names.Length; i++)
        {
            int kk = i;
            _h.AddMenuIconCheck(cm, names[i], codes[i], i == curView, delegate { SetView(kk); });
        }
        _h.OpenFlyout(cm, sc);
    }

    internal string ViewBtnLabel()
    {
        return ViewLabel();
    }

    internal void OpenViewBarMenu(Point sc)
    {
        ContextMenu cm = Ui.NewMenu();
        string[] names = { "网格（4 列大图标）", "单行（一屏十来个）", "双行（名称 + 大小时间）", "紧凑（一行 5 个）" };
        string[] codes = { "\uE80A", "\uE71D", "\uE8FD", "\uF0E2" };
        int curView = _h.ViewMode;
        for (int i = 0; i < names.Length; i++)
        {
            int kk = i;
            _h.AddMenuIconCheck(cm, names[i], codes[i], i == curView, delegate { SetView(kk); });
        }
        cm.Items.Add(new Separator());
        SortMode cur = CurrentSort();
        string[] kinds = { "name", "type", "size", "time", "recent" };
        foreach (string k in kinds)
        {
            string kk = k;
            _h.AddMenuCheck(cm, "排序：" + SortSpec.KindLabel(k), cur.Kind == k,
                delegate { SetSort(kk, cur.Desc); });
        }
        _h.AddMenuCheck(cm, "升序 \u2191", !cur.Desc, delegate { SetSort(cur.Kind, false); });
        _h.AddMenuCheck(cm, "降序 \u2193", cur.Desc, delegate { SetSort(cur.Kind, true); });
        _h.OpenFlyout(cm, sc);
    }

    internal void ApplyViewMode(bool rebuild)
    {
        _h.ApplyWrapView(_h.ViewMode);
        _h.SetViewButtonText(ViewBtnLabel());
        _h.SetViewIcon(ViewGlyphCode());
        if (rebuild)
        {
            _h.ClearLastSignature();   // v70: 布局方式变了，签名相同也要重建卡片
            _h.RefreshAfterView();
        }
    }

    internal string ViewLabel()
    {
        switch (_h.ViewMode)
        {
            case 1: return "单行";
            case 2: return "双行";
            case 3: return "紧凑";
            default: return "网格";
        }
    }

    // v80: 视图图标改用 MDL2 字形（网格 / 单行 / 双行 / 紧凑）
    internal string ViewGlyphCode() { return ViewGlyphCodeOf(_h.ViewMode); }

    internal static string ViewGlyphCodeOf(int mode)
    {
        switch (mode)
        {
            case 1: return "\uE71D";
            case 2: return "\uE8FD";
            case 3: return "\uF0E2";
            default: return "\uE80A";
        }
    }

    internal static string FmtBytes(long n)
    {
        return Core.FormatSize(n);
    }

    internal static bool IsShortcutItem(FileItem it)
    {
        try
        {
            if (it == null || it.IsDir || string.IsNullOrEmpty(it.Path)) return false;
            string ext = Path.GetExtension(it.Path);
            return ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase) || ext.Equals(".url", StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    internal static string ItemSizeText(FileItem it)
    {
        if (it == null || it.Virtual != null) return "";
        if (IsShortcutItem(it)) return "快捷方式";   // v126 draft: 快捷方式不显示目标体积
        try
        {
            if (it.IsDir)
            {
                int n = Meta.DirCount(it.Path, it.Modified);
                return n + " 项";
            }
            long len = it.MetaLoaded ? it.SizeBytes : -1;
            if (len < 0)
            {
                FileInfo fi = new FileInfo(it.Path);
                if (!fi.Exists) return "";
                len = fi.Length;
            }
            return FmtBytes(len);
        }
        catch { return ""; }
    }

    internal static string ItemWhenText(FileItem it)
    {
        if (it == null || it.Virtual != null) return "";
        if (IsShortcutItem(it)) return "—";   // v126 draft: 快捷方式不显示目标修改时间
        try
        {
            DateTime t = it.Modified;
            if (t == DateTime.MinValue)
                t = it.IsDir ? Directory.GetLastWriteTime(it.Path) : File.GetLastWriteTime(it.Path);
            if (t.Year == DateTime.Now.Year && t.Date == DateTime.Today) return "今天 " + t.ToString("HH:mm");
            if (t.Year == DateTime.Now.Year && t.Date == DateTime.Today.AddDays(-1)) return "昨天 " + t.ToString("HH:mm");
            if (t.Year == DateTime.Now.Year) return t.ToString("MM-dd HH:mm");
            return t.ToString("yyyy-MM-dd");
        }
        catch { return ""; }
    }

    internal void OpenSortMenuAt(Point sc)
    {
        ContextMenu cm = Ui.NewMenu();
        SortMode cur = CurrentSort();
        string[] kinds = { "name", "type", "size", "time", "recent" };
        foreach (string k in kinds)
        {
            string kk = k;
            _h.AddMenuCheck(cm, SortSpec.KindLabel(k), cur.Kind == k,
                delegate { SetSort(kk, cur.Desc); });
        }
        cm.Items.Add(new Separator());
        _h.AddMenuCheck(cm, "升序 ↑", !cur.Desc, delegate { SetSort(cur.Kind, false); });
        _h.AddMenuCheck(cm, "降序 ↓", cur.Desc, delegate { SetSort(cur.Kind, true); });
        _h.OpenFlyout(cm, sc);
    }
}
