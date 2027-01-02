// v187-lifectl: 覆盖层注册 / 全局鼠标钩子 / 焦点 / 面板复位 / 关闭抽屉——从 Part.Win.cs 拆出的 L4 控制器
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

sealed class WindowLifecycleController
{
    IWindowLifecycleHost _h;
    internal WindowLifecycleController(IWindowLifecycleHost h) { _h = h; }

internal void AddOverlay(UIElement e) { _h.ClearLocateHint(); _h.OverlayCloseGen++; _h.HoverDockCancel(true); _h.Overlay = e; Panel.SetZIndex(e, 320); _h.Grid.Children.Add(e); }
internal void RemoveOverlay(UIElement e) { _h.Grid.Children.Remove(e); if (_h.Overlay == e) _h.Overlay = null; }

// 拖拽中的全局滚轮：OLE 的 DragOver 不转滚轮消息，用低级鼠标钩子接一次（仅拖拽期间生效）
internal void InstallMouseHook()
    {
        try
        {
            if (_h.MouseHook != IntPtr.Zero) return;
            _h.MouseProc = new W.LowProc(_h.MouseHookHandler);   // v60b: 必须持有委托，否则 GC 回收后钩子回调成野指针（0xc0000005 / 0xc000041d）
            _h.MouseHook = W.SetWindowsHookEx(14, _h.MouseProc, W.GetModuleHandle(null), 0);
            Log.Write("wheel hook " + (_h.MouseHook != IntPtr.Zero ? "ok" : "fail"));
        }
        catch (Exception ex) { Log.Write("wheel hook fail " + ex.Message); }
    }
    internal void FocusContent()
    {
        try
        {
            if (_h.Scroll != null)
            {
                _h.Scroll.Focus();
                Keyboard.Focus(_h.Scroll);
            }
        }
        catch (Exception ex) { Log.Write("focus content fail " + ex.Message); }
        Log.Write("focus -> content");
        _h.SyncClipState();
    }
/// <summary>关抽屉 / 拖出成功后复位到默认状态（v20）</summary>
    internal void ResetPanelState()
    {
        _h.ClearLocateHint();   // v1.2.2: 关抽屉/自动收起/复位清除定位
        _h.HoverDockCancel(true);   // v114-hover-dock: 关抽屉/复原时清悬停位移
        _h.CloseActivityCenter();
        _h.CloseSmartSetCenter();
        _h.CloseThemeCenter();
        _h.CloseSettingsCenter();
        _h.CloseOnboarding();
        _h.ClosePlanForReset();
        _h.CloseWorkbenchForReset();
        _h.OpenCardsFxPending = false;
        _h.SaveScrollNow();
        _h.HintBoxShown = false;
        _h.CancelInlineRename(false);
        if (_h.RenameItem != null) _h.HideRename();
        _h.PendingSelectPath = null;
        _h.PendingRenamePath = null;
        _h.RefreshPending = false;
        _h.HidePreview();
        _h.GraceUntil = 0;
        if (_h.Sel.Count > 0)
        {
            _h.Sel.Clear();
            _h.SelTab.Clear();
            _h.ApplySelectionVisual();
        }
        // 复位：多选关 / 回应用页与根目录 / 清空搜索
        try
        {
            _h.Multi = false;
            _h.ShelfDir = _h.App.S.ShelfPath;
            _h.Tab = 0;
            _h.SetZoneGlowPage(0);
            // v84b: 关抽屉回应用页时必须把视图同步换回「应用页自己的」，
            // 否则会沿用上一个 tab（例如收纳页双行）的视图，重开就串台
            _h.ViewMode = _h.EffectiveViewMode();
            _h.SetWrapView(_h.ViewMode);
            _h.LeaveAt = 0;
            Log.Write("panel reset tab=0 view=" + _h.ViewMode);
            if (_h.Search != null) _h.Search.Text = "";
            _h.SearchScope = "all";
            _h.UpdateSearchScopeVisual();
        _h.ExitDragVisual();
            _h.StyleTab(_h.TabApps, true);
            _h.StyleTab(_h.TabFiles, false);
            _h.StyleTab(_h.TabShelf, false);
            _h.MoveTabPill(0, false);   // v103: 关抽屉回应用页时药丸立刻归位，不再停在旧标签上
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }
    public void CloseDrawer()
    {
        if (!_h.ShellWindow.IsVisible) return;
        _h.GlassRevealAbort();
        _h.StopLiveGlass();
        AppBar.Release();   // v103: 抽屉收起就归还右侧预留的工作区
        if (_h.IdleTimer != null) _h.IdleTimer.Stop();
        if (_h.DragWatch != null) _h.DragWatch.Stop();
        _h.DragCollapsed = false;
        ResetPanelState();
        if (_h.PickWindow != null) _h.PickWindow.Hide();
        _h.SettleOpenSlide();   // v111: 解除开抽屉滑入动画的 Left 保持
        _h.ShellWindow.BeginAnimation(Window.LeftProperty, null);
        _h.ShellWindow.BeginAnimation(Window.OpacityProperty, null);
        _h.ShellWindow.Opacity = 1;
        // v110: 内容快速淡出 + 向右收合（<=130ms）后才 Hide；重开经 CancelCloseFx 取消
        _h.StartDrawerCloseFx();
    }
}
