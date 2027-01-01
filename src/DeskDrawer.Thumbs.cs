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


static class Thumbs
{
    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory
    {
        [PreserveSig] int GetImage(SIZE size, SIIGBF flags, out IntPtr phbm);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct SIZE { public int cx; public int cy; }

    [Flags]
    enum SIIGBF { RESIZETOFIT = 0, BIGGERSIZEOK = 1, MEMORYONLY = 2, ICONONLY = 4, THUMBNAILONLY = 8, INCACHEONLY = 0x10 }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern int SHCreateItemFromParsingName(string path, IntPtr pbc, ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory item);

    [DllImport("gdi32.dll")]
    static extern bool DeleteObject(IntPtr h);

    static readonly HashSet<string> _exts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp", ".tif", ".tiff", ".pdf",
        ".mp4", ".mkv", ".mov", ".avi", ".webm", ".m4v", ".wmv", ".flv"
    };


    // ---- v66: 缩略图调度（热点 LIFO + 普通 FIFO + 在途去重）----
    sealed class ThumbJob
    {
        public string Path;
        public string Key;
        public int Px;
        public List<Action<BitmapSource>> Done = new List<Action<BitmapSource>>();
        public Stopwatch Wait = Stopwatch.StartNew();
    }

    static readonly object _qSync = new object();
    static readonly LinkedList<ThumbJob> _hotJobs = new LinkedList<ThumbJob>();   // 可见/悬停：后进先出
    static readonly LinkedList<ThumbJob> _normJobs = new LinkedList<ThumbJob>(); // 其余：先进先出
    static readonly Dictionary<string, ThumbJob> _inflight = new Dictionary<string, ThumbJob>(StringComparer.OrdinalIgnoreCase);
    static int _workers;
    static long _doneJobs;
    static long _doneMs;
    const int MaxWorkers = 2;

    // ---- v63: 缩略图磁盘缓存 ----
    static string DiskDir()
    {
        string d = System.IO.Path.Combine(Core.AppLocalDir(), "thumbs");
        try { if (!Directory.Exists(d)) Directory.CreateDirectory(d); } catch (Exception __ex) { Log.Swallow(__ex); }
        return d;
    }

    static string DiskKey(string path, int px)
    {
        try
        {
            FileInfo fi = new FileInfo(path);
            if (!fi.Exists) return null;
            string raw = path.ToLowerInvariant() + "|" + px + "|" + fi.LastWriteTimeUtc.Ticks + "|" + fi.Length;
            byte[] h;
            using (System.Security.Cryptography.MD5 md5 = System.Security.Cryptography.MD5.Create())
            {
                h = md5.ComputeHash(Encoding.UTF8.GetBytes(raw));
            }
            StringBuilder sb = new StringBuilder(h.Length * 2);
            for (int i = 0; i < h.Length; i++) sb.Append(h[i].ToString("x2"));
            return sb.ToString();
        }
        catch { return null; }
    }

    static BitmapSource FromDisk(string key)
    {
        try
        {
            if (string.IsNullOrEmpty(key)) return null;
            string f = System.IO.Path.Combine(DiskDir(), key + ".png");
            if (!File.Exists(f)) return null;
            byte[] bytes = File.ReadAllBytes(f);
            MemoryStream ms = new MemoryStream(bytes);
            BitmapImage bi = new BitmapImage();
            bi.BeginInit();
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.StreamSource = ms;
            bi.EndInit();
            bi.Freeze();
            return bi;
        }
        catch { return null; }
    }

    static void SaveDisk(string key, BitmapSource bs)
    {
        try
        {
            if (string.IsNullOrEmpty(key) || bs == null) return;
            PngBitmapEncoder enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bs));
            byte[] data;
            using (MemoryStream ms = new MemoryStream()) { enc.Save(ms); data = ms.ToArray(); }
            if (data.Length < 200) return;
            string f = System.IO.Path.Combine(DiskDir(), key + ".png");
            string tmp = f + ".tmp";
            File.WriteAllBytes(tmp, data);
            if (File.Exists(f)) File.Delete(f);
            File.Move(tmp, f);
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

    public static void PruneCache(int days, long maxBytes)
    {
        try
        {
            string d = DiskDir();
            if (!Directory.Exists(d)) return;
            DateTime cut = DateTime.UtcNow.AddDays(-days);
            long total = 0;
            int files = 0;
            List<FileInfo> keep = new List<FileInfo>();
            foreach (string f in Directory.EnumerateFiles(d, "*.png"))
            {
                try
                {
                    FileInfo fi = new FileInfo(f);
                    if (fi.LastWriteTimeUtc < cut) { fi.Delete(); continue; }
                    total += fi.Length;
                    files++;
                    keep.Add(fi);
                }
                catch (Exception __ex) { Log.Swallow(__ex); }
            }
            // v106: 搜索框歌单封面缓存 thumbs\covers 也纳入同一 30 天/400MB 预算（此前只清 thumbs 根目录）
            string covers = System.IO.Path.Combine(d, "covers");
            List<FileInfo> ckeep = new List<FileInfo>();
            long ctotal = 0;
            int cfiles = 0;
            if (Directory.Exists(covers))
            {
                foreach (string f in Directory.EnumerateFiles(covers, "*.png"))
                {
                    try
                    {
                        FileInfo fi = new FileInfo(f);
                        if (fi.LastWriteTimeUtc < cut) { fi.Delete(); continue; }
                        ctotal += fi.Length;
                        cfiles++;
                        ckeep.Add(fi);
                    }
                    catch (Exception __ex) { Log.Swallow(__ex); }
                }
                ckeep.Sort(delegate(FileInfo a, FileInfo b) { return a.LastWriteTimeUtc.CompareTo(b.LastWriteTimeUtc); });
                while (total + ctotal > maxBytes && ckeep.Count > 0)
                {
                    FileInfo fi = ckeep[0];
                    ckeep.RemoveAt(0);
                    try { ctotal -= fi.Length; cfiles--; fi.Delete(); } catch (Exception __ex) { Log.Swallow(__ex); }
                }
            }
            if (total > maxBytes)
            {
                keep.Sort(delegate(FileInfo a, FileInfo b) { return a.LastWriteTimeUtc.CompareTo(b.LastWriteTimeUtc); });
                foreach (FileInfo fi in keep)
                {
                    if (total <= maxBytes) break;
                    try { total -= fi.Length; fi.Delete(); } catch (Exception __ex) { Log.Swallow(__ex); }
                }
            }
            foreach (string f in Directory.EnumerateFiles(d, "*.tmp"))
            {
                try { File.Delete(f); } catch (Exception __ex) { Log.Swallow(__ex); }
            }
            if (Directory.Exists(covers))
            {
                foreach (string f in Directory.EnumerateFiles(covers, "*.tmp"))
                {
                    try { File.Delete(f); } catch (Exception __ex) { Log.Swallow(__ex); }
                }
            }
            Log.Write("thumb cache pruned files=" + (files + cfiles) + " bytes=" + (total + ctotal) + " covers=" + cfiles);
        }
        catch (Exception ex) { Log.Write("thumb cache prune fail " + ex.Message); }
    }

    static bool CanThumbVideo(string ext)
    {
        if (string.IsNullOrEmpty(ext)) return false;
        string e = ext.ToLowerInvariant();
        return e == ".mp4" || e == ".mkv" || e == ".mov" || e == ".avi" || e == ".webm" || e == ".wmv" || e == ".m4v";
    }

    public static bool Candidate(string path)
    {
        if (string.IsNullOrEmpty(path) || path.Length < 2) return false;
        if (path.StartsWith("::")) return false;
        if (path.StartsWith("\\\\")) return false;
        string ext = System.IO.Path.GetExtension(path);
        if (string.IsNullOrEmpty(ext) || !_exts.Contains(ext)) return false;
        try
        {
            FileInfo fi = new FileInfo(path);
            if (!fi.Exists) return false;
            if (fi.Length > 64L * 1024 * 1024 && CanThumbVideo(ext)) return false;   // 与 Load 的 64MB 视频跳过一致
        }
        catch (Exception __ex) { Log.Swallow(__ex); return false; }
        return true;
    }

    /// <summary>v66: 入队。hot=true 表示当前可见/悬停项，会被优先处理。</summary>
    public static void Load(string path, int px, Action<BitmapSource> done)
    {
        Load(path, px, done, true);
    }

    public static void Load(string path, int px, Action<BitmapSource> done, bool hot)
    {
        string key = null;
        try { key = DiskKey(path, px); } catch (Exception __ex) { Log.Swallow(__ex); }
        if (key == null) { SafeDone(done, null); return; }
        lock (_qSync)
        {
            ThumbJob inflight;
            if (_inflight.TryGetValue(key, out inflight))
            {
                if (done != null) inflight.Done.Add(done);
                return;
            }
            ThumbJob job = new ThumbJob();
            job.Path = path;
            job.Key = key;
            job.Px = px;
            if (done != null) job.Done.Add(done);
            _inflight[key] = job;
            if (hot) _hotJobs.AddLast(job); else _normJobs.AddLast(job);
            EnsureWorkers();
        }
    }

    static void SafeDone(Action<BitmapSource> cb, BitmapSource bs)
    {
        if (cb == null) return;
        try { cb(bs); } catch (Exception ex) { Log.Write("thumb cb fail " + ex.Message); }
    }

    static void EnsureWorkers()
    {
        // 调用方已持有 _qSync
        while (_workers < MaxWorkers && (_hotJobs.Count + _normJobs.Count) > 0)
        {
            _workers++;
            ThreadPool.QueueUserWorkItem(delegate { WorkerLoop(); });
        }
    }

    static ThumbJob TakeJob()
    {
        lock (_qSync)
        {
            ThumbJob job = null;
            if (_hotJobs.Count > 0) { job = _hotJobs.Last.Value; _hotJobs.RemoveLast(); }
            else if (_normJobs.Count > 0) { job = _normJobs.First.Value; _normJobs.RemoveFirst(); }
            if (job == null) _workers--;
            return job;
        }
    }

    static void WorkerLoop()
    {
        while (true)
        {
            ThumbJob job = TakeJob();
            if (job == null) return;
            Stopwatch sw = Stopwatch.StartNew();
            BitmapSource bs = null;
            try { bs = Build(job.Path, job.Px, job.Key); }
            catch (Exception ex) { Log.Write("thumb job fail " + ex.Message); }
            List<Action<BitmapSource>> cbs;
            lock (_qSync)
            {
                cbs = new List<Action<BitmapSource>>(job.Done);
                _inflight.Remove(job.Key);
                _doneJobs++;
                _doneMs += sw.ElapsedMilliseconds;
                if ((_doneJobs % 40) == 0)
                    Log.Write("thumb jobs=" + _doneJobs + " avgms=" + (_doneMs / Math.Max(1, _doneJobs)) + " hot=" + _hotJobs.Count + " norm=" + _normJobs.Count);
            }
            foreach (Action<BitmapSource> cb in cbs) SafeDone(cb, bs);
        }
    }

    static BitmapSource Build(string path, int px, string dkey)
    {
        BitmapSource cached = FromDisk(dkey);
        if (cached != null) return cached;
        BitmapSource bs = null;
        if (path.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
        {
            // v82: 大文件先按体积挡掉，省一次整文件读入
            if (Pdf.TooBig(path))
            {
                Log.Write("pdf skip big " + (new FileInfo(path).Length / 1024 / 1024) + "MB " + Path.GetFileName(path));
                return null;
            }
            bs = Pdf.FirstPage(path, px);
            if (bs != null) { SaveDisk(dkey, bs); return bs; }
        }
        IntPtr hb = IntPtr.Zero;
        try
        {
            Guid iid = typeof(IShellItemImageFactory).GUID;
            IShellItemImageFactory fac;
            if (SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out fac) == 0 && fac != null)
            {
                SIZE sz = new SIZE();
                sz.cx = px;
                sz.cy = px;
                if (fac.GetImage(sz, SIIGBF.THUMBNAILONLY | SIIGBF.BIGGERSIZEOK, out hb) == 0 && hb != IntPtr.Zero)
                {
                    bs = Imaging.CreateBitmapSourceFromHBitmap(hb, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    bs.Freeze();
                }
            }
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        finally
        {
            if (hb != IntPtr.Zero) { try { DeleteObject(hb); } catch (Exception __ex) { Log.Swallow(__ex); } }
        }
        if (bs != null) SaveDisk(dkey, bs);
        return bs;
    }

}
