// v151: 主题中心覆盖层控制器（L4，只经 IThemeCenterHost 访问装配壳）。
// 原 DrawerWindow.ThemeCenter.cs 的 UI 代码整体搬入；DrawerWindow 侧只留薄转发壳。
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

sealed class ThemeCenterController
{
    readonly IThemeCenterHost _h;
    UIElement _root;
    StackPanel _list;
    ScrollViewer _scroll;   // v310 QA: 主题中心列表滚动（DESKDRAWER_QA_TC_SCROLL）
    TextBlock _info;
    bool _returnToSettings;   // v226: 从设置中心进入时，关闭主题中心回到设置中心

    internal ThemeCenterController(IThemeCenterHost h)
    {
        _h = h;
    }

    internal void Open()
    {
        OpenCore(false);
    }

    internal void OpenFromSettings()
    {
        OpenCore(true);
    }

    void OpenCore(bool returnToSettings)
    {
        try
        {
            if (!_h.IsUiThread) { _h.PostToUi(delegate { OpenCore(returnToSettings); }); return; }
            _h.ClosePlanForReset();
            CloseCore();
            _returnToSettings = returnToSettings;
            Build();
            Log.Write("theme center open" + (returnToSettings ? " from=settings" : ""));
            string __qaScroll = Environment.GetEnvironmentVariable("DESKDRAWER_QA_TC_SCROLL");
            if (!string.IsNullOrEmpty(__qaScroll))
            {
                double __off;
                bool __ok = double.TryParse(__qaScroll, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out __off);
                _h.PostToUi(delegate
                {
                    if (_scroll == null) return;
                    _scroll.UpdateLayout();
                    double go = __ok ? __off : _scroll.ScrollableHeight;
                    _scroll.ScrollToVerticalOffset(go);
                    Log.Write("qa theme center scroll " + go.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " max=" + _scroll.ScrollableHeight.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture));
                });
            }
        }
        catch (Exception ex) { Log.Swallow(ex); }
    }

    internal void Close()
    {
        bool back = _returnToSettings;
        _returnToSettings = false;
        bool had = _root != null;
        CloseCore();
        if (!back || !had) return;
        try
        {
            _h.ReturnToSettingsCenter();
            Log.Write("theme center close -> settings");
        }
        catch (Exception ex) { Log.Swallow(ex); }
    }

    internal void CloseSilently()
    {
        _returnToSettings = false;
        CloseCore();
    }

    void CloseCore()
    {
        if (_root == null) return;
        UIElement closing = _root;
        _root = null;
        _list = null;
        _scroll = null;
        _info = null;
        _h.RemoveOverlayAnimated(closing);   // v110
        Log.Write("theme center close");
    }

    static string BgKindText(string kind)
    {
        if (kind == "image") return "背景图";
        if (kind == "wallpaper") return "静态壁纸";
        if (kind == "solid") return "纯色";
        return "渐变";
    }

    Brush PreviewBrush(ThemeSpec spec)
    {
        if (spec != null && !string.IsNullOrEmpty(spec.PreviewFile))
        {
            try
            {
                byte[] data = File.ReadAllBytes(spec.PreviewFile);
                BitmapImage bi = new BitmapImage();
                bi.BeginInit();
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.DecodePixelWidth = 240;
                bi.StreamSource = new MemoryStream(data);
                bi.EndInit();
                bi.Freeze();
                ImageBrush ib = new ImageBrush(bi);
                ib.Stretch = Stretch.UniformToFill;
                ib.Freeze();
                return ib;
            }
            catch (Exception ex) { Log.Swallow(ex); }
        }
        try
        {
            Color c0 = (Color)ColorConverter.ConvertFromString(spec != null ? spec.Bg1 : LegacyHex.X15181E);
            Color c1 = (Color)ColorConverter.ConvertFromString(spec != null ? spec.Bg0 : LegacyHex.X0C0E13);
            LinearGradientBrush g = new LinearGradientBrush(c0, c1, 35);
            g.Freeze();
            return g;
        }
        catch (Exception)
        {
            return UiTheme.Bg1;
        }
    }

    static Brush ColorBrush(string hex, Brush fallback)
    {
        try
        {
            if (string.IsNullOrEmpty(hex)) return fallback;
            SolidColorBrush b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }
        catch (Exception) { return fallback; }
    }

    // v105c: 给没有 preview.png 的主题画一个迷你抽屉窗口（背景 + 选中行 + 强调色），选主题像选壁纸
    UIElement MiniMock(ThemeSpec spec)
    {
        Brush bg0 = ColorBrush(spec != null ? spec.Bg0 : null, UiTheme.Bg0);
        Brush bg1 = ColorBrush(spec != null ? spec.Bg1 : null, UiTheme.Bg1);
        Brush bg2 = ColorBrush(spec != null ? spec.Bg2 : null, UiTheme.Bg2);
        Brush stroke = ColorBrush(spec != null ? spec.Stroke : null, UiTheme.Stroke);
        Brush t1 = ColorBrush(spec != null ? spec.Text1 : null, UiTheme.Text1);
        Brush t2 = ColorBrush(spec != null ? spec.Text2 : null, UiTheme.Text2);
        Brush t3 = ColorBrush(spec != null ? spec.Text3 : null, UiTheme.Text3);
        Brush accent = ColorBrush(spec != null ? spec.Accent : null, UiTheme.Accent);
        Brush accentTint = ColorBrush(spec != null ? spec.AccentTint : null, UiTheme.AccentTint);
        Brush selected = ColorBrush(spec != null ? spec.SelectedBg : null, UiTheme.SelectedBg);
        double radius = Math.Max(4, Math.Min(8, (spec != null ? spec.CardRadius : 12) / 2.0));

        Border win = new Border();
        win.Margin = new Thickness(7, 6, 7, 6);
        win.CornerRadius = new CornerRadius(radius);
        win.Background = bg1;
        win.BorderBrush = stroke;
        win.BorderThickness = new Thickness(1);

        Grid wg = new Grid();
        wg.Margin = new Thickness(5, 4, 5, 4);
        wg.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        wg.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        wg.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        wg.Children.Add(BarRow(accent, t1, null, 5, 22, bg0, 0));
        wg.Children.Add(BarRow(t2, t2, accent, 4.5, 18, selected, 1));
        wg.Children.Add(BarRow(t3, t3, accentTint, 4.5, 14, null, 2));
        win.Child = wg;
        return win;
    }

    UIElement BarRow(Brush iconBrush, Brush lineBrush, Brush tailBrush, double iconSize, double lineW, Brush rowBg, int rowIndex)
    {
        Border r = new Border();
        r.CornerRadius = new CornerRadius(Ui.RXs);
        r.Padding = new Thickness(3, 0, 3, 0);
        r.Background = rowBg ?? Brushes.Transparent;
        r.VerticalAlignment = VerticalAlignment.Center;
        r.Height = 7.5;
        DockPanel dp = new DockPanel();
        dp.LastChildFill = false;
        Border ic = new Border();
        ic.Width = iconSize; ic.Height = iconSize;
        ic.CornerRadius = new CornerRadius(Ui.RXs);
        ic.Background = iconBrush;
        ic.VerticalAlignment = VerticalAlignment.Center;
        ic.Margin = new Thickness(0, 0, 3, 0);
        DockPanel.SetDock(ic, Dock.Left);
        dp.Children.Add(ic);
        Border ln = new Border();
        ln.Width = lineW; ln.Height = 2.5;
        ln.CornerRadius = new CornerRadius(Ui.RXs);
        ln.Background = lineBrush;
        ln.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(ln, Dock.Left);
        dp.Children.Add(ln);
        if (tailBrush != null)
        {
            Border tl = new Border();
            tl.Width = 8; tl.Height = 2.5;
            tl.CornerRadius = new CornerRadius(Ui.RXs);
            tl.Background = tailBrush;
            tl.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(tl, Dock.Right);
            dp.Children.Add(tl);
        }
        r.Child = dp;
        Grid.SetRow(r, rowIndex);
        return r;
    }

    static Border ActionButton(string text, bool primary, Action act)
    {
        Border b = new Border();
        b.CornerRadius = new CornerRadius(Ui.RCtrl);
        b.Padding = new Thickness(10, 5, 10, 5);
        b.Margin = new Thickness(6, 0, 0, 0);
        b.Cursor = Cursors.Hand;
        b.Background = primary ? UiTheme.Accent : Brushes.Transparent;
        b.BorderBrush = primary ? UiTheme.Accent : UiTheme.Stroke;
        b.BorderThickness = new Thickness(1);
        b.Child = Ui.Txt(text, Ui.FsLabel, primary ? UiTheme.OnAccent : UiTheme.Text2,
            primary ? FontWeights.SemiBold : FontWeights.Normal);
        b.MouseEnter += delegate { b.Opacity = 0.86; };
        b.MouseLeave += delegate { b.Opacity = 1.0; };
        b.MouseLeftButtonUp += delegate
        {
            try { act(); }
            catch (Exception ex) { Log.Swallow(ex); }
        };
        return b;
    }

    static Border IconButton(string glyph, string tip, Action act)
    {
        Border b = new Border();
        b.Width = 28;
        b.Height = 28;
        b.CornerRadius = new CornerRadius(Ui.RCtrl);
        b.Background = Brushes.Transparent;
        b.Cursor = Cursors.Hand;
        b.ToolTip = tip;
        b.Child = Ui.Md(glyph, 13, UiTheme.Text2);
        b.MouseEnter += delegate { b.Background = UiTheme.HoverBg; };
        b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
        b.MouseLeftButtonUp += delegate
        {
            try { act(); }
            catch (Exception ex) { Log.Swallow(ex); }
        };
        return b;
    }

    Border BuildRow(ThemeSpec spec)
    {
        bool cur = string.Equals(spec.Id, ThemeManager.CurrentId, StringComparison.OrdinalIgnoreCase);
        Border row = new Border();
        row.CornerRadius = new CornerRadius(Ui.RCtrl);
        row.Padding = new Thickness(8);
        row.Margin = new Thickness(0, 0, 0, 6);
        row.BorderBrush = UiTheme.Stroke;
        row.BorderThickness = new Thickness(1);
        row.Cursor = Cursors.Hand;
        row.Background = cur ? UiTheme.SelectedBg : Brushes.Transparent;
        row.MouseEnter += delegate { if (!cur) row.Background = UiTheme.HoverBg; };
        row.MouseLeave += delegate { if (!cur) row.Background = Brushes.Transparent; };
        row.MouseLeftButtonUp += delegate
        {
            Log.Write("theme center pick " + spec.Id);
            _h.SwitchTheme(spec.Id);
        };

        Grid g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(92) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        Border pv = new Border();
        pv.Width = 92;
        pv.Height = 52;
        pv.CornerRadius = new CornerRadius(Ui.RSm);
        pv.Background = PreviewBrush(spec);
        if (spec == null || string.IsNullOrEmpty(spec.PreviewFile))
        {
            // v105c: 迷你抽屉窗口预览（用该主题自己的配色）
            pv.Child = MiniMock(spec);
        }
        Grid.SetColumn(pv, 0);
        g.Children.Add(pv);

        StackPanel mid = new StackPanel();
        mid.Margin = new Thickness(10, 0, 6, 0);
        mid.VerticalAlignment = VerticalAlignment.Center;

        StackPanel nameLine = new StackPanel();
        nameLine.Orientation = Orientation.Horizontal;
        nameLine.Children.Add(Ui.Txt(spec.Name, Ui.FsBodyS, UiTheme.Text1, FontWeights.SemiBold));
        if (!string.IsNullOrEmpty(spec.FxKind))
        {
            Border fxBadge = new Border();
            fxBadge.Margin = new Thickness(6, 0, 0, 0);
            fxBadge.Padding = new Thickness(5, 1, 5, 1);
            fxBadge.CornerRadius = new CornerRadius(Ui.RXs);
            fxBadge.Background = UiTheme.AccentTint;
            fxBadge.VerticalAlignment = VerticalAlignment.Center;
            fxBadge.Child = Ui.Txt("特色", Ui.FsCaption, UiTheme.AccentText, FontWeights.SemiBold);
            nameLine.Children.Add(fxBadge);
        }
        if (cur)
        {
            Border badge = new Border();
            badge.Margin = new Thickness(6, 0, 0, 0);
            badge.Padding = new Thickness(5, 1, 5, 1);
            badge.CornerRadius = new CornerRadius(Ui.RXs);
            badge.Background = UiTheme.AccentTint;
            badge.VerticalAlignment = VerticalAlignment.Center;
            badge.Child = Ui.Txt("当前", Ui.FsCaption, UiTheme.AccentText, FontWeights.SemiBold);
            nameLine.Children.Add(badge);
        }
        mid.Children.Add(nameLine);

        string meta = spec.Builtin ? "内置主题" : "主题包";
        if (!string.IsNullOrEmpty(spec.FxKind)) meta = spec.Builtin ? "内置特色主题" : "特色主题包";
        if (!spec.Builtin)
        {
            if (!string.IsNullOrEmpty(spec.Author)) meta += " · " + spec.Author;
            if (!string.IsNullOrEmpty(spec.Version)) meta += " · v" + spec.Version;
        }
        TextBlock mt = Ui.Txt(meta, Ui.FsLabel, UiTheme.Text3, FontWeights.Normal);
        mt.Margin = new Thickness(0, 3, 0, 0);
        mid.Children.Add(mt);

        string desc = (string.IsNullOrEmpty(spec.FxKind) ? "" : spec.FxKind + " · ") + BgKindText(spec.BgKind) + "背景 · 圆角 " + spec.CardRadius + "/" + spec.FieldRadius + "/" + spec.RowRadius;
        TextBlock dt = Ui.Txt(desc, Ui.FsCaption, UiTheme.Text3, FontWeights.Normal);
        dt.Margin = new Thickness(0, 2, 0, 0);
        mid.Children.Add(dt);
        Grid.SetColumn(mid, 1);
        g.Children.Add(mid);

        Border act = new Border();
        act.VerticalAlignment = VerticalAlignment.Center;
        act.CornerRadius = new CornerRadius(Ui.RCtrl);
        act.Padding = new Thickness(9, 4, 9, 4);
        if (cur)
        {
            act.Background = UiTheme.AccentTint;
            act.BorderBrush = UiTheme.AccentTint;
            act.Child = Ui.Txt("当前", Ui.FsLabel, UiTheme.AccentText, FontWeights.SemiBold);
        }
        else
        {
            act.Background = Brushes.Transparent;
            act.BorderBrush = UiTheme.Stroke;
            act.BorderThickness = new Thickness(1);
            act.Child = Ui.Txt("使用", Ui.FsLabel, UiTheme.Text2, FontWeights.Normal);
        }
        Grid.SetColumn(act, 2);
        g.Children.Add(act);

        row.Child = g;
        return row;
    }

    TextBlock GroupHeader(string title)
    {
        TextBlock h = Ui.Txt(title, Ui.FsLabel, UiTheme.Text3, FontWeights.SemiBold);
        h.Margin = new Thickness(2, 10, 0, 6);
        return h;
    }

    void RebuildList()
    {
        if (_list == null) return;
        _list.Children.Clear();
        List<ThemeSpec> classic = new List<ThemeSpec>();
        List<ThemeSpec> signature = new List<ThemeSpec>();
        for (int i = 0; i < ThemeManager.BuiltinSpecs.Count; i++)
        {
            ThemeSpec b = ThemeManager.BuiltinSpecs[i];
            if (!string.IsNullOrEmpty(b.FxKind)) signature.Add(b);
            else classic.Add(b);
        }
        // 已装主题包：带 FxKind 归特色组，其余归经典组
        List<ThemeSpec> packs = new List<ThemeSpec>(ThemeManager.Installed);
        packs.Sort(delegate (ThemeSpec a, ThemeSpec b) { return string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase); });
        for (int i = 0; i < packs.Count; i++)
        {
            if (!string.IsNullOrEmpty(packs[i].FxKind)) signature.Add(packs[i]);
            else classic.Add(packs[i]);
        }
        // v310: 特色主题固定展示顺序 极光→蓝图→胶片→森林→海雾（其余主题包按名称排后）
        string[] sigOrder = new string[] { "aurora", "blueprint", "film", "forest", "ocean" };
        signature.Sort(delegate (ThemeSpec a, ThemeSpec b)
        {
            int ia = Array.IndexOf(sigOrder, a.Id ?? "");
            int ib = Array.IndexOf(sigOrder, b.Id ?? "");
            if (ia < 0) ia = 100;
            if (ib < 0) ib = 100;
            if (ia != ib) return ia - ib;
            return string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase);
        });
        if (classic.Count > 0)
        {
            _list.Children.Add(GroupHeader("经典主题（" + classic.Count + "）"));
            for (int i = 0; i < classic.Count; i++) _list.Children.Add(BuildRow(classic[i]));
        }
        if (signature.Count > 0)
        {
            _list.Children.Add(GroupHeader("特色主题（" + signature.Count + "）"));
            for (int i = 0; i < signature.Count; i++) _list.Children.Add(BuildRow(signature[i]));
        }
        if (_list.Children.Count == 0)
        {
            TextBlock empty = Ui.Txt("还没有可用主题", Ui.FsLabel, UiTheme.Text3, FontWeights.Normal);
            empty.Margin = new Thickness(6, 16, 0, 16);
            _list.Children.Add(empty);
        }
        if (_info != null)
            _info.Text = "内置 " + ThemeManager.BuiltinSpecs.Count + " 套 · 已装 " + ThemeManager.Installed.Count + " 套";
    }

    void Build()
    {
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
        card.MaxHeight = 620;
        card.VerticalAlignment = VerticalAlignment.Center;
        card.HorizontalAlignment = HorizontalAlignment.Center;
        card.Background = UiTheme.Bg1;
        card.BorderBrush = UiTheme.Stroke;
        card.BorderThickness = new Thickness(1);
        card.CornerRadius = new CornerRadius(Ui.RCard);
        card.Focusable = true;
        Ui.Shadow(card, 28, 0.45, 6);
        card.PreviewKeyDown += delegate (object s, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) { e.Handled = true; Close(); }
        };
        host.Children.Add(card);
        Ui.DismissOnOutsideClick(host, Close);   // v223: click outside the card closes this overlay

        Grid cg = new Grid();
        cg.Margin = new Thickness(0);
        cg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        cg.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        cg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        card.Child = cg;

        DockPanel hd = new DockPanel();
        hd.Margin = new Thickness(18, 16, 12, 6);
        Border close = IconButton("\uE711", "关闭", Close);
        DockPanel.SetDock(close, Dock.Right);
        hd.Children.Add(close);
        StackPanel ht = new StackPanel();
        ht.Children.Add(Ui.Txt("主题中心", Ui.FsSection, UiTheme.Text1, FontWeights.SemiBold));
        TextBlock hs = Ui.Txt("选一套喜欢的界面风格，或导入 .ddtheme 主题包", Ui.FsCaption, UiTheme.Text3, FontWeights.Normal);
        hs.Margin = new Thickness(0, 3, 0, 0);
        ht.Children.Add(hs);
        hd.Children.Add(ht);
        Grid.SetRow(hd, 0);
        cg.Children.Add(hd);

        _list = new StackPanel();
        _list.Margin = new Thickness(14, 6, 14, 6);
        ScrollViewer sv = new ScrollViewer();
        sv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        sv.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        sv.MaxHeight = 470;
        sv.Content = _list;
        _scroll = sv;
        Ui.DarkScrollBars(sv);
        Grid.SetRow(sv, 1);
        cg.Children.Add(sv);

        StackPanel ft = new StackPanel();
        ft.Margin = new Thickness(16, 6, 14, 14);
        _info = Ui.Txt("", Ui.FsCaption, UiTheme.Text3, FontWeights.Normal);
        _info.Margin = new Thickness(0, 0, 0, 7);
        ft.Children.Add(_info);
        StackPanel btns = new StackPanel();
        btns.Orientation = Orientation.Horizontal;
        btns.HorizontalAlignment = HorizontalAlignment.Right;
        Border imp = ActionButton("导入主题包…", true, delegate
        {
            Close();
            _h.ImportThemeDialog();
        });
        btns.Children.Add(imp);
        btns.Children.Add(ActionButton("打开主题文件夹", false, delegate { _h.OpenThemesFolder(); }));
        btns.Children.Add(ActionButton("刷新", false, delegate
        {
            ThemePacks.LoadInstalled();
            Log.Write("theme center refresh n=" + ThemeManager.Installed.Count);
            RebuildList();
        }));
        btns.Children.Add(ActionButton("关闭", false, Close));
        ft.Children.Add(btns);
        Grid.SetRow(ft, 2);
        cg.Children.Add(ft);

        _root = root;
        _h.AddOverlay(root);
        _h.OverlayOpenFx(root);   // v110
        RebuildList();
        card.Focus();
    }
}
