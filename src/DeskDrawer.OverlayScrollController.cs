using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

/// <summary>v180-overscrollctl: 覆盖式滚动条同步（短页隐藏、滑块按 视口/内容 比例、贴右侧内边距叠放）与拖动映射；L4，壳字段经 IOverlayScrollHost 读写。</summary>
sealed class OverlayScrollController
{
    readonly IOverlayScrollHost _h;

    internal OverlayScrollController(IOverlayScrollHost h) { _h = h; }

    // v131: 覆盖式滚动条同步（短页隐藏；滑块高按 视口/内容 比例，最小 28）
    // 滚动条挂在 _h.Layers 上，按 _h.Scroll 视口动态定位：12 DIP 命中带落在右侧 20 DIP 内边距中（内缩 2 DIP），4 DIP 滑块居中。
    internal void UpdateOverlayScroll()
    {
        // v274-scrollfx: 旧的标准抽屉专用覆盖条已由 ScrollFx（全抽屉统一、4/8px、16px 感应、0.8s 淡出）接管。
        // 这里只负责把旧层藏掉，避免和新的 Adorner 滚动条出现两条。
        try
        {
            if (_h.SbLayer != null) _h.SbLayer.Visibility = Visibility.Collapsed;
            _h.SbWasVis = false;
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

    internal void SbDragTo(double y)
    {
        if (_h.Scroll == null || _h.SbLayer == null || _h.SbThumb == null) return;
        double track = _h.SbLayer.ActualHeight;
        double max = _h.Scroll.ScrollableHeight;
        double maxTop = track - _h.SbThumbH;
        if (track <= 0 || max <= 0 || maxTop <= 0) return;
        double top = y - _h.SbDragGrab;
        if (top < 0) top = 0;
        if (top > maxTop) top = maxTop;
        _h.Scroll.ScrollToVerticalOffset(top / maxTop * max);
    }
}
