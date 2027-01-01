using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

/// <summary>v177-wbchrome: 工作台顶栏与壳骨架（小按钮/工作台菜单/EnsureWorkbench/BuildWbTopBar），L4，壳字段经 IWorkbenchChromeHost 读写。</summary>
sealed class WorkbenchChromeController
{
    readonly IWorkbenchChromeHost _h;
    Border _wbDock;
    Border _dockGameBtn;
    TextBlock _dockGameGlyph;
    bool? _dockInline;
    TextBlock _wbSearchHint;

    internal WorkbenchChromeController(IWorkbenchChromeHost h) { _h = h; }

    // ================= v229: 顶栏全局工具坞 =================

    bool GameOn()
    {
        try { return _h.App != null && _h.App.S != null && _h.App.S.GameMode; }
        catch (Exception __ex) { Log.Swallow(__ex); return false; }
    }

    internal void RefreshDockGame()
    {
        if (_dockGameBtn == null) return;
        bool on = GameOn();
        _dockGameBtn.Background = on ? UiTheme.AccentTint : Brushes.Transparent;
        if (_dockGameGlyph != null) _dockGameGlyph.Foreground = on ? UiTheme.AccentText : UiTheme.Text2;
        _dockGameBtn.ToolTip = on ? "游戏/影音模式 · 已开启" : "游戏/影音模式";
    }

    internal void SetToolDockInline(bool inlineMode)
    {
        if (_wbDock != null)
            _wbDock.Visibility = inlineMode ? Visibility.Visible : Visibility.Collapsed;
        if (_dockInline.HasValue && _dockInline.Value != inlineMode)
            Log.Write("wb dock " + (inlineMode ? "inline" : "folded"));
        _dockInline = inlineMode;
        RefreshDockGame();
    }

    void ToggleGameMode()
    {
        try
        {
            if (_h.App == null || _h.App.S == null) return;
            _h.App.S.GameMode = !_h.App.S.GameMode;
            _h.App.S.Save();
            _h.App.ApplyGameMode();
            RefreshDockGame();
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

    void OpenShelfFolder()
    {
        try { if (_h.App != null && _h.App.S != null) ShellOpen.OpenPath(_h.App.S.ShelfPath); }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

    Border WbDockButton(string tip, string glyph, Action act, bool gameButton)
    {
        Border b = new Border
        {
            Width = 32, Height = 32, CornerRadius = new CornerRadius(Ui.RCtrl), Background = Brushes.Transparent,
            Cursor = Cursors.Hand, ToolTip = tip, Focusable = true, FocusVisualStyle = Ui.FocusRingStyle(),
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(1, 0, 1, 0)
        };
        TextBlock g = Ui.Md(glyph, 16, UiTheme.Text2);
        g.HorizontalAlignment = HorizontalAlignment.Center;
        g.VerticalAlignment = VerticalAlignment.Center;
        b.Child = g;
        b.Tag = g;
        b.MouseEnter += delegate
        {
            if (gameButton && GameOn()) return;
            b.Background = UiTheme.HoverBg;
            g.Foreground = UiTheme.Text1;
        };
        b.MouseLeave += delegate
        {
            if (gameButton) { RefreshDockGame(); return; }
            b.Background = Brushes.Transparent;
            g.Foreground = UiTheme.Text2;
        };
        b.MouseLeftButtonUp += delegate
        {
            _h.Grace(2500);
            if (act != null) { try { act(); } catch (Exception __ex) { Log.Swallow(__ex); } }
        };
        b.KeyDown += delegate(object s, KeyEventArgs ke)
        {
            if (ke.Key == Key.Enter || ke.Key == Key.Space)
            {
                ke.Handled = true;
                if (act != null) { try { act(); } catch (Exception __ex) { Log.Swallow(__ex); } }
            }
        };
        Ui.PressFx(b);
        return b;
    }

    string Shortcut(string id)
    {
        try
        {
            IDrawerHost a = _h.App;
            return a != null && a.S != null ? a.S.GetShortcut(id) : KeyMap.DefaultOf(id);
        }
        catch (Exception __ex) { Log.Swallow(__ex); return KeyMap.DefaultOf(id); }
    }


    internal Border WbSmallButton(string text, Action act, string tip)
    {
        Border b = new Border();
        b.CornerRadius = new CornerRadius(Ui.RCtrl);
        bool accent = !string.IsNullOrEmpty(text) && text.StartsWith("\uFF0B", StringComparison.Ordinal);
        b.Background = accent ? UiTheme.AccentTint : Brushes.Transparent;
        b.BorderBrush = Brushes.Transparent;
        b.BorderThickness = new Thickness(0);
        b.Padding = accent ? new Thickness(9, 4, 9, 4) : new Thickness(8, 4, 8, 4);
        b.Cursor = Cursors.Hand;
        b.Tag = "wbBtn";
        b.ToolTip = tip;
        TextBlock t = Ui.Txt(text, Ui.FsLabel, accent ? UiTheme.AccentText : UiTheme.Text1, accent ? FontWeights.SemiBold : FontWeights.Normal);
        t.VerticalAlignment = VerticalAlignment.Center;
        b.Child = t;
        b.MouseEnter += delegate { b.Background = accent ? UiTheme.AccentTintStrong : UiTheme.HoverBg; };
        b.MouseLeave += delegate { b.Background = accent ? UiTheme.AccentTint : Brushes.Transparent; };
        b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
        b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
        {
            e.Handled = true;
            _h.Grace(3000);
            if (act != null)
            {
                try { act(); }
                catch (Exception __ex) { Log.Swallow(__ex); }
            }
        };
        Ui.PressFx(b);
        return b;
    }

    internal void OpenWbMenu(ContextMenu m)
    {
        if (m == null) return;
        FrameworkElement anchor = _h.WbBar;
        if (anchor == null) anchor = _h.WbRoot;
        if (anchor == null) return;
        try
        {
            Point p = anchor.PointToScreen(new Point(anchor.ActualWidth / 2.0, 0));
            _h.FlyCheckBottom = true;
            _h.OpenFlyout(m, new Point(p.X, p.Y - 8));
            _h.Grace(8000);
        }
        catch (Exception ex) { Log.Write("wb menu fail " + ex.Message); }
    }

    internal void OpenWbMenuAt(ContextMenu m, FrameworkElement anchor)
    {
        if (m == null || anchor == null) return;
        try
        {
            Point p = anchor.PointToScreen(new Point(0, anchor.ActualHeight + 2));
            _h.FlyCheckBottom = false;
            _h.OpenFlyout(m, p);
            _h.Grace(8000);
        }
        catch (Exception ex) { Log.Write("wb menu fail " + ex.Message); }
    }

    // ================= 工作台：v132 壳 =================

    internal void EnsureWorkbench()
    {
        if (_h.WbRoot != null || _h.RootGrid == null) return;
        _h.WbRoot = new Grid();
        _h.WbRoot.Background = Brushes.Transparent;
        _h.WbRoot.Visibility = Visibility.Collapsed;
        Grid.SetRowSpan(_h.WbRoot, 6);
        Panel.SetZIndex(_h.WbRoot, 200);
        _h.WbRoot.Margin = new Thickness(-20, -16, -20, -10);
        _h.WbRoot.RowDefinitions.Add(new RowDefinition { Height = new GridLength(WbLayout.TopH) });
        _h.WbRoot.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _h.WbRoot.RowDefinitions.Add(new RowDefinition { Height = new GridLength(WbLayout.FootH) });
        _h.WbRoot.MouseMove += _h.WbRootMouseMove;
        _h.WbRoot.MouseLeftButtonUp += _h.WbRootMouseUp;
        _h.WbRoot.MouseLeftButtonDown += _h.WbRootMouseDown;
        _h.WbRoot.PreviewMouseLeftButtonDown += _h.WbRootPreviewDown;
        // v220-wbscroll: 框选/拖动时滚轮滚动
        _h.WbRoot.PreviewMouseWheel += _h.WbRootPreviewWheel;
        _h.WbRoot.SizeChanged += delegate
        {
            if (_h.WbOpen && !_h.WbTweening && !_h.WbApplyingLayout)
            {
                _h.WbW = _h.WbRoot.ActualWidth;
                _h.ApplyWbLayout();
            }
        };

        _h.AddWorkbenchZoneGlow(_h.WbRoot);

        BuildWbTopBar();
        _h.BuildWbBody();
        _h.BuildWbNarrow();
        _h.BuildWbFoot();
        _h.RootGrid.Children.Add(_h.WbRoot);
        _h.UpdateWbBar();
    }

    void BuildWbTopBar()
    {
        _h.WbTopBar = new Border();
        _h.WbTopBar.Tag = "wbTop";
        _h.WbTopBar.Background = Brushes.Transparent;
        _h.WbTopBar.Padding = new Thickness(16, 0, 12, 0);
        Grid tg = new Grid();
        tg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        tg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        tg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        // 品牌印记 + 字标 + 副标
        StackPanel brand = new StackPanel();
        brand.Orientation = Orientation.Horizontal;
        brand.VerticalAlignment = VerticalAlignment.Center;
        Border mark = new Border();
        mark.Width = 28;
        mark.Height = 28;
        mark.CornerRadius = new CornerRadius(Ui.RSm);
        mark.Background = UiTheme.Accent;
        mark.Margin = new Thickness(0, 0, 8, 0);
        mark.ToolTip = "DeskDrawer 2.0";
        StackPanel bars = new StackPanel();
        bars.Orientation = Orientation.Vertical;
        bars.HorizontalAlignment = HorizontalAlignment.Center;
        bars.VerticalAlignment = VerticalAlignment.Center;
        double[] bw = new double[] { 14, 9, 14 };
        for (int i = 0; i < bw.Length; i++)
        {
            Border bar = new Border();
            bar.Width = bw[i];
            bar.Height = 2;
            bar.CornerRadius = new CornerRadius(1);
            bar.Background = UiTheme.OnAccent;
            bar.HorizontalAlignment = HorizontalAlignment.Center;
            bar.Margin = new Thickness(0, 0, 0, i == bw.Length - 1 ? 0 : 3);
            bars.Children.Add(bar);
        }
        mark.Child = bars;
        brand.Children.Add(mark);
        TextBlock wt = Ui.Txt("DeskDrawer", Ui.FsWordmark, UiTheme.Text1, FontWeights.SemiBold);
        wt.VerticalAlignment = VerticalAlignment.Center;
        brand.Children.Add(wt);
        Border subPill = new Border();
        subPill.CornerRadius = new CornerRadius(Ui.RRow);
        subPill.Background = UiTheme.AccentTint;
        subPill.Padding = new Thickness(8, 2, 8, 2);
        subPill.VerticalAlignment = VerticalAlignment.Center;
        subPill.Margin = new Thickness(8, 0, 0, 0);
        TextBlock sub = Ui.Txt("工作台", Ui.FsCaption, UiTheme.AccentText, FontWeights.SemiBold);
        sub.VerticalAlignment = VerticalAlignment.Center;
        subPill.Child = sub;
        brand.Children.Add(subPill);
        Grid.SetColumn(brand, 0);
        tg.Children.Add(brand);

        // 全局搜索（Ctrl F）
        Border sb = new Border();
        sb.Height = 38;
        sb.Width = 360;
        sb.MaxWidth = 420;
        sb.CornerRadius = new CornerRadius(Ui.RCard);
        sb.Background = UiTheme.Bg1;
        sb.BorderBrush = UiTheme.Stroke;
        sb.BorderThickness = new Thickness(1);
        sb.VerticalAlignment = VerticalAlignment.Center;
        sb.HorizontalAlignment = HorizontalAlignment.Center;
        sb.Margin = new Thickness(24, 0, 16, 0);
        sb.ToolTip = "搜索工作台全部应用 / 文件 / 收纳盒内容（" + KeyMap.Display(Shortcut(KeyMap.Search)) + "）";
        Grid sgg = new Grid();
        sgg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        sgg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        sgg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        TextBlock sIcon = Ui.Icon("\uE721", 14, UiTheme.Text3);
        sIcon.VerticalAlignment = VerticalAlignment.Center;
        sIcon.Margin = new Thickness(10, 0, 6, 0);
        Grid.SetColumn(sIcon, 0);
        sgg.Children.Add(sIcon);
        _h.WbSearchBox = new TextBox();
        _h.WbSearchBox.Background = Brushes.Transparent;
        _h.WbSearchBox.BorderThickness = new Thickness(0);
        _h.WbSearchBox.Foreground = UiTheme.Text1;
        _h.WbSearchBox.CaretBrush = UiTheme.Text1;
        _h.WbSearchBox.FontSize = Ui.FsBodyS;
        _h.WbSearchBox.Padding = new Thickness(0);
        _h.WbSearchBox.VerticalContentAlignment = VerticalAlignment.Center;
        Grid searchCell = new Grid();
        _wbSearchHint = Ui.Txt("搜索应用、文件或收纳盒", Ui.FsBodyS, UiTheme.Text3, FontWeights.Normal);
        _wbSearchHint.VerticalAlignment = VerticalAlignment.Center;
        _wbSearchHint.IsHitTestVisible = false;
        _wbSearchHint.Visibility = Visibility.Visible;
        searchCell.Children.Add(_h.WbSearchBox);
        searchCell.Children.Add(_wbSearchHint);
        _h.WbSearchBox.TextChanged += delegate
        {
            UpdateWbSearchHint();
            if (_h.WbOpen && !_h.WbApplyingLayout) _h.WbScheduleSearch();
        };
        Grid.SetColumn(searchCell, 1);
        sgg.Children.Add(searchCell);
        Border kb = new Border();
        kb.CornerRadius = new CornerRadius(Ui.RXs);
        kb.Background = UiTheme.Bg2;
        kb.BorderBrush = UiTheme.Stroke;
        kb.BorderThickness = new Thickness(1);
        kb.Padding = new Thickness(5, 1, 5, 1);
        kb.Margin = new Thickness(0, 0, 8, 0);
        kb.VerticalAlignment = VerticalAlignment.Center;
        TextBlock kbt = Ui.Txt(KeyMap.Display(Shortcut(KeyMap.Search)), Ui.FsCaption, UiTheme.Text3, FontWeights.Normal);
        kb.Child = kbt;
        Grid.SetColumn(kb, 2);
        sgg.Children.Add(kb);
        sb.Child = sgg;
        Grid.SetColumn(sb, 1);
        tg.Children.Add(sb);

        // 右侧：视图工具（筛选 / 排序 / 布局）| 全局工具坞 | 固定 / 更多 / 关闭
        StackPanel tools = new StackPanel();
        tools.Orientation = Orientation.Horizontal;
        tools.VerticalAlignment = VerticalAlignment.Center;
        _h.WbFilterBtn = _h.TopHeaderButton("筛选", "\uE71C", delegate { _h.OpenFilterMenuFrom(_h.WbFilterBtn); });
        _h.WbFilterBtn.CornerRadius = new CornerRadius(Ui.RCtrl);
        _h.WbFilterGlyph = _h.WbFilterBtn.Tag as TextBlock;
        tools.Children.Add(_h.WbFilterBtn);
        _h.WbSortBtn = _h.TopHeaderButton("排序（应用 / 文件画布）", "\uE8CB", delegate { _h.OpenWbSortMenu(_h.WbSortBtn); });
        _h.WbSortBtn.CornerRadius = new CornerRadius(Ui.RCtrl);
        tools.Children.Add(_h.WbSortBtn);
        _h.WbLayoutBtn = WbSmallButton("布局", delegate { _h.OpenWbLayoutMenu(_h.WbLayoutBtn); }, "新建画布 / 收纳盒，展开或折叠全部画布");
        _h.WbLayoutBtn.Margin = new Thickness(4, 0, 8, 0);
        _h.WbLayoutBtn.VerticalAlignment = VerticalAlignment.Center;
        tools.Children.Add(_h.WbLayoutBtn);

        // v229: 全局工具坞（5 个图标：设置中心 / 活动时间线 / 打开收纳夹 / 游戏·影音模式 / 刷新）
        Border dock = new Border();
        dock.CornerRadius = new CornerRadius(Ui.RCtrl);
        dock.Background = Brushes.Transparent;
        dock.BorderBrush = Brushes.Transparent;
        dock.BorderThickness = new Thickness(0);
        dock.Padding = new Thickness(0);
        dock.VerticalAlignment = VerticalAlignment.Center;
        dock.Margin = new Thickness(2, 0, 4, 0);
        StackPanel dockSp = new StackPanel();
        dockSp.Orientation = Orientation.Horizontal;
        dockSp.VerticalAlignment = VerticalAlignment.Center;
        dockSp.Children.Add(WbDockButton("设置中心", "\uE713", delegate { _h.OpenSettingsCenter(); }, false));
        dockSp.Children.Add(WbDockButton("活动时间线", "\uE81C", delegate { _h.OpenActivityCenter(); }, false));
        dockSp.Children.Add(WbDockButton("打开收纳夹", "\uE838", OpenShelfFolder, false));
        _dockGameBtn = WbDockButton("游戏/影音模式", "\uE7FC", ToggleGameMode, true);
        _dockGameGlyph = _dockGameBtn.Tag as TextBlock;
        dockSp.Children.Add(_dockGameBtn);
        dockSp.Children.Add(WbDockButton("刷新", "\uE72C", delegate { _h.Refresh(); }, false));
        dock.Child = dockSp;
        _wbDock = dock;
        tools.Children.Add(dock);
        RefreshDockGame();

        Border wbPin = _h.MakePinHeaderButton();
        wbPin.Margin = new Thickness(0, 0, 0, 0);
        tools.Children.Add(wbPin);
        _h.WbMoreBtn = _h.TopHeaderButton("更多（工作台选项）", "\uE712", delegate { _h.OpenTopMoreMenu(_h.WbMoreBtn); });
        _h.WbMoreBtn.CornerRadius = new CornerRadius(Ui.RCtrl);
        tools.Children.Add(_h.WbMoreBtn);
        _h.WbCloseBtn = _h.TopHeaderButton("关闭抽屉（Esc）", "\uE711", delegate { _h.CloseDrawer(); });
        _h.WbCloseBtn.CornerRadius = new CornerRadius(Ui.RCtrl);
        tools.Children.Add(_h.WbCloseBtn);
        Grid.SetColumn(tools, 2);
        tg.Children.Add(tools);

        _h.WbTopBar.Child = tg;
        Grid.SetRow(_h.WbTopBar, 0);
        Panel.SetZIndex(_h.WbTopBar, 2);
        _h.WbRoot.Children.Add(_h.WbTopBar);
        _h.UpdateWbFilterVisual();
    }

    internal void UpdateWbSearchHint()
    {
        if (_wbSearchHint == null || _h.WbSearchBox == null) return;
        _wbSearchHint.Visibility = string.IsNullOrEmpty(_h.WbSearchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
    }
}
