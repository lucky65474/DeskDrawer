// v113-perf: 重界面（工作台 / 真玻璃）退出后的内存回收。
// 只做一次后台 GC + 裁剪工作集，不改任何 UI / 交互 / 视觉 / 功能行为。
using System;
using System.Diagnostics;
using System.Threading;

static class MemTrim
{
    static Timer _timer;
    static int _runs;
    static readonly object _lock = new object();

    public static void Soon(int delayMs)
    {
        try
        {
            if (delayMs < 50) delayMs = 50;
            lock (_lock)
            {
                if (_timer == null) _timer = new Timer(delegate { Run(); }, null, delayMs, Timeout.Infinite);
                else _timer.Change(delayMs, Timeout.Infinite);
            }
        }
        catch (Exception ex) { Log.Write("mem trim schedule fail " + ex.Message); }
    }

    public static void Run()
    {
        try
        {
            long before = GC.GetTotalMemory(false);
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            long after = GC.GetTotalMemory(false);
            bool ws = false;
            try { ws = W.EmptyWorkingSet(Process.GetCurrentProcess().Handle); } catch (Exception) { }
            _runs++;
            Log.Write("mem trim #" + _runs + " gc " + (before / 1024) + "->" + (after / 1024) + " KB ws=" + (ws ? 1 : 0));
        }
        catch (Exception ex) { Log.Write("mem trim fail " + ex.Message); }
    }
}
