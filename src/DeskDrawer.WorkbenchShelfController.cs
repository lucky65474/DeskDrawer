using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;

/// <summary>v179-wbshelfctl: 工作台收纳盒侧栏（chip 工厂、新建收纳盒、侧栏+盒画布重建）与布局/排序菜单；L4，壳字段经 IWorkbenchShelfHost 读写。</summary>
sealed class WorkbenchShelfController
{
    readonly IWorkbenchShelfHost _h;

    internal WorkbenchShelfController(IWorkbenchShelfHost h) { _h = h; }

    internal Border MakeWbShelfChip(string label, string dir)
    {
        bool on = string.Equals((_h.WbShelfDir ?? "").TrimEnd('\\'), dir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
        Border b = new Border();
        b.CornerRadius = new CornerRadius(Ui.RRow);
        b.Padding = new Thickness(7, 5, 7, 5);
        b.Margin = new Thickness(0, 0, 0, 2);
        b.Background = on ? UiTheme.AccentTint : Brushes.Transparent;
        b.BorderBrush = Brushes.Transparent;      // v136: 落点高亮只换画刷，厚度恒定防抖动
        b.BorderThickness = new Thickness(1.5);
        b.Cursor = Cursors.Hand;
        b.Tag = "wbBtn";
        b.Uid = "wbdir:" + dir;
        b.ToolTip = dir;
        ClickRipple.Attach(b);   // v132: 收纳盒 chip 共享水波
        Grid g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        TextBlock t = Ui.Txt(label, Ui.FsLabel, on ? UiTheme.AccentText : UiTheme.Text1, on ? FontWeights.SemiBold : FontWeights.Normal);
        t.VerticalAlignment = VerticalAlignment.Center;
        t.TextTrimming = TextTrimming.CharacterEllipsis;
        Grid.SetColumn(t, 0);
        g.Children.Add(t);
        int n = 0;
        try { n = Directory.GetFileSystemEntries(dir).Length; } catch (Exception __ex) { Log.Swallow(__ex); }
        TextBlock c = Ui.Txt(n.ToString(), Ui.FsCaption, UiTheme.Text3, FontWeights.Normal);
        c.VerticalAlignment = VerticalAlignment.Center;
        c.Margin = new Thickness(4, 0, 0, 0);
        Grid.SetColumn(c, 1);
        g.Children.Add(c);
        b.Child = g;
        b.MouseEnter += delegate { if (!on) b.Background = UiTheme.HoverBg; };
        b.MouseLeave += delegate { if (!on) b.Background = Brushes.Transparent; };
        string d0 = dir;
        b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
        b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
        {
            e.Handled = true;
            _h.WbShelfDir = d0;
            _h.Grace(4000);
            _h.RebuildWorkbench();
            Log.Write("workbench box " + label + " -> " + d0);
        };
        return b;
    }

    internal void PromptNewShelfBox()
    {
        try
        {
            string nm = PromptBox.Show(_h.ShellWindow, "新建收纳盒", "");
            if (string.IsNullOrEmpty(nm)) return;
            nm = nm.Trim();
            foreach (char ch in System.IO.Path.GetInvalidFileNameChars())
                if (nm.IndexOf(ch) >= 0) { Log.Write("workbench box invalid name"); return; }
            if (nm.Length == 0) return;
            string root = _h.App.S.ShelfPath;
            if (!Directory.Exists(root)) Directory.CreateDirectory(root);
            string dir = System.IO.Path.Combine(root, nm);
            int k = 2;
            while (Directory.Exists(dir)) { dir = System.IO.Path.Combine(root, nm + " " + k); k++; }
            Directory.CreateDirectory(dir);
            _h.WbShelfDir = dir;
            Log.Write("workbench shelf new " + dir);
            _h.LastSig = null;
            _h.Refresh();
            if (_h.WbOpen) _h.RebuildWorkbench();
        }
        catch (Exception ex) { Log.Write("workbench shelf new fail " + ex.Message); }
    }

    internal void RebuildWbShelf(string q)
    {
        if (_h.WbShelfSide == null || _h.WbShelfGrid == null) return;
        _h.WbShelfSide.Children.Clear();
        string root = _h.App.S.ShelfPath;
        if (string.IsNullOrEmpty(_h.WbShelfDir) || !Directory.Exists(_h.WbShelfDir)) _h.WbShelfDir = root;
        _h.WbShelfSide.Uid = "wbdir:" + _h.WbShelfDir;
        if (_h.WbSideHost != null) _h.WbSideHost.Uid = "wbdir:" + _h.WbShelfDir;
        if (_h.WbShelfArea != null) _h.WbShelfArea.Uid = "wbdir:" + _h.WbShelfDir;
        if (_h.WbShelfBox != null) _h.WbShelfBox.Uid = "wbdir:" + _h.WbShelfDir;
        _h.WbShelfGrid.Uid = "wbdir:" + _h.WbShelfDir;
        _h.WbShelfSide.Children.Add(MakeWbShelfChip("全部收纳", root));
        List<string> dirs = new List<string>();
        try { if (Directory.Exists(root)) dirs.AddRange(Directory.GetDirectories(root)); } catch (Exception __ex) { Log.Swallow(__ex); }
        dirs.Sort(delegate(string a, string b)
        {
            return string.Compare(System.IO.Path.GetFileName(a), System.IO.Path.GetFileName(b), StringComparison.OrdinalIgnoreCase);
        });
        foreach (string d in dirs) _h.WbShelfSide.Children.Add(MakeWbShelfChip(System.IO.Path.GetFileName(d), d));
        Border nb = _h.WbSmallButton("＋ 新建收纳盒", delegate { PromptNewShelfBox(); }, "在收纳夹里新建一个收纳盒");
        nb.Margin = new Thickness(0, 8, 0, 0);
        nb.HorizontalAlignment = HorizontalAlignment.Stretch;
        _h.WbShelfSide.Children.Add(nb);

        List<FileItem> items = _h.LoadItems(_h.WbShelfDir);
        List<FileItem> shown = new List<FileItem>();
        foreach (FileItem it in items)
        {
            if (!_h.WbSearchHit(it, q)) continue;
            if (it.Virtual != null || !_h.WbPassFilter(it)) continue;
            shown.Add(it);
        }
        SortMode sm = SortSpec.Parse(_h.App.S.Sort2);
        shown.Sort(delegate(FileItem a, FileItem b) { return SortSpec.Compare(a, b, sm); });
        _h.WbShelfGrid.Children.Clear();
        int cnt = 0;
        double tw = _h.WbTileWidth("");
        foreach (FileItem it in shown)
        {
            _h.RegisterWbItem(it);
            Border tile = _h.MakeWbTile(it, tw, null);
            _h.WbTiles[it.Key] = tile;
            _h.WbShelfGrid.Children.Add(tile);
            cnt++;
        }
        bool isRoot = string.Equals(_h.WbShelfDir.TrimEnd('\\'), root.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
        string nm2 = isRoot ? "全部收纳" : System.IO.Path.GetFileName(_h.WbShelfDir.TrimEnd('\\'));
        if (_h.WbShelfTitle != null) _h.WbShelfTitle.Text = nm2 + " · " + shown.Count + " 项";
        if (_h.WbUpBtn != null) _h.WbUpBtn.Visibility = isRoot ? Visibility.Collapsed : Visibility.Visible;
        if (shown.Count == 0)
        {
            TextBlock hint = Ui.Txt(isRoot ? "收纳盒还是空的" : "这个收纳盒是空的", Ui.FsLabel, UiTheme.Text3, FontWeights.Normal);
            hint.Margin = new Thickness(4, 10, 0, 0);
            _h.WbShelfGrid.Children.Add(hint);
        }
        Log.Write("workbench shelf " + nm2 + " items=" + shown.Count + " q=" + (q.Length > 0 ? q : "-"));
    }

    // ================= 工作台：菜单 / 筛选同步 / 排序 =================

    internal void OpenWbLayoutMenu(Border anchor)
    {
        ContextMenu cm = Ui.NewMenu();
        _h.AddMenuIcon(cm, "新建应用画布…", "\uE710", delegate { _h.PromptNewCanvas(CanvasStore.ScopeApp, null); });
        _h.AddMenuIcon(cm, "新建文件画布…", "\uE710", delegate { _h.PromptNewCanvas(CanvasStore.ScopeFile, null); });
        for (int bi = 0; bi < CanvasStore.BuiltinIds.Length; bi++)
        {
            string bid = CanvasStore.BuiltinIds[bi];
            _h.AddMenuIconCheck(cm, "内置画布 · " + CanvasStore.BuiltinNames[bi], "\uE8B7", CanvasStore.IsBuiltinEnabled(bid), delegate
            {
                if (CanvasStore.SetBuiltinEnabled(bid, !CanvasStore.IsBuiltinEnabled(bid)))
                    _h.CanvasAfterChangeRefresh();
            });
        }
        _h.AddMenuIcon(cm, "新建收纳盒…", "\uE8B7", delegate { PromptNewShelfBox(); });
        _h.AddMenuItem(cm, "展开全部画布", delegate { _h.WbCollapsed.Clear(); _h.SaveWbCollapsed(); _h.RebuildWorkbench(); });
        _h.AddMenuItem(cm, "折叠全部画布", delegate
        {
            foreach (CanvasDef c in CanvasStore.GetFor(CanvasStore.ScopeApp)) _h.WbCollapsed.Add(CanvasStore.ScopeApp + ":" + c.Id);
            foreach (CanvasDef c in CanvasStore.GetFor(CanvasStore.ScopeFile)) _h.WbCollapsed.Add(CanvasStore.ScopeFile + ":" + c.Id);
            _h.SaveWbCollapsed();
            _h.RebuildWorkbench();
        });
        _h.AddMenuItem(cm, "回到标准抽屉", delegate { _h.ExitWorkbench(); });
        _h.OpenWbMenuAt(cm, anchor);
    }

    internal void WbSetSort(int which, string kind, bool asc)
    {
        string v = kind + (asc ? ":1" : ":0");
        if (which == 0) _h.App.S.Sort0 = v; else _h.App.S.Sort1 = v;
        _h.App.S.Save();
        Log.Write("wb sort " + (which == 0 ? "app " : "file ") + v);
        _h.GraceAfterMenu();
        _h.LastSig = null;
        if (_h.WbOpen) _h.RebuildWorkbench();
    }

    internal void OpenWbSortMenu(Border anchor)
    {
        ContextMenu cm = Ui.NewMenu();
        string[] kinds = new string[] { "name", "type", "size", "time", "recent" };
        string[] labels = new string[] { "名称", "类型", "大小", "修改时间", "最近" };
        for (int w = 0; w < 2; w++)
        {
            int ww = w;
            SortMode cur = SortSpec.Parse(w == 0 ? _h.App.S.Sort0 : _h.App.S.Sort1);
            string pre = w == 0 ? "应用 · " : "文件 · ";
            for (int i = 0; i < kinds.Length; i++)
            {
                string k = kinds[i];
                string lab = labels[i];
                _h.AddMenuIconCheck(cm, pre + lab + " ↑", "\uE8CB", cur.Kind == k && !cur.Desc, delegate { WbSetSort(ww, k, true); });
            }
            for (int i = 0; i < kinds.Length; i++)
            {
                string k2 = kinds[i];
                string lab2 = labels[i];
                _h.AddMenuIconCheck(cm, pre + lab2 + " ↓", "\uE8CB", cur.Kind == k2 && cur.Desc, delegate { WbSetSort(ww, k2, false); });
            }
        }
        _h.OpenWbMenuAt(cm, anchor);
    }
}
