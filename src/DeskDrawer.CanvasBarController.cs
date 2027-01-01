using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

/// <summary>
/// v164-canvasbarctl: 标准抽屉的画布条 / 画布筛选 / 范围计数 / 画布菜单与增删改
/// （从 CanvasWorkbench partial 拆出，宿主契约 ICanvasBarHost；工作台画布墙仍留在壳 / WbShell）。
/// </summary>
sealed class CanvasBarController
{
    readonly ICanvasBarHost _h;
    public CanvasBarController(ICanvasBarHost h) { _h = h; }

    // v231-canvasjump: 标准抽屉的画布 chips 改为「全部视图内的目录锚点」——
    // 点击只平滑滚到对应分组并短暂点亮组头，不再把列表过滤成单一画布；工作台仍走原筛选。
    DispatcherTimer _jumpTimer;
    DispatcherTimer _hlTimer;
    double _jumpFrom;
    double _jumpTo;
    int _jumpStartTick;
    int _jumpDurMs;
    Border _hlHeader;
    readonly List<RespChip> _respChips = new List<RespChip>();
    bool _respCompact;
    bool _respFitScheduled;
    bool _respHooked;
    ScrollViewer _respScroller;
    bool _respOverflow;

    internal static bool ShouldJumpCanvas(bool workbenchOpen, bool hasSearch)
    {
        return !workbenchOpen && !hasSearch;
    }

    internal static string ItemScopeOf(FileItem it)
    {
        return PathUtil.ItemScope(it);
    }

    internal string ScopeNow()
    {
        return _h.CanvasTab == 1 ? CanvasStore.ScopeFile : CanvasStore.ScopeApp;
    }

    internal string ActiveCanvasFilterFor(string scope)
    {
        if (!_h.CanvasWorkbenchOpen) return "";   // v231: 标准抽屉永远是「全部」视图
        if (_h.CanvasFilterScope != scope) return "";
        string cf = _h.CanvasFilter ?? "";
        if (cf.Length > 0 && cf != CanvasStore.FilterUngrouped && CanvasStore.Find(scope, cf) == null) return "";
        return cf;
    }

    internal string ActiveCanvasFilter()
    {
        if (_h.CanvasTab > 1) return "";
        return ActiveCanvasFilterFor(ScopeNow());
    }

    // ================= 标准抽屉：画布条 =================

    internal void BuildCanvasBar(Grid grid)
    {
        // v131 Shell v2: 画布条 32 DIP 单行（无新建按钮——新建画布入口在页签行右端「＋ 画布」与更多菜单）
        Grid wrap = new Grid();
        wrap.Height = 32;
        wrap.Margin = new Thickness(0, 10, 0, 0);
        wrap.Visibility = Visibility.Collapsed;
        wrap.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        ScrollViewer sv = new ScrollViewer();
        sv.FocusVisualStyle = null;   // v228: 不显示系统虚线焦点框
        sv.HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden;
        sv.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
        sv.Margin = new Thickness(0, 0, 0, 0);
        Ui.DarkScrollBars(sv);
        ScrollFx.SetHideHorizontalBar(sv, true);
        StackPanel chips = new StackPanel();
        chips.Orientation = Orientation.Horizontal;
        chips.VerticalAlignment = VerticalAlignment.Center;
        chips.Background = Brushes.Transparent;
        sv.Content = chips;
        Grid.SetColumn(sv, 0);
        wrap.Children.Add(sv);
        Grid.SetRow(wrap, 3);
        grid.Children.Add(wrap);
        _h.CanvasBarWrap = wrap;
        _h.CanvasChips = chips;
        _respScroller = sv;
        if (!_respHooked)
        {
            _respHooked = true;
            wrap.SizeChanged += RespBarSizeChanged;
            wrap.Loaded += delegate { ScheduleRespFit(); };
            wrap.PreviewMouseWheel += RespBarPreviewWheel;
        }
    }

    void RespBarSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (Math.Abs(e.NewSize.Width - e.PreviousSize.Width) > 0.01) ScheduleRespFit();
    }

    void RespBarPreviewWheel(object sender, MouseWheelEventArgs e)
    {
        RespChip.HandleHorizontalWheel(_respScroller, e, "resp wheel canvas");
    }

    void ScheduleRespFit()
    {
        if (_respFitScheduled) return;
        StackPanel chips = _h.CanvasChips;
        if (chips == null) return;
        _respFitScheduled = true;
        chips.Dispatcher.BeginInvoke(new Action(delegate
        {
            _respFitScheduled = false;
            ApplyRespFit();
        }), DispatcherPriority.ApplicationIdle);
    }

    void ApplyRespFit()
    {
        Grid wrap = _h.CanvasBarWrap;
        if (wrap == null || _h.CanvasChips == null) return;
        if (wrap.Visibility != Visibility.Visible) return;
        double avail = wrap.ActualWidth;
        if (avail <= 1.0) return;
        double total = 0;
        double compactTotal = 0;
        foreach (RespChip c in _respChips) { total += c.FullWidth; compactTotal += c.CompactWidth; }
        bool compact = RespChip.ForceCompact || RespChip.NeedsCompact(total, avail);
        bool changed = compact != _respCompact;
        if (changed)
        {
            _respCompact = compact;
            foreach (RespChip c in _respChips) c.SetCompact(compact);
        }
        // v242b: 紧凑了还放不下 → 保留横向滚动（细滚动条只在真的溢出时出现），并给滚动条让出高度
        bool overflow = RespChip.NeedsScroll(compact, compactTotal, avail);
        if (_respScroller != null)
        {
            // v274-scrollfx: 横向滚动条由 ScrollFx 覆盖绘制（不占布局），原生条恒隐藏
            if (_respScroller.HorizontalScrollBarVisibility != ScrollBarVisibility.Hidden) _respScroller.HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden;
        }
        double wantH = 32.0;
        if (Math.Abs(wrap.Height - wantH) > 0.1) wrap.Height = wantH;
        if (changed || overflow != _respOverflow)
        {
            _respOverflow = overflow;
            Log.Write("resp chips canvas compact=" + (compact ? "1" : "0") + " total=" + ((int)Math.Round(total)) + " avail=" + ((int)Math.Round(avail)) + " cov=" + (overflow ? "1" : "0") + " ctot=" + ((int)Math.Round(compactTotal)) + " n=" + _respChips.Count);
        }
    }

    // v130 hotfix A #3: 画布条只在「应用/文件页 且 当前页签作用域已有自定义画布」时出现；
    // 无画布时不占整行（新建画布入口移到 底栏「更多」菜单 / 卡片右键「加入画布…」/ 工作台）
    internal static bool CanvasBarVisible(int tab, int canvasCount)
    {
        return tab <= 1 && canvasCount > 0;
    }

    // v130 hotfix A #3: 「全部」计数与页签计数（UpdateTabCounts）同口径——按当前页签作用域、含虚拟应用项、尊重 app/file 覆盖；
    // 修复旧 bug：旧实现只数 _items 里的真实项（48 应用 + 17 文件 = 65），与页签「应用 51」矛盾。
    internal static int CanvasScopeCount(int tab, List<FileItem> pool, IDictionary<string, string> overrides)
    {
        if (pool == null || tab > 1) return 0;
        int n = 0;
        foreach (FileItem it in pool)
        {
            if (it == null) continue;
            string ov = null;
            if (overrides != null) overrides.TryGetValue(it.Path, out ov);
            bool app = PathUtil.IsAppItem(it);
            if (ov == "app") app = true;
            else if (ov == "file") app = false;
            if (tab == 0 ? app : !app) n++;
        }
        return n;
    }

    internal void RebuildCanvasBar()
    {
        Grid wrap = _h.CanvasBarWrap;
        StackPanel chips = _h.CanvasChips;
        if (wrap == null || chips == null) return;
        StopJumpTimer();
        ClearHighlight();
        int tab = _h.CanvasTab;
        string scope = ScopeNow();
        List<CanvasDef> defs = CanvasStore.GetFor(scope);
        bool show = CanvasBarVisible(tab, defs.Count);
        wrap.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        if (!_h.CanvasWorkbenchOpen)
        {
            // v231: 标准抽屉不再保存画布筛选态（「全部」恒选中）
            _h.CanvasFilter = "";
            _h.CanvasFilterScope = "";
        }
        if (tab <= 1 && defs.Count == 0)
        {
            // 删除最后一块画布 / 本来就没有画布：清掉本作用域的筛选残留，避免旧 _canvasFilter 残留到重建后的卡片列表
            if (_h.CanvasFilterScope == scope) { _h.CanvasFilter = ""; _h.CanvasFilterScope = ""; }
        }
        if (!show)
        {
            chips.Children.Clear();
            _respChips.Clear();
            _respCompact = false;
            _respOverflow = false;
            if (_respScroller != null) _respScroller.HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden;
            wrap.Height = 32;
            return;
        }
        string cur = ActiveCanvasFilterFor(scope);
        if (cur.Length > 0 && _h.CanvasFilterScope == scope) _h.CanvasFilter = cur;
        chips.Children.Clear();
        _respChips.Clear();
        bool wasCompact = _respCompact;
        List<FileItem> items = _h.CanvasItems;
        Settings st = _h.CanvasSettings;
        IDictionary<string, string> ov = st == null ? null : st.Overrides;
        int elig = CanvasScopeCount(tab, items, ov);
        bool allOn = cur.Length == 0;
        RespChip allChip = MakeCanvasChip("全部", "", elig, scope, true, allOn);
        chips.Children.Add(allChip);
        _respChips.Add(allChip);
        foreach (CanvasDef c in defs)
        {
            RespChip cc = MakeCanvasChip(c.Name, c.Id, CanvasStore.CountIn(scope, c.Id, items), scope, false, cur == c.Id);
            chips.Children.Add(cc);
            _respChips.Add(cc);
        }
        // v131 Shell v2: 「未分组」仅在确有未归组项时置于末尾（画布 + 未分组 = 全部，计数守恒）
        int un = CanvasUngroupedCount(tab, scope, items, ov);
        if (un > 0)
        {
            RespChip uc = MakeCanvasChip("未分组", CanvasStore.FilterUngrouped, un, scope, false, cur == CanvasStore.FilterUngrouped);
            chips.Children.Add(uc);
            _respChips.Add(uc);
        }
        foreach (RespChip rc in _respChips) rc.SetCompact(wasCompact);
        ScheduleRespFit();
    }

    // v131 Shell v2: 当前页签作用域里尚未归入任何画布的项数（与页签同口径：应用/文件区分 + Overrides + 含虚拟项）
    internal static int CanvasUngroupedCount(int tab, string scope, List<FileItem> pool, IDictionary<string, string> overrides)
    {
        if (pool == null || tab > 1) return 0;
        int n = 0;
        foreach (FileItem it in pool)
        {
            if (it == null) continue;
            string ov = null;
            if (overrides != null) overrides.TryGetValue(it.Path, out ov);
            bool app = PathUtil.IsAppItem(it);
            if (ov == "app") app = true;
            else if (ov == "file") app = false;
            if (tab == 0 ? !app : app) continue;
            if (CanvasStore.CanvasOf(scope, it).Length == 0) n++;
        }
        return n;
    }

    // v232: 画布 + 未分组 chip 的拖放目标 id（未分组 = null，由 AssignKeys 负责移出映射）
    internal static string ChipDropTarget(string filterId)
    {
        if (string.IsNullOrEmpty(filterId) || filterId == CanvasStore.FilterUngrouped) return null;
        return filterId;
    }

    RespChip MakeCanvasChip(string text, string filterId, int count, string scope, bool isAll, bool on)
    {
        // v131 Shell v2: chip 28 高 / 圆角 8 / 间距 6 / 色点 6 / 名 12 / 计数 11；选中 accentTint+accent 边，未选 bg1+hairline
        // v244: 统一胶囊 + 霜白玻璃；整条放不下 → 紧凑（色点 + 首字 + 计数），悬停展开余下名字。
        RespChip b = new RespChip();
        b.Height = 28;
        b.CornerRadius = new CornerRadius(RespChip.PillRadius);
        b.Padding = new Thickness(8, 0, 8, 0);
        b.Margin = new Thickness(0, 0, 6, 0);
        b.BorderThickness = new Thickness(1);
        b.Cursor = Cursors.Hand;
        b.VerticalAlignment = VerticalAlignment.Center;

        Brush dotBrush = isAll ? (Brush)UiTheme.Accent : Ui.Br(CanvasStore.ColorFor(scope, filterId));
        Brush inkBrush = on ? (Brush)UiTheme.AccentText : UiTheme.Text1;

        StackPanel full = new StackPanel();
        full.Orientation = Orientation.Horizontal;
        full.VerticalAlignment = VerticalAlignment.Center;
        full.Children.Add(RespChip.MakeDot(dotBrush, 5));
        TextBlock tn = Ui.Txt(text, Ui.FsLabel, inkBrush, on ? FontWeights.SemiBold : FontWeights.Normal);
        tn.VerticalAlignment = VerticalAlignment.Center;
        tn.TextTrimming = TextTrimming.CharacterEllipsis;
        tn.MaxWidth = 110;
        full.Children.Add(tn);
        TextBlock tc = Ui.Txt(count.ToString(), Ui.FsCaption, UiTheme.Text3, FontWeights.Normal);
        tc.VerticalAlignment = VerticalAlignment.Center;
        tc.Margin = new Thickness(5, 0, 0, 0);
        full.Children.Add(tc);

        StackPanel compact = new StackPanel();
        compact.Orientation = Orientation.Horizontal;
        compact.VerticalAlignment = VerticalAlignment.Center;
        compact.Children.Add(RespChip.MakeDot(dotBrush, 3));
        string first, rest;
        RespChip.SplitLabel(text, out first, out rest);
        TextBlock firstTb = Ui.Txt(first, Ui.FsLabel, inkBrush, FontWeights.SemiBold);
        firstTb.VerticalAlignment = VerticalAlignment.Center;
        compact.Children.Add(firstTb);
        TextBlock restTb = Ui.Txt(rest, Ui.FsLabel, inkBrush, FontWeights.SemiBold);
        restTb.VerticalAlignment = VerticalAlignment.Center;
        restTb.Margin = new Thickness(0);
        Border slot = new Border();
        slot.ClipToBounds = true;
        slot.Width = 0;
        slot.VerticalAlignment = VerticalAlignment.Center;
        slot.Child = restTb;
        compact.Children.Add(slot);
        TextBlock tcc = Ui.Txt(count.ToString(), Ui.FsCaption, UiTheme.Text3, FontWeights.Normal);
        tcc.VerticalAlignment = VerticalAlignment.Center;
        tcc.Margin = new Thickness(4, 0, 0, 0);
        compact.Children.Add(tcc);
        b.Init(full, compact, slot, text, new Thickness(6, 0, 6, 0), new Thickness(0, 0, 4, 0));
        b.SetGlassActive(on);
        string sc = scope;
        string fid = filterId ?? "";
        b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
        {
            e.Handled = true;
            SetCanvasFilter(sc, fid);
        };
        // v232: 把卡片拖到画布/未分组 chip 上直接归类（与工作台「加入画布」等价；新建画布仍只在工作台）
        if (!isAll)
        {
            b.AllowDrop = true;
            bool hot = false;
            b.DragOver += delegate(object s, DragEventArgs e)
            {
                if (!e.Data.GetDataPresent(_h.CanvasDragKeysFormat)) { e.Effects = DragDropEffects.None; e.Handled = true; return; }
                if (!hot) { hot = true; b.SetGlassDrop(true); }
                e.Effects = DragDropEffects.Move;
                e.Handled = true;
            };
            b.DragLeave += delegate
            {
                if (hot) { hot = false; b.SetGlassDrop(false); }
            };
            b.Drop += delegate(object s, DragEventArgs e)
            {
                if (hot) { hot = false; b.SetGlassDrop(false); }
                string[] keys = e.Data.GetDataPresent(_h.CanvasDragKeysFormat) ? e.Data.GetData(_h.CanvasDragKeysFormat) as string[] : null;
                if (keys == null || keys.Length == 0) { e.Effects = DragDropEffects.None; e.Handled = true; return; }
                e.Handled = true;
                e.Effects = DragDropEffects.Move;
                string target = ChipDropTarget(fid);
                int n = CanvasStore.AssignKeys(sc, keys, target);
                Log.Write("canvas chip drop scope=" + sc + " target=" + (target ?? "__ungrouped__") + " n=" + n + " keys=" + string.Join(",", keys));
                _h.CanvasInternalDropped = true;
                string tname = target == null ? "未分组" : CanvasStore.NameFor(sc, target);
                _h.ShowToast(n > 0 ? "已归入「" + tname + "」· " + n + " 项" : "这些项目已在「" + tname + "」");
            };
        }
        // v215: 标准抽屉的画布 chip 不带改画布布局的右键菜单（布局管理留在工作台）
        // v231: 标准抽屉点击=定位到「全部」里的对应分组（SetCanvasFilter 内部路由到 JumpToCanvas）
        Ui.PressFx(b);
        return b;
    }

    // v131 Shell v2: 页脚范围文案（当前范围 · N 项）；无画布 全部应用/全部文件；收纳保持 共 N 项
    internal static string FooterScopeText(int tab, string canvasName, int shown)
    {
        if (tab == 2) return "共 " + shown + " 项";
        string all = tab == 0 ? "全部应用" : "全部文件";
        string name = string.IsNullOrEmpty(canvasName) ? all : canvasName;
        return name + " · " + shown + " 项";
    }

    internal string CurrentCanvasName()
    {
        if (_h.CanvasTab > 1) return "";
        string scope = ScopeNow();
        string cur = ActiveCanvasFilterFor(scope);
        if (cur.Length == 0) return "";
        foreach (CanvasDef c in CanvasStore.GetFor(scope))
            if (c.Id == cur) return c.Name;
        return "";
    }

    internal void UpdateFooterScopeDot()
    {
        System.Windows.Shapes.Ellipse dot = _h.CanvasScopeDot;
        if (dot == null) return;
        if (_h.CanvasTab > 1)
        {
            dot.Fill = UiTheme.Text3;
            return;
        }
        string scope = ScopeNow();
        string cur = ActiveCanvasFilterFor(scope);
        if (cur.Length > 0)
        {
            dot.Fill = Ui.Br(CanvasStore.ColorFor(scope, cur));
            return;
        }
        dot.Fill = UiTheme.Accent;
    }

    internal void SetCanvasFilter(string scope, string cid)
    {
        if (_h.CanvasTab > 1) return;
        if (!_h.CanvasWorkbenchOpen)
        {
            JumpToCanvas(scope, cid);
            return;
        }
        _h.CanvasFilter = cid ?? "";
        _h.CanvasFilterScope = scope;
        _h.CanvasApplyFilter(scope, _h.CanvasFilter);
    }

    // ================= v231: 标准抽屉画布目录定位 =================

    internal void JumpToCanvas(string scope, string cid)
    {
        if (_h.CanvasTab > 1 || scope != ScopeNow()) return;
        string q = (_h.CanvasSearchQuery ?? "").Trim();
        if (!ShouldJumpCanvas(_h.CanvasWorkbenchOpen, q.Length > 0))
        {
            Log.Write("canvas jump skip (search/wb) scope=" + scope + " id=" + (cid ?? ""));
            return;
        }
        string id = cid ?? "";
        _h.CanvasFilter = "";
        _h.CanvasFilterScope = "";
        if (id.Length == 0)
        {
            AnimateScrollTo(0, null);
            return;
        }
        double top = _h.CanvasGroupOffset(id);
        if (top < 0)
        {
            _h.ShowToast("「" + CanvasStore.NameFor(scope, id) + "」还没有项目");
            Log.Write("canvas jump miss scope=" + scope + " id=" + id);
            return;
        }
        AnimateScrollTo(top, id);
    }

    void AnimateScrollTo(double target, string label)
    {
        StopJumpTimer();
        ClearHighlight();
        double from = _h.CanvasScrollOffset;
        if (target < 0) target = 0;
        int dur = Fx.ReducedMotion ? 0 : 220;
        Log.Write("canvas jump scope=" + ScopeNow() + " -> " + (label ?? "all") + " from=" + (int)from + " to=" + (int)target + " ms=" + dur);
        if (dur <= 0 || Math.Abs(target - from) < 1.5)
        {
            _h.CanvasScrollToOffset(target);
            if (label != null) FlashGroup(label);
            return;
        }
        _jumpFrom = from;
        _jumpTo = target;
        _jumpDurMs = dur;
        _jumpStartTick = Environment.TickCount;
        _jumpTimer = new DispatcherTimer();
        _jumpTimer.Interval = TimeSpan.FromMilliseconds(15);
        _jumpTimer.Tick += delegate { JumpTick(label); };
        _jumpTimer.Start();
    }

    void JumpTick(string label)
    {
        int elapsed = unchecked(Environment.TickCount - _jumpStartTick);
        double t = Math.Min(1.0, Math.Max(0.0, elapsed / (double)_jumpDurMs));
        double e = 1.0 - Math.Pow(1.0 - t, 3.0);
        _h.CanvasScrollToOffset(_jumpFrom + (_jumpTo - _jumpFrom) * e);
        if (t >= 1.0)
        {
            StopJumpTimer();
            _h.CanvasScrollToOffset(_jumpTo);
            if (label != null) FlashGroup(label);
        }
    }

    void StopJumpTimer()
    {
        if (_jumpTimer != null) { _jumpTimer.Stop(); _jumpTimer = null; }
    }

    void FlashGroup(string label)
    {
        ClearHighlight();
        Border b = _h.CanvasGroupHeader(label) as Border;
        if (b == null)
        {
            Log.Write("canvas highlight miss " + label);
            return;
        }
        SolidColorBrush sb = new SolidColorBrush(Colors.Transparent);
        b.Background = sb;
        Color tint = UiTheme.AccentTint.Color;
        if (!Fx.ReducedMotion)
        {
            ColorAnimation ca = new ColorAnimation(tint, TimeSpan.FromMilliseconds(140));
            sb.BeginAnimation(SolidColorBrush.ColorProperty, ca);
        }
        else sb.Color = tint;
        _hlHeader = b;
        _hlTimer = new DispatcherTimer();
        _hlTimer.Interval = TimeSpan.FromMilliseconds(1000);
        _hlTimer.Tick += delegate { ClearHighlight(); };
        _hlTimer.Start();
        Log.Write("canvas highlight " + CanvasStore.NameFor(ScopeNow(), label));
    }

    void ClearHighlight()
    {
        if (_hlTimer != null) { _hlTimer.Stop(); _hlTimer = null; }
        Border b = _hlHeader;
        _hlHeader = null;
        if (b == null) return;
        SolidColorBrush sb = b.Background as SolidColorBrush;
        if (sb != null && !Fx.ReducedMotion)
        {
            ColorAnimation back = new ColorAnimation(Colors.Transparent, TimeSpan.FromMilliseconds(160));
            back.Completed += delegate { if (ReferenceEquals(b.Background, sb)) b.Background = Brushes.Transparent; };
            sb.BeginAnimation(SolidColorBrush.ColorProperty, back);
        }
        else b.Background = Brushes.Transparent;
    }

    internal FrameworkElement MakeCanvasGroupHeader(string label, int count)
    {
        string scope = ScopeNow();
        Border b = new Border();
        b.Background = Brushes.Transparent;
        b.CornerRadius = new CornerRadius(Ui.RCtrl);
        b.Height = 36;
        b.Padding = new Thickness(8, 4, 8, 0);
        DockPanel dp = new DockPanel();
        dp.LastChildFill = true;
        Border dot = new Border();
        dot.Width = 8;
        dot.Height = 8;
        dot.CornerRadius = new CornerRadius(4);
        dot.Background = Ui.Br(CanvasStore.ColorFor(scope, label));
        dot.VerticalAlignment = VerticalAlignment.Center;
        dot.Margin = new Thickness(0, 0, 6, 0);
        DockPanel.SetDock(dot, Dock.Left);
        dp.Children.Add(dot);
        TextBlock t = Ui.Txt(CanvasStore.NameFor(scope, label), Ui.FsLabel, UiTheme.Text2, FontWeights.SemiBold);
        t.VerticalAlignment = VerticalAlignment.Center;
        TextBlock c = Ui.Txt(count + " 项", Ui.FsLabel, UiTheme.Text3, FontWeights.Normal);
        c.VerticalAlignment = VerticalAlignment.Center;
        c.Margin = new Thickness(6, 0, 0, 0);
        Border line = new Border();
        line.Height = 1;
        line.Background = UiTheme.Stroke;
        line.Opacity = 0.7;
        line.Margin = new Thickness(10, 0, 2, 0);
        line.VerticalAlignment = VerticalAlignment.Center;
        dp.Children.Add(t);
        dp.Children.Add(c);
        dp.Children.Add(line);
        b.Child = dp;
        // v215: 组头不再提供画布布局菜单（重命名/移动/删除留在工作台）
        // v232: 组头只是视觉标题，不可交互——去掉手型光标与悬停灰底（避免像能点/能拖的目标）
        return b;
    }

    // ================= 画布菜单 / 新建 / 改名 / 删除 =================

    internal void PromptNewCanvas(string scope, List<FileItem> assignItems)
    {
        try
        {
            string nm = PromptBox.Show(_h.CanvasWindow, "新建画布", "");
            if (string.IsNullOrEmpty(nm)) return;
            CanvasDef cd = CanvasStore.Add(scope, nm);
            if (cd == null) return;
            if (assignItems != null && assignItems.Count > 0) CanvasStore.AssignMany(scope, assignItems, cd.Id);
            AfterCanvasChange();
        }
        catch (Exception ex) { Log.Write("canvas new fail " + ex.Message); }
    }

    internal void PromptRenameCanvas(string scope, string cid)
    {
        try
        {
            CanvasDef def = CanvasStore.Find(scope, cid);
            if (def == null) return;
            string nm = PromptBox.Show(_h.CanvasWindow, "重命名画布", def.Name);
            if (string.IsNullOrEmpty(nm)) return;
            if (CanvasStore.Rename(scope, cid, nm)) AfterCanvasChange();
        }
        catch (Exception ex) { Log.Write("canvas rename fail " + ex.Message); }
    }

    internal void DeleteCanvas(string scope, string cid)
    {
        if (CanvasStore.Delete(scope, cid))
        {
            if (_h.CanvasFilterScope == scope && _h.CanvasFilter == cid) { _h.CanvasFilter = ""; _h.CanvasFilterScope = ""; }
            AfterCanvasChange();
        }
    }

    internal void AfterCanvasChange()
    {
        _h.CanvasAfterChangeRefresh();
    }

    internal ContextMenu MakeCanvasChipMenu(string scope, string cid, bool withCollapse)
    {
        ContextMenu m = Ui.NewMenu();
        CanvasDef def = CanvasStore.Find(scope, cid);
        if (def == null) return m;
        _h.AddMenuItem(m, "重命名画布…", delegate { PromptRenameCanvas(scope, cid); });
        _h.AddMenuItem(m, "上移", delegate { if (CanvasStore.Move(scope, cid, -1)) AfterCanvasChange(); });
        _h.AddMenuItem(m, "下移", delegate { if (CanvasStore.Move(scope, cid, 1)) AfterCanvasChange(); });
        if (withCollapse)
            _h.AddMenuItem(m, "折叠 / 展开", delegate
            {
                string key = scope + ":" + cid;
                _h.CanvasToggleCollapsed(key);
            });
        _h.AddMenuItem(m, CanvasStore.IsBuiltin(cid) ? "停用内置画布" : "删除画布（只解除分组）", delegate { DeleteCanvas(scope, cid); });
        return m;
    }

    internal ContextMenu MakeCanvasAssignMenu(List<FileItem> items, string scope)
    {
        if (items == null || scope == null) return null;
        List<FileItem> elig = new List<FileItem>();
        foreach (FileItem it in items)
        {
            if (CanvasStore.KeyOf(it) == null) continue;
            if (ItemScopeOf(it) != scope) continue;
            elig.Add(it);
        }
        if (elig.Count == 0) return null;
        ContextMenu m = Ui.NewMenu();
        string firstCv = CanvasStore.CanvasOf(scope, elig[0]);
        bool same = true;
        foreach (FileItem it in elig)
        {
            if (CanvasStore.CanvasOf(scope, it) != firstCv) { same = false; break; }
        }
        List<CanvasDef> defs = CanvasStore.GetFor(scope);
        if (defs.Count == 0) return null;   // v215: 没有画布时不再从标准界面创建，交由工作台
        foreach (CanvasDef c in defs)
        {
            string cidLocal = c.Id;
            bool on = same && firstCv == c.Id;
            _h.AddMenuCheck(m, c.Name, on, delegate
            {
                CanvasStore.AssignMany(scope, elig, cidLocal);
                AfterCanvasChange();
            });
        }
        if (defs.Count > 0)
            _h.AddMenuItem(m, "移出画布", delegate { CanvasStore.AssignMany(scope, elig, null); AfterCanvasChange(); });
        // v215: 新建画布只在工作台（标准界面不承担建画布）
        return m;
    }

    internal ContextMenu MakeCanvasBarMenu(List<FileItem> items)
    {
        string sc = null;
        if (items != null)
            foreach (FileItem it in items)
            {
                string s = ItemScopeOf(it);
                if (s != null) { sc = s; break; }
            }
        if (sc == null) return null;
        return MakeCanvasAssignMenu(items, sc);
    }

    /// <summary>标准右键菜单/动作条用的「加入画布…」：关闭父菜单后再弹画布选择。</summary>
    internal void DeferCanvasPick(List<FileItem> items, string scope)
    {
        List<FileItem> copy = new List<FileItem>(items);
        Application.Current.Dispatcher.BeginInvoke(new Action(delegate
        {
            try
            {
                ContextMenu sm = MakeCanvasAssignMenu(copy, scope);
                if (sm == null) { Log.Write("canvas pick none"); _h.ShowToast("还没有画布，请到工作台新建"); return; }
                Window w = _h.CanvasWindow;
                Point p = w.PointToScreen(Mouse.GetPosition(w));
                _h.CanvasShowFlyout(sm, new Point(p.X + 4, p.Y + 4));
                Log.Write("canvas pick scope=" + scope + " n=" + copy.Count);
            }
            catch (Exception ex) { Log.Write("canvas pick fail " + ex.Message); }
        }), DispatcherPriority.ApplicationIdle);
    }
}
