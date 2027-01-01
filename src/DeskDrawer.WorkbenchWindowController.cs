// v186-wbwinctl: 工作台生命周期（进入 / 退出 / 复位 / 内容释放）——从 WbShell.cs 拆出的 L4 控制器
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

sealed class WorkbenchWindowController
{
    IWorkbenchWindowHost _h;
    readonly List<UIElement> _hiddenStd = new List<UIElement>();
    internal WorkbenchWindowController(IWorkbenchWindowHost h) { _h = h; }

    void EndScrollTransitionLater(int token, string why)
    {
        try
        {
            _h.WbRoot.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate
            {
                ScrollFx.EndTransition(token, why);
            }));
        }
        catch (Exception __ex)
        {
            Log.Swallow(__ex);
            ScrollFx.EndTransition(token, why);
        }
    }

    void HideStandardChrome()
    {
        if (_h.Grid == null) return;
        foreach (UIElement u in _h.Grid.Children)
        {
            if (u == null || ReferenceEquals(u, _h.WbRoot)) continue;
            if (Panel.GetZIndex(u) >= 320) continue;   // 覆盖层（设置/主题/整理计划等）保持可见
            if (u.Visibility != Visibility.Visible) continue;
            u.Visibility = Visibility.Collapsed;
            if (!_hiddenStd.Contains(u)) _hiddenStd.Add(u);   // v283: 半途反向时保留仍折叠的标准壳清单，避免恢复时页面空白
        }
        Log.Write("workbench hide std n=" + _hiddenStd.Count);
    }

    void RestoreStandardChrome()
    {
        int n = _hiddenStd.Count;
        for (int i = 0; i < _hiddenStd.Count; i++)
        {
            UIElement u = _hiddenStd[i];
            if (u != null) u.Visibility = Visibility.Visible;
        }
        _hiddenStd.Clear();
        if (n > 0) Log.Write("workbench restore std n=" + n);
    }

    internal void ToggleWorkbench()
    {
        if (_h.WbOpen) ExitWorkbench(); else EnterWorkbench();
    }

    internal static Rect WbTargetRect(Rect wa, double anchorRight, double stdTop)
    {
        const double minW = 1365.0;
        const double minH = 991.0;
        const double margin = 48.0;
        double maxW = Math.Max(320.0, wa.Width - margin * 2.0);
        double maxH = Math.Max(280.0, wa.Height - margin * 2.0);
        // v132: 工作台壳按设计稿 1365x991（三列 452/420/449 + 间隙/边距正好 1365），工作区不够时按可用区域夹住。
        double w = Math.Min(maxW, minW);
        double h = Math.Min(maxH, minH);
        double left = wa.Right - w;
        if (left < wa.Left) left = wa.Left;
        if (left + w > wa.Right) left = Math.Max(wa.Left, wa.Right - w);
        double top = Math.Max(wa.Top + margin, Math.Min(stdTop, wa.Bottom - margin - h));
        if (top + h > wa.Bottom - margin) top = Math.Max(wa.Top, wa.Bottom - margin - h);
        if (top < wa.Top) top = wa.Top;
        return new Rect(left, top, w, h);
    }

    internal void EnterWorkbench()
    {
        if (_h.WbOpen) return;   // v283: 已在工作台/进入 morph 中，重复触发不重入
        if (_h.Grid == null) return;
        _h.HoverDockCancel(true);
        _h.EnsureWorkbench();
        if (_h.WbRoot == null) return;
        int sfxToken = ScrollFx.BeginTransition("wb-in");   // v285: 过渡期间不显示覆盖滚动条
        if (_h.WbTweening) _h.StopWbMorph();   // v283: 退出 morph 途中折返——停掉旧补间，保留标准尺寸记录
        _h.SettleOpenSlide();
        _h.GlassRevealBegin("wb-in");
        _h.SuspendGlassForMorph();
        if (_h.WbStdW <= 0 || _h.WbStdH <= 0)   // v283: 只记录第一次进入前的标准窗口矩形，反向途中不被中间尺寸覆盖
        {
            _h.WbStdW = _h.ShellWindow.Width;
            _h.WbStdH = _h.ShellWindow.Height;
            _h.WbStdLeft = _h.ShellWindow.Left;
            _h.WbStdTop = _h.ShellWindow.Top;
        }
        _h.WbOpen = true;
        try { if (_h.HostGrid != null && _h.HostGrid.IsMouseCaptured) _h.HostGrid.ReleaseMouseCapture(); } catch (Exception __ex) { Log.Swallow(__ex); }
        Rect wa = SystemParameters.WorkArea;
        Rect wbTarget = WbTargetRect(wa, _h.ShellWindow.Left + _h.ShellWindow.Width, _h.WbStdTop);
        double targetW = wbTarget.Width;
        double targetH = wbTarget.Height;
        double toLeft = wbTarget.Left;
        double toTop = wbTarget.Top;
        Log.Write("workbench target " + (int)Math.Round(targetW) + "x" + (int)Math.Round(targetH)
            + " left=" + (int)Math.Round(toLeft) + " top=" + (int)Math.Round(toTop)
            + " right=" + (int)Math.Round(wbTarget.Right)
            + " wa=" + (int)Math.Round(wa.Width) + "x" + (int)Math.Round(wa.Height)
            + " waRight=" + (int)Math.Round(wa.Right) + " edge=right");
        _h.WbRoot.Visibility = Visibility.Visible;
        HideStandardChrome();
        _h.WbShelfDir = _h.App.S.ShelfPath;
        _h.LoadWbCollapsed();
        _h.WbApplyingLayout = true;
        try { if (_h.WbSearchBox != null) _h.WbSearchBox.Text = ""; }
        finally { _h.WbApplyingLayout = false; }
        _h.WbW = targetW;
        _h.WbLayoutSig = "";
        _h.WbMetrics = null;
        _h.WbNavKey = null;
        _h.ApplyWbLayout();
        if (!Fx.ReducedMotion)
        {
            // v239：标准→工作台内容淡入 220ms + 自右 16 DIP 轻滑 260ms（窗口 morph 300ms ease-in-out）
            Fx.Fade(_h.WbRoot, 0, 1, Fx.Med, 0, null);
            Fx.Slide(_h.WbRoot, Fx.WbContentSlideX, 0, 0, 0, Fx.Slow, 0, false, null);
        }
        _h.WbMorphTo(targetW, targetH, toLeft, toTop, delegate
        {
            Log.Write("workbench on w=" + (int)Math.Round(_h.ShellWindow.Width) + " h=" + (int)Math.Round(_h.ShellWindow.Height)
                + " left=" + (int)Math.Round(_h.ShellWindow.Left) + " top=" + (int)Math.Round(_h.ShellWindow.Top));
            _h.WbW = targetW;
            _h.WbLayoutSig = "";
            _h.ApplyWbLayout();
            _h.GlassRevealStable();
            _h.ResumeGlassAfterMorph();
            EndScrollTransitionLater(sfxToken, "wb-in");
        });
        Log.Write("workbench morph on " + (int)Math.Round(_h.ShellWindow.Width) + "->" + (int)Math.Round(targetW));
    }

    internal void ExitWorkbench()
    {
        if (!_h.WbOpen) return;
        int sfxToken = ScrollFx.BeginTransition("wb-out");   // v285: 退出过渡期间不闪滚动条
        _h.WbOpen = false;
        _h.Grace(0);   // v243: 清掉工作台内点击留下的 Grace，回到标准抽屉后不被旧宽限拖住收起
        _h.HoverDockCancel(true);
        _h.GlassRevealBegin("wb-out");
        _h.SuspendGlassForMorph();
        double toW = _h.WbStdW > 0 ? _h.WbStdW : Ui.DrawerWidth;
        double toH = _h.WbStdH > 0 ? _h.WbStdH : 850.0;
        double toLeft = _h.WbStdLeft;
        double toTop = _h.WbStdTop;
        if (_h.WbRoot != null) Fx.Fade(_h.WbRoot, 1, 0, Fx.DurFast, 0, null);
        Log.Write("workbench morph off -> " + (int)Math.Round(toW) + "x" + (int)Math.Round(toH));
        _h.WbMorphTo(toW, toH, toLeft, toTop, delegate
        {
            if (_h.WbOpen) return;   // v283: 退出途中又折返工作台，旧收尾不能覆盖新状态
            if (_h.WbRoot != null)
            {
                Fx.ResetOpacity(_h.WbRoot, 1.0);
                Fx.ResetSlide(_h.WbRoot);
                _h.WbRoot.Visibility = Visibility.Collapsed;
            }
            Log.Write("workbench off");
            RestoreStandardChrome();
            _h.LastSig = null;
            _h.Refresh();
            ReleaseWorkbenchContent();
            _h.WbStdW = 0;
            _h.WbStdH = 0;
            _h.WbW = 0;
            _h.WbLayoutSig = "";
            _h.WbMetrics = null;
            _h.WbNavKey = null;
            _h.GlassRevealStable();
            _h.ResumeGlassAfterMorph();
            EndScrollTransitionLater(sfxToken, "wb-out");
        });
    }

    internal void CloseWorkbenchForReset()
    {
        ScrollFx.CancelTransition("wb-reset");   // v285: 重置/关闭打断过渡时立即恢复滚动条
        bool wasTween = _h.WbTweening;
        if (!_h.WbOpen && !wasTween) return;
        _h.GlassRevealAbort();
        _h.WbOpen = false;
        _h.HoverDockCancel(true);
        _h.StopWbMorph();
        if (_h.WbRoot != null)
        {
            try { if (_h.WbRoot.IsMouseCaptured) _h.WbRoot.ReleaseMouseCapture(); } catch (Exception) { }
            _h.WbRoot.Visibility = Visibility.Collapsed;
        }
        RestoreStandardChrome();
        _h.WbHArmed = false; _h.WbHDragging = false;
        _h.WbTArmed = false; _h.WbTDragging = false;
        _h.WbDropIndex = -1; _h.WbHoverId = null; _h.WbHoverScope = null;
        _h.WbHoverShelf = null;
        _h.WbStdW = 0;
        _h.WbStdH = 0;
        _h.WbW = 0;
        _h.WbLayoutSig = "";
        _h.WbMetrics = null;
        _h.WbNavKey = null;
        _h.WbNavAnchor = null;
        Log.Write("workbench reset");
        if (wasTween) Log.Write("workbench reset resume tween");
        ReleaseWorkbenchContent();
        if (wasTween)
        {
            _h.GlassRevealStable();
            _h.ResumeGlassAfterMorph();
        }
    }

    internal void ReleaseWorkbenchContent()
    {
        try
        {
            if (_h.WbAppsList != null) _h.WbAppsList.Children.Clear();
            if (_h.WbFilesList != null) _h.WbFilesList.Children.Clear();
            if (_h.WbShelfGrid != null) _h.WbShelfGrid.Children.Clear();
            if (_h.WbShelfSide != null) _h.WbShelfSide.Children.Clear();
            _h.WbTiles.Clear();
            _h.WbNameBlocks.Clear();
            _h.ClearWbFx();
            _h.WbItemsAll.Clear();
            _h.WbDropEls.Clear(); _h.WbDropScopes.Clear(); _h.WbDropIds.Clear();
            _h.WbOrderEls.Clear(); _h.WbOrderIds.Clear();
            _h.WbDropIndex = -1; _h.WbHoverId = null; _h.WbHoverScope = null;
            _h.WbHoverShelf = null;
            _h.WbHDragId = null; _h.WbHDragScope = null;
            _h.WbHArmed = false; _h.WbHDragging = false; _h.WbTArmed = false; _h.WbTDragging = false;
            _h.WbNavAnchor = null;
        }
        catch (Exception ex) { Log.Write("workbench release fail " + ex.Message); }
        MemTrim.Soon(450);
    }
}
