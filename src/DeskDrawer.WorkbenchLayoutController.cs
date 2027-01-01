// v194-wblayoutctl: 工作台 UI/布局构建（正文三列/窄屏/底栏/三列区画布）——从 WbShell.cs 拆出的 L4 控制器
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

sealed class WorkbenchLayoutController
{
    IWorkbenchLayoutHost _h;
    internal WorkbenchLayoutController(IWorkbenchLayoutHost h) { _h = h; }
    internal const ScrollBarVisibility WbVerticalBarVisibility = ScrollBarVisibility.Hidden;   // v285: 由 ScrollFx 覆盖绘制
    string Shortcut(string id)
    {
        try
        {
            IDrawerHost a = _h.App;
            return a != null && a.S != null ? a.S.GetShortcut(id) : KeyMap.DefaultOf(id);
        }
        catch (Exception __ex) { Log.Swallow(__ex); return KeyMap.DefaultOf(id); }
    }


    internal void BuildWbBody()
    {
        _h.WbBody = new Grid();
        _h.WbBody.Margin = new Thickness(12, 0, 12, 8);
        _h.WbColApp = new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) };
        _h.WbColGap1 = new ColumnDefinition { Width = new GridLength(WbLayout.ColGap) };
        _h.WbColFile = new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) };
        _h.WbColGap2 = new ColumnDefinition { Width = new GridLength(WbLayout.ColGap) };
        _h.WbColShelf = new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) };
        _h.WbBody.ColumnDefinitions.Add(_h.WbColApp);
        _h.WbBody.ColumnDefinitions.Add(_h.WbColGap1);
        _h.WbBody.ColumnDefinitions.Add(_h.WbColFile);
        _h.WbBody.ColumnDefinitions.Add(_h.WbColGap2);
        _h.WbBody.ColumnDefinitions.Add(_h.WbColShelf);
        Grid za = BuildWbZone(CanvasStore.ScopeApp, "桌面 · 应用");
        Grid.SetColumn(za, 0);
        _h.WbBody.Children.Add(za);
        Grid zf = BuildWbZone(CanvasStore.ScopeFile, "桌面 · 文件");
        Grid.SetColumn(zf, 2);
        _h.WbBody.Children.Add(zf);
        Grid zs = BuildWbShelfZone();
        Grid.SetColumn(zs, 4);
        _h.WbBody.Children.Add(zs);
        Border sep1 = new Border();
        sep1.Width = 1;
        sep1.Background = UiTheme.Line;
        sep1.HorizontalAlignment = HorizontalAlignment.Center;
        sep1.VerticalAlignment = VerticalAlignment.Stretch;
        sep1.Margin = new Thickness(0, 14, 0, 14);
        sep1.IsHitTestVisible = false;
        Grid.SetColumn(sep1, 1);
        _h.WbBody.Children.Add(sep1);
        Border sep2 = new Border();
        sep2.Width = 1;
        sep2.Background = UiTheme.Line;
        sep2.HorizontalAlignment = HorizontalAlignment.Center;
        sep2.VerticalAlignment = VerticalAlignment.Stretch;
        sep2.Margin = new Thickness(0, 14, 0, 14);
        sep2.IsHitTestVisible = false;
        Grid.SetColumn(sep2, 3);
        _h.WbBody.Children.Add(sep2);
        Grid.SetRow(_h.WbBody, 1);
        Panel.SetZIndex(_h.WbBody, 1);
        _h.WbRoot.Children.Add(_h.WbBody);
    }

    internal void BuildWbNarrow()
    {
        StackPanel sp = new StackPanel();
        sp.Orientation = Orientation.Vertical;
        sp.HorizontalAlignment = HorizontalAlignment.Center;
        sp.VerticalAlignment = VerticalAlignment.Center;
        TextBlock ic = Ui.Icon("\uE7C4", 28, UiTheme.Accent);
        ic.HorizontalAlignment = HorizontalAlignment.Center;
        sp.Children.Add(ic);
        TextBlock t1 = Ui.Txt("窗口较窄 — 请回到标准抽屉", Ui.FsTitle, UiTheme.Text1, FontWeights.SemiBold);
        t1.HorizontalAlignment = HorizontalAlignment.Center;
        t1.Margin = new Thickness(0, 12, 0, 6);
        sp.Children.Add(t1);
        TextBlock t2 = Ui.Txt("工作台三列画布需要至少 1024 DIP 宽度；当前空间不足，画布已收起。", Ui.FsLabel, UiTheme.Text3, FontWeights.Normal);
        t2.HorizontalAlignment = HorizontalAlignment.Center;
        t2.TextAlignment = TextAlignment.Center;
        t2.TextWrapping = TextWrapping.Wrap;
        t2.MaxWidth = 420;
        sp.Children.Add(t2);
        _h.WbNarrowBtn = _h.WbSmallButton("回到标准抽屉", delegate { _h.ExitWorkbench(); }, "退出工作台，返回标准抽屉");
        _h.WbNarrowBtn.HorizontalAlignment = HorizontalAlignment.Center;
        _h.WbNarrowBtn.Margin = new Thickness(0, 16, 0, 0);
        sp.Children.Add(_h.WbNarrowBtn);
        Border b = new Border();
        b.Tag = "wbNarrow";
        b.Background = UiTheme.Bg1;
        b.BorderBrush = UiTheme.Stroke;
        b.BorderThickness = new Thickness(1);
        b.CornerRadius = new CornerRadius(Ui.RCard);
        b.Padding = new Thickness(28, 24, 28, 24);
        b.HorizontalAlignment = HorizontalAlignment.Center;
        b.VerticalAlignment = VerticalAlignment.Center;
        b.Visibility = Visibility.Collapsed;
        b.Child = sp;
        Grid.SetRow(b, 1);
        Panel.SetZIndex(b, 1);
        _h.WbNarrow = b;
        _h.WbRoot.Children.Add(b);
    }

    internal void BuildWbFoot()
    {
        Border foot = new Border();
        foot.Tag = "wbFoot";
        foot.Height = WbLayout.FootH;
        foot.Margin = new Thickness(12, 0, 12, 0);
        foot.Padding = new Thickness(8, 6, 8, 6);
        foot.Background = Brushes.Transparent;
        foot.BorderBrush = UiTheme.Stroke;
        foot.BorderThickness = new Thickness(0, 1, 0, 0);
        Grid fg = new Grid();
        fg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        fg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Border barHost = new Border();
        barHost.HorizontalAlignment = HorizontalAlignment.Left;
        barHost.VerticalAlignment = VerticalAlignment.Center;
        _h.WbBar = barHost;
        fg.Children.Add(barHost);
        TextBlock hint = Ui.Txt(KeyMap.Display(Shortcut(KeyMap.Search)) + " 搜索 · 双击空白退出 · Esc 回拉手", Ui.FsCaption, UiTheme.Text3, FontWeights.Normal);
        hint.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(hint, 1);
        fg.Children.Add(hint);
        foot.Child = fg;
        Grid.SetRow(foot, 2);
        Panel.SetZIndex(foot, 2);
        _h.WbRoot.Children.Add(foot);
    }

    internal void ApplyWbLayout()
    {
        if (_h.WbRoot == null || _h.WbApplyingLayout) return;
        double w = _h.WbW > 1 ? _h.WbW : (_h.WbRoot.ActualWidth > 1 ? _h.WbRoot.ActualWidth : 0);
        if (w < 10) return;
        WbMetrics m = WbLayout.Compute(w, false);
        _h.WbMetrics = m;
        bool narrow = m.TooNarrow;
        _h.SetWbToolDock(WbLayout.DockInline(w));
        if (_h.WbNarrow != null) _h.WbNarrow.Visibility = narrow ? Visibility.Visible : Visibility.Collapsed;
        if (_h.WbBody != null) _h.WbBody.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible;
        if (narrow)
        {
            if (_h.WbLayoutSig != m.Sig)
            {
                _h.WbLayoutSig = m.Sig;
                Log.Write("workbench layout mode=narrow w=" + (int)Math.Round(w));
            }
            return;
        }
        if (_h.WbColApp != null) _h.WbColApp.Width = new GridLength(m.AppW);
        if (_h.WbColFile != null) _h.WbColFile.Width = new GridLength(m.FileW);
        if (_h.WbColShelf != null) _h.WbColShelf.Width = new GridLength(m.ShelfW);
        if (_h.WbSideCol != null) _h.WbSideCol.Width = new GridLength(m.SideW);
        if (_h.WbLayoutSig == m.Sig) return;
        _h.WbLayoutSig = m.Sig;
        Log.Write("workbench layout mode=" + m.Mode + " w=" + (int)Math.Round(w) + " cols=" + (int)Math.Round(m.AppW) + "/" + (int)Math.Round(m.FileW) + "/" + (int)Math.Round(m.ShelfW)
            + " tiles=" + (int)Math.Round(m.AppTileW) + "/" + (int)Math.Round(m.FileTileW) + "/" + (int)Math.Round(m.ShelfTileW)
            + " grid=" + m.AppCols + "/" + m.FileCols + "/" + m.ShelfCols);
        if (!_h.WbOpen) return;
        _h.WbApplyingLayout = true;
        try { _h.RebuildWorkbench(); }
        finally { _h.WbApplyingLayout = false; }
    }

    // ================= 工作台：区/画布卡/瓦片 =================

    internal Grid BuildWbZone(string scope, string title)
    {
        Grid zone = new Grid();
        zone.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        zone.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid head = new Grid();
        head.Height = WbLayout.HeadH;
        head.Margin = new Thickness(2, 0, 2, 0);
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Border dot = new Border();
        dot.Width = 6;
        dot.Height = 6;
        dot.CornerRadius = new CornerRadius(3);
        dot.Background = scope == CanvasStore.ScopeApp ? UiTheme.ZoneNav : UiTheme.ZoneFile;
        dot.VerticalAlignment = VerticalAlignment.Center;
        dot.Margin = new Thickness(2, 0, 7, 0);
        Grid.SetColumn(dot, 0);
        head.Children.Add(dot);
        TextBlock t = Ui.Txt(title, Ui.FsBody, UiTheme.Text1, FontWeights.SemiBold);
        t.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(t, 1);
        head.Children.Add(t);
        TextBlock cnt = Ui.Txt("", Ui.FsLabel, UiTheme.Text3, FontWeights.Normal);
        cnt.VerticalAlignment = VerticalAlignment.Center;
        cnt.Margin = new Thickness(6, 0, 0, 0);
        Grid.SetColumn(cnt, 2);
        head.Children.Add(cnt);
        string sc = scope;
        Border nb = _h.WbSmallButton("＋ 新建画布", delegate { _h.PromptNewCanvas(sc, null); }, "新建一块画布");
        nb.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(nb, 4);
        head.Children.Add(nb);
        Grid.SetRow(head, 0);
        zone.Children.Add(head);
        ScrollViewer sv = new ScrollViewer();
        sv.FocusVisualStyle = null;   // v228: 工作台滚动区不显示系统虚线焦点框
        sv.VerticalScrollBarVisibility = WbVerticalBarVisibility;
        sv.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        Ui.DarkScrollBars(sv);
        StackPanel list = new StackPanel();
        list.Orientation = Orientation.Vertical;
        sv.Content = list;
        Grid.SetRow(sv, 1);
        zone.Children.Add(sv);
        if (scope == CanvasStore.ScopeApp) { _h.WbAppsList = list; _h.WbAppsCount = cnt; }
        else { _h.WbFilesList = list; _h.WbFilesCount = cnt; }
        return zone;
    }

    internal Grid BuildWbShelfZone()
    {
        Grid zone = new Grid();
        Border box = new Border();
        box.CornerRadius = new CornerRadius(Ui.RCard);
        box.Background = Brushes.Transparent;
        box.BorderBrush = Brushes.Transparent;
        box.BorderThickness = new Thickness(0);
        box.Padding = new Thickness(8, 8, 8, 8);
        _h.WbShelfBox = box;
        Grid g = new Grid();
        _h.WbSideCol = new ColumnDefinition { Width = new GridLength(WbLayout.SideW) };
        g.ColumnDefinitions.Add(_h.WbSideCol);
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid side = new Grid();
        side.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        side.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid sh = new Grid();
        sh.Margin = new Thickness(0, 0, 0, 6);
        sh.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        sh.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        sh.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Border sdot = new Border();
        sdot.Width = 6;
        sdot.Height = 6;
        sdot.CornerRadius = new CornerRadius(3);
        sdot.Background = UiTheme.ZoneShelf;
        sdot.VerticalAlignment = VerticalAlignment.Center;
        sdot.Margin = new Thickness(2, 0, 7, 0);
        Grid.SetColumn(sdot, 0);
        sh.Children.Add(sdot);
        TextBlock st = Ui.Txt("收纳盒", Ui.FsBody, UiTheme.Text1, FontWeights.SemiBold);
        st.Margin = new Thickness(4, 0, 0, 0);
        st.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(st, 1);
        sh.Children.Add(st);
        Border allBtn = new Border();
        allBtn.Width = 26;
        allBtn.Height = 26;
        allBtn.CornerRadius = new CornerRadius(Ui.RCtrl);
        allBtn.Background = Brushes.Transparent;
        allBtn.Cursor = Cursors.Hand;
        allBtn.ToolTip = "全部收纳…（把桌面散落文件按类型收进收纳盒）";
        allBtn.Focusable = true;
        allBtn.FocusVisualStyle = Ui.FocusRingStyle();
        allBtn.VerticalAlignment = VerticalAlignment.Center;
        TextBlock allGlyph = Ui.Md("\uE8B7", 13, UiTheme.Text2);
        allGlyph.HorizontalAlignment = HorizontalAlignment.Center;
        allGlyph.VerticalAlignment = VerticalAlignment.Center;
        allBtn.Child = allGlyph;
        allBtn.MouseEnter += delegate { allBtn.Background = UiTheme.HoverBg; allGlyph.Foreground = UiTheme.Text1; };
        allBtn.MouseLeave += delegate { allBtn.Background = Brushes.Transparent; allGlyph.Foreground = UiTheme.Text2; };
        allBtn.MouseLeftButtonUp += delegate { _h.ShowMoveAllConfirm(); };
        Ui.PressFx(allBtn);
        Grid.SetColumn(allBtn, 2);
        sh.Children.Add(allBtn);
        Grid.SetRow(sh, 0);
        side.Children.Add(sh);
        ScrollViewer ssv = new ScrollViewer();
        ssv.FocusVisualStyle = null;   // v228: 工作台滚动区不显示系统虚线焦点框
        ssv.VerticalScrollBarVisibility = WbVerticalBarVisibility;
        ssv.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        Ui.DarkScrollBars(ssv);
        _h.WbShelfSide = new StackPanel();
        _h.WbShelfSide.Orientation = Orientation.Vertical;
        ssv.Content = _h.WbShelfSide;
        Grid.SetRow(ssv, 1);
        side.Children.Add(ssv);
        side.Margin = new Thickness(0, 0, 8, 0);
        Grid.SetColumn(side, 0);
        g.Children.Add(side);
        _h.WbSideHost = side;

        Grid cv = new Grid();
        cv.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        cv.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid ch = new Grid();
        ch.Height = WbLayout.HeadH;
        ch.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        ch.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        ch.Margin = new Thickness(2, 0, 0, 0);
        _h.WbUpBtn = _h.WbSmallButton("↑ 上一级", delegate
        {
            if (_h.WbShelfDir == null) return;
            string up = _h.ParentDir(_h.WbShelfDir);
            if (up != null) { _h.WbShelfDir = up; _h.RebuildWorkbench(); }
        }, "回到上一层收纳盒");
        _h.WbUpBtn.Margin = new Thickness(0, 0, 6, 0);
        _h.WbUpBtn.VerticalAlignment = VerticalAlignment.Center;
        _h.WbUpBtn.Visibility = Visibility.Collapsed;
        Grid.SetColumn(_h.WbUpBtn, 0);
        ch.Children.Add(_h.WbUpBtn);
        _h.WbShelfTitle = Ui.Txt("全部收纳", Ui.FsBody, UiTheme.Text1, FontWeights.SemiBold);
        _h.WbShelfTitle.VerticalAlignment = VerticalAlignment.Center;
        _h.WbShelfTitle.TextTrimming = TextTrimming.CharacterEllipsis;
        Grid.SetColumn(_h.WbShelfTitle, 1);
        ch.Children.Add(_h.WbShelfTitle);
        Grid.SetRow(ch, 0);
        cv.Children.Add(ch);
        ScrollViewer csv = new ScrollViewer();
        csv.FocusVisualStyle = null;   // v228: 工作台滚动区不显示系统虚线焦点框
        csv.VerticalScrollBarVisibility = WbVerticalBarVisibility;
        csv.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        Ui.DarkScrollBars(csv);
        _h.WbShelfGrid = new WrapPanel();
        _h.WbShelfGrid.Orientation = Orientation.Horizontal;
        csv.Content = _h.WbShelfGrid;
        Grid.SetRow(csv, 1);
        cv.Children.Add(csv);
        _h.WbShelfArea = csv;
        Grid.SetColumn(cv, 1);
        g.Children.Add(cv);
        box.Child = g;
        zone.Children.Add(box);
        return zone;
    }
}
