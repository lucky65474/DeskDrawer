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


static class Log
{
    public static string Flat(string stack)
    {
        if (string.IsNullOrEmpty(stack)) return "(null)";
        return stack.Replace("\r", " ").Replace("\n", " | ");
    }

    /// <summary>v61: 崩溃时把完整异常写到 %APPDATA%\DeskDrawer\crash-*.txt，供事后定位</summary>
    public static void CrashDump(Exception ex)
    {
        try
        {
            if (ex == null) return;
            Directory.CreateDirectory(AppPaths.Dir);
            string f = Path.Combine(AppPaths.Dir, "crash-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt");
            File.WriteAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\r\n" + ex.ToString() + "\r\n");
            Write("crash dump -> " + f);
        }
        catch { }
    }

    // v77.3 (P4): 诊断快照。仅在 `DESKDRAWER_DIAG=1` 时落盘，写 %APPDATA%\DeskDrawer\diag\<ts>-<name>.txt，最多保留 40 份。
    public static readonly bool DiagEnabled = Environment.GetEnvironmentVariable("DESKDRAWER_DIAG") == "1";

    // 诊断落盘目录：按「LOCALAPPDATA → APPDATA → TEMP → exe 同目录」顺序挑第一个可写的位置。
    // （受限进程里 APPDATA 常被拒写，所以要探测而不是写死，v77.6b）
    static string _diagDir;
    public static string DiagDir
    {
        get
        {
            if (_diagDir != null) return _diagDir;
            string lp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string ad = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string[] cands = new string[]
            {
                Path.Combine(lp, "DeskDrawer", "diag"),
                Path.Combine(ad, "DeskDrawer", "diag"),
                Path.Combine(Path.GetTempPath(), "DeskDrawer-diag"),
                Path.Combine(Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location) ?? "C:\\", "diag")
            };
            foreach (string c in cands)
            {
                try
                {
                    Directory.CreateDirectory(c);
                    string probe = Path.Combine(c, ".w");
                    File.WriteAllText(probe, "1");
                    File.Delete(probe);
                    _diagDir = c;
                    Write("diag dir -> " + c);
                    return c;
                }
                catch (Exception) { }
            }
            _diagDir = Path.GetTempPath();
            Write("diag dir fallback temp");
            return _diagDir;
        }
    }

    public static void Diag(string name, string body)
    {
        if (!DiagEnabled) return;
        string dir = DiagDir;
        try
        {
            Directory.CreateDirectory(dir);
            string f = Path.Combine(dir, DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + "-" + name + ".txt");
            File.WriteAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + name + "\r\n" + (body ?? "") + "\r\n");
            string[] files = Directory.GetFiles(dir, "*.txt");
            if (files.Length > 40)
            {
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < files.Length - 40; i++) { try { File.Delete(files[i]); } catch (Exception) { } }
            }
        }
        catch (Exception ex) { Swallow(ex); }
    }

    public static void Write(string s)
    {
        try
        {
            string logDir = AppPaths.Dir;
            string lov = Environment.GetEnvironmentVariable("DESKDRAWER_LOG_DIR");
            if (!string.IsNullOrEmpty(lov)) logDir = lov;
            Directory.CreateDirectory(logDir);
            string path = Path.Combine(logDir, "log.txt");
            try
            {
                FileInfo fi = new FileInfo(path);
                if (fi.Exists && fi.Length > 2 * 1024 * 1024)
                {
                    string bak1 = Path.Combine(logDir, "log.1.txt");
                    string bak2 = Path.Combine(logDir, "log.2.txt");
                    try { if (File.Exists(bak2)) File.Delete(bak2); } catch { }
                    try { if (File.Exists(bak1)) File.Move(bak1, bak2); } catch { }
                    File.Move(path, bak1);
                }
            }
            catch { }
            File.AppendAllText(path,
                DateTime.Now.ToString("HH:mm:ss") + "  " + s + Environment.NewLine);
        }
        catch (Exception ex)
        {
            try
            {
                File.AppendAllText(Path.Combine(Path.GetTempPath(), "dd-log.txt"),
                    DateTime.Now.ToString("HH:mm:ss.fff") + "  [fallback] " + s + "  <<" + ex.GetType().Name + ": " + ex.Message + ">>" + Environment.NewLine);
            }
            catch { }
        }
    }

    // v76.3: 空 catch 统一收口。按「调用点类型.方法名」去重，同一处最多记 5 次，避免热路径刷爆日志。
    static readonly Dictionary<string, int> _swallowSeen = new Dictionary<string, int>();
    static readonly object _swallowLock = new object();

    public static void Swallow(Exception ex)
    {
        string where = "?";
        try
        {
            StackTrace st = new StackTrace(1, false);
            if (st.FrameCount > 0)
            {
                System.Reflection.MethodBase mb = st.GetFrame(0).GetMethod();
                if (mb != null && mb.DeclaringType != null)
                    where = mb.DeclaringType.Name + "." + mb.Name;
            }
        }
        catch (Exception) { }
        string msg = ex == null ? "(null)" : ex.GetType().Name + ": " + ex.Message;
        int n;
        lock (_swallowLock)
        {
            int c;
            _swallowSeen.TryGetValue(where, out c);
            c++;
            _swallowSeen[where] = c;
            n = c;
        }
        if (n <= 5) Write("swallow " + where + " <<" + msg + ">>");
        else if (n == 6) Write("swallow " + where + " ... 后续同类异常不再记录");
    }
}
