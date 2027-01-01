using System;
using System.Collections.Generic;
using System.IO;

/// <summary>
/// v104: 文件智能归类（供整理计划与右键「归类为」使用）。
/// v232: 文件页不再自动按此分组显示，统一由画布分组；无画布即平铺。
/// 优先用用户在文件页右键选择的归类（Settings.ClassOv），其次沿用「智能建议」的分桶
/// （DrawerWindow.BucketOf：扩展名 + 文件名关键词），图片/音频按类型兜底，其余归「未分类」。
/// 所有逻辑都是纯函数，方便 SelfTest 断言。
/// </summary>
static class Classify
{
    public const string DirGroup = ClassModel.DirGroup;
    public const string OtherGroup = ClassModel.OtherGroup;
    public const string ImgGroup = ClassModel.ImgGroup;
    public const string AudioGroup = ClassModel.AudioGroup;

    // 文件页分组顺序（固定，空组不显示）
    public static readonly string[] Groups = ClassModel.Groups;

    // 右键「归类为」里可选的组（不含文件夹）
    public static readonly string[] MenuClasses = ClassModel.MenuClasses;

    static readonly string[] ImageExts = new string[]
    {
        ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp", ".tif", ".tiff", ".ico", ".svg", ".heic", ".avif"
    };

    static readonly string[] AudioExts = new string[]
    {
        ".mp3", ".wav", ".flac", ".m4a", ".aac", ".ogg", ".ape", ".wma"
    };

    public static bool IsMenuClass(string g)
    {
        return ClassModel.IsMenuClass(g);
    }

    /// <summary>单个条目应归入哪一组</summary>
    public static string ClassOf(FileItem it, Settings s)
    {
        if (it == null) return OtherGroup;
        if (it.Virtual != null) return OtherGroup;
        if (it.IsDir) return DirGroup;
        string ov = null;
        try
        {
            if (s != null && s.ClassOv != null && it.Path != null) s.ClassOv.TryGetValue(it.Path, out ov);
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        if (!string.IsNullOrEmpty(ov) && IsMenuClass(ov)) return ov;
        string b = "";
        string __why = "";
        try { b = ClassifyRules.ClassifyName(it.Name, s, out __why); }
        catch (Exception __ex) { Log.Swallow(__ex); }
        if (!string.IsNullOrEmpty(b) && IsMenuClass(b)) return b;
        return OtherGroup;
    }

    /// <summary>把归类覆盖随改名/移动一起迁移（目录时连同其下所有子路径）。返回迁移条数。</summary>
    public static int MoveOverride(Settings s, string oldPath, string newPath)
    {
        return MoveOverride(s, oldPath, newPath, true);
    }

    public static int MoveOverride(Settings s, string oldPath, string newPath, bool persist)
    {
        if (s == null || s.ClassOv == null || string.IsNullOrEmpty(oldPath) || string.IsNullOrEmpty(newPath)) return 0;
        if (string.Equals(oldPath, newPath, StringComparison.OrdinalIgnoreCase)) return 0;
        int n = 0;
        try
        {
            string oldPrefix = oldPath.TrimEnd('\\') + "\\";
            string newPrefix = newPath.TrimEnd('\\') + "\\";
            List<KeyValuePair<string, string>> moves = new List<KeyValuePair<string, string>>();
            foreach (KeyValuePair<string, string> kv in s.ClassOv)
            {
                if (string.Equals(kv.Key, oldPath, StringComparison.OrdinalIgnoreCase))
                    moves.Add(new KeyValuePair<string, string>(kv.Key, newPath));
                else if (kv.Key.StartsWith(oldPrefix, StringComparison.OrdinalIgnoreCase))
                    moves.Add(new KeyValuePair<string, string>(kv.Key, newPrefix + kv.Key.Substring(oldPrefix.Length)));
            }
            if (moves.Count == 0) return 0;
            for (int i = 0; i < moves.Count; i++)
            {
                string cls;
                if (!s.ClassOv.TryGetValue(moves[i].Key, out cls)) continue;
                s.ClassOv.Remove(moves[i].Key);
                s.ClassOv[moves[i].Value] = cls;
                n++;
            }
            if (n > 0 && persist)
            {
                s.Save();
                Log.Write("classov migrate " + oldPath + " -> " + newPath + " n=" + n);
            }
        }
        catch (Exception ex) { Log.Write("classov migrate fail " + ex.Message); }
        return n;
    }
}
