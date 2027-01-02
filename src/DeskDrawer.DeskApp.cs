using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using Sh = System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using D = System.Drawing;
using D2 = System.Drawing.Drawing2D;
using DI = System.Drawing.Imaging;
using WF = System.Windows.Forms;


class DeskApp : IDrawerHost
{
    public Settings S;
    public DrawerWindow Drawer;
    public HandleWindow Handle;

    Settings IDrawerHost.S { get { return S; } }
    bool IDrawerHost.IsShellWindow(Window w) { return w == Handle; }
    void IDrawerHost.SwitchTheme(string id) { SwitchTheme(id); }
    void IDrawerHost.SwitchMaterial(string id) { SwitchMaterial(id); }
    void IDrawerHost.SwitchGlass(int mode) { SwitchGlass(mode); }
    void IDrawerHost.ApplyGameMode() { ApplyGameMode(); }
    void IDrawerHost.ImportThemeDialog() { ImportThemeDialog(); }
    void IDrawerHost.OpenThemesFolder() { OpenThemesFolder(); }

    WF.NotifyIcon _tray;
    D.Icon _trayIcon;
    HwndSource _hotkey;
    WF.ToolStripMenuItem _miOpen;
    DispatcherTimer _watchdog;
    FileSystemWatcher _fsDesk;
    FileSystemWatcher _fsPublic;
    FileSystemWatcher _fsShelf;
    DispatcherTimer _fsTimer;
    bool _fsDirty;
    DateTime _fsFirstDirty = DateTime.MinValue;
    EventWaitHandle _openEvent;
    WF.ToolStripMenuItem _miIcons;
    WF.ToolStripMenuItem _miPin;
    WF.ToolStripMenuItem _miAuto;
    WF.ToolStripMenuItem _miTint;
    WF.ToolStripMenuItem _miThumb;
    WF.ToolStripMenuItem _miGame;
    WF.ToolStripMenuItem _miTheme;
    readonly System.Collections.Generic.Dictionary<string, WF.ToolStripMenuItem> _themeItems = new System.Collections.Generic.Dictionary<string, WF.ToolStripMenuItem>(StringComparer.OrdinalIgnoreCase);

    public void Start()
    {
        S = Settings.Load();
        CanvasStore.EnsureBuiltins();
        S.ThemeId = ThemeService.Init(S.ThemeId);
        Log.Write("theme=" + S.ThemeId);
        // v113 P0-A：reduced-motion 真开关（设置 reduceMotion + MinAnimate 重读）；判定链另含 DESKDRAWER_MOTION / DESKDRAWER_REDUCED / 系统动画
        Fx.ApplySettingReduced(S.ReduceMotion);
        Fx.RefreshReduced();
        Fx.LogReducedOnce();
        ThemeFxRuntime.Enabled = S.ThemeFx != 0;
        Log.Write("themeFx=" + (ThemeFxRuntime.Enabled ? 1 : 0) + " fx=" + ThemeFxRuntime.Kind + " active=" + (ThemeFxRuntime.Active ? 1 : 0));
        ScrollFx.Install();
        // dev hook: DESKDRAWER_THEME_IO=list | import|<path> | export|<path>
        string tio = Environment.GetEnvironmentVariable("DESKDRAWER_THEME_IO");
        if (!string.IsNullOrEmpty(tio))
        {
            try
            {
                string ioErr;
                int sep = tio.IndexOf('|');
                string mode = sep > 0 ? tio.Substring(0, sep) : tio;
                string arg = sep > 0 ? tio.Substring(sep + 1) : "";
                if (mode == "import")
                {
                    string iid = ThemePacks.Import(arg, out ioErr);
                    Log.Write("theme io import -> " + (iid == null ? "FAIL " + ioErr : iid));
                }
                else if (mode == "export")
                {
                    bool eok = ThemePacks.Export(S.ThemeId, arg, out ioErr);
                    Log.Write("theme io export " + (eok ? "OK " + arg : "FAIL " + ioErr));
                }
                else if (mode == "list")
                {
                    for (int i = 0; i < ThemeManager.Installed.Count; i++)
                        Log.Write("theme io installed " + ThemeManager.Installed[i].Id + " name=" + ThemeManager.Installed[i].Name);
                    Log.Write("theme io list n=" + ThemeManager.Installed.Count);
                }
            }
            catch (Exception ioEx) { Log.Write("theme io fail " + ioEx.Message); }
        }
        try { System.Windows.Application.Current.Resources[typeof(System.Windows.Controls.ToolTip)] = Ui.ToolTipStyle(); }
        catch (Exception __ex) { Log.Swallow(__ex); }
        try { Directory.CreateDirectory(S.ShelfPath); } catch (Exception __ex) { Log.Swallow(__ex); }
        W.FullscreenExempt = IsExemptWindow;
        Log.Write("start shelf=" + S.ShelfPath);
        if (Environment.GetEnvironmentVariable("DESKDRAWER_SELFTEST") == "undo")
        {
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                System.Threading.Thread.Sleep(600);
                DrawerWindow.UndoSelfTest();
                System.Threading.Thread.Sleep(1500);
                try { if (Drawer != null) Drawer.UndoCycleTest(); } catch (System.Exception ex) { Log.Write("selftest cycle hook fail " + ex.GetType().Name); }
            });
        }
        CreateTray();
        CreateHotkey();
        StartOpenListener();
        Drawer = new DrawerWindow(this);

        // 无鼠标环境：DESKDRAWER_PICKSHOT=<png> 时自动弹出「移动到」面板并截图后退出
        string __pshot = Environment.GetEnvironmentVariable("DESKDRAWER_PICKSHOT");
        if (!string.IsNullOrEmpty(__pshot))
        {
            List<FileItem> __items = new List<FileItem>();
            try
            {
                string __desk = DrawerWindow.DesktopPath;
                string[] __files = Directory.GetFiles(__desk);
                for (int i = 0; i < __files.Length && __items.Count < 3; i++)
                    __items.Add(new FileItem(__files[i], false));
                if (__items.Count == 0) __items.Add(new FileItem(System.IO.Path.Combine(__desk, "占位.txt"), false));
            }
            catch (Exception ex) { Log.Swallow(ex); }
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(delegate
            {
                try { MovePickerWin.Open(Drawer, __items, false); }
                catch (Exception ex) { Log.Write("pickshot open fail " + ex.Message); Application.Current.Shutdown(); }
            }));
        }
        // v98：原生对话框离线验收钩子（DESKDRAWER_PICKFOLDER=1 时启动即弹「选择文件夹」）
        if (Environment.GetEnvironmentVariable("DESKDRAWER_PICKFOLDER") == "1")
        {
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(delegate
            {
                try
                {
                    IntPtr __h = new System.Windows.Interop.WindowInteropHelper(Drawer).Handle;
                    string __r = W.PickFolder(__h, "移动到哪个文件夹", DrawerWindow.DesktopPath);
                    Log.Write("pickfolder hook -> " + (__r == null ? "(cancelled)" : __r));
                }
                catch (Exception ex) { Log.Write("pickfolder hook fail " + ex.Message); }
                Application.Current.Shutdown();
            }));
        }
        // v98：目的地菜单离线渲染（DESKDRAWER_MENUSHOT=<png 路径>）
        string __mshot = Environment.GetEnvironmentVariable("DESKDRAWER_MENUSHOT");
        if (!string.IsNullOrEmpty(__mshot))
        {
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(delegate
            {
                try
                {
                    List<FileItem> __it = new List<FileItem>();
                    string[] __fs = Directory.GetFiles(DrawerWindow.DesktopPath);
                    for (int i = 0; i < __fs.Length && __it.Count < 3; i++) __it.Add(new FileItem(__fs[i], false));
                    bool __isItem = Environment.GetEnvironmentVariable("DESKDRAWER_MENUSHOT_ITEM") == "1";
                    ContextMenu __cm = __isItem && __it.Count > 0
                        ? Drawer.BuildItemMenuForShot(__it[0])
                        : Drawer.BuildDestMenuForShot(__it, false);
                    __cm.Placement = System.Windows.Controls.Primitives.PlacementMode.Absolute;
                    __cm.HorizontalOffset = 80; __cm.VerticalOffset = 120;
                    __cm.IsOpen = true;
                    System.Windows.Threading.DispatcherTimer __t = new System.Windows.Threading.DispatcherTimer();
                    __t.Interval = TimeSpan.FromMilliseconds(600);
                    __t.Tick += delegate
                    {
                        __t.Stop();
                        try
                        {
                            __cm.UpdateLayout();
                            double __w = __cm.ActualWidth, __h = __cm.ActualHeight;
                            RenderTargetBitmap __bmp = new RenderTargetBitmap(
                                (int)Math.Ceiling(__w * 1.25), (int)Math.Ceiling(__h * 1.25),
                                96 * 1.25, 96 * 1.25, PixelFormats.Pbgra32);
                            __bmp.Render(__cm);
                            PngBitmapEncoder __enc = new PngBitmapEncoder();
                            __enc.Frames.Add(BitmapFrame.Create(__bmp));
                            using (FileStream __fs2 = File.Create(__mshot)) __enc.Save(__fs2);
                            Log.Write("menushot ok " + __w + "x" + __h + " -> " + __mshot);
                            for (int __i = 0; __i < __cm.Items.Count; __i++)
                            {
                                MenuItem __mi = __cm.Items[__i] as MenuItem;
                                if (__mi == null) { Log.Write("  mi[" + __i + "] not-menuitem"); continue; }
                                Log.Write("  mi[" + __i + "] h=" + __mi.ActualHeight + (__mi.Name == "rule" ? " RULE" : ""));
                            }
                        }
                        catch (Exception ex) { Log.Write("menushot render fail " + ex.Message); }
                        Application.Current.Shutdown();
                    };
                    __t.Start();
                }
                catch (Exception ex) { Log.Write("menushot fail " + ex.GetType().Name + " " + ex.Message); Application.Current.Shutdown(); }
            }));
        }
        Handle = new HandleWindow(delegate { OpenDrawer(); });
        Handle.Show();
#if DESKDRAWER_PUBLIC
        UpdateService.Notify = OnUpdateNotify;
        UpdateService.ApplyRequested = OnUpdateApplyRequested;
        UpdateService.Init(S.UpdateAutoCheck);
#endif
        // v111-hotfix2 dev-only capture hook: DESKDRAWER_DEV_OPEN=1 opens the drawer unpinned at startup
        bool devOpen = Environment.GetEnvironmentVariable("DESKDRAWER_DEV_OPEN") == "1";
        if (Environment.GetEnvironmentVariable("DESKDRAWER_QA_GAME") == "1") { S.GameMode = true; Log.Write("qa game mode on"); }
        bool firstRunOnboarding = !S.OnboardingDone && Environment.GetEnvironmentVariable("DESKDRAWER_NO_ONBOARDING") != "1";
        if (S.PinOpen || devOpen || firstRunOnboarding)
        {
            // 常开模式：等消息循环起来后再把抽屉摆出来，避免 Show() 在 Run() 之前的时序问题
            if (devOpen && !S.PinOpen) Log.Write("dev open (unpinned)");
            Drawer.OnPinnedChanged();
            System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(
                new Action(delegate { Drawer.OpenDrawer(false); }),
                System.Windows.Threading.DispatcherPriority.ApplicationIdle,
                null);
        }
        string vtest = Environment.GetEnvironmentVariable("DESKDRAWER_VIEWTEST");
        if (vtest == "1" || vtest == "leave" || vtest == "switch" || vtest == "scroll")
        {
            // v84b 回归钩子：切到收纳页再走一遍关抽屉路径，断言应用页视图不被串台
            System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(
                new Action(delegate
            {
                if (vtest == "leave") Drawer.LeaveSelfTest();
                else if (vtest == "switch") Drawer.SwitchSelfTest();
                else if (vtest == "scroll") Drawer.ScrollSelfTest();
                else Drawer.ViewSelfTest();
            }),
                System.Windows.Threading.DispatcherPriority.ApplicationIdle,
                null);
        }
        string bench = Environment.GetEnvironmentVariable("DESKDRAWER_BENCH");
        if (!string.IsNullOrEmpty(bench) && Directory.Exists(bench))
        {
            Log.Write("bench start dir=" + bench);
            bool benchSuite = Environment.GetEnvironmentVariable("DESKDRAWER_BENCH_SUITE") == "1";
            Drawer.OnPinnedChanged();
            System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(
                new Action(delegate { if (benchSuite) Drawer.BenchSuite(bench); else Drawer.BenchLoad(bench); }),
                System.Windows.Threading.DispatcherPriority.ApplicationIdle,
                null);
        }
        string hdDemo = Environment.GetEnvironmentVariable("DESKDRAWER_HOVER_DOCK_DEMO");
        if (!string.IsNullOrEmpty(hdDemo) && hdDemo != "0")
        {
            // v114-hover-dock 演示钩子：仅环境变量开启；不设时零行为
            Log.Write("hoverdock demo env=" + hdDemo);
            System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(
                new Action(delegate { Drawer.StartHoverDockDemo(hdDemo); }),
                System.Windows.Threading.DispatcherPriority.ApplicationIdle,
                null);
        }
        string liveDemo = Environment.GetEnvironmentVariable("DESKDRAWER_LIVE_SWITCH");
        if (!string.IsNullOrEmpty(liveDemo) && liveDemo != "0")
        {
            Log.Write("live switch demo env=" + liveDemo);
            System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(
                new Action(delegate { Drawer.RunLiveSwitchDemo(liveDemo); }),
                System.Windows.Threading.DispatcherPriority.ApplicationIdle,
                null);
        }
        if (S.HideIcons) SetIconsHidden(true);
        if (S.AutoStart) SetAutostart(true);
        // v292: 登录计划任务以 --autostart 启动——启动阶段临时提高进程优先级，15 秒稳定后恢复 Normal
        if (Autostart.LaunchFlag)
        {
            try
            {
                Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.AboveNormal;
                Log.Write("autostart priority boost");
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
            DispatcherTimer boostTimer = new DispatcherTimer();
            boostTimer.Interval = TimeSpan.FromSeconds(15);
            boostTimer.Tick += delegate
            {
                boostTimer.Stop();
                try
                {
                    Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.Normal;
                    Log.Write("autostart priority normal");
                }
                catch (Exception __ex) { Log.Swallow(__ex); }
            };
            boostTimer.Start();
        }
        _watchdog = new DispatcherTimer();
        _watchdog.Interval = TimeSpan.FromSeconds(2);
        _watchdog.Tick += Watchdog;
        _layoutStartedAt = DateTime.Now;
        _watchdog.Start();
        StartWatchers();
        S.Save();
    }

    // v43：桌面/收纳夹变化后自动刷新抽屉（防抖 650ms，改名/拖动/任务中挂起）
    void StartWatchers()
    {
        try
        {
            _fsTimer = new DispatcherTimer();
            _fsTimer.Interval = TimeSpan.FromMilliseconds(650);
            _fsTimer.Tick += delegate
            {
                if (_fsTimer != null) _fsTimer.Stop();
                if (!_fsDirty) return;
                _fsDirty = false;
                _fsFirstDirty = DateTime.MinValue;
                try { if (Drawer != null && Drawer.IsVisible) Drawer.ExternalChanged(); }
                catch (Exception ex) { Log.Write("fs refresh fail " + ex.Message); }
            };
            WatchDir(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), false, "desk");
            try
            {
                string pub = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
                if (!string.IsNullOrEmpty(pub)) WatchDir(pub, false, "public");
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
            WatchDir(S.ShelfPath, true, "shelf");
        }
        catch (Exception ex) { Log.Write("fs start fail " + ex.Message); }
        System.Threading.ThreadPool.QueueUserWorkItem(delegate { HeatIcons(); });
    }

    // 图标预热：后台把「应用/文件」页会用到图标先取一遍，首开抽屉不再卡在 52 个 .lnk 的 ShellLink 解析上
    // v66：两条线程分片并行，并把缓存清理延后 15 秒
    // v119：预热线程改 STA（Icons.Get 内部串行 Shell 图标查询；旧格式 .doc 走注册表 DefaultIcon 兜底）
    static void HeatIcons()
    {
        Stopwatch hw = Stopwatch.StartNew();
        List<string> files = new List<string>();
        try
        {
            List<string> dirs = new List<string>();
            dirs.Add(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
            try
            {
                string pub = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
                if (!string.IsNullOrEmpty(pub)) dirs.Add(pub);
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
            foreach (string dir in dirs)
            {
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) continue;
                try
                {
                    foreach (string f in Directory.EnumerateFiles(dir))
                    {
                        if (files.Count >= 240) break;
                        try
                        {
                            if ((File.GetAttributes(f) & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                        }
                        catch (Exception __ex) { Log.Swallow(__ex); }
                        files.Add(f);
                    }
                }
                catch (Exception __ex) { Log.Swallow(__ex); }
            }
            int parts = files.Count >= 8 ? 2 : 1;
            int[] counts = new int[parts];
            System.Threading.Thread[] th = new System.Threading.Thread[parts];
            for (int p = 0; p < parts; p++)
            {
                int slot = p;
                th[p] = new System.Threading.Thread(delegate()
                {
                    for (int i = slot; i < files.Count; i += parts)
                    {
                        try { Icons.Get(files[i]); counts[slot]++; } catch (Exception __ex) { Log.Swallow(__ex); }
                    }
                });
                // v119：Shell 图标处理器（Word/Office 等）在 STA 线程上更稳；MTA 并行预热曾出现偶发空图标
                try { th[p].SetApartmentState(System.Threading.ApartmentState.STA); } catch (Exception __ex) { Log.Swallow(__ex); }
                th[p].IsBackground = true;
                th[p].Priority = System.Threading.ThreadPriority.BelowNormal;
                th[p].Start();
            }
            for (int p = 0; p < parts; p++) th[p].Join();
            int n = 0;
            for (int p = 0; p < parts; p++) n += counts[p];
            Log.Write("icons prewarm n=" + n + " ms=" + hw.ElapsedMilliseconds + " parts=" + parts);
            // 等界面安静下来再清缓存，避免和首开抢 IO
            System.Threading.Timer prune = null;
            prune = new System.Threading.Timer(delegate(object st)
            {
                try { System.Threading.Timer tm = st as System.Threading.Timer; if (tm != null) tm.Dispose(); } catch (Exception __ex) { Log.Swallow(__ex); }
                try { Thumbs.PruneCache(30, 400L * 1024 * 1024); } catch (Exception __ex) { Log.Swallow(__ex); }
            }, prune, 15000, System.Threading.Timeout.Infinite);
        }
        catch (Exception ex) { Log.Write("icons prewarm fail " + ex.Message); }
    }

    void WatchDir(string dir, bool recursive, string tag)
    {
        try
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) { Log.Write("fs skip " + tag + " " + dir); return; }
            FileSystemWatcher w = new FileSystemWatcher(dir);
            w.IncludeSubdirectories = recursive;
            w.NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size;
            w.InternalBufferSize = 32768;
            w.Created += delegate { ScheduleFs(); };
            w.Deleted += delegate { ScheduleFs(); };
            w.Changed += delegate { ScheduleFs(); };
            w.Renamed += delegate { ScheduleFs(); };
            w.Error += delegate(object s, System.IO.ErrorEventArgs e)
            {
                string m = "?";
                try { m = e.GetException().Message; } catch (Exception __ex) { Log.Swallow(__ex); }
                Log.Write("fs error " + tag + ": " + m);
                ScheduleFs();
            };
            w.EnableRaisingEvents = true;
            if (recursive) _fsShelf = w;
            else if (tag == "desk") _fsDesk = w;
            else _fsPublic = w;
            Log.Write("fs watch " + tag + " " + dir + " recursive=" + recursive);
        }
        catch (Exception ex) { Log.Write("fs watch fail " + tag + " " + ex.Message); }
    }

    public void ReplaceShelfWatcher()
    {
        try
        {
            if (_fsShelf != null)
            {
                try { _fsShelf.EnableRaisingEvents = false; } catch (Exception __ex) { Log.Swallow(__ex); }
                try { _fsShelf.Dispose(); } catch (Exception __ex) { Log.Swallow(__ex); }
                _fsShelf = null;
            }
        }
        catch (Exception ex) { Log.Swallow(ex); }
        WatchDir(S.ShelfPath, true, "shelf");
        Log.Write("fs shelf replaced " + S.ShelfPath);
    }

    void ScheduleFs()
    {
        try
        {
            System.Windows.Application.Current.Dispatcher.BeginInvoke(new Action(delegate
            {
                _fsDirty = true;
                if (_fsFirstDirty == DateTime.MinValue) _fsFirstDirty = DateTime.Now;
                if (_fsTimer != null)
                {
                    double elapsed = (DateTime.Now - _fsFirstDirty).TotalMilliseconds;
                    if (elapsed >= 1800) { _fsTimer.Interval = TimeSpan.FromMilliseconds(1); _fsTimer.Stop(); _fsTimer.Start(); }
                    else
                    {
                        double rest = Math.Max(80, 1800 - elapsed);
                        _fsTimer.Interval = TimeSpan.FromMilliseconds(Math.Min(650, rest));
                        _fsTimer.Stop(); _fsTimer.Start();
                    }
                }
            }), System.Windows.Threading.DispatcherPriority.Background, null);
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

    // 全屏白名单判断：进程名或窗口标题里包含列表中的任一项，就不把它当「要抽屉让位的全屏」
    public bool IsExemptWindow(IntPtr h)
    {
        if (h == IntPtr.Zero) return false;
        string list = S == null ? null : S.FullscreenExempt;
        if (string.IsNullOrEmpty(list)) return false;
        string proc = "";
        string title = "";
        try
        {
            int pid;
            W.GetWindowThreadProcessId(h, out pid);
            if (pid > 0) proc = Process.GetProcessById(pid).ProcessName;
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        try
        {
            StringBuilder sb = new StringBuilder(512);
            W.GetWindowText(h, sb, 512);
            title = sb.ToString();
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        string[] parts = list.Split(new char[] { ';', ',', '|' }, StringSplitOptions.RemoveEmptyEntries);
        foreach (string raw in parts)
        {
            string t = raw.Trim();
            if (t.Length == 0) continue;
            if (proc.Length > 0 && proc.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (title.Length > 0 && title.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        }
        return false;
    }

    void Watchdog(object sender, EventArgs e)
    {
        if (Drawer != null && Drawer.IsBenchRunning()) return;
        WatchGames();
        WatchLayout();
        TintTick();
        if (!S.HideIcons) return;
        IntPtr lv = W.FindChild("SysListView32");
        if (lv != IntPtr.Zero && W.IsWindowVisible(lv))
        {
            W.ShowWindow(lv, 0);
        }
    }

    bool _autoHiddenByGame;

    // —— 显示缩放自愈（2026-12-03）——
    // 症状：在 Windows 里改了「缩放」后，旧进程仍按旧比例排版——抽屉变成 690 宽、
    // 右缘跑到屏幕外 500 多像素，只露出一条，用户看到的是「比例不对」。
    // 原因：抽屉窗口当时是隐藏的，系统不会给它发 WM_DPICHANGED，WPF 的
    // CompositionTarget 就一直停在旧缩放上，怎么改 Width/Left 都没用（都按旧比例换算）。
    // 做法：2 秒一次的 Watchdog 里核对「抽屉/拉手的物理矩形」是否和「显示器物理矩形、
    // 当前缩放」相符；连续两次不符就带 2 秒延迟重启自己（避开单实例互斥），
    // 新进程启动时读到的就是当前缩放。10 分钟内最多重启 3 次，防止异常时反复重启。
    int _layoutBad;
    int _layoutRestarts;
    DateTime _layoutRestartAt = DateTime.MinValue;
    DateTime _layoutWindowStart = DateTime.MinValue;
    DateTime _layoutStartedAt = DateTime.MinValue;
    DateTime _layoutLastOkLog = DateTime.MinValue;

    void WatchLayout()
    {
        if (_layoutStartedAt == DateTime.MinValue) return;
        if ((DateTime.Now - _layoutStartedAt).TotalSeconds < 3) return;   // 启动后先让窗口摆好
        if ((DateTime.Now - _layoutRestartAt).TotalSeconds < 120) return;
        // v100: 拖动让位时窗口是故意挪出屏幕的，别当成布局坏了自己重启自己
        if (Drawer != null && Drawer.IsDragBusy())
        {
            _layoutBad = 0;
            return;
        }
        if (Drawer != null && Drawer.IsWorkbenchOpen())
        {
            _layoutBad = 0;
            return;
        }
        // v283: 开关/工作台过渡的动画帧内窗口正在移动或被临时推出屏外，不是布局坏了
        if (Drawer != null && Drawer.IsLayoutTransitioning())
        {
            _layoutBad = 0;
            return;
        }
        bool bad = false;
        string why = "";
        try
        {
            // 当前缩放 = 显示器物理宽度 / WPF 读到的工作区宽度。
            // SystemParameters.WorkArea 是实时查询（改缩放会变），而窗口矩形是进程启动时的
            // 比例算出来的，两者一除就能看出「进程还用着旧缩放」。
            double scale = 1.0;
            Rect wa = SystemParameters.WorkArea;
            if (wa.Width > 1)
            {
                IntPtr refH = Drawer != null && Drawer.IsVisible
                    ? new System.Windows.Interop.WindowInteropHelper(Drawer).Handle
                    : (Handle != null ? new System.Windows.Interop.WindowInteropHelper(Handle).Handle : IntPtr.Zero);
                W.RECT monRef;
                if (refH != IntPtr.Zero && W.GetMonitorRect(refH, out monRef))
                {
                    double monW = monRef.Right - monRef.Left;
                    double workW = wa.Width;
                    // v103: 固定时 AppBar 把右侧 460 DIP 从工作区扣掉，算缩放前要加回来，否则误判布局失控
                    if (AppBar.ReservedWidthPx > 0)
                    {
                        double dsc = AppBar.ScaleOfHandle(refH);
                        if (dsc > 0.1) workW += AppBar.ReservedWidthPx / dsc;
                    }
                    if (monW > 1 && workW > 1) scale = monW / workW;
                }
            }
            if (scale < 0.5 || scale > 4) scale = 1.0;

            if (Drawer != null && Drawer.IsVisible)
            {
                IntPtr h = new System.Windows.Interop.WindowInteropHelper(Drawer).Handle;
                W.RECT r;
                W.RECT mon;
                if (h != IntPtr.Zero && W.GetWindowRect(h, out r) && W.GetMonitorRect(h, out mon))
                {
                    int w = r.Right - r.Left;
                    int expected = (int)Math.Round(Settings.NormalizeDrawerWidth(S.DrawerWidth) * scale);
                    if (r.Right > mon.Right + 4 || r.Left < mon.Left - 4 || Math.Abs(w - expected) > 40)
                    {
                        bad = true;
                        why = "drawer " + w + "x" + (r.Bottom - r.Top) + " at " + r.Left + "," + r.Top
                              + " expectedW=" + expected + " mon=" + mon.Left + "," + mon.Top + "-" + mon.Right + "," + mon.Bottom;
                    }
                }
            }
            if (!bad && Handle != null && Handle.IsVisible)
            {
                IntPtr h = new System.Windows.Interop.WindowInteropHelper(Handle).Handle;
                W.RECT r;
                W.RECT mon;
                if (h != IntPtr.Zero && W.GetWindowRect(h, out r) && W.GetMonitorRect(h, out mon))
                {
                    int w = r.Right - r.Left;
                    int minW = (int)Math.Round(18.0 * scale);
                    int maxW = (int)Math.Round(120.0 * scale);
                    if (r.Right > mon.Right + 4 || r.Left < mon.Left - 4 || w < minW - 6 || w > maxW + 6)
                    {
                        bad = true;
                        why = "handle " + w + "x" + (r.Bottom - r.Top) + " at " + r.Left + "," + r.Top
                              + " expectedW=" + minW + ".." + maxW + " mon=" + mon.Left + "," + mon.Top + "-" + mon.Right + "," + mon.Bottom;
                    }
                }
            }
            if (!bad && (DateTime.Now - _layoutLastOkLog).TotalMinutes >= 30)
            {
                _layoutLastOkLog = DateTime.Now;
                Log.Write("layout ok scale=" + Math.Round(scale, 3));
            }
        }
        catch (Exception ex)
        {
            Log.Write("layout check " + ex.Message);
            return;
        }
        if (!bad)
        {
            _layoutBad = 0;
            return;
        }
        _layoutBad++;
        Log.Write("layout out of bounds (" + _layoutBad + "/2) " + why);
        if (_layoutBad < 2) return;
        RelaunchSelf(why);
    }

    // 重启自己：cmd 延迟 2 秒再拉起新进程，让旧进程先退出、释放单实例互斥。
    void RelaunchSelf(string why)
    {
        _layoutBad = 0;
        _layoutRestartAt = DateTime.Now;
        if (_layoutWindowStart == DateTime.MinValue || (DateTime.Now - _layoutWindowStart).TotalMinutes > 10)
        {
            _layoutWindowStart = DateTime.Now;
            _layoutRestarts = 0;
        }
        _layoutRestarts++;
        if (_layoutRestarts > 3)
        {
            Log.Write("layout guard disabled (too many restarts)");
            _layoutRestartAt = DateTime.Now.AddMinutes(30);
            return;
        }
        ScheduleRelaunch("layout guard -> relaunch #" + _layoutRestarts, why);
    }

    // v105: shared by the layout guard and theme switching.
    void ScheduleRelaunch(string tag, string why)
    {
        Log.Write(tag + " (" + why + ")");
        try
        {
            string exe = Process.GetCurrentProcess().MainModule.FileName;
            ProcessStartInfo psi = new ProcessStartInfo("cmd.exe",
                "/c ping -n 3 127.0.0.1 >nul & start \"\" \"" + exe + "\"");
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.WindowStyle = ProcessWindowStyle.Hidden;
            Process.Start(psi);
        }
        catch (Exception ex)
        {
            Log.Write("relaunch fail " + ex.Message);
        }
        try { Application.Current.Shutdown(); } catch (Exception __ex) { Log.Swallow(__ex); }
    }

    internal void SwitchTheme(string id)
    {
        string norm = ThemeManager.Normalize(id);
        if (string.Equals(norm, ThemeManager.CurrentId, StringComparison.OrdinalIgnoreCase)) return;
        S.ThemeId = norm;
        S.Save();
        Log.Write("theme switch -> " + norm);
        try
        {
            if (Drawer != null && Drawer.TryLiveTheme(norm))
            {
                Log.Write("theme switch live ok -> " + norm);
                return;
            }
        }
        catch (Exception ex) { Log.Write("theme switch live error " + ex.GetType().Name + " " + ex.Message); }
        ScheduleRelaunch("theme switch", norm);
    }

    internal void SwitchGlass(int mode)
    {
        if (mode < 0) mode = 0;
        if (mode > 2) mode = 2;
        SwitchMaterial(mode == 2 ? "glass" : (mode == 1 ? "acrylic" : "opaque"));
    }

    internal void SwitchMaterial(string id)
    {
        string norm = Settings.NormalizeMaterial(id);
        if (string.Equals(S.Material, norm, StringComparison.OrdinalIgnoreCase)) return;
        string oldMat = S.Material;
        S.Material = norm;
        S.Save();
        Log.Write("material switch -> " + norm + " pointerFx=" + S.PointerFx);
        try
        {
            if (Drawer != null && Drawer.TryLiveMaterial(oldMat, norm))
            {
                Log.Write("material switch live ok -> " + norm);
                return;
            }
        }
        catch (Exception ex) { Log.Write("material switch live error " + ex.GetType().Name + " " + ex.Message); }
        ScheduleRelaunch("material switch", norm);
    }

    // 全屏让位规则（固定）：只有「真·独占全屏」（DX 全屏游戏 / D3D 全屏视频）才让位；
    // WPS/资源管理器/微信/QQ/浏览器最大化一律不动；游戏/影音模式则干脆不显示拉手。
    void WatchGames()
    {
        if (Handle == null) return;
        if (S != null && S.GameMode)
        {
            if (Handle.IsVisible) { Handle.Hide(); Log.Write("gamemode -> hide handle"); }
            _autoHiddenByGame = false;
            return;
        }
        bool want = W.IsForegroundFullscreen(Drawer) && W.IsExclusiveFullscreen();
        if (want)
        {
            if (_autoHiddenByGame) return;
            _autoHiddenByGame = true;
            Log.Write("fullscreen -> hide handle");
            if (Drawer != null && Drawer.IsVisible) Drawer.CloseDrawer();
            Handle.Hide();
            return;
        }
        if (_autoHiddenByGame)
        {
            _autoHiddenByGame = false;
            Log.Write("fullscreen gone -> show handle");
            Handle.Show();
            if (S.PinOpen && Drawer != null && !Drawer.IsVisible) Drawer.OpenDrawer(false);
        }
    }


    public void OpenDrawer()
    {
        if (Drawer == null) return;
        Drawer.OpenDrawer(true);
    }

    // 游戏/影音模式：开 = 藏起拉手，只能用快捷键/托盘开抽屉；关 = 拉手重新常显
    public void ApplyGameMode()
    {
        if (S == null) return;
        S.Save();
        Log.Write("gamemode " + (S.GameMode ? "on" : "off"));
        if (S.GameMode)
        {
            if (Handle != null) Handle.Hide();
            _autoHiddenByGame = false;
        }
        else
        {
            if (Handle != null) Handle.Show();
            WatchGames();
        }
        if (Drawer != null) Drawer.OnGameModeChanged();
        SyncTray();
    }

    public void ToggleDrawer()
    {
        if (Drawer == null) return;
        if (Drawer.IsVisible) Drawer.CloseDrawer();
        else Drawer.OpenDrawer(true);
    }


    // 抽屉常开开关：打开=一直展开，关掉=回到原来的鼠标靠近才出来
    public void TogglePin()
    {
        S.PinOpen = !S.PinOpen;
        S.Save();
        if (Drawer != null)
        {
            Drawer.OnPinnedChanged();
            if (S.PinOpen) Drawer.OpenDrawer(false);
            else Drawer.CloseDrawer();
        }
        SyncTray();
    }

    public void ToggleIcons()
    {
        S.HideIcons = !S.HideIcons;
        SetIconsHidden(S.HideIcons);
        S.Save();
        SyncTray();
    }

    // ===== 任务栏图标自适应（按桌面底部亮度自动切浅/深主题）=====
    // 说明：任务栏图标/时间颜色只由 HKCU\...\Themes\Personalize\SystemUsesLightTheme 决定：
    //   1 = 浅色主题（深色图标），0 = 深色主题（白色图标）。
    // 这里每 2 秒采一次任务栏上方那条壁纸的平均亮度，超阈值并稳定 3 次（约 6 秒）才切换，
    // 中间灰区不动，避免动态壁纸来回闪。
    int _tintWant = -1;          // 当前已应用：0=深色主题(白图标) 1=浅色主题(深图标)
    int _tintCand = -1;          // 候选值
    int _tintCandCount;          // 候选连续次数
    DateTime _tintLastSwitch = DateTime.MinValue;
    double _tintLuma = -1;       // 最近一次采到的任务栏自身亮度（0~1）

    public void ToggleTint()
    {
        S.TaskbarTint = (S.TaskbarTint == "auto") ? "off" : "auto";
        S.Save();
        if (S.TaskbarTint == "off")
        {
            Log.Write("tint off");
            _tintCand = -1;
            _tintCandCount = 0;
        }
        SyncTray();
    }

    void TintTick()
    {
        try
        {
            if (S.TaskbarTint != "auto") return;
            // 全屏游戏/视频时不动，免得游戏中任务栏风格跳变
            if (_autoHiddenByGame) return;
            // 切换后 15 秒内不再判断，等系统重绘稳定
            if ((DateTime.Now - _tintLastSwitch).TotalSeconds < 15) return;

            double luma = SampleTaskbarLuma();
            if (luma < 0) return;             // 任务栏当前没显示（自动隐藏），保持现状
            _tintLuma = luma;
            int want;
            if (luma < 0.45) want = 0;        // 任务栏偏暗 → 深色主题 → 白图标
            else if (luma > 0.58) want = 1;   // 任务栏偏亮 → 浅色主题 → 深图标
            else { _tintCand = -1; _tintCandCount = 0; return; }

            if (_tintWant < 0) _tintWant = ReadTint();
            if (want == _tintWant) { _tintCand = -1; _tintCandCount = 0; return; }

            if (_tintCand == want) _tintCandCount++;
            else { _tintCand = want; _tintCandCount = 1; }
            if (_tintCandCount < 3) return;

            ApplyTint(want);
        }
        catch (Exception ex)
        {
            Log.Write("tint " + ex.Message);
        }
    }

    static int ReadTint()
    {
        try
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", false))
            {
                if (k == null) return 1;
                object v = k.GetValue("SystemUsesLightTheme");
                if (v is int) return (int)v;
                return 1;
            }
        }
        catch { return 1; }
    }

    void ApplyTint(int want)
    {
        try
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", true))
            {
                if (k != null) k.SetValue("SystemUsesLightTheme", want, RegistryValueKind.DWord);
            }
            W.BroadcastSettingChange("ImmersiveColorSet");
            _tintWant = want;
            _tintCand = -1;
            _tintCandCount = 0;
            _tintLastSwitch = DateTime.Now;
            Log.Write("tint -> " + (want == 1 ? "light icons(dark glyphs)" : "dark bar(white glyphs)") + " luma=" + _tintLuma.ToString("0.000", CultureInfo.InvariantCulture));
        }
        catch (Exception ex)
        {
            Log.Write("tint apply " + ex.Message);
        }
    }

    // 采「任务栏本身」的平均亮度（图标就画在这块底色上，这才是决定对比度的真正背景）。
    // 任务栏自动隐藏时返回 -1，表示这次不判断。
    static double SampleTaskbarLuma()
    {
        int sw = W.GetSystemMetrics(0);
        int sh = W.GetSystemMetrics(1);
        IntPtr bar = W.FindWindow("Shell_TrayWnd", null);
        if (bar == IntPtr.Zero) return -1;
        W.RECT r;
        if (!W.GetWindowRect(bar, out r)) return -1;
        if (r.Bottom > sh + 2) return -1;                 // 收起来了，不在屏内
        int h = r.Bottom - r.Top;
        if (h < 20) return -1;
        int top = r.Top + 8;
        int hh = h - 16;
        // 避开开始按钮和时钟区，取中间 70% 宽度
        int x0 = (int)(r.Right * 0.13);
        int w = (int)((r.Right - r.Left) * 0.70);
        if (w <= 10) return -1;
        using (D.Bitmap bmp = new D.Bitmap(w, hh, DI.PixelFormat.Format32bppArgb))
        {
            using (D.Graphics g = D.Graphics.FromImage(bmp))
            {
                g.CopyFromScreen(x0, top, 0, 0, new D.Size(w, hh), D.CopyPixelOperation.SourceCopy);
            }
            DI.BitmapData bd = bmp.LockBits(new D.Rectangle(0, 0, w, hh), DI.ImageLockMode.ReadOnly, DI.PixelFormat.Format32bppArgb);
            try
            {
                int stride = bd.Stride;
                byte[] buf = new byte[stride * hh];
                Marshal.Copy(bd.Scan0, buf, 0, buf.Length);
                double sum = 0;
                int count = 0;
                for (int y = 0; y < hh; y += 2)
                {
                    int row = y * stride;
                    for (int x = 0; x < w; x += 8)
                    {
                        int i = row + x * 4;
                        double b = buf[i];
                        double gg = buf[i + 1];
                        double rr = buf[i + 2];
                        sum += 0.2126 * rr + 0.7152 * gg + 0.0722 * b;
                        count++;
                    }
                }
                return count == 0 ? -1 : sum / (count * 255.0);
            }
            finally { bmp.UnlockBits(bd); }
        }
    }

    public void SetIconsHidden(bool hide)
    {
        try
        {
            IntPtr lv = W.FindChild("SysListView32");
            if (lv != IntPtr.Zero) W.ShowWindow(lv, hide ? 0 : 5);
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", true))
            {
                if (k != null) k.SetValue("HideIcons", hide ? 1 : 0, RegistryValueKind.DWord);
            }
        }
        catch (Exception ex)
        {
            Log.Write("icons " + ex.Message);
        }
    }

    public void Quit()
    {
        AppBar.Release();   // v103: 退出时归还 AppBar 预留的工作区
        S.Save();
        try { _tray.Visible = false; _tray.Dispose(); } catch (Exception __ex) { Log.Swallow(__ex); }
        try { if (_hotkey != null) { W.UnregisterHotKey(_hotkey.Handle, 1); } } catch (Exception __ex) { Log.Swallow(__ex); }
        Application.Current.Shutdown();
    }

    void CreateTray()
    {
        _trayIcon = MakeTrayIcon();
        _tray = new WF.NotifyIcon();
        _tray.Icon = _trayIcon;
        _tray.Text = "抽屉 · 桌面灯";
        _tray.Visible = true;

        WF.ContextMenuStrip cm = new WF.ContextMenuStrip();
        cm.BackColor = DarkStripRenderer.DC(UiTheme.Bg2);
        cm.ForeColor = DarkStripRenderer.DC(UiTheme.Text1);
        cm.Renderer = new DarkStripRenderer();
        cm.ShowImageMargin = false;
        cm.Font = new D.Font("Microsoft YaHei UI", 9.2f);

        WF.ToolStripMenuItem open = new WF.ToolStripMenuItem("打开抽屉   " + KeyMap.Display(S != null ? S.GetShortcut(KeyMap.ToggleDrawer) : KeyMap.DefaultToggleDrawer));
        _miOpen = open;
        open.Font = new D.Font(open.Font, D.FontStyle.Bold);
        open.Click += delegate { OpenDrawer(); };
        cm.Items.Add(open);
        cm.Items.Add(new WF.ToolStripSeparator());

        _miTheme = new WF.ToolStripMenuItem("主题");
        _miTheme.DropDownOpening += delegate { RebuildThemeMenu(); };
        RebuildThemeMenu();
        cm.Items.Add(_miTheme);
        cm.Items.Add(new WF.ToolStripSeparator());

        _miIcons = new WF.ToolStripMenuItem("隐藏桌面图标");
        _miIcons.Click += delegate { ToggleIcons(); };
        cm.Items.Add(_miIcons);

        _miPin = new WF.ToolStripMenuItem("抽屉常开");
        _miPin.Click += delegate { TogglePin(); };
        cm.Items.Add(_miPin);

        _miTint = new WF.ToolStripMenuItem("任务栏图标自适应");
        _miTint.Click += delegate { ToggleTint(); };
        cm.Items.Add(_miTint);

        _miThumb = new WF.ToolStripMenuItem("显示图片/视频缩略图");
        _miThumb.Click += delegate { S.Thumbnails = !S.Thumbnails; S.Save(); if (Drawer != null) Drawer.ClearThumbCache(); SyncTray(); };
        cm.Items.Add(_miThumb);

        _miGame = new WF.ToolStripMenuItem("游戏/影音模式");
        _miGame.Click += delegate { S.GameMode = !S.GameMode; S.Save(); ApplyGameMode(); };
        cm.Items.Add(_miGame);

        cm.Items.Add(new WF.ToolStripSeparator());
        WF.ToolStripMenuItem shelf = new WF.ToolStripMenuItem("打开收纳夹");
        shelf.Click += delegate { ShellOpen.OpenPath(S.ShelfPath); };
        cm.Items.Add(shelf);

        WF.ToolStripMenuItem activity = new WF.ToolStripMenuItem("操作时间线…");
        activity.Click += delegate { OpenActivityCenterFromTray(); };
        cm.Items.Add(activity);
#if DESKDRAWER_PUBLIC
        WF.ToolStripMenuItem update = new WF.ToolStripMenuItem("检查更新…");
        update.Click += delegate
        {
            OpenDrawer();
            if (Drawer != null) Drawer.OpenSettingsCenterAbout();
            UpdateService.CheckAsync(true);
        };
        cm.Items.Add(update);
#endif

        _miAuto = new WF.ToolStripMenuItem("开机自启");
        _miAuto.Click += delegate { SetAutostart(!IsAutostart()); SyncTray(); };
        cm.Items.Add(_miAuto);

        cm.Items.Add(new WF.ToolStripSeparator());
        WF.ToolStripMenuItem quit = new WF.ToolStripMenuItem("退出抽屉");
        quit.Click += delegate { Quit(); };
        cm.Items.Add(quit);

        cm.Opening += delegate { SyncTray(); };
        _tray.ContextMenuStrip = cm;
        _tray.MouseDoubleClick += delegate { OpenDrawer(); };
#if DESKDRAWER_PUBLIC
        _tray.BalloonTipClicked += delegate
        {
            try
            {
                if (Application.Current == null) return;
                Application.Current.Dispatcher.BeginInvoke(new Action(OnUpdateBalloonClicked));
            }
            catch (Exception ex) { Log.Swallow(ex); }
        };
#endif
        SyncTray();
    }

    void SyncTray()
    {
        if (_miIcons == null) return;
        _miIcons.Text = "隐藏桌面图标" + (S.HideIcons ? "（已开启）" : ""); _miIcons.Checked = S.HideIcons;
        if (_miPin != null) { _miPin.Text = "抽屉常开" + (S.PinOpen ? "（已开启）" : ""); _miPin.Checked = S.PinOpen; }
        if (_miTint != null) { _miTint.Text = "任务栏图标自适应" + (S.TaskbarTint == "auto" ? "（已开启）" : ""); _miTint.Checked = S.TaskbarTint == "auto"; }
        if (_miThumb != null) { _miThumb.Text = "显示图片/视频缩略图" + (S.Thumbnails ? "（已开启）" : ""); _miThumb.Checked = S.Thumbnails; }
        if (_miGame != null) { _miGame.Text = "游戏/影音模式" + (S.GameMode ? "（已开启）" : ""); _miGame.Checked = S.GameMode; }
        _miAuto.Text = "开机自启" + (IsAutostart() ? "（已开启）" : ""); _miAuto.Checked = IsAutostart();
        if (Drawer != null) { try { Drawer.OnGameModeChanged(); } catch (Exception ex) { Log.Swallow(ex); } }
        foreach (System.Collections.Generic.KeyValuePair<string, WF.ToolStripMenuItem> kv in _themeItems)
        {
            kv.Value.Text = ThemeManager.NameOf(kv.Key);
            kv.Value.Checked = string.Equals(S.ThemeId, kv.Key, StringComparison.OrdinalIgnoreCase);
        }
    }

    // v105 batch 3: built-in themes + installed theme packs + import/export/rescan/open folder.
    void RebuildThemeMenu()
    {
        if (_miTheme == null) return;
        _miTheme.DropDownItems.Clear();
        _themeItems.Clear();
        for (int i = 0; i < ThemeManager.BuiltinSpecs.Count; i++)
            AddThemeMenuItem(ThemeManager.BuiltinSpecs[i].Id, ThemeManager.BuiltinSpecs[i].Name);
        List<ThemeSpec> packs = new List<ThemeSpec>(ThemeManager.Installed);
        packs.Sort(delegate (ThemeSpec a, ThemeSpec b) { return string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase); });
        if (packs.Count > 0)
        {
            _miTheme.DropDownItems.Add(new WF.ToolStripSeparator());
            for (int i = 0; i < packs.Count; i++) AddThemeMenuItem(packs[i].Id, packs[i].Name);
        }
        _miTheme.DropDownItems.Add(new WF.ToolStripSeparator());
        WF.ToolStripMenuItem imp = new WF.ToolStripMenuItem("导入主题包…");
        imp.Click += delegate { ImportThemeDialog(); };
        _miTheme.DropDownItems.Add(imp);
        WF.ToolStripMenuItem exp = new WF.ToolStripMenuItem("导出当前主题…");
        exp.Click += delegate { ExportThemeDialog(ThemeManager.CurrentId); };
        _miTheme.DropDownItems.Add(exp);
        WF.ToolStripMenuItem scan = new WF.ToolStripMenuItem("重新扫描主题文件夹");
        scan.Click += delegate { RescanThemes(); };
        _miTheme.DropDownItems.Add(scan);
        WF.ToolStripMenuItem dir = new WF.ToolStripMenuItem("打开主题文件夹");
        dir.Click += delegate { OpenThemesFolder(); };
        _miTheme.DropDownItems.Add(dir);
    }

    void AddThemeMenuItem(string id, string name)
    {
        string tid = id;
        WF.ToolStripMenuItem ti = new WF.ToolStripMenuItem(name);
        ti.Checked = string.Equals(S.ThemeId, id, StringComparison.OrdinalIgnoreCase);
        ti.Click += delegate { SwitchTheme(tid); };
        _miTheme.DropDownItems.Add(ti);
        _themeItems[id] = ti;
    }

    void RescanThemes()
    {
        ThemePacks.LoadInstalled();
        Log.Write("theme rescan n=" + ThemeManager.Installed.Count);
        SyncTray();
        WF.MessageBox.Show("已重新扫描主题文件夹（已装主题 " + ThemeManager.Installed.Count + " 套）。",
            "抽屉主题", WF.MessageBoxButtons.OK, WF.MessageBoxIcon.Information);
    }

    internal void OpenActivityCenterFromTray()
    {
        try
        {
            Drawer.OpenDrawer(false);
            Drawer.OpenActivityCenter();
        }
        catch (Exception ex) { Log.Swallow(ex); }
    }

    internal void OpenThemesFolder()
    {
        try
        {
            string root = ThemePacks.ThemesRoot();
            if (!System.IO.Directory.Exists(root)) System.IO.Directory.CreateDirectory(root);
            ShellOpen.OpenPath(root);
        }
        catch (Exception ex) { Log.Write("theme folder fail " + ex.Message); }
    }

    internal void ImportThemeDialog()
    {
        using (WF.OpenFileDialog dlg = new WF.OpenFileDialog())
        {
            dlg.Title = "导入主题包（.ddtheme）";
            dlg.Filter = "DeskDrawer 主题包 (*.ddtheme;*.zip)|*.ddtheme;*.zip|所有文件 (*.*)|*.*";
            dlg.CheckFileExists = true;
            if (dlg.ShowDialog() != WF.DialogResult.OK) return;
            string err;
            string id = ThemePacks.Import(dlg.FileName, out err);
            if (id == null)
            {
                WF.MessageBox.Show("导入失败：" + (string.IsNullOrEmpty(err) ? "未知错误" : err), "主题包",
                    WF.MessageBoxButtons.OK, WF.MessageBoxIcon.Warning);
                return;
            }
            Log.Write("theme import ui -> " + id);
            SwitchTheme(id);
        }
    }

    void ExportThemeDialog(string id)
    {
        using (WF.SaveFileDialog dlg = new WF.SaveFileDialog())
        {
            dlg.Title = "导出当前主题";
            dlg.Filter = "DeskDrawer 主题包 (*.ddtheme)|*.ddtheme";
            string defaultName = "DeskDrawer-" + ThemeManager.CurrentId + ".ddtheme";
            try
            {
                if (!string.IsNullOrEmpty(S.ShelfPath))
                {
                    string parent = System.IO.Path.GetDirectoryName(S.ShelfPath.TrimEnd('\\'));
                    if (!string.IsNullOrEmpty(parent) && System.IO.Directory.Exists(parent)) dlg.InitialDirectory = parent;
                }
            }
            catch (Exception) { }
            dlg.FileName = defaultName;
            dlg.OverwritePrompt = true;
            if (dlg.ShowDialog() != WF.DialogResult.OK) return;
            string err;
            if (!ThemePacks.Export(id, dlg.FileName, out err))
            {
                WF.MessageBox.Show("导出失败：" + (string.IsNullOrEmpty(err) ? "未知错误" : err), "主题包",
                    WF.MessageBoxButtons.OK, WF.MessageBoxIcon.Warning);
                return;
            }
            Log.Write("theme export ui " + id);
            WF.MessageBox.Show("已导出：" + dlg.FileName, "主题包", WF.MessageBoxButtons.OK, WF.MessageBoxIcon.Information);
        }
    }

    static D.Icon MakeTrayIcon()
    {
        try
        {
            int sz = 16;
            try { sz = Math.Max(16, Math.Min(64, WF.SystemInformation.SmallIconSize.Width)); } catch { }
            D.Icon embedded = AppIcon.LoadAppIcon(sz);
            if (embedded != null) return embedded;
        }
        catch (Exception ex)
        {
            Log.Write("tray icon embed fail " + ex.Message);
        }
        using (D.Bitmap bmp = new D.Bitmap(32, 32))
        {
            using (D.Graphics g = D.Graphics.FromImage(bmp))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.Clear(D.Color.Transparent);
                using (D.SolidBrush bg = new D.SolidBrush(DarkStripRenderer.DC(UiTheme.AccentText)))
                {
                    g.FillRectangle(bg, 5, 8, 22, 16);
                }
                using (D.SolidBrush fg = new D.SolidBrush(DarkStripRenderer.DC(UiTheme.OnAccent)))
                {
                    g.FillEllipse(fg, 12, 14, 8, 4);
                }
            }
            IntPtr h = bmp.GetHicon();
            return D.Icon.FromHandle(h);
        }
    }

    void CreateHotkey()
    {
        try
        {
            HwndSourceParameters p = new HwndSourceParameters("DeskDrawerHotkey");
            p.Width = 0;
            p.Height = 0;
            p.WindowStyle = 0;
            p.ParentWindow = IntPtr.Zero;
            _hotkey = new HwndSource(p);
            _hotkey.AddHook(HotkeyHook);
            Key hkKey; ModifierKeys hkMods;
            string hkBind = S != null ? S.GetShortcut(KeyMap.ToggleDrawer) : KeyMap.DefaultToggleDrawer;
            if (!KeyMap.TryParse(hkBind, out hkKey, out hkMods)) { KeyMap.TryParse(KeyMap.DefaultToggleDrawer, out hkKey, out hkMods); hkBind = KeyMap.DefaultToggleDrawer; }
            if (!W.RegisterHotKey(_hotkey.Handle, 1, WinModsOf(hkMods), (uint)WinVkOf(hkKey)))
            {
                Log.Write("hotkey register failed " + KeyMap.Display(hkBind));
            }
            else Log.Write("hotkey toggle registered " + KeyMap.Display(hkBind));
        }
        catch (Exception ex)
        {
            Log.Write("hotkey " + ex.Message);
        }
    }

    static uint WinModsOf(ModifierKeys m)
    {
        uint r = 0;
        if ((m & ModifierKeys.Alt) != 0) r |= 0x0001;
        if ((m & ModifierKeys.Control) != 0) r |= 0x0002;
        if ((m & ModifierKeys.Shift) != 0) r |= 0x0004;
        if ((m & ModifierKeys.Windows) != 0) r |= 0x0008;
        return r;
    }

    static int WinVkOf(Key k)
    {
        try { return KeyInterop.VirtualKeyFromKey(k); } catch (Exception) { return 0; }
    }

    public bool ApplyToggleHotkey(string binding, out string error)
    {
        error = null;
        string norm;
        if (!KeyMap.TryNormalizeBinding(KeyMap.ToggleDrawer, binding, out norm, out error)) return false;
        Key k; ModifierKeys m;
        if (!KeyMap.TryParse(norm, out k, out m)) { error = "无法解析按键组合"; return false; }
        int vk = WinVkOf(k);
        if (vk == 0) { error = "这个按键不能作为全局热键"; return false; }
        if (_hotkey == null) { error = "全局热键通道尚未就绪"; return false; }
        string old = S != null ? S.GetShortcut(KeyMap.ToggleDrawer) : KeyMap.DefaultToggleDrawer;
        if (string.Equals(old, norm, StringComparison.OrdinalIgnoreCase))
        {
            if (S != null) { S.SetShortcut(KeyMap.ToggleDrawer, norm); S.Save(); }
            if (_miOpen != null) _miOpen.Text = "打开抽屉   " + KeyMap.Display(norm);
            return true;
        }
        try { W.UnregisterHotKey(_hotkey.Handle, 1); } catch (Exception __ex) { Log.Swallow(__ex); }
        if (!W.RegisterHotKey(_hotkey.Handle, 1, WinModsOf(m), (uint)vk))
        {
            Key ok; ModifierKeys om;
            if (KeyMap.TryParse(old, out ok, out om))
            {
                try { W.RegisterHotKey(_hotkey.Handle, 1, WinModsOf(om), (uint)WinVkOf(ok)); } catch (Exception __ex) { Log.Swallow(__ex); }
            }
            error = "这个组合已被其他程序占用，请换一个";
            Log.Write("hotkey toggle change failed " + norm);
            return false;
        }
        if (S != null) { S.SetShortcut(KeyMap.ToggleDrawer, norm); S.Save(); }
        if (_miOpen != null) _miOpen.Text = "打开抽屉   " + KeyMap.Display(norm);
        Log.Write("hotkey toggle -> " + KeyMap.Display(norm));
        return true;
    }

    IntPtr HotkeyHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == 0x0312 && wParam.ToInt32() == 1)
        {
            ToggleDrawer();
            handled = true;
        }
        return IntPtr.Zero;
    }

    void StartOpenListener()
    {
        // 与单实例互斥体同口径：带 DESKDRAWER_MUTEX_SUFFIX 时用独立事件名（QA/基准与常驻实例互不干扰）
        string __openName = "DeskDrawer_Open";
        string __sfx = Environment.GetEnvironmentVariable("DESKDRAWER_MUTEX_SUFFIX");
        if (!string.IsNullOrEmpty(__sfx)) __openName = "DeskDrawer_Open_" + __sfx;
        try
        {
            _openEvent = new EventWaitHandle(false, EventResetMode.AutoReset, __openName);
        }
        catch (Exception __ex)
        {
            // 事件创建失败只影响「再次启动唤起」能力，不阻塞主流程
            Log.Write("open listener skip " + __ex.GetType().Name + ": " + __ex.Message);
            return;
        }
        Thread t = new Thread(delegate()
        {
            while (true)
            {
                _openEvent.WaitOne();
                try
                {
                    Application.Current.Dispatcher.BeginInvoke(new Action(delegate { OpenDrawer(); }));
                }
                catch (Exception __ex) { Log.Swallow(__ex); }
            }
        });
        t.IsBackground = true;
        t.Start();
    }

    public static string ExePath
    {
        get
        {
            try { return Process.GetCurrentProcess().MainModule.FileName; }
            catch { return Application.ResourceAssembly.Location; }
        }
    }

    public static bool IsAutostart()
    {
        return Autostart.IsEnabled();
    }

    public static void SetAutostart(bool on)
    {
        Autostart.Set(on);
    }

#if DESKDRAWER_PUBLIC
    void OnUpdateBalloonClicked()
    {
        try
        {
            OpenDrawer();
            if (Drawer != null) Drawer.OpenSettingsCenterAbout();
            Log.Write("update balloon click");
        }
        catch (Exception ex) { Log.Swallow(ex); }
    }

    void OnUpdateNotify(string title, string text)
    {
        try
        {
            System.Windows.Application cur = System.Windows.Application.Current;
            if (cur == null) return;
            cur.Dispatcher.BeginInvoke(new Action(delegate
            {
                try
                {
                    if (_tray == null) return;
                    _tray.ShowBalloonTip(8000, title, text, WF.ToolTipIcon.Info);
                    Log.Write("update balloon " + title);
                }
                catch (Exception ex) { Log.Swallow(ex); }
            }));
        }
        catch (Exception ex) { Log.Swallow(ex); }
    }

    void OnUpdateApplyRequested()
    {
        try
        {
            System.Windows.Application cur = System.Windows.Application.Current;
            if (cur == null) return;
            cur.Dispatcher.BeginInvoke(new Action(delegate
            {
                try
                {
                    Log.Write("update apply -> quit");
                    Quit();
                }
                catch (Exception ex) { Log.Swallow(ex); }
            }));
        }
        catch (Exception ex) { Log.Swallow(ex); }
    }
#endif
}
