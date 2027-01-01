using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

/// <summary>v191-footerctl: 底栏构建（计数/范围点/视图与更多入口/收纳盒快捷条/全部收纳确认条/拖拽边缘光）与底栏菜单；L4，壳字段经 IFooterChromeHost 读写。</summary>
sealed class FooterChromeController
{
    readonly IFooterChromeHost _h;
    StackPanel _footWrap;
    Grid _footNormal;
    Border _actionDock;
    Border _dropDock;
    TextBlock _dropMain;
    TextBlock _dropSub;
    bool _actionDockVisible;
    bool _dropDockVisible;
    int _lastDockMode = -1;

    internal FooterChromeController(IFooterChromeHost h) { _h = h; }

    internal static int DockModeOf(bool drop, bool action, bool hasAction)
    {
        if (drop) return 2;
        if (action && hasAction) return 1;
        return 0;
    }

    void UpdateDockVisual()
    {
        if (_footWrap == null) return;
        int mode = DockModeOf(_dropDockVisible, _actionDockVisible, _actionDock != null);
        if (_footNormal != null) _footNormal.Visibility = mode == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (_actionDock != null) _actionDock.Visibility = mode == 1 ? Visibility.Visible : Visibility.Collapsed;
        if (_dropDock != null) _dropDock.Visibility = mode == 2 ? Visibility.Visible : Visibility.Collapsed;
        if (mode != _lastDockMode) { _lastDockMode = mode; Log.Write("footer dock mode=" + mode); }
    }

    internal void SyncActionDock(bool visible, Border bar)
    {
        if (_footWrap == null) return;
        if (bar != null && !ReferenceEquals(_actionDock, bar))
        {
            Panel old = bar.Parent as Panel;
            if (old != null) old.Children.Remove(bar);
            int idx = _footWrap.Children.IndexOf(_footNormal);
            if (idx >= 0) _footWrap.Children.Insert(idx, bar);
            else _footWrap.Children.Add(bar);
            _actionDock = bar;
        }
        _actionDockVisible = visible && _actionDock != null;
        UpdateDockVisual();
    }

    void EnsureDropDock()
    {
        if (_dropDock != null || _footWrap == null) return;
        Border bar = new Border();
        bar.CornerRadius = new CornerRadius(Ui.RCtrl);
        bar.Background = UiTheme.Bg2;
        bar.BorderBrush = UiTheme.Stroke;
        bar.BorderThickness = new Thickness(1);
        bar.Height = 40;
        bar.Margin = new Thickness(0, 6, 0, 0);
        bar.Padding = new Thickness(10, 0, 10, 0);
        bar.IsHitTestVisible = false;
        bar.Visibility = Visibility.Collapsed;
        Grid row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Border accent = new Border();
        accent.Width = 3;
        accent.CornerRadius = new CornerRadius(1.5);
        accent.Background = UiTheme.Accent;
        accent.Margin = new Thickness(0, 0, 9, 0);
        accent.VerticalAlignment = VerticalAlignment.Stretch;
        row.Children.Add(accent);
        StackPanel sp = new StackPanel();
        sp.Orientation = Orientation.Horizontal;
        sp.VerticalAlignment = VerticalAlignment.Center;
        TextBlock main = Ui.Txt("", Ui.FsLabel, UiTheme.Text1, FontWeights.SemiBold);
        main.TextTrimming = TextTrimming.CharacterEllipsis;
        main.VerticalAlignment = VerticalAlignment.Center;
        TextBlock sub = Ui.Txt("", Ui.FsCaption, UiTheme.Text3, FontWeights.Normal);
        sub.Margin = new Thickness(8, 0, 0, 0);
        sub.TextTrimming = TextTrimming.CharacterEllipsis;
        sub.VerticalAlignment = VerticalAlignment.Center;
        sp.Children.Add(main);
        sp.Children.Add(sub);
        Grid.SetColumn(sp, 1);
        row.Children.Add(sp);
        bar.Child = row;
        int idx = _footWrap.Children.IndexOf(_footNormal);
        if (idx >= 0) _footWrap.Children.Insert(idx, bar);
        else _footWrap.Children.Add(bar);
        _dropMain = main;
        _dropSub = sub;
        _dropDock = bar;
    }

    internal void ShowDropDock(string main, string sub, bool recycle)
    {
        if (_footWrap == null) return;
        EnsureDropDock();
        if (_dropMain != null) _dropMain.Text = main ?? "";
        if (_dropSub != null) _dropSub.Text = sub ?? "";
        if (_dropDock != null) _dropDock.BorderBrush = recycle ? UiTheme.Danger : UiTheme.Stroke;
        _dropDockVisible = true;
        UpdateDockVisual();
    }

    internal void HideDropDock()
    {
        if (!_dropDockVisible) return;
        _dropDockVisible = false;
        UpdateDockVisual();
    }

    internal void BuildFooter(Grid grid)
    {
        // footer
        // v131 Shell v2: 底栏 40 高、顶部 hairline、左 6px 范围点 + 范围名 · 数量，右「网格 ▾」视图入口 + ⋯
        Grid foot = new Grid();
        foot.Height = 40;
        foot.Margin = new Thickness(0, 6, 0, 0);
        foot.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        foot.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Border hair = new Border();
        hair.Height = 1;
        hair.Background = UiTheme.Stroke;
        hair.VerticalAlignment = VerticalAlignment.Top;
        Grid.SetColumnSpan(hair, 2);
        foot.Children.Add(hair);
        _h.Count = Ui.Txt("全部应用 · 0 项", Ui.FsLabel, UiTheme.Text2, FontWeights.Normal);
        _h.Count.VerticalAlignment = VerticalAlignment.Center;
        _h.Count.TextTrimming = TextTrimming.CharacterEllipsis;
        // v72: 左侧状态区 = 项数（超长省略）；右侧只留排序/视图/更多
        Grid leftBar = new Grid();
        leftBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        leftBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        leftBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        leftBar.VerticalAlignment = VerticalAlignment.Center;
        _h.ScopeDot = new System.Windows.Shapes.Ellipse();
        _h.ScopeDot.Width = 6;
        _h.ScopeDot.Height = 6;
        _h.ScopeDot.Fill = UiTheme.Accent;
        _h.ScopeDot.Margin = new Thickness(0, 0, 7, 0);
        _h.ScopeDot.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(_h.ScopeDot, 0);
        leftBar.Children.Add(_h.ScopeDot);
        Grid.SetColumn(_h.Count, 1);
        leftBar.Children.Add(_h.Count);
        foot.Children.Add(leftBar);
        StackPanel links = new StackPanel();
        links.Orientation = Orientation.Horizontal;
        links.HorizontalAlignment = HorizontalAlignment.Right;
        links.VerticalAlignment = VerticalAlignment.Center;
        TextBlock vGlyph = Ui.Md(_h.ViewGlyphCode(), 14, UiTheme.Text2);
        vGlyph.Margin = new Thickness(0, 0, 5, 0);
        TextBlock vTxt = Ui.Txt(_h.ViewBtnLabel(), Ui.FsLabel, UiTheme.Text1, FontWeights.Medium);
        vTxt.MaxWidth = 120;
        vTxt.TextTrimming = TextTrimming.CharacterEllipsis;
        TextBlock vChev = new TextBlock();
        vChev.FontFamily = new FontFamily("Segoe Fluent Icons");
        vChev.FontSize = Ui.FsCaption;
        vChev.Text = "\uE70D";
        vChev.Foreground = UiTheme.Text3;
        vChev.VerticalAlignment = VerticalAlignment.Center;
        vChev.Margin = new Thickness(5, 0, 0, 0);
        StackPanel vSp = new StackPanel();
        vSp.Orientation = Orientation.Horizontal;
        vSp.VerticalAlignment = VerticalAlignment.Center;
        vSp.Children.Add(vGlyph);
        vSp.Children.Add(vTxt);
        vSp.Children.Add(vChev);
        Border vBtn = new Border();
        vBtn.Background = Brushes.Transparent;
        vBtn.BorderBrush = Brushes.Transparent;
        vBtn.BorderThickness = new Thickness(0);
        vBtn.CornerRadius = new CornerRadius(8);
        vBtn.Padding = new Thickness(8, 0, 6, 0);
        vBtn.Height = 28;   // v131: 视图入口 h28 r8
        vBtn.Cursor = Cursors.Hand;
        vBtn.Focusable = true;   // v131: 键盘路径（Tab 聚焦，Enter/Space 打开视图与排序菜单）
        vBtn.FocusVisualStyle = Ui.FocusRingStyle();
        vBtn.Child = vSp;
        vBtn.ToolTip = "视图与排序（网格 / 单行 / 双行 / 紧凑 + 名称 / 类型 / 大小 / 修改时间）";
        vBtn.MouseEnter += delegate { vBtn.Background = UiTheme.HoverBg; vTxt.Foreground = UiTheme.AccentText; vChev.Foreground = UiTheme.AccentText; vGlyph.Foreground = UiTheme.AccentText; };
        vBtn.MouseLeave += delegate { vBtn.Background = Brushes.Transparent; vTxt.Foreground = UiTheme.Text1; vChev.Foreground = UiTheme.Text3; vGlyph.Foreground = UiTheme.Text2; };
        vBtn.MouseLeftButtonUp += delegate { Point vp = _h.ViewLink.PointToScreen(new Point(0, 0)); _h.FlyCheckBottom = true; _h.OpenViewBarMenu(new Point(vp.X, vp.Y - 8)); };
        vBtn.KeyDown += delegate(object s, KeyEventArgs ke) { if (ke.Key == Key.Enter || ke.Key == Key.Space) { Point vp = _h.ViewLink.PointToScreen(new Point(0, 0)); _h.FlyCheckBottom = true; _h.OpenViewBarMenu(new Point(vp.X, vp.Y - 8)); ke.Handled = true; } };
        _h.ViewLink = vBtn;
        _h.ViewLink.Margin = new Thickness(0, 0, 4, 0);
        _h.ViewBtnTxt = vTxt;
        _h.ViewGlyph = vGlyph;
        links.Children.Add(_h.ViewLink);
        _h.MoveAll = null;      // v74c：「全部收纳」移进「···」菜单，底栏不再常驻

        Border more = new Border();
        more.Background = Brushes.Transparent;
        more.BorderBrush = Brushes.Transparent;
        more.BorderThickness = new Thickness(0);
        more.CornerRadius = new CornerRadius(8);
        more.Width = 28;
        more.Height = 28;
        more.Cursor = Cursors.Hand;
        more.Focusable = true;   // v131: 键盘路径（Tab 聚焦，Enter/Space 打开「更多」菜单）
        more.FocusVisualStyle = Ui.FocusRingStyle();
        more.VerticalAlignment = VerticalAlignment.Center;
        TextBlock moreTxt = Ui.Md("\uE712", 14, UiTheme.Text2);
        moreTxt.HorizontalAlignment = HorizontalAlignment.Center;
        moreTxt.VerticalAlignment = VerticalAlignment.Center;
        more.Child = moreTxt;
        more.ToolTip = "更多：打开收纳夹 / 全部收纳… / 视图与排序 / 全选 / 清空选择 / 刷新";
        more.MouseEnter += delegate { more.Background = UiTheme.HoverBg; moreTxt.Foreground = UiTheme.Text1; };
        more.MouseLeave += delegate { more.Background = Brushes.Transparent; moreTxt.Foreground = UiTheme.Text2; };
        more.MouseLeftButtonUp += delegate
        {
            Point mp = more.PointToScreen(new Point(0, 0));
            _h.FlyCheckBottom = true;
            OpenMoreMenu(new Point(mp.X + 4, mp.Y - 6));
        };
        more.KeyDown += delegate(object s, KeyEventArgs ke) { if (ke.Key == Key.Enter || ke.Key == Key.Space) { Point mp = more.PointToScreen(new Point(0, 0)); _h.FlyCheckBottom = true; OpenMoreMenu(new Point(mp.X + 4, mp.Y - 6)); ke.Handled = true; } };
        _h.MoreLink = more;
        links.Children.Add(_h.MoreLink);
        foot.Children.Add(links);
        Grid.SetColumn(links, 1);

        // 收纳盒快捷条：左「全部收纳 / 桌面」固定，中间一堆盒子可横向滚动，右「＋ 新建收纳盒」固定
        // v247b: 三列统一顶对齐。横向滚动条出现时会占掉滚动视口底部高度，
        // 若两侧固定列仍垂直居中，就会比滚动列里的胶囊低一截（看起来“隆起”/错层）。
        _h.ShelfFixed = new StackPanel();
        _h.ShelfFixed.Orientation = Orientation.Horizontal;
        _h.ShelfFixed.VerticalAlignment = VerticalAlignment.Top;

        _h.ShelfBar = new StackPanel();
        _h.ShelfBar.Orientation = Orientation.Horizontal;
        _h.ShelfBar.VerticalAlignment = VerticalAlignment.Top;

        _h.ShelfTail = new StackPanel();
        _h.ShelfTail.Orientation = Orientation.Horizontal;
        _h.ShelfTail.VerticalAlignment = VerticalAlignment.Top;
        _h.ShelfTail.Margin = new Thickness(0, 0, 0, 0);

        ScrollViewer shelfScroll = new ScrollViewer();
        _h.ShelfScroll = shelfScroll;
        shelfScroll.FocusVisualStyle = null;   // v228: 不显示系统虚线焦点框
        shelfScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden;
        shelfScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
        Ui.DarkScrollBars(shelfScroll);
        ScrollFx.SetHideHorizontalBar(shelfScroll, true);
        shelfScroll.Margin = new Thickness(7, 0, 7, 0);
        shelfScroll.VerticalAlignment = VerticalAlignment.Top;
        shelfScroll.Content = _h.ShelfBar;

        Grid shelfRow = new Grid();
        _h.ShelfRow = shelfRow;
        shelfRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        shelfRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        shelfRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_h.ShelfFixed, 0);
        Grid.SetColumn(shelfScroll, 1);
        Grid.SetColumn(_h.ShelfTail, 2);
        shelfRow.Children.Add(_h.ShelfFixed);
        shelfRow.Children.Add(shelfScroll);
        shelfRow.Children.Add(_h.ShelfTail);
        foot.Margin = new Thickness(0, 6, 0, 0);   // v131: 底栏距上方 6（hairline 在底栏顶部）

        // v74c 确认条：全部收纳先确认再搬
        _h.ConfirmBar = new Border();
        _h.ConfirmBar.Visibility = Visibility.Collapsed;
        _h.ConfirmBar.CornerRadius = new CornerRadius(Ui.RMd);
        _h.ConfirmBar.Background = Ui.Br(LegacyHex.XE61B2740);
        _h.ConfirmBar.BorderBrush = Ui.Br(LegacyHex.X4D7FB4FF);
        _h.ConfirmBar.BorderThickness = new Thickness(1);
        _h.ConfirmBar.Padding = new Thickness(10, 7, 8, 7);
        _h.ConfirmBar.Margin = new Thickness(0, 0, 0, 6);
        Grid cbRow = new Grid();
        cbRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        cbRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        cbRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _h.ConfirmTxt = Ui.Txt("", Ui.FsLabel, Ui.Br(LegacyHex.XDCE7F7), FontWeights.Normal);
        _h.ConfirmTxt.VerticalAlignment = VerticalAlignment.Center;
        _h.ConfirmTxt.TextTrimming = TextTrimming.CharacterEllipsis;
        cbRow.Children.Add(_h.ConfirmTxt);
        Border cbOk = FooterMiniButton("收纳", LegacyHex.X7FB4FF, delegate { _h.RunMoveAllConfirmed(); });
        Border cbNo = FooterMiniButton("取消", LegacyHex.X9FB0C8, delegate { _h.HideMoveAllConfirm(); });
        Grid.SetColumn(cbOk, 1);
        Grid.SetColumn(cbNo, 2);
        cbRow.Children.Add(cbOk);
        cbRow.Children.Add(cbNo);
        _h.ConfirmBar.Child = cbRow;

        _footWrap = new StackPanel();
        _footWrap.Margin = new Thickness(0, 0, 0, 0);
        _footNormal = foot;
        _actionDock = null;
        _dropDock = null;
        _dropMain = null;
        _dropSub = null;
        _actionDockVisible = false;
        _dropDockVisible = false;
        _footWrap.Children.Add(shelfRow);
        _footWrap.Children.Add(_h.ConfirmBar);
        _footWrap.Children.Add(foot);
        _h.BuildProgressPanel();
        Grid.SetRow(_footWrap, 5);
        grid.Children.Add(_footWrap);

        // 拖动时抽屉边缘发光（覆盖在最上层，不吃鼠标）
        _h.Glow = new Border();
        _h.Glow.CornerRadius = new CornerRadius(16);
        _h.Glow.BorderThickness = new Thickness(2);
        _h.Glow.BorderBrush = Ui.Br(LegacyHex.X7FB4FF);
        _h.Glow.Opacity = 0;
        _h.Glow.IsHitTestVisible = false;
        _h.Glow.Visibility = Visibility.Collapsed;
        _h.Glow.Margin = new Thickness(-9);
        Grid.SetRow(_h.Glow, 0);
        Grid.SetRowSpan(_h.Glow, 5);
        grid.Children.Add(_h.Glow);
    }

    internal Border FooterMiniButton(string text, string color, Action onClick)
    {
        Border b = new Border();
        b.CornerRadius = new CornerRadius(Ui.RSm);
        b.Background = Ui.Br(LegacyHex.X22FFFFFF);
        b.Padding = new Thickness(10, 3, 10, 3);
        b.Margin = new Thickness(8, 0, 0, 0);
        b.Cursor = Cursors.Hand;
        b.VerticalAlignment = VerticalAlignment.Center;
        TextBlock t = Ui.Txt(text, Ui.FsLabel, Ui.Br(color), FontWeights.Normal);
        t.HorizontalAlignment = HorizontalAlignment.Center;
        b.Child = t;
        b.MouseEnter += delegate { b.Background = Ui.Br(LegacyHex.X33FFFFFF); t.Foreground = Ui.Br(LegacyHex.XFFFFFF); };
        b.MouseLeave += delegate { b.Background = Ui.Br(LegacyHex.X22FFFFFF); t.Foreground = Ui.Br(color); };
        b.MouseLeftButtonUp += delegate { onClick(); };
        Ui.PressFx(b);
        return b;
    }

    internal void OpenTopMoreMenu(Border anchor)
    {
        if (anchor == null) return;
        ContextMenu cm = Ui.NewMenu();
        if (!_h.WbOpen)
        {
            _h.AddMenuIcon(cm, "设置中心", "\uE713", delegate { _h.OpenSettingsCenter(); });
            _h.AddMenuIcon(cm, "活动时间线", "\uE81C", delegate { _h.OpenActivityCenter(); });
            cm.Items.Add(new Separator());
            _h.AddMenuIcon(cm, "打开收纳夹", "\uE838", delegate { ShellOpen.OpenPath(_h.App.S.ShelfPath); });
            _h.AddMenuIcon(cm, "全部收纳…", "\uE8B7", delegate { _h.ShowMoveAllConfirm(); });
            _h.AddMenuIcon(cm, "游戏/影音模式", "\uE7FC", delegate { if (_h.App == null || _h.App.S == null) return; _h.App.S.GameMode = !_h.App.S.GameMode; _h.App.S.Save(); _h.App.ApplyGameMode(); });
            cm.Items.Add(new Separator());
            _h.AddMenuIcon(cm, "全选", "\uE8B3", delegate { _h.SelectAllItems(); });
            _h.AddMenuIcon(cm, "清空选择", "\uE894", delegate { _h.ClearSelection(); });
            _h.AddMenuIcon(cm, "刷新", "\uE72C", delegate { _h.Refresh(); });
        }
        else
        {
            // v229: 工作台常态工具都在顶栏工具坞/底栏；窄屏工具坞折进「⋯」
            if (!_h.WbDockInline)
            {
                _h.AddMenuIcon(cm, "设置中心", "\uE713", delegate { _h.OpenSettingsCenter(); });
                _h.AddMenuIcon(cm, "活动时间线", "\uE81C", delegate { _h.OpenActivityCenter(); });
                _h.AddMenuIcon(cm, "打开收纳夹", "\uE838", delegate { ShellOpen.OpenPath(_h.App.S.ShelfPath); });
                _h.AddMenuIcon(cm, "游戏/影音模式", "\uE7FC", delegate { if (_h.App == null || _h.App.S == null) return; _h.App.S.GameMode = !_h.App.S.GameMode; _h.App.S.Save(); _h.App.ApplyGameMode(); });
                _h.AddMenuIcon(cm, "刷新", "\uE72C", delegate { _h.Refresh(); });
                cm.Items.Add(new Separator());
            }
            _h.AddMenuIcon(cm, "回到标准抽屉", "\uE7C4", delegate { _h.ExitWorkbench(); });
        }
        _h.Grace(2500);
        Point ap = anchor.PointToScreen(new Point(0, 0));
        _h.FlyCheckRight = true;
        _h.OpenFlyout(cm, new Point(ap.X + anchor.ActualWidth, ap.Y + anchor.ActualHeight + 6));
    }

    internal void OpenMoreMenu(Point at)
    {
        ContextMenu m = Ui.NewMenu();
        _h.AddMenuItem(m, "打开收纳夹", delegate { ShellOpen.OpenPath(_h.App.S.ShelfPath); });
        _h.AddMenuItem(m, "全部收纳…", delegate { _h.ShowMoveAllConfirm(); });
        _h.AddMenuItem(m, "视图与排序…", delegate
        {
            Point vp = _h.ViewLink.PointToScreen(new Point(0, 0));
            _h.FlyCheckBottom = true;
            _h.OpenViewBarMenu(new Point(vp.X, vp.Y - 8));
        });
        // v142: 新建画布/工作台入口只留在工作台内与顶栏「工作台」按钮
        m.Items.Add(new Separator());
        _h.AddMenuItem(m, "全选", delegate { _h.SelectAllItems(); }, KeyMap.Display(_h.App != null && _h.App.S != null ? _h.App.S.GetShortcut(KeyMap.SelectAll) : KeyMap.DefaultOf(KeyMap.SelectAll)));
        _h.AddMenuItem(m, "清空选择", delegate { _h.ClearSelection(); }, "Esc");
        _h.AddMenuItem(m, "刷新", delegate { _h.Refresh(); }, "F5");
        _h.Grace(2500);
        _h.OpenFlyout(m, at);
    }
}
