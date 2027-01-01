using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

partial class DrawerWindow
{
    // v248 质量工程：可重复的性能基准套件（仅 DESKDRAWER_BENCH_SUITE=1 由 DeskApp 在启动后调用）。
    // 输出：每行 "bench2 <metric> <ms> [k=v ...]"，写完 DESKDRAWER_BENCH_OUT 后退出进程；
    // 配合 DESKDRAWER_REDUCED=1（断言动效零延迟）与临时 DESKDRAWER_DATA_DIR/LOG_DIR 使用。
    bool _benchRunning;
    List<string> _benchLines;
    string _benchOutPath;

    internal bool IsBenchRunning() { return _benchRunning; }

    void Bench2(string metric, double ms, string extra)
    {
        string line = "bench2 " + metric + " " + ms.ToString("0.###", CultureInfo.InvariantCulture)
            + (string.IsNullOrEmpty(extra) ? "" : " " + extra);
        if (_benchLines != null) _benchLines.Add(line);
        try { Log.Write(line); } catch (Exception) { }
    }

    string BenchFirstCardKey()
    {
        if (_cards == null || _cards.Count == 0) return null;
        foreach (KeyValuePair<string, Border> kv in _cards)
        {
            if (kv.Value != null && kv.Value.IsVisible) return kv.Key;
        }
        return null;
    }

    public void BenchSuite(string dir)
    {
        _benchRunning = true;
        _pinned = true;   // 基准期间不自动收起
        Stopwatch sw = new Stopwatch();
        try
        {
            _benchLines = new List<string>();
            _benchOutPath = Environment.GetEnvironmentVariable("DESKDRAWER_BENCH_OUT");
            int iters = 15;
            int ti;
            if (int.TryParse(Environment.GetEnvironmentVariable("DESKDRAWER_BENCH_ITERS"), out ti)) iters = ti;
            if (iters < 1) iters = 15;
            if (iters > 60) iters = 60;
            Log.Write("bench2 suite start dir=" + dir + " iters=" + iters + " reduced=" + Fx.ReducedMotion);

            // 1) 冷打开：启动时抽屉隐藏，第一次从隐藏到显示 + 布局完成
            sw.Restart();
            OpenDrawer(false);
            UpdateLayout();
            sw.Stop();
            Bench2("open_cold", sw.Elapsed.TotalMilliseconds, null);

            // 2) 暖打开：同步收起（依赖 reduced-motion 立即 Hide）→ 再打开
            for (int i = 0; i < iters; i++)
            {
                CloseDrawer();
                UpdateLayout();
                sw.Restart();
                OpenDrawer(false);
                UpdateLayout();
                sw.Stop();
                Bench2("open_warm", sw.Elapsed.TotalMilliseconds, "iter=" + i);
            }

            // 3) 收纳页（基准语料目录）：首次构建（冷）与二次重建（暖）
            sw.Restart();
            _shelfDir = dir;
            SetTab(2);
            UpdateLayout();
            sw.Stop();
            Bench2("rebuild_cold", sw.Elapsed.TotalMilliseconds, "items=" + (_items == null ? 0 : _items.Count));
            sw.Restart();
            Rebuild();
            UpdateLayout();
            sw.Stop();
            Bench2("rebuild_warm", sw.Elapsed.TotalMilliseconds, "items=" + (_items == null ? 0 : _items.Count));

            // 4) 切页：应用 → 文件 → 收纳 循环
            for (int r = 0; r < iters; r++)
            {
                for (int t = 0; t < 3; t++)
                {
                    sw.Restart();
                    SetTab(t);
                    UpdateLayout();
                    sw.Stop();
                    Bench2("tab_switch", sw.Elapsed.TotalMilliseconds, "tab=" + t + " iter=" + r);
                }
            }
            if (_tab != 2)
            {
                SetTab(2);
                UpdateLayout();
            }

            // 5) 搜索：逐字前缀触发（跳过防抖，直接用 SearchNow 测同步成本）
            string[] queries = new string[] { "报", "报告", "报告1", "报告10", "a", "ab", "zzz" };
            if (_search != null)
            {
                for (int qi = 0; qi < queries.Length; qi++)
                {
                    _search.Text = queries[qi];
                    sw.Restart();
                    SearchNow();
                    UpdateLayout();
                    sw.Stop();
                    Bench2("search", sw.Elapsed.TotalMilliseconds, "len=" + queries[qi].Length + " q=" + qi);
                }
                _search.Text = "";
                SearchNow();
                UpdateLayout();
            }

            // 6) 滚动：整屏跳 5 次 + 回顶 + 布局
            double scrollTotal = 0.0;
            for (int r = 0; r < Math.Min(iters, 10); r++)
            {
                sw.Restart();
                double totalH = _wrap == null ? 0.0 : _wrap.TotalHeight;
                double span = Math.Max(0.0, totalH - 600.0);
                scrollTotal = span;
                for (int k = 1; k <= 5; k++)
                {
                    _scroll.ScrollToVerticalOffset(span * k / 5.0);
                    UpdateLayout();
                }
                _scroll.ScrollToVerticalOffset(0);
                UpdateLayout();
                sw.Stop();
                Bench2("scroll5x", sw.Elapsed.TotalMilliseconds, "span=" + ((int)span).ToString(CultureInfo.InvariantCulture));
            }

            // 7) 悬停激活：网格卡片 / 单行列表行（同步走 Enter → 立即 Cancel 复位）
            try
            {
                SetView(0);
                UpdateLayout();
                string k0 = BenchFirstCardKey();
                if (k0 != null && _cards.ContainsKey(k0))
                {
                    FrameworkElement card0 = _cards[k0];
                    for (int r = 0; r < iters; r++)
                    {
                        sw.Restart();
                        HdCtl.BenchHover(card0, HoverDockController.ViewCard);
                        sw.Stop();
                        Bench2("hover_card", sw.Elapsed.TotalMilliseconds, "iter=" + r);
                        HdCtl.Cancel(false);
                    }
                }
                SetView(1);
                UpdateLayout();
                string k1 = BenchFirstCardKey();
                if (k1 != null && _cards.ContainsKey(k1))
                {
                    FrameworkElement card1 = _cards[k1];
                    for (int r = 0; r < iters; r++)
                    {
                        sw.Restart();
                        HdCtl.BenchHover(card1, HoverDockController.ViewRow);
                        sw.Stop();
                        Bench2("hover_row", sw.Elapsed.TotalMilliseconds, "iter=" + r);
                        HdCtl.Cancel(false);
                    }
                }
                SetView(0);
                UpdateLayout();
            }
            catch (Exception ex) { Log.Write("bench2 hover fail " + ex.GetType().Name + " " + ex.Message); }

            // 8) 右键/宿主菜单打开：构建菜单 + 打开 flyout（build/open 分列在 extra）
            try
            {
                Point anchor = PointToScreen(new Point(Math.Max(8.0, Width - 80.0), 40.0));
                for (int r = 0; r < iters; r++)
                {
                    sw.Restart();
                    ContextMenu cm = MakeHostMenu();
                    sw.Stop();
                    double buildMs = sw.Elapsed.TotalMilliseconds;
                    sw.Restart();
                    if (cm != null) OpenFlyout(cm, anchor);
                    sw.Stop();
                    double openMs = sw.Elapsed.TotalMilliseconds;
                    if (cm != null)
                    {
                        try { cm.IsOpen = false; } catch (Exception __ex) { Log.Swallow(__ex); }
                    }
                    Bench2("menu_open", buildMs + openMs,
                        "iter=" + r + " build=" + buildMs.ToString("0.###", CultureInfo.InvariantCulture) + " open=" + openMs.ToString("0.###", CultureInfo.InvariantCulture));
                }
            }
            catch (Exception ex) { Log.Write("bench2 menu fail " + ex.GetType().Name + " " + ex.Message); }

            Bench2("done", 0.0, "items=" + (_items == null ? 0 : _items.Count) + " scrollspan=" + ((int)scrollTotal).ToString(CultureInfo.InvariantCulture));
            Log.Write("bench2 suite done");
        }
        catch (Exception ex)
        {
            if (_benchLines != null) _benchLines.Add("bench2 fail " + ex.GetType().Name + " " + PropTest.OneLine(ex.Message));
            Log.Write("bench2 suite fail " + ex.GetType().Name + " " + PropTest.OneLine(ex.Message));
        }

        try
        {
            if (_benchLines != null)
            {
                string path = _benchOutPath;
                if (string.IsNullOrEmpty(path)) path = Path.Combine(Path.GetTempPath(), "deskdrawer-bench2.txt");
                try
                {
                    string dir2 = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(dir2) && !Directory.Exists(dir2)) Directory.CreateDirectory(dir2);
                    File.WriteAllText(path, string.Join(Environment.NewLine, _benchLines.ToArray()) + Environment.NewLine, new UTF8Encoding(false));
                }
                catch (Exception ex) { Log.Write("bench2 write fail " + ex.Message); }
            }
        }
        catch (Exception) { }

        try
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                try { Application.Current.Shutdown(0); }
                catch (Exception) { Environment.Exit(0); }
            }), DispatcherPriority.Background);
        }
        catch (Exception) { Environment.Exit(0); }
    }
}
