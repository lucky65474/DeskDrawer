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


static class Tags
{
    public const int NameMax = 16;
    public static readonly string[] Presets = { LegacyHex.XFF5C5C, LegacyHex.XFF9F43, LegacyHex.XFFD93D, LegacyHex.X2ED573, LegacyHex.X4DA6FF, LegacyHex.X7B61FF, LegacyHex.XFF6FB5, LegacyHex.X9AA7B8 };
    static readonly Dictionary<string, TagInfo> _map = new Dictionary<string, TagInfo>(StringComparer.OrdinalIgnoreCase);
    static bool _loaded;
    internal static int Version;

    public static string FilePath
    {
        get { return System.IO.Path.Combine(Settings.Dir, "tags.txt"); }
    }

    static void Ensure()
    {
        if (_loaded) return;
        _loaded = true;
        try
        {
            if (!File.Exists(FilePath)) return;
            foreach (string line in File.ReadAllLines(FilePath))
            {
                string[] p = line.Split('\t');
                if (p.Length < 2) continue;
                string path = UnKey(p[0]);
                if (string.IsNullOrEmpty(path)) continue;
                TagInfo t = new TagInfo();
                t.Color = p[1].Trim();
                t.Name = p.Length > 2 ? p[2] : "";
                if (t.Color.Length > 0) _map[path] = t;
            }
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

    public static TagInfo Get(string path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        Ensure();
        TagInfo t;
        return _map.TryGetValue(path, out t) ? t : null;
    }

    public static void Set(string path, string color, string name)
    {
        if (string.IsNullOrEmpty(path)) return;
        Ensure();
        if (string.IsNullOrEmpty(color)) { _map.Remove(path); Save(); return; }
        TagInfo t = new TagInfo();
        t.Color = color;
        t.Name = CleanName(name);
        _map[path] = t;
        Save();
    }

    // v250-invariants: 标签名去控制符（制表/回车/换行替换为空格）保证 tags.txt 行往返一致（I-TAG）。
    internal static string CleanName(string name)
    {
        if (name == null) return "";
        return name.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
    }

    public static void Remove(string path)
    {
        Ensure();
        if (_map.Remove(path)) Save();
    }

    public static void Move(string oldPath, string newPath)
    {
        Ensure();
        TagInfo t;
        if (_map.TryGetValue(oldPath, out t))
        {
            _map.Remove(oldPath);
            _map[newPath] = t;
            Save();
        }
    }

    // v106: 标签作为一等筛选/搜索来源。返回所有起过名字的标签（去重、忽略大小写排序）。
    public static List<string> AllNames()
    {
        Ensure();
        HashSet<string> set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (KeyValuePair<string, TagInfo> kv in _map)
            if (kv.Value != null && !string.IsNullOrEmpty(kv.Value.Name)) set.Add(kv.Value.Name);
        List<string> list = new List<string>(set);
        list.Sort(StringComparer.OrdinalIgnoreCase);
        return list;
    }

    public static bool HasName(string path, string name)
    {
        if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(name)) return false;
        TagInfo t = Get(path);
        return t != null && string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase);
    }

    static void Save()
    {
        try
        {
            Directory.CreateDirectory(Settings.Dir);
            List<string> lines = new List<string>();
            foreach (KeyValuePair<string, TagInfo> kv in _map)
                lines.Add(Key(kv.Key) + "\t" + kv.Value.Color + "\t" + (kv.Value.Name ?? ""));
            File.WriteAllLines(FilePath, lines.ToArray());
            Version++;
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

    static string Key(string path)
    {
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(path)).Replace('+', '-').Replace('/', '_').TrimEnd('=');
    }

    static string UnKey(string k)
    {
        try
        {
            string s = k.Replace('-', '+').Replace('_', '/');
            while (s.Length % 4 != 0) s += "=";
            return Encoding.UTF8.GetString(Convert.FromBase64String(s));
        }
        catch { return null; }
    }
}
