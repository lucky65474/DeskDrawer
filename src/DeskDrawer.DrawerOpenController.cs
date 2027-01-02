// v198-openctl: 开抽屉主流程（首次加载/尺寸守卫/动画/显示后钩子）——从 Part.Win.cs 235 行 OpenDrawer 拆出的 L4 控制器
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

sealed class DrawerOpenController
{
    IOpenDrawerHost _h;
    internal DrawerOpenController(IOpenDrawerHost h) { _h = h; }

    internal void OpenDrawer(bool activate)
    {
        Log.Write("open drawer visible=" + _h.ShellWindow.IsVisible + " activate=" + activate);
        bool wasVisible = _h.ShellWindow.IsVisible;
        bool wasClosingFx = _h.ClosingFx;   // v110: 关闭收合动画还没播完又打开 -> 先取消，避免迟到的 Hide() 把窗口藏掉
        bool wasWb = _h.WbOpen;
        bool wasTween = _h.WbTweening;
        // v283: 已经可见的标准抽屉不再重复 Refresh + 重播滑入（拉手在抽屉打开时仍可点，连点会卡顿/闪动）
        if (wasVisible && !wasClosingFx && !wasWb && !wasTween)
        {
            Log.Write("open already visible -> focus only");
            if (activate)
            {
                _h.ShellWindow.Activate();
                _h.FocusContent();
            }
            return;
        }
        if (wasClosingFx) _h.CancelCloseFx();
        Stopwatch osw = Stopwatch.StartNew();
        if (_h.UndoLoadDone == 0) { _h.UndoLoadDone = 1; _h.LoadUndoStore(); }
        if (!_h.StartTabDone)
        {
            _h.StartTabDone = true;
            try
            {
                string st = Environment.GetEnvironmentVariable("DESKDRAWER_STARTTAB");
                int sti;
                if (!string.IsNullOrEmpty(st) && int.TryParse(st, out sti) && sti >= 0 && sti <= 2)
                {
                    _h.Tab = sti;
                    _h.ViewMode = _h.EffectiveViewMode();
                    _h.ApplyWrapView(_h.ViewMode);
                    Log.Write("starttab -> " + sti);
                }
            }
            catch (Exception __e) { Log.Swallow(__e); }
        }
        if (wasWb || wasTween) _h.CloseWorkbenchForReset();
        _h.Refresh();
        _h.ForceScrollRestore();
        _h.MoveTabPill(_h.Tab, false);   // v103: 打开时药丸无条件对齐当前 tab
        if (osw.ElapsedMilliseconds >= 80) Log.Write("open ready ms=" + osw.ElapsedMilliseconds);
        Rect wa = AppBar.WorkAreaFor(_h.ShellWindow);   // v103: 固定时 AppBar 扣掉的那条要加回来，抽屉仍贴屏幕右缘
        double designH = Ui.DrawerHeight;              // 设计高度（DIP）：默认 520x900（宽度可在设置中心切 460/600），系统缩放变化不再改变抽屉形状
        double fitH = Math.Max(420, wa.Height - 110);  // 屏幕真的装不下时才按工作区缩
        _h.ShellWindow.Height = Math.Min(designH, fitH);
        // v121 B3: 抽屉宽度恒为配置宽度（460/520/600，默认 520）。explorer 重启等异常会把它撑到工作区宽度（整屏白雾），这里强制拉回。
        double wantW = Settings.NormalizeDrawerWidth(_h.App.S.DrawerWidth);
        if (Math.Abs(_h.ShellWindow.Width - wantW) > 0.5)
        {
            Log.Write("width guard " + _h.ShellWindow.Width + " -> " + wantW);
            _h.ShellWindow.Width = wantW;
        }
        double target = wa.Right - _h.ShellWindow.Width - 1;
        _h.ShellWindow.Top = wa.Top + 55;
        try
        {
            Log.Write("workarea=" + wa.Left + "," + wa.Top + " " + wa.Width + "x" + wa.Height
                + " win=" + _h.ShellWindow.Width + "x" + _h.ShellWindow.Height);
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        _h.ShellWindow.Topmost = true;
        if (!_h.ShellWindow.IsVisible)
        {
            // v1.2.2: 非激活打开（自动定位/pinOpen）不抢键盘焦点——否则 WPF 会把默认焦点落到搜索框，
            // 既违反「打开抽屉不抢焦点」，也会让 AutoFocusBlocked 误判后续桌面新增事件。
            _h.ShellWindow.ShowActivated = activate;
            Log.Write("show activated=" + activate);
            // v105 batch 1: no screenshot fake-glass; the root uses the active theme gradient.
            if (_h.GlassMode == 0) UiTheme.ApplyBackground(_h.Root);
            _h.ShellWindow.Opacity = 1;
            _h.ShellWindow.Left = target + Fx.DrawerSlidePx;
            _h.GlassRevealBegin("open");
            Stopwatch __pw = Stopwatch.StartNew();
            Log.Write("openprof pre-show ms=" + __pw.ElapsedMilliseconds + " total=" + osw.ElapsedMilliseconds);
            _h.ShellWindow.Show();
            Log.Write("openprof show ms=" + __pw.ElapsedMilliseconds + " total=" + osw.ElapsedMilliseconds);
            _h.SetRoundCorner(true);   // v133-ghostframe: 可见后才启用 DWM 圆角
            Log.Write("openprof corners ms=" + __pw.ElapsedMilliseconds + " total=" + osw.ElapsedMilliseconds);
            _h.DrawerOpenFx();   // v110: 内容自右轻滑 + 淡入，布局完成后首屏卡片错峰入场
            Log.Write("openprof openfx ms=" + __pw.ElapsedMilliseconds + " total=" + osw.ElapsedMilliseconds);
            _h.ShownAt = Environment.TickCount;
            _h.Hovered = false;
            _h.KbActivity = false; _h.KbHoldLogged = false;
            _h.AutoTouchAt = Environment.TickCount;   // v126: 打开即开始 3s 宽限 + 8s 空闲计时
            Log.Write("drawer shown vis=" + _h.ShellWindow.IsVisible + " left=" + _h.ShellWindow.Left + " top=" + _h.ShellWindow.Top + " h=" + _h.ShellWindow.Height);
            Log.Write("open done ms=" + osw.ElapsedMilliseconds);
        }
        else
        {
            _h.ShellWindow.Left = target;
            if (wasClosingFx || wasWb || wasTween) _h.DrawerOpenFx();
        }
        if (activate)
        {
            _h.ShellWindow.Activate();
            _h.FocusContent();                     // v76: 焦点给内容区，不塞进搜索框
        }
        // dev-only capture hook: DESKDRAWER_START_TAB=1|2 opens that tab after the drawer is shown
        string __capWb = Environment.GetEnvironmentVariable("DESKDRAWER_START_WB");
        if (__capWb == "1")
            _h.ShellWindow.Dispatcher.BeginInvoke(new Action(delegate { _h.EnterWorkbench(); }), DispatcherPriority.ApplicationIdle);
        string __qaWbExit = Environment.GetEnvironmentVariable("DESKDRAWER_QA_WB_EXIT_MS");
        if (__capWb == "1" && !string.IsNullOrEmpty(__qaWbExit))
        {
            int __ms;
            if (int.TryParse(__qaWbExit, out __ms) && __ms > 0)
            {
                DispatcherTimer __wt = new DispatcherTimer();
                __wt.Interval = TimeSpan.FromMilliseconds(__ms);
                __wt.Tick += delegate
                {
                    __wt.Stop();
                    if (_h.WbOpen) { Log.Write("qa wb exit"); _h.ExitWorkbench(); }
                };
                __wt.Start();
            }
        }
        // dev-only capture hook: DESKDRAWER_START_WBSEL=1 selects first non-virtual workbench item (action bar QA);
        // =rename additionally opens the inline rename box after layout settles
        string __capWbSel = Environment.GetEnvironmentVariable("DESKDRAWER_START_WBSEL");
        if (__capWbSel == "1" || __capWbSel == "rename")
            _h.ShellWindow.Dispatcher.BeginInvoke(new Action(delegate
            {
                if (!_h.WbOpen) { Log.Write("qa wbsel skip (workbench closed)"); return; }
                FileItem first = null;
                foreach (FileItem it0 in _h.WbItemsAll)
                    if (it0 != null && it0.Virtual == null) { first = it0; break; }
                if (first == null) { Log.Write("qa wbsel none"); return; }
                _h.Sel.Clear(); _h.SelTab.Clear();
                _h.SelAdd(first.Key);
                _h.WbNavKey = first.Key; _h.WbNavAnchor = first.Key;
                _h.Multi = true;
                try { _h.ApplySelectionVisual(); } catch (Exception __ex) { Log.Swallow(__ex); }
                _h.UpdateWbSelVisual(); _h.UpdateWbBar();
                Log.Write("qa wbsel " + first.Name);
                if (__capWbSel == "rename")
                {
                    DispatcherTimer __rt = new DispatcherTimer();
                    __rt.Interval = TimeSpan.FromMilliseconds(400);
                    __rt.Tick += delegate
                    {
                        __rt.Stop();
                        try
                        {
                            if (!_h.WbOpen) return;
                            List<FileItem> si = _h.WbSelItems();
                            if (si.Count > 0) _h.BeginInlineRename(si[0]);
                            Log.Write("qa wbrename " + (si.Count > 0 ? si[0].Name : "none"));
                        }
                        catch (Exception __ex) { Log.Swallow(__ex); }
                    };
                    __rt.Start();
                }
            }), DispatcherPriority.ApplicationIdle);
        string __capTab = Environment.GetEnvironmentVariable("DESKDRAWER_START_TAB");
        if (__capTab == "1" || __capTab == "2")
            _h.ShellWindow.Dispatcher.BeginInvoke(new Action(delegate { _h.SetTab(__capTab == "1" ? 1 : 2); }), DispatcherPriority.ApplicationIdle);
        // v139-selwobble dev-only capture hook: DESKDRAWER_START_SEL=1 selects the first non-virtual card (wobble QA)
        string __capSel = Environment.GetEnvironmentVariable("DESKDRAWER_START_SEL");
        if (__capSel == "1")
            _h.ShellWindow.Dispatcher.BeginInvoke(new Action(delegate
            {
                if (_h.WbOpen) { Log.Write("qa sel skip (workbench open)"); return; }
                FileItem first = null;
                foreach (string k0 in _h.Cards.Keys)
                {
                    FileItem it0 = _h.FindItem(k0);
                    if (it0 != null && it0.Virtual == null) { first = it0; break; }
                }
                if (first == null) { Log.Write("qa sel none"); return; }
                _h.Sel.Clear(); _h.SelTab.Clear();
                _h.SelAdd(first.Key);
                _h.Multi = _h.Sel.Count > 0;
                try { _h.ApplySelectionVisual(); } catch (Exception __ex) { Log.Swallow(__ex); }
                _h.UpdateCountText(); _h.UpdateBars();
                Log.Write("qa sel " + first.Name);
            }), DispatcherPriority.ApplicationIdle);
        // dev-only capture hook: DESKDRAWER_START_PLAN=1 opens the plan card; =2 opens the rules view
        // v312 QA hook: DESKDRAWER_START_RENAME=1|folder|file opens inline rename on the first matching real card
        string __capRen = Environment.GetEnvironmentVariable("DESKDRAWER_START_RENAME");
        if (!string.IsNullOrEmpty(__capRen))
            _h.ShellWindow.Dispatcher.BeginInvoke(new Action(delegate
            {
                if (_h.WbOpen) { Log.Write("qa rename skip (workbench open)"); return; }
                FileItem target0 = null;
                foreach (string k0 in _h.Cards.Keys)
                {
                    FileItem it0 = _h.FindItem(k0);
                    if (it0 == null || it0.Virtual != null) continue;
                    if (__capRen == "folder" && !it0.IsDir) continue;
                    if (__capRen == "file" && it0.IsDir) continue;
                    target0 = it0; break;
                }
                if (target0 == null) { Log.Write("qa rename none"); return; }
                DispatcherTimer __nt = new DispatcherTimer();
                __nt.Interval = TimeSpan.FromMilliseconds(350);
                __nt.Tick += delegate
                {
                    __nt.Stop();
                    try { _h.BeginInlineRename(target0); Log.Write("qa rename " + target0.Name); }
                    catch (Exception __ex) { Log.Swallow(__ex); }
                };
                __nt.Start();
            }), DispatcherPriority.ApplicationIdle);
        string __capPlan = Environment.GetEnvironmentVariable("DESKDRAWER_START_PLAN");
        if (__capPlan == "1" || __capPlan == "2" || __capPlan == "3" || __capPlan == "4")
            _h.ShellWindow.Dispatcher.BeginInvoke(new Action(delegate { _h.SetTab(1); _h.OpenPlanCard(); if (__capPlan == "2") { _h.PlanRulesView = true; _h.RebuildPlanCard(); } }), DispatcherPriority.ApplicationIdle);
        // dev-only capture hook: DESKDRAWER_START_THEME_CENTER=1 opens the theme center overlay
        string __capTc = Environment.GetEnvironmentVariable("DESKDRAWER_START_THEME_CENTER");
        if (__capTc == "1")
            _h.ShellWindow.Dispatcher.BeginInvoke(new Action(delegate { _h.OpenThemeCenter(); }), DispatcherPriority.ApplicationIdle);
        // dev-only capture hook: DESKDRAWER_START_SETTINGS=1 opens the settings center overlay
        string __capSc = Environment.GetEnvironmentVariable("DESKDRAWER_START_SETTINGS");
        if (__capSc == "1")
            _h.ShellWindow.Dispatcher.BeginInvoke(new Action(delegate { _h.OpenSettingsCenter(); }), DispatcherPriority.ApplicationIdle);
        // v116-hover-clean: 快速面板入口已撤掉（含 DESKDRAWER_START_QUICK 钩子）；保留时间线/智能集合捕获钩子
        string __capAc = Environment.GetEnvironmentVariable("DESKDRAWER_START_ACTIVITY");
        if (__capAc == "1")
            _h.ShellWindow.Dispatcher.BeginInvoke(new Action(delegate { _h.OpenActivityCenter(); }), DispatcherPriority.ApplicationIdle);
        string __capSs = Environment.GetEnvironmentVariable("DESKDRAWER_START_SMARTSETS");
        if (__capSs == "1")
            _h.ShellWindow.Dispatcher.BeginInvoke(new Action(delegate { _h.OpenSmartSetCenter(); }), DispatcherPriority.ApplicationIdle);
        // v131-shell2 dev-only capture hooks: DESKDRAWER_START_MORE=1 opens the top-right more menu;
        // DESKDRAWER_START_CANVAS=<id|first> selects that canvas chip filter (canvas bar / footer scope verification)
        string __capMore = Environment.GetEnvironmentVariable("DESKDRAWER_START_MORE");
        if (__capMore == "1")
            _h.ShellWindow.Dispatcher.BeginInvoke(new Action(delegate { if (_h.TopMore != null) _h.OpenTopMoreMenu(_h.TopMore); }), DispatcherPriority.ApplicationIdle);
        string __capCanvas = Environment.GetEnvironmentVariable("DESKDRAWER_START_CANVAS");
        if (!string.IsNullOrEmpty(__capCanvas))
            _h.ShellWindow.Dispatcher.BeginInvoke(new Action(delegate
            {
                string scope = _h.ScopeNow();
                List<CanvasDef> defs = CanvasStore.GetFor(scope);
                if (defs.Count == 0) return;
                string cid = __capCanvas == "first" ? defs[0].Id : __capCanvas;
                _h.SetCanvasFilter(scope, cid);
            }), DispatcherPriority.ApplicationIdle);
        // v132 dev-only capture hook: DESKDRAWER_RIPPLE_DEMO=1 plays the shared click ripple every 700ms at a fixed point
        string __capRipple = Environment.GetEnvironmentVariable("DESKDRAWER_RIPPLE_DEMO");
        if (__capRipple == "1")
        {
            DispatcherTimer rt = new DispatcherTimer();
            rt.Interval = TimeSpan.FromMilliseconds(700);
            rt.Tick += delegate { ClickRipple.DemoAt(260, 430); };
            rt.Start();
            _h.ShellWindow.Dispatcher.BeginInvoke(new Action(delegate { ClickRipple.DemoAt(260, 430); rt.Start(); }), DispatcherPriority.ApplicationIdle);
        }
        // v246 QA hook: DESKDRAWER_QA_DROP_HINT=<label> shows the bottom drop dock (visual QA only)
        string __qaHint = Environment.GetEnvironmentVariable("DESKDRAWER_QA_DROP_HINT");
        if (!string.IsNullOrEmpty(__qaHint))
            _h.ShellWindow.Dispatcher.BeginInvoke(new Action(delegate { _h.QaDropHint(__qaHint); }), DispatcherPriority.ApplicationIdle);
        // v1.1: first-run onboarding (skippable, 4 steps) before any auto plan prompt
        if (_h.App != null && _h.App.S != null)
            _h.ShellWindow.Dispatcher.BeginInvoke(new Action(delegate { _h.TryAutoOnboarding(); }), DispatcherPriority.ApplicationIdle);
        // 1.2.0: 旧用户首次打开新版抽屉时提供一次性收纳盒迁移清单（设置中心随时可再次发起）
        if (_h.App != null && _h.App.S != null)
            _h.ShellWindow.Dispatcher.BeginInvoke(new Action(delegate { _h.TryOfferShelfMigration(); }), DispatcherPriority.ApplicationIdle);
        // v105d: optional auto-open plan card on drawer open (user still confirms before anything moves)
        if (_h.App != null && _h.App.S != null && _h.App.S.AutoPlanPrompt)
            _h.ShellWindow.Dispatcher.BeginInvoke(new Action(delegate { _h.TryAutoPlanPrompt(); }), DispatcherPriority.ApplicationIdle);
        _h.SuppressDeactivate = true;
        DispatcherTimer guard = new DispatcherTimer();
        guard.Interval = TimeSpan.FromMilliseconds(350);
        guard.Tick += delegate
        {
            guard.Stop();
            _h.SuppressDeactivate = false;
        };
        guard.Start();
        bool animateOpen = !wasVisible || wasClosingFx;
        if (Fx.ReducedMotion || !animateOpen)
        {
            // v110/v283: reduced-motion 或从可见窗口（关闭动画/工作台复位）回来，直接落到终态，不重播滑入
            _h.ShellWindow.BeginAnimation(Window.LeftProperty, null);
            _h.OpenSlideActive = false;
            _h.OpenSlideGen++;
            _h.ShellWindow.Left = target;
        }
        else
        {
            // v111-hotfix: 滑入动画完成后必须把 _h.ShellWindow.Left 落回本地值并解除动画保持，
            // 否则 HoldEnd 动画会长期压住后续 EnterWorkbench/WbMorphTo 的 _h.ShellWindow.Left 写入（工作台错位/看起来和标准抽屉一样宽）
            _h.StartOpenSlide(target + Fx.DrawerSlidePx, target);
        }
        if (_h.IdleTimer != null) _h.IdleTimer.Start();
        _h.StartGlassAndCapture();
        _h.UpdateAppBarReserve();   // v111: 固定不再预留工作区（AppBar 已改为空操作垫片，仅保留调用点）
        // v133-ghostframe QA hook: DESKDRAWER_QA_CLOSE_MS=<ms> auto-closes the drawer after opening (verify closed state leaves no frame)
        int __qaCloseMs;
        string __qaClose = Environment.GetEnvironmentVariable("DESKDRAWER_QA_CLOSE_MS");
        if (!string.IsNullOrEmpty(__qaClose) && int.TryParse(__qaClose, out __qaCloseMs) && __qaCloseMs > 0)
        {
            DispatcherTimer __qt = new DispatcherTimer();
            __qt.Interval = TimeSpan.FromMilliseconds(__qaCloseMs);
            __qt.Tick += delegate { __qt.Stop(); Log.Write("qa auto close ms=" + __qaCloseMs); _h.CloseDrawer(); };
            __qt.Start();
        }
    }
}
