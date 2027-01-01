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


static class Icons
{
    static Dictionary<string, BitmapSource> _cache = new Dictionary<string, BitmapSource>();
    // v137-hoverfix: 高分辨率图标缓存（键含尺寸）
    static Dictionary<string, BitmapSource> _hiCache = new Dictionary<string, BitmapSource>();
    // v119：预热线程与 UI 线程会同时读写 _cache，统一走这把锁
    static readonly object _sync = new object();
    // v119：Shell 图标查询在进程内串行，避免并行预热时个别类型偶发返回空图标
    static readonly object _shellSync = new object();

    public static BitmapSource Get(string path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        string ext = "";
        try { ext = Path.GetExtension(path); } catch (Exception __ex) { Log.Swallow(__ex); }
        bool perPath = ext.Equals(".exe", StringComparison.OrdinalIgnoreCase) ||
            ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase) ||
            ext.Equals(".ico", StringComparison.OrdinalIgnoreCase) ||
            ext.Equals(".url", StringComparison.OrdinalIgnoreCase) ||
            ext.Length == 0;
        string key = perPath ? path : ext.ToLowerInvariant();
        BitmapSource bs;
        lock (_sync)
        {
            if (_cache.TryGetValue(key, out bs)) return bs;
        }
        IntPtr linkIcon = IntPtr.Zero;
        try { linkIcon = LinkIcon(path, ext); }
        catch (Exception __ex) { Log.Swallow(__ex); }
        if (linkIcon != IntPtr.Zero)
        {
            try { bs = ToBitmap(linkIcon); }
            catch (Exception ex) { Log.Write("icon " + path + " " + ex.Message); bs = null; }
            finally { W.DestroyIcon(linkIcon); }
            if (bs != null) return Store(key, bs);
        }
        bs = null;
        bool shellGeneric = false;
        BitmapSource genericBs = null;
        bool assocPresent = false;
        try
        {
            lock (_shellSync)
            {
                W.SHFILEINFO fi = new W.SHFILEINFO();
                bool shellNs = path.StartsWith("shell:::", StringComparison.OrdinalIgnoreCase);
                if (shellNs)
                {
                    IntPtr pidl;
                    uint attrs;
                    if (W.SHParseDisplayName(path, IntPtr.Zero, out pidl, 0, out attrs) == 0)
                    {
                        W.SHGetFileInfo(pidl, 0, ref fi, (uint)Marshal.SizeOf(fi), 0x8 | 0x100);
                        W.CoTaskMemFree(pidl);
                    }
                }
                else
                {
                    W.SHGetFileInfo(path, 0, ref fi, (uint)Marshal.SizeOf(fi), 0x100);
                }
                bool gotShell = fi.hIcon != IntPtr.Zero;
                // iIcon == 0 = 系统通用空白页：本机 Word 97-2003 的 .doc 在 Shell 里就是 0（关联没解析出来）
                shellGeneric = !shellNs && fi.iIcon == 0;
                if (gotShell)
                {
                    try
                    {
                        BitmapSource got = ToBitmap(fi.hIcon);
                        if (got != null)
                        {
                            if (shellGeneric) genericBs = got;
                            else bs = got;
                        }
                    }
                    finally { W.DestroyIcon(fi.hIcon); }
                }
                if (bs == null && !perPath && (shellGeneric || !gotShell))
                {
                    // v119：Shell 只给通用空白页/空图标时，按「扩展名 → UserChoice/HKCR ProgId → DefaultIcon」直接 ExtractIcon
                    IntPtr ah = IntPtr.Zero;
                    try { ah = AssocIcon(ext, out assocPresent); }
                    catch (Exception __ex) { Log.Swallow(__ex); }
                    if (ah != IntPtr.Zero)
                    {
                        try
                        {
                            bs = ToBitmap(ah);
                            if (bs != null) Log.Write("icon assoc " + ext + " ok");
                        }
                        catch (Exception ex) { Log.Write("icon assoc " + path + " " + ex.Message); bs = null; }
                        finally { W.DestroyIcon(ah); }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Log.Write("icon " + path + " " + ex.Message);
        }
        if (bs != null) return Store(key, bs);
        if (genericBs != null)
        {
            // 只有「注册表里确实没有可用关联图标」时才把通用页缓存下来；有关联但提取失败 → 不缓存，下次重试
            if (!assocPresent) return Store(key, genericBs);
            return genericBs;
        }
        // Shell 没给出任何图标：不缓存 null，下次调用重试（旧实现会把 null 永久写进共享扩展名 key）
        return null;
    }

    static bool IsPerPathExt(string ext)
    {
        return ext.Equals(".exe", StringComparison.OrdinalIgnoreCase) ||
            ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase) ||
            ext.Equals(".ico", StringComparison.OrdinalIgnoreCase) ||
            ext.Equals(".url", StringComparison.OrdinalIgnoreCase) ||
            ext.Length == 0;
    }

    /// <summary>v137-hoverfix: 取高分辨率图标（网格 40px→悬停 50.4 DIP、工作台瓦片 30px→37.8 DIP 在 125% 下都清晰）；失败回退 32px 的 Get(path)</summary>
    public static BitmapSource GetLarge(string path, int px)
    {
        if (string.IsNullOrEmpty(path)) return null;
        if (px < 16) px = 16;
        if (px > 256) px = 256;
        string ext = "";
        try { ext = Path.GetExtension(path); } catch (Exception __ex) { Log.Swallow(__ex); }
        bool perPath = IsPerPathExt(ext);
        string key = "hi:" + px + ":" + (perPath ? path : ext.ToLowerInvariant());
        BitmapSource bs;
        lock (_sync)
        {
            if (_hiCache.TryGetValue(key, out bs)) return bs;
        }
        bs = null;
        try
        {
            bool shellPath = path.StartsWith("shell:::", StringComparison.OrdinalIgnoreCase);
            if (perPath && !shellPath)
            {
                bs = DirectHi(path, ext, px);
                if (bs == null) bs = ShellHi(path, px);
            }
            else
            {
                if (!shellPath) bs = AssocHi(ext, px);
                if (bs == null) bs = ShellHi(path, px);
            }
        }
        catch (Exception ex)
        {
            Log.Write("icon hi " + path + " " + ex.Message);
            bs = null;
        }
        if (bs == null) bs = Get(path);
        if (bs == null) return null;
        lock (_sync)
        {
            BitmapSource cur;
            if (_hiCache.TryGetValue(key, out cur) && cur != null) return cur;
            _hiCache[key] = bs;
            return bs;
        }
    }

    static BitmapSource DirectHi(string path, string ext, int px)
    {
        string file;
        int idx;
        if (!LinkIconSpec(path, ext, out file, out idx)) return null;
        if (string.IsNullOrEmpty(file) || !File.Exists(file)) return null;
        IntPtr h = ExtractAtSize(file, idx, px);
        if (h == IntPtr.Zero) return null;
        try { return ToBitmap(h); }
        finally { W.DestroyIcon(h); }
    }

    static IntPtr ExtractAtSize(string file, int idx, int px)
    {
        try
        {
            IntPtr[] ph = new IntPtr[1];
            uint[] ids = new uint[1];
            uint n = W.PrivateExtractIcons(file, idx, px, px, ph, ids, 1, 0);
            if (n > 0 && ph[0] != IntPtr.Zero) return ph[0];
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        try { return W.ExtractIcon(IntPtr.Zero, file, idx); }
        catch (Exception __ex) { Log.Swallow(__ex); return IntPtr.Zero; }
    }

    static BitmapSource AssocHi(string ext, int px)
    {
        if (string.IsNullOrEmpty(ext)) return null;
        string ucProg = "";
        string clsProg = "";
        try
        {
            using (RegistryKey uc = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\" + ext + @"\UserChoice"))
            {
                if (uc != null) ucProg = (uc.GetValue("ProgId") as string) ?? "";
            }
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        try
        {
            using (RegistryKey r = Registry.ClassesRoot.OpenSubKey(ext))
            {
                if (r != null) clsProg = (r.GetValue("") as string) ?? "";
            }
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        if (ucProg.Length > 0)
        {
            BitmapSource b = ProgIdHi(ucProg, px);
            if (b != null) return b;
        }
        if (clsProg.Length > 0 && !clsProg.Equals(ucProg, StringComparison.OrdinalIgnoreCase))
        {
            BitmapSource b2 = ProgIdHi(clsProg, px);
            if (b2 != null) return b2;
        }
        return null;
    }

    static BitmapSource ProgIdHi(string progId, int px)
    {
        string spec = null;
        try
        {
            using (RegistryKey di = Registry.ClassesRoot.OpenSubKey(progId + @"\DefaultIcon"))
            {
                if (di != null) spec = di.GetValue("") as string;
            }
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        if (string.IsNullOrEmpty(spec)) return null;
        string file;
        int idx;
        if (!SplitIconSpec(spec, out file, out idx)) return null;
        if (string.IsNullOrEmpty(file) || !File.Exists(file)) return null;
        IntPtr h = ExtractAtSize(file, idx, px);
        if (h == IntPtr.Zero) return null;
        try { return ToBitmap(h); }
        finally { W.DestroyIcon(h); }
    }

    static BitmapSource ShellHi(string path, int px)
    {
        lock (_shellSync)
        {
            W.SHFILEINFO fi = new W.SHFILEINFO();
            bool shellNs = path.StartsWith("shell:::", StringComparison.OrdinalIgnoreCase);
            IntPtr pidl = IntPtr.Zero;
            bool ok = false;
            if (shellNs)
            {
                uint attrs;
                if (W.SHParseDisplayName(path, IntPtr.Zero, out pidl, 0, out attrs) == 0)
                {
                    ok = W.SHGetFileInfo(pidl, 0, ref fi, (uint)Marshal.SizeOf(fi), 0x8 | 0x4000) != IntPtr.Zero;
                    W.CoTaskMemFree(pidl);
                    pidl = IntPtr.Zero;
                }
            }
            else
            {
                ok = W.SHGetFileInfo(path, 0, ref fi, (uint)Marshal.SizeOf(fi), 0x4000) != IntPtr.Zero;
            }
            if (!ok) return null;
            int sysIdx = fi.iIcon;
            Guid iid = typeof(W.IImageList).GUID;
            W.IImageList list = null;
            try
            {
                int hr = W.SHGetImageList(4, ref iid, out list);   // SHIL_JUMBO = 256px
                if (hr != 0 || list == null)
                {
                    iid = typeof(W.IImageList).GUID;
                    hr = W.SHGetImageList(2, ref iid, out list);   // SHIL_EXTRALARGE = 48px
                }
                if (hr != 0 || list == null) return null;
                IntPtr h;
                list.GetIcon(sysIdx, 1, out h);   // ILD_TRANSPARENT = 1
                if (h == IntPtr.Zero) return null;
                try { return ToBitmap(h); }
                finally { W.DestroyIcon(h); }
            }
            finally
            {
                if (list != null) try { Marshal.ReleaseComObject(list); } catch (Exception __ex) { Log.Swallow(__ex); }
            }
        }
    }

    static BitmapSource Store(string key, BitmapSource bs)
    {
        if (bs == null) return null;
        lock (_sync)
        {
            BitmapSource cur;
            if (_cache.TryGetValue(key, out cur) && cur != null) return cur;
            _cache[key] = bs;
            return bs;
        }
    }

    static BitmapSource ToBitmap(IntPtr hIcon)
    {
        if (hIcon == IntPtr.Zero) return null;
        BitmapSource bs = Imaging.CreateBitmapSourceFromHIcon(hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
        bs.Freeze();
        return bs;
    }

    /// <summary>按注册表关联取真实文件图标（v119：绕开本机 Shell 对 .doc 等旧格式只回通用空白页的问题）</summary>
    static IntPtr AssocIcon(string ext, out bool assocPresent)
    {
        assocPresent = false;
        if (string.IsNullOrEmpty(ext)) return IntPtr.Zero;
        string ucProg = "";
        string clsProg = "";
        try
        {
            using (RegistryKey uc = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\" + ext + @"\UserChoice"))
            {
                if (uc != null) ucProg = (uc.GetValue("ProgId") as string) ?? "";
            }
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        try
        {
            using (RegistryKey r = Registry.ClassesRoot.OpenSubKey(ext))
            {
                if (r != null) clsProg = (r.GetValue("") as string) ?? "";
            }
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        if (ucProg.Length > 0)
        {
            IntPtr h = ProgIdIcon(ucProg, ref assocPresent);
            if (h != IntPtr.Zero) return h;
        }
        if (clsProg.Length > 0 && !clsProg.Equals(ucProg, StringComparison.OrdinalIgnoreCase))
        {
            IntPtr h2 = ProgIdIcon(clsProg, ref assocPresent);
            if (h2 != IntPtr.Zero) return h2;
        }
        return IntPtr.Zero;
    }

    static IntPtr ProgIdIcon(string progId, ref bool assocPresent)
    {
        string spec = null;
        try
        {
            using (RegistryKey di = Registry.ClassesRoot.OpenSubKey(progId + @"\DefaultIcon"))
            {
                if (di != null) spec = di.GetValue("") as string;
            }
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        if (string.IsNullOrEmpty(spec)) return IntPtr.Zero;
        assocPresent = true;
        string file;
        int idx;
        if (!SplitIconSpec(spec, out file, out idx)) return IntPtr.Zero;
        try
        {
            if (!File.Exists(file)) return IntPtr.Zero;
            return W.ExtractIcon(IntPtr.Zero, file, idx);
        }
        catch (Exception __ex) { Log.Swallow(__ex); return IntPtr.Zero; }
    }

    static bool SplitIconSpec(string spec, out string file, out int idx)
    {
        file = "";
        idx = 0;
        if (string.IsNullOrEmpty(spec)) return false;
        string s = spec.Trim();
        if (s.StartsWith("@", StringComparison.Ordinal)) return false; // AppX 资源引用（@{...?ms-resource://...}）不能 ExtractIcon
        s = Environment.ExpandEnvironmentVariables(s);
        int comma = s.LastIndexOf(',');
        if (comma >= 0)
        {
            string tail = s.Substring(comma + 1).Trim();
            int v;
            if (int.TryParse(tail, NumberStyles.Integer, CultureInfo.InvariantCulture, out v))
            {
                idx = v;
                s = s.Substring(0, comma);
            }
        }
        s = s.Trim().Trim('"');
        if (s.Length == 0) return false;
        file = s;
        return true;
    }

    /// <summary>自检用：某个扩展名能否从注册表关联拿到图标</summary>
    internal static bool AssocIconAvailable(string ext)
    {
        bool present;
        IntPtr h = IntPtr.Zero;
        try { h = AssocIcon(ext, out present); }
        catch (Exception __ex) { Log.Swallow(__ex); }
        if (h != IntPtr.Zero) { W.DestroyIcon(h); return true; }
        return false;
    }

    /// <summary>按快捷方式自己的图标设置取图，绕开外壳给 .lnk 叠的那层小箭头</summary>
    static IntPtr LinkIcon(string path, string ext)
    {
        try
        {
            if (!ext.Equals(".url", StringComparison.OrdinalIgnoreCase) &&
                !ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase)) return IntPtr.Zero;
            string file;
            int idx;
            if (!LinkIconSpec(path, ext, out file, out idx)) return IntPtr.Zero;
            if (string.IsNullOrEmpty(file) || !File.Exists(file)) return IntPtr.Zero;
            return W.ExtractIcon(IntPtr.Zero, file, idx);
        }
        catch (Exception ex2)
        {
            Log.Write("linkicon " + path + " " + ex2.Message);
        }
        return IntPtr.Zero;
    }

    /// <summary>v137: 解析快捷方式/图标文件的自定义图标位置（.url IconFile/IconIndex；.lnk GetIconLocation→目标 exe；.ico/.exe 自身）</summary>
    static bool LinkIconSpec(string path, string ext, out string file, out int idx)
    {
        file = "";
        idx = 0;
        try
        {
            if (ext.Equals(".url", StringComparison.OrdinalIgnoreCase))
            {
                string ip = "";
                int uidx = 0;
                foreach (string line in File.ReadAllLines(path, Encoding.Default))
                {
                    string t = line.Trim();
                    if (t.StartsWith("IconFile=", StringComparison.OrdinalIgnoreCase)) ip = t.Substring(9).Trim();
                    else if (t.StartsWith("IconIndex=", StringComparison.OrdinalIgnoreCase))
                    {
                        int v;
                        if (int.TryParse(t.Substring(10).Trim(), out v)) uidx = v;
                    }
                }
                if (ip.Length > 0 && File.Exists(ip)) { file = ip; idx = uidx; return true; }
                return false;
            }
            if (ext.Equals(".ico", StringComparison.OrdinalIgnoreCase) || ext.Equals(".exe", StringComparison.OrdinalIgnoreCase))
            {
                if (File.Exists(path)) { file = path; idx = 0; return true; }
                return false;
            }
            if (!ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase)) return false;
            ShellLinkCoClass co = new ShellLinkCoClass();
            IPersistFile pf = (IPersistFile)co;
            pf.Load(path, 0);
            IShellLinkW sl = (IShellLinkW)co;
            StringBuilder icp = new StringBuilder(1024);
            int ridx = 0;
            sl.GetIconLocation(icp, icp.Capacity, out ridx);
            string iconPath = icp.ToString();
            if (iconPath.Length > 0 && File.Exists(iconPath)) { file = iconPath; idx = ridx; return true; }
            StringBuilder tgt = new StringBuilder(1024);
            sl.GetPath(tgt, tgt.Capacity, IntPtr.Zero, 0);
            string target = tgt.ToString();
            if (target.Length > 0 && File.Exists(target)) { file = target; idx = 0; return true; }
        }
        catch (Exception ex2)
        {
            Log.Write("linkicon " + path + " " + ex2.Message);
        }
        return false;
    }

    /// <summary>让某个图标缓存失效（清空回收站之后要重取空桶图标）</summary>
    public static void Forget(string path)
    {
        if (string.IsNullOrEmpty(path)) return;
        string ext = "";
        try { ext = Path.GetExtension(path); } catch (Exception __ex) { Log.Swallow(__ex); }
        string key;
        if (ext.Equals(".exe", StringComparison.OrdinalIgnoreCase) ||
            ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase) ||
            ext.Equals(".ico", StringComparison.OrdinalIgnoreCase) ||
            ext.Equals(".url", StringComparison.OrdinalIgnoreCase) ||
            ext.Length == 0)
        {
            key = path;
        }
        else
        {
            key = ext.ToLowerInvariant();
        }
        lock (_sync) { _cache.Remove(key); }
    }
    // ---------- v251-perf: 卡片高分辨率图标异步提取（UI 线程不做 Shell/PE 调用） ----------
    sealed class IconReq
    {
        public string Path;
        public int Px;
        public Action<BitmapSource> Done;
        public Dispatcher Dispatcher;
    }
    static readonly Queue<IconReq> _iconQ = new Queue<IconReq>();
    static readonly object _iconQLock = new object();
    static bool _iconWorkerStarted;

    /// <summary>只查内存缓存，不触发任何系统调用</summary>
    public static bool TryGetLargeCached(string path, int px, out BitmapSource bs)
    {
        bs = null;
        if (string.IsNullOrEmpty(path)) return false;
        if (px < 16) px = 16;
        if (px > 256) px = 256;
        string ext = "";
        try { ext = Path.GetExtension(path); } catch (Exception __ex) { Log.Swallow(__ex); }
        bool perPath = IsPerPathExt(ext);
        string key = "hi:" + px + ":" + (perPath ? path : ext.ToLowerInvariant());
        lock (_sync)
        {
            if (_hiCache.TryGetValue(key, out bs) && bs != null) return true;
        }
        bs = null;
        return false;
    }

    /// <summary>缓存命中立即回调；未命中入队后台 STA 线程提取，完成后回 UI 线程回调</summary>
    public static void GetLargeAsync(string path, int px, Action<BitmapSource> done)
    {
        if (done == null) return;
        BitmapSource hit;
        if (TryGetLargeCached(path, px, out hit)) { done(hit); return; }
        if (string.IsNullOrEmpty(path)) return;
        if (px < 16) px = 16;
        if (px > 256) px = 256;
        IconReq r = new IconReq();
        r.Path = path;
        r.Px = px;
        r.Done = done;
        r.Dispatcher = System.Windows.Application.Current != null ? System.Windows.Application.Current.Dispatcher : null;
        if (r.Dispatcher == null) return;
        lock (_iconQLock)
        {
            _iconQ.Enqueue(r);
            if (!_iconWorkerStarted)
            {
                _iconWorkerStarted = true;
                Thread t = new Thread(IconWorkerLoop);
                t.IsBackground = true;
                t.Name = "DeskDrawerIcons";
                t.SetApartmentState(ApartmentState.STA);
                t.Start();
                Log.Write("icon worker started (async STA)");
            }
        }
    }

    static void IconWorkerLoop()
    {
        while (true)
        {
            IconReq r = null;
            lock (_iconQLock)
            {
                if (_iconQ.Count > 0) r = _iconQ.Dequeue();
            }
            if (r == null) { Thread.Sleep(12); continue; }
            BitmapSource bs = null;
            Stopwatch sw = Stopwatch.StartNew();
            try { bs = GetLarge(r.Path, r.Px); }
            catch (Exception __ex) { Log.Swallow(__ex); }
            if (sw.ElapsedMilliseconds >= 30) Log.Write("icon async " + sw.ElapsedMilliseconds + "ms " + r.Path);
            if (bs == null || r.Dispatcher == null || r.Done == null) continue;
            IconReq rr = r;
            BitmapSource bb = bs;
            try
            {
                rr.Dispatcher.BeginInvoke(new Action(delegate
                {
                    try { rr.Done(bb); }
                    catch (Exception __ex) { Log.Swallow(__ex); }
                }), DispatcherPriority.Background);
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
        }
    }

}
