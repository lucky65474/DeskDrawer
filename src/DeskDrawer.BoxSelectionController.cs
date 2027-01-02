using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Sh = System.Windows.Shapes;

/// <summary>v160: 框选（空白处拖动）与滚轮/边缘自动滚控制器（L4）。控件与状态字段留在装配壳，经 IBoxSelectionHost 进出。</summary>
sealed class BoxSelectionController
{
    readonly IBoxSelectionHost _h;
    int _boxLogAt;
    int _boxLogN = -1;

    internal BoxSelectionController(IBoxSelectionHost h) { _h = h; }

    internal static bool OnScrollBar(DependencyObject src)
    {
        DependencyObject d = src;
        int guard = 0;
        while (d != null && guard++ < 32)
        {
            if (d is ScrollBar) return true;
            d = VisualTreeHelper.GetParent(d);
            if (d == null) break;
        }
        return false;
    }

    internal static DependencyObject UpToCard(DependencyObject src)
    {
        DependencyObject d = src;
        int guard = 0;
        while (d != null && guard++ < 32)
        {
            Border bd = d as Border;
            if (bd != null && bd.Tag is string) return bd;
            d = VisualTreeHelper.GetParent(d);
            if (d == null) break;
        }
        return null;
    }

    internal void OnPreviewDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        if (_h.OverlayOpen) return;   // 覆盖层打开时，点击交给覆盖层
        _h.ClearLocateHint();   // v1.2.2: 点击别处/空白清除定位强调
        if (OnScrollBar(e.OriginalSource as DependencyObject)) return;   // v80.4: 滚动条自己处理拖动
        Border card0 = UpToCard(e.OriginalSource as DependencyObject) as Border;
        string k0 = card0 == null ? null : card0.Tag as string;
        if (k0 != null) return;   // 按在卡片上：交给卡片自己处理（选中 / 整组拖）
        if (e.ClickCount == 2)
        {
            _h.BoxArmed = false;
            _h.Boxing = false;
            _h.ReleaseHostMouse();
            Log.Write("blank dblclick -> workbench");
            _h.EnterWorkbench();
            return;
        }
        _h.DragArmed = false; _h.DragMoved = false;   // 空白按下：清掉上一次按卡片遗留的拖拽预备态
        string rk = _h.RenamingKey;
        if (rk != null)
        {
            TextBox editing;
            bool onEdit = _h.InlineEdits.TryGetValue(rk, out editing) && editing != null && _h.IsAncestor(editing, e.OriginalSource as DependencyObject);
            if (!onEdit)
            {
                _h.CommitInlineRename();
                e.Handled = true;
                return;
            }
        }

        _h.BoxCtrl = (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control;
        _h.BoxSubtract = _h.BoxCtrl;
        _h.BoxArmed = true;
        _h.Boxing = false;
        _h.BoxPressedCard = null;
        _h.BoxHit.Clear();
        _h.BoxAdded.Clear();
        CardPanel wrap = _h.WrapHost as CardPanel;
        _h.BoxStartContent = ClampToContent(e.GetPosition(wrap));
        _h.BoxStart = BoxToHost(_h.BoxStartContent);
        _h.CaptureHostMouse();
    }

    internal void OnPreviewMove(object sender, MouseEventArgs e)
    {
        if (_h.OverlayOpen) return;
        if (!_h.BoxArmed) return;
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            _h.BoxArmed = false;
            EndBox();
            return;
        }
        CardPanel wrap = _h.WrapHost as CardPanel;
        Point c1 = ClampToContent(e.GetPosition(wrap));
        Point c0 = _h.BoxStartContent;
        Point h0 = BoxToHost(c0);
        Point h1 = BoxToHost(c1);
        _h.BoxStart = h0;
        double dx = Math.Abs(h1.X - h0.X);
        double dy = Math.Abs(h1.Y - h0.Y);
        if (!_h.Boxing && (dx > 10 || dy > 10))
        {
            _h.HoverDockCancel(true);   // v114-hover-dock: 开始框选取消悬停位移
            _h.Boxing = true;
            Sh.Rectangle rub = _h.Rubber;
            rub.Visibility = Visibility.Visible;
            StartAutoScroll();
            TextBlock cnt = _h.CountText;
            if (cnt != null) cnt.Text = "框选：拖过去就打勾，反向划过可取消";
        }
        if (!_h.Boxing) return;
        double cx = Math.Min(c0.X, c1.X);
        double cy = Math.Min(c0.Y, c1.Y);
        double cw = Math.Abs(c1.X - c0.X);
        double ch = Math.Abs(c1.Y - c0.Y);
        Point rh0 = BoxToHost(new Point(cx, cy));
        Point rh1 = BoxToHost(new Point(cx + cw, cy + ch));
        Sh.Rectangle rubber = _h.Rubber;
        Canvas.SetLeft(rubber, Math.Min(rh0.X, rh1.X));
        Canvas.SetTop(rubber, Math.Min(rh0.Y, rh1.Y));
        rubber.Width = Math.Abs(rh1.X - rh0.X);
        rubber.Height = Math.Abs(rh1.Y - rh0.Y);
        ApplyBoxSelection(new Rect(cx, cy, cw, ch));
    }

    internal void OnPreviewUp(object sender, MouseButtonEventArgs e)
    {
        if (_h.OverlayOpen) return;
        if (!_h.BoxArmed) return;
        _h.BoxArmed = false;
        bool wasBoxing = _h.Boxing;
        EndBox();
        string pc = _h.BoxPressedCard;
        if (!wasBoxing && pc != null)
        {
            FileItem pressed;
            if (_h.ByKey.TryGetValue(pc, out pressed)) _h.ToggleSel(pressed);
            _h.SuppressCardUp = true;
            e.Handled = true;
        }
        if (!wasBoxing && pc == null) _h.ClearSelection();   // 空白处点一下 = 清空已选
        _h.BoxPressedCard = null;
        if (wasBoxing) Log.Write("box select n=" + _h.Sel.Count);
    }

    internal void EndBox()
    {
        StopAutoScroll();
        _h.ReleaseHostMouse();
        Sh.Rectangle rub = _h.Rubber;
        if (rub != null) rub.Visibility = Visibility.Collapsed;
        if (_h.Boxing)
        {
            _h.Boxing = false;
            _h.UpdateCountText();
        }
    }

    // 框选点夹在“当前可见的内容视口”内：滚动后视口留白里的点按视口边缘算
    internal Point ClampToContent(Point p)
    {
        ScrollViewer sc = _h.Scroll;
        CardPanel wrap = _h.WrapHost as CardPanel;
        double ox = 0, oy = 0, vw = 0, vh = 0;
        try
        {
            ox = sc.HorizontalOffset;
            oy = sc.VerticalOffset;
            vw = sc.ViewportWidth;
            vh = sc.ViewportHeight;
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        if (double.IsNaN(vw) || vw <= 0) vw = wrap.ActualWidth;
        if (double.IsNaN(vh) || vh <= 0) vh = wrap.ActualHeight;
        double minX = Math.Max(0, ox), maxX = Math.Max(minX, ox + vw);
        double minY = Math.Max(0, oy), maxY = Math.Max(minY, oy + vh);
        if (p.X < minX) p.X = minX;
        if (p.X > maxX) p.X = maxX;
        if (p.Y < minY) p.Y = minY;
        if (p.Y > maxY) p.Y = maxY;
        return p;
    }

    internal Point BoxToHost(Point contentPt)
    {
        try { return _h.WrapHost.TransformToAncestor(_h.HostGrid).Transform(contentPt); }
        catch { return contentPt; }
    }

    // 滚动后按“内容锚点 + 当前鼠标”重画框，框跟着内容走
    internal void SyncBoxFromMouse()
    {
        if (!_h.Boxing) return;
        Point c0 = _h.BoxStartContent;
        Point c1;
        try { c1 = ClampToContent(Mouse.GetPosition(_h.WrapHost)); }
        catch { return; }
        double cx = Math.Min(c0.X, c1.X);
        double cy = Math.Min(c0.Y, c1.Y);
        double cw = Math.Abs(c1.X - c0.X);
        double ch = Math.Abs(c1.Y - c0.Y);
        Point rh0 = BoxToHost(new Point(cx, cy));
        Point rh1 = BoxToHost(new Point(cx + cw, cy + ch));
        Sh.Rectangle rubber = _h.Rubber;
        Canvas.SetLeft(rubber, Math.Min(rh0.X, rh1.X));
        Canvas.SetTop(rubber, Math.Min(rh0.Y, rh1.Y));
        rubber.Width = Math.Abs(rh1.X - rh0.X);
        rubber.Height = Math.Abs(rh1.Y - rh0.Y);
        ApplyBoxSelection(new Rect(cx, cy, cw, ch));
    }

    internal void OnPreviewWheel(object sender, MouseWheelEventArgs e)
    {
        ScrollViewer sc = _h.Scroll;
        if (sc == null) return;
        if (_h.OverlayOpen) return;              // 覆盖层自己处理滚轮
        if (_h.Boxing)                           // 框选中鼠标被 host 捕获，手动转给 ScrollViewer
        {
            sc.ScrollToVerticalOffset(sc.VerticalOffset - e.Delta / 120.0 * 60.0);
            e.Handled = true;
            SyncBoxFromMouse();
            return;
        }
        // v76.1b：一档一行、立即对齐（跟手），不再放给系统滚动后延迟补一帧
        CardPanel wrap = _h.WrapHost as CardPanel;
        if (wrap == null) return;
        double row = wrap.RowHeight > 8 ? wrap.RowHeight : 116;
        _h.WheelFrac = _h.WheelFrac + e.Delta / 120.0;
        e.Handled = true;                          // 无论是否满一格都先吃掉，避免系统再滚一次
        double rows = Math.Truncate(_h.WheelFrac);
        if (Math.Abs(rows) < 1) return;            // 触控板细滚动先攒着
        _h.WheelFrac = _h.WheelFrac - rows;
        double max = Math.Max(0, sc.ScrollableHeight);
        double target = sc.VerticalOffset - rows * row;
        if (wrap.HasHeaders)
        {
            // v104: 分组行高不等——按可视行逐格走（不卡表头、不跳行）
            int steps = (int)Math.Abs(rows);
            int dir = rows < 0 ? 1 : -1;           // 滚轮向下(负 delta) → 下一行（Top 更大）
            target = sc.VerticalOffset;
            for (int si = 0; si < steps; si++) target = wrap.WheelStep(target, dir);
        }
        if (target < 0) target = 0;
        if (target > max) target = max;
        sc.ScrollToVerticalOffset(target);
        if (Environment.GetEnvironmentVariable("DESKDRAWER_LOG_WHEEL") == "1")
            Log.Write("wheel rows=" + rows.ToString("0.0") + " row=" + row.ToString("0") + " off=" + target.ToString("0"));
    }

    internal void StartAutoScroll()
    {
        DispatcherTimer t = _h.AutoScrollTimer;
        if (t == null)
        {
            t = new DispatcherTimer();
            t.Interval = TimeSpan.FromMilliseconds(30);
            t.Tick += delegate { AutoScrollTick(); };
            _h.AutoScrollTimer = t;
        }
        t.Start();
    }

    internal void StopAutoScroll()
    {
        DispatcherTimer t = _h.AutoScrollTimer;
        if (t != null) t.Stop();
    }

    // 拖到内容区上下边缘自动滚动（越靠边越快，6~26 DIP/帧）
    internal void AutoScrollTick()
    {
        if (!_h.Boxing || _h.Scroll == null) { StopAutoScroll(); return; }
        ScrollViewer sc = _h.Scroll;
        Point m;
        try { m = Mouse.GetPosition(sc); } catch { return; }
        double h = sc.ActualHeight;
        if (h < 40) return;
        const double edge = 24;
        double step = 0;
        if (m.Y < edge) step = -(6 + (edge - m.Y) * 0.9);
        else if (m.Y > h - edge) step = 6 + (m.Y - (h - edge)) * 0.9;
        if (Math.Abs(step) < 0.5) return;
        step = Math.Max(-26, Math.Min(26, step));
        double before = sc.VerticalOffset;
        sc.ScrollToVerticalOffset(before + step);
        if (Math.Abs(sc.VerticalOffset - before) < 0.01) return;
        SyncBoxFromMouse();
    }

    // v249-proptests: 框选滞回阈值（进入 30% / 留存 15%，防边界抖动）
    internal static bool BoxEnter(double ratio) { return ratio >= 0.30; }
    internal static bool BoxStay(double ratio, bool wasIn) { return wasIn ? ratio >= 0.15 : BoxEnter(ratio); }

    internal void ApplyBoxSelection(Rect contentBox)
    {
        int hit = 0;
        CardPanel wrap = _h.WrapHost as CardPanel;
        foreach (KeyValuePair<string, Border> kv in _h.Cards)
        {
            FileItem it;
            if (!_h.ByKey.TryGetValue(kv.Key, out it) || it == null || it.Virtual != null) continue;
            try
            {
                // 卡片 TransformToAncestor(_wrap) 给的是“视口坐标”（滚动偏移已减掉），框是“内容坐标”，统一到视口坐标再比
                Rect r = kv.Value.TransformToAncestor(wrap)
                    .TransformBounds(new Rect(0, 0, kv.Value.ActualWidth, kv.Value.ActualHeight));
                // 相交面积判定：框覆盖卡片面积 ≥30% 即选中；离开时降到 15% 以下才算离开（防抖）
                // 卡片矩形 r 已是内容坐标（TranslatePoint 到 _wrap），所以框也用内容坐标，绝不能再减滚动偏移
                Rect viewBox = contentBox;
                Rect inter = Rect.Intersect(r, viewBox);
                // 长条卡片（单行 380x41）用面积占比永远到不了 30%：改为“卡片高度被覆盖比例”，横着扫/竖着扫都灵
                double ratio = inter.IsEmpty ? 0 : inter.Height / Math.Max(1, r.Height);
                bool wasIn = _h.BoxHit.Contains(kv.Key);
                bool inside = BoxStay(ratio, wasIn);
                if (inside != wasIn)
                {
                    if (inside) _h.BoxHit.Add(kv.Key);
                    else _h.BoxHit.Remove(kv.Key);
                    if (_h.BoxSubtract)
                    {
                        // Ctrl + 拖框 = 减选：框到就撤掉
                        if (inside) _h.SelRemove(kv.Key);
                    }
                    else if (inside)
                    {
                        // 框到就加进来；之前选着的不动（相加）
                        if (!_h.Sel.Contains(kv.Key)) { _h.SelAdd(kv.Key); _h.BoxAdded.Add(kv.Key); }
                    }
                    else if (_h.BoxAdded.Contains(kv.Key))
                    {
                        // 只有本次拖框新加进来的，扫出去才撤掉
                        _h.SelRemove(kv.Key);
                        _h.BoxAdded.Remove(kv.Key);
                    }
                }
                if (inside) hit++;
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
        }
        _h.Multi = _h.Sel.Count > 0;
        _h.ApplySelectionVisual();
        _h.UpdateMultiVisual();
        TextBlock cnt = _h.CountText;
        if (_h.Boxing && cnt != null) cnt.Text = "框选：已选 " + _h.Sel.Count + " 项";
        LogBoxSelect(_h.Sel.Count, _h.Multi);
    }

    void LogBoxSelect(int n, bool multi)
    {
        int now = Environment.TickCount;
        if (n == _boxLogN && now - _boxLogAt < 250) return;
        _boxLogN = n;
        _boxLogAt = now;
        Log.Write("box select n=" + n + " multi=" + multi + " ratio>=0.30");
    }
}
