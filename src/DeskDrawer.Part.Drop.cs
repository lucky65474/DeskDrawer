using System;
using System.Runtime.InteropServices;
using System.Windows;

partial class DrawerWindow
{
    DropController _dropCtl;
    DropController DropCtl
    {
        get
        {
            if (_dropCtl == null) _dropCtl = new DropController(this);
            return _dropCtl;
        }
    }

    void DropHint(string label) { DropCtl.DropHint(label); }
    void Window_DragOver(object s, DragEventArgs e) { DropCtl.Window_DragOver(s, e); }
    void Window_Drop(object s, DragEventArgs e) { DropCtl.Window_Drop(s, e); }
    void StopDragAids() { DropCtl.StopDragAids(); }
    void TabHoverTick(object s, EventArgs e) { DropCtl.TabHoverTick(); }
    void StartSpring(string key) { DropCtl.StartSpring(key); }
    void StopSpring() { DropCtl.StopSpring(); }

    static bool HasVirtualFiles(IDataObject data) { return DropController.HasVirtualFiles(data); }
    static DragDropEffects PickDropEffect(DragEventArgs e) { return DropController.PickDropEffect(e); }
    static int DropVirtualFiles(IDataObject data, string targetDir) { return DropController.DropVirtualFiles(data, targetDir); }
    static bool IsSameFolder(string path, string dir) { return DropController.IsSameFolder(path, dir); }

    static IntPtr MouseHookProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        DrawerWindow d = _drawerInst;
        if (d == null) return W.CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
        return d.DropCtl.MouseHookProc(nCode, wParam, lParam);
    }
}
