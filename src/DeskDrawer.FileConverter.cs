// v107e: local file conversion helpers (Word -> PDF via Microsoft Word COM, image -> JPG/PNG via GDI+).
// v107f: WordConversionEnabled=false -> Word→PDF hidden & guarded; JPG/PNG image conversion kept.
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

static class FileConverter
{
    static readonly string[] WordExts = new string[] { ".doc", ".docx", ".rtf" };
    static readonly string[] ImageExts = new string[] { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff" };

    // v107f: 本机 Word COM 弹「Word 无法创建工作文件，请检查临时环境变量。」→ 隐藏 Word→PDF 入口并短路；图片转换不受影响。
    // 以后要恢复 Word 转换：把这里改回 true，并把 SelfTest.ConvertTests 里的禁用断言反过来即可。
    public const bool WordConversionEnabled = false;

    static string Ext(string path)
    {
        try { return (Path.GetExtension(path) ?? "").ToLowerInvariant(); }
        catch { return ""; }
    }

    static bool InList(string ext, string[] list)
    {
        for (int i = 0; i < list.Length; i++) if (list[i] == ext) return true;
        return false;
    }

    public static bool IsWord(string path)
    {
        if (string.IsNullOrEmpty(path)) return false;
        return InList(Ext(path), WordExts);
    }

    public static bool IsImage(string path)
    {
        if (string.IsNullOrEmpty(path)) return false;
        return InList(Ext(path), ImageExts);
    }

    public static bool CanConvert(string path)
    {
        try { return !string.IsNullOrEmpty(path) && File.Exists(path) && ((WordConversionEnabled && IsWord(path)) || IsImage(path)); }
        catch { return false; }
    }

    /// <summary>op: "pdf" (Word), "jpg"/"png" (image). Same-format images are skipped in the menu.</summary>
    public static bool Supports(string path, string op)
    {
        if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(op)) return false;
        if (op == "pdf") return WordConversionEnabled && IsWord(path);
        if (op == "jpg") return IsImage(path) && Ext(path) != ".jpg" && Ext(path) != ".jpeg";
        if (op == "png") return IsImage(path) && Ext(path) != ".png";
        return false;
    }

    public static string TargetPath(string src, string op)
    {
        string dir = Path.GetDirectoryName(src);
        string stem = Path.GetFileNameWithoutExtension(src);
        string ext = op == "pdf" ? ".pdf" : "." + op;
        string name = stem + ext;
        string dst = Path.Combine(dir, name);
        if (string.Equals(dst, src, StringComparison.OrdinalIgnoreCase)) name = stem + " (转换)" + ext;
        return Core.UniquePath(dir, name);
    }

    static void SafeRelease(object o)
    {
        try { if (o != null && Marshal.IsComObject(o)) Marshal.FinalReleaseComObject(o); }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

    public static bool WordToPdf(string src, out string dst, out string err)
    {
        dst = null; err = "";
        if (!WordConversionEnabled) { err = "Word 转换已禁用"; return false; }
        if (!IsWord(src)) { err = "不是 Word 文档"; return false; }
        try
        {
            dst = TargetPath(src, "pdf");
            Type wt = Type.GetTypeFromProgID("Word.Application");
            if (wt == null) { err = "未安装 Microsoft Word"; return false; }
            object app = null, docs = null, doc = null;
            try
            {
                app = Activator.CreateInstance(wt);
                wt.InvokeMember("Visible", BindingFlags.SetProperty, null, app, new object[] { false });
                wt.InvokeMember("DisplayAlerts", BindingFlags.SetProperty, null, app, new object[] { 0 });
                docs = wt.InvokeMember("Documents", BindingFlags.GetProperty, null, app, null);
                Type dt = docs.GetType();
                // Open(FileName, ConfirmConversions=false, ReadOnly=true, ...) — Word fills the remaining optional args.
                doc = dt.InvokeMember("Open", BindingFlags.InvokeMethod, null, docs, new object[] { src, false, true });
                // wdExportFormatPDF = 17
                doc.GetType().InvokeMember("ExportAsFixedFormat", BindingFlags.InvokeMethod, null, doc, new object[] { dst, 17 });
            }
            finally
            {
                if (doc != null)
                {
                    try { doc.GetType().InvokeMember("Close", BindingFlags.InvokeMethod, null, doc, new object[] { false }); }
                    catch (Exception __ex) { Log.Swallow(__ex); }
                }
                if (app != null)
                {
                    try { wt.InvokeMember("Quit", BindingFlags.InvokeMethod, null, app, new object[] { false }); }
                    catch (Exception __ex) { Log.Swallow(__ex); }
                }
                SafeRelease(doc);
                SafeRelease(docs);
                SafeRelease(app);
            }
            if (!File.Exists(dst) || new FileInfo(dst).Length < 100)
            {
                err = "未生成 PDF（Word 可能无法打开该文件）";
                dst = null;
                return false;
            }
            return true;
        }
        catch (Exception ex)
        {
            err = ex.Message;
            dst = null;
            return false;
        }
    }

    static ImageCodecInfo JpegEncoder()
    {
        ImageCodecInfo[] all = ImageCodecInfo.GetImageEncoders();
        for (int i = 0; i < all.Length; i++)
            if (all[i].FormatID == ImageFormat.Jpeg.Guid) return all[i];
        return null;
    }

    public static bool ImageTo(string src, string op, out string dst, out string err)
    {
        dst = null; err = "";
        if (!Supports(src, op)) { err = "不支持的图片转换"; return false; }
        try
        {
            dst = TargetPath(src, op);
            using (Image img = Image.FromFile(src))
            {
                if (op == "jpg")
                {
                    using (Bitmap bmp = new Bitmap(img.Width, img.Height, PixelFormat.Format24bppRgb))
                    {
                        using (Graphics g = Graphics.FromImage(bmp))
                        {
                            g.Clear(Color.White);
                            g.DrawImage(img, new Rectangle(0, 0, img.Width, img.Height));
                        }
                        ImageCodecInfo enc = JpegEncoder();
                        if (enc == null) { bmp.Save(dst, ImageFormat.Jpeg); }
                        else
                        {
                            using (EncoderParameters ep = new EncoderParameters(1))
                            {
                                ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 90L);
                                bmp.Save(dst, enc, ep);
                            }
                        }
                    }
                }
                else
                {
                    img.Save(dst, ImageFormat.Png);
                }
            }
            if (!File.Exists(dst) || new FileInfo(dst).Length < 16)
            {
                err = "未生成图片";
                dst = null;
                return false;
            }
            return true;
        }
        catch (Exception ex)
        {
            err = ex.Message;
            try { if (dst != null && File.Exists(dst)) File.Delete(dst); } catch (Exception __ex) { Log.Swallow(__ex); }
            dst = null;
            return false;
        }
    }
}
