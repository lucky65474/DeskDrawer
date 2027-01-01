using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// v160: 框选/滚轮/边缘自动滚逻辑已迁入 BoxSelectionController（L4）；本文件只留薄壳转发（事件入口 + 静态助手）。
partial class DrawerWindow
{
    BoxSelectionController _boxCtl;
    BoxSelectionController BoxCtl { get { if (_boxCtl == null) _boxCtl = new BoxSelectionController(this); return _boxCtl; } }

    static bool OnScrollBar(DependencyObject src) { return BoxSelectionController.OnScrollBar(src); }
    static DependencyObject UpToCard(DependencyObject src) { return BoxSelectionController.UpToCard(src); }

    void Host_PreviewDown(object sender, MouseButtonEventArgs e) { BoxCtl.OnPreviewDown(sender, e); }
    void Host_PreviewMove(object sender, MouseEventArgs e) { BoxCtl.OnPreviewMove(sender, e); }
    void Host_PreviewUp(object sender, MouseButtonEventArgs e) { BoxCtl.OnPreviewUp(sender, e); }
    void Host_PreviewWheel(object sender, MouseWheelEventArgs e) { BoxCtl.OnPreviewWheel(sender, e); }
    void EndBox() { BoxCtl.EndBox(); }
    Point ClampToContent(Point p) { return BoxCtl.ClampToContent(p); }
    Point BoxToHost(Point contentPt) { return BoxCtl.BoxToHost(contentPt); }
    void SyncBoxFromMouse() { BoxCtl.SyncBoxFromMouse(); }
    void StartAutoScroll() { BoxCtl.StartAutoScroll(); }
    void StopAutoScroll() { BoxCtl.StopAutoScroll(); }
    void ApplyBoxSelection(Rect contentBox) { BoxCtl.ApplyBoxSelection(contentBox); }
}
