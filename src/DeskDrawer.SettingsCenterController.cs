// v154: 设置中心覆盖层控制器（L4，只经 ISettingsCenterHost 访问装配壳）。
// 负责设置中心的面板 UI、行工厂、设置改动后的宿主回调；整理计划胶水（打开规则视图/自动弹出）留在壳里。
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

sealed class SettingsCenterController
{
    readonly ISettingsCenterHost _h;
    UIElement _root;
    StackPanel _list;
    TextBlock _info;
    bool _historyAll;
    bool _shortcutPage;
    string _recordingId;
    Border _card;
    TextBlock _title;
    TextBlock _subtitle;
    StackPanel _footerBtns;
    string _section = "appearance";
    Grid _navHost;
    readonly List<Border> _navTabs = new List<Border>();
    readonly List<string> _navIds = new List<string>();
    ScrollViewer _scroll;
    FrameworkElement _themeFxRow;   // v310 QA: 主题特色动效行（DESKDRAWER_QA_SETTINGS_FOCUS=themefx）
    readonly Dictionary<string, FrameworkElement> _sectionEls = new Dictionary<string, FrameworkElement>();
    StackPanel _listTarget;
#if DESKDRAWER_PUBLIC
    TextBlock _updHeadline;
    TextBlock _updDetail;
    Border _updCheckBtn;
    Border _updInstallBtn;
    bool _updHooked;
#endif

    internal SettingsCenterController(ISettingsCenterHost h)
    {
        _h = h;
    }

    internal void Open()
    {
        OpenCore(false, null);
    }

    internal void OpenFromThemeCenter()
    {
        OpenCore(true, null);
    }

    internal void OpenAbout()
    {
        if (_root != null && _h.IsUiThread)
        {
            _section = "about";
            UpdateSectionTabs();
            ScrollToSection("about");
            return;
        }
        OpenCore(false, "about");
    }

    void OpenCore(bool replaceOverlay, string initialSection)
    {
        try
        {
            if (!_h.IsUiThread) { _h.PostToUi(delegate { OpenCore(replaceOverlay, initialSection); }); return; }
            if (!replaceOverlay && _h.OverlayOpen) return;
            _historyAll = false;
            _shortcutPage = false;
            _section = "appearance";
            string qaSec = Environment.GetEnvironmentVariable("DESKDRAWER_SETTINGS_SECTION");
            if (Array.IndexOf(SectionIds, qaSec) >= 0) _section = qaSec;
            if (Array.IndexOf(SectionIds, initialSection) >= 0) _section = initialSection;
            _recordingId = null;
            Close();
            Build();
            Log.Write("settings center open" + (replaceOverlay ? " from=theme" : ""));
        }
        catch (Exception ex) { Log.Swallow(ex); }
    }

    internal void Close()
    {
#if DESKDRAWER_PUBLIC
        UnhookUpdate();
        _updHeadline = null;
        _updDetail = null;
        _updCheckBtn = null;
        _updInstallBtn = null;
#endif
        _shortcutPage = false;
        _recordingId = null;
        _card = null;
        _title = null;
        _subtitle = null;
        _footerBtns = null;
        _navHost = null;
        _navTabs.Clear();
        _navIds.Clear();
        _scroll = null;
        _sectionEls.Clear();
        _listTarget = null;
        if (_root == null) return;
        UIElement closing = _root;
        _root = null;
        _list = null;
        _info = null;
        _h.RemoveOverlayAnimated(closing);   // v110: 反向 130ms 后移除
        Log.Write("settings center close");
    }

    void Build()
    {
        string buildAnchor = _section;
        Grid root = new Grid();
        Grid.SetRowSpan(root, 6);
        Panel.SetZIndex(root, 260);

        Border dim = new Border();
        dim.Background = UiTheme.Scrim;
        dim.MouseLeftButtonDown += delegate { Close(); };
        root.Children.Add(dim);

        Grid host = new Grid();
        host.Background = Brushes.Transparent;
        root.Children.Add(host);

        Border card = new Border();
        card.Width = Ui.OverlayWidth;
        card.Height = 680.0;
        card.MinHeight = 680.0;
        card.MaxHeight = 680.0;
        card.VerticalAlignment = VerticalAlignment.Center;
        card.HorizontalAlignment = HorizontalAlignment.Center;
        card.Background = UiTheme.Overlay;
        card.BorderBrush = UiTheme.LineStrong;
        card.BorderThickness = new Thickness(1);
        card.CornerRadius = new CornerRadius(Ui.RCard);
        card.Focusable = true;
        Ui.Shadow(card, 36, 0.58, 10);
        card.PreviewKeyDown += delegate(object s, KeyEventArgs e) { HandlePreviewKey(e); };
        host.Children.Add(card);
        Ui.DismissOnOutsideClick(host, Close);   // v223: click outside the card closes this overlay

        Grid cg = new Grid();
        cg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        cg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        cg.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        cg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        card.Child = cg;

        if (ThemeManager.Current != null && !ThemeManager.Current.IsLight)
        {
            Border sheen = new Border();
            sheen.IsHitTestVisible = false;
            sheen.CornerRadius = new CornerRadius(Ui.RCard);
            LinearGradientBrush sheenBrush = new LinearGradientBrush(Color.FromArgb(22, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90.0);
            sheenBrush.StartPoint = new Point(0, 0);
            sheenBrush.EndPoint = new Point(0, 0.42);
            sheen.Background = sheenBrush;
            Grid.SetRowSpan(sheen, 4);
            cg.Children.Add(sheen);
        }

        DockPanel hd = new DockPanel();
        hd.Margin = new Thickness(18, 16, 12, 6);
        Border close = _h.TcIconButton("\uE711", "关闭", BackOrClose);
        DockPanel.SetDock(close, Dock.Right);
        hd.Children.Add(close);
        StackPanel ht = new StackPanel();
        _title = Ui.Txt("设置", Ui.FsSection, UiTheme.Text1, FontWeights.SemiBold);
        _subtitle = Ui.Txt("外观、行为与整理偏好 · 修改会立即保存", Ui.FsCaption, UiTheme.Text2, FontWeights.Normal);
        _subtitle.Margin = new Thickness(0, 3, 0, 0);
        ht.Children.Add(_title);
        ht.Children.Add(_subtitle);
        hd.Children.Add(ht);
        Grid.SetRow(hd, 0);
        cg.Children.Add(hd);

        _navHost = new Grid();
        for (int i = 0; i < 5; i++) _navHost.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        BuildSectionTabs();
        Border navWrap = new Border();
        navWrap.Background = UiTheme.Bg1;
        navWrap.BorderBrush = UiTheme.Line;
        navWrap.BorderThickness = new Thickness(1);
        navWrap.CornerRadius = new CornerRadius(10);
        navWrap.Padding = new Thickness(3);
        navWrap.Margin = new Thickness(14, 2, 14, 10);
        navWrap.Child = _navHost;
        Grid.SetRow(navWrap, 1);
        cg.Children.Add(navWrap);

        _list = new StackPanel();
        _list.Margin = new Thickness(14, 0, 14, 6);
        ScrollViewer sv = new ScrollViewer();
        sv.VerticalScrollBarVisibility = ScrollBarVisibility.Visible;
        sv.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        sv.VerticalAlignment = VerticalAlignment.Stretch;
        sv.Margin = new Thickness(0, 0, 2, 0);
        sv.Content = _list;
        Ui.DarkScrollBars(sv);
        _scroll = sv;
        sv.ScrollChanged += delegate(object s, ScrollChangedEventArgs e) { OnContentScrolled(); };
        Grid.SetRow(sv, 2);
        cg.Children.Add(sv);

        Border ft = new Border();
        ft.BorderBrush = UiTheme.Line;
        ft.BorderThickness = new Thickness(0, 1, 0, 0);
        ft.Padding = new Thickness(16, 10, 14, 12);
        Grid ftg = new Grid();
        ftg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        ftg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _info = Ui.Txt("", Ui.FsCaption, UiTheme.Text2, FontWeights.Normal);
        _info.VerticalAlignment = VerticalAlignment.Center;
        _info.Margin = new Thickness(0, 0, 10, 0);
        ftg.Children.Add(_info);
        _footerBtns = new StackPanel();
        _footerBtns.Orientation = Orientation.Horizontal;
        _footerBtns.HorizontalAlignment = HorizontalAlignment.Right;
        _footerBtns.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(_footerBtns, 1);
        ftg.Children.Add(_footerBtns);
        ft.Child = ftg;
        Grid.SetRow(ft, 3);
        cg.Children.Add(ft);

        _root = root;
        _card = card;
        _h.AddOverlay(root);
        _h.OverlayOpenFx(root);   // v110: 遮罩淡入 + 卡片 0.96->1 上移 8 DIP
        BuildFooterButtons();
        RebuildList();
        UpdateHeaderText();
        string qaAnchor = buildAnchor;
        if (!string.IsNullOrEmpty(qaAnchor) && qaAnchor != "appearance" && Array.IndexOf(SectionIds, qaAnchor) >= 0)
        {
            string sid2 = qaAnchor;
            _section = sid2;
            UpdateSectionTabs();
            _h.PostToUi(delegate { if (_list != null) _list.UpdateLayout(); _section = sid2; ScrollToSection(sid2); });
        }
        if (Environment.GetEnvironmentVariable("DESKDRAWER_QA_SETTINGS_FOCUS") == "themefx")
        {
            _h.PostToUi(delegate
            {
                if (_scroll == null || _list == null || _themeFxRow == null) return;
                _scroll.UpdateLayout();
                try
                {
                    Point p = _themeFxRow.TranslatePoint(new Point(0, 0), _list);
                    double y = Math.Max(0, p.Y - 110);
                    _scroll.ScrollToVerticalOffset(y);
                    Log.Write("qa settings focus themefx y=" + y.ToString("0.#") + " max=" + _scroll.ScrollableHeight.ToString("0.#"));
                }
                catch (Exception __ex) { Log.Swallow(__ex); }
            });
        }
    }

    static readonly string[] SectionIds = { "appearance", "behavior", "organize", "history", "about" };
    static readonly string[] SectionNames = { "外观", "行为", "整理", "历史", "关于" };

    void BuildSectionTabs()
    {
        if (_navHost == null) return;
        _navHost.Children.Clear();
        _navTabs.Clear();
        _navIds.Clear();
        for (int i = 0; i < SectionIds.Length; i++)
        {
            string id = SectionIds[i];
            Border b = new Border();
            b.Height = 30;
            b.Margin = new Thickness(i == 0 ? 0 : 2, 0, i == SectionIds.Length - 1 ? 0 : 2, 0);
            b.Cursor = Cursors.Hand;
            b.Background = Brushes.Transparent;
            b.BorderThickness = new Thickness(1);
            b.BorderBrush = Brushes.Transparent;
            b.CornerRadius = new CornerRadius(8);
            Grid tabg = new Grid();
            TextBlock t = Ui.Txt(SectionNames[i], Ui.FsLabel, UiTheme.Text2, FontWeights.Medium);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            t.VerticalAlignment = VerticalAlignment.Center;
            tabg.Children.Add(t);
            b.Child = tabg;
            ClickRipple.Attach(b);
            b.MouseLeftButtonUp += delegate
            {
                if (_section == id) return;
                _section = id;
                ScrollToSection(id);
                UpdateSectionTabs();
            };
            b.MouseEnter += delegate { if (_section != id) t.Foreground = UiTheme.Text1; };
            b.MouseLeave += delegate { if (_section != id) t.Foreground = UiTheme.Text2; };
            Grid.SetColumn(b, i);
            _navHost.Children.Add(b);
            _navTabs.Add(b);
            _navIds.Add(id);
        }
        UpdateSectionTabs();
    }

    void ScrollToSection(string id)
    {
        if (_scroll == null || _list == null) return;
        FrameworkElement el;
        if (!_sectionEls.TryGetValue(id, out el) || el == null) return;
        try
        {
            _list.UpdateLayout();
            GeneralTransform gt = el.TransformToAncestor(_list);
            Point p = gt.Transform(new Point(0, 0));
            double max = _scroll.ScrollableHeight;
            double y = Math.Max(0, Math.Min(p.Y - 2, max));
            _scroll.ScrollToVerticalOffset(y);
            Log.Write("settings section scroll " + id + " y=" + y.ToString("0.#") + " max=" + max.ToString("0.#"));
        }
        catch (Exception ex) { Log.Swallow(ex); }
    }

    void OnContentScrolled()
    {
        if (_shortcutPage || _scroll == null || _list == null || _sectionEls.Count == 0) return;
        try
        {
            double pos = _scroll.VerticalOffset + 32;
            string best = SectionIds[0];
            for (int i = 0; i < SectionIds.Length; i++)
            {
                FrameworkElement el;
                if (!_sectionEls.TryGetValue(SectionIds[i], out el) || el == null) continue;
                Point p = el.TransformToAncestor(_list).Transform(new Point(0, 0));
                if (p.Y <= pos) best = SectionIds[i];
            }
            if (_scroll.ScrollableHeight > 0 && _scroll.VerticalOffset >= _scroll.ScrollableHeight - 1)
                best = SectionIds[SectionIds.Length - 1];
            if (!string.Equals(best, _section, StringComparison.Ordinal))
            {
                _section = best;
                UpdateSectionTabs();
            }
        }
        catch (Exception ex) { Log.Swallow(ex); }
    }

    static ScrollViewer FindParentScroll(DependencyObject d)
    {
        while (d != null)
        {
            ScrollViewer sv = d as ScrollViewer;
            if (sv != null) return sv;
            d = System.Windows.Media.VisualTreeHelper.GetParent(d);
        }
        return null;
    }

    void UpdateSectionTabs()
    {
        for (int i = 0; i < _navTabs.Count && i < _navIds.Count; i++)
        {
            bool on = string.Equals(_navIds[i], _section, StringComparison.Ordinal);
            Border b = _navTabs[i];
            b.Background = on ? UiTheme.Raised : Brushes.Transparent;
            b.BorderBrush = on ? UiTheme.LineStrong : Brushes.Transparent;
            Grid tabg = b.Child as Grid;
            TextBlock t = null;
            if (tabg != null)
            {
                for (int k = 0; k < tabg.Children.Count; k++)
                {
                    TextBlock tx = tabg.Children[k] as TextBlock;
                    if (tx != null) { t = tx; break; }
                }
            }
            if (t != null)
            {
                t.Foreground = on ? UiTheme.AccentText : UiTheme.Text2;
                t.FontWeight = on ? FontWeights.SemiBold : FontWeights.Medium;
            }
        }
    }

    void RebuildList()
    {
        if (_list == null) return;
        double keep = _scroll != null ? _scroll.VerticalOffset : 0;
        _list.Children.Clear();
        _sectionEls.Clear();
#if DESKDRAWER_PUBLIC
        _updHeadline = null;
        _updDetail = null;
        _updCheckBtn = null;
        _updInstallBtn = null;
#endif
        _listTarget = null;
        Settings s = _h.Settings;
        if (s == null) return;
        if (_shortcutPage) { _listTarget = _list; RebuildShortcutList(s); return; }
        for (int i = 0; i < SectionIds.Length; i++)
        {
            StackPanel sec = new StackPanel();
            sec.Margin = new Thickness(0, 0, 0, 8);
            _list.Children.Add(sec);
            _sectionEls[SectionIds[i]] = sec;
            _listTarget = sec;
            TextBlock h = Ui.Txt(SectionNames[i], 16.0, UiTheme.Text1, FontWeights.SemiBold);
            h.Margin = new Thickness(8, i == 0 ? 6 : 10, 8, 2);
            sec.Children.Add(h);
            if (SectionIds[i] == "appearance") BuildAppearanceSection(s);
            else if (SectionIds[i] == "behavior") BuildBehaviorSection(s);
            else if (SectionIds[i] == "organize") BuildOrganizeSection(s);
            else if (SectionIds[i] == "history") BuildHistorySection(s);
            else BuildAboutSection(s);
        }
        _listTarget = null;
        _info.Text = "撤销记录 " + Math.Max(_h.UndoCount, _h.DiskUndoCount()) + " 条 · 所有修改立即保存";
        UpdateSectionTabs();
        if (_scroll != null)
        {
            try
            {
                _scroll.UpdateLayout();
                _scroll.ScrollToVerticalOffset(Math.Max(0, Math.Min(keep, _scroll.ScrollableHeight)));
            }
            catch (Exception ex) { Log.Swallow(ex); }
        }
    }

    void BuildAppearanceSection(Settings s)
    {
        StackPanel gTheme = AddGroup("主题与外观");
        gTheme.Children.Add(NavRow("\uE790", "主题中心", "切换经典/特色主题（11 套），或导入 .ddtheme 主题包", delegate
        {
            Close();
            _h.OpenThemeCenter();
        }));
        gTheme.Children.Add(ToggleRow("显示缩略图", "图片与视频卡片显示预览缩略图", s.Thumbnails, delegate(bool v)
        {
            Settings cur = _h.Settings;
            if (cur == null) return;
            cur.Thumbnails = v;
            cur.Save();
            Log.Write("setting thumbnails=" + (v ? 1 : 0));
            _h.RefreshAfterThumbToggle();
        }));
        long cacheBytes; int cacheFiles;
        CacheStat(out cacheBytes, out cacheFiles);
        gTheme.Children.Add(NavRow("\uE74D", "缩略图缓存",
            FmtCache(cacheBytes) + " · " + cacheFiles + " 个文件，点击清理（不动原文件）", delegate
        {
            long cleared; int n;
            ClearCache(out cleared, out n);
            Log.Write("cache cleared files=" + n + " bytes=" + cleared);
            RebuildList();
        }));

        StackPanel gLook = AddGroup("材质与光标");
        string matId = Settings.NormalizeMaterial(string.IsNullOrEmpty(s.Material) ? "glass" : s.Material);
        int matIdx = matId == "glass" ? 2 : (matId == "acrylic" ? 1 : 0);
        gLook.Children.Add(SegRow("材质", "不透明=主题背景；轻玻璃=系统亚克力；玻璃=实时模糊后景 + 光线。切换即时生效；涉及轻玻璃时重启抽屉。", new string[] { "不透明", "轻玻璃", "玻璃" }, matIdx, delegate(int mode)
        {
            if (_h.Settings == null) return;
            Log.Write("setting material=" + (mode == 2 ? "glass" : (mode == 1 ? "acrylic" : "opaque")));
            _h.SwitchGlass(mode);
        }));
        gLook.Children.Add(SegRow("指针光晕", "可随时关闭：关=完全关闭所有指针光晕与主题指针特效（极光断环/蓝图刻线/胶片暖弧/森林萤火/海雾水纹）；轻微=淡淡的光晕；明显=更大更亮。真玻璃由着色器绘制，五套主题皮肤由界面层绘制。立即生效。", new string[] { "关", "轻微", "明显" }, s.PointerFx, delegate(int level)
        {
            Settings cur = _h.Settings;
            if (cur == null) return;
            if (level < 0) level = 0;
            if (level > 2) level = 2;
            cur.PointerFx = level;
            cur.Save();
            Log.Write("setting pointerFx=" + level);
            _h.ApplyPointerSettings();
            RebuildList();
        }));
        gLook.Children.Add(ToggleRow("在截图和录屏中隐藏抽屉",
            "关（默认）：截图和录屏能拍到抽屉，真玻璃抓屏时会自动排除自己避免重影；开：支持的截图和录屏工具会略过抽屉。", s.HideInCapture, delegate(bool v)
        {
            Settings cur = _h.Settings;
            if (cur == null) return;
            cur.HideInCapture = v;
            cur.Save();
            Log.Write("setting hideInCapture=" + (v ? 1 : 0));
            _h.OnHideInCaptureChanged();
        }));
        gLook.Children.Add(SegRow("图标悬停效果", "1 档 静态：悬停无变化；2 档 停稳轻抬：指针停稳后图标轻抬 1.10× / 上浮 4 DIP（默认）；3 档 经典 Dock：恢复 1.1.7 的放大 1.26×、上浮 9 DIP 与邻项让位。立即生效。", new string[] { "静态", "停稳轻抬", "经典 Dock" }, Settings.NormalizeHoverScale(s.HoverScale) - 1, delegate(int mode)
        {
            Settings cur = _h.Settings;
            if (cur == null) return;
            cur.HoverScale = Settings.NormalizeHoverScale(mode + 1);
            cur.Save();
            Log.Write("setting hoverScale=" + cur.HoverScale);
            _h.HoverDockOnSettingChanged();
            RebuildList();
        }));

        StackPanel gLayout = AddGroup("布局与动效");
        gLayout.Children.Add(ToggleRow("减少动效",
            "默认跟随系统（Windows 关闭动画时自动启用）；开启后过渡 ≤80ms 或直接切换：不缩放、不位移、无涟漪。", s.ReduceMotion, delegate(bool v)
        {
            Settings cur = _h.Settings;
            if (cur == null) return;
            cur.ReduceMotion = v;
            cur.Save();
            Fx.ApplySettingReduced(v);
            Fx.RefreshReduced();
            Log.Write("setting reduceMotion=" + (v ? 1 : 0) + " reduced=" + (Fx.ReducedMotion ? 1 : 0) + " reason=" + Fx.ReduceReason());
            _h.ApplyPointerSettings();
            try { ThemeAmbientLayer.Refresh(); _h.RefreshAfterThumbToggle(); } catch (Exception __ex) { Log.Swallow(__ex); }
        }));
        Border __themeFxRow = ToggleRow("主题特色动效",
            "极光/蓝图/胶片/森林/海雾特色主题的背景氛围、选中装饰与图标微动效；关闭后保留静态形态，不播放动效（开启「减少动效」时同样自动静态）。", s.ThemeFx != 0, delegate(bool v)
        {
            Settings cur = _h.Settings;
            if (cur == null) return;
            cur.ThemeFx = v ? 1 : 0;
            cur.Save();
            ThemeFxRuntime.Enabled = v;
            Log.Write("setting themeFx=" + (v ? 1 : 0) + " active=" + (ThemeFxRuntime.Active ? 1 : 0));
            try { ThemeSkin.OnFxSettingChanged(); _h.RefreshAfterThumbToggle(); } catch (Exception __ex) { Log.Swallow(__ex); }
        });
        _themeFxRow = __themeFxRow;
        gLayout.Children.Add(__themeFxRow);
        gLayout.Children.Add(SegRow("抽屉宽度",
            "标准 520（默认）· 紧凑 460 · 宽敞 600；立即生效并记住。工作台/画布布局不受影响。", new string[] { "紧凑 460", "标准 520", "宽敞 600" },
            s.DrawerWidth == 460 ? 0 : (s.DrawerWidth == 600 ? 2 : 1), delegate(int mode)
        {
            Settings cur = _h.Settings;
            if (cur == null) return;
            int dw = mode == 0 ? 460 : (mode == 2 ? 600 : 520);
            cur.DrawerWidth = dw;
            cur.Save();
            _h.ApplyDrawerWidth(dw);
            Log.Write("setting drawerWidth=" + dw);
            _h.GraceAfterMenu();
            RebuildList();
        }));
    }

    void BuildBehaviorSection(Settings s)
    {
        StackPanel gBehavior = AddGroup("抽屉行为");
        gBehavior.Children.Add(ToggleRow("鼠标离开后自动收起", "关掉后只能按 Esc 或点关闭才收起抽屉", s.AutoCollapse, delegate(bool v)
        {
            Settings cur = _h.Settings;
            if (cur == null) return;
            cur.AutoCollapse = v;
            cur.Save();
            Log.Write("setting autoCollapse=" + (v ? 1 : 0));
        }));
        gBehavior.Children.Add(ToggleRow("游戏/影音模式", "开启后隐藏右缘拉手、抽屉不再自动弹出（状态以页头徽标与托盘勾选提示为准）", s.GameMode, delegate(bool v)
        {
            Settings cur = _h.Settings;
            if (cur == null) return;
            cur.GameMode = v;
            cur.Save();
            _h.ApplyGameMode();
            Log.Write("setting gameMode=" + (v ? 1 : 0));
        }));

        StackPanel gKeys = AddGroup("快捷键");
        gKeys.Children.Add(NavRow("\uE765", "快捷键自定义", "当前打开抽屉：" + KeyMap.Display(s.GetShortcut(KeyMap.ToggleDrawer)) + " · 全局热键与动作键可自定义", delegate
        {
            ShowShortcutPage();
        }));
    }

    void BuildOrganizeSection(Settings s)
    {
        StackPanel gAuto = AddGroup("自动整理");
        gAuto.Children.Add(ToggleRow("打开抽屉时自动弹出整理计划", "桌面有 ≥ 6 项可整理文件时自动打开（仍需你点「整理」才移动）", s.AutoPlanPrompt, delegate(bool v)
        {
            Settings cur = _h.Settings;
            if (cur == null) return;
            cur.AutoPlanPrompt = v;
            cur.Save();
            Log.Write("setting autoPlanPrompt=" + (v ? 1 : 0));
        }));

        StackPanel gTools = AddGroup("整理工具");
        gTools.Children.Add(NavRow("\uE8B7", "整理规则…", "按类别设置目标收纳盒，控制是否读取文档正文", delegate
        {
            Close();
            _h.OpenSettingsRulesFromSettings();
        }));
        gTools.Children.Add(NavRow("\uE734", "智能集合…", SmartSetsHelper.DecodeList(s.SmartSets).Count + " 个已保存 · 保存筛选 / 标签 / 搜索为一键入口", delegate
        {
            Close();
            _h.OpenSmartSetCenter();
        }));
    }

    void BuildHistorySection(Settings s)
    {
        StackPanel gTime = AddGroup("时间线");
        gTime.Children.Add(NavRow("\uE81C", "操作时间线…", "查看全部操作记录与类型筛选，并从最新一步撤销", delegate
        {
            Close();
            _h.OpenActivityCenter();
        }));

        int disk = _h.DiskUndoCount();
        int shown = 0;
        int memCount = _h.UndoCount;
        StackPanel gHistory = AddGroup("最近操作");
        if (_historyAll)
        {
            List<UndoRec> hist = _h.LoadUndoHistory(30);
            for (int i = 0; i < hist.Count; i++)
                gHistory.Children.Add(UndoRow(hist[i], "已保存 #" + (hist.Count - i)));
            if (hist.Count == 0)
                gHistory.Children.Add(InfoRow("暂无已保存记录", "移动、复制、重命名、解压、压缩、删除后会出现在这里"));
            shown = hist.Count;
        }
        else
        {
            for (int i = memCount - 1; i >= 0 && shown < 4; i--, shown++)
                gHistory.Children.Add(UndoRow(_h.UndoAt(i)));
        }
        if (memCount == 0 && disk == 0 && !_historyAll)
        {
            gHistory.Children.Add(InfoRow("暂无记录", "移动、复制、重命名、解压、压缩、删除后可在这里撤销"));
        }
        else if (!_historyAll)
        {
            if (shown == 0 && disk > 0)
                gHistory.Children.Add(InfoRow("较早的撤销记录", "磁盘上还有 " + disk + " 条（按 " + UndoKeyLabel() + " 可连续撤销）"));
        }
        if (shown > 0 || disk > 0 || _historyAll)
        {
            StackPanel urow = new StackPanel();
            urow.Orientation = Orientation.Horizontal;
            urow.Margin = new Thickness(8, 0, 8, 8);
            int total = Math.Max(disk, memCount);
            if (total > 4 || _historyAll)
            {
                Border hb = _h.TcButton(_historyAll ? "收起历史" : "查看全部（" + total + " 条）", false, delegate
                {
                    _historyAll = !_historyAll;
                    RebuildList();
                });
                hb.Margin = new Thickness(0, 0, 6, 0);
                urow.Children.Add(hb);
            }
            urow.Children.Add(_h.TcButton("撤销上一步（" + UndoKeyLabel() + "）", true, delegate
            {
                Close();
                _h.UndoLast();
            }));
            StackPanel hhost = _listTarget != null ? _listTarget : _list;
            hhost.Children.Add(urow);
        }
    }

    void BuildAboutSection(Settings s)
    {
        StackPanel gHelp = AddGroup("帮助");
        gHelp.Children.Add(NavRow("\uE946", "新手向导", "重新运行引导：主题 · 材质与指针 · 收纳盒位置 · 文件操作 · 搜索与工作台 · 快捷键、自启与更新", delegate { Close(); _h.OpenOnboardingFromSettings(); }));

        StackPanel gVersion = AddGroup("版本与数据");
        string themeName = "";
        try { themeName = ThemeManager.NameOf(ThemeManager.CurrentId); } catch (Exception __ex) { Log.Swallow(__ex); }
        gVersion.Children.Add(InfoRow("版本 " + Core.BuildTag + " · 主题 " + themeName, "DeskDrawer 桌面抽屉 —— 桌面文件收纳与整理"));
        if (!string.IsNullOrEmpty(s.ShelfPath))
            gVersion.Children.Add(InfoRow("收纳盒位置（固定文件夹 " + ShelfNaming.FixedName + "）", s.ShelfPath));
        gVersion.Children.Add(NavRow("\uE8DE", "整理收纳盒位置…", "选择父文件夹，在其下使用固定文件夹 " + ShelfNaming.FixedName + "；可勾选哪些现有内容迁移过去，同名项自动保留", delegate { Close(); _h.ChangeShelfLocationInteractive(); }));

        StackPanel gSponsor = AddGroup("支持 DeskDrawer");
        Border sponsorRow = RowBase();
        StackPanel sponsorSp = new StackPanel();
        TextBlock sponsorDesc = Ui.Txt("DeskDrawer 官方版本永久免费、无广告，数据全部保存在本地。如果它帮到了你，可以扫码自愿赞助；赞助完全自愿，不影响任何功能与更新。", Ui.FsLabel, UiTheme.Text2, FontWeights.Normal);
        sponsorDesc.TextWrapping = TextWrapping.Wrap;
        sponsorDesc.MaxWidth = 350;
        sponsorDesc.HorizontalAlignment = HorizontalAlignment.Left;
        sponsorSp.Children.Add(sponsorDesc);
        StackPanel qrRow = new StackPanel();
        qrRow.Orientation = Orientation.Horizontal;
        qrRow.HorizontalAlignment = HorizontalAlignment.Center;
        qrRow.Margin = new Thickness(0, 10, 0, 2);
        StackPanel qrAlipay = BuildSponsorQr(SponsorQrResourceNames[0], "支付宝");
        qrAlipay.Margin = new Thickness(0, 0, 12, 0);
        StackPanel qrWechat = BuildSponsorQr(SponsorQrResourceNames[1], "微信");
        qrWechat.Margin = new Thickness(12, 0, 0, 0);
        qrRow.Children.Add(qrAlipay);
        qrRow.Children.Add(qrWechat);
        sponsorSp.Children.Add(qrRow);
        sponsorRow.Child = sponsorSp;
        gSponsor.Children.Add(sponsorRow);
#if DESKDRAWER_PUBLIC
        StackPanel gUpdate = AddGroup("软件更新");
        gUpdate.Children.Add(BuildUpdateRow());
        gUpdate.Children.Add(ToggleRow("启动时自动检查更新", "启动约 5 秒后在后台检查；有新版本时用托盘气泡提醒，不会自动安装", s.UpdateAutoCheck, delegate(bool v) { s.UpdateAutoCheck = v; s.Save(); if (v) UpdateService.CheckAsync(false); }));
        HookUpdate();
        RefreshUpdateUi();
#endif
    }

    internal static readonly string[] SponsorQrResourceNames = new string[] { "DeskDrawer.sponsor.alipay.png", "DeskDrawer.sponsor.wechat.png" };

    internal static bool SponsorResourceExists(string name)
    {
        try
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
                return s != null && s.Length > 0;
        }
        catch (Exception ex) { Log.Swallow(ex); return false; }
    }

    internal static BitmapSource LoadSponsorQr(string name)
    {
        try
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            {
                if (s == null) { Log.Write("sponsor qr missing " + name); return null; }
                BitmapImage bi = new BitmapImage();
                bi.BeginInit();
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.StreamSource = s;
                bi.EndInit();
                bi.Freeze();
                Log.Write("sponsor qr ok " + name + " " + bi.PixelWidth + "x" + bi.PixelHeight);
                return bi;
            }
        }
        catch (Exception ex)
        {
            Log.Write("sponsor qr fail " + name + " " + ex.GetType().Name + ": " + ex.Message);
            Log.Swallow(ex);
            return null;
        }
    }

    static StackPanel BuildSponsorQr(string resName, string caption)
    {
        StackPanel col = new StackPanel();
        col.HorizontalAlignment = HorizontalAlignment.Center;
        Border card = new Border();
        card.Width = 138.0;
        card.Height = 138.0;
        card.CornerRadius = new CornerRadius(Ui.RCtrl);
        card.Background = Brushes.White;
        card.BorderBrush = UiTheme.LineStrong;
        card.BorderThickness = new Thickness(1.0);
        card.Padding = new Thickness(6.0);
        BitmapSource src = LoadSponsorQr(resName);
        if (src != null)
        {
            Image img = new Image();
            img.Source = src;
            img.Stretch = Stretch.Uniform;
            img.SnapsToDevicePixels = true;
            card.Child = img;
        }
        else
        {
            TextBlock miss = Ui.Txt("二维码不可用", Ui.FsCaption, UiTheme.Text2, FontWeights.Normal);
            miss.HorizontalAlignment = HorizontalAlignment.Center;
            miss.VerticalAlignment = VerticalAlignment.Center;
            card.Child = miss;
        }
        col.Children.Add(card);
        TextBlock cap = Ui.Txt(caption, Ui.FsLabel, UiTheme.Text2, FontWeights.Medium);
        cap.HorizontalAlignment = HorizontalAlignment.Center;
        cap.Margin = new Thickness(0, 6, 0, 0);
        col.Children.Add(cap);
        return col;
    }

#if DESKDRAWER_PUBLIC
    Border BuildUpdateRow()
    {
        Border row = RowBase();
        StackPanel sp = new StackPanel();
        _updHeadline = Ui.Txt("检查更新", Ui.FsLabel, UiTheme.Text1, FontWeights.Medium);
        _updDetail = Ui.Txt("", Ui.FsLabel, UiTheme.Text2, FontWeights.Normal);
        _updDetail.Margin = new Thickness(0, 2, 0, 0);
        _updDetail.TextWrapping = TextWrapping.Wrap;
        _updDetail.MaxWidth = 350;
        sp.Children.Add(_updHeadline);
        sp.Children.Add(_updDetail);
        StackPanel btns = new StackPanel();
        btns.Orientation = Orientation.Horizontal;
        btns.Margin = new Thickness(0, 8, 0, 0);
        _updCheckBtn = _h.TcButton("检查更新", false, delegate { UpdateService.CheckAsync(true); });
        _updCheckBtn.Margin = new Thickness(0, 0, 6, 0);
        _updInstallBtn = _h.TcButton("立即更新", true, delegate { UpdateService.StartInstall(); });
        btns.Children.Add(_updCheckBtn);
        btns.Children.Add(_updInstallBtn);
        sp.Children.Add(btns);
        row.Child = sp;
        return row;
    }

    void HookUpdate()
    {
        if (_updHooked) return;
        _updHooked = true;
        UpdateService.Changed += OnUpdateChanged;
    }

    void UnhookUpdate()
    {
        if (!_updHooked) return;
        _updHooked = false;
        try { UpdateService.Changed -= OnUpdateChanged; }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

    void OnUpdateChanged()
    {
        try
        {
            _h.PostToUi(delegate
            {
                if (_root == null) return;
                RefreshUpdateUi();
            });
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

    void RefreshUpdateUi()
    {
        if (_updHeadline == null || _updDetail == null) return;
        UpdatePhase phase = UpdateService.Phase;
        UpdateManifest m = UpdateService.Manifest;
        string message = UpdateService.Message ?? "";
        int progress = UpdateService.Progress;
        string cur = UpdateService.CurrentVersion();
        bool showInstall = false;
        bool checkEnabled = true;
        bool installEnabled = true;
        string head;
        string detail;
        if (phase == UpdatePhase.Checking)
        {
            head = "正在检查更新…";
            detail = message.Length > 0 ? message : "正在检查更新…";
            checkEnabled = false;
        }
        else if (phase == UpdatePhase.UpToDate)
        {
            head = "已是最新版本";
            detail = "当前版本 " + cur;
        }
        else if (phase == UpdatePhase.Available && m != null)
        {
            head = "发现新版本 " + m.Version;
            string line = "当前版本 " + cur;
            if (m.Size > 0) line += " · 安装包 " + UpdateUtil.FormatBytes(m.Size);
            if (!string.IsNullOrEmpty(m.Notes)) line += "\n" + m.Notes;
            detail = line;
            showInstall = true;
        }
        else if (phase == UpdatePhase.Downloading)
        {
            string ver = m != null ? m.Version : "";
            head = "正在下载" + (ver.Length > 0 ? " " + ver : "") + (progress >= 0 ? " · " + progress + "%" : "");
            detail = "下载完成后会自动校验 SHA-256 并重启安装，请稍候";
            checkEnabled = false;
            installEnabled = false;
            showInstall = true;
        }
        else if (phase == UpdatePhase.Applying)
        {
            head = "正在安装更新…";
            detail = "应用即将重启完成更新";
            checkEnabled = false;
            installEnabled = false;
            showInstall = true;
        }
        else if (phase == UpdatePhase.Failed)
        {
            head = m != null ? "更新失败" : "检查更新失败";
            detail = message.Length > 0 ? message : "请稍后重试";
            showInstall = m != null;
            installEnabled = m != null;
        }
        else
        {
            head = "检查更新";
            detail = "当前版本 " + cur + " · 有新版本时可在这里下载并安装";
        }
        _updHeadline.Text = head;
        _updDetail.Text = detail;
        if (_updInstallBtn != null)
        {
            _updInstallBtn.Visibility = showInstall ? Visibility.Visible : Visibility.Collapsed;
            _updInstallBtn.IsEnabled = installEnabled && showInstall;
            _updInstallBtn.Opacity = _updInstallBtn.IsEnabled ? 1.0 : 0.5;
        }
        if (_updCheckBtn != null)
        {
            _updCheckBtn.IsEnabled = checkEnabled;
            _updCheckBtn.Opacity = checkEnabled ? 1.0 : 0.5;
        }
        Log.Write("update ui phase=" + phase + " cur=" + cur + (m != null ? " ver=" + m.Version : ""));
    }
#endif

    void UpdateHeaderText()
    {
        if (_title != null) _title.Text = _shortcutPage ? "快捷键自定义" : "设置";
        if (_subtitle != null) _subtitle.Text = _shortcutPage ? "点击键位即可重新录制 · 修改会立即保存" : "外观、行为与整理偏好 · 修改会立即保存";
    }

    void BuildFooterButtons()
    {
        if (_footerBtns == null) return;
        _footerBtns.Children.Clear();
        if (_shortcutPage)
        {
            Border reset = _h.TcButton("全部恢复默认", false, delegate { try { ResetAllShortcuts(); } catch (Exception ex) { Log.Swallow(ex); } });
            reset.Margin = new Thickness(0, 0, 6, 0);
            _footerBtns.Children.Add(reset);
            _footerBtns.Children.Add(_h.TcButton("返回设置", true, delegate { ShowSettingsPage(); }));
        }
        else
        {
            _footerBtns.Children.Add(_h.TcButton("关闭", false, Close));
        }
    }

    void ShowShortcutPage()
    {
        _shortcutPage = true;
        _recordingId = null;
        UpdateHeaderText();
        BuildFooterButtons();
        RebuildList();
        if (_card != null) _card.Focus();
    }

    void ShowSettingsPage()
    {
        _shortcutPage = false;
        _recordingId = null;
        UpdateHeaderText();
        BuildFooterButtons();
        RebuildList();
        if (_card != null) _card.Focus();
    }

    void BackOrClose()
        {
            if (_shortcutPage) ShowSettingsPage(); else Close();
        }

        void SetInfo(string text) { if (_info != null) _info.Text = text ?? ""; }

    void HandlePreviewKey(KeyEventArgs e)
    {
        if (_recordingId != null)
        {
            HandleRecordKey(e);
            return;
        }
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            if (_shortcutPage) ShowSettingsPage(); else Close();
        }
    }

    void HandleRecordKey(KeyEventArgs e)
    {
        Key k = KeyMap.EventKey(e);
        if (KeyMap.IsModifierKey(k)) return;
        e.Handled = true;
        string id = _recordingId;
        if (k == Key.Escape)
        {
            _recordingId = null;
            RebuildList();
            SetInfo("已取消录制");
            if (_card != null) _card.Focus();
            return;
        }
        if (k == Key.Back && Keyboard.Modifiers == ModifierKeys.None)
        {
            _recordingId = null;
            ResetShortcut(id);
            return;
        }
        TrySaveShortcut(id, KeyMap.Format(k, Keyboard.Modifiers), false);
    }

    void BeginRecord(string id)
    {
        _recordingId = id;
        KeyMap.ShortcutDef def = KeyMap.Def(id);
        RebuildList();
        SetInfo("正在录制「" + (def != null ? def.Title : id) + "」：按下新按键 · Esc 取消 · Backspace 恢复默认");
        if (_card != null) _card.Focus();
    }

    void ResetShortcut(string id)
    {
        TrySaveShortcut(id, KeyMap.DefaultOf(id), true);
    }

    void ResetAllShortcuts()
    {
        Settings s = _h.Settings;
        if (s == null) return;
        string err;
        if (!_h.ApplyToggleHotkey(KeyMap.DefaultToggleDrawer, out err))
        {
            RebuildList();
            SetInfo(err ?? "无法恢复全局热键");
            return;
        }
        IList<KeyMap.ShortcutDef> all = KeyMap.All;
        for (int i = 0; i < all.Count; i++) s.SetShortcut(all[i].Id, KeyMap.DefaultOf(all[i].Id));
        s.Save();
        Log.Write("setting shortcuts reset all");
        RebuildList();
        SetInfo("已全部恢复默认");
    }

    void TrySaveShortcut(string id, string binding, bool reset)
    {
        Settings s = _h.Settings;
        if (s == null) return;
        string norm; string err;
        if (!KeyMap.TryNormalizeBinding(id, binding, out norm, out err))
        {
            _recordingId = null;
            RebuildList();
            SetInfo(err ?? "无法绑定这个按键");
            if (_card != null) _card.Focus();
            return;
        }
        KeyMap.ShortcutDef other;
        if (KeyMap.Conflicts(id, norm, delegate(string otherId) { return s.GetShortcut(otherId); }, out other))
        {
            _recordingId = null;
            RebuildList();
            SetInfo("「" + (other != null ? other.Title : "其他动作") + "」已使用 " + KeyMap.Display(norm) + "，请换一个");
            if (_card != null) _card.Focus();
            return;
        }
        if (id == KeyMap.ToggleDrawer)
        {
            if (!_h.ApplyToggleHotkey(norm, out err))
            {
                _recordingId = null;
                RebuildList();
                SetInfo(err ?? "这个热键无法注册");
                if (_card != null) _card.Focus();
                return;
            }
        }
        else
        {
            s.SetShortcut(id, norm);
            s.Save();
        }
        Log.Write("setting shortcut " + id + "=" + norm);
        _recordingId = null;
        RebuildList();
        SetInfo((reset ? "已恢复默认 " : "已保存 ") + KeyMap.Display(norm));
        if (_card != null) _card.Focus();
    }

    void RebuildShortcutList(Settings s)
    {
        IList<KeyMap.ShortcutDef> all = KeyMap.All;
        StackPanel gGlobal = AddGroup("全局热键");
        for (int i = 0; i < all.Count; i++)
            if (all[i].Global) gGlobal.Children.Add(ShortcutRow(all[i], s));
        StackPanel gAction = AddGroup("动作键");
        for (int i = 0; i < all.Count; i++)
            if (!all[i].Global) gAction.Children.Add(ShortcutRow(all[i], s));
        _info.Text = "点击键位后按下新组合；Esc 取消录制，Backspace 恢复默认。冲突的组合不会保存。";
    }

    Border ShortcutRow(KeyMap.ShortcutDef def, Settings s)
    {
        Border row = RowBase();
        Grid g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        StackPanel tx = new StackPanel();
        tx.Children.Add(Ui.Txt(def.Title, Ui.FsLabel, UiTheme.Text1, FontWeights.Medium));
        TextBlock d = Ui.Txt(def.Desc, Ui.FsLabel, UiTheme.Text3, FontWeights.Normal);
        d.Margin = new Thickness(0, 2, 0, 0);
        d.TextWrapping = TextWrapping.Wrap;
        d.MaxWidth = 272;
        tx.Children.Add(d);
        g.Children.Add(tx);

        bool recording = _recordingId == def.Id;
        Border keyBtn = new Border();
        keyBtn.CornerRadius = new CornerRadius(Ui.RCtrl);
        keyBtn.Padding = new Thickness(12, 6, 12, 6);
        keyBtn.VerticalAlignment = VerticalAlignment.Center;
        keyBtn.Margin = new Thickness(8, 0, 2, 0);
        keyBtn.Background = recording ? UiTheme.AccentTint : UiTheme.Bg2;
        keyBtn.BorderBrush = recording ? UiTheme.Accent : UiTheme.Stroke;
        keyBtn.BorderThickness = new Thickness(1);
        keyBtn.Cursor = Cursors.Hand;
        keyBtn.ToolTip = recording ? "按下新按键 · Esc 取消 · Backspace 恢复默认" : "点击重新录制";
        keyBtn.Child = Ui.Txt(recording ? "按下新按键…" : KeyMap.Display(s.GetShortcut(def.Id)), Ui.FsLabel, recording ? UiTheme.Accent : UiTheme.Text1, recording ? FontWeights.SemiBold : FontWeights.Medium);
        ClickRipple.Attach(keyBtn);
        if (!recording)
        {
            keyBtn.MouseEnter += delegate { keyBtn.Background = UiTheme.HoverBg; };
            keyBtn.MouseLeave += delegate { keyBtn.Background = UiTheme.Bg2; };
        }
        keyBtn.MouseLeftButtonUp += delegate
        {
            try { BeginRecord(def.Id); } catch (Exception ex) { Log.Swallow(ex); }
        };
        Grid.SetColumn(keyBtn, 1);
        g.Children.Add(keyBtn);
        row.Child = g;
        return row;
    }

    Border SegRow(string title, string desc, string[] names, int value, Action<int> onPick)
    {
        Border row = RowBase();
        StackPanel sp = new StackPanel();
        sp.Children.Add(Ui.Txt(title, Ui.FsLabel, UiTheme.Text1, FontWeights.Medium));
        TextBlock d = Ui.Txt(desc, Ui.FsLabel, UiTheme.Text3, FontWeights.Normal);
        d.Margin = new Thickness(0, 2, 0, 6);
        d.TextWrapping = TextWrapping.Wrap;
        d.MaxWidth = 360;
        sp.Children.Add(d);
        StackPanel btns = new StackPanel();
        btns.Orientation = Orientation.Horizontal;
        for (int i = 0; i < names.Length; i++)
        {
            int mode = i;
            Border b = _h.TcButton(names[i], i == value, delegate
            {
                try { onPick(mode); } catch (Exception ex) { Log.Swallow(ex); }
            });
            if (i < names.Length - 1) b.Margin = new Thickness(0, 0, 6, 0);
            btns.Children.Add(b);
        }
        sp.Children.Add(btns);
        row.Child = sp;
        return row;
    }

    StackPanel AddGroup(string title)
    {
        StackPanel head = new StackPanel();
        head.Orientation = Orientation.Horizontal;
        head.Margin = new Thickness(8, 13, 8, 6);
        Border bar = new Border();
        bar.Width = 3.0;
        bar.Height = 11.0;
        bar.CornerRadius = new CornerRadius(2.0);
        bar.Background = UiTheme.Accent;
        bar.Opacity = 0.85;
        bar.VerticalAlignment = VerticalAlignment.Center;
        head.Children.Add(bar);
        TextBlock t = Ui.Txt(title, Ui.FsCaption, UiTheme.Text2, FontWeights.SemiBold);
        t.Margin = new Thickness(7, 0, 0, 0);
        t.VerticalAlignment = VerticalAlignment.Center;
        head.Children.Add(t);
        StackPanel host = _listTarget != null ? _listTarget : _list;
        host.Children.Add(head);

        Border card = new Border();
        card.Background = UiTheme.Bg1;
        card.BorderBrush = UiTheme.Line;
        card.BorderThickness = new Thickness(1);
        card.CornerRadius = new CornerRadius(12);
        card.Padding = new Thickness(4);
        card.Margin = new Thickness(0, 0, 0, 6);
        StackPanel sp = new StackPanel();
        card.Child = sp;
        host.Children.Add(card);
        return sp;
    }

    static TextBlock Section(string title)
    {
        TextBlock h = Ui.Txt(title, Ui.FsLabel, UiTheme.Text3, FontWeights.SemiBold);
        h.Margin = new Thickness(10, 12, 0, 4);
        return h;
    }

    static Border RowBase()
    {
        Border row = new Border();
        row.CornerRadius = new CornerRadius(8);
        row.Padding = new Thickness(10, 9, 10, 9);
        row.Margin = new Thickness(0, 0, 0, 1);
        row.Background = Brushes.Transparent;
        return row;
    }

    Border NavRow(string glyph, string title, string desc, Action act)
    {
        Border row = RowBase();
        row.Cursor = Cursors.Hand;
        ClickRipple.Attach(row);
        Grid g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        StackPanel sp = new StackPanel();
        sp.Orientation = Orientation.Horizontal;
        TextBlock ic = Ui.Md(glyph, 13, UiTheme.Text2);
        ic.Margin = new Thickness(0, 2, 11, 0);
        ic.VerticalAlignment = VerticalAlignment.Top;
        sp.Children.Add(ic);
        StackPanel tx = new StackPanel();
        tx.Children.Add(Ui.Txt(title, Ui.FsLabel, UiTheme.Text1, FontWeights.Medium));
        TextBlock d = Ui.Txt(desc, Ui.FsLabel, UiTheme.Text2, FontWeights.Normal);
        d.Margin = new Thickness(0, 2, 0, 0);
        d.TextWrapping = TextWrapping.Wrap;
        d.MaxWidth = 292;
        tx.Children.Add(d);
        sp.Children.Add(tx);
        g.Children.Add(sp);
        TextBlock chev = Ui.Md("\uE76C", 9, UiTheme.Text3);
        chev.HorizontalAlignment = HorizontalAlignment.Right;
        chev.VerticalAlignment = VerticalAlignment.Center;
        chev.Margin = new Thickness(6, 0, 2, 0);
        Grid.SetColumn(chev, 1);
        g.Children.Add(chev);
        row.Child = g;
        row.MouseEnter += delegate { row.Background = UiTheme.HoverBg; };
        row.MouseLeave += delegate { row.Background = Brushes.Transparent; };
        row.MouseLeftButtonUp += delegate
        {
            try { act(); } catch (Exception ex) { Log.Swallow(ex); }
        };
        return row;
    }

    Border ToggleRow(string title, string desc, bool value, Action<bool> onSet)
    {
        Border row = RowBase();
        row.Cursor = Cursors.Hand;
        ClickRipple.Attach(row);
        Grid g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        StackPanel tx = new StackPanel();
        tx.Children.Add(Ui.Txt(title, Ui.FsLabel, UiTheme.Text1, FontWeights.Medium));
        TextBlock d = Ui.Txt(desc, Ui.FsLabel, UiTheme.Text2, FontWeights.Normal);
        d.Margin = new Thickness(0, 2, 0, 0);
        d.TextWrapping = TextWrapping.Wrap;
        d.MaxWidth = 272;
        tx.Children.Add(d);
        g.Children.Add(tx);

        StackPanel right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        TextBlock state = Ui.Txt(value ? "已开启" : "已关闭", Ui.FsCaption, UiTheme.Text2, FontWeights.Medium);
        state.Width = 44;
        state.TextAlignment = TextAlignment.Right;
        state.VerticalAlignment = VerticalAlignment.Center;
        state.Margin = new Thickness(0, 0, 8, 0);
        right.Children.Add(state);

        // v1.0.1d: 经典胶囊开关——开启绿底(#30B85C)+白色圆旋钮，关闭灰底+白色圆旋钮（样式取自用户示例）
        const double TrackW = 44.0, TrackH = 26.0, KnobSize = 20.0, KnobInset = 3.0;
        const double KnobTravel = TrackW - KnobInset * 2.0 - KnobSize;
        Border sw = new Border();
        sw.Width = TrackW;
        sw.Height = TrackH;
        sw.CornerRadius = new CornerRadius(TrackH / 2.0);
        sw.VerticalAlignment = VerticalAlignment.Center;
        sw.Margin = new Thickness(0, 0, 2, 0);
        Color onTrack = Color.FromRgb(48, 184, 92);
        Color offTrack = UiTheme.Spec.IsLight ? Color.FromRgb(214, 220, 229) : Color.FromRgb(72, 82, 98);
        SolidColorBrush trackBrush = new SolidColorBrush(value ? onTrack : offTrack);
        sw.Background = trackBrush;
        Border knob = new Border();
        knob.Width = KnobSize;
        knob.Height = KnobSize;
        knob.CornerRadius = new CornerRadius(KnobSize / 2.0);
        knob.HorizontalAlignment = HorizontalAlignment.Left;
        knob.VerticalAlignment = VerticalAlignment.Center;
        knob.Margin = new Thickness(KnobInset, 0, 0, 0);
        knob.Background = Brushes.White;
        Ui.Shadow(knob, 3, 0.24, 1);
        TranslateTransform knobMove = new TranslateTransform(value ? KnobTravel : 0, 0);
        knob.RenderTransform = knobMove;
        sw.Child = knob;
        right.Children.Add(sw);
        Grid.SetColumn(right, 1);
        g.Children.Add(right);
        row.Child = g;
        row.MouseEnter += delegate { row.Background = UiTheme.HoverBg; };
        row.MouseLeave += delegate { row.Background = Brushes.Transparent; };
        bool busy = false;
        row.MouseLeftButtonUp += delegate
        {
            if (busy) return;
            busy = true;
            bool nv = !value;
            value = nv;
            state.Text = nv ? "已开启" : "已关闭";
            if (Fx.ReducedMotion)
            {
                trackBrush.Color = nv ? onTrack : offTrack;
                knobMove.X = nv ? KnobTravel : 0;
                busy = false;
            }
            else
            {
                System.Windows.Media.Animation.CubicEase ease = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut };
                System.Windows.Media.Animation.DoubleAnimation slide = new System.Windows.Media.Animation.DoubleAnimation(knobMove.X, nv ? KnobTravel : 0, TimeSpan.FromMilliseconds(160));
                slide.EasingFunction = ease;
                knobMove.BeginAnimation(TranslateTransform.XProperty, slide);
                System.Windows.Media.Animation.ColorAnimation ca = new System.Windows.Media.Animation.ColorAnimation(nv ? onTrack : offTrack, TimeSpan.FromMilliseconds(150));
                ca.EasingFunction = ease;
                trackBrush.BeginAnimation(SolidColorBrush.ColorProperty, ca);
                System.Windows.Threading.DispatcherTimer unlock = new System.Windows.Threading.DispatcherTimer();
                unlock.Interval = TimeSpan.FromMilliseconds(170);
                unlock.Tick += delegate { unlock.Stop(); busy = false; };
                unlock.Start();
            }
            try { onSet(nv); } catch (Exception ex) { Log.Swallow(ex); }
            try { _h.RefreshBadges(); } catch (Exception ex) { Log.Swallow(ex); }
        };
        return row;
    }

    static Border InfoRow(string title, string desc)
    {
        Border row = RowBase();
        StackPanel tx = new StackPanel();
        tx.Children.Add(Ui.Txt(title, Ui.FsLabel, UiTheme.Text1, FontWeights.Normal));
        if (!string.IsNullOrEmpty(desc))
        {
            TextBlock d = Ui.Txt(desc, Ui.FsCaption, UiTheme.Text2, FontWeights.Normal);
            d.Margin = new Thickness(0, 2, 0, 0);
            d.TextWrapping = TextWrapping.Wrap;
            d.MaxWidth = 350;
            tx.Children.Add(d);
        }
        row.Child = tx;
        return row;
    }

    static string UndoKind(string kind)
    {
        if (kind == "copy") return "复制";
        if (kind == "extract") return "解压";
        if (kind == "compress") return "压缩";
        if (kind == "recycle") return "删除";
        if (kind == "rename") return "重命名";
        return "移动";
    }

    internal static Border UndoRow(UndoRec rec)
    {
        string label = UndoKind(rec.Kind) + "：" + (rec.Label != null ? rec.Label : "");
        return InfoRow(label, rec.To != null && rec.To.Count > 0 ? rec.To.Count + " 项" : "");
    }

    internal static Border UndoRow(UndoRec rec, string prefix)
    {
        string label = prefix + " · " + UndoKind(rec.Kind) + "：" + (rec.Label != null ? rec.Label : "");
        return InfoRow(label, rec.To != null && rec.To.Count > 0 ? rec.To.Count + " 项" : "");
    }

    // v106: 读取已落盘的撤销栈（最新在前），用于设置中心与时间线的历史列表
    internal static List<UndoRec> LoadHistory(int max)
    {
        List<UndoRec> r = new List<UndoRec>();
        try
        {
            List<string> lines = UndoStore.Lines();
            for (int i = lines.Count - 1; i >= 0 && r.Count < max; i--)
            {
                string kind, label;
                List<string> from, to;
                if (!Core.UndoFromLine(lines[i], out kind, out label, out from, out to)) continue;
                UndoRec u = new UndoRec();
                u.Kind = kind;
                u.Label = label;
                u.From = from;
                u.To = to;
                r.Add(u);
            }
        }
        catch (Exception ex) { Log.Swallow(ex); }
        return r;
    }

    // v106: 缩略图缓存（thumbs + thumbs\covers）统计与清理入口（设置中心可见）
    internal static void CacheStat(out long bytes, out int files)
    {
        bytes = 0; files = 0;
        try
        {
            string root = System.IO.Path.Combine(Core.AppLocalDir(), "thumbs");
            string[] dirs = new string[] { root, System.IO.Path.Combine(root, "covers") };
            for (int k = 0; k < dirs.Length; k++)
            {
                try
                {
                    if (!System.IO.Directory.Exists(dirs[k])) continue;
                    foreach (string f in System.IO.Directory.EnumerateFiles(dirs[k], "*.png"))
                    {
                        try { System.IO.FileInfo fi = new System.IO.FileInfo(f); bytes += fi.Length; files++; }
                        catch (Exception __ex) { Log.Swallow(__ex); }
                    }
                }
                catch (Exception __ex) { Log.Swallow(__ex); }
            }
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

    internal static void ClearCache(out long bytes, out int files)
    {
        bytes = 0; files = 0;
        try
        {
            string root = System.IO.Path.Combine(Core.AppLocalDir(), "thumbs");
            string[] dirs = new string[] { root, System.IO.Path.Combine(root, "covers") };
            for (int k = 0; k < dirs.Length; k++)
            {
                try
                {
                    if (!System.IO.Directory.Exists(dirs[k])) continue;
                    foreach (string f in System.IO.Directory.EnumerateFiles(dirs[k], "*.png"))
                    {
                        try
                        {
                            long len = new System.IO.FileInfo(f).Length;
                            System.IO.File.Delete(f);
                            bytes += len; files++;
                        }
                        catch (Exception __ex) { Log.Swallow(__ex); }
                    }
                }
                catch (Exception __ex) { Log.Swallow(__ex); }
            }
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

    internal static string FmtCache(long b)
    {
        if (b >= 1024L * 1024L) return (b / (1024.0 * 1024.0)).ToString("0.0") + " MB";
        if (b >= 1024L) return (b / 1024.0).ToString("0.0") + " KB";
        return b + " B";
    }

    string UndoKeyLabel()
    {
        Settings s = _h.Settings;
        return KeyMap.Display(s != null ? s.GetShortcut(KeyMap.Undo) : KeyMap.DefaultOf(KeyMap.Undo));
    }
}
