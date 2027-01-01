using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// v1.1: 4-step first-run onboarding (welcome / theme / material + pointer / shelf + autostart).
// Overlay controller in L4; only talks to the shell through IOnboardingHost.
sealed class OnboardingController
{
    public const int StepCount = 4;
    internal static readonly string[] StepTitles = new string[] { "欢迎", "主题", "材质与指针", "收纳与启动" };

    readonly IOnboardingHost _h;
    Grid _root;
    int _step;
    string _theme;
    string _material;
    int _pointer;
    string _shelf;
    bool _autoStart;
    bool _liveWarn;

    public OnboardingController(IOnboardingHost h) { _h = h; }

    public void Open()
    {
        Settings s = _h.Settings;
        if (s == null) return;
        if (_root != null) { try { _h.RemoveOverlayAnimated(_root); } catch (Exception __ex) { Log.Swallow(__ex); } _root = null; }
        _step = 0;
        _theme = string.IsNullOrEmpty(s.ThemeId) ? "graphite" : ThemeManager.Normalize(s.ThemeId);
        _material = string.IsNullOrEmpty(s.Material) ? "glass" : Settings.NormalizeMaterial(s.Material);
        _pointer = s.PointerFx < 0 ? 0 : (s.PointerFx > 2 ? 2 : s.PointerFx);
        _shelf = s.ShelfPath ?? "";
        _autoStart = s.AutoStart;
        _liveWarn = false;
        Log.Write("onboarding open step=" + _step);
        Build();
    }

    public void Close()
    {
        if (_root == null) return;
        Grid old = _root;
        _root = null;
        try { _h.RemoveOverlayAnimated(old); } catch (Exception __ex) { Log.Swallow(__ex); }
    }

    void Rebuild()
    {
        if (_root != null)
        {
            Grid old = _root;
            _root = null;
            try { old.IsHitTestVisible = false; _h.RemoveOverlayAnimated(old); } catch (Exception __ex) { Log.Swallow(__ex); }
        }
        Build();
        Log.Write("onboarding step " + _step);
    }

    void Build()
    {
        Settings s = _h.Settings;
        if (s == null) return;
        Grid root = new Grid();
        Grid.SetRowSpan(root, 6);
        Panel.SetZIndex(root, 320);
        root.Background = Brushes.Transparent;
        Grid host = new Grid();
        host.Background = Brushes.Transparent;
        root.Children.Add(host);
        Ui.DismissOnOutsideClick(host, Skip);

        Border card = new Border();
        card.Width = Ui.OverlayWidth;
        card.MaxHeight = 660;
        card.HorizontalAlignment = HorizontalAlignment.Center;
        card.VerticalAlignment = VerticalAlignment.Center;
        card.Background = UiTheme.Bg1;
        card.BorderBrush = UiTheme.Stroke;
        card.BorderThickness = new Thickness(1);
        card.CornerRadius = new CornerRadius(Ui.RCard);
        card.Focusable = true;
        Ui.Shadow(card, 28, 0.45, 6);
        card.PreviewKeyDown += delegate(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) { e.Handled = true; Skip(); }
        };
        host.Children.Add(card);

        Grid grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        card.Child = grid;

        // header
        Grid head = new Grid();
        head.Margin = new Thickness(22, 16, 14, 0);
        StackPanel hl = new StackPanel();
        hl.Children.Add(Ui.Txt("新手向导", Ui.FsTitle, UiTheme.Text1, FontWeights.Bold));
        hl.Children.Add(Ui.Txt("只挑选外观与默认收纳夹 · 不移动任何文件", Ui.FsLabel, UiTheme.Text2, FontWeights.Normal));
        head.Children.Add(hl);
        Border closeBtn = _h.TcIconButton("\uE711", "关闭（之后可在 设置 › 关于 里重新运行）", Skip);
        closeBtn.HorizontalAlignment = HorizontalAlignment.Right;
        closeBtn.VerticalAlignment = VerticalAlignment.Top;
        head.Children.Add(closeBtn);
        Grid.SetRow(head, 0);
        grid.Children.Add(head);

        // step chips
        StackPanel steps = new StackPanel();
        steps.Orientation = Orientation.Horizontal;
        steps.Margin = new Thickness(22, 12, 22, 0);
        for (int i = 0; i < StepCount; i++)
        {
            bool active = i == _step;
            Border pill = new Border();
            pill.CornerRadius = new CornerRadius(Ui.RPill);
            pill.Padding = new Thickness(9, 4, 9, 4);
            pill.Margin = new Thickness(0, 0, 6, 0);
            pill.Background = active ? UiTheme.AccentTint : UiTheme.HoverBg;
            pill.BorderBrush = active ? UiTheme.Accent : Brushes.Transparent;
            pill.BorderThickness = new Thickness(1);
            pill.Child = Ui.Txt((i + 1) + " " + StepTitles[i], Ui.FsCaption, active ? UiTheme.AccentText : UiTheme.Text2, active ? FontWeights.Bold : FontWeights.Normal);
            steps.Children.Add(pill);
        }
        Grid.SetRow(steps, 1);
        grid.Children.Add(steps);

        // body
        ScrollViewer sv = new ScrollViewer();
        sv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        sv.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        sv.MaxHeight = 430;
        sv.Margin = new Thickness(22, 12, 14, 4);
        Ui.DarkScrollBars(sv);
        StackPanel body = new StackPanel();
        body.Margin = new Thickness(0, 0, 8, 0);
        switch (_step)
        {
            case 0: BuildWelcome(body); break;
            case 1: BuildThemeStep(body); break;
            case 2: BuildMaterialStep(body); break;
            default: BuildShelfStep(body); break;
        }
        sv.Content = body;
        Grid.SetRow(sv, 2);
        grid.Children.Add(sv);

        // footer
        Grid foot = new Grid();
        foot.Margin = new Thickness(22, 10, 22, 16);
        StackPanel dots = new StackPanel();
        dots.Orientation = Orientation.Horizontal;
        dots.VerticalAlignment = VerticalAlignment.Center;
        for (int i = 0; i < StepCount; i++)
        {
            Border d = new Border();
            d.Width = i == _step ? 18 : 8;
            d.Height = 8;
            d.CornerRadius = new CornerRadius(4);
            d.Margin = new Thickness(0, 0, 5, 0);
            d.Background = i <= _step ? UiTheme.Accent : UiTheme.Line;
            dots.Children.Add(d);
        }
        dots.Children.Add(Ui.Txt("  " + (_step + 1) + " / " + StepCount, Ui.FsCaption, UiTheme.Text3, FontWeights.Normal));
        foot.Children.Add(dots);
        StackPanel btns = new StackPanel();
        btns.Orientation = Orientation.Horizontal;
        btns.HorizontalAlignment = HorizontalAlignment.Right;
        Border skipBtn = _h.TcButton("跳过", false, Skip);
        skipBtn.Margin = new Thickness(0, 0, 6, 0);
        btns.Children.Add(skipBtn);
        if (_step > 0)
        {
            Border backBtn = _h.TcButton("上一步", false, GoBack);
            backBtn.Margin = new Thickness(0, 0, 6, 0);
            btns.Children.Add(backBtn);
        }
        Border nextBtn = _h.TcButton(_step == StepCount - 1 ? "完成" : "下一步", true, GoNext);
        btns.Children.Add(nextBtn);
        foot.Children.Add(btns);
        Grid.SetRow(foot, 3);
        grid.Children.Add(foot);

        _root = root;
        _h.AddOverlay(root);
        _h.OverlayOpenFx(root);
        try { card.Focus(); } catch (Exception) { }
    }

    void Title(StackPanel p, string text)
    {
        TextBlock t = Ui.Txt(text, Ui.FsTitle, UiTheme.Text1, FontWeights.Bold);
        t.TextWrapping = TextWrapping.Wrap;
        t.Margin = new Thickness(0, 2, 0, 8);
        p.Children.Add(t);
    }

    void Paragraph(StackPanel p, string text, Brush fg)
    {
        TextBlock t = Ui.Txt(text, Ui.FsBody, fg, FontWeights.Normal);
        t.TextWrapping = TextWrapping.Wrap;
        t.Margin = new Thickness(0, 0, 0, 8);
        p.Children.Add(t);
    }

    void Bullet(StackPanel p, string head, string desc)
    {
        Border row = new Border();
        row.Background = UiTheme.Surface;
        row.BorderBrush = UiTheme.Line;
        row.BorderThickness = new Thickness(1);
        row.CornerRadius = new CornerRadius(Ui.RCtrl);
        row.Padding = new Thickness(12, 9, 12, 9);
        row.Margin = new Thickness(0, 0, 0, 6);
        StackPanel sp = new StackPanel();
        sp.Children.Add(Ui.Txt(head, Ui.FsBody, UiTheme.Text1, FontWeights.Bold));
        TextBlock d = Ui.Txt(desc, Ui.FsLabel, UiTheme.Text2, FontWeights.Normal);
        d.TextWrapping = TextWrapping.Wrap;
        sp.Children.Add(d);
        row.Child = sp;
        p.Children.Add(row);
    }

    void BuildWelcome(StackPanel p)
    {
        Title(p, "先把常用的几件事定下来。");
        Paragraph(p, "四步 · 约 40 秒 · 每一步都可以跳过。所有选择之后都能在 设置 › 关于 里重新运行；更换收纳夹位置时会迁移该文件夹里的现有内容，除此之外向导不会移动、删除或重命名你的任何文件，也不会联网。", UiTheme.Text2);
        Bullet(p, "1  欢迎", "看看 DeskDrawer 能做什么，以及这个向导会改哪些设置。");
        Bullet(p, "2  主题", "三套配色里选一套顺眼的，点一下就能预览。");
        Bullet(p, "3  材质与指针", "窗口是实底、轻玻璃还是实时玻璃；鼠标周围要不要光晕。");
        Bullet(p, "4  收纳与启动", "文件默认放进哪个文件夹；登录 Windows 后是否自动准备拉手。");
        Paragraph(p, "随时点右上角 × 或「跳过」结束；已经做过的选择会保留，未选的保持当前默认。", UiTheme.Text3);
    }

    void BuildThemeStep(StackPanel p)
    {
        Title(p, "挑一个你愿意每天打开的样子。");
        Paragraph(p, "点一下立即预览并保存；之后在 设置 › 外观 › 主题中心 也能随时更换或导入主题包。", UiTheme.Text2);
        foreach (ThemeSpec sp in ThemeManager.BuiltinSpecs)
        {
            bool sel = string.Equals(_theme, sp.Id, StringComparison.OrdinalIgnoreCase);
            Border row = new Border();
            row.CornerRadius = new CornerRadius(Ui.RCtrl);
            row.Padding = new Thickness(10);
            row.Margin = new Thickness(0, 0, 0, 8);
            row.Background = sel ? UiTheme.SelectedBg : UiTheme.Surface;
            row.BorderBrush = sel ? UiTheme.Accent : UiTheme.Stroke;
            row.BorderThickness = new Thickness(sel ? 1.5 : 1);
            row.Cursor = Cursors.Hand;
            string themeId = sp.Id;
            row.MouseLeftButtonUp += delegate { PickTheme(themeId); };
            Grid rg = new Grid();
            rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(104) });
            rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            rg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Border mock = new Border();
            mock.Width = 96; mock.Height = 48;
            mock.CornerRadius = new CornerRadius(Ui.RSm);
            mock.Background = Ui.Br(sp.Bg1);
            mock.BorderBrush = Ui.Br(sp.Stroke);
            mock.BorderThickness = new Thickness(1);
            Grid mg = new Grid();
            Border bar1 = new Border { Width = 44, Height = 6, CornerRadius = new CornerRadius(3), Background = Ui.Br(sp.Accent), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(8, 8, 0, 0) };
            Border bar2 = new Border { Width = 68, Height = 4, CornerRadius = new CornerRadius(2), Background = Ui.Br(sp.Text2), Opacity = 0.55, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(8, 20, 0, 0) };
            Border bar3 = new Border { Width = 52, Height = 4, CornerRadius = new CornerRadius(2), Background = Ui.Br(sp.Text3), Opacity = 0.45, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(8, 30, 0, 0) };
            mg.Children.Add(bar1); mg.Children.Add(bar2); mg.Children.Add(bar3);
            mock.Child = mg;
            rg.Children.Add(mock);
            StackPanel txt = new StackPanel();
            txt.Margin = new Thickness(6, 0, 0, 0);
            txt.VerticalAlignment = VerticalAlignment.Center;
            txt.Children.Add(Ui.Txt(sp.Name, Ui.FsBody, UiTheme.Text1, FontWeights.Bold));
            txt.Children.Add(Ui.Txt(ThemeDesc(sp.Id), Ui.FsCaption, UiTheme.Text2, FontWeights.Normal));
            Grid.SetColumn(txt, 1);
            rg.Children.Add(txt);
            Border dot = new Border();
            dot.Width = 14; dot.Height = 14;
            dot.CornerRadius = new CornerRadius(7);
            dot.BorderThickness = new Thickness(1.5);
            dot.BorderBrush = sel ? UiTheme.Accent : UiTheme.LineStrong;
            dot.Background = sel ? UiTheme.Accent : Brushes.Transparent;
            dot.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(dot, 2);
            rg.Children.Add(dot);
            row.Child = rg;
            p.Children.Add(row);
        }
        if (_liveWarn)
        {
            Paragraph(p, "当前系统环境下主题预览会在下次启动抽屉时生效（其它已选设置不受影响）。", UiTheme.Text3);
        }
    }

    string ThemeDesc(string id)
    {
        if (string.Equals(id, "graphite", StringComparison.OrdinalIgnoreCase)) return "石墨 · 深色高级效率感";
        if (string.Equals(id, "fluent", StringComparison.OrdinalIgnoreCase)) return "Fluent · Windows 原生色";
        if (string.Equals(id, "paper", StringComparison.OrdinalIgnoreCase)) return "纸白 · 清爽浅色";
        return "主题";
    }

    void PickTheme(string id)
    {
        if (string.Equals(_theme, id, StringComparison.OrdinalIgnoreCase)) return;
        _theme = ThemeManager.Normalize(id);
        bool live = false;
        try { live = _h.TryLiveTheme(_theme); } catch (Exception __ex) { Log.Swallow(__ex); live = false; }
        _liveWarn = !live;
        Log.Write("onboarding theme " + _theme + " live=" + live);
        Rebuild();
    }

    void BuildMaterialStep(StackPanel p)
    {
        Title(p, "决定窗口的通透感与鼠标光晕。");
        Paragraph(p, "材质决定窗口表面，主题决定配色；两者互不影响。选择会立刻保存并尽量即时预览。", UiTheme.Text2);

        string[] ids = new string[] { "opaque", "acrylic", "glass" };
        string[] names = new string[] { "不透明", "轻玻璃", "玻璃" };
        string[] descs = new string[] { "纯色表面，最稳定，不抓屏；锁屏或远程桌面下也没有回退。", "系统亚克力：轻度半透明；依赖系统合成，截图里可正常拍到。", "实时模糊后景 + 边缘光；截图和录屏中会自动隐藏自己，抓屏失败时退回不透明。" };
        for (int i = 0; i < ids.Length; i++)
        {
            bool sel = string.Equals(_material, ids[i], StringComparison.OrdinalIgnoreCase);
            Border row = new Border();
            row.CornerRadius = new CornerRadius(Ui.RCtrl);
            row.Padding = new Thickness(10);
            row.Margin = new Thickness(0, 0, 0, 8);
            row.Background = sel ? UiTheme.SelectedBg : UiTheme.Surface;
            row.BorderBrush = sel ? UiTheme.Accent : UiTheme.Stroke;
            row.BorderThickness = new Thickness(sel ? 1.5 : 1);
            row.Cursor = Cursors.Hand;
            string mat = ids[i];
            row.MouseLeftButtonUp += delegate { PickMaterial(mat); };
            Grid rg = new Grid();
            rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            rg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            StackPanel txt = new StackPanel();
            txt.Children.Add(Ui.Txt(names[i], Ui.FsBody, UiTheme.Text1, FontWeights.Bold));
            TextBlock d = Ui.Txt(descs[i], Ui.FsCaption, UiTheme.Text2, FontWeights.Normal);
            d.TextWrapping = TextWrapping.Wrap;
            txt.Children.Add(d);
            rg.Children.Add(txt);
            Border dot = new Border();
            dot.Width = 14; dot.Height = 14;
            dot.CornerRadius = new CornerRadius(7);
            dot.BorderThickness = new Thickness(1.5);
            dot.BorderBrush = sel ? UiTheme.Accent : UiTheme.LineStrong;
            dot.Background = sel ? UiTheme.Accent : Brushes.Transparent;
            dot.VerticalAlignment = VerticalAlignment.Top;
            dot.Margin = new Thickness(0, 3, 0, 0);
            Grid.SetColumn(dot, 1);
            rg.Children.Add(dot);
            row.Child = rg;
            p.Children.Add(row);
        }

        Border sep = new Border { Height = 1, Background = UiTheme.Line, Margin = new Thickness(0, 8, 0, 12) };
        p.Children.Add(sep);
        StackPanel ph = new StackPanel();
        ph.Children.Add(Ui.Txt("鼠标光晕", Ui.FsBody, UiTheme.Text1, FontWeights.Bold));
        TextBlock pd = Ui.Txt("停着不动时淡出；移动与悬停时，鼠标周围跟着材质出现淡淡光晕。不做全屏覆盖，也不会影响其它窗口。", Ui.FsCaption, UiTheme.Text2, FontWeights.Normal);
        pd.TextWrapping = TextWrapping.Wrap;
        ph.Children.Add(pd);
        p.Children.Add(ph);
        Grid seg = new Grid();
        seg.Margin = new Thickness(0, 8, 0, 0);
        for (int i = 0; i < 3; i++)
        {
            seg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bool sel = _pointer == i;
            Border b = new Border();
            b.Margin = new Thickness(0, 0, i == 2 ? 0 : 6, 0);
            b.CornerRadius = new CornerRadius(Ui.RCtrl);
            b.Padding = new Thickness(0, 9, 0, 9);
            b.Background = sel ? UiTheme.AccentTint : UiTheme.Surface;
            b.BorderBrush = sel ? UiTheme.Accent : UiTheme.Stroke;
            b.BorderThickness = new Thickness(sel ? 1.5 : 1);
            b.Cursor = Cursors.Hand;
            TextBlock bt = Ui.Txt(i == 0 ? "关闭" : (i == 1 ? "轻微" : "明显"), Ui.FsBodyS, sel ? UiTheme.AccentText : UiTheme.Text1, sel ? FontWeights.Bold : FontWeights.Normal);
            bt.HorizontalAlignment = HorizontalAlignment.Center;
            b.Child = bt;
            int level = i;
            b.MouseLeftButtonUp += delegate { PickPointer(level); };
            Grid.SetColumn(b, i);
            seg.Children.Add(b);
        }
        p.Children.Add(seg);
        if (_liveWarn)
        {
            Paragraph(p, "当前系统环境下部分材质切换会在下次启动抽屉时生效（其它已选设置不受影响）。", UiTheme.Text3);
        }
    }

    void PickMaterial(string mat)
    {
        mat = Settings.NormalizeMaterial(mat);
        if (string.Equals(_material, mat, StringComparison.OrdinalIgnoreCase)) return;
        _material = mat;
        bool live = false;
        try { live = _h.TryLiveMaterial(_material); } catch (Exception __ex) { Log.Swallow(__ex); live = false; }
        if (!live) _liveWarn = true;
        Log.Write("onboarding material " + _material + " live=" + live);
        Rebuild();
    }

    void PickPointer(int level)
    {
        if (_pointer == level) return;
        _pointer = level;
        try { _h.ApplyPointerFx(_pointer); } catch (Exception __ex) { Log.Swallow(__ex); }
        Log.Write("onboarding pointer " + _pointer);
        Rebuild();
    }

    void BuildShelfStep(StackPanel p)
    {
        Settings s = _h.Settings;
        Title(p, "文件放哪，开机要不要准备好。");
        Paragraph(p, "收纳页与整理默认使用这个文件夹（不存在时会自动创建）；更换位置时会自动迁移现有内容，目标里已有同名项会自动改名保留。", UiTheme.Text2);

        Border box = new Border();
        box.Background = UiTheme.Surface;
        box.BorderBrush = UiTheme.Stroke;
        box.BorderThickness = new Thickness(1);
        box.CornerRadius = new CornerRadius(Ui.RCtrl);
        box.Padding = new Thickness(12, 10, 12, 10);
        box.Margin = new Thickness(0, 0, 0, 10);
        Grid bg = new Grid();
        bg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        StackPanel bp = new StackPanel();
        bp.Children.Add(Ui.Txt("收纳夹位置", Ui.FsLabel, UiTheme.Text2, FontWeights.Normal));
        TextBlock pt = Ui.Txt(string.IsNullOrEmpty(_shelf) ? "（未设置）" : _shelf, Ui.FsBodyS, UiTheme.Text1, FontWeights.Normal);
        pt.TextWrapping = TextWrapping.Wrap;
        bp.Children.Add(pt);
        bg.Children.Add(bp);
        Border pick = _h.TcButton("选择文件夹…", false, PickShelf);
        pick.VerticalAlignment = VerticalAlignment.Center;
        pick.Margin = new Thickness(10, 0, 0, 0);
        Grid.SetColumn(pick, 1);
        bg.Children.Add(pick);
        box.Child = bg;
        p.Children.Add(box);

        string launchHint = s == null ? "" : ("当前全局热键：" + KeyMap.Display(s.KeyToggleDrawer));
        Border auto = new Border();
        auto.Background = UiTheme.Surface;
        auto.BorderBrush = UiTheme.Stroke;
        auto.BorderThickness = new Thickness(1);
        auto.CornerRadius = new CornerRadius(Ui.RCtrl);
        auto.Padding = new Thickness(12, 10, 12, 10);
        Grid ag = new Grid();
        ag.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        ag.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        StackPanel ap = new StackPanel();
        ap.Children.Add(Ui.Txt("开机自动启动", Ui.FsBody, UiTheme.Text1, FontWeights.Bold));
        TextBlock ad = Ui.Txt("登录 Windows 后在右缘准备好拉手（不自动弹开抽屉）。" + launchHint, Ui.FsCaption, UiTheme.Text2, FontWeights.Normal);
        ad.TextWrapping = TextWrapping.Wrap;
        ap.Children.Add(ad);
        ag.Children.Add(ap);
        Border toggle = _h.TcButton(_autoStart ? "已开启 · 点击关闭" : "已关闭 · 点击开启", false, ToggleAutoStart);
        toggle.VerticalAlignment = VerticalAlignment.Center;
        toggle.Margin = new Thickness(10, 0, 0, 0);
        Grid.SetColumn(toggle, 1);
        ag.Children.Add(toggle);
        auto.Child = ag;
        p.Children.Add(auto);

        Paragraph(p, "点「完成」写入以上选择；点「跳过」保持未改动的项为当前默认。之后可在 设置 › 关于 › 新手向导 重新运行。", UiTheme.Text3);
    }

    void PickShelf()
    {
        string chosen = null;
        bool ok = false;
        try { ok = _h.PickShelfPath(out chosen); } catch (Exception __ex) { Log.Swallow(__ex); ok = false; }
        if (!ok || string.IsNullOrEmpty(chosen)) return;
        _shelf = chosen;
        Log.Write("onboarding shelf " + chosen);
        Rebuild();
    }

    void ToggleAutoStart()
    {
        _autoStart = !_autoStart;
        Rebuild();
    }

    void GoNext()
    {
        if (_step >= StepCount - 1) { Finish(); return; }
        _step++;
        Rebuild();
    }

    void GoBack()
    {
        if (_step <= 0) return;
        _step--;
        Rebuild();
    }

    void Finish()
    {
        Settings s = _h.Settings;
        if (s != null)
        {
            s.ThemeId = _theme;
            s.Material = _material;
            s.PointerFx = _pointer;
            s.AutoStart = _autoStart;
        }
        Log.Write("onboarding finish theme=" + _theme + " material=" + _material + " pointer=" + _pointer + " autostart=" + (_autoStart ? "1" : "0"));
        _h.FinishOnboarding(true, _shelf);
    }

    void Skip()
    {
        Log.Write("onboarding skip step=" + _step);
        _h.FinishOnboarding(false, null);
    }
}
