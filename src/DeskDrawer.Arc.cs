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


// —— 解压 / 压缩：解压统一走 7-Zip（自动识别中文名编码），压缩 zip 走 .NET、rar 走 WinRAR、7z 走 7-Zip ——
static class Arc
{
    public static readonly string[] Exts = { ".zip", ".rar", ".7z", ".tar", ".gz", ".tgz", ".bz2", ".xz", ".cab", ".iso", ".wim", ".jar" };

    static string _sz;

    public static string SevenZip()
    {
        if (_sz != null) return _sz;
        string lad = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string[] cand = new string[] {
            System.IO.Path.Combine(lad, "Programs\\7-Zip\\7z.exe"),
            "C:\\Program Files\\7-Zip\\7z.exe",
            "C:\\Program Files (x86)\\7-Zip\\7z.exe"
        };
        for (int i = 0; i < cand.Length; i++)
        {
            try { if (File.Exists(cand[i])) { _sz = cand[i]; return _sz; } }
            catch (Exception __ex) { Log.Swallow(__ex); }
        }
        _sz = "";
        return _sz;
    }

    public static string WinRar()
    {
        string[] cand = new string[] { "C:\\Program Files\\WinRAR\\WinRAR.exe", "C:\\Program Files (x86)\\WinRAR\\WinRAR.exe" };
        for (int i = 0; i < cand.Length; i++)
        {
            try { if (File.Exists(cand[i])) return cand[i]; }
            catch (Exception __ex) { Log.Swallow(__ex); }
        }
        return "";
    }

    public static bool IsArchive(string path)
    {
        if (path == null || path.Length == 0) return false;
        string e = System.IO.Path.GetExtension(path).ToLowerInvariant();
        for (int i = 0; i < Exts.Length; i++) if (Exts[i] == e) return true;
        return false;
    }

    public static string Stem(string path)
    {
        string d = System.IO.Path.GetDirectoryName(path);
        string nm = System.IO.Path.GetFileNameWithoutExtension(path);
        return (d == null || d.Length == 0) ? nm : System.IO.Path.Combine(d, nm);
    }

    public static string Unique(string p)
    {
        if (!File.Exists(p)) return p;
        string d = System.IO.Path.GetDirectoryName(p);
        string nm = System.IO.Path.GetFileNameWithoutExtension(p);
        string e = System.IO.Path.GetExtension(p);
        for (int i = 2; i < 1000; i++)
        {
            string c = System.IO.Path.Combine(d, nm + " (" + i + ")" + e);
            if (!File.Exists(c)) return c;
        }
        return p;
    }

    public static Process Cur;

    public static void Cancel()
    {
        try
        {
            Process p = Cur;
            if (p != null && !p.HasExited) { try { p.Kill(); } catch (Exception __ex) { Log.Swallow(__ex); } }
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

    static bool Run(string exe, string args, string workDir, out string err)
    {
        err = null;
        try
        {
            ProcessStartInfo si = new ProcessStartInfo(exe, args);
            si.UseShellExecute = false;
            si.CreateNoWindow = true;
            si.WindowStyle = ProcessWindowStyle.Hidden;
            if (workDir != null) si.WorkingDirectory = workDir;
            Process p = Process.Start(si);
            Cur = p;
            try
            {
                p.WaitForExit(600000);
                if (!p.HasExited) { try { p.Kill(); } catch (Exception __ex) { Log.Swallow(__ex); } err = "超时"; return false; }
                if (p.ExitCode != 0) { err = "退出码 " + p.ExitCode; return false; }
            }
            finally { Cur = null; }
            return true;
        }
        catch (Exception ex) { err = ex.Message; return false; }
    }

    public static bool Extract(string src, string destDir, out string err)
    {
        err = null;
        try
        {
            Directory.CreateDirectory(destDir);
            string sz = SevenZip();
            if (sz.Length > 0)
                return Run(sz, "x -y -aoa -bso0 -bsp0 -o\"" + destDir + "\" \"" + src + "\"", null, out err);
            if (System.IO.Path.GetExtension(src).ToLowerInvariant() == ".zip")
            {
                return ZipItOut(src, destDir, out err);
            }
            string wr = WinRar();
            if (wr.Length > 0)
                return Run(wr, "x -ibck -y \"" + src + "\" \"" + destDir + "\\\"", null, out err);
            err = "没找到 7-Zip 或 WinRAR";
            return false;
        }
        catch (Exception ex) { err = ex.Message; return false; }
    }

    public static bool Compress(List<string> paths, string outFile, string fmt, out string err)
    {
        err = null;
        try
        {
            if (paths.Count == 0) { err = "没有可压缩的项目"; return false; }
            string dir = System.IO.Path.GetDirectoryName(paths[0]);
            outFile = Unique(outFile);
            string ext = fmt.ToLowerInvariant();
            if (ext == "zip") return ZipIt(paths, outFile, out err);
            List<string> rel = new List<string>();
            for (int i = 0; i < paths.Count; i++) rel.Add("\"" + System.IO.Path.GetFileName(paths[i]) + "\"");
            string list = string.Join(" ", rel.ToArray());
            if (ext == "rar")
            {
                string wr = WinRar();
                if (wr.Length == 0) { err = "没找到 WinRAR（RAR 只能由 WinRAR 创建）"; return false; }
                return Run(wr, "a -ibck -r -ep1 \"" + outFile + "\" " + list, dir, out err);
            }
            string sz = SevenZip();
            if (sz.Length == 0) { err = "没找到 7-Zip"; return false; }
            return Run(sz, "a -t7z -mx=5 -bso0 -bsp0 \"" + outFile + "\" " + list, dir, out err);
        }
        catch (Exception ex) { err = ex.Message; return false; }
    }

    /// <summary>手动解 zip：.NET 4.0 没有 ExtractToDirectory(overwrite)，顺便挡住 zip slip</summary>
    static bool ZipItOut(string src, string destDir, out string err)
    {
        err = null;
        try
        {
            string root = System.IO.Path.GetFullPath(destDir);
            if (!root.EndsWith("\\")) root += "\\";
            using (ZipArchive z = ZipFile.OpenRead(src))
            {
                for (int i = 0; i < z.Entries.Count; i++)
                {
                    ZipArchiveEntry e = z.Entries[i];
                    string rel = e.FullName.Replace('/', '\\');
                    string full = System.IO.Path.GetFullPath(System.IO.Path.Combine(root, rel));
                    if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue;
                    if (rel.EndsWith("\\"))
                    {
                        Directory.CreateDirectory(full);
                        continue;
                    }
                    string dirPart = System.IO.Path.GetDirectoryName(full);
                    if (!string.IsNullOrEmpty(dirPart)) Directory.CreateDirectory(dirPart);
                    e.ExtractToFile(full, true);
                }
            }
            return true;
        }
        catch (Exception ex) { err = ex.Message; return false; }
    }

    static bool ZipIt(List<string> paths, string outFile, out string err)
    {
        err = null;
        try
        {
            using (ZipArchive z = ZipFile.Open(outFile, ZipArchiveMode.Create))
            {
                for (int i = 0; i < paths.Count; i++) AddOne(z, paths[i], "");
            }
            return true;
        }
        catch (Exception ex)
        {
            err = ex.Message;
            try { File.Delete(outFile); } catch (Exception __ex) { Log.Swallow(__ex); }
            return false;
        }
    }

    static void AddOne(ZipArchive z, string path, string prefix)
    {
        if (Directory.Exists(path))
        {
            string nm = System.IO.Path.GetFileName(path);
            string pre = prefix.Length == 0 ? nm : prefix + "/" + nm;
            string[] fs = Directory.GetFiles(path);
            for (int i = 0; i < fs.Length; i++)
                z.CreateEntryFromFile(fs[i], pre + "/" + System.IO.Path.GetFileName(fs[i]), CompressionLevel.Optimal);
            string[] ds = Directory.GetDirectories(path);
            for (int i = 0; i < ds.Length; i++) AddOne(z, ds[i], pre);
        }
        else if (File.Exists(path))
        {
            string fn = System.IO.Path.GetFileName(path);
            z.CreateEntryFromFile(path, prefix.Length == 0 ? fn : prefix + "/" + fn, CompressionLevel.Optimal);
        }
    }
}
