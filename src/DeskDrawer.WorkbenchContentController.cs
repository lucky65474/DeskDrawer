// v196-wbcontentctl: 工作台内容重建（画布卡/瓦片/折叠与搜索防抖）——从 WbShell.cs 拆出的 L4 控制器
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

sealed class WorkbenchContentController
{
    IWorkbenchContentHost _h;
    internal WorkbenchContentController(IWorkbenchContentHost h) { _h = h; }

    internal void RebuildWorkbench()
    {
        if (_h.WbRoot == null || !_h.WbOpen) return;
        _h.HoverDockCancel(true);
        _h.HoverEnd();
        try
        {
            string q = _h.WbSearchBox == null ? "" : (_h.WbSearchBox.Text ?? "").Trim();
            List<FileItem> all = _h.LoadAllItems();
            List<FileItem> apps = new List<FileItem>();
            List<FileItem> files = new List<FileItem>();
            foreach (FileItem it in all)
            {
                if (PathUtil.IsAppItem(it)) apps.Add(it); else files.Add(it);
            }
            _h.WbItemsAll.Clear();
            _h.WbTiles.Clear();
            _h.WbHoverShelf = null;
            _h.WbNameBlocks.Clear();
            _h.ClearWbFx();
            _h.WbDropEls.Clear();
            _h.WbDropScopes.Clear();
            _h.WbDropIds.Clear();
            _h.WbOrderEls.Clear();
            _h.WbOrderIds.Clear();
            RebuildWbZone(CanvasStore.ScopeApp, apps, q);
            RebuildWbZone(CanvasStore.ScopeFile, files, q);
            _h.RebuildWbShelf(q);
            _h.UpdateWbBar();
            _h.UpdateWbSelVisual();
            _h.UpdateWbFilterVisual();
            Log.Write("workbench rebuild apps=" + apps.Count + " files=" + files.Count + " tiles=" + _h.WbTiles.Count + " q=" + (q.Length > 0 ? q : "-"));
            if (!_h.WbApplyingLayout)
            {
                double w2 = _h.WbW > 1 ? _h.WbW : _h.WbRoot.ActualWidth;
                if (w2 > 10)
                {
                    WbMetrics mm = WbLayout.Compute(w2, false);
                    if (mm.Sig != _h.WbLayoutSig) _h.ApplyWbLayout();
                }
            }
        }
        catch (Exception ex) { Log.Write("workbench rebuild fail " + ex.Message); }
    }

    internal bool WbSearchHit(FileItem it, string q)
    {
        if (q.Length == 0) return true;
        if ((it.Name ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        if (_h.HitQuery(it, q)) return true;
        if (_h.HitSemantic(it, q)) return true;
        return false;
    }

    internal bool WbPassFilter(FileItem it)
    {
        return _h.PassFilterCore(it);
    }

    void RebuildWbZone(string scope, List<FileItem> items, string q)
    {
        StackPanel list = scope == CanvasStore.ScopeApp ? _h.WbAppsList : _h.WbFilesList;
        TextBlock cnt = scope == CanvasStore.ScopeApp ? _h.WbAppsCount : _h.WbFilesCount;
        if (list == null) return;
        list.Children.Clear();
        bool isApp = scope == CanvasStore.ScopeApp;
        List<FileItem> src = new List<FileItem>();
        foreach (FileItem it in items)
        {
            if (!WbSearchHit(it, q)) continue;
            if (!isApp)
            {
                if (it.Virtual != null) continue;
                if (!WbPassFilter(it)) continue;
            }
            src.Add(it);
        }
        SortMode sm = SortSpec.Parse(isApp ? _h.App.S.Sort0 : _h.App.S.Sort1);
        src.Sort(delegate(FileItem a, FileItem b) { return SortSpec.Compare(a, b, sm); });
        List<CanvasDef> defs = CanvasStore.GetFor(scope);
        List<Border> oel = new List<Border>();
        List<string> oid = new List<string>();
        _h.WbOrderEls[scope] = oel;
        _h.WbOrderIds[scope] = oid;
        int total = src.Count;   // v217: 与画布/未分组同口径——虚拟项也是可归组的一项
        foreach (CanvasDef c in defs)
        {
            List<FileItem> hit = new List<FileItem>();
            foreach (FileItem it in src)
                if (CanvasStore.KeyOf(it) != null && CanvasStore.CanvasOf(scope, it) == c.Id) hit.Add(it);
            Border card = BuildWbCanvasCard(scope, c.Id, hit);
            list.Children.Add(card);
            oel.Add(card);
            oid.Add(c.Id);
        }
        List<FileItem> un = new List<FileItem>();
        foreach (FileItem it in src)
            if (WbUngroupedEligible(it, scope)) un.Add(it);
        if (un.Count > 0 || defs.Count == 0)
        {
            Border ucard = BuildWbCanvasCard(scope, CanvasStore.FilterUngrouped, un);
            list.Children.Add(ucard);
        }
        if (cnt != null) cnt.Text = total + " 项 · " + defs.Count + " 画布" + (q.Length > 0 ? "（搜索）" : "");
        Log.Write("workbench zone scope=" + scope + " items=" + total + " canvases=" + defs.Count + " ungrouped=" + un.Count);
    }

    // v217: 「未分组」只看真实画布归属——已归入画布的虚拟项（回收站/此电脑/控制面板等）不得再出现在未分组
    internal static bool WbUngroupedEligible(FileItem it, string scope)
    {
        return it != null && CanvasStore.CanvasOf(scope, it).Length == 0;
    }

    internal double WbTileWidth(string scope)
    {
        if (scope == CanvasStore.ScopeApp) return _h.WbMetrics != null ? _h.WbMetrics.AppTileW : 60;
        if (scope == CanvasStore.ScopeFile) return _h.WbMetrics != null ? _h.WbMetrics.FileTileW : 86;
        return _h.WbMetrics != null ? _h.WbMetrics.ShelfTileW : 104;
    }

    Border BuildWbCanvasCard(string scope, string cid, List<FileItem> items)
    {
        bool ungrouped = cid == CanvasStore.FilterUngrouped;
        string ckey = scope + ":" + cid;
        bool collapsed = _h.WbCollapsed.Contains(ckey);
        Border card = new Border();
        card.CornerRadius = new CornerRadius(Ui.RCard);
        card.Background = Brushes.Transparent;
        card.BorderBrush = UiTheme.Line;
        card.BorderThickness = new Thickness(0, 1, 0, 0);
        card.Padding = new Thickness(4, 4, 4, 10);
        card.Margin = new Thickness(0, 0, 0, 2);
        StackPanel sp = new StackPanel();
        sp.Orientation = Orientation.Vertical;

        Grid hd = new Grid();
        hd.Background = Brushes.Transparent;
        hd.Height = WbLayout.HeadH;
        hd.Tag = "wbHead";
        hd.Cursor = ungrouped ? Cursors.Arrow : Cursors.SizeAll;
        hd.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        hd.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        hd.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        hd.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        hd.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        hd.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        Border chev = new Border();
        chev.CornerRadius = new CornerRadius(Ui.RRow);
        chev.Padding = new Thickness(4, 2, 4, 2);
        chev.Margin = new Thickness(0, 0, 3, 0);
        chev.Cursor = Cursors.Hand;
        chev.Tag = "wbBtn";
        chev.Background = Brushes.Transparent;
        chev.VerticalAlignment = VerticalAlignment.Center;
        chev.ToolTip = collapsed ? "展开画布" : "折叠画布";
        chev.Child = Ui.Icon(collapsed ? "\uE76C" : "\uE70D", 12, UiTheme.Text2);
        chev.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
        chev.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
        {
            e.Handled = true;
            if (_h.WbCollapsed.Contains(ckey)) _h.WbCollapsed.Remove(ckey); else _h.WbCollapsed.Add(ckey);
            SaveWbCollapsed();
            _h.Grace(4000);
            RebuildWorkbench();
            Log.Write("workbench collapse " + ckey + " = " + _h.WbCollapsed.Contains(ckey));
        };
        Grid.SetColumn(chev, 0);
        hd.Children.Add(chev);

        Border dot = new Border();
        dot.Width = 8;
        dot.Height = 8;
        dot.CornerRadius = new CornerRadius(4);
        dot.Background = Ui.Br(CanvasStore.ColorFor(scope, cid));
        dot.VerticalAlignment = VerticalAlignment.Center;
        dot.Margin = new Thickness(1, 0, 6, 0);
        Grid.SetColumn(dot, 1);
        hd.Children.Add(dot);

        TextBlock name = Ui.Txt(CanvasStore.NameFor(scope, cid), Ui.FsLabel, UiTheme.Text1, FontWeights.SemiBold);
        name.VerticalAlignment = VerticalAlignment.Center;
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        name.MaxWidth = 150;
        Grid.SetColumn(name, 2);
        hd.Children.Add(name);

        TextBlock cnt = Ui.Txt(items.Count + " 项", Ui.FsLabel, UiTheme.Text3, FontWeights.Normal);
        cnt.VerticalAlignment = VerticalAlignment.Center;
        cnt.Margin = new Thickness(6, 0, 0, 0);
        Grid.SetColumn(cnt, 3);
        hd.Children.Add(cnt);

        if (!ungrouped)
        {
            Border more = new Border();
            more.Tag = "wbBtn";
            more.CornerRadius = new CornerRadius(Ui.RRow);
            more.Padding = new Thickness(6, 0, 6, 0);
            more.Height = 22;
            more.Background = Brushes.Transparent;
            more.Cursor = Cursors.Hand;
            more.VerticalAlignment = VerticalAlignment.Center;
            more.ToolTip = "画布操作：重命名 / 排序 / 删除";
            TextBlock mt = Ui.Txt("···", Ui.FsLabel, UiTheme.Text1, FontWeights.Normal);
            mt.VerticalAlignment = VerticalAlignment.Center;
            more.Child = mt;
            more.MouseEnter += delegate { more.Background = UiTheme.HoverBg; };
            more.MouseLeave += delegate { more.Background = Brushes.Transparent; };
            more.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
            more.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                _h.Grace(4000);
                ContextMenu cm = _h.MakeCanvasChipMenu(scope, cid, true);
                if (cm != null) _h.OpenWbMenuAt(cm, more);
            };
            Ui.PressFx(more);
            Grid.SetColumn(more, 5);
            hd.Children.Add(more);
        }
        bool un = ungrouped;
        hd.PreviewMouseRightButtonDown += delegate(object s, MouseButtonEventArgs e)
        {
            if (un) return;
            e.Handled = true;
            ContextMenu cm = _h.MakeCanvasChipMenu(scope, cid, true);
            if (cm != null) _h.OpenWbMenuAt(cm, hd);
        };
        if (!ungrouped) _h.AttachWbHeaderDrag(hd, scope, cid);
        sp.Children.Add(hd);

        WrapPanel wp = new WrapPanel();
        wp.Orientation = Orientation.Horizontal;
        wp.Margin = new Thickness(0, 2, 0, 0);
        double tw = WbTileWidth(scope);
        foreach (FileItem it in items)
        {
            RegisterWbItem(it);
            Border tile = _h.MakeWbTile(it, tw, scope);
            _h.WbTiles[it.Key] = tile;
            wp.Children.Add(tile);
        }
        if (items.Count == 0)
        {
            TextBlock hint = Ui.Txt(ungrouped ? "未分组 · 把卡片拖到这里或设置画布" : "空画布 · 把卡片拖进来", Ui.FsLabel, UiTheme.Text3, FontWeights.Normal);
            hint.Margin = new Thickness(6, 6, 0, 8);
            hint.Visibility = collapsed ? Visibility.Collapsed : Visibility.Visible;
            sp.Children.Add(hint);
        }
        else
        {
            wp.Visibility = collapsed ? Visibility.Collapsed : Visibility.Visible;
            sp.Children.Add(wp);
        }
        card.Child = sp;
        card.Tag = "wbCard";
        _h.WbDropEls.Add(card);
        _h.WbDropScopes.Add(scope);
        _h.WbDropIds.Add(cid);
        return card;
    }

    internal void RegisterWbItem(FileItem it)
    {
        if (it == null) return;
        _h.WbItemsAll.Add(it);
        if (it.Virtual == null && !string.IsNullOrEmpty(it.Key)) _h.Known[it.Key] = it;
    }

    internal void LoadWbCollapsed()
    {
        _h.WbCollapsed.Clear();
        string raw = _h.App != null && _h.App.S != null ? _h.App.S.WbCollapsed : "";
        foreach (string k in UnpackCollapsed(raw)) _h.WbCollapsed.Add(k);
    }

    internal void SaveWbCollapsed()
    {
        if (_h.App == null || _h.App.S == null) return;
        string packed = PackCollapsed(_h.WbCollapsed);
        if (string.Equals(packed, _h.App.S.WbCollapsed, StringComparison.Ordinal)) return;
        _h.App.S.WbCollapsed = packed;
        _h.App.S.Save();
        Log.Write("workbench collapse saved n=" + _h.WbCollapsed.Count);
    }

    internal void WbScheduleSearch()
    {
        if (_h.WbSearchTimer == null)
        {
            _h.WbSearchTimer = new DispatcherTimer();
            _h.WbSearchTimer.Interval = TimeSpan.FromMilliseconds(_h.SearchDebounceMs);
            _h.WbSearchTimer.Tick += delegate { _h.WbSearchTimer.Stop(); if (_h.WbOpen) RebuildWorkbench(); };
        }
        _h.WbSearchTimer.Stop();
        _h.WbSearchTimer.Start();
    }

    // v134-wb-canvas: collapsed state persistence (B64 per key, joined by |)
    internal static string PackCollapsed(IEnumerable<string> keys)
    {
        List<string> parts = new List<string>();
        if (keys != null)
        {
            foreach (string k in keys)
            {
                if (!string.IsNullOrEmpty(k)) parts.Add(Settings.B64(k));
            }
        }
        return string.Join("|", parts.ToArray());
    }

    internal static List<string> UnpackCollapsed(string raw)
    {
        List<string> list = new List<string>();
        if (string.IsNullOrEmpty(raw)) return list;
        foreach (string seg in raw.Split('|'))
        {
            if (seg.Length == 0) continue;
            string k = Settings.UnB64(seg);
            if (!string.IsNullOrEmpty(k) && !list.Contains(k)) list.Add(k);
        }
        return list;
    }

    internal static string WbShortWhen(FileItem it)
        {
            try
            {
                if (it == null || it.Virtual != null) return "";
                DateTime t = it.Modified;
                if (t == DateTime.MinValue) t = it.IsDir ? Directory.GetLastWriteTime(it.Path) : File.GetLastWriteTime(it.Path);
                if (t.Year == DateTime.Now.Year && t.Date == DateTime.Today) return t.ToString("HH:mm");
                if (t.Year == DateTime.Now.Year && t.Date == DateTime.Today.AddDays(-1)) return "昨天";
                if (t.Year == DateTime.Now.Year) return t.ToString("MM-dd");
                return t.ToString("yy-MM-dd");
            }
            catch { return ""; }
        }

    internal static string WbMetaText(FileItem it)
        {
            if (it == null || it.Virtual != null) return "";
            string sz = SortViewController.ItemSizeText(it);
            string when = WbShortWhen(it);
            if (sz.Length == 0) return when;
            if (when.Length == 0) return sz;
            return sz + " · " + when;
        }
}
