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


static class Program
{
    static void Boot(string s)
    {
        try
        {
            System.IO.File.AppendAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "dd-boot.txt"),
                DateTime.Now.ToString("HH:mm:ss.fff") + "  " + s + Environment.NewLine);
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

    [STAThread]
    public static void Main(string[] args)
    {
        Boot("enter");
            Autostart.LaunchFlag = false;
            for (int ai = 0; ai < args.Length; ai++)
                if (string.Equals(args[ai], Autostart.TaskArg, StringComparison.OrdinalIgnoreCase)) Autostart.LaunchFlag = true;
            int applyIdx = UpdateApplier.IndexOfFlag(args);
            if (applyIdx >= 0)
            {
                int rcApply = UpdateApplier.Run(args);
                Environment.Exit(rcApply);
                return;
            }
            for (int ai = 0; ai < args.Length; ai++)
            {
                if (string.Equals(args[ai], "--selftest", StringComparison.OrdinalIgnoreCase))
                {
                    int rcSelftest = SelfTest.Run(args);
                    Environment.Exit(rcSelftest);
                    return;
                }
            }
            for (int ai = 0; ai < args.Length; ai++)
            {
                if (string.Equals(args[ai], "--proptest", StringComparison.OrdinalIgnoreCase))
                {
                    int rcProptest = PropTest.RunCli(args);
                    Environment.Exit(rcProptest);
                    return;
                }
            }
            try { Log.Write("build " + Core.BuildTag); } catch (Exception __ex) { Log.Swallow(__ex); }
    try { Log.Diag("boot", "build=" + Core.BuildTag + "\r\npid=" + Process.GetCurrentProcess().Id + "\r\n" + "screen=" + SystemParameters.PrimaryScreenWidth + "x" + SystemParameters.PrimaryScreenHeight + "\r\n" + "workarea=" + SystemParameters.WorkArea.Width + "x" + SystemParameters.WorkArea.Height + "\r\n" + "settings=" + Settings.Dir); } catch (Exception __ex) { Log.Swallow(__ex); }
        // 洗掉从父进程（例如 DSH 会话）继承来的 ELECTRON_RUN_AS_NODE。
        // 否则本进程启动的每个 Electron 应用都会被当成 Node 跑、静默秒退。
        try
        {
            if (Environment.GetEnvironmentVariable("ELECTRON_RUN_AS_NODE") != null)
            {
                Environment.SetEnvironmentVariable("ELECTRON_RUN_AS_NODE", null);
                Log.Write("env cleared ELECTRON_RUN_AS_NODE");
            }
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        bool created;
        string mutexName = "DeskDrawer_SingleInstance";
        try
        {
            string ms = Environment.GetEnvironmentVariable("DESKDRAWER_MUTEX_SUFFIX");
            if (!string.IsNullOrEmpty(ms)) mutexName += "_" + ms;
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        using (Mutex mutex = new Mutex(true, mutexName, out created))
        {
            if (!created)
            {
                try
                {
                    using (EventWaitHandle ev = EventWaitHandle.OpenExisting("DeskDrawer_Open"))
                    {
                        ev.Set();
                    }
                }
                catch (Exception __ex) { Log.Swallow(__ex); }
                Boot("already running");
                return;
            }
            Application app = new Application();
            app.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e)
            {
                try
                {
                    Log.Write("fatal " + e.Exception.GetType().Name + ": " + e.Exception.Message);
                    Log.Write("fatal stack " + Log.Flat(e.Exception.StackTrace));
                    Log.CrashDump(e.Exception);
                    Exception ie = e.Exception.InnerException;
                    for (int gi = 0; ie != null && gi < 3; gi++)
                    {
                        Log.Write("fatal inner " + ie.GetType().Name + ": " + ie.Message + " @ " + Log.Flat(ie.StackTrace));
                        ie = ie.InnerException;
                    }
                }
                catch (Exception __ex) { Log.Swallow(__ex); }
                e.Handled = true;   // v60 兜底：记完日志继续运行，避免整块崩溃「抽屉消失」
            };
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                {
                    Exception ex2 = e.ExceptionObject as Exception;
                    Log.Write("fatal domain " + (ex2 == null ? e.ExceptionObject.ToString() : ex2.GetType().Name + ": " + ex2.Message));
                    if (ex2 != null) Log.Write("fatal domain stack " + Log.Flat(ex2.StackTrace));
                    if (ex2 != null) Log.CrashDump(ex2);
                }
            };
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            try
            {
                DeskApp core = new DeskApp();
                Boot("core created");
                core.Start();
                Boot("core started");
            }
            catch (Exception ex)
            {
                Boot("fatal " + ex.ToString());
                Log.Write("fatal " + ex);
                System.Windows.MessageBox.Show("DeskDrawer 启动失败:\n" + ex.Message, "DeskDrawer");
                return;
            }
            Boot("run");
            app.Run();
            Boot("run exit");
            GC.KeepAlive(mutex);
        }
    }
}
