using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

/// <summary>
/// v106d: 统一分类规则（文件页分组 / 整理计划 / 智能建议共用同一套判定）。
/// 判定顺序：手动归类 → 证书专用扩展名 → 名称关键词（证书/测评报告/游戏模组 → 学习/课程视频/工具/图片/音频）
/// → 文档正文关键词（仅在开启「整理时读取文档正文」时）→ 扩展名兜底 → 未分类。
/// 用户可在「整理规则 › 改关键词」覆盖内置关键词（空=恢复内置），持久化到 Settings.RuleKw（ini: rulekw=类|B64(关键词)）。
/// </summary>
static class ClassifyRules
{
    // 名称关键词的检查顺序（证书/测评报告/游戏模组必须先于兜底类型）；模型在 ClassModel（L0）
    public static readonly string[] EditableClasses = ClassModel.EditableClasses;
    static readonly string[] TextStrongClasses = { "证书", "测评报告" };

    static readonly string[] DocLikeExts = { ".doc", ".docx", ".xls", ".xlsx", ".csv", ".ppt", ".pptx", ".pdf", ".txt", ".md" };
    static readonly string[] CertExts = { ".cer", ".crt", ".p7b", ".p12", ".pfx" };
    static readonly string[] ImageExts = { ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp", ".tif", ".tiff", ".ico", ".svg", ".heic", ".avif" };
    static readonly string[] AudioExts = { ".mp3", ".wav", ".flac", ".m4a", ".aac", ".ogg", ".ape", ".wma" };
    static readonly string[] VideoExts = { ".mp4", ".mkv", ".mov", ".avi", ".webm", ".wmv", ".m4v" };
    static readonly string[] StudyExts = { ".xlsx", ".xls", ".csv", ".doc", ".docx", ".ppt", ".pptx", ".pdf", ".txt", ".md" };
    static readonly string[] ToolExts = { ".zip", ".rar", ".7z", ".exe", ".msi" };
    static readonly string[] ModExts = { ".mod", ".jar", ".pak", ".dll", ".zip", ".rar", ".7z" };

    public static bool IsEditableClass(string cls)
    {
        return ClassModel.IsEditableClass(cls);
    }

    public static string DefaultKeywords(string cls)
    {
        return ClassModel.DefaultKeywords(cls);
    }

    public static string NormalizeKw(string raw)
    {
        return ClassModel.NormalizeKw(raw);
    }

    public static string UserKeywords(Settings s, string cls)
    {
        if (s == null || s.RuleKw == null || string.IsNullOrEmpty(cls)) return "";
        string raw;
        if (!s.RuleKw.TryGetValue(cls, out raw)) return "";
        return raw ?? "";
    }

    public static string EffectiveKeywords(Settings s, string cls)
    {
        string u = UserKeywords(s, cls);
        return u.Trim().Length > 0 ? u : DefaultKeywords(cls);
    }

    public static bool IsCustom(Settings s, string cls)
    {
        return UserKeywords(s, cls).Trim().Length > 0;
    }

    /// <summary>写入用户关键词（规范化后）。留空或与内置相同 → 删除覆盖并恢复内置；返回最终生效的关键词串。</summary>
    public static string SetKeywords(Settings s, string cls, string raw)
    {
        if (s == null || string.IsNullOrEmpty(cls)) return "";
        if (s.RuleKw == null) s.RuleKw = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string norm = NormalizeKw(raw);
        string def = NormalizeKw(DefaultKeywords(cls));
        if (norm.Length == 0 || string.Equals(norm, def, StringComparison.OrdinalIgnoreCase))
        {
            s.RuleKw.Remove(cls);
            return def;
        }
        s.RuleKw[cls] = norm;
        return norm;
    }

    public static string RuleSignature(Settings s)
    {
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < EditableClasses.Length; i++)
        {
            string cls = EditableClasses[i];
            sb.Append(cls).Append(':').Append(EffectiveKeywords(s, cls)).Append('|');
        }
        return sb.ToString();
    }

    public static string ExtOf(string name)
    {
        try { return (Path.GetExtension(name ?? "") ?? "").ToLowerInvariant(); }
        catch (Exception) { return ""; }
    }

    static bool InExt(string[] exts, string ext)
    {
        return !string.IsNullOrEmpty(ext) && Array.IndexOf(exts, ext) >= 0;
    }

    static string FirstHit(string low, string kws)
    {
        if (string.IsNullOrEmpty(low) || string.IsNullOrEmpty(kws)) return "";
        string[] arr = kws.Split('|');
        for (int i = 0; i < arr.Length; i++)
        {
            string kw = (arr[i] ?? "").Trim().ToLowerInvariant();
            if (kw.Length == 0) continue;
            if (low.IndexOf(kw, StringComparison.Ordinal) >= 0) return kw;
        }
        return "";
    }

    static bool NameGate(string cls, string ext)
    {
        if (cls == "证书") return InExt(DocLikeExts, ext) || InExt(ImageExts, ext) || InExt(CertExts, ext);
        if (cls == "测评报告") return InExt(DocLikeExts, ext);
        if (cls == "游戏模组") return InExt(ModExts, ext);
        return true;
    }

    static string HitNameClass(string low, string ext, Settings s)
    {
        for (int i = 0; i < EditableClasses.Length; i++)
        {
            string cls = EditableClasses[i];
            string kws = EffectiveKeywords(s, cls);
            if (kws.Length == 0) continue;
            if (!NameGate(cls, ext)) continue;
            if (FirstHit(low, kws).Length > 0) return cls;
        }
        return "";
    }

    static string FallbackClass(string ext)
    {
        if (InExt(StudyExts, ext)) return "学习";
        if (InExt(VideoExts, ext)) return "课程视频";
        if (InExt(ToolExts, ext)) return "工具";
        if (InExt(ImageExts, ext)) return "图片";
        if (InExt(AudioExts, ext)) return "音频";
        return "";
    }

    /// <summary>只看证书扩展名 / 名称关键词（不含扩展名兜底）：命中返回 true。</summary>
    public static bool TryNameClass(string name, Settings s, out string cls, out string reason)
    {
        cls = ""; reason = "";
        if (string.IsNullOrEmpty(name)) return false;
        string ext = ExtOf(name);
        string low = name.ToLowerInvariant();
        if (InExt(CertExts, ext)) { cls = "证书"; reason = "按文件类型"; return true; }
        string h = HitNameClass(low, ext, s);
        if (h.Length > 0) { cls = h; reason = "名称关键词"; return true; }
        return false;
    }

    /// <summary>扩展名兜底（学习/课程视频/工具/图片/音频），没有命中返回空串。</summary>
    public static string FallbackClassOf(string name)
    {
        if (string.IsNullOrEmpty(name)) return "";
        return FallbackClass(ExtOf(name));
    }

    /// <summary>只看文件名+扩展名+用户规则（不读正文）：文件页分组 / 智能建议 / BucketOf 兼容层。</summary>
    public static string ClassifyName(string name, Settings s, out string reason)
    {
        reason = "";
        if (string.IsNullOrEmpty(name)) return "";
        string cls;
        if (TryNameClass(name, s, out cls, out reason)) return cls;
        string fb = FallbackClassOf(name);
        if (fb.Length > 0) { reason = "按文件类型"; return fb; }
        return "";
    }

    /// <summary>文档正文关键词：内置只保留 证书→测评报告（与原行为一致）；用户自定义过关键词的其他类也参与正文命中。</summary>
    public static string TextHint(string txt, Settings s, out string kw)
    {
        kw = "";
        if (string.IsNullOrEmpty(txt)) return "";
        string low = txt.ToLowerInvariant();
        for (int i = 0; i < TextStrongClasses.Length; i++)
        {
            string cls = TextStrongClasses[i];
            string hit = FirstHit(low, EffectiveKeywords(s, cls));
            if (hit.Length > 0) { kw = "正文含「" + hit + "」"; return cls; }
        }
        if (s != null && s.RuleKw != null)
        {
            for (int i = 0; i < EditableClasses.Length; i++)
            {
                string cls = EditableClasses[i];
                if (cls == "证书" || cls == "测评报告") continue;
                string user = UserKeywords(s, cls);
                if (user.Length == 0) continue;
                string hit = FirstHit(low, user);
                if (hit.Length > 0) { kw = "正文含「" + hit + "」"; return cls; }
            }
        }
        return "";
    }
}
