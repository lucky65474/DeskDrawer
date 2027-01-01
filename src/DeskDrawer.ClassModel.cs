using System;
using System.Collections.Generic;
using System.Text;

/// <summary>
/// v146 架构解耦：分类体系的纯模型层（组名 / 可编辑类目 / 用户关键词规范化）。
/// 放在最底层：Settings 的 ini 读写校验、Classify / ClassifyRules、整理计划都只依赖它，
/// 避免 Settings ↔ ClassifyRules 互相引用。规则判定（ClassifyName / TextHint 等）仍在 ClassifyRules。
/// </summary>
static class ClassModel
{
    public const string DirGroup = "文件夹";
    public const string OtherGroup = "未分类";
    public const string ImgGroup = "图片";
    public const string AudioGroup = "音频";

    // 文件页分组顺序（固定，空组不显示）
    public static readonly string[] Groups = new string[]
    {
        "文件夹", "测评报告", "证书", "学习", "课程视频", "游戏模组", "工具", "图片", "音频", "未分类"
    };

    // 右键「归类为」里可选的组（不含文件夹）
    public static readonly string[] MenuClasses = new string[]
    {
        "测评报告", "证书", "学习", "课程视频", "游戏模组", "工具", "图片", "音频", "未分类"
    };

    // 名称关键词的检查顺序（证书/测评报告/游戏模组必须先于兜底类型）
    public static readonly string[] EditableClasses = { "证书", "测评报告", "游戏模组", "学习", "课程视频", "工具", "图片", "音频" };

    static readonly Dictionary<string, string> Builtin = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        { "证书", "证书|证明|奖状|荣誉|资格|合格|认证|获奖" },
        { "测评报告", "测评|评测|测试|检测|报告|调研|问卷|实验|验收|分析" },
        { "游戏模组", "mod|模组|材质|光影|shader|resourcepack|datapack|整合|客户端" }
    };

    public static bool IsMenuClass(string g)
    {
        if (string.IsNullOrEmpty(g)) return false;
        for (int i = 0; i < MenuClasses.Length; i++)
            if (string.Equals(MenuClasses[i], g, StringComparison.Ordinal)) return true;
        return false;
    }

    public static bool IsEditableClass(string cls)
    {
        if (string.IsNullOrEmpty(cls)) return false;
        return Array.IndexOf(EditableClasses, cls) >= 0;
    }

    public static string DefaultKeywords(string cls)
    {
        if (string.IsNullOrEmpty(cls)) return "";
        string kws;
        return Builtin.TryGetValue(cls, out kws) ? kws : "";
    }

    public static string NormalizeKw(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return "";
        List<string> words = new List<string>();
        StringBuilder cur = new StringBuilder();
        for (int i = 0; i <= raw.Length; i++)
        {
            char c = i < raw.Length ? raw[i] : '|';
            bool sep = i == raw.Length || c == '|' || c == ',' || c == '，' || c == ';' || c == '；' || c == '、' || c == '\n' || c == '\r';
            if (!sep) { cur.Append(c); continue; }
            string w = cur.ToString().Trim();
            cur.Length = 0;
            if (w.Length == 0) continue;
            if (w.Length > 40) w = w.Substring(0, 40).Trim();
            if (w.Length == 0) continue;
            bool dup = false;
            for (int k = 0; k < words.Count; k++)
                if (string.Equals(words[k], w, StringComparison.OrdinalIgnoreCase)) { dup = true; break; }
            if (dup) continue;
            words.Add(w);
            if (words.Count >= 32) break;
        }
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < words.Count; i++)
        {
            if (sb.Length > 0) sb.Append('|');
            sb.Append(words[i]);
        }
        if (sb.Length > 320) sb.Length = 320;
        return sb.ToString();
    }
}
