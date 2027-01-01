// v274-scrollfx: 全抽屉细淡覆盖式滚动条（4px 常态 / 8px 悬停拖动 / 16px 感应区 / 停滚 0.8s 淡出）
// + 横向滚动条贴底（实心浅灰 + 白描边，菜单滑块两侧 6px 内缩）+ 拖动滑块时显示分组位置气泡。
// L3：只依赖 UiTheme / CardPanel / 系统 WPF 基元；通过 PresentationSource 轻量扫描自动接管全部 ScrollViewer，不占布局。
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

static class ScrollFx
{
    internal const double ThumbNormal = 4.0;
    internal const double ThumbActive = 8.0;
    internal const double HitZone = 16.0;
    internal const double ThumbMin = 32.0;
    internal const double ThumbMaxRatio = 0.40;
    internal const double FadeDelayMs = 800.0;
    internal const double FadeMs = 250.0;
    internal const double InsetNormal = 2.0;
    internal const double InsetMenu = 6.0;
    const double TickMs = 30.0;
    // v286: 滚到边界后的轻微橡皮筋回弹
    internal const double BounceStiffnessK = 260.0;
    internal const double BounceDampingC = 18.0;
    internal const double BounceImpulse = 650.0;
    internal const double BounceMaxSpeed = 1800.0;
    internal const double BounceMaxX = 48.0;
    internal const double BounceMaxY = 64.0;

    internal static readonly DependencyProperty MenuInsetProperty = DependencyProperty.RegisterAttached(
        "MenuInset", typeof(bool), typeof(ScrollFx), new PropertyMetadata(false));
    static readonly DependencyProperty OverlayProperty = DependencyProperty.RegisterAttached(
        "Overlay", typeof(ScrollOverlayAdorner), typeof(ScrollFx), new PropertyMetadata(null));
    static readonly DependencyProperty RetryProperty = DependencyProperty.RegisterAttached(
        "Retry", typeof(bool), typeof(ScrollFx), new PropertyMetadata(false));
    public static readonly DependencyProperty HideHorizontalBarProperty = DependencyProperty.RegisterAttached(
        "HideHorizontalBar", typeof(bool), typeof(ScrollFx), new PropertyMetadata(false));

    static readonly List<ScrollOverlayAdorner> _live = new List<ScrollOverlayAdorner>();
    static DispatcherTimer _timer;
    static DispatcherTimer _scan;
    static bool _installed;
    static int _attachCount;
    static string _lastScanSig;
    // v285: 工作台切换等布局过渡期临时压制覆盖滚动条，避免内容未加载时两条提前闪现
    const int TransitionGuardMs = 4000;
    static bool _transitionSuppressed;
    static int _transitionToken;
    static int _transitionUntil;

    sealed class BounceState
    {
        public ScrollViewer Sv;
        public UIElement Content;
        public TranslateTransform Offset;
        public Transform Original;
        public TransformGroup Group;
        public double X, Y, Vx, Vy;
    }
    static readonly Dictionary<ScrollViewer, BounceState> _bounces = new Dictionary<ScrollViewer, BounceState>();
    static bool _bounceLoop;
    static long _lastBounceTicks;

    internal static void SetMenuInset(DependencyObject d, bool value)
    {
        if (d != null) d.SetValue(MenuInsetProperty, value);
    }

    internal static bool GetMenuInset(DependencyObject d)
    {
        return d != null && (bool)d.GetValue(MenuInsetProperty);
    }

    internal static void SetHideHorizontalBar(DependencyObject d, bool value)
    {
        if (d != null) d.SetValue(HideHorizontalBarProperty, value);
    }

    internal static bool GetHideHorizontalBar(DependencyObject d)
    {
        return d != null && (bool)d.GetValue(HideHorizontalBarProperty);
    }

    static bool InsideContextMenu(DependencyObject d)
    {
        int guard = 0;
        while (d != null && guard++ < 60)
        {
            if (d is ContextMenu || d is MenuItem) return true;
            FrameworkElement fe = d as FrameworkElement;
            if (fe != null && fe.TemplatedParent is ContextMenu) return true;
            DependencyObject next = null;
            try { next = VisualTreeHelper.GetParent(d); }
            catch (Exception __ex) { Log.Swallow(__ex); }
            if (next == null)
            {
                try { next = LogicalTreeHelper.GetParent(d); }
                catch (Exception __ex2) { Log.Swallow(__ex2); }
            }
            d = next;
        }
        return false;
    }

    /// <summary>在 DeskApp.Start 中调用一次：给所有 ScrollViewer 自动挂覆盖式滚动条。</summary>
    internal static void Install()
    {
        if (_installed) return;
        _installed = true;
        if (DebugOn()) Log.Write("scrollfx install");
        // WPF 的 Loaded/Unloaded 广播不经过类处理器（v274 实测 RegisterClassHandler 零回调），
        // 改为 550ms 扫描 PresentationSource 根（含 PopupRoot 菜单），只对未接管的 ScrollViewer 挂 adorner。
        _scan = new DispatcherTimer();
        _scan.Interval = TimeSpan.FromMilliseconds(550);
        _scan.Tick += delegate { ScanAll(); };
        _scan.Start();
        ScanAll();
        string qaMode = Environment.GetEnvironmentVariable("DESKDRAWER_SCROLLFX_QA");
        if (!string.IsNullOrEmpty(qaMode))
        {
            DispatcherTimer qa = new DispatcherTimer();
            qa.Interval = TimeSpan.FromMilliseconds(6000);
            qa.Tick += delegate
            {
                qa.Stop();
                if (qaMode == "bouncev" || qaMode == "bouncevb" || qaMode == "bounceh")
                {
                    if (qaMode == "bounceh")
                    {
                        ScrollViewer hbest = null;
                        double hww = 0;
                        for (int i = 0; i < _live.Count; i++)
                        {
                            ScrollViewer s = _live[i].Target;
                            if (s != null && s.ScrollableWidth > 10 && s.ActualWidth > hww) { hbest = s; hww = s.ActualWidth; }
                        }
                        if (hbest != null)
                        {
                            Bounce(hbest, true, 480);
                            Log.Write("scrollfx qa bounceh " + hww.ToString("0", CultureInfo.InvariantCulture));
                        }
                        return;
                    }
                    ScrollViewer vbest = null;
                    double vhh = 0;
                    for (int i = 0; i < _live.Count; i++)
                    {
                        ScrollViewer s = _live[i].Target;
                        if (s != null && s.ScrollableHeight > 10 && s.ActualHeight > vhh) { vbest = s; vhh = s.ActualHeight; }
                    }
                    if (vbest != null)
                    {
                        if (qaMode == "bouncevb")
                        {
                            vbest.ScrollToVerticalOffset(vbest.ScrollableHeight);
                            vbest.UpdateLayout();
                            Bounce(vbest, false, -480);
                        }
                        else
                        {
                            Bounce(vbest, false, 480);
                        }
                        Log.Write("scrollfx qa bouncev " + qaMode + " " + vhh.ToString("0", CultureInfo.InvariantCulture));
                    }
                    return;
                }
                if (qaMode == "horizontal")
                {
                    ScrollOverlayAdorner hb = null;
                    double hw = 0;
                    for (int i = 0; i < _live.Count; i++)
                    {
                        ScrollViewer s = _live[i].Target;
                        if (s != null && s.ScrollableWidth > 10 && s.ActualWidth > hw) { hb = _live[i]; hw = s.ActualWidth; }
                    }
                    if (hb != null)
                    {
                        hb.Target.ScrollToHorizontalOffset(120);
                        hb.QaBeginDrag(2);
                        Log.Write("scrollfx qa hscroll " + hw.ToString("0", CultureInfo.InvariantCulture));
                    }
                    return;
                }
                ScrollOverlayAdorner best = null;
                double bestH = 0;
                for (int i = 0; i < _live.Count; i++)
                {
                    ScrollViewer s = _live[i].Target;
                    if (s != null && s.ScrollableHeight > 10 && s.ActualHeight > bestH) { best = _live[i]; bestH = s.ActualHeight; }
                }
                if (best != null)
                {
                    best.Target.ScrollToVerticalOffset(170);
                    if (qaMode == "drag") best.QaBeginDrag(1);
                    else if (qaMode == "hover") best.QaSetHover(true);
                    Log.Write("scrollfx qa scroll " + bestH.ToString("0", CultureInfo.InvariantCulture));
                }
            };
            qa.Start();
        }
    }

    // ---- v285: 过渡期抑制 API（工作台 morph / 标准切换时使用） ----
    internal static bool TransitionSuppressed
    {
        get { return CheckTransition(); }
    }

    static bool CheckTransition()
    {
        if (!_transitionSuppressed) return false;
        if (unchecked(_transitionUntil - Environment.TickCount) > 0) return true;
        _transitionSuppressed = false;
        _transitionToken++;
        _transitionUntil = 0;
        for (int i = 0; i < _live.Count; i++)
        {
            try { _live[i].SetSuppressed(false); } catch (Exception __ex) { Log.Swallow(__ex); }
        }
        Log.Write("scrollfx suppress expired");
        return false;
    }

    internal static int BeginTransition(string why)
    {
        _transitionSuppressed = true;
        _transitionToken++;
        _transitionUntil = unchecked(Environment.TickCount + TransitionGuardMs);
        for (int i = 0; i < _live.Count; i++)
        {
            try { _live[i].SetSuppressed(true); } catch (Exception __ex) { Log.Swallow(__ex); }
        }
        if (DebugOn()) Log.Write("scrollfx suppress on " + (why ?? "") + " token=" + _transitionToken);
        return _transitionToken;
    }

    internal static void EndTransition(int token, string why)
    {
        if (!_transitionSuppressed) return;
        if (token != _transitionToken) return;
        ReleaseTransition(why ?? "");
    }

    internal static void CancelTransition(string why)
    {
        if (!_transitionSuppressed) return;
        ReleaseTransition(why ?? "");
    }

    static void ReleaseTransition(string why)
    {
        _transitionSuppressed = false;
        _transitionToken++;
        _transitionUntil = 0;
        for (int i = 0; i < _live.Count; i++)
        {
            try { _live[i].SetSuppressed(false); } catch (Exception __ex) { Log.Swallow(__ex); }
        }
        if (DebugOn()) Log.Write("scrollfx suppress off " + why);
    }

    internal static bool AtEdge(double offset, double max, int delta)
    {
        if (delta > 0) return offset <= 0.5;
        if (delta < 0) return offset >= max - 0.5;
        return false;
    }

    // v286: 滚到边界时的轻微弹簧回弹；只位移内容，不改变 ScrollViewer 的偏移。
    internal static void Bounce(ScrollViewer sv, bool horizontal, int delta)
    {
        if (sv == null || delta == 0) return;
        BounceState st;
        if (!_bounces.TryGetValue(sv, out st))
        {
            UIElement content = sv.Content as UIElement;
            if (content == null) return;
            st = new BounceState();
            st.Sv = sv;
            st.Content = content;
            st.Offset = new TranslateTransform();
            Transform old = content.RenderTransform;
            if (old == null || ReferenceEquals(old, Transform.Identity))
            {
                st.Original = null;
                content.RenderTransform = st.Offset;
            }
            else
            {
                st.Original = old;
                TransformGroup g = new TransformGroup();
                g.Children.Add(old);
                g.Children.Add(st.Offset);
                content.RenderTransform = g;
                st.Group = g;
            }
            _bounces[sv] = st;
        }
        double sign = delta > 0 ? 1.0 : -1.0;
        if (horizontal)
        {
            st.Vx += sign * BounceImpulse;
            if (st.Vx > BounceMaxSpeed) st.Vx = BounceMaxSpeed;
            if (st.Vx < -BounceMaxSpeed) st.Vx = -BounceMaxSpeed;
        }
        else
        {
            st.Vy += sign * BounceImpulse;
            if (st.Vy > BounceMaxSpeed) st.Vy = BounceMaxSpeed;
            if (st.Vy < -BounceMaxSpeed) st.Vy = -BounceMaxSpeed;
        }
        EnsureBounceLoop();
    }

    static void EnsureBounceLoop()
    {
        if (_bounceLoop || _bounces.Count == 0) return;
        _bounceLoop = true;
        _lastBounceTicks = Stopwatch.GetTimestamp();
        CompositionTarget.Rendering += OnBounceFrame;
    }

    static void OnBounceFrame(object sender, EventArgs e)
    {
        if (_bounces.Count == 0) { StopBounceLoop(); return; }
        long now = Stopwatch.GetTimestamp();
        double dt = (now - _lastBounceTicks) / (double)Stopwatch.Frequency;
        _lastBounceTicks = now;
        if (dt < 0.0) dt = 0.0;
        if (dt > 0.05) dt = 0.05;
        List<ScrollViewer> keys = new List<ScrollViewer>(_bounces.Keys);
        for (int k = 0; k < keys.Count; k++)
        {
            ScrollViewer sv = keys[k];
            BounceState st;
            if (!_bounces.TryGetValue(sv, out st)) continue;
            if (!ReferenceEquals(sv.Content, st.Content))
            {
                RemoveBounce(sv);
                continue;
            }
            if (dt > 0.001)
            {
                int steps = (int)Math.Ceiling(dt / 0.016);
                if (steps < 1) steps = 1;
                double h = dt / steps;
                for (int i = 0; i < steps; i++)
                {
                    st.Vx += (-BounceStiffnessK * st.X - BounceDampingC * st.Vx) * h;
                    st.X += st.Vx * h;
                    st.Vy += (-BounceStiffnessK * st.Y - BounceDampingC * st.Vy) * h;
                    st.Y += st.Vy * h;
                }
                if (st.X > BounceMaxX) { st.X = BounceMaxX; if (st.Vx > 0) st.Vx = 0; }
                if (st.X < -BounceMaxX) { st.X = -BounceMaxX; if (st.Vx < 0) st.Vx = 0; }
                if (st.Y > BounceMaxY) { st.Y = BounceMaxY; if (st.Vy > 0) st.Vy = 0; }
                if (st.Y < -BounceMaxY) { st.Y = -BounceMaxY; if (st.Vy < 0) st.Vy = 0; }
                if (Math.Abs(st.X) < 0.15 && Math.Abs(st.Vx) < 2.0) { st.X = 0; st.Vx = 0; }
                if (Math.Abs(st.Y) < 0.15 && Math.Abs(st.Vy) < 2.0) { st.Y = 0; st.Vy = 0; }
                st.Offset.X = st.X;
                st.Offset.Y = st.Y;
            }
            if (st.X == 0 && st.Y == 0 && st.Vx == 0 && st.Vy == 0) RemoveBounce(sv);
        }
        if (_bounces.Count == 0) StopBounceLoop();
    }

    static void StopBounceLoop()
    {
        if (!_bounceLoop) return;
        _bounceLoop = false;
        CompositionTarget.Rendering -= OnBounceFrame;
    }

    internal static void StopBounce(ScrollViewer sv)
    {
        if (sv == null) return;
        if (!_bounces.ContainsKey(sv)) return;
        RemoveBounce(sv);
        if (_bounces.Count == 0) StopBounceLoop();
    }

    static void RemoveBounce(ScrollViewer sv)
    {
        BounceState st;
        if (!_bounces.TryGetValue(sv, out st)) return;
        _bounces.Remove(sv);
        try
        {
            UIElement content = st.Content;
            if (content != null)
            {
                if (st.Group != null && ReferenceEquals(content.RenderTransform, st.Group))
                    content.RenderTransform = st.Original;
                else if (st.Group == null && ReferenceEquals(content.RenderTransform, st.Offset))
                    content.RenderTransform = st.Original;
            }
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

    static void ScanAll()
    {
        int roots = 0;
        int found = 0;
        try
        {
            foreach (PresentationSource ps in PresentationSource.CurrentSources)
            {
                if (ps == null) continue;
                DependencyObject root = ps.RootVisual as DependencyObject;
                if (root == null) continue;
                roots++;
                found += ScanTree(root);
            }
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        for (int i = _live.Count - 1; i >= 0; i--)
        {
            if (i >= _live.Count) continue;
            ScrollOverlayAdorner ad = _live[i];
            bool alive = true;
            try { alive = ad.TargetLoaded; } catch (Exception __ex2) { Log.Swallow(__ex2); }
            if (!alive) Detach(ad.Target, ad);
        }
        if (DebugOn())
        {
            string sig = roots + "/" + found + "/" + _live.Count;
            if (sig != _lastScanSig)
            {
                _lastScanSig = sig;
                Log.Write("scrollfx scan roots=" + roots + " sv=" + found + " live=" + _live.Count);
            }
        }
    }

    static int ScanTree(DependencyObject root)
    {
        if (root == null) return 0;
        int n = 0;
        ScrollViewer sv = root as ScrollViewer;
        if (sv != null) { Attach(sv); n++; }
        int cnt = 0;
        try { cnt = VisualTreeHelper.GetChildrenCount(root); } catch (Exception __ex) { Log.Swallow(__ex); }
        for (int i = 0; i < cnt; i++)
        {
            DependencyObject ch = null;
            try { ch = VisualTreeHelper.GetChild(root, i); } catch (Exception __ex2) { Log.Swallow(__ex2); }
            if (ch != null) n += ScanTree(ch);
        }
        return n;
    }

    static bool DebugOn()
    {
        return Environment.GetEnvironmentVariable("DESKDRAWER_SCROLLFX_DEBUG") == "1";
    }

    // 文本框/密码框内部滚动条与逻辑滚动（CanContentScroll=true，偏移是条目序号而非像素）不接管
    static bool Skip(ScrollViewer sv)
    {
        if (sv == null || sv.CanContentScroll)
        {
            if (DebugOn()) Log.Write("scrollfx skip " + (sv == null ? "null" : ((sv.Name ?? "") + " ccs=true")));
            return true;
        }
        DependencyObject d = sv;
        for (int i = 0; d != null && i < 4; i++)
        {
            if (d is TextBoxBase || d is PasswordBox)
            {
                if (DebugOn()) Log.Write("scrollfx skip textbox " + (sv.Name ?? ""));
                return true;
            }
            d = VisualTreeHelper.GetParent(d);
        }
        return false;
    }

    static void Attach(ScrollViewer sv)
    {
        if (sv == null || Skip(sv)) return;
        if (sv.GetValue(OverlayProperty) as ScrollOverlayAdorner != null) return;
        AdornerLayer layer = null;
        try { layer = AdornerLayer.GetAdornerLayer(sv); } catch (Exception __ex) { Log.Swallow(__ex); }
        if (layer == null)
        {
            if (DebugOn()) Log.Write("scrollfx wait layer " + (sv.Name ?? "") + " retried=" + (bool)sv.GetValue(RetryProperty));
            bool retried = (bool)sv.GetValue(RetryProperty);
            if (!retried)
            {
                sv.SetValue(RetryProperty, true);
                try
                {
                    sv.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate
                    {
                        if (sv.IsLoaded) Attach(sv);
                    }));
                }
                catch (Exception __ex2) { Log.Swallow(__ex2); }
            }
            return;
        }
        ScrollOverlayAdorner ad = new ScrollOverlayAdorner(sv, GetMenuInset(sv) || InsideContextMenu(sv));
        sv.SetValue(OverlayProperty, ad);
        try
        {
            layer.Add(ad);
        }
        catch (Exception ex)
        {
            sv.ClearValue(OverlayProperty);
            Log.Write("scrollfx attach fail " + ex.GetType().Name);
            return;
        }
        _live.Add(ad);
        _attachCount++;
        if (TransitionSuppressed) ad.SetSuppressed(true);
        // 原生滚动条隐藏：不占布局（Disabled 表示该方向本就不可滚动，不动它）。
        // 必须在成功挂上 adorner 之后再隐藏：ContextMenu 等 Popup 可能没有 AdornerLayer，
        // 那样隐藏原生条会变成两边都没有滚动条。
        if (sv.VerticalScrollBarVisibility != ScrollBarVisibility.Disabled) sv.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
        if (sv.HorizontalScrollBarVisibility != ScrollBarVisibility.Disabled) sv.HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden;
        if (_attachCount == 1) Log.Write("scrollfx attach first");
    }

    static void Detach(ScrollViewer sv, ScrollOverlayAdorner ad)
    {
        try { AdornerLayer layer = AdornerLayer.GetAdornerLayer(sv); if (layer != null) layer.Remove(ad); }
        catch (Exception __ex) { Log.Swallow(__ex); }
        try { ad.Unhook(); } catch (Exception __ex) { Log.Swallow(__ex); }
        _live.Remove(ad);
        if (sv != null && ReferenceEquals(sv.GetValue(OverlayProperty), ad))
        {
            sv.ClearValue(OverlayProperty);
            sv.ClearValue(RetryProperty);
        }
    }

    static void EnsureTimer()
    {
        if (_timer == null)
        {
            _timer = new DispatcherTimer();
            _timer.Interval = TimeSpan.FromMilliseconds(TickMs);
            _timer.Tick += delegate { TickAll(); };
        }
        if (!_timer.IsEnabled) _timer.Start();
    }

    static void TickAll()
    {
        for (int i = _live.Count - 1; i >= 0; i--)
        {
            if (i >= _live.Count) continue;
            ScrollOverlayAdorner ad = _live[i];
            bool alive;
            try { alive = ad.Tick(TickMs); }
            catch (Exception __ex) { Log.Swallow(__ex); alive = false; }
            if (!alive)
            {
                // 空闲的 adorner 保留在层里（靠命中测试唤醒），只是不再每帧重绘
            }
        }
        bool any = false;
        for (int i = 0; i < _live.Count; i++)
        {
            if (_live[i].NeedsTimer) { any = true; break; }
        }
        if (!any && _timer != null && _timer.IsEnabled) _timer.Stop();
    }

    // ---- 纯几何函数（可单测） ----
    internal static double ThumbThickness(bool hover, bool drag)
    {
        return (hover || drag) ? ThumbActive : ThumbNormal;
    }

    internal static double TrackInset(bool menu)
    {
        return menu ? InsetMenu : InsetNormal;
    }

    /// <summary>滑块长度：视口/内容比例 × 轨道；夹在 [min(32,轨道), max(40%轨道, 该最小值)]。</summary>
    internal static double ThumbLength(double track, double viewport, double extent)
    {
        if (track <= 0) return 0;
        double min = Math.Min(ThumbMin, track);
        double max = Math.Max(min, track * ThumbMaxRatio);
        if (extent <= 0 || viewport <= 0) return min;
        double raw = track * (viewport / extent);
        double len = raw < min ? min : (raw > max ? max : raw);
        if (len > track) len = track;
        return len;
    }

    internal static double ThumbOffset(double track, double thumb, double offset, double max)
    {
        double range = track - thumb;
        if (range <= 0 || max <= 0) return 0;
        double frac = offset / max;
        if (frac < 0) frac = 0;
        if (frac > 1) frac = 1;
        return range * frac;
    }

    internal sealed class ScrollOverlayAdorner : Adorner
    {
        readonly ScrollViewer _sv;
        readonly bool _menu;
        bool _hooked;
        bool _suppressed;
        bool _hasV, _hasH;
        bool _hover, _dragging;
        int _dragBar; // 1 = 纵向, 2 = 横向
        double _dragGrab;
        bool _qaHover;
        double _thick = ThumbNormal;
        double _opacity = 0.001;
        int _lastActive;
        Rect _vRect = Rect.Empty;
        Rect _hRect = Rect.Empty;
        double _vInset, _vTrack;
        double _hInset, _hTrack;
        int _lastDrawLog;

        internal ScrollOverlayAdorner(ScrollViewer sv, bool menu) : base(sv)
        {
            _sv = sv;
            _menu = menu;
            IsHitTestVisible = true;
            SnapsToDevicePixels = true;
            _lastActive = Environment.TickCount - (int)FadeDelayMs - 1000;
            Hook();
        }

        internal bool NeedsTimer
        {
            get { return !_suppressed && (_hover || _dragging || _opacity > 0.002 || Math.Abs(_thick - ScrollFx.ThumbThickness(_hover, _dragging)) > 0.05); }
        }

        internal ScrollViewer Target { get { return _sv; } }

        internal void SetSuppressed(bool on)
        {
            _suppressed = on;
            if (on)
            {
                ScrollFx.StopBounce(_sv);
                _hover = false;
                _dragging = false;
                _dragBar = 0;
                _qaHover = false;
                _opacity = 0.001;
                Opacity = 1.0;
                _thick = ScrollFx.ThumbNormal;
                try { if (IsMouseCaptured) ReleaseMouseCapture(); } catch (Exception __ex) { Log.Swallow(__ex); }
                if (Visibility != Visibility.Collapsed) Visibility = Visibility.Collapsed;
                return;
            }
            ApplyTargetVisibility();
            InvalidateVisual();
        }

        internal void QaBeginDrag(int bar)
        {
            if (_suppressed) return;
            _dragBar = bar;
            _dragging = true;
            _hover = true;
            Touch();
            InvalidateVisual();
        }

        internal void QaSetHover(bool on)
        {
            if (_suppressed) return;
            _qaHover = on;
            _hover = on;
            Touch();
            InvalidateVisual();
        }

        internal bool TargetLoaded
        {
            get
            {
                if (_sv == null || !_sv.IsLoaded) return false;
                try { return AdornerLayer.GetAdornerLayer(_sv) != null; }
                catch (Exception __ex) { Log.Swallow(__ex); return false; }
            }
        }

        internal void Hook()
        {
            if (_hooked) return;
            _hooked = true;
            _sv.ScrollChanged += OnScrollChanged;
            _sv.SizeChanged += OnSizeChanged;
            _sv.IsVisibleChanged += OnTargetVisibleChanged;
            _sv.PreviewMouseWheel += OnPreviewWheel;
            ApplyTargetVisibility();
        }

        internal void Unhook()
        {
            if (!_hooked) return;
            _hooked = false;
            _sv.ScrollChanged -= OnScrollChanged;
            _sv.SizeChanged -= OnSizeChanged;
            _sv.IsVisibleChanged -= OnTargetVisibleChanged;
            _sv.PreviewMouseWheel -= OnPreviewWheel;
            ScrollFx.StopBounce(_sv);
        }

        void OnTargetVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            ApplyTargetVisibility();
        }

        internal void ApplyTargetVisibility()
        {
            if (_sv == null) return;
            bool globalSuppressed = ScrollFx.TransitionSuppressed;
            if (_suppressed || globalSuppressed)
            {
                ScrollFx.StopBounce(_sv);
                _suppressed = true;
                _hover = false;
                _dragging = false;
                _qaHover = false;
                _opacity = 0.001;
                _thick = ScrollFx.ThumbNormal;
                if (Visibility != Visibility.Collapsed) Visibility = Visibility.Collapsed;
                return;
            }
            if (!_sv.IsLoaded || !_sv.IsVisible)
            {
                ScrollFx.StopBounce(_sv);
                // 遮挡层上的 Adorner 不会随目标自动消失：祖先被折叠/隐藏时立刻收起并清状态。
                _hover = false;
                _dragging = false;
                _opacity = 0.001;
                if (Visibility != Visibility.Collapsed) Visibility = Visibility.Collapsed;
            }
            else if (Visibility != Visibility.Visible)
            {
                Visibility = Visibility.Visible;
                InvalidateVisual();
            }
        }

        void OnPreviewWheel(object sender, MouseWheelEventArgs e)
        {
            if (e.Handled || e.Delta == 0) return;
            if (_suppressed || ScrollFx.TransitionSuppressed) return;
            if (_sv.ScrollableHeight <= 0.5) return;
            ScrollViewer source = FindScrollViewer(e.OriginalSource as DependencyObject);
            if (source != null && !ReferenceEquals(source, _sv)) return;
            if (!ScrollFx.AtEdge(_sv.VerticalOffset, _sv.ScrollableHeight, e.Delta)) return;
            ScrollFx.Bounce(_sv, false, e.Delta);
            e.Handled = true;
        }

        static ScrollViewer FindScrollViewer(DependencyObject d)
        {
            int guard = 0;
            while (d != null && guard++ < 60)
            {
                ScrollViewer sv = d as ScrollViewer;
                if (sv != null) return sv;
                DependencyObject next = null;
                try { next = VisualTreeHelper.GetParent(d); }
                catch (Exception __ex) { Log.Swallow(__ex); }
                if (next == null)
                {
                    try { next = LogicalTreeHelper.GetParent(d); }
                    catch (Exception __ex) { Log.Swallow(__ex); }
                }
                d = next;
            }
            return null;
        }

        void OnScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            if (_suppressed) return;
            if (DebugOn()) Log.Write("scrollfx scroll off=" + _sv.VerticalOffset.ToString("0.0", CultureInfo.InvariantCulture) + " max=" + _sv.ScrollableHeight.ToString("0.0", CultureInfo.InvariantCulture));
            Touch();
            InvalidateVisual();
        }

        void OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            InvalidateVisual();
        }

        void Touch()
        {
            if (_sv == null || !_sv.IsVisible || _suppressed) return;
            if (ScrollFx.TransitionSuppressed)
            {
                ApplyTargetVisibility();
                return;
            }
            _lastActive = Environment.TickCount;
            _opacity = 1.0;
            Opacity = 1.0;
            EnsureTimer();
        }

        internal bool Tick(double dtMs)
        {
            ApplyTargetVisibility();
            if (_suppressed || _sv == null || !_sv.IsLoaded || !_sv.IsVisible)
            {
                return false;
            }
            int now = Environment.TickCount;
            if (_hover || _dragging)
            {
                _lastActive = now;
                _opacity = 1.0;
            }
            else if (_opacity > 0.0015)
            {
                int idle = unchecked(now - _lastActive);
                if (idle > FadeDelayMs)
                {
                    _opacity -= dtMs / FadeMs;
                    if (_opacity < 0.001) _opacity = 0.001;
                }
            }
            double target = _qaHover ? ThumbActive : ScrollFx.ThumbThickness(_hover, _dragging);
            _thick += (target - _thick) * 0.34;
            if (Math.Abs(_thick - target) < 0.05) _thick = target;
            if (_opacity > 0.002 || _hover || _dragging) InvalidateVisual();
            return NeedsTimer;
        }

        protected override Size MeasureOverride(Size constraint)
        {
            return new Size(_sv.ActualWidth, _sv.ActualHeight);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            return finalSize;
        }

        void UpdateMetrics()
        {
            double w = _sv.ActualWidth;
            double h = _sv.ActualHeight;
            _hasV = _sv.ScrollableHeight > 0.5 && _sv.ViewportHeight > 0.0;
            _hasH = _sv.ScrollableWidth > 0.5 && _sv.ViewportWidth > 0.0 && !ScrollFx.GetHideHorizontalBar(_sv);
            double inset = ScrollFx.TrackInset(_menu);
            double bw = Math.Max(ThumbNormal, Math.Min(ThumbActive, _thick));
            if (_hasV)
            {
                double track = Math.Max(0, h - inset * 2.0);
                double len = ScrollFx.ThumbLength(track, _sv.ViewportHeight, _sv.ExtentHeight);
                double top = inset + ScrollFx.ThumbOffset(track, len, _sv.VerticalOffset, _sv.ScrollableHeight);
                _vTrack = track;
                _vInset = inset;
                _vRect = new Rect(Math.Max(0, w - inset - bw), top, bw, len);
            }
            else _vRect = Rect.Empty;
            if (_hasH)
            {
                double track = Math.Max(0, w - inset * 2.0);
                double len = ScrollFx.ThumbLength(track, _sv.ViewportWidth, _sv.ExtentWidth);
                double left = inset + ScrollFx.ThumbOffset(track, len, _sv.HorizontalOffset, _sv.ScrollableWidth);
                _hTrack = track;
                _hInset = inset;
                _hRect = new Rect(left, Math.Max(0, h - inset - bw), len, bw);
            }
            else _hRect = Rect.Empty;
        }

        bool InVerticalZone(Point p)
        {
            return _hasV && p.X >= _sv.ActualWidth - HitZone && p.X <= _sv.ActualWidth + 0.5;
        }

        bool InHorizontalZone(Point p)
        {
            return _hasH && p.Y >= _sv.ActualHeight - HitZone && p.Y <= _sv.ActualHeight + 0.5;
        }

        protected override HitTestResult HitTestCore(PointHitTestParameters hitTestParameters)
        {
            if (_sv == null || !_sv.IsVisible || _suppressed) return null;
            Point p = hitTestParameters.HitPoint;
            if (p.X < 0 || p.Y < 0 || p.X > _sv.ActualWidth || p.Y > _sv.ActualHeight) return null;
            UpdateMetrics();
            if (InHorizontalZone(p) || InVerticalZone(p)) return new PointHitTestResult(this, p);
            return null;
        }

        protected override void OnMouseEnter(MouseEventArgs e)
        {
            base.OnMouseEnter(e);
            if (_suppressed) return;
            _hover = true;
            Touch();
            InvalidateVisual();
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            base.OnMouseLeave(e);
            if (!_dragging)
            {
                _hover = false;
                _lastActive = Environment.TickCount;
                EnsureTimer();
                Cursor = null;
                InvalidateVisual();
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_suppressed) { Cursor = null; return; }
            UpdateMetrics();
            Point p = e.GetPosition(this);
            if (_dragging)
            {
                if (e.LeftButton != MouseButtonState.Pressed) { EndDrag(); return; }
                DragTo(p);
                return;
            }
            Cursor = InHorizontalZone(p) && !InVerticalZone(p) ? Cursors.SizeWE
                : InHorizontalZone(p) && p.Y >= _sv.ActualHeight - HitZone ? Cursors.SizeWE
                : InVerticalZone(p) ? Cursors.SizeNS : null;
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            if (_suppressed) return;
            UpdateMetrics();
            Point p = e.GetPosition(this);
            bool useH = InHorizontalZone(p) && (!InVerticalZone(p) || p.Y >= _sv.ActualHeight - HitZone);
            bool useV = !useH && InVerticalZone(p);
            if (!useH && !useV) return;
            _dragBar = useH ? 2 : 1;
            _hover = true;
            Touch();
            Rect tr = useH ? _hRect : _vRect;
            double len = useH ? tr.Width : tr.Height;
            double pos = useH ? p.X : p.Y;
            bool inThumb = !tr.IsEmpty && (useH ? (p.X >= tr.Left && p.X <= tr.Right && p.Y >= tr.Top && p.Y <= tr.Bottom)
                                               : (p.Y >= tr.Top && p.Y <= tr.Bottom && p.X >= tr.Left && p.X <= tr.Right));
            _dragGrab = inThumb ? (pos - (useH ? tr.Left : tr.Top)) : len * 0.5;
            _dragging = true;
            try { CaptureMouse(); } catch (Exception __ex) { Log.Swallow(__ex); }
            if (!inThumb) DragTo(p);
            e.Handled = true;
            InvalidateVisual();
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            if (!_dragging) return;
            EndDrag();
            Point p = e.GetPosition(this);
            _hover = InVerticalZone(p) || InHorizontalZone(p);
            _lastActive = Environment.TickCount;
            EnsureTimer();
            e.Handled = true;
            InvalidateVisual();
        }

        protected override void OnLostMouseCapture(MouseEventArgs e)
        {
            base.OnLostMouseCapture(e);
            if (_dragging)
            {
                _dragging = false;
                _dragBar = 0;
                _lastActive = Environment.TickCount;
                EnsureTimer();
                InvalidateVisual();
            }
        }

        void EndDrag()
        {
            _dragging = false;
            _dragBar = 0;
            try { if (IsMouseCaptured) ReleaseMouseCapture(); } catch (Exception __ex) { Log.Swallow(__ex); }
            _lastActive = Environment.TickCount;
            EnsureTimer();
            InvalidateVisual();
        }

        void DragTo(Point p)
        {
            UpdateMetrics();
            if ((_dragBar == 1 || _dragBar == 2) && _dragBar == 1 && _hasV)
            {
                double range = _vTrack - _vRect.Height;
                if (range <= 0.5) return;
                double top = p.Y - _dragGrab - _vInset;
                double frac = top / range;
                if (frac < 0) frac = 0;
                if (frac > 1) frac = 1;
                double off = frac * _sv.ScrollableHeight;
                if (Math.Abs(off - _sv.VerticalOffset) > 0.1) _sv.ScrollToVerticalOffset(off);
                Touch();
            }
            else if (_dragBar == 2 && _hasH)
            {
                double range = _hTrack - _hRect.Width;
                if (range <= 0.5) return;
                double left = p.X - _dragGrab - _hInset;
                double frac = left / range;
                if (frac < 0) frac = 0;
                if (frac > 1) frac = 1;
                double off = frac * _sv.ScrollableWidth;
                if (Math.Abs(off - _sv.HorizontalOffset) > 0.1) _sv.ScrollToHorizontalOffset(off);
                Touch();
            }
        }

        string FindBubbleLabel(bool horizontal)
        {
            if (horizontal) return null;
            try
            {
                CardPanel cp = _sv.Content as CardPanel;
                if (cp != null)
                {
                    string lab = cp.GroupLabelAtOffset(_sv.VerticalOffset);
                    if (!string.IsNullOrEmpty(lab)) return lab;
                    return null;
                }
                Panel panel = _sv.Content as Panel;
                if (panel != null)
                {
                    double off = _sv.VerticalOffset;
                    foreach (UIElement u in panel.Children)
                    {
                        Border card = u as Border;
                        if (card == null || (card.Tag as string) != "wbCard") continue;
                        double top;
                        try { top = card.TranslatePoint(new Point(0, 0), panel).Y; }
                        catch (Exception __ex1) { continue; }
                        if (top + card.ActualHeight <= off + 1.0) continue;
                        StackPanel sp = card.Child as StackPanel;
                        if (sp == null || sp.Children.Count == 0) return null;
                        Grid hd = sp.Children[0] as Grid;
                        if (hd == null) return null;
                        foreach (UIElement c in hd.Children)
                        {
                            TextBlock tb = c as TextBlock;
                            if (tb != null && Grid.GetColumn(tb) == 3 && !string.IsNullOrEmpty(tb.Text)) return tb.Text;
                        }
                        return null;
                    }
                }
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
            return null;
        }

        void DrawPill(DrawingContext dc, string text, Rect anchor)
        {
            if (string.IsNullOrEmpty(text)) return;
            Typeface tf = new Typeface(new FontFamily("Microsoft YaHei UI, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
            FormattedText ft = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, tf, 11.0, Brushes.White, null, TextFormattingMode.Display, 1.5);
            double pw = Math.Min(220.0, ft.Width + 16.0);
            double ph = ft.Height + 8.0;
            double x = anchor.Left - 10.0 - pw;
            if (x < 4.0) x = 4.0;
            double y = anchor.Top + anchor.Height * 0.5 - ph * 0.5;
            if (y < 4.0) y = 4.0;
            double maxY = _sv.ActualHeight - ph - 4.0;
            if (maxY >= 4.0 && y > maxY) y = maxY;
            Rect pill = new Rect(x, y, pw, ph);
            SolidColorBrush fill = new SolidColorBrush(Color.FromArgb((byte)(235.0 * _opacity), 28, 36, 50));
            fill.Freeze();
            dc.DrawRoundedRectangle(fill, null, pill, 6.0, 6.0);
            double tx = x + (pw - Math.Min(ft.Width, pw - 16.0)) * 0.5;
            if (ft.Width > pw - 16.0)
            {
                ft.MaxTextWidth = Math.Max(1, pw - 16.0);
                ft.MaxLineCount = 1;
                ft.Trimming = TextTrimming.CharacterEllipsis;
                tx = x + 8.0;
            }
            double ty = y + (ph - ft.Height) * 0.5;
            dc.DrawText(ft, new Point(tx, ty));
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            if (_suppressed) return;
            UpdateMetrics();
            double alpha = _opacity;
            if (alpha <= 0.0015) return;
            double w = _sv.ActualWidth;
            double h = _sv.ActualHeight;
            if (_hasV && !_vRect.IsEmpty)
            {
                bool hot = (_hover && InVerticalZone(Mouse.GetPosition(this))) || (_dragging && _dragBar == 1) || _qaHover;
                Color baseC = UiTheme.Text3 != null ? UiTheme.Text3.Color : Color.FromRgb(170, 180, 195);
                byte a = (byte)Math.Max(0, Math.Min(255, (hot ? 205 : 135) * alpha));
                SolidColorBrush br = new SolidColorBrush(Color.FromArgb(a, baseC.R, baseC.G, baseC.B));
                br.Freeze();
                double rx = _vRect.Width * 0.5;
                dc.DrawRoundedRectangle(br, null, _vRect, rx, rx);
            }
            if (DebugOn() && Environment.TickCount - _lastDrawLog > 250)
            {
                _lastDrawLog = Environment.TickCount;
                Log.Write("scrollfx draw sv=" + _sv.ActualWidth.ToString("0", CultureInfo.InvariantCulture) + "x" + _sv.ActualHeight.ToString("0", CultureInfo.InvariantCulture)
                    + " v=" + _vRect + " h=" + _hRect + " op=" + alpha.ToString("0.00", CultureInfo.InvariantCulture));
            }
            if (_hasH && !_hRect.IsEmpty)
            {
                byte a = (byte)Math.Max(0, Math.Min(255, 235.0 * alpha));
                SolidColorBrush br = new SolidColorBrush(Color.FromArgb(a, 168, 176, 188));
                br.Freeze();
                SolidColorBrush rim = new SolidColorBrush(Color.FromArgb((byte)Math.Max(0, Math.Min(255, 235.0 * alpha)), 255, 255, 255));
                rim.Freeze();
                Pen pen = new Pen(rim, 1.0);
                pen.Freeze();
                Rect r = _hRect;
                if (r.Height > 2.0 && r.Width > 2.0) r.Inflate(-0.5, -0.5);
                double rx = r.Height * 0.5;
                dc.DrawRoundedRectangle(br, pen, r, rx, rx);
            }
            if (_dragging && _opacity > 0.4)
            {
                if (_dragBar == 1 && _hasV && !_vRect.IsEmpty)
                {
                    string lab = FindBubbleLabel(false);
                    if (string.IsNullOrEmpty(lab))
                    {
                        double max = _sv.ScrollableHeight;
                        int pct = max > 0.5 ? (int)Math.Round(_sv.VerticalOffset / max * 100.0) : 0;
                        lab = pct + "%";
                    }
                    DrawPill(dc, lab, _vRect);
                }
            }
        }
    }
}
