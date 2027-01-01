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



static class Pdf
{
    const string Dll = "pdfium.dll";

    /// <summary>v82: 卡片缩略图边长（PDF 首帧）；悬停预览仍走 200</summary>
    public const int CardPx = 128;
    /// <summary>v82: 超过这个体积就不渲染，避免整文件读进内存</summary>
    public const long MaxBytes = 20L * 1024 * 1024;
    /// <summary>v82: 超过这个页数就不渲染，避免重型文档拖慢卡片</summary>
    public const int MaxPages = 200;

    [DllImport(Dll)] static extern void FPDF_InitLibrary();
    [DllImport(Dll)] static extern IntPtr FPDF_LoadMemDocument(byte[] data, int size, string password);
    [DllImport(Dll)] static extern void FPDF_CloseDocument(IntPtr doc);
    [DllImport(Dll)] static extern int FPDF_GetPageCount(IntPtr doc);
    [DllImport(Dll)] static extern IntPtr FPDF_LoadPage(IntPtr doc, int index);
    [DllImport(Dll)] static extern void FPDF_ClosePage(IntPtr page);
    [DllImport(Dll)] static extern float FPDF_GetPageWidthF(IntPtr page);
    [DllImport(Dll)] static extern float FPDF_GetPageHeightF(IntPtr page);
    [DllImport(Dll)] static extern IntPtr FPDFBitmap_Create(int width, int height, int alpha);
    [DllImport(Dll)] static extern void FPDFBitmap_FillRect(IntPtr bitmap, int left, int top, int width, int height, uint color);
    [DllImport(Dll)] static extern void FPDFBitmap_Destroy(IntPtr bitmap);
    [DllImport(Dll)] static extern int FPDFBitmap_GetStride(IntPtr bitmap);
    [DllImport(Dll)] static extern IntPtr FPDFBitmap_GetBuffer(IntPtr bitmap);
    [DllImport(Dll)] static extern void FPDF_RenderPageBitmap(IntPtr bitmap, IntPtr page, int start_x, int start_y, int size_x, int size_y, int rotate, int flags);

    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr LoadLibrary(string lpFileName);

    static readonly object _gate = new object();
    static bool _init;
    static bool _broken;

    static void EnsureInit()
    {
        lock (_gate)
        {
            if (_init || _broken) return;
            try
            {
                TryLoadDll();
                FPDF_InitLibrary();
                _init = true;
                Log.Write("pdfium ready");
            }
            catch (Exception ex)
            {
                _broken = true;
                Log.Write("pdfium missing -> " + ex.GetType().Name);
            }
        }
    }

    /// <summary>v82: 先在 exe 目录找 pdfium.dll，找不到再退到 DeskDrawer 数据目录</summary>
    static void TryLoadDll()
    {
        try { if (LoadLibrary(Dll) != IntPtr.Zero) return; }
        catch (Exception __ex) { Log.Swallow(__ex); }
        string[] dirs = new string[]
        {
            Core.AppLocalDir(),
            Core.AppDataDir()
        };
        foreach (string d in dirs)
        {
            try
            {
                string full = Path.Combine(d, Dll);
                if (!File.Exists(full)) continue;
                if (LoadLibrary(full) != IntPtr.Zero) { Log.Write("pdfium from " + full); return; }
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
        }
    }

    /// <summary>v82: 纯体积判断，自检与卡片标记都复用它</summary>
    public static bool TooBigSize(long len)
    {
        return len > MaxBytes;
    }

    /// <summary>v82: 读盘前先看体积，超限直接跳过（日志只打一次）</summary>
    public static bool TooBig(string path)
    {
        try
        {
            if (string.IsNullOrEmpty(path)) return true;
            if (!File.Exists(path)) return true;
            long len = new FileInfo(path).Length;
            return TooBigSize(len);
        }
        catch (Exception __ex) { Log.Swallow(__ex); return false; }
    }

    public static BitmapSource FirstPage(string path, int px)
    {
        if (_broken) return null;
        EnsureInit();
        if (!_init) return null;
        if (TooBig(path)) return null;
        byte[] data;
        try { data = File.ReadAllBytes(path); }
        catch { return null; }
        if (data == null || data.Length == 0) return null;

        IntPtr doc = IntPtr.Zero, page = IntPtr.Zero, bmp = IntPtr.Zero;
        try
        {
            doc = FPDF_LoadMemDocument(data, data.Length, null);
            if (doc == IntPtr.Zero) { Log.Write("pdfium open failed"); return null; }
            int pages = FPDF_GetPageCount(doc);
            if (pages <= 0) return null;
            if (pages > MaxPages)
            {
                Log.Write("pdf skip pages=" + pages);
                return null;
            }
            page = FPDF_LoadPage(doc, 0);
            if (page == IntPtr.Zero) return null;

            double w = FPDF_GetPageWidthF(page);
            double h = FPDF_GetPageHeightF(page);
            if (w <= 0 || h <= 0) return null;

            int W, H;
            if (w >= h)
            {
                W = px;
                H = Math.Max(1, (int)Math.Round(px * h / w));
            }
            else
            {
                H = px;
                W = Math.Max(1, (int)Math.Round(px * w / h));
            }

            bmp = FPDFBitmap_Create(W, H, 1);
            if (bmp == IntPtr.Zero) return null;
            FPDFBitmap_FillRect(bmp, 0, 0, W, H, 0xFFFFFFFF);
            FPDF_RenderPageBitmap(bmp, page, 0, 0, W, H, 0, 0x01);

            int stride = FPDFBitmap_GetStride(bmp);
            IntPtr buf = FPDFBitmap_GetBuffer(bmp);
            if (buf == IntPtr.Zero || stride <= 0) return null;

            byte[] pixels = new byte[stride * H];
            Marshal.Copy(buf, pixels, 0, pixels.Length);
            BitmapSource bs = BitmapSource.Create(W, H, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
            bs.Freeze();
            return bs;
        }
        catch (Exception ex)
        {
            Log.Write("pdfium render fail " + ex.GetType().Name);
            return null;
        }
        finally
        {
            if (bmp != IntPtr.Zero) { try { FPDFBitmap_Destroy(bmp); } catch (Exception __ex) { Log.Swallow(__ex); } }
            if (page != IntPtr.Zero) { try { FPDF_ClosePage(page); } catch (Exception __ex) { Log.Swallow(__ex); } }
            if (doc != IntPtr.Zero) { try { FPDF_CloseDocument(doc); } catch (Exception __ex) { Log.Swallow(__ex); } }
        }
    }
}
