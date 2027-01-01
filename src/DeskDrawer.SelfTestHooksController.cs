using System;
using System.Windows;
using System.Windows.Threading;

sealed class SelfTestHooksController
{
    readonly ISelfTestHooksHost _h;
    internal SelfTestHooksController(ISelfTestHooksHost h) { _h = h; }

/// <summary>v84f: 切页记忆回归（DESKDRAWER_VIEWTEST=scroll，需配合 pinOpen=1）</summary>
public void ScrollSelfTest()
{
    try
    {
        if (!_h.DrawerVisible) _h.OpenDrawer(false);
        _h.App.S.SetScrollFor("__apps__", 928);
        _h.App.S.Save();
        Log.Write("scrolltest seed __apps__=928");
        _h.SetTab(1);
        _h.ShellWindow.UpdateLayout();
        _h.SetTab(0);
        _h.ShellWindow.UpdateLayout();
        Log.Write("scrolltest after-switch off=" + (int)_h.ScrollArea.VerticalOffset
                  + " stored=" + (int)_h.App.S.ScrollFor("__apps__"));
        DispatcherTimer t = new DispatcherTimer();
        t.Interval = TimeSpan.FromMilliseconds(2200);
        t.Tick += delegate(object s1, EventArgs e1)
        {
            try
            {
                t.Stop();
                Log.Write("scrolltest +2.2s off=" + (int)_h.ScrollArea.VerticalOffset
                          + " stored=" + (int)_h.App.S.ScrollFor("__apps__"));
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
        };
        t.Start();
    }
    catch (Exception __ex) { Log.Write("scrolltest fail " + __ex.GetType().Name + " " + __ex.Message); }
}

/// <summary>v84c: 切页跳动的自检（DESKDRAWER_SWITCHTEST=1，需配合 pinOpen=1）</summary>
public void SwitchSelfTest()
{
    try
    {
        if (!_h.DrawerVisible) _h.OpenDrawer(false);
        Log.Write("switchtest start tab=" + _h.Tab + " view=" + _h.ViewMode);
        for (int round = 0; round < 3; round++)
        {
            _h.SetTab(2);
            _h.ShellWindow.UpdateLayout();
            _h.SetTab(0);
            _h.ShellWindow.UpdateLayout();
            Log.Write("switchtest round" + round + " -> tab=" + _h.Tab + " view=" + _h.ViewMode
                      + " off=" + (int)_h.ScrollArea.VerticalOffset + " rows=" + _h.VisibleRowsText);
        }
        Log.Write("switchtest done");
    }
    catch (Exception __ex) { Log.Write("switchtest fail " + __ex.GetType().Name + " " + __ex.Message); }
}

    // v84b 回归自检（DESKDRAWER_VIEWTEST=leave）：非钉住时打开抽屉，量光标距离并观察 4 秒内是否自动收起
    public void LeaveSelfTest()
    {
        _h.OpenDrawer(false);
        Log.Write("leavetest open visible=" + _h.DrawerVisible + " px=" + _h.CursorDistanceToWindowPx()
            + " edge=" + _h.App.S.LeaveEdgePx + "/" + _h.App.S.LeaveEdgeMs
            + " far=" + _h.App.S.LeaveFarPx + "/" + _h.App.S.LeaveFarMs);
        DispatcherTimer once = new DispatcherTimer();
        once.Interval = TimeSpan.FromMilliseconds(4000);
        once.Tick += delegate
        {
            once.Stop();
            Log.Write("leavetest +4s visible=" + _h.DrawerVisible + " px=" + _h.CursorDistanceToWindowPx());
        };
        once.Start();
    }

    // v84b 回归自检（由 DESKDRAWER_VIEWTEST=1 触发）：切收纳页 → CloseDrawer → 断言回应用页视图
    public void ViewSelfTest()
    {
        Log.Write("viewtest start tab=" + _h.Tab + " view=" + _h.ViewMode
            + " ini=" + _h.App.S.ViewForTab(0) + "/" + _h.App.S.ViewForTab(1) + "/" + _h.App.S.ViewForTab(2));
        _h.SetTab(2);
        Log.Write("viewtest switched tab=" + _h.Tab + " view=" + _h.ViewMode);
        _h.CloseDrawer();
        int expect = _h.App.S.ViewForTab(0);
        bool ok = (_h.Tab == 0 && _h.ViewMode == expect);
        Log.Write("viewtest reset tab=" + _h.Tab + " view=" + _h.ViewMode + " expect=" + expect + " => " + (ok ? "PASS" : "FAIL"));
        _h.OpenDrawer(false);
        Log.Write("viewtest reopened tab=" + _h.Tab + " view=" + _h.ViewMode);
    }

// v212: 撤销自检钩子（v75h 端到端自检）从 Part.Help.cs 迁入
    public static void UndoSelfTest()
    {
        try
        {
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "dsh-undo-" + System.Guid.NewGuid().ToString("N").Substring(0, 6));
            System.IO.Directory.CreateDirectory(dir);
            string f = System.IO.Path.Combine(dir, "undo-selftest.txt");
            System.IO.File.WriteAllText(f, "selftest");
            bool recycled = W.Recycle(f);
            Log.Write("selftest recycle=" + recycled + " existsAfterRecycle=" + System.IO.File.Exists(f));
            System.Threading.Thread.Sleep(900);
            int back = W.RestoreFromBin(new System.Collections.Generic.List<string> { f });
            for (int k = 0; k < 20 && !System.IO.File.Exists(f); k++) System.Threading.Thread.Sleep(120);
            Log.Write("selftest restore n=" + back + " existsAfterRestore=" + System.IO.File.Exists(f));
            try { if (System.IO.File.Exists(f)) System.IO.File.Delete(f); System.IO.Directory.Delete(dir, true); } catch (Exception __ex) { Log.Swallow(__ex); }
        }
        catch (System.Exception ex) { Log.Write("selftest fail " + ex.GetType().Name + ": " + ex.Message); }
    }

    // v75h: 端到端自检——真删真撤销，验证 PushUndo / UndoLast / RestoreFromBin 全链路
    public void UndoCycleTest()
    {
        try
        {
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "dsh-undocycle-" + System.Guid.NewGuid().ToString("N").Substring(0, 6));
            System.IO.Directory.CreateDirectory(dir);
            string f = System.IO.Path.Combine(dir, "undo-cycle.txt");
            System.IO.File.WriteAllText(f, "cycle");
            bool recyc = W.Recycle(f);
            bool gone = !System.IO.File.Exists(f);
            _h.PushUndo("删除「undo-cycle.txt」", new System.Collections.Generic.List<string> { f }, new System.Collections.Generic.List<string>(), "recycle");
            try { _h.UndoLast(); }
            catch (System.Exception ex) { Log.Write("selftest cycle (ui-thread only) " + ex.GetType().Name); }
            for (int k = 0; k < 20 && !System.IO.File.Exists(f); k++) System.Threading.Thread.Sleep(120);
            Log.Write("selftest cycle recyc=" + recyc + " gone=" + gone + " back=" + System.IO.File.Exists(f) + " undoCount=" + _h.UndoCount);
            try { if (System.IO.File.Exists(f)) System.IO.File.Delete(f); System.IO.Directory.Delete(dir, true); } catch (Exception __ex) { Log.Swallow(__ex); }
        }
        catch (System.Exception ex) { Log.Write("selftest cycle fail " + ex.GetType().Name + ": " + ex.Message); }
    }
}
