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


static class W
{
    public delegate bool EnumProc(IntPtr hWnd, IntPtr lParam);
    public delegate IntPtr LowProc(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern IntPtr SetWindowsHookEx(int idHook, LowProc lpfn, IntPtr hMod, uint dwThreadId);
    [DllImport("user32.dll")]
    public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr GetModuleHandle(string lpModuleName);

    [DllImport("user32.dll")]
    public static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")]
    public static extern bool EnumChildWindows(IntPtr parent, EnumProc cb, IntPtr lParam);
    [DllImport("user32.dll")]
    public static extern IntPtr WindowFromPoint(POINT pt);
    [DllImport("user32.dll")]
    public static extern IntPtr GetAncestor(IntPtr hWnd, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetClassName(IntPtr hWnd, StringBuilder sb, int max);
    [DllImport("user32.dll")]
    public static extern bool ShowWindow(IntPtr hWnd, int cmd);
    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")]
    public static extern int GetWindowLong(IntPtr hWnd, int nIndex);
    [DllImport("user32.dll")]
    public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
    [DllImport("user32.dll")]
    public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint mods, uint vk);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr FindWindow(string cls, string title);
    [DllImport("user32.dll")]
    public static extern bool EnumWindows(EnumProc cb, IntPtr lParam);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetWindowText(IntPtr hWnd, StringBuilder sb, int max);

    // 按类名 + 标题片段找窗口（Rainmeter 皮肤窗口标题是完整 ini 路径，无法用 FindWindow 精确匹配）
    public static IntPtr FindWindowLike(string cls, string titlePart)
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows(delegate(IntPtr h, IntPtr l)
        {
            StringBuilder c = new StringBuilder(256);
            GetClassName(h, c, 256);
            if (!string.Equals(c.ToString(), cls, StringComparison.OrdinalIgnoreCase)) return true;
            StringBuilder t = new StringBuilder(1024);
            GetWindowText(h, t, 1024);
            if (t.ToString().IndexOf(titlePart, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                found = h;
                return false;
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    // 收集所有指定类名的可见窗口（用于 Rainmeter 皮肤层：不限定具体皮肤名）

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(IntPtr hWnd, out RECT r);
    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]
    public static extern int GetSystemMetrics(int index);

    [StructLayout(LayoutKind.Sequential)]
    public struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    [DllImport("user32.dll")]
    public static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint flags);
    [DllImport("user32.dll")]
    public static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO mi);

    // 窗口所在显示器的物理矩形。GetMonitorInfo 永远给物理像素，不受本进程 DPI 感知状态影响，
    // 所以可以拿它和 GetWindowRect 的结果直接比，用来发现「窗口跑到屏幕外」。
    public static bool GetMonitorRect(IntPtr hWnd, out RECT r)
    {
        r = new RECT();
        try
        {
            IntPtr mon = MonitorFromWindow(hWnd, 2);   // MONITOR_DEFAULTTONEAREST
            if (mon == IntPtr.Zero) return false;
            MONITORINFO mi = new MONITORINFO();
            mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
            if (!GetMonitorInfo(mon, ref mi)) return false;
            r = mi.rcMonitor;
            return r.Right > r.Left && r.Bottom > r.Top;
        }
        catch { return false; }
    }

    // v103: 窗口所在显示器的工作区矩形（AppBar 扣除我们预留的那条之后的系统工作区）

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wParam, string lParam, uint flags, uint timeout, out IntPtr result);

    // 通知系统「主题类设置变了」——开始菜单/任务栏会立刻重绘
    public static void BroadcastSettingChange(string area)
    {
        IntPtr res;
        SendMessageTimeout(new IntPtr(0xffff), 0x001A, IntPtr.Zero, area, 0x0002, 1500, out res);
    }

    // 全屏白名单钩子：返回 true 表示「这个窗口即使铺满屏幕，也不算要抽屉让位的全屏」
    public static Func<IntPtr, bool> FullscreenExempt;

    // 前台窗口是否铺满整个屏幕（打游戏/全屏视频）。忽略桌面、任务栏和本程序自己的窗口。
    public static bool IsForegroundFullscreen(Window self)
    {
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero) return false;
        if (self != null)
        {
            try
            {
                IntPtr mine = new System.Windows.Interop.WindowInteropHelper(self).Handle;
                if (fg == mine) return false;
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
        }
        StringBuilder c = new StringBuilder(256);
        GetClassName(fg, c, 256);
        string cls = c.ToString();
        if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" || cls == "Windows.UI.Core.CoreWindow") return false;
        RECT r;
        if (!GetWindowRect(fg, out r)) return false;
        int sw = GetSystemMetrics(0);
        int sh = GetSystemMetrics(1);
        int w = r.Right - r.Left;
        int h = r.Bottom - r.Top;
        bool full = w >= sw - 2 && h >= sh - 2 && r.Left <= 1 && r.Top <= 1;
        if (!full) return false;
        Func<IntPtr, bool> exempt = FullscreenExempt;
        if (exempt != null)
        {
            try { if (exempt(fg)) return false; }
            catch (Exception __ex) { Log.Swallow(__ex); }
        }
        return true;
    }

    // —— 智能全屏：只有「独占全屏（D3D）」才让位，普通最大化窗口不动 ——
    [StructLayout(LayoutKind.Sequential)]
    public struct POINT { public int x; public int y; }

    [DllImport("user32.dll")]
    public static extern bool GetCursorPos(out POINT p);

    [DllImport("shell32.dll")]
    static extern int SHQueryUserNotificationState(out int state);

    // 3 = QUNS_RUNNING_D3D_FULL_SCREEN（真·独占全屏游戏之类）
    public static bool IsExclusiveFullscreen()
    {
        try
        {
            int st;
            if (SHQueryUserNotificationState(out st) != 0) return false;
            return st == 3;
        }
        catch { return false; }
    }

    [DllImport("user32.dll")]
    public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")]
    public static extern IntPtr SetFocus(IntPtr hWnd);
    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out int pid);
    [DllImport("kernel32.dll")]
    public static extern uint GetCurrentThreadId();
    [DllImport("psapi.dll")]
    public static extern bool EmptyWorkingSet(IntPtr hProcess);
    [DllImport("user32.dll")]
    public static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool attach);
    [DllImport("user32.dll")]
    public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr SHGetFileInfo(string path, uint attr, ref SHFILEINFO info, uint cb, uint flags);
    [DllImport("user32.dll")]
    public static extern bool DestroyIcon(IntPtr icon);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr ExtractIcon(IntPtr hInst, string lpszExeFileName, int nIconIndex);
    // v137-hoverfix: 高分辨率图标（悬停放大 / 125% 缩放下保持清晰）
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern uint PrivateExtractIcons(string szFileName, int nIconIndex, int cxIcon, int cyIcon, IntPtr[] phicon, uint[] piconid, uint nIcons, uint flags);
    [DllImport("shell32.dll")]
    public static extern int SHGetImageList(int iImageList, ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out IImageList ppv);

    [ComImport]
    [Guid("46EB5926-582E-4017-9FDF-E8998DAA0950")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IImageList
    {
        [PreserveSig] int Add(IntPtr hbmImage, IntPtr hbmMask, out int pi);
        [PreserveSig] int ReplaceIcon(int i, IntPtr hicon, out int pi);
        [PreserveSig] int SetOverlayImage(int iImage, int iOverlay);
        [PreserveSig] int Replace(int i, IntPtr hbmImage, IntPtr hbmMask);
        [PreserveSig] int AddMasked(IntPtr hbmImage, uint crMask, out int pi);
        [PreserveSig] int Draw(IntPtr pimldp);
        [PreserveSig] int Remove(int i);
        [PreserveSig] int GetIcon(int i, int flags, out IntPtr picon);
    }
    [DllImport("gdi32.dll")]
    public static extern bool DeleteObject(IntPtr hObject);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    public static extern int SHParseDisplayName(string name, IntPtr pbc, out IntPtr ppidl, uint sfgaoIn, out uint psfgaoOut);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr SHGetFileInfo(IntPtr pidl, uint attr, ref SHFILEINFO info, uint cb, uint flags);
    [DllImport("ole32.dll")]
    public static extern void CoTaskMemFree(IntPtr p);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct SHFILEOPSTRUCT
    {
        public IntPtr hwnd;
        public uint wFunc;
        public IntPtr pFrom;
        public IntPtr pTo;
        public ushort fFlags;
        public bool fAnyOperationsAborted;
        public IntPtr hNameMappings;
        public IntPtr lpszProgressTitle;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    public static extern int SHFileOperation(ref SHFILEOPSTRUCT op);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    public static extern bool SHObjectProperties(IntPtr hwnd, uint shopObjectType, string objectName, string propertyPageName);

    public static bool Recycle(string path)
    {
        IntPtr from = IntPtr.Zero;
        try
        {
            SHFILEOPSTRUCT op = new SHFILEOPSTRUCT();
            op.wFunc = 3; // FO_DELETE
            op.pFrom = from = Marshal.StringToHGlobalUni(path + "\0\0");
            op.fFlags = 0x40 | 0x10 | 0x04 | 0x400; // ALLOWUNDO | NOCONFIRMATION | SILENT | NOERRORUI
            return SHFileOperation(ref op) == 0;
        }
        catch
        {
            return false;
        }
        finally
        {
            if (from != IntPtr.Zero) Marshal.FreeHGlobal(from);
        }
    }

    public struct SHQUERYRBINFO
    {
        public int cbSize;
        public long i64Size;
        public long i64NumItems;
    }

    /// <summary>v75: 从回收站还原指定路径（按原始路径匹配），返回还原数量</summary>
    public static int RestoreFromBin(List<string> paths)
    {
        if (paths == null || paths.Count == 0) return 0;
        List<string> want = new List<string>();
        foreach (string x in paths)
            if (!string.IsNullOrEmpty(x) && !want.Contains(x, StringComparer.OrdinalIgnoreCase)) want.Add(x);
        int n = 0;

        // ① 首选：按 $I 元数据把 $R 数据文件/目录同步搬回原路径（可立即验证）
        foreach (string w in want)
        {
            try
            {
                if (System.IO.File.Exists(w) || System.IO.Directory.Exists(w)) { n++; continue; }
                string root = System.IO.Path.Combine(System.IO.Path.GetPathRoot(w) ?? "C:\\", "$Recycle.Bin");
                if (!System.IO.Directory.Exists(root)) continue;
                bool ok = false;
                string[] sids;
                try { sids = System.IO.Directory.GetDirectories(root); }
                catch (Exception ex) { Log.Write("restore bin root fail " + ex.GetType().Name); continue; }
                Array.Sort(sids, delegate (string x, string y) { return x.Length - y.Length; });
                foreach (string sd in sids)
                {
                    if (ok) break;
                    string[] infos;
                    try { infos = System.IO.Directory.GetFiles(sd, "$I*"); }
                    catch (Exception ex) { Log.Write("restore bin skip " + sd + " (" + ex.GetType().Name + ")"); continue; }
                    for (int i = 0; i < infos.Length && !ok; i++)
                    {
                        string orig = ReadRecycleInfoPath(infos[i]);
                        if (orig == null || !string.Equals(orig.Trim(), w.Trim(), StringComparison.OrdinalIgnoreCase)) continue;
                        string data = System.IO.Path.Combine(sd, "$R" + System.IO.Path.GetFileName(infos[i]).Substring(2));
                        bool isDir = System.IO.Directory.Exists(data);
                        if (!isDir && !System.IO.File.Exists(data)) continue;
                        string dir = System.IO.Path.GetDirectoryName(w);
                        if (!string.IsNullOrEmpty(dir) && !System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                        if (isDir) System.IO.Directory.Move(data, w);
                        else System.IO.File.Move(data, w);
                        try { System.IO.File.Delete(infos[i]); } catch (Exception __ex) { Log.Swallow(__ex); }
                        Log.Write("restore bin move " + data + " -> " + w);
                        ok = true;
                    }
                }
                if (ok) n++;
            }
            catch (Exception ex) { Log.Write("restore bin move fail " + ex.GetType().Name + ": " + ex.Message); }
        }

        // ② 兜底：$I 缺失时用 Shell 的「还原」动词（异步，最后轮询确认）
        if (n < want.Count)
        {
            object shell = null;
            try
            {
                Type st = Type.GetTypeFromProgID("Shell.Application");
                if (st != null)
                {
                    shell = Activator.CreateInstance(st);
                    object bin = st.InvokeMember("Namespace", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { 10 });
                    object items = bin == null ? null : bin.GetType().InvokeMember("Items", System.Reflection.BindingFlags.InvokeMethod, null, bin, null);
                    if (items != null)
                    {
                        int count = Convert.ToInt32(items.GetType().InvokeMember("Count", System.Reflection.BindingFlags.GetProperty, null, items, null));
                        for (int i = 0; i < count; i++)
                        {
                            object it = items.GetType().InvokeMember("Item", System.Reflection.BindingFlags.InvokeMethod, null, items, new object[] { i });
                            if (it == null) continue;
                            string nm = null, from = null;
                            try { nm = it.GetType().InvokeMember("Name", System.Reflection.BindingFlags.GetProperty, null, it, null) as string; } catch (Exception __ex) { Log.Swallow(__ex); }
                            try { from = it.GetType().InvokeMember("ExtendedProperty", System.Reflection.BindingFlags.InvokeMethod, null, it, new object[] { "System.Recycle.DeletedFrom" }) as string; } catch (Exception __ex) { Log.Swallow(__ex); }
                            if (string.IsNullOrEmpty(nm)) continue;
                            bool hit = false;
                            foreach (string w in want)
                            {
                                if (System.IO.File.Exists(w) || System.IO.Directory.Exists(w)) continue;
                                if (!string.Equals(nm, System.IO.Path.GetFileName(w), StringComparison.OrdinalIgnoreCase)) continue;
                                string wd = System.IO.Path.GetDirectoryName(w) ?? "";
                                if (!string.IsNullOrEmpty(from) && !string.Equals(from.TrimEnd('\\'), wd.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) continue;
                                hit = true; break;
                            }
                            if (!hit) continue;
                            try
                            {
                                it.GetType().InvokeMember("InvokeVerb", System.Reflection.BindingFlags.InvokeMethod, null, it, new object[] { "还原(&E)" });
                                Log.Write("restore bin verb " + nm + " from=" + (from ?? "?"));
                            }
                            catch (Exception ex) { Log.Write("restore bin verb fail " + ex.GetType().Name); }
                        }
                    }
                }
            }
            catch (Exception ex) { Log.Write("restore bin fail " + ex.GetType().Name + ": " + ex.Message); }
            finally
            {
                if (shell != null) { try { System.Runtime.InteropServices.Marshal.ReleaseComObject(shell); } catch (Exception __ex) { Log.Swallow(__ex); } }
            }
            for (int k = 0; k < 20; k++)
            {
                bool pending = false;
                foreach (string w in want) if (!System.IO.File.Exists(w) && !System.IO.Directory.Exists(w)) { pending = true; break; }
                if (!pending) break;
                System.Threading.Thread.Sleep(150);
            }
            n = 0;
            foreach (string w in want) if (System.IO.File.Exists(w) || System.IO.Directory.Exists(w)) n++;
        }

        Log.Write("restore bin n=" + n + " want=" + want.Count);
        return n;
    }

    /// <summary>读取回收站 $I 元数据里的原始完整路径（v1/v2 格式都兼容）</summary>
    public static string ReadRecycleInfoPath(string infoFile)
    {
        try
        {
            return Core.ParseRecycleInfo(System.IO.File.ReadAllBytes(infoFile));
        }
        catch { return null; }
}

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    public static extern int SHQueryRecycleBin(string pszRootPath, ref SHQUERYRBINFO pSHQueryRBInfo);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    public static extern int SHEmptyRecycleBin(IntPtr hwnd, string pszRootPath, uint dwFlags);

    /// <summary>回收站里有几项；查不到返回 -1</summary>
    public static int BinCount()
    {
        try
        {
            SHQUERYRBINFO info = new SHQUERYRBINFO();
            info.cbSize = Marshal.SizeOf(typeof(SHQUERYRBINFO));
            if (SHQueryRecycleBin(null, ref info) != 0) return -1;
            if (info.i64NumItems < 0) return -1;
            if (info.i64NumItems > int.MaxValue) return int.MaxValue;
            return (int)info.i64NumItems;
        }
        catch { return -1; }
    }

    /// <summary>回收站图标分档：按里面的项数切 HKCU 的 DefaultIcon（v28）</summary>
    public static class BinIcon
    {
        public const string ShellPath = "shell:::{645FF040-5081-101B-9F08-00AA002F954E}";
        const string ClsidKey =
            @"Software\Microsoft\Windows\CurrentVersion\Explorer\CLSID\{645FF040-5081-101B-9F08-00AA002F954E}\DefaultIcon";

        static int _tier = -2;   // -2 = 还没算过

        /// <summary>项数 → 档位 0..3</summary>
        public static int Tier(int n)
        {
            if (n <= 0) return 0;
            if (n <= 5) return 1;
            if (n <= 20) return 2;
            return 3;
        }

        /// <summary>档位对应的 DefaultIcon 值</summary>
        public static string Value(int tier)
        {
            string sys = Environment.ExpandEnvironmentVariables(@"%SystemRoot%\System32\imageres.dll");
            if (tier <= 0) return sys + ",-55";      // 空桶（系统原图）
            if (tier >= 3) return sys + ",-54";      // 满桶（系统原图）
            string ico = System.IO.Path.Combine(
                Core.AppLocalDir(),
                @"icons\bin-t" + tier + ".ico");
            return ico + ",0";
        }

        /// <summary>按当前回收站项数刷新图标；档位真的变了才写注册表。返回是否变动</summary>
        public static bool Sync(int n)
        {
            int tier = Tier(n);
            string want = Value(tier);
            string cur = "";
            try
            {
                using (RegistryKey rk = Registry.CurrentUser.OpenSubKey(ClsidKey))
                {
                    if (rk != null) cur = rk.GetValue("", "") as string;
                }
                if (!string.IsNullOrEmpty(cur)) cur = Environment.ExpandEnvironmentVariables(cur);
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
            if (string.Equals(cur, want, StringComparison.OrdinalIgnoreCase))
            {
                _tier = tier;
                return false;
            }
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(ClsidKey))
                {
                    if (k != null) k.SetValue("", want, RegistryValueKind.String);
                }
                W.SHChangeNotify(0x08000000, 0x1000, IntPtr.Zero, IntPtr.Zero);   // SHCNE_ASSOCCHANGED
                _tier = tier;
                Log.Write("bin icon tier=" + tier + " n=" + n + " -> " + want + " (was " + cur + ")");
                return true;
            }
            catch (Exception ex)
            {
                Log.Write("bin icon failed: " + ex.Message);
                return false;
            }
        }
    }

    /// <summary>清空回收站（不弹系统框、不响）</summary>
    public static bool EmptyBin()
    {
        try { return SHEmptyRecycleBin(IntPtr.Zero, null, 0x1 | 0x2 | 0x4) == 0; }
        catch { return false; }
    }

    [DllImport("shell32.dll")]
    public static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);

    // ── v98：原生「选择文件夹」对话框（与资源管理器同一套） ──
    [ComImport, Guid("42f85136-db7e-439c-85f1-e4075d135fc8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IFileDialog
    {
        [PreserveSig] int Show(IntPtr hwndOwner);
        void SetFileTypes(uint cFileTypes, IntPtr rgFilterSpec);
        void SetFileTypeIndex(uint iFileType);
        void GetFileTypeIndex(out uint piFileType);
        void Advise(IntPtr pfde, out uint pdwCookie);
        void Unadvise(uint dwCookie);
        void SetOptions(uint fos);
        void GetOptions(out uint pfos);
        void SetDefaultFolder([MarshalAs(UnmanagedType.Interface)] IShellItem psi);
        void SetFolder([MarshalAs(UnmanagedType.Interface)] IShellItem psi);
        void GetFolder(out IntPtr ppsi);
        void GetCurrentSelection(out IntPtr ppsi);
        void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string pszName);
        void GetFileName(out IntPtr pszName);
        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string pszTitle);
        void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string pszText);
        void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string pszLabel);
        void GetResult(out IntPtr ppsi);
        void AddPlace(IntPtr psi, int fdap);
        void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string pszDefaultExtension);
        void Close([MarshalAs(UnmanagedType.Error)] int hr);
        void SetClientGuid(ref Guid guid);
        void ClearClientData();
        void SetFilter(IntPtr pFilter);
    }

    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IShellItem
    {
        void BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv);
        void GetParent(out IntPtr ppsi);
        void GetDisplayName(uint sigdnName, out IntPtr ppszName);
        void GetAttributes(uint sfgaoMask, out uint psfgaoAttribs);
        void Compare(IntPtr psi, uint hint, out int piOrder);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    public static extern void SHCreateItemFromParsingName(
        [MarshalAs(UnmanagedType.LPWStr)] string pszPath,
        IntPtr pbc,
        [MarshalAs(UnmanagedType.LPStruct)] Guid riid,
        out IShellItem ppv);

    /// <summary>原生「选择文件夹」；取消返回 null。owner 传窗口句柄。</summary>
    public static string PickFolder(IntPtr owner, string title, string initial)
    {
        try
        {
            Type t = Type.GetTypeFromCLSID(new Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7"));
            IFileDialog dlg = (IFileDialog)Activator.CreateInstance(t);
            uint fos = 0x20 | 0x40 | 0x800;          // PICKFOLDERS | FORCEFILESYSTEM | PATHMUSTEXIST
            dlg.SetOptions(fos);
            if (!string.IsNullOrEmpty(title)) dlg.SetTitle(title);
            if (!string.IsNullOrEmpty(initial) && Directory.Exists(initial))
            {
                try
                {
                    IShellItem start;
                    SHCreateItemFromParsingName(initial, IntPtr.Zero, typeof(IShellItem).GUID, out start);
                    if (start != null)
                    {
                        dlg.SetFolder(start);
                        Marshal.ReleaseComObject(start);
                    }
                }
                catch (Exception __ex) { Log.Swallow(__ex); }
            }
            dlg.SetOkButtonLabel("移到这里");
            int hr = dlg.Show(owner);
            Log.Write("pickfolder show hr=0x" + hr.ToString("X8"));
            if (hr != 0) return null;
            IntPtr pi;
            dlg.GetResult(out pi);
            if (pi == IntPtr.Zero) return null;
            IShellItem item = (IShellItem)Marshal.GetObjectForIUnknown(pi);
            IntPtr psz;
            item.GetDisplayName(0x80058000, out psz);   // SIGDN_FILESYSPATH
            string path = psz == IntPtr.Zero ? null : Marshal.PtrToStringUni(psz);
            if (psz != IntPtr.Zero) Marshal.FreeCoTaskMem(psz);
            Marshal.Release(pi);
            Log.Write("pickfolder -> " + (path == null ? "(null)" : path));
            return path;
        }
        catch (Exception ex)
        {
            Log.Write("pickfolder fail " + ex.GetType().Name + " " + ex.Message);
            return null;
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct SHFILEINFO
    {
        public IntPtr hIcon;
        public int iIcon;
        public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string szTypeName;
    }

    public static IntPtr FindChild(string cls)
    {
        IntPtr found = IntPtr.Zero;
        EnumChildWindows(GetShellWindow(), delegate(IntPtr h, IntPtr l)
        {
            StringBuilder sb = new StringBuilder(256);
            GetClassName(h, sb, sb.Capacity);
            if (sb.ToString() == cls)
            {
                found = h;
                return false;
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }
}
