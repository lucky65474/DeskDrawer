using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

/// <summary>v174-collapsectl: 自动收起判定（IdleTick / 离窗距离分档 / 悬停弹窗豁免），L4，壳字段经 IAutoCollapseHost 读写。</summary>
sealed class AutoCollapseController
{
    // v243: 工作台离窗后固定 220ms 收起（200ms tick 轮询，实际 <= 约 420ms）
    internal const int WorkbenchLeaveMs = 120;
    readonly IAutoCollapseHost _h;

    internal AutoCollapseController(IAutoCollapseHost h) { _h = h; }

internal void IdleTick()
    {
        try
        {
            if (!_h.ShellWindow.IsVisible) { _h.IdleTimer.Stop(); return; }
            if (unchecked(Environment.TickCount - _h.ShownAt) < _h.AutoOpenGraceMs) return;   // v141: 打开后短暂宽限（防刚显示就误收）
            // v69: 低频对照系统剪贴板，外部粘贴/移动后自愈剪切态
            if (Environment.TickCount - _h.CutSyncAt > 2000)
            {
                _h.CutSyncAt = Environment.TickCount;
                _h.SyncClipState();
            }
            if (_h.RenamingKey != null || _h.RenameItem != null) return;   // 改名中不收
            _h.RefreshGlow();
            // v61: 拖拽预备态自愈——鼠标早已松开却还挂着，会让后续单击/拖拽被吞掉
            if (_h.DragArmed && System.Windows.Input.Mouse.LeftButton == MouseButtonState.Released)
            {
                _h.DragArmed = false;
                Log.Write("drag armed reset (stale)");
            }
            if (_h.Pinned) return;
            if (InteractingCore(!_h.WbOpen)) return;
            if (_h.ShellWindow.IsMouseOver) { _h.LeaveAt = 0; _h.AutoTouchAt = Environment.TickCount; _h.KbActivity = false; return; }   // v126: 悬停中持续重置空闲计时
            if (MouseOverOwnPopup()) { _h.LeaveAt = 0; _h.AutoTouchAt = Environment.TickCount; _h.KbActivity = false; return; }
            if (_h.PickWindow != null && _h.PickWindow.IsVisible && (_h.PickWindow.IsActive || _h.PickWindow.IsMouseOver)) { _h.LeaveAt = 0; return; }
            if (Environment.TickCount - _h.PickTouch < 1500) return;
            if (!LeaveReached()) return;
            if (_h.PickWindow != null && _h.PickWindow.IsVisible && !_h.NeedPick() && !_h.PickWindow.IsMouseOver) _h.PickWindow.Hide();
            // v96b：搜索框里已有文字也照样收（用户要求）——离开抽屉的行为保持一致，
            // 重开时 ResetPanelState() 会清空搜索，不会留下上一次的词。
            // v111-hotfix2: 工作台复用同一套离开判定——未固定时鼠标离开工作台直接收回拉手（不回标准抽屉）
            Log.Write((_h.WbOpen ? "workbench auto collapse (leave px=" : "auto collapse (leave px=")
                + _h.LeaveDistPx + (_h.SearchBusy() ? " search" : "") + ")");
            _h.IdleTimer.Stop();
            _h.CloseDrawer();
        }
        catch (Exception ex) { Log.Write("idle " + ex.Message); }
    }


    bool MouseOverOwnPopup()
    {
        try
        {
            if (_h.PreviewPop != null && _h.PreviewPop.IsOpen && _h.PreviewPop.Child != null && _h.PreviewPop.Child.IsMouseOver) return true;
            if (_h.PickWindow != null && _h.PickWindow.IsVisible && _h.PickWindow.IsMouseOver) return true;
            if (_h.ChildDialogOpen()) return true;
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        return false;
    }

    internal int CursorDistanceToWindowPx()
    {
        try
        {
            WindowInteropHelper hi = new WindowInteropHelper(_h.ShellWindow);
            W.POINT p;
            W.RECT r;
            if (hi.Handle != IntPtr.Zero && W.GetCursorPos(out p) && W.GetWindowRect(hi.Handle, out r))
            {
                int dx = p.x < r.Left ? r.Left - p.x : (p.x > r.Right ? p.x - r.Right : 0);
                int dy = p.y < r.Top ? r.Top - p.y : (p.y > r.Bottom ? p.y - r.Bottom : 0);
                return (int)Math.Sqrt((double)(dx * dx + dy * dy));
            }
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        return 0;
    }


    // v141: 鼠标离开抽屉即收起——按离窗距离分档（贴边宽容 1.2s / 中间 0.7s / 远离 0.26s）；
    // 从未悬停过（热键打开）至少给 1.5s 让鼠标走过去。_h.KbActivity 键盘守卫仍保留。
    internal static int LeaveDelayMs(int distPx, int edgePx, int farPx, int msEdge, int msMid, int msFar, bool hovered)
    {
        int need = distPx <= edgePx ? msEdge : (distPx >= farPx ? msFar : msMid);
        if (!hovered && need < 1500) need = 1500;
        return need;
    }

    bool LeaveReached()
    {
        Settings st = (_h.App != null) ? _h.App.S : null;
        if (st == null || !st.AutoCollapse) return false;
        // v138c: 打开抽屉时焦点按设计落在内容区（focus -> content），不能再把「焦点在窗内」当成键盘操作，
        // 否则鼠标点开后离开永远不会自动收起；只认最近确实有键盘/输入法输入（_h.KbActivity），
        // 覆盖层/菜单/改名/框选/任务等交互态仍由 _h.Interacting() 守住（Esc/失焦/关窗仍可收）。
        if (_h.KbActivity)
        {
            if (!_h.KbHoldLogged) { _h.KbHoldLogged = true; Log.Write("auto collapse hold (keyboard)"); }
            return false;
        }
        _h.KbHoldLogged = false;
        double scale = 1.0;
        try { scale = VisualTreeHelper.GetDpi(_h.ShellWindow).DpiScaleX; } catch (Exception __ex) { Log.Swallow(__ex); }
        if (scale <= 0.1) scale = 1.0;
        int edgePx = (int)(st.LeaveEdgePx * scale);
        int farPx = (int)(Math.Max(st.LeaveEdgePx + 10, st.LeaveFarPx) * scale);
        _h.LeaveDistPx = CursorDistanceToWindowPx();
        // v243: 工作台按「离开即离开」处理，不再套抽屉的贴边宽容与「未悬停最少 1.5s」；标准抽屉维持 v141 分档
        int need = _h.WbOpen ? WorkbenchLeaveMs
            : LeaveDelayMs(_h.LeaveDistPx, edgePx, farPx, st.LeaveEdgeMs, st.LeaveMidMs, st.LeaveFarMs, _h.Hovered);
        int now = Environment.TickCount;
        if (need <= 0) { _h.LeaveAt = now; return true; }
        if (_h.LeaveAt == 0) { _h.LeaveAt = now; return false; }
        int waited = unchecked(now - _h.LeaveAt);
        if (waited < 0) { _h.LeaveAt = now; return false; }
        return waited >= need;
    }

internal bool Interacting()
{
    return InteractingCore(true);
}

// v243: respectGrace=false 仅用于工作台自动收起——Grace 只是点击后的短宽限，不能拖慢鼠标离开后的收起；
// 拖拽/框选/菜单/弹层/改名/任务等真实交互状态一律保留。
bool InteractingCore(bool respectGrace)
{
    if (respectGrace && _h.GraceUntil != 0 && unchecked(_h.GraceUntil - Environment.TickCount) > 0) return true;
    if (_h.SelfDrag || _h.DragArmed) return true;
    // v111-hotfix2: 工作台 morph / 画布标题或卡片拖动期间不得自动收起
    if (_h.WbOpen && (_h.WbTweening || _h.WbHArmed || _h.WbHDragging || _h.WbTArmed || _h.WbTDragging)) return true;
    if (_h.JobRunning()) return true;
    if (_h.MenuCount > 0) return true;
    if (_h.SuppressDeactivate) return true;
    if (_h.BoxArmed || _h.Boxing) return true;
    if (_h.RenamingKey != null || _h.RenameItem != null) return true;
    if (_h.Overlay != null) return true;
    if (ChildDialogOpen()) return true;
    return false;
}

internal bool ChildDialogOpen()
    {
        try
        {
            foreach (Window w in Application.Current.Windows)
            {
                if (w == null || w == _h.ShellWindow || !w.IsVisible) continue;
                if (w == _h.PickWindow) continue;
                if (_h.App != null && _h.App.IsShellWindow(w)) continue;
                return true;
            }
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        return false;
    }
}
