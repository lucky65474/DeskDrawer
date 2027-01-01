using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

/// <summary>
/// v132-wb-foundation: 工作台壳重排（顶栏 54 / 置物架条 38 / 三列 452·420·449 / 画布头 31 / 动作栏 44 /
/// 四区光晕 / 响应式 / 外部拖入仅收纳盒 / 工作台快捷键隔离）。旧拖拽/根事件块原样保留自 v131。
/// </summary>
partial class DrawerWindow
{
    // ================= 工作台：入口 / 目标矩形 =================

    public bool IsWorkbenchOpen() { return _wbOpen; }

    WorkbenchWindowController _wbWinCtl;
    WorkbenchWindowController WbWinCtl { get { if (_wbWinCtl == null) _wbWinCtl = new WorkbenchWindowController(this); return _wbWinCtl; } }
    void ToggleWorkbench() { WbWinCtl.ToggleWorkbench(); }
    void EnterWorkbench() { WbWinCtl.EnterWorkbench(); }
    void ExitWorkbench() { WbWinCtl.ExitWorkbench(); }
    void CloseWorkbenchForReset() { WbWinCtl.CloseWorkbenchForReset(); }
    void ReleaseWorkbenchContent() { WbWinCtl.ReleaseWorkbenchContent(); }
    internal static Rect WbTargetRect(Rect wa, double anchorRight, double stdTop) { return WorkbenchWindowController.WbTargetRect(wa, anchorRight, stdTop); }

    WorkbenchChromeController _wbChromeCtl;
    WorkbenchChromeController WbChromeCtl { get { if (_wbChromeCtl == null) _wbChromeCtl = new WorkbenchChromeController(this); return _wbChromeCtl; } }

    Border WbSmallButton(string text, Action act, string tip) { return WbChromeCtl.WbSmallButton(text, act, tip); }

    void OpenWbMenu(ContextMenu m) { WbChromeCtl.OpenWbMenu(m); }

    void OpenWbMenuAt(ContextMenu m, FrameworkElement anchor) { WbChromeCtl.OpenWbMenuAt(m, anchor); }

    void EnsureWorkbench() { WbChromeCtl.EnsureWorkbench(); }

    WorkbenchLayoutController _wbLayoutCtl;
    WorkbenchLayoutController WbLayoutCtl { get { if (_wbLayoutCtl == null) _wbLayoutCtl = new WorkbenchLayoutController(this); return _wbLayoutCtl; } }
    void BuildWbBody() { WbLayoutCtl.BuildWbBody(); }
    void BuildWbNarrow() { WbLayoutCtl.BuildWbNarrow(); }
    void BuildWbFoot() { WbLayoutCtl.BuildWbFoot(); }
    void ApplyWbLayout() { WbLayoutCtl.ApplyWbLayout(); }

    WorkbenchContentController _wbContentCtl;
    WorkbenchContentController WbContentCtl { get { if (_wbContentCtl == null) _wbContentCtl = new WorkbenchContentController(this); return _wbContentCtl; } }
    void RebuildWorkbench() { WbContentCtl.RebuildWorkbench(); }
    bool WbSearchHit(FileItem it, string q) { return WbContentCtl.WbSearchHit(it, q); }
    bool WbPassFilter(FileItem it) { return WbContentCtl.WbPassFilter(it); }
    double WbTileWidth(string scope) { return WbContentCtl.WbTileWidth(scope); }
    void RegisterWbItem(FileItem it) { WbContentCtl.RegisterWbItem(it); }
    void LoadWbCollapsed() { WbContentCtl.LoadWbCollapsed(); }
    void SaveWbCollapsed() { WbContentCtl.SaveWbCollapsed(); }
    void WbScheduleSearch() { WbContentCtl.WbScheduleSearch(); }
    internal static string WbPackCollapsed(IEnumerable<string> keys) { return WorkbenchContentController.PackCollapsed(keys); }
    internal static List<string> WbUnpackCollapsed(string raw) { return WorkbenchContentController.UnpackCollapsed(raw); }

    internal static string WbShortWhen(FileItem it) { return WorkbenchContentController.WbShortWhen(it); }

    internal static string WbMetaText(FileItem it) { return WorkbenchContentController.WbMetaText(it); }

    WorkbenchTileController _wbTileCtl;
    WorkbenchTileController WbTileCtl { get { if (_wbTileCtl == null) _wbTileCtl = new WorkbenchTileController(this); return _wbTileCtl; } }
    Border MakeWbTile(FileItem it, double width, string scope) { return WbTileCtl.MakeWbTile(it, width, scope); }
    void ClearWbFx() { WbTileCtl.ClearWbFx(); }
    void UpdateWbSelVisual() { WbTileCtl.UpdateWbSelVisual(); }
    List<FileItem> WbSelItems() { return WbTileCtl.WbSelItems(); }
    void UpdateWbBar() { WbTileCtl.UpdateWbBar(); }

WorkbenchShelfController _wbShelfCtl;
WorkbenchShelfController WbShelfCtl { get { if (_wbShelfCtl == null) _wbShelfCtl = new WorkbenchShelfController(this); return _wbShelfCtl; } }

Border MakeWbShelfChip(string label, string dir) { return WbShelfCtl.MakeWbShelfChip(label, dir); }

void PromptNewShelfBox() { WbShelfCtl.PromptNewShelfBox(); }

void RebuildWbShelf(string q) { WbShelfCtl.RebuildWbShelf(q); }

void OpenWbLayoutMenu(Border anchor) { WbShelfCtl.OpenWbLayoutMenu(anchor); }

void WbSetSort(int which, string kind, bool asc) { WbShelfCtl.WbSetSort(which, kind, asc); }

void OpenWbSortMenu(Border anchor) { WbShelfCtl.OpenWbSortMenu(anchor); }

    WorkbenchNavController _wbNavCtl;
    WorkbenchNavController WbNavCtl { get { if (_wbNavCtl == null) _wbNavCtl = new WorkbenchNavController(this); return _wbNavCtl; } }

    void UpdateWbFilterVisual() { WbNavCtl.UpdateWbFilterVisual(); }

    bool WbPreviewText(TextCompositionEventArgs e) { return WbNavCtl.WbPreviewText(e); }

    internal static string WbEscAction(bool searchHasText, bool hasSelection) { return WorkbenchNavController.WbEscAction(searchHasText, hasSelection); }

    bool WbHandleKey(KeyEventArgs e) { return WbNavCtl.WbHandleKey(e); }

    // ================= 工作台：拖放（v136-wb-drop：统一路由器） =================

    WbDropTarget WbTargetOf(object src) { return WbDropCtl.WbTargetOf(src); }

    WorkbenchDropController _wbDropCtl;
    WorkbenchDropController WbDropCtl { get { if (_wbDropCtl == null) _wbDropCtl = new WorkbenchDropController(this); return _wbDropCtl; } }
    void WbDenyToast(string hint) { WbDropCtl.WbDenyToast(hint); }
    void WbHintToast(string dir, bool copy) { WbDropCtl.WbHintToast(dir, copy); }
    int WbDropIndexAt(string scope, Point p) { return WbDropCtl.WbDropIndexAt(scope, p); }
    void WbDragOver(DragEventArgs e) { WbDropCtl.WbDragOver(e); }
    void WbDropHandle(DragEventArgs e) { WbDropCtl.WbDropHandle(e); }

    // ---- v197-wbptrctl: 工作台指针交互薄壳转发 ----
    WorkbenchPointerController _wbPtrCtl;
    WorkbenchPointerController WbPtrCtl { get { if (_wbPtrCtl == null) _wbPtrCtl = new WorkbenchPointerController(this); return _wbPtrCtl; } }
    void AttachWbHeaderDrag(FrameworkElement hd, string scope, string cid) { WbPtrCtl.AttachWbHeaderDrag(hd, scope, cid); }
    void WbRootMouseMove(object sender, MouseEventArgs e) { WbPtrCtl.WbRootMouseMove(sender, e); }
    void WbRootMouseDown(object sender, MouseButtonEventArgs e) { WbPtrCtl.WbRootMouseDown(sender, e); }
    void WbRootMouseUp(object sender, MouseButtonEventArgs e) { WbPtrCtl.WbRootMouseUp(sender, e); }
    void WbRootPreviewDown(object sender, MouseButtonEventArgs e) { WbPtrCtl.WbRootPreviewDown(sender, e); }
    void WbRootPreviewWheel(object sender, MouseWheelEventArgs e) { WbPtrCtl.WbRootPreviewWheel(sender, e); }
}
