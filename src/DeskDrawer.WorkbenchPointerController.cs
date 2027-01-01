// v197-wbptrctl: 工作台指针交互（标题拖拽/瓦片拖出/根鼠标事件与落点高亮）——从 WbShell.cs 拆出的 L4 控制器
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Sh = System.Windows.Shapes;

sealed class WorkbenchPointerController
{
    IWorkbenchPointerHost _h;
    DragGhost _wbGhost;
    TextBlock _wbGhostSub;
    string _wbGhostKey = "";
    internal WorkbenchPointerController(IWorkbenchPointerHost h) { _h = h; }
    // v273: 画布标题拖拽排序——被拖卡片抬起跟随指针，目标位置让出空位，邻卡弹性滑动
    sealed class WbGapAnim
    {
        internal Border Card;
        internal TranslateTransform T;
        internal double Y, V, Target;
        internal Effect OldEffect;
        internal bool Shadowed;
        internal int OldZ;
    }
    readonly Dictionary<Border, WbGapAnim> _wbGap = new Dictionary<Border, WbGapAnim>();
    Border _wbGapDragCard;
    Point _wbDragStart;
    double _wbGapPitch = 96.0;
    bool _wbGapHooked;
    double _wbGapLastSec = -1.0;
    double[] _wbGapTops = new double[0];
    double[] _wbGapHeights = new double[0];
    int _wbGapSrc = -1;
    ScrollViewer _wbGapSc;
    double _wbGapSc0;
    static readonly Stopwatch WbGapClock = Stopwatch.StartNew();

    // v218-wbmulti: 工作台框选（空白处起框；Ctrl 减选）与多选保持
    bool _wbBoxArmed, _wbBoxing, _wbBoxCtrl;
    Point _wbBoxStart;
    Canvas _wbBoxLayer;
    Sh.Rectangle _wbRubber;
    HashSet<string> _wbBoxHit = new HashSet<string>();
    HashSet<string> _wbSelBase = new HashSet<string>();
    int _wbBoxLogAt;
    // v220-wbscroll: 框选/多选拖动滚动 + 边缘自动滚动
    ScrollViewer _wbBoxSc;
    ScrollViewer _wbDragSc;
    DispatcherTimer _wbScrollTimer;
    int _wbScrollLogAt;
    Point _wbLastRoot;

    internal static bool WbBoxInside(double ratio, bool wasIn)
    {
        return wasIn ? ratio >= 0.15 : ratio >= 0.30;
    }

    internal static double WbEdgeStep(double y, double height, double edgePx)
    {
        if (height <= 0) return 0;
        if (edgePx < 4) edgePx = 4;
        if (edgePx > height / 2) edgePx = height / 2;
        if (y < edgePx)
        {
            double st = -(6 + (edgePx - y) * 0.9);
            return st < -26 ? -26 : st;
        }
        if (y > height - edgePx)
        {
            double st = 6 + (y - (height - edgePx)) * 0.9;
            return st > 26 ? 26 : st;
        }
        return 0;
    }

    /// <summary>v274: 拖拽换位的落点索引——按原始布局（未应用 TranslateTransform）中其余卡片中心线判断，
    /// 指针越过某张卡的垂直中线就把它让到前面；结果即移除源项后的插入下标（= MoveTo 的最终下标）。</summary>
    internal static int WbReorderIndex(double y, int src, double[] tops, double[] heights, double scrollDelta)
    {
        if (tops == null || heights == null || tops.Length == 0 || tops.Length != heights.Length) return -1;
        if (src < 0 || src >= tops.Length) return -1;
        int idx = 0;
        for (int i = 0; i < tops.Length; i++)
        {
            if (i == src) continue;
            double mid = tops[i] - scrollDelta + heights[i] * 0.5;
            if (y > mid) idx++;
        }
        return idx;
    }

    static ScrollViewer WbScrollAncestor(DependencyObject d)
    {
        int guard = 0;
        while (d != null && guard++ < 80)
        {
            ScrollViewer sv = d as ScrollViewer;
            if (sv != null) return sv;
            d = VisualTreeHelper.GetParent(d);
        }
        return null;
    }

    ScrollViewer WbScrollAt(Point p)
    {
        try { return WbScrollAncestor(_h.WbRoot.InputHitTest(p) as DependencyObject); }
        catch (Exception __ex) { Log.Swallow(__ex); return null; }
    }

    void StartWbScrollTimer()
    {
        if (_wbScrollTimer == null)
        {
            _wbScrollTimer = new DispatcherTimer();
            _wbScrollTimer.Interval = TimeSpan.FromMilliseconds(30);
            _wbScrollTimer.Tick += delegate { WbScrollTick(); };
        }
        if (!_wbScrollTimer.IsEnabled) _wbScrollTimer.Start();
    }

    void StopWbScrollTimer()
    {
        if (_wbScrollTimer != null && _wbScrollTimer.IsEnabled) _wbScrollTimer.Stop();
        _wbBoxSc = null;
        _wbDragSc = null;
    }

    void WbScrollTick()
    {
        if (!_h.WbOpen) { StopWbScrollTimer(); return; }
        bool box = _wbBoxing;
        bool drag = _h.WbTDragging;
        bool hdr = _h.WbHDragging;
        if (!box && !drag && !hdr) { StopWbScrollTimer(); return; }
        ScrollViewer sc = box ? _wbBoxSc : _wbDragSc;
        if (sc == null)
        {
            sc = WbScrollAt(_wbLastRoot);
            if (box) _wbBoxSc = sc; else _wbDragSc = sc;
        }
        if (sc == null) return;
        double step = 0;
        try
        {
            Point mp = Mouse.GetPosition(sc);
            step = WbEdgeStep(mp.Y, sc.ActualHeight, 24);
        }
        catch (Exception __ex) { Log.Swallow(__ex); return; }
        if (step == 0) return;
        double before = sc.VerticalOffset;
        sc.ScrollToVerticalOffset(before + step);
        if (Math.Abs(sc.VerticalOffset - before) < 0.01) return;
        if (box) UpdateWbBoxVisual();
        else if (hdr)
        {
            Point hp;
            try { hp = Mouse.GetPosition(_h.WbRoot); } catch (Exception) { hp = _wbLastRoot; }
            _wbLastRoot = ClampWbPoint(hp);
            ApplyWbReorderHover(_wbLastRoot);
        }
        else UpdateWbTileDragHover(_wbLastRoot);
        int now = Environment.TickCount;
        if (unchecked(now - _wbScrollLogAt) > 350)
        {
            _wbScrollLogAt = now;
            Log.Write("workbench auto scroll dy=" + step.ToString("0.0") + " off=" + ((int)sc.VerticalOffset));
        }
    }

    internal void WbRootPreviewWheel(object sender, MouseWheelEventArgs e)
    {
        if (!_h.WbOpen) return;
        if (!(_wbBoxArmed || _wbBoxing || _h.WbTDragging || _h.WbHDragging)) return;
        bool box = _wbBoxArmed || _wbBoxing;
        ScrollViewer sc = box ? _wbBoxSc : _wbDragSc;
        if (sc == null) sc = WbScrollAncestor(e.OriginalSource as DependencyObject);
        if (sc == null) sc = WbScrollAt(_wbLastRoot);
        if (sc == null) return;
        if (box) _wbBoxSc = sc; else _wbDragSc = sc;
        double before = sc.VerticalOffset;
        sc.ScrollToVerticalOffset(before - e.Delta / 120.0 * 60.0);
        e.Handled = true;
        if (_wbBoxing) UpdateWbBoxVisual();
        else if (_h.WbHDragging) ApplyWbReorderHover(_wbLastRoot);
        else if (_h.WbTDragging) UpdateWbTileDragHover(_wbLastRoot);
        Log.Write("workbench wheel dy=" + e.Delta + " off=" + ((int)sc.VerticalOffset));
    }

    void UpdateWbBoxVisual()
    {
        Point bp = _wbLastRoot;
        double bdx = Math.Abs(bp.X - _wbBoxStart.X);
        double bdy = Math.Abs(bp.Y - _wbBoxStart.Y);
        Rect box = new Rect(Math.Min(_wbBoxStart.X, bp.X), Math.Min(_wbBoxStart.Y, bp.Y), bdx, bdy);
        if (_wbRubber != null)
        {
            Canvas.SetLeft(_wbRubber, box.X);
            Canvas.SetTop(_wbRubber, box.Y);
            _wbRubber.Width = box.Width;
            _wbRubber.Height = box.Height;
        }
        ApplyWbBoxSelection(box);
    }

    internal static bool WbIgnoreForBox(DependencyObject src, Grid root)
    {
        DependencyObject d = src;
        int guard = 0;
        while (d != null && d != root && guard++ < 48)
        {
            FrameworkElement fe = d as FrameworkElement;
            if (fe != null)
            {
                string tg = fe.Tag as string;
                if (tg == "wbBtn" || tg == "wbHead" || tg == "wbTop" || tg == "wbNarrow" || tg == "wbFoot" || tg == "wbTile") return true;
            }
            if (d is System.Windows.Controls.Primitives.ButtonBase || d is System.Windows.Controls.Primitives.ScrollBar
                || d is System.Windows.Controls.Primitives.Thumb || d is TextBox) return true;
            d = VisualTreeHelper.GetParent(d);
        }
        return false;
    }

    void EnsureWbBoxLayer()
    {
        if (_wbBoxLayer != null && _wbRubber != null) return;
        Canvas layer = new Canvas();
        layer.IsHitTestVisible = false;
        layer.HorizontalAlignment = HorizontalAlignment.Stretch;
        layer.VerticalAlignment = VerticalAlignment.Stretch;
        Grid.SetRowSpan(layer, 3);
        Panel.SetZIndex(layer, 500);
        Sh.Rectangle rect = new Sh.Rectangle();
        rect.RadiusX = 6; rect.RadiusY = 6;
        rect.Stroke = UiTheme.Accent;
        rect.StrokeThickness = 1.2;
        rect.Fill = new SolidColorBrush(Color.FromArgb(36, 0x7C, 0x9C, 0xFF));
        rect.Visibility = Visibility.Collapsed;
        layer.Children.Add(rect);
        _h.WbRoot.Children.Add(layer);
        _wbBoxLayer = layer;
        _wbRubber = rect;
    }

    Point ClampWbPoint(Point p)
    {
        double w = _h.WbRoot.ActualWidth, h = _h.WbRoot.ActualHeight;
        return new Point(Math.Max(0, Math.Min(w, p.X)), Math.Max(0, Math.Min(h, p.Y)));
    }

    void SyncWbSelectionFromBox()
    {
        _h.Sel.Clear();
        _h.SelTab.Clear();
        foreach (string k in _wbSelBase)
            if (!_wbBoxCtrl || !_wbBoxHit.Contains(k)) _h.SelAdd(k);
        if (!_wbBoxCtrl)
            foreach (string k in _wbBoxHit)
                if (!_wbSelBase.Contains(k)) _h.SelAdd(k);
        _h.Multi = _h.Sel.Count > 0;
        try { _h.ApplySelectionVisual(); } catch (Exception __ex) { Log.Swallow(__ex); }
        _h.UpdateWbSelVisual();
        _h.UpdateWbBar();
    }

    void ApplyWbBoxSelection(Rect box)
    {
        HashSet<string> hit = new HashSet<string>();
        foreach (KeyValuePair<string, Border> kv in _h.WbTiles)
        {
            Border bd = kv.Value;
            if (bd == null || !bd.IsVisible) continue;
            try
            {
                Rect r = bd.TransformToAncestor(_h.WbRoot).TransformBounds(new Rect(0, 0, bd.ActualWidth, bd.ActualHeight));
                Rect inter = Rect.Intersect(box, r);
                if (inter.IsEmpty || r.Height <= 0) continue;
                double ratio = inter.Height / r.Height;
                if (WbBoxInside(ratio, _wbBoxHit.Contains(kv.Key))) hit.Add(kv.Key);
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
        }
        bool same = hit.Count == _wbBoxHit.Count;
        if (same) foreach (string k in hit) if (!_wbBoxHit.Contains(k)) { same = false; break; }
        if (same) return;
        _wbBoxHit = hit;
        SyncWbSelectionFromBox();
        int now = Environment.TickCount;
        if (unchecked(now - _wbBoxLogAt) > 250)
        {
            _wbBoxLogAt = now;
            Log.Write("workbench box select n=" + _h.Sel.Count);
        }
    }

    internal void WbRootPreviewDown(object sender, MouseButtonEventArgs e)
    {
        if (!_h.WbOpen) return;
        if (e.ChangedButton != MouseButton.Left) return;
        if (e.ClickCount > 1)
        {
            // v243: 双击退出的判定放在 Preview 层（WbRoot.MouseLeftButtonDown 在第二次点击时收不到 ClickCount==2）
            if (e.ClickCount != 2) return;
            DependencyObject dblSrc = e.OriginalSource as DependencyObject;
            if (!WbBlankExitSource(dblSrc, _h.WbRoot)) return;
            _wbBoxArmed = false;
            _wbBoxing = false;
            try { if (_h.WbRoot.IsMouseCaptured) _h.WbRoot.ReleaseMouseCapture(); } catch (Exception __ex) { Log.Swallow(__ex); }
            Log.Write("workbench blank dblclick -> exit (preview)");
            e.Handled = true;
            _h.ExitWorkbench();
            return;
        }
        DependencyObject src = e.OriginalSource as DependencyObject;
        if (WbIgnoreForBox(src, _h.WbRoot)) return;
        if (_wbBoxArmed || _wbBoxing) return;
        _wbBoxArmed = true;
        _wbBoxing = false;
        _wbBoxCtrl = (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control;
        _wbBoxStart = ClampWbPoint(e.GetPosition(_h.WbRoot));
        _wbLastRoot = _wbBoxStart;
        _wbBoxSc = WbScrollAncestor(src);
        _wbBoxHit.Clear();
        _wbSelBase.Clear();
        foreach (string k in _h.Sel) _wbSelBase.Add(k);
        try { _h.WbRoot.CaptureMouse(); } catch (Exception __ex) { Log.Swallow(__ex); }
    }

    void HideWbGhost()
    {
        try
        {
            if (_wbGhost != null) { DragGhost g = _wbGhost; _wbGhost = null; _wbGhostSub = null; _wbGhostKey = ""; g.Close(); }
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

    void ShowWbGhost(List<FileItem> items)
    {
        try
        {
            HideWbGhost();
            if (items == null || items.Count == 0) return;
            TextBlock sub;
            DragGhost g = DragGhost.Build(items[0], items.Count, out sub);
            _wbGhost = g; _wbGhostSub = sub; _wbGhostKey = "";
            g.Show();
            g.Follow();
            Log.Write("workbench ghost show n=" + items.Count);
        }
        catch (Exception ex) { Log.Write("workbench ghost " + ex.Message); }
    }

    void SetWbGhostHint(string key, string text)
    {
        if (_wbGhost == null || _wbGhostSub == null) return;
        if (key == _wbGhostKey) return;
        _wbGhostKey = key;
        _wbGhostSub.Text = text ?? "";
        _wbGhostSub.Visibility = string.IsNullOrEmpty(_wbGhostSub.Text) ? Visibility.Collapsed : Visibility.Visible;
    }

    // ---------- 工作台拖动：标题排序 & 卡片入画布 ----------

    double WbCardTop(Border b)
    {
        try { return b.TranslatePoint(new Point(0, 0), _h.WbRoot).Y; }
        catch (Exception) { return double.NaN; }
    }

    void EnsureWbGapLoop()
    {
        if (!_wbGapHooked)
        {
            CompositionTarget.Rendering += OnWbGapRendering;
            _wbGapHooked = true;
            _wbGapLastSec = -1.0;
        }
    }

    void StopWbGapLoop()
    {
        if (_wbGapHooked)
        {
            CompositionTarget.Rendering -= OnWbGapRendering;
            _wbGapHooked = false;
        }
        _wbGapLastSec = -1.0;
    }

    void OnWbGapRendering(object sender, EventArgs e)
    {
        if (_wbGap.Count == 0) { StopWbGapLoop(); return; }
        double now = WbGapClock.Elapsed.TotalSeconds;
        double dt = _wbGapLastSec < 0 ? 0.016 : now - _wbGapLastSec;
        _wbGapLastSec = now;
        if (dt > 0.033) dt = 0.033;
        const double k = 520.0;
        const double c = 34.0;
        bool all = true;
        foreach (KeyValuePair<Border, WbGapAnim> kv in _wbGap)
        {
            WbGapAnim a = kv.Value;
            if (a == null || a.T == null) continue;
            // v274: 被拖卡片直接跟手（不经过弹簧滞后），只让邻卡弹性让位
            if (object.ReferenceEquals(a.Card, _wbGapDragCard))
            {
                a.Y = a.Target; a.V = 0; a.T.Y = a.Target;
                continue;
            }
            double acc = -k * (a.Y - a.Target) - c * a.V;
            a.V += acc * dt;
            a.Y += a.V * dt;
            a.T.Y = a.Y;
            if (Math.Abs(a.Y - a.Target) > 0.05 || Math.Abs(a.V) > 0.5) all = false;
        }
        if (all && !_h.WbHDragging)
        {
            foreach (KeyValuePair<Border, WbGapAnim> kv in _wbGap)
            {
                WbGapAnim a = kv.Value;
                if (a != null && a.T != null) { a.T.Y = a.Target; a.Y = a.Target; a.V = 0; }
            }
            RestoreWbGapCard();
            _wbGap.Clear();
            _wbGapTops = new double[0];
            _wbGapHeights = new double[0];
            _wbGapSrc = -1;
            _wbGapSc = null;
            StopWbGapLoop();
        }
    }

    void RestoreWbGapCard()
    {
        if (_wbGapDragCard == null) return;
        WbGapAnim a;
        if (_wbGap.TryGetValue(_wbGapDragCard, out a) && a != null && a.Shadowed)
        {
            _wbGapDragCard.Effect = a.OldEffect;
            Panel.SetZIndex(_wbGapDragCard, a.OldZ);
            _wbGapDragCard.Opacity = 1.0;
            a.Shadowed = false;
        }
        _wbGapDragCard = null;
    }

    void BeginWbReorderGap(Point p)
    {
        EndWbReorderGap(false);
        string scope = _h.WbHDragScope;
        string id = _h.WbHDragId;
        List<Border> els;
        List<string> ids;
        if (scope == null || id == null) return;
        if (!_h.WbOrderEls.TryGetValue(scope, out els) || els == null) return;
        if (!_h.WbOrderIds.TryGetValue(scope, out ids) || ids == null) return;
        int src = ids.IndexOf(id);
        if (src < 0 || src >= els.Count) return;
        _wbDragStart = p;
        // v274: 记录原始布局（未变换）的顶边与高度，作为拖拽落点判定基准；滚动时只做偏移换算，不再读被平移后的坐标
        _wbGapTops = new double[els.Count];
        _wbGapHeights = new double[els.Count];
        for (int i = 0; i < els.Count; i++)
        {
            Border bb = els[i];
            double tp = bb != null ? WbCardTop(bb) : double.NaN;
            _wbGapTops[i] = double.IsNaN(tp) ? 0.0 : tp;
            _wbGapHeights[i] = bb != null && bb.ActualHeight > 0 ? bb.ActualHeight : _wbGapPitch;
        }
        _wbGapSrc = src;
        _wbGapSc = WbScrollAt(p);
        _wbGapSc0 = _wbGapSc != null ? _wbGapSc.VerticalOffset : 0;
        // 实测相邻卡片的纵向节距（含卡片间距），让位距离与真实布局一致
        _wbGapPitch = 96.0;
        if (els.Count > 1)
        {
            double top = _wbGapTops[src];
            double other = _wbGapTops[src + 1 < els.Count ? src + 1 : src - 1];
            if (top > 0 && other > 0)
            {
                double d = Math.Abs(other - top);
                if (d > 20) _wbGapPitch = d;
            }
        }
        for (int i = 0; i < els.Count; i++)
        {
            Border bd = els[i];
            if (bd == null) continue;
            TranslateTransform tt = bd.RenderTransform as TranslateTransform;
            if (tt == null)
            {
                if (bd.RenderTransform != null && !bd.RenderTransform.Value.IsIdentity) continue;
                tt = new TranslateTransform();
                bd.RenderTransform = tt;
            }
            WbGapAnim a = new WbGapAnim();
            a.Card = bd; a.T = tt; a.Y = tt.Y; a.V = 0; a.Target = tt.Y;
            a.OldZ = Panel.GetZIndex(bd);
            _wbGap[bd] = a;
            if (i == src)
            {
                a.OldEffect = bd.Effect;
                bd.Effect = new DropShadowEffect();
                ((DropShadowEffect)bd.Effect).BlurRadius = 22;
                ((DropShadowEffect)bd.Effect).ShadowDepth = 3;
                ((DropShadowEffect)bd.Effect).Opacity = 0.34;
                ((DropShadowEffect)bd.Effect).Color = Colors.Black;
                a.Shadowed = true;
                bd.Opacity = 0.96;
                Panel.SetZIndex(bd, 60);
                _wbGapDragCard = bd;
            }
        }
        UpdateWbReorderGap(p);
        EnsureWbGapLoop();
    }

    void UpdateWbReorderGap(Point p)
    {
        if (_wbGap.Count == 0 || _h.WbHDragScope == null) return;
        List<Border> els;
        if (!_h.WbOrderEls.TryGetValue(_h.WbHDragScope, out els) || els == null) return;
        int src = -1;
        if (_wbGapDragCard != null)
            for (int i = 0; i < els.Count; i++) if (object.ReferenceEquals(els[i], _wbGapDragCard)) { src = i; break; }
        if (src < 0) return;
        int dst = _h.WbDropIndex;
        int count = els.Count;
        foreach (KeyValuePair<Border, WbGapAnim> kv in _wbGap)
        {
            WbGapAnim a = kv.Value;
            if (a == null || a.Card == null) continue;
            a.Target = 0.0;
            if (object.ReferenceEquals(a.Card, _wbGapDragCard)) continue;
            int i = els.IndexOf(a.Card);
            if (i < 0 || dst < 0 || dst >= count) continue;
            if (dst > src && i > src && i <= dst) a.Target = -_wbGapPitch;
            else if (dst < src && i >= dst && i < src) a.Target = _wbGapPitch;
        }
        WbGapAnim dragA;
        if (_wbGapDragCard != null && _wbGap.TryGetValue(_wbGapDragCard, out dragA) && dragA != null)
        {
            double scrollDelta = _wbGapSc != null ? _wbGapSc.VerticalOffset - _wbGapSc0 : 0;
            dragA.Target = p.Y - _wbDragStart.Y + scrollDelta;
            dragA.Y = dragA.Target; dragA.V = 0; dragA.T.Y = dragA.Target;
        }
        EnsureWbGapLoop();
    }

    int WbReorderIndexFor(Point p)
    {
        if (_wbGapSrc < 0 || _wbGapTops.Length == 0) return -1;
        double scrollDelta = _wbGapSc != null ? _wbGapSc.VerticalOffset - _wbGapSc0 : 0;
        return WbReorderIndex(p.Y, _wbGapSrc, _wbGapTops, _wbGapHeights, scrollDelta);
    }

    void ApplyWbReorderHover(Point p)
    {
        int idx = WbReorderIndexFor(p);
        if (idx != _h.WbDropIndex)
        {
            _h.WbDropIndex = idx;
            UpdateWbDropHighlight();
            Log.Write("workbench drop hover hover=" + (_h.WbHoverId ?? "-") + " shelf=" + (_h.WbHoverShelf ?? "-") + " reorder=" + _h.WbDropIndex);
        }
        UpdateWbReorderGap(p);
    }

    void EndWbReorderGap(bool animate)
    {
        if (_wbGap.Count == 0)
        {
            RestoreWbGapCard();
            StopWbGapLoop();
            return;
        }
        RestoreWbGapCard();
        if (!animate)
        {
            StopWbGapLoop();
            foreach (KeyValuePair<Border, WbGapAnim> kv in _wbGap)
            {
                WbGapAnim a = kv.Value;
                if (a != null && a.T != null) { a.T.Y = 0; a.Y = 0; a.V = 0; }
            }
            _wbGap.Clear();
            _wbGapTops = new double[0];
            _wbGapHeights = new double[0];
            _wbGapSrc = -1;
            _wbGapSc = null;
            return;
        }
        foreach (KeyValuePair<Border, WbGapAnim> kv in _wbGap)
        {
            WbGapAnim a = kv.Value;
            if (a != null) { a.Target = 0.0; }
        }
        EnsureWbGapLoop();
    }

    internal void AttachWbHeaderDrag(FrameworkElement hd, string scope, string cid)
    {
        hd.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left) return;
            if (e.ClickCount > 1) return;
            DependencyObject d = e.OriginalSource as DependencyObject;
            while (d != null && d != hd)
            {
                FrameworkElement fe = d as FrameworkElement;
                if (fe != null && (fe.Tag as string) == "wbBtn") return;
                d = VisualTreeHelper.GetParent(d);
            }
            _h.WbHArmed = true;
            _h.WbHDragging = false;
            _h.WbHDragId = cid;
            _h.WbHDragScope = scope;
            _h.WbDown = e.GetPosition(_h.WbRoot);
        };
    }

    internal void WbRootMouseMove(object sender, MouseEventArgs e)
    {
        if (!_h.WbOpen) return;
        if (e.LeftButton != MouseButtonState.Pressed) return;
        Point p = e.GetPosition(_h.WbRoot);
        if (_wbBoxArmed)
        {
            Point bp = ClampWbPoint(p);
            _wbLastRoot = bp;
            if (!_wbBoxing)
            {
                double bdx = Math.Abs(bp.X - _wbBoxStart.X);
                double bdy = Math.Abs(bp.Y - _wbBoxStart.Y);
                if (bdx < 10 && bdy < 10) return;
                _wbBoxing = true;
                _h.HoverDockCancel(true);
                EnsureWbBoxLayer();
                if (_wbRubber != null) _wbRubber.Visibility = Visibility.Visible;
                Log.Write("workbench box start");
                StartWbScrollTimer();
            }
            if (_wbBoxing)
            {
                UpdateWbBoxVisual();
                return;
            }
        }
        if (_h.WbHArmed && !_h.WbHDragging)
        {
            if (Math.Abs(p.X - _h.WbDown.X) < 4 && Math.Abs(p.Y - _h.WbDown.Y) < 4) return;
            _h.WbHDragging = true;
            _h.WbDropIndex = -1;
            try { _h.WbRoot.CaptureMouse(); } catch (Exception __ex) { Log.Swallow(__ex); }
            Log.Write("workbench header drag start scope=" + _h.WbHDragScope + " id=" + _h.WbHDragId);
            BeginWbReorderGap(p);
            _wbLastRoot = ClampWbPoint(p);
            if (_wbDragSc == null) _wbDragSc = WbScrollAt(_wbLastRoot);
            StartWbScrollTimer();
        }
        if (_h.WbTArmed && !_h.WbTDragging)
        {
            if (Math.Abs(p.X - _h.WbDown.X) < 8 && Math.Abs(p.Y - _h.WbDown.Y) < 8) return;
            if (_h.Sel.Count == 0) return;
            _h.HoverDockCancel(true);   // v114-hover-dock: 开始拖拽前取消悬停位移
            _h.WbTDragging = true;
            _h.ResetWbClick();          // v278-renametime: 拖动后不再延续慢双击改名计时
            try { _h.WbRoot.CaptureMouse(); } catch (Exception __ex) { Log.Swallow(__ex); }
            Log.Write("workbench tile drag start n=" + _h.Sel.Count);
            ShowWbGhost(_h.WbSelItems());
            _wbLastRoot = ClampWbPoint(p);
            _wbDragSc = WbScrollAt(_wbLastRoot);
            StartWbScrollTimer();
        }
        if (_h.WbHDragging)
        {
            _wbLastRoot = ClampWbPoint(p);
            if (_wbDragSc == null) _wbDragSc = WbScrollAt(_wbLastRoot);
            ApplyWbReorderHover(p);
        }
        if (_h.WbTDragging)
        {
            _wbLastRoot = ClampWbPoint(p);
            UpdateWbTileDragHover(_wbLastRoot);
        }
    }

    bool UpdateWbTileDragHover(Point p)
    {
        // v136: 托出工作台 → 交回原生 OLE 拖放（能拖到桌面/聊天窗/任何外部位置）
        if (p.X < -8 || p.Y < -8 || p.X > _h.WbRoot.ActualWidth + 8 || p.Y > _h.WbRoot.ActualHeight + 8)
        {
            WbBeginDragOut();
            return false;
        }
        bool changed = false;
        string hid = null;
        string hsc = null;
        string hshelf = null;
        WbDropTarget direct = _h.WbTargetOf(_h.WbRoot.InputHitTest(p));
        if (direct != null && direct.Kind == "shelf") hshelf = direct.Dir;
        else
        {
            for (int i = 0; i < _h.WbDropEls.Count; i++)
            {
                Border el = _h.WbDropEls[i];
                if (el == null || !el.IsVisible) continue;
                Point q = _h.WbRoot.TranslatePoint(p, el);
                if (q.X >= 0 && q.Y >= 0 && q.X <= el.ActualWidth && q.Y <= el.ActualHeight)
                {
                    hid = _h.WbDropIds[i];
                    hsc = _h.WbDropScopes[i];
                    break;
                }
            }
        }
        bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
        List<FileItem> sel = _h.WbSelItems();
        WbDropDecision dd = null;
        if (hshelf != null)
        {
            WbDropTarget st = new WbDropTarget();
            st.Kind = "shelf"; st.Dir = hshelf;
            dd = WorkbenchDropRouter.RouteInternal(sel, st, ctrl, _h.App.S.ShelfPath);
            if (!dd.Accept) hshelf = null;
        }
        else if (hid != null && hsc != null)
        {
            WbDropTarget ct = new WbDropTarget();
            ct.Kind = "canvas"; ct.Scope = hsc; ct.CanvasId = hid;
            dd = WorkbenchDropRouter.RouteInternal(sel, ct, ctrl, _h.App.S.ShelfPath);
            if (!dd.Accept) { hid = null; hsc = null; }
        }
        if (hshelf != null && dd != null && dd.Accept) _h.WbHintToast(hshelf, dd.Action == WorkbenchDropRouter.ActCopy);
        else if (dd != null && !dd.Accept && hshelf == null && hid == null && !string.IsNullOrEmpty(dd.Hint)) _h.WbDenyToast(dd.Hint);
        if (hid != _h.WbHoverId || hsc != _h.WbHoverScope || hshelf != _h.WbHoverShelf) { _h.WbHoverId = hid; _h.WbHoverScope = hsc; _h.WbHoverShelf = hshelf; changed = true; }
        // v217: 内部拖动虚影——跟随光标并在落点上时显示动作提示
        string gkey = "";
        string gsub = sel.Count > 1 ? ("共 " + sel.Count + " 项") : "";
        if (hshelf != null && dd != null && dd.Accept)
        {
            gkey = "shelf:" + hshelf + ":" + dd.Action;
            gsub = (dd.Action == WorkbenchDropRouter.ActCopy ? "松开 · 复制到「" : "松开 → 移到「") + dd.Label + "」";
        }
        else if (hid != null && hsc != null && dd != null && dd.Accept)
        {
            gkey = "canvas:" + hsc + ":" + hid;
            string nm = hid == CanvasStore.FilterUngrouped ? "未分组" : "画布";
            CanvasDef cd = hid == CanvasStore.FilterUngrouped ? null : CanvasStore.Find(hsc, hid);
            if (cd != null) nm = cd.Name;
            gsub = "松开 → 加入「" + nm + "」";
        }
        SetWbGhostHint(gkey, gsub);
        if (_wbGhost != null) _wbGhost.Follow();
        if (changed)
        {
            UpdateWbDropHighlight();
            Log.Write("workbench drop hover hover=" + (_h.WbHoverId ?? "-") + " shelf=" + (_h.WbHoverShelf ?? "-") + " reorder=" + _h.WbDropIndex);
        }
        return changed;
    }

    internal void WbBeginDragOut()
    {
        StopWbScrollTimer();
        HideWbGhost();
        _h.WbTDragging = false;
        _h.WbTArmed = false;
        _h.WbHoverId = null; _h.WbHoverScope = null; _h.WbHoverShelf = null;
        try { if (_h.WbRoot.IsMouseCaptured) _h.WbRoot.ReleaseMouseCapture(); } catch (Exception __ex) { Log.Swallow(__ex); }
        List<FileItem> group = _h.WbSelItems();
        UpdateWbDropHighlight();
        if (group.Count == 0) return;
        _h.HoverDockCancel(true);
        Log.Write("workbench drag -> ole n=" + group.Count);
        _h.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate
        {
            if (!_h.WbOpen) return;
            try { _h.DragOutGroup(_h.WbRoot, group); }
            catch (Exception ex) { Log.Write("workbench ole drag fail " + ex.Message); }
            if (!_h.WbOpen) return;
            _h.LastSig = null;
            _h.Refresh();
            if (_h.WbOpen) _h.RebuildWorkbench();
        }));
    }

    internal void UpdateWbDropHighlight()
    {
        for (int i = 0; i < _h.WbDropEls.Count; i++)
        {
            Border el = _h.WbDropEls[i];
            if (el == null) continue;
            bool on = _h.WbHoverId != null && _h.WbHoverId == _h.WbDropIds[i] && _h.WbHoverScope == _h.WbDropScopes[i];
            el.BorderBrush = on ? UiTheme.Accent : UiTheme.Line;
            el.Background = on ? UiTheme.AccentTint : Brushes.Transparent;
        }
        // v136: 收纳盒 chip 落点高亮（只换画刷；BorderThickness 在 MakeWbShelfChip 里恒为 1.5）
        if (_h.WbShelfSide != null)
        {
            foreach (UIElement u in _h.WbShelfSide.Children)
            {
                Border cb = u as Border;
                if (cb == null || cb.Uid == null || !cb.Uid.StartsWith("wbdir:", StringComparison.Ordinal)) continue;
                string d = cb.Uid.Substring(6).TrimEnd('\\');
                bool on = _h.WbHoverShelf != null && string.Equals(d, _h.WbHoverShelf.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
                cb.BorderBrush = on ? UiTheme.Accent : Brushes.Transparent;
            }
        }
    }

    // v241: 画布卡片内的空白（卡片底色区、瓦片之间/下方）同样算「空白」；只忽略真正可交互的控件。
    internal static bool WbBlankExitSource(DependencyObject src, FrameworkElement root)
    {
        DependencyObject d = src;
        int guard = 0;
        while (d != null && d != root && guard++ < 48)
        {
            FrameworkElement fe = d as FrameworkElement;
            if (fe != null)
            {
                string tg = fe.Tag as string;
                if (tg == "wbTile" || tg == "wbBtn" || tg == "wbHead" || tg == "wbTop" || tg == "wbNarrow" || tg == "wbFoot") return false;
            }
            if (d is System.Windows.Controls.Primitives.ButtonBase || d is System.Windows.Controls.Primitives.ScrollBar
                || d is System.Windows.Controls.Primitives.Thumb || d is TextBox) return false;
            d = VisualTreeHelper.GetParent(d);
        }
        return d == root;
    }

    internal void WbRootMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!_h.WbOpen) return;
        if (e.ChangedButton != MouseButton.Left) return;
        if (e.ClickCount != 2) return;
        if (!WbBlankExitSource(e.OriginalSource as DependencyObject, _h.WbRoot)) return;
        Log.Write("workbench blank dblclick -> exit");
        _h.ExitWorkbench();
        e.Handled = true;
    }

    internal void WbRootMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_wbBoxArmed || _wbBoxing)
        {
            bool wasBoxing = _wbBoxing;
            StopWbScrollTimer();
            _wbBoxArmed = false;
            _wbBoxing = false;
            _wbBoxCtrl = false;
            try { if (_h.WbRoot.IsMouseCaptured) _h.WbRoot.ReleaseMouseCapture(); } catch (Exception __ex) { Log.Swallow(__ex); }
            if (_wbRubber != null) _wbRubber.Visibility = Visibility.Collapsed;
            if (wasBoxing)
            {
                Log.Write("workbench box done n=" + _h.Sel.Count);
                _h.Grace(3000);
            }
            else
            {
                // 空白单击：清空选择
                if (_h.Sel.Count > 0)
                {
                    _h.Sel.Clear();
                    _h.SelTab.Clear();
                    _h.Multi = false;
                    try { _h.ApplySelectionVisual(); } catch (Exception __ex) { Log.Swallow(__ex); }
                    _h.UpdateWbSelVisual();
                    _h.UpdateWbBar();
                }
                // v243: 空白单击不再挂 3s Grace（会让离开工作台后迟迟不收；真实交互由菜单/拖拽/框选等状态守护）
                Log.Write("workbench blank click");
            }
            e.Handled = true;
            return;
        }
        StopWbScrollTimer();
        bool wasH = _h.WbHDragging;
        bool wasT = _h.WbTDragging;
        bool wasArmed = _h.WbHArmed || _h.WbTArmed;
        bool wasTileArmed = _h.WbTArmed;
        if (wasT) HideWbGhost();
        _h.WbHArmed = false;
        _h.WbTArmed = false;
        if (!wasH && !wasT)
        {
            if (wasArmed) _h.WbRoot.ReleaseMouseCapture();
            if (wasTileArmed && _h.Sel.Count == 1)
            {
                string clickedKey = null;
                foreach (string sk in _h.Sel) { clickedKey = sk; break; }
                if (clickedKey != null) _h.ScheduleWbRename(clickedKey);
            }
            // v144-clickselect: 工作台瓦片单击只负责选中；打开走双击 / 回车
            return;
        }
        string dragId = _h.WbHDragId;
        string dragScope = _h.WbHDragScope;
        int dropIdx = _h.WbDropIndex;
        string hoverId = _h.WbHoverId;
        string hoverScope = _h.WbHoverScope;
        string hoverShelf = _h.WbHoverShelf;
        List<FileItem> dragItems = wasT ? _h.WbSelItems() : null;
        _h.WbHDragging = false;
        _h.WbTDragging = false;
        _h.WbDropIndex = -1;
        _h.WbHoverId = null;
        _h.WbHoverScope = null;
        _h.WbHoverShelf = null;
        try { _h.WbRoot.ReleaseMouseCapture(); } catch (Exception __ex) { Log.Swallow(__ex); }
        bool did = false;
        if (wasH && dragScope != null && dragId != null && dropIdx >= 0)
        {
            if (CanvasStore.MoveTo(dragScope, dragId, dropIdx))
            {
                did = true;
                Log.Write("workbench reorder scope=" + dragScope + " id=" + dragId + " -> " + dropIdx);
            }
        }
        if (wasT && dragItems != null && dragItems.Count > 0)
        {
            if (hoverShelf != null)
            {
                // 拖到收纳盒：真实移动 / Ctrl 复制（MoveItemsTo 自带冲突问询、撤销、跨盘、画布迁移）
                WbDropTarget st = new WbDropTarget();
                st.Kind = "shelf"; st.Dir = hoverShelf;
                bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
                WbDropDecision dd = WorkbenchDropRouter.RouteInternal(dragItems, st, ctrl, _h.App.S.ShelfPath);
                int n = 0;
                if (dd.Accept)
                {
                    if (dd.Action == WorkbenchDropRouter.ActCopy)
                    {
                        _h.CopyItemsTo(dd.Items, dd.Dir, dd.Label);
                        n = dd.Items.Count;
                        if (n > 0) did = true;
                    }
                    else
                    {
                        n = _h.MoveItemsTo(dd.Items, dd.Dir, dd.Label, true);
                        if (n > 0)
                        {
                            did = true;
                            _h.ShowToast("已移到 「" + dd.Label + "」", 3000, "移动 " + n + " 项 · 工作台收纳盒");
                        }
                    }
                }
                Log.Write("workbench drop shelf=" + hoverShelf + " action=" + dd.Action + " n=" + n);
            }
            else if (hoverId != null && hoverScope != null)
            {
                // 拖到画布：只改视图分组；收纳盒里的文件先移回桌面再归组
                WbDropTarget ct = new WbDropTarget();
                ct.Kind = "canvas"; ct.Scope = hoverScope; ct.CanvasId = hoverId;
                WbDropDecision dd = WorkbenchDropRouter.RouteInternal(dragItems, ct, false, _h.App.S.ShelfPath);
                int changed = 0;
                int moved = 0;
                if (dd.Accept)
                {
                    if (dd.Action == WorkbenchDropRouter.ActMoveGroup)
                    {
                        List<string> track = new List<string>();
                        moved = _h.MoveItemsTo(dd.MoveOut, _h.DesktopPath, "桌面", true, track);
                        foreach (string np in track)
                            if (CanvasStore.AssignKey(dd.Scope, np, dd.CanvasId)) changed++;
                    }
                    changed += CanvasStore.AssignMany(dd.Scope, dd.Items, dd.CanvasId);
                }
                Log.Write("workbench drop canvas=" + (dd.CanvasId ?? CanvasStore.FilterUngrouped) + " action=" + dd.Action + " n=" + changed + "/" + dragItems.Count + " moved=" + moved);
                if (changed > 0 || moved > 0) did = true;
            }
        }
        EndWbReorderGap(!did);
        if (did)
        {
            _h.LastSig = null;
            _h.Refresh();
            _h.RebuildWorkbench();
        }
        else
        {
            UpdateWbDropHighlight();
        }
    }
}
