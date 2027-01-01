using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;


/// <summary>
/// v109: 画布数据层。画布只是「视图分组」，不改磁盘文件位置。
/// 应用(scope=app)与文件(scope=file)两套画布集合彼此独立；一个 item 最多属于一块画布。
/// 持久化：%APPDATA%\DeskDrawer\canvases.json（UTF-8 无 BOM，先写 tmp 再替换）。
/// </summary>
class CanvasDef
{
    public string Id;
    public string Name;
    public string Scope;
    public int Order;
}

static class CanvasStore
{
    public const string ScopeApp = "app";
    public const string ScopeFile = "file";
    public const string FilterUngrouped = "__ungrouped__";
    const string FileName = "canvases.json";
    internal static int Version;
    static readonly string[] Palette = new string[] { LegacyHex.X7FB4FF, LegacyHex.XF2A65A, LegacyHex.X6FD3A8, LegacyHex.XC792EA, LegacyHex.XF0788C, LegacyHex.X5AD1D6, LegacyHex.XE8C86A, LegacyHex.X9AA8FF };

    static List<CanvasDef> _defs = new List<CanvasDef>();
    static Dictionary<string, string> _map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    static bool _loaded;
    static string _dirOverride;
    static HashSet<string> _builtinOff = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    // v236：4 块内置文件画布（默认自带、工作台可启停）；只自动归类文件页未分组项，不含程序与安装包。
    public const string BuiltinPhoto = "bi_photo";
    public const string BuiltinDoc = "bi_doc";
    public const string BuiltinMedia = "bi_media";
    public const string BuiltinArchive = "bi_archive";
    public static readonly string[] BuiltinIds = new string[] { BuiltinPhoto, BuiltinDoc, BuiltinMedia, BuiltinArchive };
    public static readonly string[] BuiltinNames = new string[] { "图片与照片", "文档", "音视频", "压缩包" };
    static readonly string[] BuiltinExts = new string[]
    {
        "jpg jpeg jfif png gif bmp webp tif tiff heic heif avif svg ico raw cr2 cr3 nef arw dng psd",
        "doc docx docm dot dotx xls xlsx xlsm xlsb csv ppt pptx pptm pps ppsx pdf txt md markdown rtf odt ods odp wps et dps epub mobi tex",
        "mp3 wav flac m4a aac ogg ape wma opus aiff alac mid midi mp4 mkv mov avi webm wmv m4v flv ts mpg mpeg 3gp rmvb m2ts vob",
        "zip rar 7z tar gz tgz bz2 tbz2 xz txz zst cab iso wim lzh"
    };

    public static string Dir
    {
        get
        {
            if (!string.IsNullOrEmpty(_dirOverride)) return _dirOverride;
            try { return Settings.Dir; } catch (Exception __ex) { Log.Swallow(__ex); }
            return Core.AppDataDir();
        }
    }

    public static string FilePath { get { return Path.Combine(Dir, FileName); } }

    static string MapKey(string scope, string key) { return (scope ?? "") + "|" + (key ?? ""); }

    static CanvasDef FindIn(List<CanvasDef> list, string scope, string id)
    {
        for (int i = 0; i < list.Count; i++)
            if (list[i].Scope == scope && list[i].Id == id) return list[i];
        return null;
    }

    static string JStr(Dictionary<string, object> d, string name)
    {
        object v;
        if (d == null || !d.TryGetValue(name, out v) || v == null) return "";
        if (v is string) return (string)v;
        if (v is double) return ((double)v).ToString("0", CultureInfo.InvariantCulture);
        if (v is bool) return ((bool)v) ? "true" : "false";
        return Convert.ToString(v, CultureInfo.InvariantCulture);
    }

    public static void Ensure() { if (!_loaded) Load(); }

    public static void Reload()
    {
        _loaded = false;
        _defs = new List<CanvasDef>();
        _map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        Load();
    }

    public static void Load()
    {
        _defs = new List<CanvasDef>();
        _map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        _builtinOff = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        _loaded = true;
        Version++;
        try
        {
            string p = FilePath;
            if (!File.Exists(p)) return;
            string text = File.ReadAllText(p, Encoding.UTF8);
            if (string.IsNullOrEmpty(text)) return;
            Dictionary<string, object> rd = MiniJson.Parse(text) as Dictionary<string, object>;
            if (rd == null) { Log.Write("canvas load fail (root not object)"); return; }
            object boObj;
            if (rd.TryGetValue("builtinOff", out boObj))
            {
                List<object> blist = boObj as List<object>;
                if (blist != null)
                    foreach (object o in blist)
                    {
                        string bid = ((o as string) ?? "").Trim();
                        if (IsBuiltin(bid)) _builtinOff.Add(bid);
                    }
            }
            List<CanvasDef> loaded = new List<CanvasDef>();
            object defsObj;
            if (rd.TryGetValue("canvases", out defsObj))
            {
                List<object> list = defsObj as List<object>;
                if (list != null)
                    foreach (object o in list)
                    {
                        Dictionary<string, object> d = o as Dictionary<string, object>;
                        if (d == null) continue;
                        CanvasDef cd = new CanvasDef();
                        cd.Id = JStr(d, "id").Trim();
                        cd.Name = JStr(d, "name").Trim();
                        cd.Scope = JStr(d, "scope").Trim();
                        int ord = 0;
                        int.TryParse(JStr(d, "order"), NumberStyles.Integer, CultureInfo.InvariantCulture, out ord);
                        cd.Order = ord;
                        if (cd.Id.Length == 0 || cd.Name.Length == 0) continue;
                        if (cd.Scope != ScopeApp && cd.Scope != ScopeFile) continue;
                        if (FindIn(loaded, cd.Scope, cd.Id) != null) continue;
                        loaded.Add(cd);
                    }
            }
            foreach (string sc in new string[] { ScopeApp, ScopeFile })
            {
                List<CanvasDef> sub = loaded.FindAll(delegate(CanvasDef c) { return c.Scope == sc; });
                sub.Sort(delegate(CanvasDef a, CanvasDef b)
                {
                    int r = a.Order.CompareTo(b.Order);
                    if (r != 0) return r;
                    return string.Compare(a.Name, b.Name, StringComparison.Ordinal);
                });
                for (int i = 0; i < sub.Count; i++) { sub[i].Order = i; _defs.Add(sub[i]); }
            }
            HashSet<string> valid = new HashSet<string>(StringComparer.Ordinal);
            foreach (CanvasDef c in _defs) valid.Add(MapKey(c.Scope, c.Id));
            object mapObj;
            if (rd.TryGetValue("map", out mapObj))
            {
                List<object> list = mapObj as List<object>;
                if (list != null)
                    foreach (object o in list)
                    {
                        Dictionary<string, object> d = o as Dictionary<string, object>;
                        if (d == null) continue;
                        string sc = JStr(d, "scope").Trim();
                        string key = JStr(d, "key");
                        string cid = JStr(d, "canvas").Trim();
                        if (key.Length == 0 || cid.Length == 0) continue;
                        if (sc != ScopeApp && sc != ScopeFile) continue;
                        bool isPlaceholder = sc == ScopeFile && cid == FilterUngrouped;
                        if (!isPlaceholder && !valid.Contains(MapKey(sc, cid))) continue;
                        _map[MapKey(sc, key)] = cid;
                    }
            }
            Log.Write("canvas load defs=" + _defs.Count + " map=" + _map.Count + " off=" + _builtinOff.Count);
        }
        catch (Exception ex) { Log.Write("canvas load fail " + ex.Message); }
    }

    static string JEsc(string s)
    {
        if (s == null) return "";
        StringBuilder sb = new StringBuilder(s.Length + 8);
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c == '\\') sb.Append("\\\\");
            else if (c == '"') sb.Append("\\\"");
            else if (c == '\n') sb.Append("\\n");
            else if (c == '\r') sb.Append("\\r");
            else if (c == '\t') sb.Append("\\t");
            else if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
            else sb.Append(c);
        }
        return sb.ToString();
    }

    public static void Save()
    {
        Ensure();
        Version++;
        try
        {
            string dir = Dir;
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            StringBuilder sb = new StringBuilder();
            sb.Append("{\n  \"version\": 1,\n  \"builtinOff\": [");
            bool firstOff = true;
            for (int bi = 0; bi < BuiltinIds.Length; bi++)
            {
                if (!_builtinOff.Contains(BuiltinIds[bi])) continue;
                if (!firstOff) sb.Append(", ");
                firstOff = false;
                sb.Append('"').Append(JEsc(BuiltinIds[bi])).Append('"');
            }
            sb.Append("],\n  \"canvases\": [\n");
            bool first = true;
            foreach (string sc in new string[] { ScopeApp, ScopeFile })
            {
                foreach (CanvasDef c in GetFor(sc))
                {
                    if (!first) sb.Append(",\n");
                    first = false;
                    sb.Append("    {\"scope\": \"").Append(JEsc(c.Scope)).Append("\", \"id\": \"").Append(JEsc(c.Id))
                      .Append("\", \"name\": \"").Append(JEsc(c.Name)).Append("\", \"order\": ").Append(c.Order.ToString(CultureInfo.InvariantCulture)).Append("}");
                }
            }
            sb.Append("\n  ],\n  \"map\": [\n");
            List<string> keys = new List<string>(_map.Keys);
            keys.Sort(StringComparer.OrdinalIgnoreCase);
            first = true;
            for (int i = 0; i < keys.Count; i++)
            {
                string mk = keys[i];
                int bar = mk.IndexOf('|');
                if (bar <= 0) continue;
                string sc = mk.Substring(0, bar);
                string key = mk.Substring(bar + 1);
                if (!first) sb.Append(",\n");
                first = false;
                sb.Append("    {\"scope\": \"").Append(JEsc(sc)).Append("\", \"key\": \"").Append(JEsc(key))
                  .Append("\", \"canvas\": \"").Append(JEsc(_map[mk])).Append("\"}");
            }
            sb.Append("\n  ]\n}\n");
            string p = FilePath;
            string tmp = p + ".tmp";
            File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
            if (File.Exists(p)) File.Delete(p);
            File.Move(tmp, p);
        }
        catch (Exception ex) { Log.Write("canvas save fail " + ex.Message); }
    }

    // ---------------- 查询 ----------------

    public static List<CanvasDef> GetFor(string scope)
    {
        Ensure();
        List<CanvasDef> r = _defs.FindAll(delegate(CanvasDef c) { return c.Scope == scope; });
        r.Sort(delegate(CanvasDef a, CanvasDef b)
        {
            int r1 = a.Order.CompareTo(b.Order);
            if (r1 != 0) return r1;
            return string.Compare(a.Name, b.Name, StringComparison.Ordinal);
        });
        return r;
    }

    public static CanvasDef Find(string scope, string id)
    {
        Ensure();
        if (string.IsNullOrEmpty(id)) return null;
        for (int i = 0; i < _defs.Count; i++)
            if (_defs[i].Scope == scope && _defs[i].Id == id) return _defs[i];
        return null;
    }

    public static string ColorOf(CanvasDef c)
    {
        if (c == null) return LegacyHex.X7F8FA8;
        List<CanvasDef> lst = GetFor(c.Scope);
        for (int i = 0; i < lst.Count; i++)
            if (lst[i].Id == c.Id) return Palette[i % Palette.Length];
        return Palette[0];
    }

    public static string ColorFor(string scope, string cid)
    {
        if (string.IsNullOrEmpty(cid) || cid == FilterUngrouped) return LegacyHex.X7F8FA8;
        CanvasDef c = Find(scope, cid);
        return c == null ? LegacyHex.X7F8FA8 : ColorOf(c);
    }

    public static string NameFor(string scope, string cid)
    {
        if (string.IsNullOrEmpty(cid) || cid == FilterUngrouped) return "未分组";
        CanvasDef c = Find(scope, cid);
        return c == null ? "未分组" : c.Name;
    }

    static string NewId(string scope)
    {
        for (int n = 0; n < 100; n++)
        {
            string id = "c" + Guid.NewGuid().ToString("N").Substring(0, 8);
            if (FindIn(_defs, scope, id) == null) return id;
        }
        return "c" + DateTime.Now.Ticks.ToString("x", CultureInfo.InvariantCulture);
    }

    static string UniqueName(string scope, string name, string exceptId)
    {
        name = (name ?? "").Trim();
        if (name.Length > 24) name = name.Substring(0, 24);
        bool clash = false;
        foreach (CanvasDef c in GetFor(scope))
        {
            if (exceptId != null && c.Id == exceptId) continue;
            if (string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)) { clash = true; break; }
        }
        if (!clash) return name;
        for (int i = 2; i < 100; i++)
        {
            string cand = name + " " + i;
            clash = false;
            foreach (CanvasDef c in GetFor(scope))
            {
                if (exceptId != null && c.Id == exceptId) continue;
                if (string.Equals(c.Name, cand, StringComparison.OrdinalIgnoreCase)) { clash = true; break; }
            }
            if (!clash) return cand;
        }
        return name + " " + DateTime.Now.Millisecond.ToString(CultureInfo.InvariantCulture);
    }

    // ---------------- 修改 ----------------

    public static CanvasDef Add(string scope, string name)
    {
        Ensure();
        if (scope != ScopeApp && scope != ScopeFile) return null;
        name = (name ?? "").Trim();
        if (name.Length == 0) return null;
        CanvasDef cd = new CanvasDef();
        cd.Id = NewId(scope);
        cd.Scope = scope;
        cd.Name = UniqueName(scope, name, null);
        cd.Order = GetFor(scope).Count;
        _defs.Add(cd);
        Save();
        Log.Write("canvas add scope=" + scope + " id=" + cd.Id + " name=" + cd.Name);
        return cd;
    }

    public static bool Rename(string scope, string id, string name)
    {
        Ensure();
        name = (name ?? "").Trim();
        if (name.Length == 0) return false;
        CanvasDef c = Find(scope, id);
        if (c == null) return false;
        string nn = UniqueName(scope, name, id);
        if (nn.Length == 0) return false;
        c.Name = nn;
        Save();
        Log.Write("canvas rename scope=" + scope + " id=" + id + " name=" + nn);
        return true;
    }

    /// <summary>删除画布=只解除分组，不删任何文件。</summary>
    public static bool Delete(string scope, string id)
    {
        Ensure();
        if (scope == ScopeFile && IsBuiltin(id)) return SetBuiltinEnabled(id, false);
        CanvasDef c = Find(scope, id);
        if (c == null) return false;
        _defs.Remove(c);
        List<string> rm = new List<string>();
        foreach (KeyValuePair<string, string> kv in _map)
        {
            int bar = kv.Key.IndexOf('|');
            if (bar <= 0) continue;
            if (kv.Key.Substring(0, bar) == scope && kv.Value == id) rm.Add(kv.Key);
        }
        foreach (string k in rm) _map.Remove(k);
        Renumber(scope);
        Save();
        Log.Write("canvas delete scope=" + scope + " id=" + id + " unassigned=" + rm.Count);
        return true;
    }

    static void Renumber(string scope)
    {
        List<CanvasDef> lst = GetFor(scope);
        for (int i = 0; i < lst.Count; i++) lst[i].Order = i;
    }

    public static bool Move(string scope, string id, int delta)
    {
        Ensure();
        List<CanvasDef> lst = GetFor(scope);
        int idx = -1;
        for (int i = 0; i < lst.Count; i++) if (lst[i].Id == id) { idx = i; break; }
        if (idx < 0) return false;
        return MoveTo(scope, id, idx + delta);
    }

    public static bool MoveTo(string scope, string id, int targetIndex)
    {
        Ensure();
        List<CanvasDef> lst = GetFor(scope);
        int idx = -1;
        for (int i = 0; i < lst.Count; i++) if (lst[i].Id == id) { idx = i; break; }
        if (idx < 0) return false;
        if (targetIndex < 0) targetIndex = 0;
        if (targetIndex > lst.Count - 1) targetIndex = lst.Count - 1;
        if (targetIndex == idx) return false;
        CanvasDef moved = lst[idx];
        lst.RemoveAt(idx);
        lst.Insert(targetIndex, moved);
        for (int i = 0; i < lst.Count; i++) lst[i].Order = i;
        Save();
        Log.Write("canvas move scope=" + scope + " id=" + id + " " + idx + " -> " + targetIndex);
        return true;
    }

    public static bool Reorder(string scope, List<string> ids)
    {
        Ensure();
        if (ids == null) return false;
        List<CanvasDef> lst = GetFor(scope);
        List<CanvasDef> sorted = new List<CanvasDef>();
        int ord = 0;
        foreach (string id in ids)
        {
            CanvasDef c = Find(scope, id);
            if (c == null || sorted.Contains(c)) continue;
            c.Order = ord++;
            sorted.Add(c);
        }
        foreach (CanvasDef c in lst)
        {
            if (sorted.Contains(c)) continue;
            c.Order = ord++;
            sorted.Add(c);
        }
        Save();
        return true;
    }

    // ---------------- item 映射 ----------------

    /// <summary>v131 Shell v2: item 的稳定 key——真实项=完整路径，虚拟项（此电脑/回收站/控制面板）="::"+Name。
    /// 虚拟项也允许归入画布（只写 canvases.json 映射、不移动磁盘），否则「全部 51 = 画布 20+18+13」无法守恒。</summary>
    public static string KeyOf(FileItem it)
    {
        if (it == null) return null;
        if (string.IsNullOrEmpty(it.Key)) return null;
        return it.Key;
    }

    public static string CanvasIdOfKey(string scope, string key)
    {
        Ensure();
        if (string.IsNullOrEmpty(key)) return "";
        string cid;
        if (_map.TryGetValue(MapKey(scope, key), out cid))
        {
            if (cid == FilterUngrouped) return "";
            if (Find(scope, cid) != null) return cid;
        }
        return AutoBuiltinForKey(scope, key);
    }

    public static string CanvasOf(string scope, FileItem it)
    {
        string key = KeyOf(it);
        if (key == null) return "";
        Ensure();
        string cid;
        if (_map.TryGetValue(MapKey(scope, key), out cid))
        {
            if (cid == FilterUngrouped) return "";
            if (Find(scope, cid) != null) return cid;
        }
        if (scope == ScopeFile && it.Virtual == null && !it.IsDir)
            return AutoBuiltinById(scope, key);
        return "";
    }

    public static bool Assign(string scope, FileItem it, string canvasId)
    {
        string key = KeyOf(it);
        if (key == null) return false;
        return AssignKey(scope, key, canvasId);
    }

    static bool AssignRaw(string scope, string key, string canvasId)
    {
        Ensure();
        string mk = MapKey(scope, key);
        if (string.IsNullOrEmpty(canvasId) || canvasId == FilterUngrouped)
        {
            // v236：自动归类项被手动移出时写入占位，之后不再被自动拉回（直到重新手动归类或停用内置）。
            if (scope == ScopeFile && AutoBuiltinForKey(scope, key).Length > 0)
            {
                string cur;
                if (_map.TryGetValue(mk, out cur) && cur == FilterUngrouped) return false;
                _map[mk] = FilterUngrouped;
                return true;
            }
            if (_map.Remove(mk)) return true;
            return false;
        }
        if (Find(scope, canvasId) == null) return false;
        string old;
        if (_map.TryGetValue(mk, out old) && old == canvasId) return false;
        _map[mk] = canvasId;
        return true;
    }

    public static bool AssignKey(string scope, string key, string canvasId)
    {
        Ensure();
        if (scope != ScopeApp && scope != ScopeFile) return false;
        if (string.IsNullOrEmpty(key)) return false;
        bool ch = AssignRaw(scope, key, canvasId);
        if (ch)
        {
            Save();
            Log.Write("canvas assign scope=" + scope + " key=" + key + " -> " + (string.IsNullOrEmpty(canvasId) ? "(none)" : canvasId));
        }
        return ch;
    }

    public static int AssignMany(string scope, List<FileItem> items, string canvasId)
    {
        Ensure();
        if (items == null) return 0;
        int n = 0;
        foreach (FileItem it in items)
        {
            string key = KeyOf(it);
            if (key == null) continue;
            if (AssignRaw(scope, key, canvasId)) n++;
        }
        if (n > 0)
        {
            Save();
            Log.Write("canvas assign many scope=" + scope + " n=" + n + " -> " + (string.IsNullOrEmpty(canvasId) ? "(none)" : canvasId));
        }
        return n;
    }

    /// <summary>v232: 批量把真实路径 key 归入画布（null/未分组=移出映射），去重后只写盘一次。</summary>
    public static int AssignKeys(string scope, IEnumerable<string> keys, string canvasId)
    {
        Ensure();
        if (scope != ScopeApp && scope != ScopeFile || keys == null) return 0;
        int n = 0;
        HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string key in keys)
        {
            if (string.IsNullOrEmpty(key) || !seen.Add(key)) continue;
            if (AssignRaw(scope, key, canvasId)) n++;
        }
        if (n > 0)
        {
            Save();
            Log.Write("canvas assign keys scope=" + scope + " n=" + n + " -> " + (string.IsNullOrEmpty(canvasId) ? "(none)" : canvasId));
        }
        return n;
    }

    /// <summary>改名/移动后迁移映射（文件夹移动时前缀迁移）。</summary>
    public static int MigrateKey(string oldPath, string newPath)
    {
        Ensure();
        if (string.IsNullOrEmpty(oldPath) || string.IsNullOrEmpty(newPath)) return 0;
        if (string.Equals(oldPath, newPath, StringComparison.OrdinalIgnoreCase)) return 0;
        string oldPrefix = oldPath.TrimEnd('\\') + "\\";
        string newPrefix = newPath.TrimEnd('\\') + "\\";
        List<string> keys = new List<string>(_map.Keys);
        int n = 0;
        foreach (string mk in keys)
        {
            int bar = mk.IndexOf('|');
            if (bar <= 0) continue;
            string sc = mk.Substring(0, bar);
            string key = mk.Substring(bar + 1);
            string nk = null;
            if (string.Equals(key, oldPath, StringComparison.OrdinalIgnoreCase)) nk = newPath;
            else if (key.StartsWith(oldPrefix, StringComparison.OrdinalIgnoreCase)) nk = newPrefix + key.Substring(oldPrefix.Length);
            if (nk == null) continue;
            string cid = _map[mk];
            _map.Remove(mk);
            _map[MapKey(sc, nk)] = cid;
            n++;
        }
        if (n > 0)
        {
            Save();
            Log.Write("canvas migrate n=" + n + " " + oldPath + " -> " + newPath);
        }
        return n;
    }

    public static int CountIn(string scope, string canvasId, List<FileItem> pool)
    {
        if (pool == null) return 0;
        int n = 0;
        bool un = string.IsNullOrEmpty(canvasId) || canvasId == FilterUngrouped;
        foreach (FileItem it in pool)
        {
            if (it == null) continue;
            string cid = CanvasOf(scope, it);
            if (un) { if (cid.Length == 0) n++; }
            else if (cid == canvasId) n++;
        }
        return n;
    }

    // ---------------- 筛选/排序 ----------------

    public static bool FilterMatch(string filter, string canvasId)
    {
        string cid = canvasId ?? "";
        if (string.IsNullOrEmpty(filter)) return true;
        if (filter == FilterUngrouped) return cid.Length == 0;
        return cid == filter;
    }

    public static void SortByCanvas(string scope, List<FileItem> items, out List<FileItem> ordered, out List<string> labels, out List<string> headers)
    {
        Ensure();
        ordered = new List<FileItem>();
        labels = new List<string>();
        headers = new List<string>();
        if (items == null) return;
        List<CanvasDef> defs = GetFor(scope);
        if (defs.Count == 0)
        {
            ordered.AddRange(items);
            for (int i = 0; i < items.Count; i++) labels.Add("");
            return;
        }
        foreach (CanvasDef c in defs)
        {
            List<FileItem> hit = new List<FileItem>();
            foreach (FileItem it in items)
            {
                if (CanvasOf(scope, it) == c.Id) hit.Add(it);
            }
            if (hit.Count == 0) continue;
            headers.Add(c.Name);
            foreach (FileItem it in hit) { ordered.Add(it); labels.Add(c.Id); }
        }
        List<FileItem> un = new List<FileItem>();
        foreach (FileItem it in items)
        {
            string key = KeyOf(it);
            if (key == null) { un.Add(it); continue; }
            if (CanvasOf(scope, it).Length == 0) un.Add(it);
        }
        if (un.Count > 0)
        {
            headers.Add("未分组");
            foreach (FileItem it in un) { ordered.Add(it); labels.Add(FilterUngrouped); }
        }
    }

    /// <summary>内容签名：画布定义 + 每个 item 的归属（顺序/名字/映射变化都要触发重建）。</summary>
    public static string Sig(string scope, List<FileItem> items)
    {
        try
        {
            StringBuilder sb = new StringBuilder(64 + items.Count * 24);
            foreach (CanvasDef c in GetFor(scope))
                sb.Append(c.Id).Append(':').Append(c.Name).Append(':').Append(c.Order).Append(';');
            sb.Append('\n');
            if (items != null)
                foreach (FileItem it in items)
                {
                    string key = KeyOf(it);
                    if (key == null) continue;
                    sb.Append(key).Append('>').Append(CanvasOf(scope, it)).Append('\n');
                }
            return sb.ToString();
        }
        catch { return ""; }
    }

    // ---------------- v236 内置画布 / 自动归类 ----------------

    public static bool IsBuiltin(string id)
    {
        return BuiltinIndex(id) >= 0;
    }

    static int BuiltinIndex(string id)
    {
        for (int i = 0; i < BuiltinIds.Length; i++)
            if (BuiltinIds[i] == id) return i;
        return -1;
    }

    static bool ExtIn(string exts, string ext)
    {
        if (string.IsNullOrEmpty(exts) || string.IsNullOrEmpty(ext)) return false;
        return (" " + exts + " ").IndexOf(" " + ext + " ", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    static string AutoBuiltinById(string scope, string key)
    {
        if (scope != ScopeFile || string.IsNullOrEmpty(key)) return "";
        if (key.StartsWith("::", StringComparison.Ordinal)) return "";
        string ext = Path.GetExtension(key);
        if (string.IsNullOrEmpty(ext) || ext.Length < 2) return "";
        ext = ext.Substring(1).ToLowerInvariant();
        for (int i = 0; i < BuiltinIds.Length; i++)
        {
            if (_builtinOff.Contains(BuiltinIds[i])) continue;
            if (!ExtIn(BuiltinExts[i], ext)) continue;
            if (Find(ScopeFile, BuiltinIds[i]) == null) continue;
            return BuiltinIds[i];
        }
        return "";
    }

    static string AutoBuiltinForKey(string scope, string key)
    {
        if (scope != ScopeFile || string.IsNullOrEmpty(key)) return "";
        if (key.StartsWith("::", StringComparison.Ordinal)) return "";
        if (Directory.Exists(key)) return "";
        return AutoBuiltinById(scope, key);
    }

    public static bool IsBuiltinEnabled(string id)
    {
        Ensure();
        return IsBuiltin(id) && !_builtinOff.Contains(id) && Find(ScopeFile, id) != null;
    }

    /// <summary>启动时补齐未停用的内置文件画布；只应在应用启动/测试里显式调用，不放进 Load。</summary>
    public static int EnsureBuiltins()
    {
        Ensure();
        int added = 0;
        for (int i = 0; i < BuiltinIds.Length; i++)
        {
            string id = BuiltinIds[i];
            if (_builtinOff.Contains(id)) continue;
            if (Find(ScopeFile, id) != null) continue;
            CanvasDef cd = new CanvasDef();
            cd.Id = id;
            cd.Scope = ScopeFile;
            cd.Name = UniqueName(ScopeFile, BuiltinNames[i], null);
            cd.Order = GetFor(ScopeFile).Count;
            _defs.Add(cd);
            added++;
        }
        if (added > 0)
        {
            Renumber(ScopeFile);
            Save();
            Log.Write("canvas builtin ensure added=" + added + " off=" + _builtinOff.Count);
        }
        return added;
    }

    public static bool SetBuiltinEnabled(string id, bool enabled)
    {
        Ensure();
        int bi = BuiltinIndex(id);
        if (bi < 0) return false;
        bool changed = false;
        if (enabled)
        {
            if (_builtinOff.Remove(id)) changed = true;
            if (Find(ScopeFile, id) == null)
            {
                CanvasDef cd = new CanvasDef();
                cd.Id = id;
                cd.Scope = ScopeFile;
                cd.Name = UniqueName(ScopeFile, BuiltinNames[bi], null);
                cd.Order = GetFor(ScopeFile).Count;
                _defs.Add(cd);
                Renumber(ScopeFile);
                changed = true;
            }
            if (changed)
            {
                Save();
                Log.Write("canvas builtin enable id=" + id + " name=" + BuiltinNames[bi]);
            }
            return changed;
        }
        if (_builtinOff.Add(id)) changed = true;
        CanvasDef c = Find(ScopeFile, id);
        int removed = 0;
        if (c != null)
        {
            _defs.Remove(c);
            List<string> rm = new List<string>();
            foreach (KeyValuePair<string, string> kv in _map)
            {
                int bar = kv.Key.IndexOf('|');
                if (bar <= 0) continue;
                if (kv.Key.Substring(0, bar) == ScopeFile && kv.Value == id) rm.Add(kv.Key);
            }
            foreach (string k in rm) _map.Remove(k);
            removed = rm.Count;
            Renumber(ScopeFile);
            changed = true;
        }
        if (changed)
        {
            Save();
            Log.Write("canvas builtin disable id=" + id + " unassigned=" + removed);
        }
        return changed;
    }

    // ---------------- 测试钩子 ----------------

    public static void UseDirForTest(string dir)
    {
        _dirOverride = dir;
        _loaded = false;
        _defs = new List<CanvasDef>();
        _map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        _builtinOff = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
        Load();
    }

    public static void ResetForTest()
    {
        _dirOverride = null;
        _loaded = false;
        _defs = new List<CanvasDef>();
        _map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        _builtinOff = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Load();
    }
}


/// <summary>v109: 极简 JSON 读取器（画布存储专用，避免 System.Web.Extensions 依赖）。</summary>
static class MiniJson
{
    public static object Parse(string s)
    {
        int i = 0;
        return ParseValue(s, ref i);
    }

    static void SkipWs(string s, ref int i)
    {
        while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
    }

    static object ParseValue(string s, ref int i)
    {
        SkipWs(s, ref i);
        if (i >= s.Length) return null;
        char c = s[i];
        if (c == '{')
        {
            i++;
            Dictionary<string, object> d = new Dictionary<string, object>(StringComparer.Ordinal);
            while (i < s.Length)
            {
                SkipWs(s, ref i);
                if (i >= s.Length) break;
                if (s[i] == '}') { i++; break; }
                if (s[i] == ',') { i++; continue; }
                if (s[i] != '"') { i++; continue; }
                string k = ParseString(s, ref i);
                SkipWs(s, ref i);
                if (i < s.Length && s[i] == ':') i++;
                object v = ParseValue(s, ref i);
                d[k] = v;
            }
            return d;
        }
        if (c == '[')
        {
            i++;
            List<object> list = new List<object>();
            while (i < s.Length)
            {
                SkipWs(s, ref i);
                if (i >= s.Length) break;
                if (s[i] == ']') { i++; break; }
                if (s[i] == ',') { i++; continue; }
                list.Add(ParseValue(s, ref i));
            }
            return list;
        }
        if (c == '"') return ParseString(s, ref i);
        if (c == 't' && i + 4 <= s.Length && string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
        if (c == 'f' && i + 5 <= s.Length && string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
        if (c == 'n' && i + 4 <= s.Length && string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
        int st = i;
        while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '-' || s[i] == '+' || s[i] == '.' || s[i] == 'e' || s[i] == 'E')) i++;
        if (i == st) { i++; return null; }
        double dv;
        double.TryParse(s.Substring(st, i - st), NumberStyles.Float, CultureInfo.InvariantCulture, out dv);
        return dv;
    }

    static string ParseString(string s, ref int i)
    {
        StringBuilder sb = new StringBuilder();
        i++;
        while (i < s.Length)
        {
            char c = s[i++];
            if (c == '"') break;
            if (c == '\\' && i < s.Length)
            {
                char e = s[i++];
                if (e == 'n') sb.Append('\n');
                else if (e == 'r') sb.Append('\r');
                else if (e == 't') sb.Append('\t');
                else if (e == 'b') sb.Append('\b');
                else if (e == 'f') sb.Append('\f');
                else if (e == 'u' && i + 4 <= s.Length)
                {
                    int code;
                    if (int.TryParse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code)) { sb.Append((char)code); i += 4; }
                }
                else sb.Append(e);
            }
            else sb.Append(c);
        }
        return sb.ToString();
    }
}
