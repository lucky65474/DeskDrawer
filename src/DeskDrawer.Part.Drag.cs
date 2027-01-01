using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

// v166: Part.Drag.cs 从 687 行薄壳化——拖拽编排/挂件/边缘滚动/自动让位都在 L4 DragController；
// 本文件只保留壳入口与静态可测函数转发（外部调用点保持原名不变）。
partial class DrawerWindow
{
    DragController _dragCtl;
    DragController DragCtl
    {
        get
        {
            if (_dragCtl == null) _dragCtl = new DragController(this);
            return _dragCtl;
        }
    }

    void DragSelection() { DragCtl.DragSelection(); }
    void BeginDrag(Border b, FileItem it) { DragCtl.BeginDrag(b, it); }
    void DragOutGroup(FrameworkElement src, List<FileItem> group) { DragCtl.DragOutGroup(src, group); }
    internal bool IsDragBusy() { return DragCtl.IsDragBusy(); }
    void ExitDragVisual() { DragCtl.ExitDragVisual(); }
    internal void HandleDragAutoScroll(DragEventArgs e) { DragCtl.HandleDragAutoScroll(e); }
    internal static bool CanDragOut(FileItem it) { return DragController.CanDragOut(it); }
    internal static bool WantMove(DragEventArgs e) { return DragController.WantMove(e); }
}
