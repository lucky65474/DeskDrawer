/*
 * DeskDrawer —— v96c：独立窗口式「移动到 / 复制到」面板
 *
 * 用户口径（m15670）：要单独打开一个面板，像桌面「移动到」那样能搜索，也能一级一级进入去找。
 * 所以这里不再是抽屉里的浮层，而是一个独立 WPF 窗口（独立窗口：Topmost + 可拖动 + Esc 关），
 * 内容 = 面包屑 + 搜索框 + 目录列表 + 底部动作：
 *   - 单击选中、双击进入目录、Backspace 上一级、Enter 确认、Esc 取消
 *   - 搜索框有字时对「桌面（含归档）＋ 各收纳盒」做目录名/路径/拼音首字母检索
 *   - 顶部固定「当前文件夹」行：直接把选中的东西移进正在浏览的这个目录
 *   - 底部「新建文件夹」：在当前目录建一个并选中
 *
 * 依赖 DrawerWindow 的三个内部转发（PickerMove / PickerCopy / Toast），见 Part.Win.cs。
 */
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes; // Path -> System.Windows.Shapes.Path（本文件用 IO.Path 时必须写全名）
using System.Windows.Media.Imaging;
using System.Windows.Threading;

class MovePickerWin : Window
{
    // ── 一行候选 ─────────────────────────────────────────────
    sealed class Target
    {
        public string Path;      // 目标目录完整路径
        public string Label;     // 显示名
        public string Tail;      // 右侧灰色路径尾巴
        public bool Self;        // 「移到当前文件夹」那一行
        public bool Pinned;
    }

    readonly IMovePickerHost _host;
    readonly Settings _s;
    readonly List<FileItem> _items;
    readonly bool _copyMode;

    string _cwd;                 // 正在浏览的目录
    string _query = "";          // 搜索词
    Target _hi;                  // 当前高亮行

    readonly List<Target> _rows = new List<Target>();
    readonly Dictionary<Target, Border> _rowBox = new Dictionary<Target, Border>();

    StackPanel _crumb;
    TextBox _search;
    TextBlock _placeholder;
    StackPanel _listBox;
    ScrollViewer _scroll;
    TextBlock _footName;
    Border _okBtn;
    TextBlock _okText;

    static MovePickerWin _open;
    bool _committing;            // v107f: 提交中（AskConflictUI 等模态子窗造成的失活不自动关闭）
    bool _fxClosing;             // v110: 关闭动画播放中（Closed 二次放行）

    // ── 打开 / 关闭 ──────────────────────────────────────────
    internal static void Open(IMovePickerHost host, List<FileItem> items, bool copyMode)
    {
        if (items == null || items.Count == 0) return;
        if (_open != null)
        {
            try { _open.Activate(); } catch (Exception __ex) { Log.Swallow(__ex); }
            return;
        }
        MovePickerWin w = new MovePickerWin(host, items, copyMode);
        _open = w;
        try { w.Show(); }
        catch (Exception ex) { _open = null; Log.Write("picker open fail " + ex.Message); }
    }

    /// <summary>离屏渲染自己（无鼠标环境验收用）：DESKDRAWER_PICKSHOT=&lt;png 路径&gt;。</summary>
    internal void ShotTo(string path)
    {
        try
        {
            UpdateLayout();
            double sx = 1.0, sy = 1.0;
            try { DpiScale d = VisualTreeHelper.GetDpi(this); sx = d.DpiScaleX; sy = d.DpiScaleY; } catch (Exception ex) { Log.Swallow(ex); }
            int w = (int)Math.Ceiling(ActualWidth * sx), h = (int)Math.Ceiling(ActualHeight * sy);
            if (w <= 0 || h <= 0) { Log.Write("pickshot skip size=0"); return; }
            RenderTargetBitmap rtb = new RenderTargetBitmap(w, h, 96 * sx, 96 * sy, PixelFormats.Pbgra32);
            rtb.Render(this);
            PngBitmapEncoder enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read))
                enc.Save(fs);
            Log.Write("pickshot ok " + path + " " + w + "x" + h + " rows=" + _rows.Count + " cwd=" + _cwd);
        }
        catch (Exception ex) { Log.Write("pickshot fail " + ex.GetType().Name + " " + ex.Message); }
    }

    internal static bool IsOpen() { return _open != null; }

    MovePickerWin(IMovePickerHost host, List<FileItem> items, bool copyMode)
    {
        _host = host;
        _s = host.Settings;
        _items = new List<FileItem>(items);
        _copyMode = copyMode;

        Title = copyMode ? "复制到" : "移动到";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        Topmost = true;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.Manual;
        SizeToContent = SizeToContent.Manual;
        Width = 600;
        Height = 690;
        FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI");
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        System.Windows.Media.RenderOptions.SetClearTypeHint(this, System.Windows.Media.ClearTypeHint.Enabled);

        RECT wa = new RECT();
        double waw = SystemParameters.WorkArea.Width, wah = SystemParameters.WorkArea.Height;
        double wal = SystemParameters.WorkArea.Left, wat = SystemParameters.WorkArea.Top;
        Left = Math.Max(wal + 24, wal + waw - Settings.NormalizeDrawerWidth(_s.DrawerWidth) - Width - 24);
        Top = Math.Min(wat + wah - Height - 24, wat + 80);

        _cwd = StartDir();
        Content = Build();
        Loaded += delegate
        {
            Rebuild();
            Fx.WindowPopIn(Content as FrameworkElement, 0.96, 170, 8);   // v110: 打开 0.96->1 + 上移 8 DIP 淡入
            try { Activate(); } catch (Exception __ex) { Log.Swallow(__ex); }
            if (_search != null) { _search.Focus(); }
            Log.Write("picker open " + (copyMode ? "copy" : "move") + " n=" + _items.Count + " cwd=" + _cwd);
            string __shot = Environment.GetEnvironmentVariable("DESKDRAWER_PICKSHOT");
            if (!string.IsNullOrEmpty(__shot))
            {
                DispatcherTimer __tm = new DispatcherTimer();
                __tm.Interval = TimeSpan.FromMilliseconds(1200);
                __tm.Tick += delegate
                {
                    __tm.Stop();
                    ShotTo(__shot);
                    try { Close(); } catch (Exception __ex) { Log.Swallow(__ex); }
                    Application.Current.Shutdown();
                };
                __tm.Start();
            }
        };
        KeyDown += delegate(object s, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) { e.Handled = true; Close(); return; }
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                Commit(_hi);
                return;
            }
            if (e.Key == Key.Back && !SearchFocused())
            {
                e.Handled = true;
                UpOne();
                return;
            }
        };
        // v113 P0-A: 关闭先播 180ms 缩放淡出再真关（提交中 / 截图钩子 / reduced-motion 直通）
        Closing += delegate(object s, CancelEventArgs e)
        {
            if (_fxClosing || _committing) return;
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DESKDRAWER_PICKSHOT"))) return;
            FrameworkElement fe = Content as FrameworkElement;
            if (fe == null || Fx.ReducedMotion) return;
            e.Cancel = true;
            _fxClosing = true;
            Fx.WindowPopOut(fe, Fx.CloseWindow, delegate
            {
                try { Close(); } catch (Exception __ex) { Log.Swallow(__ex); }
            });
        };
        Closed += delegate(object s, EventArgs e)
        {
            _open = null;
            try { _s.MoveLastDir = _cwd; _s.Save(); } catch (Exception __ex) { Log.Swallow(__ex); }
        };
        // v107f: 窗口失活（点外部/Alt+Tab）自动关闭；提交中（冲突确认子窗 ShowDialog 会让本窗失活）与截图钩子除外
        Deactivated += delegate(object s, EventArgs e)
        {
            if (_committing) return;
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DESKDRAWER_PICKSHOT"))) return;
            Log.Write("picker auto close (deactivated)");
            try { Close(); } catch (Exception __ex) { Log.Swallow(__ex); }
        };
        MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed && !(e.OriginalSource is TextBox)) { try { DragMove(); } catch (Exception __ex) { Log.Swallow(__ex); } }
        };
    }

    bool SearchFocused()
    {
        return _search != null && _search.IsKeyboardFocusWithin;
    }

    string StartDir()
    {
        try
        {
            if (_s.MoveLastDir != null && _s.MoveLastDir.Length > 0 && Directory.Exists(_s.MoveLastDir)) return _s.MoveLastDir;
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        return PathUtil.DesktopPath;
    }

    // ── 界面骨架 ─────────────────────────────────────────────
    Brush B(string hex) { return Ui.Br(hex); }

    UIElement Build()
    {
        Grid outer = new Grid();
        outer.Margin = new Thickness(18);
        Border card = new Border();
        card.Background = B(LegacyHex.XFF161B25);
        card.BorderBrush = B(LegacyHex.X33FFFFFF);
        card.BorderThickness = new Thickness(1);
        card.CornerRadius = new CornerRadius(Ui.RLg);
        outer.Children.Add(card);

        Grid g = new Grid();
        g.RowDefinitions.Add(Row(46));   // 标题
        g.RowDefinitions.Add(Row(38));   // 面包屑
        g.RowDefinitions.Add(Row(44));   // 搜索
        g.RowDefinitions.Add(Star());    // 列表
        g.RowDefinitions.Add(Row(54));   // 动作
        card.Child = g;

        // 标题
        Grid head = new Grid();
        head.Margin = new Thickness(16, 10, 12, 6);
        head.ColumnDefinitions.Add(ColStar());
        head.ColumnDefinitions.Add(Col(GridLength.Auto));
        StackPanel hl = new StackPanel();
        hl.Orientation = Orientation.Horizontal;
        hl.VerticalAlignment = VerticalAlignment.Center;
        hl.Children.Add(Ui.Txt(_copyMode ? "复制到…" : "移动到…", Ui.FsSection, B(LegacyHex.XF2F6FD), FontWeights.SemiBold));
        TextBlock cnt = Ui.Txt("  " + _items.Count + " 项", Ui.FsLabel, B(LegacyHex.X9AABC4), FontWeights.Normal);
        cnt.VerticalAlignment = VerticalAlignment.Center;
        hl.Children.Add(cnt);
        Grid.SetColumn(hl, 0);
        head.Children.Add(hl);
        TextBlock x = Ui.Md("\uE711", 12, B(LegacyHex.XA9B8CE));
        x.VerticalAlignment = VerticalAlignment.Center;
        x.Margin = new Thickness(0, 0, 6, 0);
        x.Cursor = Cursors.Hand;
        x.MouseLeftButtonUp += delegate { Close(); };
        Grid.SetColumn(x, 1);
        head.Children.Add(x);
        Grid.SetRow(head, 0);
        g.Children.Add(head);

        // 面包屑
        Grid cr = new Grid();
        cr.Margin = new Thickness(12, 0, 12, 6);
        cr.ColumnDefinitions.Add(Col(GridLength.Auto));
        cr.ColumnDefinitions.Add(ColStar());
        Border up = SmallBtn("\uE74A", "上一级");
        up.Margin = new Thickness(0, 0, 8, 0);
        up.MouseLeftButtonUp += delegate { UpOne(); };
        Grid.SetColumn(up, 0);
        cr.Children.Add(up);
        _crumb = new StackPanel();
        _crumb.Orientation = Orientation.Horizontal;
        _crumb.VerticalAlignment = VerticalAlignment.Center;
        ScrollViewer crs = new ScrollViewer();
        crs.HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden;
        crs.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
        crs.Content = _crumb;
        Grid.SetColumn(crs, 1);
        cr.Children.Add(crs);
        Grid.SetRow(cr, 1);
        g.Children.Add(cr);

        // 搜索
        Border sb = new Border();
        sb.Margin = new Thickness(12, 0, 12, 8);
        sb.Height = 36;
        sb.Background = B(LegacyHex.X1AFFFFFF);
        sb.BorderBrush = B(LegacyHex.X22FFFFFF);
        sb.BorderThickness = new Thickness(1);
        sb.CornerRadius = new CornerRadius(Ui.RMd);
        Grid sg = new Grid();
        sg.ColumnDefinitions.Add(Col(GridLength.Auto));
        sg.ColumnDefinitions.Add(ColStar());
        sg.ColumnDefinitions.Add(Col(GridLength.Auto));
        TextBlock mag = Ui.Md("\uE721", 11.5, UiTheme.Text3);
        mag.Margin = new Thickness(10, 0, 6, 0);
        mag.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(mag, 0);
        sg.Children.Add(mag);
        _search = new TextBox();
        _search.Background = Brushes.Transparent;
        _search.BorderThickness = new Thickness(0);
        _search.Foreground = B(LegacyHex.XF2F6FD);
        _search.CaretBrush = B(LegacyHex.XF2F6FD);
        _search.FontSize = Ui.FsLabel;
        _search.VerticalContentAlignment = VerticalAlignment.Center;
        _search.TextChanged += delegate
        {
            _query = _search.Text == null ? "" : _search.Text;
            Rebuild();
        };
        _search.PreviewKeyDown += delegate(object s, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) { e.Handled = true; Commit(_hi); }
            else if (e.Key == Key.Escape && _query.Length > 0) { e.Handled = true; _search.Text = ""; }
        };
        Grid.SetColumn(_search, 1);
        sg.Children.Add(_search);
        _placeholder = Ui.Txt("搜索目录（支持拼音首字母）", Ui.FsLabel, UiTheme.Text3, FontWeights.Normal);
        _placeholder.Margin = new Thickness(0, 0, 0, 0);
        _placeholder.VerticalAlignment = VerticalAlignment.Center;
        _placeholder.IsHitTestVisible = false;
        Grid.SetColumn(_placeholder, 1);
        sg.Children.Add(_placeholder);
        sb.Child = sg;
        Grid.SetRow(sb, 2);
        g.Children.Add(sb);

        // 列表
        _listBox = new StackPanel();
        _listBox.Margin = new Thickness(8, 0, 8, 4);
        _scroll = new ScrollViewer();
        _scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        _scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        _scroll.Content = _listBox;
        _scroll.Margin = new Thickness(4, 0, 2, 0);
        Ui.DarkScrollBars(_scroll);
        Grid.SetRow(_scroll, 3);
        g.Children.Add(_scroll);

        // 底部
        Grid foot = new Grid();
        foot.Margin = new Thickness(14, 6, 14, 12);
        foot.ColumnDefinitions.Add(ColStar());
        foot.ColumnDefinitions.Add(Col(GridLength.Auto));
        foot.ColumnDefinitions.Add(Col(GridLength.Auto));
        foot.ColumnDefinitions.Add(Col(GridLength.Auto));
        _footName = Ui.Txt("", Ui.FsLabel, UiTheme.Text3, FontWeights.Normal);
        _footName.VerticalAlignment = VerticalAlignment.Center;
        _footName.TextTrimming = TextTrimming.CharacterEllipsis;
        Grid.SetColumn(_footName, 0);
        foot.Children.Add(_footName);

        Border mk = ActionBtn("新建文件夹", LegacyHex.X1AFFFFFF, LegacyHex.XDCE9FF);
        mk.Margin = new Thickness(8, 0, 6, 0);
        mk.MouseLeftButtonUp += delegate { NewFolder(); };
        Grid.SetColumn(mk, 1);
        foot.Children.Add(mk);

        Border cancel = ActionBtn("取消", LegacyHex.X1AFFFFFF, LegacyHex.XC2D0E4);
        cancel.Margin = new Thickness(0, 0, 6, 0);
        cancel.MouseLeftButtonUp += delegate { Close(); };
        Grid.SetColumn(cancel, 2);
        foot.Children.Add(cancel);

        _okBtn = ActionBtn(_copyMode ? "复制到此" : "移动到此", LegacyHex.X2C5BD6, LegacyHex.XFFFFFF);
        _okText = (TextBlock)_okBtn.Child;
        _okBtn.MouseLeftButtonUp += delegate { Commit(_hi); };
        Grid.SetColumn(_okBtn, 3);
        foot.Children.Add(_okBtn);

        Grid.SetRow(foot, 4);
        g.Children.Add(foot);

        return outer;
    }

    static RowDefinition Row(double h) { RowDefinition r = new RowDefinition(); r.Height = new GridLength(h); return r; }
    static RowDefinition Star() { RowDefinition r = new RowDefinition(); r.Height = new GridLength(1, GridUnitType.Star); return r; }
    static ColumnDefinition ColStar() { return Col(new GridLength(1, GridUnitType.Star)); }
    static ColumnDefinition Col(GridLength w) { ColumnDefinition c = new ColumnDefinition(); c.Width = w; return c; }

    Border SmallBtn(string glyph, string tip)
    {
        Border b = new Border();
        b.Width = 26; b.Height = 26;
        b.CornerRadius = new CornerRadius(Ui.RCtrl);
        b.Background = B(LegacyHex.X1AFFFFFF);
        b.BorderBrush = B(LegacyHex.X22FFFFFF);
        b.BorderThickness = new Thickness(1);
        b.Cursor = Cursors.Hand;
        TextBlock t = Ui.Md(glyph, 10.5, B(LegacyHex.XC2D0E4));
        t.HorizontalAlignment = HorizontalAlignment.Center;
        t.VerticalAlignment = VerticalAlignment.Center;
        b.Child = t;
        if (tip != null) b.ToolTip = tip;
        b.MouseEnter += delegate { b.Background = B(LegacyHex.X2EFFFFFF); };
        b.MouseLeave += delegate { b.Background = B(LegacyHex.X1AFFFFFF); };
        return b;
    }

    Border ActionBtn(string text, string bg, string fg)
    {
        Border b = new Border();
        b.Height = 30;
        b.Padding = new Thickness(14, 0, 14, 0);
        b.CornerRadius = new CornerRadius(Ui.RCtrl);
        b.Background = B(bg);
        b.Cursor = Cursors.Hand;
        TextBlock t = Ui.Txt(text, Ui.FsLabel, B(fg), FontWeights.SemiBold);
        t.VerticalAlignment = VerticalAlignment.Center;
        t.HorizontalAlignment = HorizontalAlignment.Center;
        b.Child = t;
        return b;
    }

    // ── 列表重建 ─────────────────────────────────────────────
    void Rebuild()
    {
        if (_listBox == null) return;
        _listBox.Children.Clear();
        _rows.Clear();
        _rowBox.Clear();
        _hi = null;

        if (_placeholder != null)
        {
            _placeholder.Visibility = (_query != null && _query.Length > 0) ? Visibility.Collapsed : Visibility.Visible;
        }

        string q = (_query == null ? "" : _query.Trim());
        if (q.Length > 0)
        {
            Group("搜索结果");
            List<Target> hit = SearchTargets(q);
            if (hit.Count == 0) Hint("没有匹配的目录");
            else foreach (Target t in hit) AddRow(t);
        }
        else
        {
            Group("当前");
            AddRow(SelfTarget());
            if (Pins().Count > 0)
            {
                Group("常用（右键目录可钉住）");
                foreach (Target t in Pins()) AddRow(t);
            }
            Group("子文件夹");
            List<Target> subs = Subdirs(_cwd);
            if (subs.Count == 0) Hint("这里没有子文件夹，可以直接移到当前文件夹");
            else foreach (Target t in subs) AddRow(t);
        }

        BuildCrumbs();
        if (_footName != null) _footName.Text = (_copyMode ? "复制" : "移动") + " " + _items.Count + " 项 → " + NameOf(_cwd);
        if (_okText != null) _okText.Text = _copyMode ? "复制到此" : "移动到此";

        Target first = null;
        foreach (Target t in _rows) { first = t; break; }
        if (first != null) SetHi(first);
        if (_search != null && !SearchFocused() && _hi != null) { }
    }

    void Group(string text)
    {
        TextBlock t = Ui.Txt(text, Ui.FsLabel, UiTheme.Text3, FontWeights.Normal);
        t.Margin = new Thickness(12, 10, 12, 5);
        _listBox.Children.Add(t);
    }

    void Hint(string text)
    {
        TextBlock t = Ui.Txt(text, Ui.FsLabel, UiTheme.Text3, FontWeights.Normal);
        t.Margin = new Thickness(14, 6, 12, 10);
        _listBox.Children.Add(t);
    }

    void AddRow(Target t)
    {
        _rows.Add(t);

        Border box = new Border();
        box.CornerRadius = new CornerRadius(Ui.RRow);
        box.Padding = new Thickness(10, 6, 10, 6);
        box.Margin = new Thickness(2, 1, 2, 1);
        box.Background = Brushes.Transparent;
        box.Cursor = Cursors.Hand;
        box.Tag = t;
        try
        {
            if (Directory.Exists(t.Path))
                box.ToolTip = t.Pinned ? "右键：取消钉住（常用）" : "右键：钉住到常用";
        }
        catch (Exception __ex) { Log.Swallow(__ex); }

        Grid rg = new Grid();
        rg.ColumnDefinitions.Add(Col(GridLength.Auto));
        rg.ColumnDefinitions.Add(ColStar());
        rg.ColumnDefinitions.Add(Col(GridLength.Auto));

        FrameworkElement ic;
        BitmapSource ico = null;
        try { ico = Icons.Get(t.Path); } catch (Exception __ex) { Log.Swallow(__ex); }
        if (ico != null)
        {
            Image im = new Image();
            im.Source = ico;
            im.Width = 16;
            im.Height = 16;
            ic = im;
        }
        else ic = Ui.Md("\uE8B7", 13, B(t.Self ? LegacyHex.X9CC0FF : LegacyHex.XE7C35A));
        ic.VerticalAlignment = VerticalAlignment.Center;
        ic.Margin = new Thickness(0, 0, 9, 0);
        Grid.SetColumn(ic, 0);
        rg.Children.Add(ic);

        StackPanel nm = new StackPanel();
        nm.VerticalAlignment = VerticalAlignment.Center;
        TextBlock name = Ui.Txt(t.Label, Ui.FsLabel, B(LegacyHex.XF2F6FD), FontWeights.Normal);
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        nm.Children.Add(name);
        if (t.Tail != null && t.Tail.Length > 0)
        {
            TextBlock tail = Ui.Txt(t.Tail, Ui.FsLabel, B(LegacyHex.X8C9BB2), FontWeights.Normal);
            tail.TextTrimming = TextTrimming.CharacterEllipsis;
            nm.Children.Add(tail);
        }
        Grid.SetColumn(nm, 1);
        rg.Children.Add(nm);

        if (t.Pinned)
        {
            TextBlock pin = Ui.Md("\uE718", 9.5, UiTheme.AccentText);
            pin.VerticalAlignment = VerticalAlignment.Center;
            pin.Margin = new Thickness(6, 0, 2, 0);
            Grid.SetColumn(pin, 2);
            rg.Children.Add(pin);
        }

        box.Child = rg;

        box.MouseEnter += delegate { if (box.Tag != _hi) box.Background = B(LegacyHex.X14FFFFFF); };
        box.MouseLeave += delegate { if (box.Tag != _hi) box.Background = Brushes.Transparent; };
        box.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
        {
            Target tt = (Target)box.Tag;
            if (e.ClickCount >= 2)
            {
                e.Handled = true;
                if (tt.Self) Commit(tt);
                else Enter(tt.Path);
                return;
            }
            SetHi(tt);
        };
        box.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e)
        {
            e.Handled = true;
            Target tt = (Target)box.Tag;
            try
            {
                if (tt == null || string.IsNullOrEmpty(tt.Path) || !Directory.Exists(tt.Path)) return;
                bool now = !IsPinned(tt.Path);
                if (now) _s.MovePins.Add(tt.Path);
                else
                {
                    for (int i = _s.MovePins.Count - 1; i >= 0; i--)
                        if (string.Equals(_s.MovePins[i], tt.Path, StringComparison.OrdinalIgnoreCase))
                            _s.MovePins.RemoveAt(i);
                }
                _s.Save();
                Log.Write("picker pin " + (now ? "on " : "off ") + tt.Path);
                Rebuild();
            }
            catch (Exception ex) { Log.Swallow(ex); }
        };

        _rowBox[t] = box;
        _listBox.Children.Add(box);
    }

    void SetHi(Target t)
    {
        Target old = _hi;
        _hi = t;
        Border b;
        if (old != null && _rowBox.TryGetValue(old, out b)) b.Background = Brushes.Transparent;
        if (t != null && _rowBox.TryGetValue(t, out b))
        {
            b.Background = UiTheme.AccentTint;
            try { b.BringIntoView(); } catch (Exception __ex) { Log.Swallow(__ex); }
        }
    }


    // ── 目录模型 ─────────────────────────────────────────────
    Target SelfTarget()
    {
        Target t = new Target();
        t.Path = _cwd;
        t.Label = "移到当前文件夹：" + NameOf(_cwd);
        t.Tail = FullTail(_cwd);
        t.Self = true;
        return t;
    }

    List<Target> Subdirs(string dir)
    {
        List<Target> list = new List<Target>();
        try
        {
            foreach (string d in Directory.GetDirectories(dir))
            {
                try
                {
                     // 仅名字与钉住状态，不碰内容
                    Target t = new Target();
                    t.Path = d;
                    t.Label = System.IO.Path.GetFileName(d);
                    t.Tail = "";
                    t.Pinned = IsPinned(d);
                    list.Add(t);
                }
                catch (Exception __ex) { Log.Swallow(__ex); }
            }
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        list.Sort(delegate(Target a, Target b) { return string.Compare(a.Label, b.Label, StringComparison.CurrentCultureIgnoreCase); });
        return list;
    }

    List<Target> Pins()
    {
        List<Target> list = new List<Target>();
        foreach (string p in _s.MovePins)
        {
            try { if (!Directory.Exists(p)) continue; }
            catch (Exception __ex) { Log.Swallow(__ex); continue; }
            Target t = new Target();
            t.Path = p;
            t.Label = NameOf(p);
            t.Tail = FullTail(p);
            t.Pinned = true;
            list.Add(t);
        }
        return list;
    }

    List<Target> SearchTargets(string q)
    {
        List<Target> list = new List<Target>();
        List<string> roots = new List<string>();
        roots.Add(PathUtil.DesktopPath);
        try { if (_s.ShelfPath != null && _s.ShelfPath.Length > 0) roots.Add(_s.ShelfPath); } catch (Exception __ex) { Log.Swallow(__ex); }
        HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string root in roots) Walk(root, q, list, seen, 0, 3);
        list.Sort(delegate(Target a, Target b)
        {
            int sa = Score(a.Label, q), sb = Score(b.Label, q);
            if (sa != sb) return sb - sa;
            return string.Compare(a.Label, b.Label, StringComparison.CurrentCultureIgnoreCase);
        });
        return list;
    }

    void Walk(string dir, string q, List<Target> list, HashSet<string> seen, int depth, int maxDepth)
    {
        if (list.Count >= 200 || depth > maxDepth) return;
        string[] subs;
        try { subs = Directory.GetDirectories(dir); }
        catch (Exception __ex) { Log.Swallow(__ex); return; }
        foreach (string d in subs)
        {
            if (list.Count >= 200) return;
            if (!seen.Add(d)) continue;
            string name = System.IO.Path.GetFileName(d);
            if (Score(name, q) > 0)
            {
                Target t = new Target();
                t.Path = d;
                t.Label = name;
                t.Tail = FullTail(d);
                t.Pinned = IsPinned(d);
                list.Add(t);
            }
            Walk(d, q, list, seen, depth + 1, maxDepth);
        }
    }

    static int Score(string name, string q)
    {
        if (name == null || q == null || q.Length == 0) return 0;
        if (string.Equals(name, q, StringComparison.OrdinalIgnoreCase)) return 100;
        if (name.IndexOf(q, StringComparison.OrdinalIgnoreCase) == 0) return 80;
        if (name.IndexOf(q, StringComparison.OrdinalIgnoreCase) > 0) return 60;
        string py = PathUtil.PyInitialsOf(name);
        if (py.Length > 0 && py.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) return 40;
        return 0;
    }

    string NameOf(string dir)
    {
        string d = dir.TrimEnd('\\');
        if (string.Equals(d, PathUtil.DesktopPath.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return "桌面";
        try
        {
            if (_s.ShelfPath != null)
            {
                string sh = _s.ShelfPath.TrimEnd('\\');
                if (string.Equals(d, sh, StringComparison.OrdinalIgnoreCase)) return "收纳夹";
            }
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        string n = System.IO.Path.GetFileName(d);
        return n == null || n.Length == 0 ? d : n;
    }

    string FullTail(string dir)
    {
        try
        {
            string home = System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile) + "\\";
            string d = dir.TrimEnd('\\');
            if (d.StartsWith(home, StringComparison.OrdinalIgnoreCase)) return d.Substring(home.Length).Replace('\\', '/');
            return d;
        }
        catch (Exception __ex) { Log.Swallow(__ex); return dir; }
    }

    bool IsPinned(string dir)
    {
        foreach (string p in _s.MovePins)
        {
            if (string.Equals(p, dir, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    // ── 面包屑 ───────────────────────────────────────────────
    void BuildCrumbs()
    {
        if (_crumb == null) return;
        _crumb.Children.Clear();
        List<string> chain = new List<string>();
        List<string> labels = new List<string>();
        string d = _cwd.TrimEnd('\\');
        List<string> parts = new List<string>();
        string cur = d;
        while (!string.IsNullOrEmpty(cur))
        {
            parts.Insert(0, cur);
            DirectoryInfo di = null;
            try { di = new DirectoryInfo(cur); } catch (Exception __ex) { Log.Swallow(__ex); break; }
            if (di.Parent == null) break;
            cur = di.Parent.FullName;
        }
        for (int i = 0; i < parts.Count; i++)
        {
            chain.Add(parts[i]);
            labels.Add(DisplayNameOf(parts[i]));
        }
        for (int i = 0; i < chain.Count; i++)
        {
            if (i > 0)
            {
                TextBlock sep = Ui.Txt(" / ", Ui.FsCaption, UiTheme.Text3, FontWeights.Normal);
                sep.VerticalAlignment = VerticalAlignment.Center;
                _crumb.Children.Add(sep);
            }
            string path = chain[i];
            bool last = (i == chain.Count - 1);
            TextBlock t = Ui.Txt(labels[i], Ui.FsLabel, B(last ? LegacyHex.XF2F6FD : LegacyHex.X9CC0FF), last ? FontWeights.SemiBold : FontWeights.Normal);
            t.VerticalAlignment = VerticalAlignment.Center;
            t.Margin = new Thickness(0, 0, 0, 0);
            if (!last)
            {
                t.Cursor = Cursors.Hand;
                t.MouseLeftButtonUp += delegate { Enter(path); };
            }
            _crumb.Children.Add(t);
        }
    }

    static string DisplayNameOf(string path)
    {
        try
        {
            W.SHFILEINFO shi = new W.SHFILEINFO();
            IntPtr ok = W.SHGetFileInfo(path, 0, ref shi, (uint)Marshal.SizeOf(typeof(W.SHFILEINFO)), 0x200);
            if (ok != IntPtr.Zero && !string.IsNullOrEmpty(shi.szDisplayName)) return shi.szDisplayName;
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        string n = System.IO.Path.GetFileName(path.TrimEnd('\\'));
        return n.Length > 0 ? n : path;
    }

    // ── 动作 ─────────────────────────────────────────────────
    void Enter(string dir)
    {
        if (dir == null || dir.Length == 0) return;
        try { if (!Directory.Exists(dir)) return; } catch (Exception __ex) { Log.Swallow(__ex); return; }
        _cwd = dir;
        if (_search != null) _search.Text = "";
        _query = "";
        Rebuild();
    }

    void UpOne()
    {
        try
        {
            DirectoryInfo di = new DirectoryInfo(_cwd);
            if (di.Parent != null) Enter(di.Parent.FullName);
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

    void NewFolder()
    {
        try
        {
            string name = "新建文件夹";
            string full = System.IO.Path.Combine(_cwd, name);
            int i = 2;
            while (Directory.Exists(full)) { full = System.IO.Path.Combine(_cwd, name + " (" + i + ")"); i++; }
            Directory.CreateDirectory(full);
            Log.Write("picker newdir " + full);
            _cwd = full;
            if (_search != null) _search.Text = "";
            _query = "";
            Rebuild();
        }
        catch (Exception ex) { Log.Write("picker newdir fail " + ex.Message); }
    }

    void Commit(Target t)
    {
        string dest = t == null ? _cwd : t.Path;
        if (dest == null || dest.Length == 0) return;
        if (_committing) return;
        _committing = true;
        string label = NameOf(dest);
        try
        {
            if (_copyMode) _host.PickerCopy(_items, dest, label);
            else _host.PickerMove(_items, dest, label);

            _s.MoveLastDir = _cwd;
            Remember(dest);
            _s.Save();
            Log.Write("picker done " + (_copyMode ? "copy" : "move") + " n=" + _items.Count + " -> " + dest);
            _host.Toast((_copyMode ? "已复制 " : "已移动 ") + _items.Count + " 项 → 「" + label + "」", 2600, null);
        }
        catch (Exception ex) { Log.Write("picker commit fail " + ex.Message); }
        finally { _committing = false; }
        Close();
        try { _host.AfterPicker(); } catch (Exception __ex) { Log.Swallow(__ex); }
    }

    void Remember(string dest)
    {
        try
        {
            _s.MoveRecent.RemoveAll(delegate(string p) { return string.Equals(p, dest, StringComparison.OrdinalIgnoreCase); });
            _s.MoveRecent.Insert(0, dest);
            while (_s.MoveRecent.Count > 6) _s.MoveRecent.RemoveAt(_s.MoveRecent.Count - 1);
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

    // 供自检用：面包屑层数（不弹窗）
    internal static int CrumbCount(string dir)
    {
        if (dir == null || dir.Length == 0) return 0;
        int n = 0;
        string cur = dir.TrimEnd('\\');
        while (!string.IsNullOrEmpty(cur))
        {
            n++;
            try
            {
                DirectoryInfo di = new DirectoryInfo(cur);
                if (di.Parent == null) break;
                cur = di.Parent.FullName;
            }
            catch (Exception __ex) { Log.Swallow(__ex); break; }
        }
        return n;
    }

    struct RECT { public int Left, Top, Right, Bottom; }
}
