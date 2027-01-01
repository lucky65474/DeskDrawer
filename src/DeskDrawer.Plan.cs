using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Sh = System.Windows.Shapes;

// v105 整理计划：PlanCore（纯逻辑，可离线自检）+ DrawerWindow 的卡片/执行 UI
sealed class PlanTarget
{
    public string Box = "";
    public bool Skip;
    public bool WillCreate;
}

sealed class PlanFile
{
    public string Path;
    public string Name;
    public string Class;
    public string Reason;
}

sealed class PlanGroup
{
    public string Class;
    public string Box = "";
    public bool Skip;
    public bool WillCreate;
    public bool Checked = true;
    public bool Expanded;
    public List<PlanFile> Items = new List<PlanFile>();
}

sealed class PlanHint
{
    public string Class = "";
    public string Kw = "";
}

sealed class PlanMove
{
    public string Src;
    public string Name;
    public string DestDir;
    public string Box;
    public bool IsNewBox;
    public string FinalPath;
}

static class PlanCore
{
    public const string DefaultClass = "未分类";

    static readonly string[] CertKw = { "证书", "证明", "奖状", "荣誉", "资格", "合格", "认证", "获奖" };
    static readonly string[] ReportKw = { "测评", "评测", "测试", "检测", "报告", "调研", "问卷", "实验", "验收", "分析" };
    static readonly string[] ImageExts = { ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp", ".tif", ".tiff", ".ico", ".svg", ".heic", ".avif" };
    static readonly string[] AudioExts = { ".mp3", ".wav", ".flac", ".m4a", ".aac", ".ogg", ".ape", ".wma" };
    static readonly Regex XmlTag = new Regex("<[^>]+>", RegexOptions.Compiled);
    static readonly Regex Spaces = new Regex("\\s+", RegexOptions.Compiled);
    static readonly object _cacheLock = new object();
    static readonly Dictionary<string, string> _hintCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    static bool IsImageExt(string ext) { return Array.IndexOf(ImageExts, ext) >= 0; }
    public static bool IsDocExt(string ext)
    {
        return ext == ".docx" || ext == ".xlsx" || ext == ".pptx" || ext == ".txt" || ext == ".md";
    }
    static bool IsModExt(string ext)
    {
        return ext == ".mod" || ext == ".jar" || ext == ".pak" || ext == ".dll" || ext == ".zip" || ext == ".rar" || ext == ".7z";
    }
    static bool IsArchiveExt(string ext) { return ext == ".zip" || ext == ".rar" || ext == ".7z"; }

    static bool HasAny(string hayLower, string[] kws)
    {
        for (int i = 0; i < kws.Length; i++)
            if (hayLower.IndexOf(kws[i], StringComparison.OrdinalIgnoreCase) >= 0) return true;
        return false;
    }

    static string FirstHit(string hayLower, string[] kws)
    {
        for (int i = 0; i < kws.Length; i++)
            if (hayLower.IndexOf(kws[i], StringComparison.OrdinalIgnoreCase) >= 0) return kws[i];
        return "";
    }

    public static PlanHint DetectNameHint(string name)
    {
        PlanHint h = new PlanHint();
        string n = (name ?? "").ToLowerInvariant();
        string ext = "";
        try { ext = Path.GetExtension(n); } catch (Exception __ex) { Log.Swallow(__ex); }
        bool certExt = IsDocExt(ext) || IsImageExt(ext) || ext == ".cer" || ext == ".crt" || ext == ".p7b" || ext == ".p12" || ext == ".pfx";
        if (certExt && HasAny(n, CertKw)) { h.Class = "证书"; h.Kw = "名称关键词"; return h; }
        if (IsDocExt(ext) && HasAny(n, ReportKw)) { h.Class = "测评报告"; h.Kw = "名称关键词"; return h; }
        if (IsModExt(ext))
        {
            string[] modKw = { "mod", "模组", "材质", "光影", "shader", "resourcepack", "datapack" };
            bool hit = HasAny(n, modKw);
            if (!hit && IsArchiveExt(ext) && (n.IndexOf("整合", StringComparison.Ordinal) >= 0 || n.IndexOf("客户端", StringComparison.Ordinal) >= 0)) hit = true;
            if (hit) { h.Class = "游戏模组"; h.Kw = "名称关键词"; return h; }
        }
        return h;
    }


    static string Clean(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return "";
        string t = XmlTag.Replace(raw, " ");
        try { t = System.Net.WebUtility.HtmlDecode(t); } catch (Exception __ex) { Log.Swallow(__ex); }
        t = Spaces.Replace(t, " ");
        return t;
    }

    static void AppendEntry(ZipArchive za, ZipArchiveEntry e, StringBuilder sb, int maxChars)
    {
        if (e == null || e.Length > 8L * 1024 * 1024) return;
        try
        {
            using (Stream s = e.Open())
            using (StreamReader rd = new StreamReader(s, Encoding.UTF8, true))
            {
                char[] buf = new char[8192];
                int total = 0;
                while (total < maxChars)
                {
                    int want = Math.Min(buf.Length, maxChars - total);
                    int n = rd.Read(buf, 0, want);
                    if (n <= 0) break;
                    sb.Append(buf, 0, n);
                    total += n;
                }
                sb.Append(' ');
            }
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

    static string ReadZipText(string path, string ext)
    {
        StringBuilder sb = new StringBuilder();
        using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (ZipArchive za = new ZipArchive(fs, ZipArchiveMode.Read))
        {
            if (ext == ".docx")
            {
                AppendEntry(za, za.GetEntry("word/document.xml"), sb, 2 * 1024 * 1024);
            }
            else if (ext == ".xlsx")
            {
                AppendEntry(za, za.GetEntry("xl/sharedStrings.xml"), sb, 1024 * 1024);
                int n = 0;
                for (int i = 0; i < za.Entries.Count; i++)
                {
                    ZipArchiveEntry e = za.Entries[i];
                    if (e.FullName.StartsWith("xl/worksheets/sheet", StringComparison.OrdinalIgnoreCase)
                        && e.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
                    {
                        AppendEntry(za, e, sb, 512 * 1024);
                        n++;
                        if (n >= 8 || sb.Length > 2 * 1024 * 1024) break;
                    }
                }
            }
            else
            {
                int n = 0;
                for (int i = 0; i < za.Entries.Count; i++)
                {
                    ZipArchiveEntry e = za.Entries[i];
                    if (e.FullName.StartsWith("ppt/slides/slide", StringComparison.OrdinalIgnoreCase)
                        && e.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
                    {
                        AppendEntry(za, e, sb, 256 * 1024);
                        n++;
                        if (n >= 24 || sb.Length > 2 * 1024 * 1024) break;
                    }
                }
            }
        }
        return sb.ToString();
    }

    static string ReadPlain(string path)
    {
        using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (StreamReader rd = new StreamReader(fs, Encoding.UTF8, true))
        {
            char[] buf = new char[8192];
            StringBuilder sb = new StringBuilder();
            int total = 0;
            while (total < 262144)
            {
                int n = rd.Read(buf, 0, Math.Min(buf.Length, 262144 - total));
                if (n <= 0) break;
                sb.Append(buf, 0, n);
                total += n;
            }
            return sb.ToString();
        }
    }


    // v106d: 正文检测（证书→测评报告内置词 + 用户自定义过关键词的其它类；规则变化会使缓存失效）
    public static PlanHint DetectContentHint(string name, string path, bool readDoc, bool useCache, Settings s)
    {
        string ext = (name ?? "").ToLowerInvariant();
        try { ext = Path.GetExtension(ext); } catch (Exception __ex) { Log.Swallow(__ex); }
        if (!readDoc || !IsDocExt(ext)) return new PlanHint();
        string key = (path ?? "").ToLowerInvariant();
        try { FileInfo fi = new FileInfo(path); key = key + "|" + fi.LastWriteTimeUtc.Ticks + "|" + fi.Length; } catch (Exception __ex) { Log.Swallow(__ex); }
        key = key + "|r" + ClassifyRules.RuleSignature(s);
        if (useCache)
        {
            lock (_cacheLock)
            {
                string hit;
                if (_hintCache.TryGetValue(key, out hit))
                {
                    int bar = hit.IndexOf('|');
                    PlanHint ch = new PlanHint();
                    if (bar > 0) { ch.Class = hit.Substring(0, bar); ch.Kw = hit.Substring(bar + 1); }
                    return ch;
                }
            }
        }
        string raw = "";
        try
        {
            if (ext == ".docx" || ext == ".xlsx" || ext == ".pptx") raw = ReadZipText(path, ext);
            else raw = ReadPlain(path);
        }
        catch (Exception ex)
        {
            Log.Write("plan read fail " + name + " " + ex.GetType().Name);
            raw = "";
        }
        PlanHint res = new PlanHint();
        string kw;
        string cls = ClassifyRules.TextHint(Clean(raw), s, out kw);
        if (cls.Length > 0) { res.Class = cls; res.Kw = (kw.Length > 0 ? kw : "内容关键词"); }
        if (useCache)
        {
            lock (_cacheLock)
            {
                if (_hintCache.Count > 4096) _hintCache.Clear();
                _hintCache[key] = res.Class + "|" + res.Kw;
            }
        }
        return res;
    }

    /// <summary>整理计划专用（v146 从 ClassifyRules 下移到 PlanCore，去掉 ClassifyRules→PlanCore 反向依赖）：
    /// 手动覆盖 → 名称规则 → 正文关键词（可选）→ 扩展名兜底 → 未分类。</summary>
    public static string ClassifyFile(string name, string path, string ov, bool readDoc, bool useCache, Settings s, out string reason)
    {
        reason = "";
        if (!string.IsNullOrEmpty(ov) && ClassModel.IsMenuClass(ov)) { reason = "手动归类"; return ov; }
        if (string.IsNullOrEmpty(name)) { reason = "未能判断"; return "未分类"; }
        string ext = ClassifyRules.ExtOf(name);
        string cls;
        string nr;
        if (ClassifyRules.TryNameClass(name, s, out cls, out nr)) { reason = nr; return cls; }
        if (readDoc && !string.IsNullOrEmpty(path) && IsDocExt(ext))
        {
            PlanHint ph = DetectContentHint(name, path, true, useCache, s);
            if (ph != null && !string.IsNullOrEmpty(ph.Class))
            {
                reason = (ph.Kw.Length > 0 ? ph.Kw : "内容关键词");
                return ph.Class;
            }
        }
        string fb = ClassifyRules.FallbackClassOf(name);
        if (fb.Length > 0) { reason = "按文件类型"; return fb; }
        reason = "未能判断";
        return "未分类";
    }

    public static PlanFile ClassifyOne(string name, string path, string ov, bool readDoc, bool useCache)
    {
        return ClassifyOne(name, path, ov, readDoc, useCache, null);
    }

    public static PlanFile ClassifyOne(string name, string path, string ov, bool readDoc, bool useCache, Settings s)
    {
        PlanFile pf = new PlanFile();
        pf.Path = path;
        pf.Name = name;
        string why;
        pf.Class = ClassifyFile(name, path, ov, readDoc, useCache, s, out why);
        pf.Reason = why;
        return pf;
    }

    public static List<PlanFile> Scan(List<string> files, Dictionary<string, string> ov, bool readDoc)
    {
        return Scan(files, ov, readDoc, null);
    }

    public static List<PlanFile> Scan(List<string> files, Dictionary<string, string> ov, bool readDoc, Settings s)
    {
        List<PlanFile> list = new List<PlanFile>();
        if (files == null) return list;
        for (int i = 0; i < files.Count; i++)
        {
            string path = files[i];
            string name = "";
            try { name = Path.GetFileName(path); } catch (Exception __ex) { Log.Swallow(__ex); }
            if (string.IsNullOrEmpty(name)) continue;
            string o = null;
            if (ov != null) ov.TryGetValue(path, out o);
            list.Add(ClassifyOne(name, path, o, readDoc, true, s));
        }
        return list;
    }

    public static string NormBoxName(string raw, out string err)
    {
        err = "";
        string nm = (raw ?? "").Trim();
        if (nm.Length == 0) { err = "请填写收纳盒名称"; return ""; }
        char[] bad = Path.GetInvalidFileNameChars();
        for (int i = 0; i < nm.Length; i++)
        {
            char ch = nm[i];
            bool isBad = ch == '/' || ch == '\\';
            if (!isBad) for (int k = 0; k < bad.Length; k++) if (bad[k] == ch) { isBad = true; break; }
            if (isBad) { err = "名称不能包含 \\ / : * ? \" < > |"; return ""; }
        }
        if (nm.Length > 40) { err = "名称最多 40 个字"; return ""; }
        if (nm[nm.Length - 1] == '.' || nm[nm.Length - 1] == ' ') { err = "名称不能以点或空格结尾"; return ""; }
        string[] reserved = { "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9" };
        for (int i = 0; i < reserved.Length; i++)
            if (string.Equals(nm, reserved[i], StringComparison.OrdinalIgnoreCase)) { err = "这是系统保留名称"; return ""; }
        return nm;
    }

    public static string FindExistingBox(string shelf, string box)
    {
        try
        {
            if (string.IsNullOrEmpty(shelf) || string.IsNullOrEmpty(box) || !Directory.Exists(shelf)) return null;
            string[] dirs = Directory.GetDirectories(shelf);
            for (int i = 0; i < dirs.Length; i++)
            {
                string nm = Path.GetFileName(dirs[i]);
                if (string.Equals(nm, box, StringComparison.OrdinalIgnoreCase)) return nm;
            }
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        return null;
    }

    public static List<string> ListBoxes(string shelf)
    {
        List<string> list = new List<string>();
        try
        {
            if (string.IsNullOrEmpty(shelf) || !Directory.Exists(shelf)) return list;
            string[] dirs = Directory.GetDirectories(shelf);
            for (int i = 0; i < dirs.Length; i++) list.Add(Path.GetFileName(dirs[i]));
            list.Sort(delegate(string a, string b) { return string.Compare(a, b, StringComparison.OrdinalIgnoreCase); });
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        return list;
    }

    public static PlanTarget TargetOf(string cls, Settings s)
    {
        PlanTarget t = new PlanTarget();
        string box = null;
        bool mapped = s != null && s.BoxMap != null && s.BoxMap.TryGetValue(cls, out box);
        if (mapped)
        {
            if (string.IsNullOrEmpty(box)) { t.Skip = true; return t; }
        }
        else
        {
            if (cls == "未分类") { t.Skip = true; return t; }
            box = cls;
        }
        string shelf = s != null ? s.ShelfPath : "";
        string exist = FindExistingBox(shelf, box);
        if (exist != null) { t.Box = exist; t.WillCreate = false; }
        else { t.Box = box; t.WillCreate = true; }
        return t;
    }

    public static List<PlanGroup> GroupPlan(List<PlanFile> files, Settings s)
    {
        List<PlanGroup> groups = new List<PlanGroup>();
        if (files == null) return groups;
        for (int gi = 0; gi < Classify.Groups.Length; gi++)
        {
            string cls = Classify.Groups[gi];
            if (cls == "文件夹") continue;
            PlanGroup g = new PlanGroup();
            g.Class = cls;
            for (int i = 0; i < files.Count; i++)
            {
                PlanFile f = files[i];
                if (f != null && f.Class == cls) g.Items.Add(f);
            }
            if (g.Items.Count == 0) continue;
            g.Items.Sort(delegate(PlanFile a, PlanFile b) { return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase); });
            PlanTarget t = TargetOf(cls, s);
            g.Box = t.Box; g.Skip = t.Skip; g.WillCreate = t.WillCreate; g.Checked = !t.Skip;
            groups.Add(g);
        }
        return groups;
    }
}

partial class DrawerWindow
{
    FrameworkElement _planRoot;
    bool _planRunning;
    bool _planRulesView;
    bool _planScanning;

    PlanController _planCtl;
    PlanController PlanCtl
    {
        get
        {
            if (_planCtl == null) _planCtl = new PlanController(this);
            return _planCtl;
        }
    }

    internal void UpdatePlanEntry() { PlanCtl.UpdatePlanEntry(); }
    internal static bool IsPlanCandidate(string path) { return PlanController.IsPlanCandidate(path); }
    internal List<string> PlanDesktopFiles() { return PlanCtl.PlanDesktopFiles(); }
    internal bool PlanPanelBusy() { return PlanCtl.PlanPanelBusy(); }
    internal void OpenPlanCard() { PlanCtl.OpenPlanCard(); }
    internal void ClosePlanForReset() { PlanCtl.ClosePlanForReset(); }
    internal void RebuildPlanCard() { PlanCtl.RebuildPlanCard(); }
}
