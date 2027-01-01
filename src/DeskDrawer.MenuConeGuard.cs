// DeskDrawer v107 — 预测锥防护（生产接入适配器，drop-in 文件）
// 编译：与其它 DeskDrawer*.cs 一起编（全局命名空间，仅依赖 MenuConeEngine.cs）。
// 只依赖 WPF 公开 API；不装全局鼠标钩子，不新建窗口。
//
// 生产接入（只改 drawer\DeskDrawer.Part.Menus.cs）：
//   A. AddSubMenu(): 删掉 `mi.MouseEnter += delegate { ... _hoverTimer ... Start(); };` 与
//      `mi.MouseLeave += delegate { ... };` 两段（老 200ms 计时器会绕过锥判定直接置 IsSubmenuOpen）；
//      保留 `mi.Click += delegate { mi.IsSubmenuOpen = true; };`（点击立即响应）与 `cm.Items.Add(mi);`。
//   B. ArmMenu(ContextMenu cm) 开头调用 `MenuConeGuard.For(cm);`（也可在 MakeHostMenu/MakeItemMenu 等根菜单
//      构建完后调用；For 幂等）。日志接线一次即可：MenuConeGuard g = MenuConeGuard.For(cm);
//      if (g.OnLog == null) g.OnLog = delegate(string s) { Log.Write(s); };
//   C. 模板 Popup 不强制改：FindName("SubMenuPopup") 找不到时自动 BFS 视觉树找 Popup；
//      若愿意可在 UiKit.NewMenu 的 Popup 上加 x:Name="SubMenuPopup"（加快查找，非必须）。
//   For(cm) 在菜单打开时（Root_Opened）递归给所有 MenuItem 自动 HookItem（幂等），
//   所以不需要逐个 AddSubMenu 处调用 HookItem；子菜单在 Popup 里的嵌套 MenuItem 也能被覆盖。
// 回滚：恢复 AddSubMenu 两段旧代码、去掉 For(cm) 一行、删除新文件即可；无注册表/settings 改动。
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

/// <summary>Monotonic clock (ms) shared by the WPF adapter. Tests can feed Controller directly instead.</summary>
public static class ConeClock
{
    static readonly Stopwatch _sw = Stopwatch.StartNew();
    public static double NowMs { get { return _sw.Elapsed.TotalMilliseconds; } }
}

public sealed class MenuConeGuard
{
    public const double BaseHoverMs = 200.0;

    static readonly DependencyProperty GuardProperty = DependencyProperty.RegisterAttached(
        "Guard", typeof(MenuConeGuard), typeof(MenuConeGuard), new PropertyMetadata(null));
    static readonly DependencyProperty RootProperty = DependencyProperty.RegisterAttached(
        "Root", typeof(ContextMenu), typeof(MenuConeGuard), new PropertyMetadata(null));
    static readonly DependencyProperty HookedProperty = DependencyProperty.RegisterAttached(
        "Hooked", typeof(bool), typeof(MenuConeGuard), new PropertyMetadata(false));

    public ConeConfig Config;
    public ConeController Ctl;
    /// <summary>日志出口；null 时静默（harness 写文件用）。生产赋 delegate(string s){ Log.Write(s); }。</summary>
    public Action<string> OnLog;
    /// <summary>真实 WPF 下为 true：到点的菜单项必须仍 IsMouseOver 才允许打开。脚本测试置 false。</summary>
    public bool TrustIsMouseOver = true;

    readonly ContextMenu _root;
    DispatcherTimer _timer;
    readonly Dictionary<MenuItem, Pend> _pending = new Dictionary<MenuItem, Pend>();
    readonly HashSet<UIElement> _popupHooked = new HashSet<UIElement>();
    double _rootX, _rootY, _scale = 1.0;
    bool _haveRoot;

    sealed class Pend { public MenuItem Item; public double DueMs; }

    MenuConeGuard(ContextMenu root)
    {
        _root = root;
        Config = new ConeConfig();
        Ctl = new ConeController(Config);
        _root.Opened += Root_Opened;
        _root.Closed += Root_Closed;
        _root.PreviewMouseMove += Root_PreviewMouseMove;
        _root.PreviewKeyDown += Root_PreviewKeyDown;
    }

    public static double Now() { return ConeClock.NowMs; }

    // ───────────────────────── 静态入口 ─────────────────────────

    public static MenuConeGuard For(ContextMenu cm)
    {
        if (cm == null) return null;
        MenuConeGuard g = cm.GetValue(GuardProperty) as MenuConeGuard;
        if (g == null)
        {
            g = new MenuConeGuard(cm);
            cm.SetValue(GuardProperty, g);
        }
        AssignRoot(cm, cm);
        return g;
    }

    /// <summary>给根菜单下所有 MenuItem 登记根引用并挂事件（幂等、递归）。</summary>
    public static void AssignRoot(ItemsControl ic, ContextMenu root)
    {
        if (ic == null || root == null) return;
        int n = ic.Items.Count;
        for (int i = 0; i < n; i++)
        {
            MenuItem mi = ic.Items[i] as MenuItem;
            if (mi == null) continue;
            mi.SetValue(RootProperty, root);
            HookItem(mi);
            if (mi.Items.Count > 0) AssignRoot(mi, root);
        }
    }

    public static MenuConeGuard Of(MenuItem mi)
    {
        if (mi == null) return null;
        ContextMenu root = mi.GetValue(RootProperty) as ContextMenu;
        if (root == null) root = FindRoot(mi);
        if (root == null) return null;
        if (mi.GetValue(RootProperty) == null) mi.SetValue(RootProperty, root);
        return For(root);
    }

    /// <summary>登记一个可能带子菜单的 MenuItem（幂等）。</summary>
    public static void HookItem(MenuItem mi)
    {
        if (mi == null) return;
        if ((bool)mi.GetValue(HookedProperty)) return;
        mi.SetValue(HookedProperty, true);
        mi.MouseEnter += Item_MouseEnter;
        mi.MouseLeave += Item_MouseLeave;
        mi.Click += Item_Click;
        mi.SubmenuOpened += Item_SubmenuOpened;
        mi.SubmenuClosed += Item_SubmenuClosed;
    }

    public static ContextMenu FindRoot(DependencyObject d)
    {
        while (d != null)
        {
            ContextMenu cm = d as ContextMenu;
            if (cm != null) return cm;
            DependencyObject p = null;
            FrameworkElement fe = d as FrameworkElement;
            if (fe != null) p = fe.Parent;
            if (p == null) p = LogicalTreeHelper.GetParent(d);
            if (p == null)
            {
                try { p = VisualTreeHelper.GetParent(d); } catch (Exception) { }
            }
            d = p;
        }
        return null;
    }

    // ───────────────────────── 菜单项事件 ─────────────────────────

    static void Item_MouseEnter(object sender, MouseEventArgs e)
    {
        MenuItem mi = sender as MenuItem;
        if (mi == null) return;
        MenuConeGuard g = Of(mi);
        if (g == null) return;
        g.SampleFromVisual(mi);
        g.NoteEnter(mi);
    }

    static void Item_MouseLeave(object sender, MouseEventArgs e)
    {
        MenuItem mi = sender as MenuItem;
        if (mi == null) return;
        MenuConeGuard g = Of(mi);
        if (g != null) g.NoteLeave(mi);
    }

    static void Item_Click(object sender, RoutedEventArgs e)
    {
        MenuItem mi = sender as MenuItem;
        if (mi == null) return;
        MenuConeGuard g = Of(mi);
        if (g != null) g._pending.Remove(mi);
        // A click on a submenu item opens it immediately; close any open sibling submenu in the
        // same level so two popups never stack (production click handler sets IsSubmenuOpen=true).
        try
        {
            ItemsControl parent = null;
            FrameworkElement fe = mi as FrameworkElement;
            if (fe != null) parent = fe.Parent as ItemsControl;
            if (parent == null) parent = LogicalTreeHelper.GetParent(mi) as ItemsControl;
            if (parent != null)
            {
                int n = parent.Items.Count;
                for (int i = 0; i < n; i++)
                {
                    MenuItem s = parent.Items[i] as MenuItem;
                    if (s != null && s != mi && s.IsSubmenuOpen) s.IsSubmenuOpen = false;
                }
            }
        }
        catch (Exception) { }
    }

    static void Item_SubmenuOpened(object sender, RoutedEventArgs e)
    {
        MenuItem mi = sender as MenuItem;
        if (mi == null) return;
        MenuConeGuard g = Of(mi);
        if (g == null) return;
        g.OnSubmenuOpened(mi);
    }

    static void Item_SubmenuClosed(object sender, RoutedEventArgs e)
    {
        MenuItem mi = sender as MenuItem;
        if (mi == null) return;
        MenuConeGuard g = Of(mi);
        if (g == null) return;
        g.OnSubmenuClosed(mi);
    }

    void Root_PreviewKeyDown(object sender, KeyEventArgs e) { Ctl.NotifyKeyNav(Now()); }

    void OnSubmenuOpened(MenuItem mi)
    {
        if (!_haveRoot) return;
        ScheduleRegister(mi);
    }

    void OnSubmenuClosed(MenuItem mi)
    {
        if (!_haveRoot) return;
        _pending.Remove(mi);
        string level = LevelKeyOf(mi);
        string key = ItemKey(mi);
        if (level == null || key == null) return;
        ConeLevel lv = Ctl.GetLevel(level);
        if (lv != null && lv.ActiveItem == key)
        {
            Ctl.LevelClosed(level, key, Now());
            Log("mc close " + key);
        }
    }

    // ───────────────────────── 悬停计时（替代 AddSubMenu 里的 200ms timer） ─────────────────────────

    public void NoteEnter(MenuItem mi)
    {
        if (mi == null || !_haveRoot) return;
        if (!mi.HasItems || mi.IsSubmenuOpen) return;
        Pend p = new Pend();
        p.Item = mi;
        p.DueMs = Now() + BaseHoverMs;
        _pending[mi] = p;
        EnsureTimer();
    }

    public void NoteLeave(MenuItem mi)
    {
        if (mi != null) _pending.Remove(mi);
    }

    void EnsureTimer()
    {
        if (_timer == null)
        {
            _timer = new DispatcherTimer(DispatcherPriority.Input);
            _timer.Interval = TimeSpan.FromMilliseconds(15);
            _timer.Tick += delegate { ProcessDue(); };
        }
        if (!_timer.IsEnabled) _timer.Start();
    }

    public void ProcessDue()
    {
        if (!_haveRoot) { if (_timer != null) _timer.Stop(); return; }
        double now = Now();
        List<MenuItem> due = null;
        foreach (KeyValuePair<MenuItem, Pend> kv in _pending)
        {
            if (kv.Value.DueMs <= now)
            {
                if (due == null) due = new List<MenuItem>();
                due.Add(kv.Key);
            }
        }
        if (due == null)
        {
            if (_pending.Count == 0 && _timer != null) _timer.Stop();
            return;
        }
        for (int i = 0; i < due.Count; i++)
        {
            MenuItem mi = due[i];
            if (!_pending.ContainsKey(mi)) continue;
            _pending.Remove(mi);
            if (!mi.HasItems || mi.IsSubmenuOpen) continue;
            if (TrustIsMouseOver && !mi.IsMouseOver) continue;
            EvaluateAndOpen(mi, now);
        }
        if (_pending.Count == 0 && _timer != null) _timer.Stop();
    }

    void EvaluateAndOpen(MenuItem mi, double now)
    {
        string level = LevelKeyOf(mi);
        string key = ItemKey(mi);
        ConeRect rect;
        if (level == null || key == null || !TryItemRectDip(mi, out rect)) return;
        ConeDecision d = Ctl.EvaluateOpen(level, key, rect, now);
        if (d == ConeDecision.Allow)
        {
            string prev = null;
            ConeLevel lv = Ctl.GetLevel(level);
            if (lv != null) prev = lv.ActiveItem;
            if (!string.IsNullOrEmpty(prev) && prev != key)
            {
                MenuItem pm = FindItem(prev);
                if (pm != null) pm.IsSubmenuOpen = false;
            }
            Log("mc allow lv=" + level + " -> " + key + " (" + ItemText(mi) + ")");
            mi.IsSubmenuOpen = true;
        }
        else if (d == ConeDecision.Defer)
        {
            double r = Ctl.SuggestRetryMs(level, key, now);
            if (r < 16) r = 16;
            Pend p = new Pend();
            p.Item = mi;
            p.DueMs = now + r;
            _pending[mi] = p;
            Log("mc defer lv=" + level + " " + ItemText(mi) + " still=" + Ctl.StillMs(now).ToString("0") + " retry=" + r.ToString("0"));
        }
        else
        {
            Log("mc deny lv=" + level + " " + ItemText(mi));
        }
    }

    // ───────────────────────── 打开记录（Popup 几何） ─────────────────────────

    void ScheduleRegister(MenuItem mi)
    {
        Dispatcher d = _root.Dispatcher;
        if (d == null) return;
        d.BeginInvoke(DispatcherPriority.ContextIdle, new Action(delegate { TryRegister(mi, 0); }));
    }

    void TryRegister(MenuItem mi, int attempt)
    {
        if (!_haveRoot || mi == null || !mi.IsSubmenuOpen) return;
        Popup pop = FindPopup(mi);
        FrameworkElement child = pop != null ? pop.Child as FrameworkElement : null;
        if (child == null && attempt < 6)
        {
            DispatcherTimer t = new DispatcherTimer(DispatcherPriority.Input);
            t.Interval = TimeSpan.FromMilliseconds(35);
            t.Tick += delegate(object s, EventArgs ev)
            {
                DispatcherTimer tt = s as DispatcherTimer;
                if (tt != null) tt.Stop();
                TryRegister(mi, attempt + 1);
            };
            t.Start();
            return;
        }
        Register(mi, pop, child);
    }

    void Register(MenuItem mi, Popup pop, FrameworkElement child)
    {
        if (!_haveRoot || mi == null || !mi.IsSubmenuOpen) return;
        AssignRoot(_root, _root);
        string level = LevelKeyOf(mi);
        string key = ItemKey(mi);
        ConeRect itemRect, popRect;
        popRect = new ConeRect();
        double now = Now();
        bool havePop = child != null && TryPopupRectDip(child, out popRect);
        if (child != null) HookPopupChild(child);
        if (level == null || key == null || !TryItemRectDip(mi, out itemRect) || !havePop)
        {
            Log("mc skip (no popup rect) " + (key ?? "?"));
            return;
        }
        ConePoint anchor;
        if (Ctl.HasPointer && itemRect.Contains(Ctl.LastPointer)) anchor = Ctl.LastPointer;
        else anchor = itemRect.Clamp(popRect.Center);
        Ctl.LevelOpened(level, key, anchor, popRect, now);
        Log("mc open lv=" + level + " " + ItemText(mi) + " anchor=" + anchor.X.ToString("0") + "," + anchor.Y.ToString("0")
            + " popup=" + popRect.Left.ToString("0") + "," + popRect.Top.ToString("0") + "-" + popRect.Right.ToString("0") + "," + popRect.Bottom.ToString("0"));
    }

    void HookPopupChild(UIElement child)
    {
        if (child == null || _popupHooked.Contains(child)) return;
        _popupHooked.Add(child);
        child.PreviewMouseMove += Popup_PreviewMouseMove;
        child.PreviewKeyDown += Popup_PreviewKeyDown;
        try { Fx.MenuPopIn(child as FrameworkElement); } catch (Exception) { }   // v110: 预测锥子菜单出现淡入缩放
    }

    // ───────────────────────── 指针采样（统一折算到根菜单 DIP 坐标） ─────────────────────────

    void Root_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (!_haveRoot) return;
        Point p = e.GetPosition(_root);
        Ctl.Sample(p.X, p.Y, Now());
    }

    void Popup_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        SampleFromVisual(sender as UIElement);
    }

    void Popup_PreviewKeyDown(object sender, KeyEventArgs e) { Ctl.NotifyKeyNav(Now()); }

    public void SampleFromVisual(UIElement v)
    {
        if (!_haveRoot || v == null) return;
        try
        {
            Point local = Mouse.GetPosition(v);
            Point sp = v.PointToScreen(local);
            Ctl.Sample((sp.X - _rootX) / _scale, (sp.Y - _rootY) / _scale, Now());
        }
        catch (Exception) { }
    }

    /// <summary>测试/harness：直接喂根菜单 DIP 坐标的指针位置。</summary>

    // ───────────────────────── 根菜单开/关 ─────────────────────────

    void Root_Opened(object sender, RoutedEventArgs e)
    {
        try
        {
            Point o = _root.PointToScreen(new Point(0, 0));
            _rootX = o.X;
            _rootY = o.Y;
            _scale = VisualTreeHelper.GetDpi(_root).DpiScaleX;
        }
        catch (Exception) { _scale = 1.0; }
        if (_scale < 0.1) _scale = 1.0;
        _haveRoot = true;
        _pending.Clear();
        AssignRoot(_root, _root);
        Ctl.MenuOpened(Now());
        Log("mc menu open origin=" + _rootX.ToString("0") + "," + _rootY.ToString("0") + " scale=" + _scale.ToString("0.00"));
    }

    void Root_Closed(object sender, RoutedEventArgs e)
    {
        _haveRoot = false;
        _pending.Clear();
        if (_timer != null) _timer.Stop();
        Ctl.MenuClosed(Now());
        foreach (UIElement u in _popupHooked)
        {
            u.PreviewMouseMove -= Popup_PreviewMouseMove;
            u.PreviewKeyDown -= Popup_PreviewKeyDown;
        }
        _popupHooked.Clear();
        Log("mc menu close");
    }

    // ───────────────────────── 几何/键工具 ─────────────────────────

    void Log(string s)
    {
        Action<string> h = OnLog;
        if (h != null) h(s);
    }

    public static Popup FindPopup(MenuItem mi)
    {
        Popup p = null;
        try { p = mi.Template.FindName("SubMenuPopup", mi) as Popup; } catch (Exception) { }
        if (p != null) return p;
        try
        {
            Queue<DependencyObject> q = new Queue<DependencyObject>();
            int n = VisualTreeHelper.GetChildrenCount(mi);
            for (int i = 0; i < n; i++) q.Enqueue(VisualTreeHelper.GetChild(mi, i));
            while (q.Count > 0)
            {
                DependencyObject d = q.Dequeue();
                Popup cand = d as Popup;
                if (cand != null) return cand;
                int c = VisualTreeHelper.GetChildrenCount(d);
                for (int i = 0; i < c; i++) q.Enqueue(VisualTreeHelper.GetChild(d, i));
            }
        }
        catch (Exception) { }
        return null;
    }

    static double Ratio(Visual v, double rootScale)
    {
        double s = rootScale;
        try
        {
            double d = VisualTreeHelper.GetDpi(v).DpiScaleX;
            if (d > 0.1) s = d;
        }
        catch (Exception) { }
        if (s < 0.1) s = 1.0;
        return s / rootScale;
    }

    bool TryItemRectDip(MenuItem mi, out ConeRect rect)
    {
        rect = new ConeRect();
        if (mi == null || !mi.IsLoaded) return false;
        try
        {
            Point tl = mi.PointToScreen(new Point(0, 0));
            double k = Ratio(mi, _scale);
            double w = mi.ActualWidth * k, h = mi.ActualHeight * k;
            if (w < 1 || h < 1) return false;
            rect = new ConeRect((tl.X - _rootX) / _scale, (tl.Y - _rootY) / _scale, (tl.X - _rootX) / _scale + w, (tl.Y - _rootY) / _scale + h);
            return true;
        }
        catch (Exception) { return false; }
    }

    bool TryPopupRectDip(FrameworkElement fe, out ConeRect rect)
    {
        rect = new ConeRect();
        try
        {
            if (fe == null || fe.ActualWidth < 4 || fe.ActualHeight < 4) return false;
            Point tl = fe.PointToScreen(new Point(0, 0));
            double k = Ratio(fe, _scale);
            double w = fe.ActualWidth * k, h = fe.ActualHeight * k;
            if (w < 4 || h < 4) return false;
            rect = new ConeRect((tl.X - _rootX) / _scale, (tl.Y - _rootY) / _scale, (tl.X - _rootX) / _scale + w, (tl.Y - _rootY) / _scale + h);
            return true;
        }
        catch (Exception) { return false; }
    }

    public string KeyOf(MenuItem mi) { return ItemKey(mi); }

    public static string ItemText(MenuItem mi)
    {
        if (mi == null) return "?";
        DockPanel dp = mi.Header as DockPanel;
        if (dp != null)
        {
            for (int i = 0; i < dp.Children.Count; i++)
            {
                TextBlock tb = dp.Children[i] as TextBlock;
                if (tb != null && !string.IsNullOrEmpty(tb.Text) && tb.Width == 0) return tb.Text;
            }
            // 第一个 TextBlock 是文字、其后带宽度的是图标（图标 Width=24）
            for (int i = 0; i < dp.Children.Count; i++)
            {
                TextBlock tb = dp.Children[i] as TextBlock;
                if (tb != null && tb.Width == 0 && !string.IsNullOrEmpty(tb.Text)) return tb.Text;
            }
        }
        TextBlock t = mi.Header as TextBlock;
        if (t != null) return t.Text;
        string s = mi.Header as string;
        return s ?? "?";
    }

    static string ItemKey(MenuItem mi)
    {
        try
        {
            List<int> idx = new List<int>();
            DependencyObject d = mi;
            while (d != null)
            {
                MenuItem cur = d as MenuItem;
                if (cur == null) break;
                DependencyObject p = null;
                FrameworkElement fe = cur as FrameworkElement;
                if (fe != null) p = fe.Parent;
                if (p == null) p = LogicalTreeHelper.GetParent(cur);
                ItemsControl ic = p as ItemsControl;
                if (ic == null) return null;
                int i = ic.Items.IndexOf(cur);
                if (i < 0) return null;
                idx.Insert(0, i);
                d = p;
            }
            if (!(d is ContextMenu)) return null;
            StringBuilder sb = new StringBuilder("root");
            for (int i = 0; i < idx.Count; i++) { sb.Append('/'); sb.Append(idx[i]); }
            return sb.ToString();
        }
        catch (Exception) { return null; }
    }

    static string LevelKeyOf(MenuItem mi)
    {
        try
        {
            DependencyObject p = null;
            FrameworkElement fe = mi as FrameworkElement;
            if (fe != null) p = fe.Parent;
            if (p == null) p = LogicalTreeHelper.GetParent(mi);
            if (p is ContextMenu) return "root";
            MenuItem pm = p as MenuItem;
            if (pm != null) return ItemKey(pm);
        }
        catch (Exception) { }
        return null;
    }

    MenuItem FindItem(string key)
    {
        if (string.IsNullOrEmpty(key) || !key.StartsWith("root", StringComparison.Ordinal)) return null;
        string[] parts = key.Split('/');
        ItemsControl cur = _root;
        for (int i = 1; i < parts.Length; i++)
        {
            int idx;
            if (!int.TryParse(parts[i], out idx)) return null;
            if (cur == null || idx < 0 || idx >= cur.Items.Count) return null;
            MenuItem mi = cur.Items[idx] as MenuItem;
            if (mi == null) return null;
            if (i == parts.Length - 1) return mi;
            cur = mi;
        }
        return null;
    }

    // ───────────────────────── 调试/可视化 ─────────────────────────

    public double RootX { get { return _rootX; } }
    public double RootY { get { return _rootY; } }
    public double Scale { get { return _scale; } }
    public bool IsOpen { get { return _haveRoot; } }
}
