using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

// v170: Part.Win.cs 的滚动位置记忆（v64/v84f/v84g/v104）搬到 L4 ScrollStateController；
// 只经窄接口 IScrollHost 访问壳（壳持有 ScrollViewer/CardPanel 与 Part.UI 里的滚动状态字段）。
// 行为与拆分前逐行等价：按页/收纳盒记忆、恢复前夹取、1500ms 写盘闸门、补滚重试、停稳对齐整行。
sealed class ScrollStateController
{
    readonly IScrollHost _h;

    internal ScrollStateController(IScrollHost h) { _h = h; }

    internal string ScrollKeyNow()
    {
        if (_h.ScrollTab == 0) return "__apps__";
        if (_h.ScrollTab == 1) return "__files__";
        return "z:" + _h.ShelfViewKey();
    }

    internal void SaveScrollNow()
    {
        Settings st = _h.ScrollSettings;
        ScrollViewer scroll = _h.ScrollViewer;
        if (st == null || scroll == null) return;
        double v = ClampScrollOffset(scroll.VerticalOffset, scroll.ScrollableHeight);
        double max = scroll.ScrollableHeight;
        string key = ScrollKeyNow();
        st.SetScrollFor(key, v);
        st.Save();
        // v84g: 切页/关抽屉都把离场位置写盘，便于排查
        Log.Write("scroll save " + key + " off=" + (int)v
                  + " max=" + (int)max + " h=" + (int)scroll.ViewportHeight);
    }

    // v249-proptests: 滚动偏移夹取（负值归 0；max>0.5 时不超过 max）
    internal static double ClampScrollOffset(double v, double max)
    {
        if (v < 0) v = 0;
        if (max > 0.5 && v > max) v = max;
        return v;
    }

    // v249-proptests: 恢复/防抖期间的 ScrollChanged 不落盘
    internal static bool ShouldDeferScrollSave(bool pending, int blockUntilTick, int nowTick)
    {
        if (pending) return true;
        return unchecked(blockUntilTick - nowTick) > 0;
    }

    internal void MarkScrollRestore()
    {
        string k = ScrollKeyNow();
        if (k == _h.ScrollKeyLast) return;
        _h.ScrollKeyLast = k;
        _h.ScrollRestoreKey = k;
        _h.ScrollRestorePending = true;
    }

    internal void ForceScrollRestore()
    {
        string k = ScrollKeyNow();
        _h.ScrollRestoreKey = k;
        _h.ScrollKeyLast = k;
        _h.ScrollRestorePending = true;
    }

    internal void ApplyScrollRestore()
    {
        if (!_h.ScrollRestorePending) return;
        ScrollViewer scroll = _h.ScrollViewer;
        Settings st = _h.ScrollSettings;
        if (scroll == null || st == null) { _h.ScrollRestorePending = false; return; }
        double v = st.ScrollFor(_h.ScrollRestoreKey);
        if (_h.WrapReady && _h.WrapRowHeight >= 8) v = _h.SnapWrapOffset(v);
        else v = Math.Floor(v / 116.0 + 0.001) * 116.0;
        _h.ScrollRestorePending = false;
        if (v <= 0.5) return;
        string key = _h.ScrollRestoreKey;
        _h.ScrollDispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(delegate
        {
            try
            {
                scroll.ScrollToVerticalOffset(v);
                Log.Write("scroll restore " + key + " = " + (int)v);
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
        }));
    }

    /// <summary>v84f: 同步恢复滚动——extent 未就绪时补一次 retry；恢复期间不把位置写回存档</summary>
    internal void RestoreScrollNow()
    {
        if (!_h.ScrollRestorePending) return;
        ScrollViewer scroll = _h.ScrollViewer;
        Settings st = _h.ScrollSettings;
        if (scroll == null || st == null || !_h.WrapReady) return;
        if (!_h.ScrollHostVisible || scroll.ViewportHeight <= 0) return;   // 抽屉关着时留给打开路径（ForceScrollRestore）
        double v = st.ScrollFor(_h.ScrollRestoreKey);
        _h.ScrollRestorePending = false;
        _h.ScrollSaveBlockUntil = Environment.TickCount + 1500;   // v84f: 恢复过程中的 ScrollChanged 一律不落盘
        string key = _h.ScrollRestoreKey;
        try
        {
            scroll.UpdateLayout();                     // 先让 CardPanel 的 extent（整表高度）生效
            // v104: 分组行表行高不等，布局完成后再把偏移吸到所在行顶部
            if (_h.WrapRowHeight >= 8) v = _h.SnapWrapOffset(v);
            else v = Math.Floor(v / 116.0 + 0.001) * 116.0;
            double max = scroll.ScrollableHeight;      // v84g: 内容变矮时旧偏移会越界，先夹住
            double want = ClampScrollOffset(v, max);
            if (max > 0.5 && want < Math.Max(0.0, v)) { Log.Write("scroll clamp " + _h.ScrollRestoreKey + " want=" + (int)Math.Max(0.0, v) + " max=" + (int)max); }
            double beforeOff = scroll.VerticalOffset;
            scroll.ScrollToVerticalOffset(want);
            // v251-perf: 偏移未变时省掉第二次 UpdateLayout（首帧 realize 已在上面完成）
            if (Math.Abs(scroll.VerticalOffset - beforeOff) > 0.01 || Math.Abs(want - beforeOff) > 0.01)
                scroll.UpdateLayout();                 // 再让 realize 窗口落到目标行
            Log.Write("scroll restore (sync) " + key + " = " + (int)v + " got=" + (int)scroll.VerticalOffset
                      + " max=" + (int)scroll.ScrollableHeight + " ext=" + (int)scroll.ExtentHeight
                      + " vp=" + (int)scroll.ViewportHeight);
            if (Math.Abs(scroll.VerticalOffset - v) > 1.0)
            {
                _h.ScrollDispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(delegate
                {
                    try
                    {
                        scroll.UpdateLayout();
                        scroll.ScrollToVerticalOffset(Math.Max(0.0, v));
                        scroll.UpdateLayout();
                        _h.ScrollSaveBlockUntil = Environment.TickCount + 800;
                        Log.Write("scroll restore retry " + key + " want=" + (int)v + " got=" + (int)scroll.VerticalOffset);
                    }
                    catch (Exception __ex) { Log.Swallow(__ex); }
                }));
            }
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

    internal void ApplyScrollRestoreRetry()
    {
        ScrollViewer scroll = _h.ScrollViewer;
        Settings st = _h.ScrollSettings;
        if (scroll == null || st == null) return;
        double v = st.ScrollFor(_h.ScrollKeyLast);
        if (v <= 0.5) return;
        string key = _h.ScrollKeyLast;
        _h.ScrollDispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(delegate
        {
            try
            {
                scroll.ScrollToVerticalOffset(v);
                Log.Write("scroll restore (chunk) " + key + " = " + (int)v);
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
        }));
    }

    /// <summary>v76.1: 滚动停稳后对齐到整行，避免视口顶部露出半截卡片</summary>
    internal void SnapScrollToRow()
    {
        try
        {
            ScrollViewer scroll = _h.ScrollViewer;
            if (scroll == null || !_h.WrapReady) return;
            if (_h.Boxing || _h.DragArmed || _h.Overlay != null) return;
            double v = scroll.VerticalOffset;
            double t = (_h.WrapRowHeight >= 8) ? _h.SnapWrapOffset(v) : Math.Floor(v / 116.0 + 0.001) * 116.0;
            if (Math.Abs(v - t) > 0.6) scroll.ScrollToVerticalOffset(t);
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }
}
