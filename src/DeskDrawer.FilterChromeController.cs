using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

/// <summary>v178-filterctl: 筛选/标签筛选菜单、排序菜单触发、筛选视觉、顶栏图标/页头按钮工厂、固定按钮、页签计数；L4，壳字段经 IFilterChromeHost 读写。</summary>
sealed class FilterChromeController
{
    readonly IFilterChromeHost _h;

    internal FilterChromeController(IFilterChromeHost h) { _h = h; }

    internal void OpenSortMenuFrom(Border anchor)
    {
        Point bp = anchor.PointToScreen(new Point(anchor.ActualWidth, anchor.ActualHeight));
        _h.FlyCheckRight = true;
        _h.OpenSortMenuAt(new Point(bp.X, bp.Y + 6));
    }

    internal void OpenFilterMenuFrom(Border anchor)
    {
        try
        {
            ContextMenu cm = Ui.NewMenu();
            FilterKind[] kinds = new FilterKind[] { FilterKind.All, FilterKind.Folder, FilterKind.Doc, FilterKind.Image, FilterKind.Video, FilterKind.Archive };
            string[] names = new string[] { "全部", "文件夹", "文档", "图片", "视频", "压缩包" };
            for (int i = 0; i < kinds.Length; i++)
            {
                FilterKind pick = kinds[i];
                _h.AddMenuCheck(cm, names[i], _h.Filter == pick, delegate { SetFilterKind(pick); });
            }
            // v106: 标签一等筛选——与类型筛选组合（AND），可反选取消
            List<string> tagNames = Tags.AllNames();
            if (tagNames.Count > 0)
            {
                cm.Items.Add(new Separator());
                if (!string.IsNullOrEmpty(_h.TagFilter))
                    _h.AddMenuItem(cm, "清除标签筛选（#" + _h.TagFilter + "）", delegate { SetTagFilter(null); });
                for (int i = 0; i < tagNames.Count; i++)
                {
                    string tn = tagNames[i];
                    _h.AddMenuCheck(cm, "# " + tn, string.Equals(_h.TagFilter, tn, StringComparison.OrdinalIgnoreCase),
                        delegate { SetTagFilter(tn); });
                }
                Log.Write("filter menu tags n=" + tagNames.Count);
            }
            cm.Items.Add(new Separator());
            List<SmartSet> smart = SmartSetsHelper.DecodeList(_h.App != null && _h.App.S != null ? _h.App.S.SmartSets : "");
            for (int i = 0; i < smart.Count; i++)
            {
                SmartSet sc = smart[i];
                _h.AddMenuIcon(cm, sc.Name, "\uE735", delegate { _h.ApplySmartSet(sc); });
            }
            if (smart.Count > 0) cm.Items.Add(new Separator());
            _h.AddMenuItem(cm, "保存当前为智能集合…", delegate { _h.SaveCurrentAsSmartSet(); });
            _h.AddMenuItem(cm, "管理智能集合…", delegate { _h.OpenSmartSetCenter(); });
            Point bp = anchor.PointToScreen(new Point(anchor.ActualWidth, anchor.ActualHeight));
            _h.FlyCheckRight = true;
            _h.OpenFlyout(cm, new Point(bp.X, bp.Y + 6));
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

    internal void SetFilterKind(FilterKind f)
    {
        bool hadTag = !string.IsNullOrEmpty(_h.TagFilter);
        if (_h.Filter == f && !(f == FilterKind.All && hadTag)) { _h.GraceAfterMenu(); return; }
        _h.Filter = f;
        if (f == FilterKind.All) _h.TagFilter = null;
        UpdateFilterVisual();
        _h.PulseFilterButton();
        _h.Rebuild(RebuildFx.Filter);
        if (_h.WbOpen) _h.RebuildWorkbench();
        _h.GraceAfterMenu();
    }

    internal void SetTagFilter(string tag)
    {
        string next = string.IsNullOrEmpty(tag) ? null : tag;
        if (string.Equals(_h.TagFilter, next, StringComparison.OrdinalIgnoreCase)) { _h.GraceAfterMenu(); return; }
        _h.TagFilter = next;
        Log.Write("tag filter=" + (_h.TagFilter ?? "(none)"));
        UpdateFilterVisual();
        _h.PulseFilterButton();
        _h.Rebuild(RebuildFx.Tag);
        if (_h.WbOpen) _h.RebuildWorkbench();
        _h.GraceAfterMenu();
    }

    internal void UpdateFilterVisual()
    {
        if (_h.FilterBtn == null) return;
        bool on = _h.Filter != FilterKind.All || !string.IsNullOrEmpty(_h.TagFilter);
        _h.FilterBtn.Background = on ? UiTheme.AccentTint : Brushes.Transparent;
        if (_h.FilterGlyph != null) _h.FilterGlyph.Foreground = on ? UiTheme.Accent : UiTheme.Text2;
        string name = _h.Filter == FilterKind.Folder ? "文件夹" : _h.Filter == FilterKind.Doc ? "文档" : _h.Filter == FilterKind.Image ? "图片" : _h.Filter == FilterKind.Video ? "视频" : _h.Filter == FilterKind.Archive ? "压缩包" : "全部";
        _h.FilterBtn.ToolTip = "筛选：" + name + (string.IsNullOrEmpty(_h.TagFilter) ? "" : " · 标签 #" + _h.TagFilter) + "（点击选择）";
        _h.UpdateWbFilterVisual();
    }

    internal Border TopIconButton(string tip, string glyph, Action act)
    {
        return TopIconButton(tip, glyph, act, 30, 12.5, new Thickness(2, 0, 0, 0));
    }

    internal Border TopIconButton(string tip, string glyph, Action act, double size, double glyphSize, Thickness margin)
    {
        Border b = new Border
        {
            Width = size, Height = size, CornerRadius = new CornerRadius(Ui.RCtrl), Background = Brushes.Transparent,
            Cursor = Cursors.Hand, Margin = margin, ToolTip = tip, Focusable = true, FocusVisualStyle = Ui.FocusRingStyle()
        };
        TextBlock g = Ui.Md(glyph, glyphSize, UiTheme.Text2);
        g.HorizontalAlignment = HorizontalAlignment.Center;
        g.VerticalAlignment = VerticalAlignment.Center;
        b.Child = g;
        b.Tag = g;
        b.MouseEnter += delegate
        {
            if (b == _h.FilterBtn && (_h.Filter != FilterKind.All || !string.IsNullOrEmpty(_h.TagFilter))) { g.Foreground = UiTheme.AccentText; return; }
            if (b == _h.PinBorder && _h.Pinned) { g.Foreground = UiTheme.Accent; return; }
            b.Background = UiTheme.HoverBg;
            g.Foreground = UiTheme.Text1;
        };
        b.MouseLeave += delegate
        {
            if (b == _h.FilterBtn) { UpdateFilterVisual(); return; }
            if (b == _h.PinBorder) { _h.ApplyPinVisual(); return; }
            b.Background = Brushes.Transparent;
            g.Foreground = UiTheme.Text2;
        };
        b.MouseLeftButtonUp += delegate { act(); };
        b.KeyDown += delegate(object s, KeyEventArgs ke) { if (ke.Key == Key.Enter || ke.Key == Key.Space) { act(); ke.Handled = true; } };
        Ui.PressFx(b);
        return b;
    }

    // v131 Shell v2: 顶栏图标按钮——40×40 透明命中区 + 32×32 可见悬停底，图标 16
    internal Border TopHeaderButton(string tip, string glyph, Action act)
    {
        Border b = new Border
        {
            Width = 40, Height = 40, Background = Brushes.Transparent, Cursor = Cursors.Hand,
            ToolTip = tip, Focusable = true, FocusVisualStyle = Ui.FocusRingStyle(), VerticalAlignment = VerticalAlignment.Center
        };
        Border vis = new Border
        {
            Width = 32, Height = 32, CornerRadius = new CornerRadius(Ui.RCtrl), Background = Brushes.Transparent,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        TextBlock g = Ui.Md(glyph, 16, UiTheme.Text2);
        g.HorizontalAlignment = HorizontalAlignment.Center;
        g.VerticalAlignment = VerticalAlignment.Center;
        vis.Child = g;
        b.Child = vis;
        b.Tag = g;
        b.MouseEnter += delegate
        {
            if (_h.PinButtons.Contains(b) && _h.Pinned) { vis.Background = UiTheme.AccentTint; g.Foreground = UiTheme.Accent; return; }
            vis.Background = UiTheme.HoverBg; g.Foreground = UiTheme.Text1;
        };
        b.MouseLeave += delegate
        {
            if (_h.PinButtons.Contains(b)) { _h.ApplyPinVisual(); return; }
            vis.Background = Brushes.Transparent; g.Foreground = UiTheme.Text2;
        };
        b.MouseLeftButtonUp += delegate { act(); };
        b.KeyDown += delegate(object s, KeyEventArgs ke) { if (ke.Key == Key.Enter || ke.Key == Key.Space) { act(); ke.Handled = true; } };
        Ui.PressFx(b);
        return b;
    }

    internal Border MakePinHeaderButton()
    {
        Border b = TopHeaderButton("固定抽屉", "\uE718", delegate { _h.SetPinned(!_h.Pinned); });
        _h.PinButtons.Add(b);
        _h.ApplyPinVisual();
        return b;
    }

    internal void UpdateTabCounts()
    {
        try
        {
            int apps = 0, files = 0;
            foreach (FileItem it in _h.LoadAll())
            {
                string ov;
                _h.App.S.Overrides.TryGetValue(it.Path, out ov);
                bool app = _h.IsAppItem(it);
                if (ov == "app") app = true;
                else if (ov == "file") app = false;
                if (app) apps++; else files++;
            }
            int shelf = 0;
            try { if (Directory.Exists(_h.App.S.ShelfPath)) shelf = Directory.GetDirectories(_h.App.S.ShelfPath).Length; } catch { }
            if (_h.TabAppsNum != null) _h.TabAppsNum.Text = apps.ToString();
            if (_h.TabFilesNum != null) _h.TabFilesNum.Text = files.ToString();
            if (_h.TabShelfNum != null) _h.TabShelfNum.Text = shelf.ToString();
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

internal void AddFilterChip(string label, FilterKind k)
    {
        bool on = _h.Filter == k;
        Border chip = new Border();
        chip.CornerRadius = new CornerRadius(8);
        chip.Padding = new Thickness(10, 4, 10, 4);
        chip.Margin = new Thickness(0, 0, 6, 0);
        chip.Cursor = Cursors.Hand;
        chip.Background = Ui.Br(on ? LegacyHex.X332F6BFF : LegacyHex.X12FFFFFF);
        chip.BorderBrush = Ui.Br(on ? LegacyHex.X7FB4FF : LegacyHex.X1FFFFFFF);
        chip.BorderThickness = new Thickness(1);
        chip.Child = Ui.Txt(label, Ui.FsLabel, Ui.Br(on ? LegacyHex.XDCE9FF : LegacyHex.X93A3BA), on ? FontWeights.SemiBold : FontWeights.Normal);
        chip.MouseEnter += delegate { if (_h.Filter != k) chip.Background = Ui.Br(LegacyHex.X22FFFFFF); };
        chip.MouseLeave += delegate { if (_h.Filter != k) chip.Background = Ui.Br(LegacyHex.X12FFFFFF); };
        chip.MouseLeftButtonUp += delegate
        {
            if (_h.Filter == k) return;
            _h.Filter = k;
            _h.BuildFilterChips();
            _h.Rebuild(RebuildFx.None);
        };
        _h.FilterBar.Children.Add(chip);
    }
}
