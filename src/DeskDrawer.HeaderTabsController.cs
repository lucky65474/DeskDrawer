using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

/// <summary>v188-headertabsctl: 顶栏（品牌 mark/字标、工作台入口、固定按钮、更多/关闭）与页签行（三页签、＋画布、活动滑块容器）构建；L4，壳字段经 IHeaderTabsHost 读写。</summary>
sealed class HeaderTabsController
{
    readonly IHeaderTabsHost _h;
    internal const double TabHoverScale = 1.05;
    const double TabSpringLeadOmega = 26.0;
    const double TabSpringLeadZeta = 0.80;
    const double TabSpringTrailOmega = 20.5;
    const double TabSpringTrailZeta = 0.79;
    bool _pillSpringOn;
    bool _pillLeadRight;
    double _pillL, _pillR, _pillVL, _pillVR, _pillTL, _pillTR, _pillMaxStretch, _pillLastSec;
    int _pillTargetIndex;
    Stopwatch _pillClock = new Stopwatch();
    EventHandler _pillFrameHandler;

    internal HeaderTabsController(IHeaderTabsHost h) { _h = h; }

    /// <summary>v131 Shell v2: 顶栏 7 个入口 → 3 个（品牌印章 + DeskDrawer 字标 | 「工作台」带字主按钮 + ⋯ 更多 + × 关闭）</summary>
    internal void BuildHeader(Grid grid)
    {
        Grid header = new Grid();
        header.Height = 40;
        header.Background = Brushes.Transparent;
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        StackPanel left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        Border mark = new Border
        {
            Width = 28, Height = 28, CornerRadius = new CornerRadius(Ui.RSm),
            Background = UiTheme.Accent, Margin = new Thickness(0, 0, 8, 0),
            ToolTip = "DeskDrawer 2.0"
        };
        Grid mg = new Grid();
        mg.Width = 14; mg.Height = 12;
        mg.HorizontalAlignment = HorizontalAlignment.Center; mg.VerticalAlignment = VerticalAlignment.Center;
        Border l1 = new Border { Width = 14, Height = 2, CornerRadius = new CornerRadius(1), Background = UiTheme.OnAccent, VerticalAlignment = VerticalAlignment.Top };
        Border l2 = new Border { Width = 9, Height = 2, CornerRadius = new CornerRadius(1), Background = UiTheme.OnAccent, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left };
        Border l3 = new Border { Width = 14, Height = 2, CornerRadius = new CornerRadius(1), Background = UiTheme.OnAccent, VerticalAlignment = VerticalAlignment.Bottom };
        mg.Children.Add(l1); mg.Children.Add(l2); mg.Children.Add(l3);
        mark.Child = mg;
        left.Children.Add(mark);
        TextBlock title = Ui.Txt("DeskDrawer", Ui.FsWordmark, UiTheme.Text1, FontWeights.SemiBold);
        title.VerticalAlignment = VerticalAlignment.Center;
        left.Children.Add(title);
        Grid.SetColumn(left, 0);
        header.Children.Add(left);

        StackPanel tools = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        // v1.0.1: 页头状态徽标——影音模式（仅开启时显示）与已开启托盘功能数（悬停看清单）
        Border gb = new Border
        {
            Height = 26, CornerRadius = new CornerRadius(Ui.RPill), Padding = new Thickness(8, 0, 8, 0),
            Background = UiTheme.AccentTint, BorderBrush = UiTheme.Accent, BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0),
            Visibility = Visibility.Collapsed
        };
        StackPanel gbSp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        TextBlock gbIc = Ui.Md("\uE7FC", 11, UiTheme.AccentText);
        gbIc.VerticalAlignment = VerticalAlignment.Center;
        gbIc.Margin = new Thickness(0, 0, 4, 0);
        gbSp.Children.Add(gbIc);
        TextBlock gbTx = Ui.Txt("影音", Ui.FsCaption, UiTheme.AccentText, FontWeights.SemiBold);
        gbTx.VerticalAlignment = VerticalAlignment.Center;
        gbSp.Children.Add(gbTx);
        gb.Child = gbSp;
        _h.GameBtn = gb;
        _h.GameText = gbTx;
        tools.Children.Add(gb);

        Border sb = new Border
        {
            Height = 26, Padding = new Thickness(6, 0, 6, 0),
            Background = Brushes.Transparent, BorderThickness = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 2, 0),
            Visibility = Visibility.Collapsed
        };
        StackPanel sbSp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        TextBlock sbTx = Ui.Txt("已启 0 项", Ui.FsCaption, UiTheme.Text3, FontWeights.Normal);
        sbTx.VerticalAlignment = VerticalAlignment.Center;
        sbSp.Children.Add(sbTx);
        sb.Child = sbSp;
        _h.StatusBtn = sb;
        _h.StatusText = sbTx;
        tools.Children.Add(sb);

        // 工作台：顶栏唯一带字主入口（accentTint 底 + accent 1px 边）；底栏「网格 ▾」是内容排布，两者不同
        Border wb = new Border();
        wb.Height = 32;
        wb.CornerRadius = new CornerRadius(Ui.RCtrl);
        wb.Background = UiTheme.AccentTint;
        wb.BorderBrush = UiTheme.Accent;
        wb.BorderThickness = new Thickness(1);
        wb.Padding = new Thickness(10, 0, 10, 0);
        wb.Cursor = Cursors.Hand;
        wb.Focusable = true;
        wb.FocusVisualStyle = Ui.FocusRingStyle();
        wb.VerticalAlignment = VerticalAlignment.Center;
        wb.ToolTip = "工作台：三画布布局（窗口级；双击空白也可进入）";
        StackPanel wbSp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        TextBlock wbGlyph = Ui.Md("\uE7C4", 14, UiTheme.AccentText);
        wbGlyph.VerticalAlignment = VerticalAlignment.Center;
        wbGlyph.Margin = new Thickness(0, 0, 6, 0);
        wbSp.Children.Add(wbGlyph);
        TextBlock wbTxt = Ui.Txt("工作台", Ui.FsBodyS, UiTheme.AccentText, FontWeights.SemiBold);
        wbTxt.VerticalAlignment = VerticalAlignment.Center;
        wbSp.Children.Add(wbTxt);
        wb.Child = wbSp;
        wb.MouseEnter += delegate { wb.Background = UiTheme.SelectedBg; };
        wb.MouseLeave += delegate { wb.Background = UiTheme.AccentTint; };
        wb.MouseLeftButtonUp += delegate { _h.ToggleWorkbench(); };
        wb.KeyDown += delegate(object s, KeyEventArgs ke) { if (ke.Key == Key.Enter || ke.Key == Key.Space) { _h.ToggleWorkbench(); ke.Handled = true; } };
        Ui.PressFx(wb);
        tools.Children.Add(wb);

        Border pinBtn = _h.MakePinHeaderButton();
        pinBtn.Margin = new Thickness(4, 0, 0, 0);
        tools.Children.Add(pinBtn);

        _h.TopMore = _h.TopHeaderButton("更多：设置中心 / 活动时间线 / 收纳与选择…", "\uE712", delegate { _h.OpenTopMoreMenu(_h.TopMore); });
        _h.TopMore.Margin = new Thickness(2, 0, 0, 0);
        tools.Children.Add(_h.TopMore);

        tools.Children.Add(_h.TopHeaderButton("关闭抽屉（Esc）", "\uE711", delegate { _h.CloseDrawer(); }));

        Grid.SetColumn(tools, 1);
        header.Children.Add(tools);
        Grid.SetRow(header, 0);
        grid.Children.Add(header);
        // v131: 顶栏不再有置顶 / 设置 / 游戏影音独立图标（置顶进 ⋯ 菜单、设置中心进 ⋯、游戏影音只在设置·行为与 ⋯）
        _h.PinBorder = null;
        _h.PinText = null;
        _h.ApplyPinVisual();
        _h.ApplyGameVisual();
    }

    /// <summary>v131 Shell v2: 页签行 42 高（16px 页签 + 计数药丸 + 2.5 DIP accent 下划线）；v215: 标准抽屉不再放「＋ 画布」入口（建画布/布局只在工作台）</summary>
    internal void BuildTabs(Grid grid)
    {
        Grid tabHost = new Grid();
        tabHost.Background = Brushes.Transparent;
        tabHost.Margin = new Thickness(0, 10, 0, 0);
        tabHost.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        tabHost.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        StackPanel tabs = new StackPanel { Orientation = Orientation.Horizontal, Background = Brushes.Transparent, VerticalAlignment = VerticalAlignment.Center };
        _h.TabStack = tabs;
        _h.TabApps = _h.MakeTab("应用", 0, _h.Tab == 0);
        _h.TabFiles = _h.MakeTab("文件", 1, _h.Tab == 1);
        _h.TabShelf = _h.MakeTab("收纳", 2, _h.Tab == 2);
        tabs.Children.Add(_h.TabApps);
        tabs.Children.Add(_h.TabFiles);
        tabs.Children.Add(_h.TabShelf);
        Grid.SetColumn(tabs, 0);
        tabHost.Children.Add(tabs);

        // v215: 标准抽屉不提供「＋ 画布」入口（建画布与画布布局只在工作台）

        _h.TabLayer = new Canvas { IsHitTestVisible = false };
        Grid.SetColumnSpan(_h.TabLayer, 2);
        tabHost.Children.Add(_h.TabLayer);
        _h.TabPill = new Border
        {
            Height = 2.5, CornerRadius = new CornerRadius(1.25), Background = UiTheme.Accent, Visibility = Visibility.Collapsed
        };
        _h.TabLayer.Children.Add(_h.TabPill);
        tabHost.Loaded += delegate { _h.MoveTabPill(_h.Tab, false); };
        Grid.SetRow(tabHost, 1);
        grid.Children.Add(tabHost);
    }

internal Border MakeTab(string text, int index, bool active)
    {
        // v131 Shell v2: 页签 16/24 Semibold + 计数 11（活动计数在 accentTint 药丸里），高 42
        TextBlock t = new TextBlock();
        t.FontSize = Ui.FsSection;
        t.Foreground = active ? UiTheme.Text1 : UiTheme.Text2;
        t.FontWeight = FontWeights.SemiBold;   // v107: fixed weight (color + underline carry the active state, no tab width shift)
        t.VerticalAlignment = VerticalAlignment.Center;
        t.TextTrimming = TextTrimming.CharacterEllipsis;
        System.Windows.Documents.Typography.SetNumeralAlignment(t, global::System.Windows.FontNumeralAlignment.Tabular);
        TextOptions.SetTextFormattingMode(t, TextFormattingMode.Display);

        StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        sp.RenderTransformOrigin = new Point(0.5, 0.5);
        sp.RenderTransform = new ScaleTransform(1, 1);
        sp.Children.Add(t);

        TextBlock num = Ui.Txt("0", Ui.FsCaption, active ? UiTheme.AccentText : UiTheme.Text3, FontWeights.SemiBold);
        num.VerticalAlignment = VerticalAlignment.Center;
        Border pill = new Border();
        pill.CornerRadius = new CornerRadius(Ui.RPill);
        pill.Height = 18;
        pill.Padding = new Thickness(6, 0, 6, 0);
        pill.Margin = new Thickness(6, 0, 0, 0);
        pill.Background = active ? UiTheme.AccentTint : Brushes.Transparent;
        pill.VerticalAlignment = VerticalAlignment.Center;
        pill.Child = num;
        sp.Children.Add(pill);

        if (index == 0) { _h.TabAppsNum = num; _h.TabAppsPill = pill; _h.TabAppsTxt = t; }
        else if (index == 1) { _h.TabFilesNum = num; _h.TabFilesPill = pill; _h.TabFilesTxt = t; }
        else { _h.TabShelfNum = num; _h.TabShelfPill = pill; _h.TabShelfTxt = t; }

        Border b = new Border();
        b.Height = 42;
        b.CornerRadius = new CornerRadius(Ui.RCtrl);
        b.Padding = new Thickness(2, 0, 2, 0);
        b.Margin = new Thickness(0, 0, 24, 0);
        b.Background = Brushes.Transparent;
        b.Cursor = Cursors.Hand;
        b.Focusable = true;
        b.FocusVisualStyle = Ui.FocusRingStyle();
        b.Child = sp;
        t.Text = text;
        b.Tag = t;
        int ii = index;
        b.MouseEnter += delegate { if (_h.Tab != ii) SetTabScale(b, TabHoverScale, true); };
        b.MouseLeave += delegate { SetTabScale(b, 1.0, true); };
        b.MouseLeftButtonUp += delegate { _h.SetTab(ii); };
        b.KeyDown += delegate(object s, KeyEventArgs ke) { if (ke.Key == Key.Enter || ke.Key == Key.Space) { _h.SetTab(ii); ke.Handled = true; } };
        Ui.PressFx(b);
        return b;
    }
internal Border LinkButton(string text, Action act)
    {
        TextBlock t = Ui.Txt(text, Ui.FsCaption, Ui.Br(LegacyHex.X8FB4FF), FontWeights.Normal);
        Border b = new Border();
        b.Background = Brushes.Transparent;
        b.Cursor = Cursors.Hand;
        b.Child = t;
        b.MouseEnter += delegate { t.Foreground = Ui.Br(LegacyHex.XC6DAFF); };
        b.MouseLeave += delegate { t.Foreground = Ui.Br(LegacyHex.X8FB4FF); };
        b.MouseLeftButtonUp += delegate { act(); };
        Ui.PressFx(b);
        return b;
    }
    internal static bool TabHoverScales(bool active, bool hovered)
    {
        return hovered && !active;
    }

    internal static double TabHoverScaleFor(bool active, bool hovered)
    {
        return TabHoverScales(active, hovered) ? TabHoverScale : 1.0;
    }

    // v247: leading edge leads, trailing edge lags — the underline stretches slightly while travelling and settles with a soft bounce.
    internal static void AdvanceSpring(ref double x, ref double v, double target, double omega, double zeta, double seconds)
    {
        if (seconds <= 0) return;
        int steps = (int)Math.Ceiling(seconds / (1.0 / 240.0));
        if (steps < 1) steps = 1;
        if (steps > 24) steps = 24;
        double h = seconds / steps;
        for (int i = 0; i < steps; i++)
        {
            double acc = omega * omega * (target - x) - 2.0 * zeta * omega * v;
            v += acc * h;
            x += v * h;
        }
    }

    void SetTabScale(Border b, double target, bool animate)
    {
        if (b == null) return;
        StackPanel sp = b.Child as StackPanel;
        if (sp == null) return;
        ScaleTransform st = sp.RenderTransform as ScaleTransform;
        if (st == null)
        {
            st = new ScaleTransform(1, 1);
            sp.RenderTransform = st;
            sp.RenderTransformOrigin = new Point(0.5, 0.5);
        }
        if (!animate || Fx.ReducedMotion || !SystemParameters.ClientAreaAnimation)
        {
            st.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            st.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            st.ScaleX = target;
            st.ScaleY = target;
            return;
        }
        DoubleAnimation ax = new DoubleAnimation(target, TimeSpan.FromMilliseconds(120));
        DoubleAnimation ay = new DoubleAnimation(target, TimeSpan.FromMilliseconds(120));
        QuadraticEase ez = new QuadraticEase { EasingMode = EasingMode.EaseOut };
        ax.EasingFunction = ez;
        ay.EasingFunction = ez;
        st.BeginAnimation(ScaleTransform.ScaleXProperty, ax);
        st.BeginAnimation(ScaleTransform.ScaleYProperty, ay);
    }

    void ApplyPill(double left, double right)
    {
        if (_h.TabPill == null) return;
        double w = right - left;
        if (w < 10.0) w = 10.0;
        Canvas.SetLeft(_h.TabPill, left);
        _h.TabPill.Width = w;
    }

    void StopPillSpring()
    {
        _pillSpringOn = false;
        _pillVL = 0;
        _pillVR = 0;
        if (_pillFrameHandler != null)
        {
            CompositionTarget.Rendering -= _pillFrameHandler;
            _pillFrameHandler = null;
        }
    }

    void PillSpringFrame(object sender, EventArgs e)
    {
        try
        {
            if (!_pillSpringOn || _h.TabPill == null)
            {
                StopPillSpring();
                return;
            }
            double now = _pillClock.Elapsed.TotalSeconds;
            double dt = now - _pillLastSec;
            _pillLastSec = now;
            if (dt <= 0) return;
            if (dt > 0.05) dt = 0.05;
            if (_pillLeadRight)
            {
                AdvanceSpring(ref _pillR, ref _pillVR, _pillTR, TabSpringLeadOmega, TabSpringLeadZeta, dt);
                AdvanceSpring(ref _pillL, ref _pillVL, _pillTL, TabSpringTrailOmega, TabSpringTrailZeta, dt);
            }
            else
            {
                AdvanceSpring(ref _pillL, ref _pillVL, _pillTL, TabSpringLeadOmega, TabSpringLeadZeta, dt);
                AdvanceSpring(ref _pillR, ref _pillVR, _pillTR, TabSpringTrailOmega, TabSpringTrailZeta, dt);
            }
            double gap = (_pillR - _pillL) - (_pillTR - _pillTL);
            if (gap > _pillMaxStretch) _pillMaxStretch = gap;
            if (_pillR < _pillL + 10.0) _pillR = _pillL + 10.0;
            ApplyPill(_pillL, _pillR);
            bool done = (Math.Abs(_pillL - _pillTL) < 0.35 && Math.Abs(_pillR - _pillTR) < 0.35 && Math.Abs(_pillVL) < 6.0 && Math.Abs(_pillVR) < 6.0) || now > 1.2;
            if (done)
            {
                int ms = (int)Math.Round(now * 1000.0);
                ApplyPill(_pillTL, _pillTR);
                StopPillSpring();
                Log.Write("tabpill spring i=" + _pillTargetIndex + " ms=" + ms + " stretch=" + _pillMaxStretch.ToString("0.0"));
            }
        }
        catch (Exception __ex) { StopPillSpring(); Log.Swallow(__ex); }
    }

// v92: 活动 tab 的滑动下划线（只动 Canvas.Left/Width，不触发布局）
// v103: 每次移动先取当前实际值再设新基准，避免重复 SetTab/关抽屉后下划线卡在旧位置
// v247: 前后两端用两条不同阻尼的弹簧追随，行程中轻微拉伸、到位后微回弹；reduced-motion 时直接落位
internal void MoveTabPill(int index, bool animate)
    {
        try
        {
            if (_h.TabPill == null || _h.TabLayer == null) return;
            Border b = index == 0 ? _h.TabApps : (index == 1 ? _h.TabFiles : _h.TabShelf);
            if (b == null) return;
            _h.TabPill.Visibility = Visibility.Visible;
            double w = b.ActualWidth;
            double h = b.ActualHeight;
            if (w <= 0 || h <= 0)
            {
                _h.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate { if (_h.Tab == index) _h.MoveTabPill(index, false); }));
                Log.Write("tabpill retry i=" + index);
                return;
            }
            Point pt = b.TranslatePoint(new Point(0, 0), _h.TabLayer);
            double pad = 4;
            double toX = pt.X + pad;
            double toW = Math.Max(10, w - pad * 2);
            Canvas.SetTop(_h.TabPill, pt.Y + h - 4);   // v131: 2.5 DIP 下划线距页签底 1.5
            if (!animate || Fx.ReducedMotion || !SystemParameters.ClientAreaAnimation)
            {
                StopPillSpring();
                ApplyPill(toX, toX + toW);
                Log.Write("tabpill i=" + index + " x=" + toX + " y=" + (pt.Y + h - 4) + " w=" + toW);
                return;
            }
            double fromX = double.IsNaN(Canvas.GetLeft(_h.TabPill)) ? toX : Canvas.GetLeft(_h.TabPill);
            double fromW = double.IsNaN(_h.TabPill.Width) || _h.TabPill.Width <= 0 ? toW : _h.TabPill.Width;
            double keepVL = _pillVL, keepVR = _pillVR;
            bool wasOn = _pillSpringOn;
            bool wasRight = _pillLeadRight;
            StopPillSpring();
            _pillTL = toX;
            _pillTR = toX + toW;
            _pillL = fromX;
            _pillR = fromX + fromW;
            _pillLeadRight = (toX + toW * 0.5) >= (fromX + fromW * 0.5);
            bool sameDir = wasOn && wasRight == _pillLeadRight;
            _pillVL = sameDir ? keepVL : 0;
            _pillVR = sameDir ? keepVR : 0;
            _pillMaxStretch = 0;
            _pillTargetIndex = index;
            _pillSpringOn = true;
            _pillClock = Stopwatch.StartNew();
            _pillLastSec = 0;
            _pillFrameHandler = new EventHandler(PillSpringFrame);
            CompositionTarget.Rendering += _pillFrameHandler;
        }
        catch (Exception __ex) { StopPillSpring(); Log.Swallow(__ex); }
    }
internal void StyleTab(Border b, bool active)
    {
        if (b == null) return;
        b.Background = Brushes.Transparent;
        TextBlock t = b == _h.TabApps ? _h.TabAppsTxt : (b == _h.TabFiles ? _h.TabFilesTxt : _h.TabShelfTxt);
        Border pill = b == _h.TabApps ? _h.TabAppsPill : (b == _h.TabFiles ? _h.TabFilesPill : _h.TabShelfPill);
        TextBlock num = b == _h.TabApps ? _h.TabAppsNum : (b == _h.TabFiles ? _h.TabFilesNum : _h.TabShelfNum);
        if (t != null)
        {
            t.Foreground = active ? UiTheme.Text1 : UiTheme.Text2;
            t.FontWeight = FontWeights.SemiBold;
        }
        if (pill != null) pill.Background = active ? UiTheme.AccentTint : Brushes.Transparent;
        if (num != null) num.Foreground = active ? UiTheme.AccentText : UiTheme.Text3;
        if (active) SetTabScale(b, 1.0, true);
        else if (b.IsMouseOver) SetTabScale(b, TabHoverScale, true);
    }
}
