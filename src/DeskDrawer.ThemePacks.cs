using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Media.Imaging;

// v105 batch 3: theme pack loader (schema v1), .ddtheme import/export, sample pack support.
// Pure data: theme.json + optional preview.png / background image (png|jpg) at package root.
static class ThemePacks
{
    static readonly string[] CoreTokens = { "bg0", "bg1", "bg2", "stroke", "text1", "text2", "text3", "accent", "accentText", "onAccent", "accentTint", "selectedBg", "hoverBg", "newDot", "danger" };
    static readonly string[] TokenRole = { "Bg0", "Bg1", "Bg2", "Stroke", "Text1", "Text2", "Text3", "Accent", "AccentText", "OnAccent", "AccentTint", "SelectedBg", "HoverBg", "NewDot", "Danger" };
    // v2 uplift (P0-B1): optional named tokens; schema v1 packs may omit them (filled by ThemeManager.FillMissingV2)
    static readonly string[] V2Tokens = { "surface", "raised", "overlay", "sunken", "accentTintStrong", "hoverTint", "pressTint", "line", "lineStrong", "textDisabled", "success", "warning", "dangerTint", "focusRing", "glassTint", "glassRim", "glassSheen", "bgAmbient", "zoneNav", "zoneFile", "zoneShelf", "zoneAction" };
    static readonly string[] V2Roles = { "Surface", "Raised", "Overlay", "Sunken", "AccentTintStrong", "HoverTint", "PressTint", "Line", "LineStrong", "TextDisabled", "Success", "Warning", "DangerTint", "FocusRing", "GlassTint", "GlassRim", "GlassSheen", "BgAmbient", "ZoneNav", "ZoneFile", "ZoneShelf", "ZoneAction" };
    static readonly string[] CatKeys = { "folder", "report", "cert", "study", "video", "mod", "tool", "image", "audio", "unknown" };
    static readonly Regex IdRx = new Regex("^[a-z0-9][a-z0-9_-]{1,31}$", RegexOptions.CultureInvariant);
    static readonly Regex BgAssetRx = new Regex("^[A-Za-z0-9][A-Za-z0-9._-]{0,95}\\.(png|jpg|jpeg)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    static readonly Regex PreviewRx = new Regex("^[A-Za-z0-9][A-Za-z0-9._-]{0,95}\\.png$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    sealed class Raw
    {
        public string Id, Name, Author, Version, Extends, Preview, Dir;
        public bool HasExtends, HasBackground;
        public Dictionary<string, string> Colors = new Dictionary<string, string>(StringComparer.Ordinal);
        public string Scrim;
        public double SurfaceAlpha = -1;
        public Dictionary<string, int> Radii = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, string> Categories = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public string BgKind, BgFrom, BgTo, BgImage, BgScrim;
        public int BgAngle = -1, BgBlur = -1;
    }

    static readonly Dictionary<string, Raw> _raw = new Dictionary<string, Raw>(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string, ThemeSpec> _resolved = new Dictionary<string, ThemeSpec>(StringComparer.OrdinalIgnoreCase);
    public static string LastError = "";

    public static string ThemesRoot()
    {
        return Path.Combine(Core.AppDataDir(), "themes");
    }

    // Scan %APPDATA%\DeskDrawer\themes and rebuild ThemeManager.Installed.
    public static void LoadInstalled()
    {
        _raw.Clear();
        _resolved.Clear();
        ThemeManager.Installed.Clear();
        string root = ThemesRoot();
        if (!Directory.Exists(root)) return;
        string[] dirs;
        try { dirs = Directory.GetDirectories(root); }
        catch (Exception ex) { Log.Write("theme scan fail " + ex.Message); return; }
        Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < dirs.Length; i++)
        {
            string dir = dirs[i];
            string name = Path.GetFileName(dir);
            if (name.StartsWith(".", StringComparison.Ordinal)) continue;
            string jf = Path.Combine(dir, "theme.json");
            if (!File.Exists(jf)) continue;
            Raw r;
            string err;
            try
            {
                FileInfo fi = new FileInfo(jf);
                if (fi.Length > 256 * 1024) { Log.Write("theme fail " + name + ": theme.json too large"); continue; }
                string text = File.ReadAllText(jf, new UTF8Encoding(false));
                if (!ParseRaw(text, out r, out err))
                {
                    // v310: a built-in theme now owns this id (e.g. signature ocean replacing an old installed pack) -> shadow it silently
                    if (err != null && err.StartsWith("id is reserved: ", StringComparison.Ordinal))
                    {
                        Log.Write("theme skip builtin-shadow " + err.Substring("id is reserved: ".Length) + " (" + name + ")");
                        continue;
                    }
                    Log.Write("theme fail " + name + ": " + err); continue;
                }
            }
            catch (Exception ex) { Log.Write("theme fail " + name + ": " + ex.Message); continue; }
            r.Dir = dir;
            if (_raw.ContainsKey(r.Id)) { Log.Write("theme warn duplicate id " + r.Id + " (" + name + ")"); continue; }
            if (ThemeManager.FindBuiltin(r.Id) != null) { Log.Write("theme skip builtin-shadow " + r.Id + " (" + name + ")"); continue; }
            _raw[r.Id] = r;
        }
        List<string> ids = new List<string>(_raw.Keys);
        ids.Sort(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < ids.Count; i++)
        {
            string err;
            ThemeSpec sp = Resolve(ids[i], new List<string>(), out err);
            if (sp == null) { Log.Write("theme fail " + ids[i] + ": " + err); continue; }
            ThemeManager.Installed.Add(sp);
            Log.Write("theme loaded " + sp.Id);
        }
    }

    static string OptStr(JVal j, string key, int max, out bool ok)
    {
        ok = true;
        JVal v = j.Get(key);
        if (v == null || v.Kind == 0) return "";
        if (v.Kind != 3) { ok = false; return null; }
        string s = v.S.Trim();
        if (s.Length > max) { ok = false; return null; }
        return s;
    }

    static string NormOpaque(string raw, out string error)
    {
        string e;
        string c = ThemeManager.NormColor(raw, out e);
        if (c == null) { error = e; return null; }
        error = null;
        if (ThemeManager.AlphaOfHex(c) != 255)
        {
            error = "background color must be opaque: " + raw;
            return null;
        }
        return c;
    }


    static bool ParseRaw(string text, out Raw r, out string err)
    {
        r = new Raw();
        err = "";
        string id = "?";
        try
        {
            JVal j = JParse.Parse(text);
            if (j.Kind != 5) { err = "theme.json root must be an object"; return false; }
            foreach (string k in j.O.Keys)
            {
                if (k != "schema" && k != "id" && k != "name" && k != "author" && k != "version" && k != "extends" &&
                    k != "colors" && k != "radii" && k != "background" && k != "categories" && k != "preview" && k != "surfaceAlpha" &&
                    !k.StartsWith("x-", StringComparison.Ordinal))
                    Log.Write("theme warn " + id + ": unknown key " + k);
            }
            JVal sj = j.Get("schema");
            if (sj == null || sj.Kind != 2 || sj.N != 1.0) { err = "schema must be 1"; return false; }
            JVal idj = j.Get("id");
            if (idj == null || idj.Kind != 3) { err = "id missing"; return false; }
            string sid = idj.S.Trim();
            if (!IdRx.IsMatch(sid)) { err = "id must match [a-z0-9][a-z0-9_-]{1,31}: " + sid; return false; }
            if (ThemeManager.FindBuiltin(sid) != null) { err = "id is reserved: " + sid; return false; }
            r.Id = sid;
            id = sid;
            JVal nj = j.Get("name");
            if (nj == null || nj.Kind != 3) { err = "name missing"; return false; }
            r.Name = nj.S.Trim();
            if (r.Name.Length < 1 || r.Name.Length > 24) { err = "name must be 1-24 chars"; return false; }

            bool ok;
            r.Author = OptStr(j, "author", 32, out ok);
            if (!ok) { err = "author must be a string <= 32 chars"; return false; }
            r.Version = OptStr(j, "version", 16, out ok);
            if (!ok) { err = "version must be a string <= 16 chars"; return false; }

            JVal ej = j.Get("extends");
            if (ej != null && ej.Kind != 0)
            {
                if (ej.Kind != 3) { err = "extends must be a string"; return false; }
                string ex = ej.S.Trim().ToLowerInvariant();
                if (ex.Length > 0)
                {
                    if (!IdRx.IsMatch(ex)) { err = "bad extends id: " + ex; return false; }
                    if (ex == sid) { err = "extends cycle: " + sid; return false; }
                    r.Extends = ex;
                    r.HasExtends = true;
                }
            }

            JVal saj = j.Get("surfaceAlpha");
            if (saj != null && saj.Kind != 0)
            {
                if (saj.Kind != 2) { err = "surfaceAlpha must be a number"; return false; }
                if (saj.N < 0.5 || saj.N > 1.0) { err = "surfaceAlpha must be 0.5-1.0"; return false; }
                r.SurfaceAlpha = saj.N;
            }

            JVal cj = j.Get("colors");
            if (cj != null && cj.Kind != 0)
            {
                if (cj.Kind != 5) { err = "colors must be an object"; return false; }
                foreach (KeyValuePair<string, JVal> kv in cj.O)
                {
                    if (kv.Key == "scrim")
                    {
                        if (kv.Value.Kind != 3) { err = "colors.scrim must be a string"; return false; }
                        string e2;
                        string nc = ThemeManager.NormColor(kv.Value.S, out e2);
                        if (nc == null) { err = "colors.scrim: " + e2; return false; }
                        r.Scrim = nc;
                        continue;
                    }
                    if (Array.IndexOf(CoreTokens, kv.Key) < 0 && Array.IndexOf(V2Tokens, kv.Key) < 0)
                    {
                        Log.Write("theme warn " + id + ": unknown color " + kv.Key);
                        continue;
                    }
                    if (kv.Value.Kind != 3) { err = "colors." + kv.Key + " must be a string"; return false; }
                    string e3;
                    string nc3 = ThemeManager.NormColor(kv.Value.S, out e3);
                    if (nc3 == null) { err = "colors." + kv.Key + ": " + e3; return false; }
                    r.Colors[kv.Key] = nc3;
                }
            }

            JVal rj = j.Get("radii");
            if (rj != null && rj.Kind != 0)
            {
                if (rj.Kind != 5) { err = "radii must be an object"; return false; }
                foreach (KeyValuePair<string, JVal> kv in rj.O)
                {
                    if (kv.Key != "card" && kv.Key != "field" && kv.Key != "row" && kv.Key != "panel") { Log.Write("theme warn " + id + ": unknown radius " + kv.Key); continue; }
                    if (kv.Value.Kind != 2) { err = "radii." + kv.Key + " must be a number"; return false; }
                    int iv = (int)Math.Round(kv.Value.N);
                    if (Math.Abs(kv.Value.N - iv) > 1e-9 || iv < 0 || iv > 24) { err = "radii." + kv.Key + " must be an integer 0-24"; return false; }
                    r.Radii[kv.Key] = iv;
                }
            }

            JVal bgj = j.Get("background");
            if (bgj != null && bgj.Kind != 0)
            {
                if (bgj.Kind != 5) { err = "background must be an object"; return false; }
                string kind = "gradient";
                JVal kj = bgj.Get("kind");
                if (kj != null)
                {
                    if (kj.Kind != 3) { err = "background.kind must be a string"; return false; }
                    kind = kj.S.Trim().ToLowerInvariant();
                }
                if (kind != "solid" && kind != "gradient" && kind != "image" && kind != "wallpaper")
                { err = "bad background.kind: " + kind; return false; }
                r.BgKind = kind;
                r.HasBackground = true;
                JVal fj = bgj.Get("from");
                if (fj != null && fj.Kind != 0)
                {
                    if (fj.Kind != 3) { err = "background.from must be a string"; return false; }
                    string e4;
                    string c = NormOpaque(fj.S, out e4);
                    if (c == null) { err = "background.from: " + e4; return false; }
                    r.BgFrom = c;
                }
                JVal tj = bgj.Get("to");
                if (tj != null && tj.Kind != 0)
                {
                    if (tj.Kind != 3) { err = "background.to must be a string"; return false; }
                    string e5;
                    string c = NormOpaque(tj.S, out e5);
                    if (c == null) { err = "background.to: " + e5; return false; }
                    r.BgTo = c;
                }
                JVal aj = bgj.Get("angle");
                if (aj != null && aj.Kind != 0)
                {
                    if (aj.Kind != 2) { err = "background.angle must be a number"; return false; }
                    int av = (int)Math.Round(aj.N);
                    if (Math.Abs(aj.N - av) > 1e-9 || av < 0 || av > 360) { err = "background.angle must be 0-360"; return false; }
                    r.BgAngle = av;
                }
                JVal bj = bgj.Get("blur");
                if (bj != null && bj.Kind != 0)
                {
                    if (bj.Kind != 2) { err = "background.blur must be a number"; return false; }
                    int bv = (int)Math.Round(bj.N);
                    if (Math.Abs(bj.N - bv) > 1e-9 || bv < 0 || bv > 64) { err = "background.blur must be 0-64"; return false; }
                    r.BgBlur = bv;
                }
                JVal ij = bgj.Get("image");
                if (ij != null && ij.Kind != 0)
                {
                    if (ij.Kind != 3) { err = "background.image must be a string"; return false; }
                    string im = ij.S.Trim();
                    if (im.Length > 0 && !BgAssetRx.IsMatch(im)) { err = "background.image must be a root-level png/jpg filename"; return false; }
                    r.BgImage = im;
                }
                JVal scj = bgj.Get("scrim");
                if (scj != null && scj.Kind != 0)
                {
                    if (scj.Kind != 3) { err = "background.scrim must be a string"; return false; }
                    string e6;
                    string c = ThemeManager.NormColor(scj.S, out e6);
                    if (c == null) { err = "background.scrim: " + e6; return false; }
                    r.BgScrim = c;
                }
                if (kind == "image" && string.IsNullOrEmpty(r.BgImage)) { err = "background.image required for kind=image"; return false; }
            }

            JVal catj = j.Get("categories");
            if (catj != null && catj.Kind != 0)
            {
                if (catj.Kind != 5) { err = "categories must be an object"; return false; }
                foreach (KeyValuePair<string, JVal> kv in catj.O)
                {
                    if (Array.IndexOf(CatKeys, kv.Key) < 0) { Log.Write("theme warn " + id + ": unknown category " + kv.Key); continue; }
                    if (kv.Value.Kind != 3) { err = "categories." + kv.Key + " must be a string"; return false; }
                    string v = kv.Value.S.Trim();
                    string e6;
                    string c6 = ThemeManager.NormColor(v, out e6);
                    if (c6 == null) { err = "categories." + kv.Key + ": " + e6; return false; }
                    r.Categories[kv.Key] = c6;
                }
            }

            JVal pj = j.Get("preview");
            if (pj != null && pj.Kind != 0)
            {
                if (pj.Kind != 3) { err = "preview must be a string"; return false; }
                string pv = pj.S.Trim();
                if (!PreviewRx.IsMatch(pv)) { err = "preview must be a root-level .png filename"; return false; }
                r.Preview = pv;
            }
            return true;
        }
        catch (FormatException ex)
        {
            err = "invalid json: " + ex.Message;
            return false;
        }
    }

    static ThemeSpec Resolve(string id, List<string> stack, out string err)
    {
        err = "";
        string low = (id ?? "").Trim().ToLowerInvariant();
        ThemeSpec builtin = ThemeManager.FindBuiltin(low);
        if (builtin != null) return ThemeManager.CloneSpec(builtin);
        ThemeSpec hit;
        if (_resolved.TryGetValue(low, out hit)) return ThemeManager.CloneSpec(hit);
        if (stack.Count > 12) { err = "extends chain too deep"; return null; }
        for (int i = 0; i < stack.Count; i++)
            if (stack[i] == low) { err = "extends cycle: " + string.Join(" -> ", stack.ToArray()) + " -> " + low; return null; }
        Raw raw;
        if (!_raw.TryGetValue(low, out raw)) { err = "extends target not found: " + low; return null; }

        ThemeSpec parent = null;
        if (raw.HasExtends)
        {
            stack.Add(low);
            parent = Resolve(raw.Extends, stack, out err);
            stack.RemoveAt(stack.Count - 1);
            if (parent == null) return null;
        }
        ThemeSpec s = parent == null ? new ThemeSpec() : ThemeManager.CloneSpec(parent);
        if (parent == null)
        {
            s.BgKind = "gradient"; s.BgAngle = 180; s.BgFrom = null; s.BgTo = null;
            s.BgImage = null; s.BgImagePath = null; s.BgScrim = null; s.BgBlur = 0;
            s.CardRadius = 12; s.FieldRadius = 8; s.RowRadius = 8; s.PanelRadius = 16; s.SurfaceAlpha = 0.94;
            s.Scrim = LegacyHex.X9E000000;
            s.Categories = ThemeManager.DefaultCategories();
            s.PreviewFile = null;
        }
        s.Id = low;
        s.Name = raw.Name;
        s.Author = raw.Author ?? "";
        s.Version = raw.Version ?? "";
        s.Extends = raw.HasExtends ? raw.Extends : null;
        s.Builtin = false;
        s.IsInstalled = true;
        s.Dir = raw.Dir;

        foreach (KeyValuePair<string, string> kv in raw.Colors)
        {
            int ti = Array.IndexOf(CoreTokens, kv.Key);
            if (ti >= 0) s.SetRole(TokenRole[ti], kv.Value);
            else
            {
                int vi = Array.IndexOf(V2Tokens, kv.Key);
                if (vi >= 0) s.SetRole(V2Roles[vi], kv.Value);
            }
        }
        if (!string.IsNullOrEmpty(raw.Scrim)) s.Scrim = raw.Scrim;
        if (raw.SurfaceAlpha >= 0) s.SurfaceAlpha = raw.SurfaceAlpha;

        int rv;
        if (raw.Radii.TryGetValue("card", out rv)) s.CardRadius = rv;
        if (raw.Radii.TryGetValue("field", out rv)) s.FieldRadius = rv;
        if (raw.Radii.TryGetValue("row", out rv)) s.RowRadius = rv;
        if (raw.Radii.TryGetValue("panel", out rv)) s.PanelRadius = rv;

        foreach (KeyValuePair<string, string> kv in raw.Categories) s.Categories[kv.Key] = kv.Value;

        s.PreviewFile = null;
        if (!string.IsNullOrEmpty(raw.Preview) && !string.IsNullOrEmpty(raw.Dir))
        {
            string pp = Path.Combine(raw.Dir, raw.Preview);
            try { FileInfo pfi = new FileInfo(pp); if (pfi.Exists && pfi.Length <= 1024 * 1024) s.PreviewFile = pp; }
            catch (Exception) { }
        }

        if (raw.HasBackground)
        {
            s.BgKind = raw.BgKind;
            if (raw.BgKind == "solid" || raw.BgKind == "gradient")
            {
                if (!string.IsNullOrEmpty(raw.BgFrom)) s.BgFrom = raw.BgFrom;
                if (!string.IsNullOrEmpty(raw.BgTo)) s.BgTo = raw.BgTo;
                s.BgImage = null; s.BgImagePath = null; s.BgBlur = 0;
                if (raw.BgAngle >= 0) s.BgAngle = raw.BgAngle;
            }
            else
            {
                if (raw.BgAngle >= 0) s.BgAngle = raw.BgAngle;
                s.BgBlur = raw.BgBlur >= 0 ? raw.BgBlur : 0;
                s.BgFrom = null; s.BgTo = null;
                if (raw.BgKind == "image")
                {
                    if (string.IsNullOrEmpty(raw.BgImage)) { err = "background.image required for kind=image"; return null; }
                    if (string.IsNullOrEmpty(raw.Dir)) { err = "background image dir missing"; return null; }
                    string ip = Path.Combine(raw.Dir, raw.BgImage);
                    FileInfo ifi = new FileInfo(ip);
                    if (!ifi.Exists) { err = "background image missing: " + raw.BgImage; return null; }
                    if (ifi.Length > 8L * 1024 * 1024) { err = "background image larger than 8 MB"; return null; }
                    s.BgImage = raw.BgImage;
                    s.BgImagePath = ip;
                }
                else
                {
                    s.BgImage = null; s.BgImagePath = null;
                }
                string sc = raw.BgScrim;
                if (string.IsNullOrEmpty(sc)) sc = raw.Scrim;
                if (string.IsNullOrEmpty(sc)) sc = s.BgScrim;
                if (string.IsNullOrEmpty(sc)) sc = s.Scrim;
                s.BgScrim = sc;
            }
        }

        if (s.BgKind == null) s.BgKind = "gradient";
        if (s.BgKind == "solid")
        {
            if (string.IsNullOrEmpty(s.BgFrom)) s.BgFrom = s.Bg1;
            s.BgTo = s.BgFrom;
        }
        else if (s.BgKind == "gradient")
        {
            if (string.IsNullOrEmpty(s.BgFrom)) s.BgFrom = s.Bg1;
            if (string.IsNullOrEmpty(s.BgTo)) s.BgTo = s.Bg0;
        }

        s.IsLight = ThemeManager.RelLum(ThemeManager.BlendOver(s.Bg0, LegacyHex.X000000)) > 0.45;
        ThemeManager.FillMissingV2(s);
        if (!ThemeManager.ValidateTheme(s, out err)) return null;
        _resolved[low] = ThemeManager.CloneSpec(s);
        return s;
    }

    // ---- self-test helpers (no disk access) ----
    public static string ParseForTest(string text, out string err)
    {
        Raw r;
        if (!ParseRaw(text, out r, out err)) return null;
        return r.Id;
    }

    public static bool ValidateForTest(string text, out string err)
    {
        Raw r;
        if (!ParseRaw(text, out r, out err)) return false;
        Raw oldRaw;
        bool hadRaw = _raw.TryGetValue(r.Id, out oldRaw);
        ThemeSpec oldRes;
        bool hadRes = _resolved.TryGetValue(r.Id, out oldRes);
        _raw[r.Id] = r;
        _resolved.Remove(r.Id);
        r.Dir = null;
        try
        {
            ThemeSpec sp = Resolve(r.Id, new List<string>(), out err);
            return sp != null;
        }
        finally
        {
            if (hadRaw) _raw[r.Id] = oldRaw; else _raw.Remove(r.Id);
            if (hadRes) _resolved[r.Id] = oldRes; else _resolved.Remove(r.Id);
        }
    }

    // ---- import / export / delete ----

    static string ReadEntryText(ZipArchiveEntry e)
    {
        using (Stream s = e.Open())
        using (StreamReader sr = new StreamReader(s, new UTF8Encoding(false), true))
            return sr.ReadToEnd();
    }

    static void ExtractEntry(ZipArchiveEntry e, string path)
    {
        using (Stream s = e.Open())
        using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
            s.CopyTo(fs);
    }

    static bool IsDecodableImage(string path)
    {
        try
        {
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                BitmapDecoder dec = BitmapDecoder.Create(fs, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                return dec.Frames != null && dec.Frames.Count > 0;
            }
        }
        catch (Exception) { return false; }
    }

    public static string Import(string zipPath, out string err)
    {
        err = "";
        LastError = "";
        if (string.IsNullOrEmpty(zipPath) || !File.Exists(zipPath)) { err = "file not found"; LastError = err; return null; }
        string tmp = null;
        string root = ThemesRoot();
        try
        {
            if (new FileInfo(zipPath).Length > 16L * 1024 * 1024) { err = "package larger than 16 MB"; LastError = err; return null; }
            Directory.CreateDirectory(root);
            tmp = Path.Combine(root, ".import-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            string text;
            Raw r;
            string pvName = null;
            string bgName = null;
            using (ZipArchive za = ZipFile.OpenRead(zipPath))
            {
                Dictionary<string, ZipArchiveEntry> ents = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
                foreach (ZipArchiveEntry e in za.Entries)
                {
                    string n = e.FullName.Replace('\\', '/');
                    if (n.EndsWith("/", StringComparison.Ordinal)) continue;
                    if (n.StartsWith("./", StringComparison.Ordinal)) n = n.Substring(2);
                    if (n.Length == 0 || n.IndexOf('/') >= 0 || n.IndexOf('\\') >= 0 || n.IndexOf("..", StringComparison.Ordinal) >= 0 ||
                        n.IndexOf(':') >= 0 || n.StartsWith("/", StringComparison.Ordinal))
                    { err = "unsupported entry path: " + e.FullName; LastError = err; return null; }
                    if (ents.ContainsKey(n)) { err = "duplicate entry: " + n; LastError = err; return null; }
                    ents[n] = e;
                }
                ZipArchiveEntry je;
                if (!ents.TryGetValue("theme.json", out je)) { err = "theme.json missing at package root"; LastError = err; return null; }
                if (je.Length > 256 * 1024) { err = "theme.json too large"; LastError = err; return null; }
                text = ReadEntryText(je);
                if (!ParseRaw(text, out r, out err)) { LastError = err; return null; }

                if (!string.IsNullOrEmpty(r.Preview))
                {
                    ZipArchiveEntry pe;
                    if (!ents.TryGetValue(r.Preview, out pe)) { err = "preview missing: " + r.Preview; LastError = err; return null; }
                    if (pe.Length > 1024 * 1024) { err = "preview larger than 1 MB"; LastError = err; return null; }
                    string pp = Path.Combine(tmp, r.Preview);
                    ExtractEntry(pe, pp);
                    if (!IsDecodableImage(pp)) { err = "preview image not decodable"; LastError = err; return null; }
                    pvName = r.Preview;
                }

                if (r.HasBackground && r.BgKind == "image")
                {
                    if (string.IsNullOrEmpty(r.BgImage) || !BgAssetRx.IsMatch(r.BgImage)) { err = "background.image must be a root-level png/jpg filename"; LastError = err; return null; }
                    ZipArchiveEntry be;
                    if (!ents.TryGetValue(r.BgImage, out be)) { err = "background image missing: " + r.BgImage; LastError = err; return null; }
                    if (be.Length > 8L * 1024 * 1024) { err = "background image larger than 8 MB"; LastError = err; return null; }
                    string bp = Path.Combine(tmp, r.BgImage);
                    ExtractEntry(be, bp);
                    if (!IsDecodableImage(bp)) { err = "background image not decodable"; LastError = err; return null; }
                    bgName = r.BgImage;
                }

                foreach (string en in ents.Keys)
                {
                    if (en == "theme.json" || en == pvName || en == bgName) continue;
                    Log.Write("theme import ignore " + en);
                }
            }
            File.WriteAllText(Path.Combine(tmp, "theme.json"), text.TrimStart('\uFEFF'), new UTF8Encoding(false));

            r.Dir = tmp;
            Raw prevRaw;
            bool hadRaw = _raw.TryGetValue(r.Id, out prevRaw);
            ThemeSpec prevRes;
            bool hadRes = _resolved.TryGetValue(r.Id, out prevRes);
            _raw[r.Id] = r;
            _resolved.Remove(r.Id);
            ThemeSpec sp;
            string rerr;
            try { sp = Resolve(r.Id, new List<string>(), out rerr); }
            finally
            {
                if (hadRaw) _raw[r.Id] = prevRaw; else _raw.Remove(r.Id);
                if (hadRes) _resolved[r.Id] = prevRes; else _resolved.Remove(r.Id);
            }
            if (sp == null) { err = rerr; LastError = err; return null; }

            string dest = Path.Combine(root, sp.Id);
            if (Directory.Exists(dest)) Directory.Delete(dest, true);
            Directory.Move(tmp, dest);
            tmp = null;
            LoadInstalled();
            Log.Write("theme import " + sp.Id);
            return sp.Id;
        }
        catch (Exception ex)
        {
            err = ex.Message;
            LastError = err;
            Log.Write("theme import fail " + ex.Message);
            return null;
        }
        finally
        {
            if (tmp != null)
            {
                try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch (Exception) { }
            }
        }
    }

    static string RgbaOf(string hex)
    {
        int a, r, g, b;
        if (!ThemeManager.ParseHexColor(hex, out a, out r, out g, out b)) return "rgba(0,0,0,0.62)";
        return "rgba(" + r.ToString(CultureInfo.InvariantCulture) + "," + g.ToString(CultureInfo.InvariantCulture) + "," + b.ToString(CultureInfo.InvariantCulture) + "," + (a / 255.0).ToString("0.###", CultureInfo.InvariantCulture) + ")";
    }

    static string UniqueExportId(string baseId)
    {
        string stem = baseId + "-export";
        if (stem.Length > 32) stem = stem.Substring(0, 32);
        string cand = stem;
        int n = 2;
        while (ThemeManager.Find(cand) != null) { cand = stem + "-" + n.ToString(CultureInfo.InvariantCulture); n++; }
        return cand;
    }

    static string BuildBuiltinExportJson(ThemeSpec sp, string newId)
    {
        StringBuilder sb = new StringBuilder(1024);
        sb.Append("{\n");
        sb.Append("  \"schema\": 1,\n");
        sb.Append("  \"id\": \"").Append(JParse.Esc(newId)).Append("\",\n");
        sb.Append("  \"name\": \"").Append(JParse.Esc(sp.Name + " 副本")).Append("\",\n");
        sb.Append("  \"author\": \"DeskDrawer\",\n");
        sb.Append("  \"version\": \"1.0.0\",\n");
        sb.Append("  \"colors\": {\n");
        for (int i = 0; i < CoreTokens.Length; i++)
            sb.Append("    \"").Append(CoreTokens[i]).Append("\": \"").Append(JParse.Esc(RgbaOf(sp.Role(TokenRole[i])))).Append("\",\n");
        for (int i = 0; i < V2Tokens.Length; i++)
            sb.Append("    \"").Append(V2Tokens[i]).Append("\": \"").Append(JParse.Esc(RgbaOf(sp.Role(V2Roles[i])))).Append("\",\n");
        sb.Append("    \"scrim\": \"").Append(JParse.Esc(RgbaOf(sp.Scrim))).Append("\"\n");
        sb.Append("  },\n");
        sb.Append("  \"surfaceAlpha\": ").Append(sp.SurfaceAlpha.ToString("0.###", CultureInfo.InvariantCulture)).Append(",\n");
        sb.Append("  \"radii\": { \"card\": ").Append(sp.CardRadius.ToString(CultureInfo.InvariantCulture))
          .Append(", \"field\": ").Append(sp.FieldRadius.ToString(CultureInfo.InvariantCulture))
          .Append(", \"row\": ").Append(sp.RowRadius.ToString(CultureInfo.InvariantCulture))
          .Append(", \"panel\": ").Append(sp.PanelRadius.ToString(CultureInfo.InvariantCulture)).Append(" },\n");
        sb.Append("  \"background\": { \"kind\": \"gradient\", \"angle\": ").Append(sp.BgAngle.ToString(CultureInfo.InvariantCulture)).Append(" },\n");
        sb.Append("  \"categories\": {");
        bool first = true;
        foreach (string k in CatKeys)
        {
            string v = "";
            if (sp.Categories != null) sp.Categories.TryGetValue(k, out v);
            if (v == null) v = "";
            if (!first) sb.Append(", ");
            first = false;
            sb.Append("\"").Append(k).Append("\": \"").Append(JParse.Esc(v)).Append("\"");
        }
        sb.Append("}\n");
        sb.Append("}\n");
        return sb.ToString();
    }

    static void AddFileEntry(ZipArchive za, string src, string entryName)
    {
        ZipArchiveEntry e = za.CreateEntry(entryName, CompressionLevel.Optimal);
        using (FileStream fs = new FileStream(src, FileMode.Open, FileAccess.Read, FileShare.Read))
        using (Stream es = e.Open())
            fs.CopyTo(es);
    }

    // v105 batch 3: exports are always self-contained (resolved values, no extends chain).
    static string BuildStandaloneExportJson(ThemeSpec sp, string id, string name, string author, string version)
    {
        StringBuilder sb = new StringBuilder(1280);
        sb.Append("{\n");
        sb.Append("  \"schema\": 1,\n");
        sb.Append("  \"id\": \"").Append(JParse.Esc(id)).Append("\",\n");
        sb.Append("  \"name\": \"").Append(JParse.Esc(name)).Append("\",\n");
        sb.Append("  \"author\": \"").Append(JParse.Esc(author)).Append("\",\n");
        sb.Append("  \"version\": \"").Append(JParse.Esc(version)).Append("\",\n");
        sb.Append("  \"colors\": {\n");
        for (int i = 0; i < CoreTokens.Length; i++)
            sb.Append("    \"").Append(CoreTokens[i]).Append("\": \"").Append(JParse.Esc(RgbaOf(sp.Role(TokenRole[i])))).Append("\",\n");
        for (int i = 0; i < V2Tokens.Length; i++)
            sb.Append("    \"").Append(V2Tokens[i]).Append("\": \"").Append(JParse.Esc(RgbaOf(sp.Role(V2Roles[i])))).Append("\",\n");
        sb.Append("    \"scrim\": \"").Append(JParse.Esc(RgbaOf(sp.Scrim))).Append("\"\n");
        sb.Append("  },\n");
        sb.Append("  \"surfaceAlpha\": ").Append(sp.SurfaceAlpha.ToString("0.###", CultureInfo.InvariantCulture)).Append(",\n");
        sb.Append("  \"radii\": { \"card\": ").Append(sp.CardRadius.ToString(CultureInfo.InvariantCulture))
          .Append(", \"field\": ").Append(sp.FieldRadius.ToString(CultureInfo.InvariantCulture))
          .Append(", \"row\": ").Append(sp.RowRadius.ToString(CultureInfo.InvariantCulture))
          .Append(", \"panel\": ").Append(sp.PanelRadius.ToString(CultureInfo.InvariantCulture)).Append(" },\n");
        string kind = string.IsNullOrEmpty(sp.BgKind) ? "gradient" : sp.BgKind;
        string bf = string.IsNullOrEmpty(sp.BgFrom) ? sp.Bg1 : sp.BgFrom;
        string bt = string.IsNullOrEmpty(sp.BgTo) ? sp.Bg0 : sp.BgTo;
        sb.Append("  \"background\": { \"kind\": \"").Append(JParse.Esc(kind)).Append("\", \"from\": \"").Append(JParse.Esc(bf))
          .Append("\", \"to\": \"").Append(JParse.Esc(bt)).Append("\", \"angle\": ").Append(sp.BgAngle.ToString(CultureInfo.InvariantCulture));
        if (kind == "image" && !string.IsNullOrEmpty(sp.BgImage))
            sb.Append(", \"image\": \"").Append(JParse.Esc(Path.GetFileName(sp.BgImage))).Append("\"");
        if (kind == "image" || kind == "wallpaper")
        {
            sb.Append(", \"blur\": ").Append(sp.BgBlur.ToString(CultureInfo.InvariantCulture));
            string sc = string.IsNullOrEmpty(sp.BgScrim) ? sp.Scrim : sp.BgScrim;
            sb.Append(", \"scrim\": \"").Append(JParse.Esc(RgbaOf(sc))).Append("\"");
        }
        sb.Append(" },\n");
        sb.Append("  \"categories\": {");
        bool first = true;
        foreach (string k in CatKeys)
        {
            string v = "";
            if (sp.Categories != null) sp.Categories.TryGetValue(k, out v);
            if (v == null) v = "";
            if (!first) sb.Append(", ");
            first = false;
            sb.Append("\"").Append(k).Append("\": \"").Append(JParse.Esc(v)).Append("\"");
        }
        sb.Append("}\n");
        sb.Append("}\n");
        return sb.ToString();
    }

    public static bool Export(string id, string outPath, out string err)
    {
        err = "";
        if (string.IsNullOrEmpty(outPath)) { err = "output path empty"; return false; }
        ThemeSpec builtin = ThemeManager.FindBuiltin(id ?? "");
        ThemeSpec pack = null;
        Raw raw = null;
        if (builtin == null)
        {
            ThemeSpec f = ThemeManager.Find((id ?? "").Trim());
            if (f != null && !f.Builtin) { pack = f; _raw.TryGetValue(f.Id, out raw); }
        }
        if (builtin == null && pack == null) { err = "theme not found"; return false; }
        string tmpOut = null;
        try
        {
            string outDir = Path.GetDirectoryName(outPath);
            if (!string.IsNullOrEmpty(outDir) && !Directory.Exists(outDir)) Directory.CreateDirectory(outDir);
            tmpOut = outPath + ".tmp-" + Guid.NewGuid().ToString("N");
            using (FileStream fs = new FileStream(tmpOut, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            using (ZipArchive za = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                if (builtin != null)
                {
                    string eid = UniqueExportId(builtin.Id);
                    ZipArchiveEntry je = za.CreateEntry("theme.json", CompressionLevel.Optimal);
                    using (Stream es = je.Open())
                    using (StreamWriter sw = new StreamWriter(es, new UTF8Encoding(false)))
                        sw.Write(BuildBuiltinExportJson(builtin, eid));
                }
                else
                {
                    string flat = BuildStandaloneExportJson(pack, pack.Id, pack.Name,
                        string.IsNullOrEmpty(pack.Author) ? "DeskDrawer" : pack.Author,
                        string.IsNullOrEmpty(pack.Version) ? "1.0.0" : pack.Version);
                    ZipArchiveEntry je = za.CreateEntry("theme.json", CompressionLevel.Optimal);
                    using (Stream es = je.Open())
                    using (StreamWriter sw = new StreamWriter(es, new UTF8Encoding(false)))
                        sw.Write(flat);
                    if (!string.IsNullOrEmpty(pack.PreviewFile) && File.Exists(pack.PreviewFile))
                        AddFileEntry(za, pack.PreviewFile, Path.GetFileName(pack.PreviewFile));
                    if (pack.BgKind == "image" && !string.IsNullOrEmpty(pack.BgImage) && !string.IsNullOrEmpty(pack.BgImagePath) && File.Exists(pack.BgImagePath))
                    {
                        AddFileEntry(za, pack.BgImagePath, Path.GetFileName(pack.BgImage));
                    }
                }
            }
            if (File.Exists(outPath)) File.Delete(outPath);
            File.Move(tmpOut, outPath);
            tmpOut = null;
            Log.Write("theme export " + (builtin != null ? builtin.Id : pack.Id) + " -> " + outPath);
            return true;
        }
        catch (Exception ex)
        {
            err = ex.Message;
            Log.Write("theme export fail " + ex.Message);
            return false;
        }
        finally
        {
            if (tmpOut != null) { try { if (File.Exists(tmpOut)) File.Delete(tmpOut); } catch (Exception) { } }
        }
    }

    public static bool Delete(string id, out string err)
    {
        err = "";
        ThemeSpec s = ThemeManager.Find(id ?? "");
        if (s == null) { err = "theme not found"; return false; }
        if (s.Builtin) { err = "built-in theme cannot be removed"; return false; }
        try
        {
            string dir = Path.Combine(ThemesRoot(), s.Id);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            LoadInstalled();
            Log.Write("theme delete " + s.Id);
            return true;
        }
        catch (Exception ex) { err = ex.Message; return false; }
    }
}
