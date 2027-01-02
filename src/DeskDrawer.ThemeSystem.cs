using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

// v105 batch 1 + batch 3: theme engine — three built-ins (fluent / graphite / paper),
// installed theme packs (extends / background / categories / radii), contrast validation,
// and a compatibility map from legacy UI hex literals.
sealed class ThemeSpec
{
    public string Id;
    public string Name;
    public bool IsLight;
    public bool Builtin;
    public bool IsInstalled;
    // v310-signature: empty = classic theme; aurora/blueprint/film/forest/ocean = signature theme
    public string FxKind = "";
    public bool IsSignature { get { return !string.IsNullOrEmpty(FxKind); } }
    public string Dir;
    public string Extends;
    public string Author = "";
    public string Version = "";
    public string PreviewFile;

    public string Bg0, Bg1, Bg2, Stroke;
    public string Text1, Text2, Text3;
    public string Accent, AccentText, OnAccent, AccentTint, SelectedBg, HoverBg, NewDot, Danger;
    public string Scrim = "#9E000000";

    // v2 uplift (P0-B1): named semantic tokens (schema v1 packs may omit them; ThemeManager.FillMissingV2 fills).
    public string Surface, Raised, Overlay, Sunken;
    public string AccentTintStrong, HoverTint, PressTint, Line, LineStrong, TextDisabled;
    public string Success, Warning, DangerTint, FocusRing, GlassTint, GlassRim, GlassSheen, BgAmbient;
    // v132-wb-foundation: four soft ambient-zone tokens (nav / file canvas / shelf+box canvas / action+history).
    // Peak alpha is baked into the token (dark 0.10-0.18, light 0.06-0.10); glow layers only paint radial gradients below content.
    public string ZoneNav, ZoneFile, ZoneShelf, ZoneAction;
    public double SurfaceAlpha = 0.94;

    public int CardRadius = 12, FieldRadius = 8, RowRadius = 8, PanelRadius = 16;

    public string BgKind = "gradient";
    public string BgFrom, BgTo;
    public int BgAngle = 180;
    public string BgImage, BgImagePath;
    public string BgScrim;
    public int BgBlur;
    public Dictionary<string, string> Categories = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    public string Role(string role)
    {
        switch (role)
        {
            case "Bg0": return Bg0;
            case "Bg1": return Bg1;
            case "Bg2": return Bg2;
            case "Stroke": return Stroke;
            case "Text1": return Text1;
            case "Text2": return Text2;
            case "Text3": return Text3;
            case "Accent": return Accent;
            case "AccentText": return AccentText;
            case "OnAccent": return OnAccent;
            case "AccentTint": return AccentTint;
            case "SelectedBg": return SelectedBg;
            case "HoverBg": return HoverBg;
            case "NewDot": return NewDot;
            case "Danger": return Danger;
            case "Scrim": return Scrim;
            case "Surface": return Surface;
            case "Raised": return Raised;
            case "Overlay": return Overlay;
            case "Sunken": return Sunken;
            case "AccentTintStrong": return AccentTintStrong;
            case "HoverTint": return HoverTint;
            case "PressTint": return PressTint;
            case "Line": return Line;
            case "LineStrong": return LineStrong;
            case "TextDisabled": return TextDisabled;
            case "Success": return Success;
            case "Warning": return Warning;
            case "DangerTint": return DangerTint;
            case "FocusRing": return FocusRing;
            case "GlassTint": return GlassTint;
            case "GlassRim": return GlassRim;
            case "GlassSheen": return GlassSheen;
            case "BgAmbient": return BgAmbient;
            case "ZoneNav": return ZoneNav;
            case "ZoneFile": return ZoneFile;
            case "ZoneShelf": return ZoneShelf;
            case "ZoneAction": return ZoneAction;
        }
        return null;
    }

    public void SetRole(string role, string hex)
    {
        switch (role)
        {
            case "Bg0": Bg0 = hex; break;
            case "Bg1": Bg1 = hex; break;
            case "Bg2": Bg2 = hex; break;
            case "Stroke": Stroke = hex; break;
            case "Text1": Text1 = hex; break;
            case "Text2": Text2 = hex; break;
            case "Text3": Text3 = hex; break;
            case "Accent": Accent = hex; break;
            case "AccentText": AccentText = hex; break;
            case "OnAccent": OnAccent = hex; break;
            case "AccentTint": AccentTint = hex; break;
            case "SelectedBg": SelectedBg = hex; break;
            case "HoverBg": HoverBg = hex; break;
            case "NewDot": NewDot = hex; break;
            case "Danger": Danger = hex; break;
            case "Scrim": Scrim = hex; break;
            case "Surface": Surface = hex; break;
            case "Raised": Raised = hex; break;
            case "Overlay": Overlay = hex; break;
            case "Sunken": Sunken = hex; break;
            case "AccentTintStrong": AccentTintStrong = hex; break;
            case "HoverTint": HoverTint = hex; break;
            case "PressTint": PressTint = hex; break;
            case "Line": Line = hex; break;
            case "LineStrong": LineStrong = hex; break;
            case "TextDisabled": TextDisabled = hex; break;
            case "Success": Success = hex; break;
            case "Warning": Warning = hex; break;
            case "DangerTint": DangerTint = hex; break;
            case "FocusRing": FocusRing = hex; break;
            case "GlassTint": GlassTint = hex; break;
            case "GlassRim": GlassRim = hex; break;
            case "GlassSheen": GlassSheen = hex; break;
            case "BgAmbient": BgAmbient = hex; break;
            case "ZoneNav": ZoneNav = hex; break;
            case "ZoneFile": ZoneFile = hex; break;
            case "ZoneShelf": ZoneShelf = hex; break;
            case "ZoneAction": ZoneAction = hex; break;
        }
    }
}

static class ThemeManager
{
    public static readonly List<ThemeSpec> BuiltinSpecs = new List<ThemeSpec>();
    public static readonly List<ThemeSpec> Installed = new List<ThemeSpec>();
    public static ThemeSpec Current;

    static readonly Dictionary<string, string> LegacyRoles = BuildLegacyRoles();

    static readonly string[] PaletteRoles = {
        "Bg0", "Bg1", "Bg2", "Stroke", "Text1", "Text2", "Text3",
        "Accent", "AccentText", "OnAccent", "AccentTint", "SelectedBg", "HoverBg", "NewDot", "Danger",
        "Surface", "Raised", "Overlay", "Sunken", "Scrim", "AccentTintStrong", "HoverTint", "PressTint",
        "Line", "LineStrong", "TextDisabled", "Success", "Warning", "DangerTint", "FocusRing",
        "GlassTint", "GlassRim", "GlassSheen", "BgAmbient",
        "ZoneNav", "ZoneFile", "ZoneShelf", "ZoneAction" };

    // v2 uplift (P0-B1): retuned 15 core tokens + named v2 tokens + radii 12/8/8/16.
    static ThemeManager()
    {
        AddBuiltin("fluent", "Fluent 原色", true, new string[]
        {
            "#EDEAE4", "#F4F1EC", "#FFFFFF", "#14101828",
            "#1A1C20", "#3F4550", "#5F6775",
            "#2F6FE0", "#1F55B8", "#FFFFFF",
            "#1A2F6FE0", "#1A2F6FE0", "#0B101828", "#16A34A", "#B83232",
            "#FBFAF7", "#FFFFFF", "#FAFFFEFB", "#F3F0EA", "#52141820",
            "#292F6FE0", "#0B101828", "#13101828", "#14101828", "#24101828",
            "#737A8291", "#1E7F4F", "#8A5400", "#14B83232", "#2F6FE0",
            "#F7F3EE", "#E6FFFFFF", "#80FFFFFF", "#122F6FE0",
            "#177C9CFF", "#17F0A35E", "#1759C3A1", "#17A78BFA"
        }, 12, 8, 8, 16, 0.96, "#141820", 0.32);
        AddBuiltin("graphite", "石墨 Command", false, new string[]
        {
            "#0A0F18", "#0D141F", "#141C28", "#13FFFFFF",
            "#F4F7FC", "#C6D1E2", "#9AABC4",
            "#7C9CFF", "#A9BFFF", "#08101F",
            "#247C9CFF", "#247C9CFF", "#0EFFFFFF", "#4ADE80", "#FF909B",
            "#101823", "#141C28", "#FA18212F", "#0C121C", "#730A0F18",
            "#387C9CFF", "#0EFFFFFF", "#16FFFFFF", "#13FFFFFF", "#21FFFFFF",
            "#737F90A9", "#6FDDA6", "#F1BE74", "#1FFF909B", "#A9BFFF",
            "#0E1218", "#E6FFFFFF", "#14FFFFFF", "#1A7C9CFF",
            "#1F7C9CFF", "#1FF0A35E", "#1F59C3A1", "#1FA78BFA"
        }, 12, 8, 8, 16, 0.94, "#0A0F18", 0.45);
        AddBuiltin("paper", "纸白 Quiet", true, new string[]
        {
            "#F0EBE1", "#F7F3EB", "#FFFFFF", "#1A34281C",
            "#1E1D1A", "#3E3B35", "#5C5850",
            "#A8532F", "#8F4426", "#FFFBF7",
            "#1AA8532F", "#1AA8532F", "#0B34281C", "#2E8B57", "#B23A2E",
            "#FDFBF7", "#FFFFFF", "#FAFFFDF9", "#F6F2E9", "#4C1E1810",
            "#29A8532F", "#0B34281C", "#1334281C", "#1A34281C", "#2934281C",
            "#737A756B", "#2F7D4F", "#8A5A00", "#14B23A2E", "#A8532F",
            "#F7F3EE", "#E6FFFFFF", "#80FFFFFF", "#0FA8532F",
            "#177C9CFF", "#17F0A35E", "#1759C3A1", "#17A78BFA"
        }, 12, 8, 8, 16, 0.96, "#1E1810", 0.30);
        AddBuiltin("obsidian", "黑金 Obsidian", false, new string[]
        {
            "#0B0906", "#100D09", "#17130D", "#1CFFFFFF",
            "#F5EFE2", "#CFC1A8", "#A3957D",
            "#C9A24E", "#E8C87A", "#1A1305",
            "#29C9A24E", "#29C9A24E", "#0FFFFFFF", "#4ADE80", "#FF909B",
            "#13100B", "#19140D", "#FA1A140D", "#0D0A07", "#730A0805",
            "#3AC9A24E", "#0FFFFFFF", "#16FFFFFF", "#15FFFFFF", "#26FFFFFF",
            "#7B7A6E5C", "#6FCFA0", "#E8B567", "#22FF909B", "#E8C87A",
            "#0D0906", "#E6FFFFFF", "#14FFFFFF", "#1AC9A24E",
            "#1F7C9CFF", "#1FF0A35E", "#1F59C3A1", "#1FA78BFA"
        }, 12, 8, 8, 16, 0.94, "#0A0805", 0.45);
                AddBuiltin("forest", "森林 Evergreen", false, new string[]
        {
            "#081811", "#0F2A1C", "#143824", "#1AFFFFFF",
            "#EEF5EF", "#C1D4C6", "#93AC9B",
            "#6FD49A", "#A7E9C5", "#05130B",
            "#296FD49A", "#296FD49A", "#0EFFFFFF", "#6FE0A8", "#FF8F96",
            "#0E1C14", "#14251B", "#FA122018", "#09130D", "#7306110B",
            "#3A6FD49A", "#0EFFFFFF", "#156FD49A", "#14FFFFFF", "#236FD49A",
            "#757F9082", "#7FE0AE", "#E5BE7A", "#20FF8F96", "#A7E9C5",
            "#0A120E", "#E6FFFFFF", "#14FFFFFF", "#1A6FD49A",
            "#1F7C9CFF", "#1FF0A35E", "#1F59C3A1", "#1FA78BFA"
        }, 14, 8, 8, 18, 0.94, "#06110B", 0.45, "forest");
                ThemeSpec forestSpec = FindBuiltin("forest");
                if (forestSpec != null)
                {
                    forestSpec.BgFrom = "#0F2A1C"; forestSpec.BgTo = "#081811"; forestSpec.BgAngle = 180;
                    SetCategories(forestSpec, "#6FD49A", "#6FD49A", "#E8C87A", "#6FD49A", "#8ADCB3", "#FF8F96", "#9AB4D0", "#6FD49A", "#6FD49A", "#93AC9B");
                }
        AddBuiltin("glacier", "冰蓝 Glacier", true, new string[]
        {
            "#E6F0F7", "#F0F7FB", "#FFFFFF", "#1A1E2E3A",
            "#14232E", "#394F5E", "#546B7C",
            "#2376A8", "#1A618C", "#FFFFFF",
            "#1A2376A8", "#1A2376A8", "#0B1E2E3A", "#1FA35B", "#B23A34",
            "#F7FBFE", "#FFFFFF", "#FAFBFDFF", "#EEF4F8", "#52101824",
            "#292376A8", "#0B1E2E3A", "#131E2E3A", "#141E2E3A", "#231E2E3A",
            "#73748595", "#237A52", "#8A5A00", "#14B23A34", "#2376A8",
            "#F0F6FA", "#E6FFFFFF", "#80FFFFFF", "#122376A8",
            "#177C9CFF", "#17F0A35E", "#1759C3A1", "#17A78BFA"
        }, 12, 8, 8, 16, 0.96, "#16212B", 0.30);
        AddBuiltin("sakura", "樱粉 Sakura", true, new string[]
        {
            "#FBEDF1", "#FEF5F7", "#FFFFFF", "#1A2E1E26",
            "#2B1A21", "#5A3A46", "#7C5B67",
            "#B94A6F", "#9C355B", "#FFFFFF",
            "#1AB94A6F", "#1AB94A6F", "#0B2E1E26", "#28897A", "#B23A3E",
            "#FFF8FA", "#FFFFFF", "#FAFFF9FB", "#F9EEF1", "#4C26161C",
            "#29B94A6F", "#0B2E1E26", "#132E1E26", "#142E1E26", "#232E1E26",
            "#737C6B74", "#2F7D4F", "#8A5A00", "#14B23A3E", "#B94A6F",
            "#FBF3F6", "#E6FFFFFF", "#80FFFFFF", "#12B94A6F",
            "#177C9CFF", "#17F0A35E", "#1759C3A1", "#17A78BFA"
        }, 12, 8, 8, 16, 0.96, "#24161C", 0.28);
        // v310-signature: five signature themes (aurora / blueprint / film / forest / ocean)
                AddBuiltin("aurora", "极光 Aurora", false, new string[]
        {
            "#061226", "#0A1C36", "#112A4C", "#1CFFFFFF",
            "#F2F8FF", "#C2D4EC", "#8FA8C8",
            "#5CE1E6", "#8FF4F4", "#052228",
            "#245CE1E6", "#295CE1E6", "#0CFFFFFF", "#5EE1A6", "#FF8F9A",
            "#0C182B", "#132747", "#F20D1A30", "#081422", "#73040910",
            "#3D5CE1E6", "#0CFFFFFF", "#1A5CE1E6", "#14FFFFFF", "#2E5CE1E6",
            "#738FA8C8", "#6FE0B0", "#F1BE74", "#26FF8F9A", "#8FF4F4",
            "#12C8F4FF", "#33FFFFFF", "#14FFFFFF", "#1A5CE1E6",
            "#1F6AD8FF", "#1F5CE1E6", "#1F9B8CFF", "#1FF0A35E"
        }, 16, 10, 10, 20, 0.93, "#040910", 0.45, "aurora");
                ThemeSpec auroraSpec = FindBuiltin("aurora");
                if (auroraSpec != null)
                {
                    auroraSpec.BgFrom = "#0A1D3E"; auroraSpec.BgTo = "#040A16"; auroraSpec.BgAngle = 180;
                    SetCategories(auroraSpec, "#F0B25E", "#5CE1E6", "#E8C87A", "#6FE0B0", "#9B8CFF", "#FF8F9A", "#9AB4D0", "#63D6F7", "#F0A35E", "#8FA8C8");
                }
                AddBuiltin("blueprint", "蓝图 Blueprint", false, new string[]
        {
            "#051727", "#082033", "#0C2A42", "#1FFFFFFF",
            "#EAF6FF", "#B7CDE3", "#7F9CB8",
            "#6FDFFF", "#A6EEFF", "#031723",
            "#246FDFFF", "#266FDFFF", "#0CFFFFFF", "#63E0A3", "#FF8F9A",
            "#0A263C", "#0F2E49", "#F2081628", "#061322", "#73040B14",
            "#406FDFFF", "#0CFFFFFF", "#1A6FDFFF", "#14FFFFFF", "#336FDFFF",
            "#737F9CB8", "#63E0A3", "#F1BE74", "#26FF8F9A", "#A6EEFF",
            "#0E6FDFFF", "#336FDFFF", "#14FFFFFF", "#1A6FDFFF",
            "#1F6AD8FF", "#1F6FDFFF", "#1F59C3A1", "#1FF0A35E"
        }, 6, 4, 4, 10, 0.94, "#040B14", 0.45, "blueprint");
                ThemeSpec blueprintSpec = FindBuiltin("blueprint");
                if (blueprintSpec != null)
                {
                    blueprintSpec.BgFrom = "#0A263C"; blueprintSpec.BgTo = "#04101D"; blueprintSpec.BgAngle = 180;
                    SetCategories(blueprintSpec, "#6FC3E8", "#6FDFFF", "#A6EEFF", "#63E0A3", "#8FA8FF", "#FF8F9A", "#A9BED4", "#6FDFFF", "#F0A35E", "#7F9CB8");
                }
                AddBuiltin("film", "胶片 Film", false, new string[]
        {
            "#140E09", "#1A120C", "#24170E", "#1FFFFFFF",
            "#F8EDDC", "#D9C5AB", "#AD977D",
            "#E6B26B", "#F5CC8E", "#1E1206",
            "#2AE6B26B", "#2AE6B26B", "#0DFFFFFF", "#A8C08A", "#F08F80",
            "#181009", "#22160D", "#F2120C08", "#0F0906", "#73090503",
            "#40E6B26B", "#0DFFFFFF", "#1AE6B26B", "#1AFFFFFF", "#38E6B26B",
            "#73A89278", "#A8C08A", "#E8B567", "#26F08F80", "#F5CC8E",
            "#14E6B26B", "#33F5E7D3", "#14FFFFFF", "#1AE6B26B",
            "#1FE0A458", "#1FF0A35E", "#1FA8C08A", "#1F9B8CFF"
        }, 8, 6, 6, 14, 0.95, "#090503", 0.45, "film");
                ThemeSpec filmSpec = FindBuiltin("film");
                if (filmSpec != null)
                {
                    filmSpec.BgFrom = "#2A1D13"; filmSpec.BgTo = "#120C08"; filmSpec.BgAngle = 180;
                    SetCategories(filmSpec, "#D9A05B", "#E6B26B", "#E8C87A", "#A8C08A", "#C9977A", "#E07A6E", "#C2B29C", "#D9A05B", "#E6B26B", "#A89278");
                }
        // 1.2.0: Ocean 海雾 promoted from the personal theme pack to a built-in theme.
                AddBuiltin("ocean", "海雾 Ocean", false, new string[]
        {
            "#061A26", "#0A2735", "#0E3344", "#13FFFFFF",
            "#F4F7FC", "#C6D1E2", "#9AABC4",
            "#5AD1D6", "#7FEAF0", "#06181A",
            "#245AD1D6", "#295AD1D6", "#0EFFFFFF", "#4ADE80", "#FF909B",
            "#101823", "#141C28", "#FA18212F", "#0C121C", "#730A0F18",
            "#385AD1D6", "#0EFFFFFF", "#165AD1D6", "#13FFFFFF", "#215AD1D6",
            "#737F90A9", "#6FDDA6", "#F1BE74", "#1FFF909B", "#7FEAF0",
            "#0E1218", "#E6FFFFFF", "#14FFFFFF", "#1A5AD1D6",
            "#1F5AD1D6", "#1FF0A35E", "#1F59C3A1", "#1FA78BFA"
        }, 16, 8, 8, 18, 0.94, "#0B0E13", 0.45, "ocean");
                ThemeSpec oceanSpec = FindBuiltin("ocean");
                if (oceanSpec != null)
                {
                    oceanSpec.BgFrom = "#0A2735"; oceanSpec.BgTo = "#04141F"; oceanSpec.BgAngle = 180;
                    SetCategories(oceanSpec, "#E8B25A", "#5AD1D6", "#E5B567", "#6FDDA6", "#9B8CFF", "#FF8F9A", "#9AA8BB", "#63D6F7", "#F0A35E", "#9AABC4");
                }
        Current = FindBuiltin("graphite");
    }

    static void SetCategories(ThemeSpec s, string folder, string report, string cert, string study, string video, string mod, string tool, string image, string audio, string unknown)
    {
        if (s == null || s.Categories == null) return;
        s.Categories["folder"] = folder; s.Categories["report"] = report; s.Categories["cert"] = cert;
        s.Categories["study"] = study; s.Categories["video"] = video; s.Categories["mod"] = mod;
        s.Categories["tool"] = tool; s.Categories["image"] = image; s.Categories["audio"] = audio; s.Categories["unknown"] = unknown;
    }

    static void AddBuiltin(string id, string name, bool light, string[] colors,
        int card, int field, int row, int panel, double surfaceAlpha, string scrimRgb, double scrimAlpha, string fxKind = "")
    {
        if (colors == null || colors.Length != PaletteRoles.Length)
            throw new ArgumentException("builtin palette size: " + id);
        ThemeSpec s = new ThemeSpec();
        s.Id = id; s.Name = name; s.IsLight = light; s.Builtin = true;
        for (int i = 0; i < PaletteRoles.Length; i++) s.SetRole(PaletteRoles[i], colors[i]);
        s.CardRadius = card; s.FieldRadius = field; s.RowRadius = row; s.PanelRadius = panel;
        s.SurfaceAlpha = surfaceAlpha;
        s.FxKind = fxKind ?? "";
        s.Scrim = WithAlpha(scrimRgb, scrimAlpha);
        s.BgKind = "gradient"; s.BgAngle = 180;
        s.Categories = DefaultCategories();
        BuiltinSpecs.Add(s);
    }

    public static Dictionary<string, string> DefaultCategories()
    {
        Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        // v105 redesign-spec 3.5: category accent colors (used for category icon tiles)
        d["folder"] = "#E8B25A";
        d["report"] = "#7C9CFF";
        d["cert"] = "#E5B567";
        d["study"] = "#5FE08E";
        d["video"] = "#B78CFF";
        d["mod"] = "#FF8E99";
        d["tool"] = "#9AA8BB";
        d["image"] = "#5CCFE6";
        d["audio"] = "#FFB067";
        d["unknown"] = "#8B97AD";
        return d;
    }

    public static ThemeSpec Find(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        string t = id.Trim();
        for (int i = 0; i < BuiltinSpecs.Count; i++)
            if (string.Equals(BuiltinSpecs[i].Id, t, StringComparison.OrdinalIgnoreCase)) return BuiltinSpecs[i];
        for (int i = 0; i < Installed.Count; i++)
            if (string.Equals(Installed[i].Id, t, StringComparison.OrdinalIgnoreCase)) return Installed[i];
        return null;
    }

    public static ThemeSpec FindBuiltin(string id)
    {
        for (int i = 0; i < BuiltinSpecs.Count; i++)
            if (string.Equals(BuiltinSpecs[i].Id, id, StringComparison.OrdinalIgnoreCase)) return BuiltinSpecs[i];
        return null;
    }

    public static string Normalize(string id)
    {
        ThemeSpec s = Find(id);
        return s == null ? "graphite" : s.Id;
    }

    public static string NameOf(string id)
    {
        ThemeSpec s = Find(id);
        if (s != null) return s.Name;
        s = Find("graphite");
        return s == null ? id : s.Name;
    }

    public static string CurrentId
    {
        get { return Current == null ? "graphite" : Current.Id; }
    }

    public static ThemeSpec CloneSpec(ThemeSpec s)
    {
        if (s == null) return null;
        ThemeSpec c = new ThemeSpec();
        c.Id = s.Id; c.Name = s.Name; c.IsLight = s.IsLight; c.Builtin = s.Builtin; c.IsInstalled = s.IsInstalled; c.FxKind = s.FxKind;
        c.Dir = s.Dir; c.Extends = s.Extends; c.Author = s.Author; c.Version = s.Version; c.PreviewFile = s.PreviewFile;
        c.Bg0 = s.Bg0; c.Bg1 = s.Bg1; c.Bg2 = s.Bg2; c.Stroke = s.Stroke;
        c.Text1 = s.Text1; c.Text2 = s.Text2; c.Text3 = s.Text3;
        c.Accent = s.Accent; c.AccentText = s.AccentText; c.OnAccent = s.OnAccent;
        c.AccentTint = s.AccentTint; c.SelectedBg = s.SelectedBg; c.HoverBg = s.HoverBg;
        c.NewDot = s.NewDot; c.Danger = s.Danger; c.Scrim = s.Scrim;
        c.Surface = s.Surface; c.Raised = s.Raised; c.Overlay = s.Overlay; c.Sunken = s.Sunken;
        c.AccentTintStrong = s.AccentTintStrong; c.HoverTint = s.HoverTint; c.PressTint = s.PressTint;
        c.Line = s.Line; c.LineStrong = s.LineStrong; c.TextDisabled = s.TextDisabled;
        c.Success = s.Success; c.Warning = s.Warning; c.DangerTint = s.DangerTint; c.FocusRing = s.FocusRing;
        c.GlassTint = s.GlassTint; c.GlassRim = s.GlassRim; c.GlassSheen = s.GlassSheen; c.BgAmbient = s.BgAmbient;
        c.ZoneNav = s.ZoneNav; c.ZoneFile = s.ZoneFile; c.ZoneShelf = s.ZoneShelf; c.ZoneAction = s.ZoneAction;
        c.SurfaceAlpha = s.SurfaceAlpha;
        c.CardRadius = s.CardRadius; c.FieldRadius = s.FieldRadius; c.RowRadius = s.RowRadius; c.PanelRadius = s.PanelRadius;
        c.BgKind = s.BgKind; c.BgFrom = s.BgFrom; c.BgTo = s.BgTo; c.BgAngle = s.BgAngle;
        c.BgImage = s.BgImage; c.BgImagePath = s.BgImagePath; c.BgScrim = s.BgScrim; c.BgBlur = s.BgBlur;
        c.Categories = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (s.Categories != null)
            foreach (KeyValuePair<string, string> kv in s.Categories) c.Categories[kv.Key] = kv.Value;
        return c;
    }

    // ---- colour helpers (WCAG 2.x relative luminance, alpha compositing) ----
    public static bool ParseHexColor(string hex, out int a, out int r, out int g, out int b)
    {
        a = 255; r = 0; g = 0; b = 0;
        if (string.IsNullOrEmpty(hex)) return false;
        string t = hex.Trim();
        if (t.Length > 0 && t[0] == '#') t = t.Substring(1);
        if (t.Length != 6 && t.Length != 8) return false;
        int ai = 255;
        if (t.Length == 8)
        {
            if (!int.TryParse(t.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ai)) return false;
            t = t.Substring(2);
        }
        int ri, gi, bi;
        if (!int.TryParse(t.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ri)) return false;
        if (!int.TryParse(t.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out gi)) return false;
        if (!int.TryParse(t.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out bi)) return false;
        a = ai; r = ri; g = gi; b = bi;
        return true;
    }

    public static int AlphaOfHex(string hex)
    {
        int a, r, g, b;
        if (!ParseHexColor(hex, out a, out r, out g, out b)) return 255;
        return a;
    }

    // Parse the user-facing syntax: "#RRGGBB" (strict) or "rgba(r,g,b,a)".
    // Returns "#RRGGBB" when opaque or "#AARRGGBB" when translucent; error null on success.
    public static string NormColor(string raw, out string error)
    {
        error = null;
        if (raw == null) { error = "empty color"; return null; }
        string t = raw.Trim();
        if (t.Length == 0) { error = "empty color"; return null; }
        if (t[0] == '#')
        {
            if (t.Length != 7)
            {
                error = "color must be #RRGGBB: " + raw;
                return null;
            }
            int ri, gi, bi;
            if (!int.TryParse(t.Substring(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ri) ||
                !int.TryParse(t.Substring(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out gi) ||
                !int.TryParse(t.Substring(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out bi))
            {
                error = "bad color: " + raw;
                return null;
            }
            return "#" + t.Substring(1).ToUpperInvariant();
        }
        if (t.StartsWith("rgba(", StringComparison.OrdinalIgnoreCase) && t.EndsWith(")", StringComparison.Ordinal))
        {
            string inside = t.Substring(5, t.Length - 6);
            string[] p = inside.Split(',');
            if (p.Length != 4) { error = "rgba needs 4 parts: " + raw; return null; }
            int ri, gi, bi;
            if (!int.TryParse(p[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out ri) ||
                !int.TryParse(p[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out gi) ||
                !int.TryParse(p[2].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out bi))
            {
                error = "bad rgba channel: " + raw;
                return null;
            }
            double al;
            if (!double.TryParse(p[3].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out al))
            {
                error = "bad rgba alpha: " + raw;
                return null;
            }
            if (ri < 0 || ri > 255 || gi < 0 || gi > 255 || bi < 0 || bi > 255 || al < 0 || al > 1)
            {
                error = "rgba out of range: " + raw;
                return null;
            }
            int aa = (int)Math.Round(al * 255.0);
            if (aa >= 255) return "#" + ri.ToString("X2") + gi.ToString("X2") + bi.ToString("X2");
            return "#" + aa.ToString("X2") + ri.ToString("X2") + gi.ToString("X2") + bi.ToString("X2");
        }
        error = "bad color syntax: " + raw;
        return null;
    }

    // Composite fg over an opaque bg; returns opaque "#RRGGBB".
    public static string BlendOver(string fgHex, string bgHex)
    {
        int fa, fr, fg, fb, ba, br, bg, bb;
        if (!ParseHexColor(fgHex, out fa, out fr, out fg, out fb)) return "#000000";
        if (!ParseHexColor(bgHex, out ba, out br, out bg, out bb)) { br = 0; bg = 0; bb = 0; }
        double a = fa / 255.0;
        int r = (int)Math.Round(fr * a + br * (1 - a));
        int g = (int)Math.Round(fg * a + bg * (1 - a));
        int b = (int)Math.Round(fb * a + bb * (1 - a));
        if (r < 0) r = 0; if (r > 255) r = 255;
        if (g < 0) g = 0; if (g > 255) g = 255;
        if (b < 0) b = 0; if (b > 255) b = 255;
        return "#" + r.ToString("X2") + g.ToString("X2") + b.ToString("X2");
    }

    static double Linear(double c)
    {
        double s = c / 255.0;
        return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
    }

    public static double RelLum(string opaqueHex)
    {
        int a, r, g, b;
        if (!ParseHexColor(opaqueHex, out a, out r, out g, out b)) return 0;
        return 0.2126 * Linear(r) + 0.7152 * Linear(g) + 0.0722 * Linear(b);
    }

    public static double ContrastHex(string aHex, string bHex)
    {
        double la = RelLum(aHex), lb = RelLum(bHex);
        double hi = Math.Max(la, lb), lo = Math.Min(la, lb);
        return (hi + 0.05) / (lo + 0.05);
    }

    // WCAG contrast between a foreground (may be translucent) and an opaque background.
    public static double ContrastRatio(string fgHex, string bgHex)
    {
        if (string.IsNullOrEmpty(fgHex) || string.IsNullOrEmpty(bgHex)) return 0;
        return ContrastHex(BlendOver(fgHex, bgHex), bgHex);
    }

    static string Fmt(double d)
    {
        return d.ToString("0.00", CultureInfo.InvariantCulture);
    }

    // v147: pure helper moved to ThemeColors (L0) so UiTheme does not need to call ThemeManager.
    public static string WithAlpha(string hex, double alpha)
    {
        return ThemeColors.WithAlpha(hex, alpha);
    }

    // v2 uplift (P0-B1): schema v1 packs (and no-parent packs) miss named v2 tokens — fill from the
    // light/dark default tables so old packs keep loading; tokens already present (from parent or pack) are kept.
    public static void FillMissingV2(ThemeSpec s)
    {
        if (s == null) return;
        bool light = s.IsLight;
        if (string.IsNullOrEmpty(s.Surface)) s.Surface = light ? "#FBFAF7" : "#101823";
        if (string.IsNullOrEmpty(s.Raised)) s.Raised = light ? "#FFFFFF" : "#141C28";
        if (string.IsNullOrEmpty(s.Overlay)) s.Overlay = light ? "#FAFFFEFB" : "#FA18212F";
        if (string.IsNullOrEmpty(s.Sunken)) s.Sunken = light ? "#F3F0EA" : "#0C121C";
        if (string.IsNullOrEmpty(s.AccentTintStrong)) s.AccentTintStrong = WithAlpha(s.Accent, light ? 0.16 : 0.22);
        if (string.IsNullOrEmpty(s.HoverTint)) s.HoverTint = light ? "#0B101828" : "#0EFFFFFF";
        if (string.IsNullOrEmpty(s.PressTint)) s.PressTint = light ? "#13101828" : "#16FFFFFF";
        if (string.IsNullOrEmpty(s.Line)) s.Line = s.Stroke;
        if (string.IsNullOrEmpty(s.LineStrong)) s.LineStrong = light ? "#24101828" : "#21FFFFFF";
        if (string.IsNullOrEmpty(s.TextDisabled)) s.TextDisabled = light ? "#737A8291" : "#737F90A9";
        if (string.IsNullOrEmpty(s.Success)) s.Success = light ? "#1E7F4F" : "#6FDDA6";
        if (string.IsNullOrEmpty(s.Warning)) s.Warning = light ? "#8A5400" : "#F1BE74";
        if (string.IsNullOrEmpty(s.DangerTint)) s.DangerTint = light ? "#14B83232" : "#1FFF909B";
        if (string.IsNullOrEmpty(s.FocusRing)) s.FocusRing = light ? "#2F6FE0" : "#A9BFFF";
        if (string.IsNullOrEmpty(s.GlassTint)) s.GlassTint = light ? "#F7F3EE" : "#0E1218";
        if (string.IsNullOrEmpty(s.GlassRim)) s.GlassRim = "#E6FFFFFF";
        if (string.IsNullOrEmpty(s.GlassSheen)) s.GlassSheen = light ? "#80FFFFFF" : "#14FFFFFF";
        if (string.IsNullOrEmpty(s.BgAmbient)) s.BgAmbient = light ? "#122F6FE0" : "#1A7C9CFF";
        // v132: old packs miss the zone tokens — derive soft fallbacks from accent + palette base (never fail to load).
        double zAlpha = light ? 0.09 : 0.12;
        if (string.IsNullOrEmpty(s.ZoneNav)) s.ZoneNav = WithAlpha(s.Accent, zAlpha);
        if (string.IsNullOrEmpty(s.ZoneFile)) s.ZoneFile = WithAlpha(light ? "#C26A1B" : "#F0A35E", zAlpha);
        if (string.IsNullOrEmpty(s.ZoneShelf)) s.ZoneShelf = WithAlpha(light ? "#1F8A6B" : "#59C3A1", zAlpha);
        if (string.IsNullOrEmpty(s.ZoneAction)) s.ZoneAction = WithAlpha(light ? "#6D4FCB" : "#A78BFA", zAlpha);
        if (s.SurfaceAlpha <= 0) s.SurfaceAlpha = 0.94;
        if (double.IsNaN(s.SurfaceAlpha) || s.SurfaceAlpha > 1.0) s.SurfaceAlpha = 1.0;
        if (s.SurfaceAlpha < 0.5) s.SurfaceAlpha = 0.5;
        if (string.IsNullOrEmpty(s.Scrim)) s.Scrim = "#9E000000";
    }

    // v2 uplift (P0-B1): content-surface gates (text/surface >= 12, text2/surface >= 7, text3/surface >= 4.5,
    // accentText/surface >= 4.5, onAccent/accent >= 4.5, text2/raised >= 4.5) + legacy text-on-bg gates.
    // Text is only ever painted on L1 content surfaces; the glass worst-case backdrop is reported by contrast_audit.py.
    public static bool ValidateTheme(ThemeSpec s, out string err)
    {
        err = "";
        if (s == null) { err = "null theme"; return false; }
        string[] need = { s.Bg0, s.Bg1, s.Bg2, s.Stroke, s.Text1, s.Text2, s.Text3, s.Accent, s.AccentText, s.OnAccent, s.AccentTint, s.SelectedBg, s.HoverBg, s.NewDot, s.Danger };
        for (int i = 0; i < need.Length; i++)
            if (string.IsNullOrEmpty(need[i])) { err = "missing core color token"; return false; }
        string[] need2 = { s.Surface, s.Raised, s.Overlay, s.Sunken, s.AccentTintStrong, s.HoverTint, s.PressTint, s.Line, s.LineStrong, s.TextDisabled, s.Success, s.Warning, s.DangerTint, s.FocusRing, s.GlassTint, s.GlassRim, s.GlassSheen, s.BgAmbient, s.ZoneNav, s.ZoneFile, s.ZoneShelf, s.ZoneAction };
        for (int i = 0; i < need2.Length; i++)
            if (string.IsNullOrEmpty(need2[i])) { err = "missing v2 color token"; return false; }

        string bg0E = BlendOver(s.Bg0, "#000000");
        string bg1E = BlendOver(s.Bg1, bg0E);
        string bg2E = BlendOver(s.Bg2, bg0E);
        string selE = BlendOver(s.SelectedBg, bg0E);
        string hoverE = BlendOver(s.HoverBg, bg0E);
        string tintE = BlendOver(s.AccentTint, bg0E);
        string accentE = BlendOver(s.Accent, bg0E);
        string surfaceE = BlendOver(WithAlpha(s.Surface, s.SurfaceAlpha), bg0E);
        string raisedE = BlendOver(s.Raised, bg0E);

        string[] fgName = { "text1", "text2", "text3", "accentText", "danger" };
        string[] fgVal = { s.Text1, s.Text2, s.Text3, s.AccentText, s.Danger };
        string[] bgName = { "bg0", "bg1", "bg2" };
        string[] bgVal = { bg0E, bg1E, bg2E };
        for (int f = 0; f < fgName.Length; f++)
        {
            for (int b = 0; b < bgName.Length; b++)
            {
                double cr = ContrastRatio(fgVal[f], bgVal[b]);
                if (cr + 1e-9 < 4.5)
                {
                    err = "contrast " + fgName[f] + " on " + bgName[b] + " = " + Fmt(cr) + " < 4.5";
                    return false;
                }
            }
        }
        double c1 = ContrastRatio(s.Text1, selE);
        if (c1 + 1e-9 < 4.5) { err = "contrast text1 on selectedBg = " + Fmt(c1) + " < 4.5"; return false; }
        double c2 = ContrastRatio(s.Text1, hoverE);
        if (c2 + 1e-9 < 4.5) { err = "contrast text1 on hoverBg = " + Fmt(c2) + " < 4.5"; return false; }
        double c3 = ContrastRatio(s.OnAccent, accentE);
        if (c3 + 1e-9 < 4.5) { err = "contrast onAccent on accent = " + Fmt(c3) + " < 4.5"; return false; }
        double c4 = ContrastRatio(s.AccentText, tintE);
        if (c4 + 1e-9 < 4.5) { err = "contrast accentText on accentTint = " + Fmt(c4) + " < 4.5"; return false; }

        double ts1 = ContrastRatio(s.Text1, surfaceE);
        if (ts1 + 1e-9 < 12.0) { err = "contrast text1 on surface = " + Fmt(ts1) + " < 12"; return false; }
        double ts2 = ContrastRatio(s.Text2, surfaceE);
        if (ts2 + 1e-9 < 7.0) { err = "contrast text2 on surface = " + Fmt(ts2) + " < 7"; return false; }
        double ts3 = ContrastRatio(s.Text3, surfaceE);
        if (ts3 + 1e-9 < 4.5) { err = "contrast text3 on surface = " + Fmt(ts3) + " < 4.5"; return false; }
        double tas = ContrastRatio(s.AccentText, surfaceE);
        if (tas + 1e-9 < 4.5) { err = "contrast accentText on surface = " + Fmt(tas) + " < 4.5"; return false; }
        double tr2 = ContrastRatio(s.Text2, raisedE);
        if (tr2 + 1e-9 < 4.5) { err = "contrast text2 on raised = " + Fmt(tr2) + " < 4.5"; return false; }

        // v2: light themes use scrim .30/.32 by design; dark themes keep the stronger .45 floor.
        string sc = string.IsNullOrEmpty(s.BgScrim) ? s.Scrim : s.BgScrim;
        int sa = AlphaOfHex(sc);
        double minScrim = s.IsLight ? 0.28 : 0.45;
        if (sa + 1e-9 < minScrim * 255.0)
        {
            err = "scrim alpha " + Fmt(sa / 255.0) + " < " + Fmt(minScrim);
            return false;
        }
        return true;
    }

    // ---- compatibility bridge: old hard-coded UI hex -> semantic role of active theme ----
    static void AddRole(Dictionary<string, string> d, string role, params string[] hexes)
    {
        for (int i = 0; i < hexes.Length; i++) d[hexes[i].ToUpperInvariant()] = role;
    }

    static Dictionary<string, string> BuildLegacyRoles()
    {
        Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        AddRole(d, "Text1",
            "#F2F6FD", "#FFFFFF", "#EAF1FF", "#E9F0FF", "#F4F8FF", "#EAF2FF", "#E8EEF8", "#F3F5FA", "#E7EEFA", "#F0F4FB");
        AddRole(d, "Text2",
            "#C2D0E4", "#C4CFDE", "#C9D6E8", "#B9C8DE", "#D7E1F2", "#DCE9FF", "#DCE7F7", "#CFE0FF", "#C6DAFF");
        AddRole(d, "Text3",
            "#9AABC4", "#ABBDD6", "#AEBDD3", "#9FB0C8", "#93A6C2", "#93A3BA", "#8A9CB8", "#8FA0B8",
            "#9FB3D0", "#9FB6D6", "#78889F", "#6F7D93", "#5E6E86", "#8FA3BF", "#93A2B8", "#8C9BB2", "#AAB8CC", "#A9B8CE");
        AddRole(d, "Accent",
            "#7FB4FF", "#9CC0FF", "#9DC0FF", "#8FC0FF", "#4C7DFF", "#2F6BFF", "#A9C0FF", "#4D7FB4FF");
        AddRole(d, "AccentText",
            "#8FB4FF", "#C6DAFF", "#9FC4FF", "#DC9CFF");
        AddRole(d, "Bg0", "#121822", "#FF121A26");
        AddRole(d, "Bg1", "#FF151A24", "#FF1E2A3A");
        AddRole(d, "Bg2",
            "#FF161B25", "#FF1A2130", "#FF1E2638", "#FF23314F", "#F21A2130", "#E61B2740", "#FF1E2A3A");
        AddRole(d, "HoverBg", "#FF2A3446", "#FF263754", "#FF2A3446", "#1E2B45");
        AddRole(d, "SelectedBg", "#332F6BFF");
        AddRole(d, "Stroke", "#FF3A475C", "#FF4A556B", "#33FFFFFF", "#1AFFFFFF", "#2EFFFFFF", "#22FFFFFF");
        AddRole(d, "NewDot", "#4ADE80");
        AddRole(d, "Danger", "#F87171", "#FF6B6B");
        return d;
    }

    static bool IsWhiteAlpha(string up)
    {
        // #AARRGGBB, AA in (00, FF), RGB == FFFFFF
        if (up == null || up.Length != 9 || up[0] != '#') return false;
        if (!string.Equals(up.Substring(3), "FFFFFF", StringComparison.OrdinalIgnoreCase)) return false;
        string aa = up.Substring(1, 2);
        if (aa == "FF" || aa == "00") return false;
        return true;
    }

    public static string MapHex(string hex)
    {
        if (string.IsNullOrEmpty(hex) || hex.Length < 7 || hex[0] != '#') return hex;
        string up = hex.ToUpperInvariant();
        string role;
        if (LegacyRoles.TryGetValue(up, out role))
        {
            string v = Current == null ? null : Current.Role(role);
            if (!string.IsNullOrEmpty(v)) return v;
        }
        if (Current != null && Current.IsLight && IsWhiteAlpha(up))
            return "#" + up.Substring(1, 2) + "000000";
        return hex;
    }
}

static class UiTheme
{
    public static ThemeSpec Spec;
    public static SolidColorBrush Bg0, Bg1, Bg2, Stroke, Text1, Text2, Text3;
    public static SolidColorBrush Accent, AccentText, OnAccent, AccentTint, SelectedBg, HoverBg, NewDot, Danger;
    // v2 uplift (P0-B1): named semantic brushes — non-frozen shared instances, mutated in place by Set()
    // so D-batch crossfade can animate .Color without re-resolving brush references.
    public static SolidColorBrush Surface, Raised, Overlay, Sunken, Scrim, Line, LineStrong, HoverTint, PressTint,
        AccentTintStrong, FocusRing, TextDisabled, Success, Warning, DangerTint, GlassTint, GlassRim, GlassSheen, BgAmbient,
        ZoneNav, ZoneFile, ZoneShelf, ZoneAction;

    static Color ParseBrushColor(string hex)
    {
        if (string.IsNullOrEmpty(hex)) hex = "#00000000";
        return (Color)ColorConverter.ConvertFromString(hex);
    }

    // v2 uplift (P0-B1): shared non-frozen brush; .Color changed in place when the instance already exists.
    static void Bind(ref SolidColorBrush field, string hex)
    {
        Color c = ParseBrushColor(hex);
        if (field == null || field.IsFrozen) field = new SolidColorBrush(c);
        else if (field.Color != c) field.Color = c;
    }

    public static void Set(ThemeSpec s)
    {
        Spec = s;
        Bind(ref Bg0, s.Bg0); Bind(ref Bg1, s.Bg1); Bind(ref Bg2, s.Bg2); Bind(ref Stroke, s.Stroke);
        Bind(ref Text1, s.Text1); Bind(ref Text2, s.Text2); Bind(ref Text3, s.Text3);
        Bind(ref Accent, s.Accent); Bind(ref AccentText, s.AccentText); Bind(ref OnAccent, s.OnAccent);
        Bind(ref AccentTint, s.AccentTint); Bind(ref SelectedBg, s.SelectedBg); Bind(ref HoverBg, s.HoverBg);
        Bind(ref NewDot, s.NewDot); Bind(ref Danger, s.Danger);
        Bind(ref Surface, ThemeColors.WithAlpha(s.Surface, s.SurfaceAlpha)); Bind(ref Raised, s.Raised);
        Bind(ref Overlay, s.Overlay); Bind(ref Sunken, s.Sunken); Bind(ref Scrim, s.Scrim);
        Bind(ref Line, s.Line); Bind(ref LineStrong, s.LineStrong);
        Bind(ref HoverTint, s.HoverTint); Bind(ref PressTint, s.PressTint);
        Bind(ref AccentTintStrong, s.AccentTintStrong); Bind(ref FocusRing, s.FocusRing);
        Bind(ref TextDisabled, s.TextDisabled); Bind(ref Success, s.Success); Bind(ref Warning, s.Warning);
        Bind(ref DangerTint, s.DangerTint); Bind(ref GlassTint, s.GlassTint); Bind(ref GlassRim, s.GlassRim);
        Bind(ref GlassSheen, s.GlassSheen); Bind(ref BgAmbient, s.BgAmbient);
        Bind(ref ZoneNav, s.ZoneNav); Bind(ref ZoneFile, s.ZoneFile); Bind(ref ZoneShelf, s.ZoneShelf); Bind(ref ZoneAction, s.ZoneAction);
        UiMetrics.RCard = s.CardRadius;
        UiMetrics.RCtrl = s.FieldRadius;
        UiMetrics.RRow = s.RowRadius;
        UiMetrics.RPanel = s.PanelRadius;
    }

    public static LinearGradientBrush BackgroundBrush()
    {
        if (Spec == null) return new LinearGradientBrush(Colors.Black, Colors.Black, 90);
        string from, to;
        if (Spec.BgKind == "solid")
        {
            from = string.IsNullOrEmpty(Spec.BgFrom) ? Spec.Bg1 : Spec.BgFrom;
            to = from;
        }
        else if (Spec.BgKind == "image" || Spec.BgKind == "wallpaper")
        {
            from = Spec.Bg1;
            to = Spec.Bg0;
        }
        else
        {
            from = string.IsNullOrEmpty(Spec.BgFrom) ? Spec.Bg1 : Spec.BgFrom;
            to = string.IsNullOrEmpty(Spec.BgTo) ? Spec.Bg0 : Spec.BgTo;
        }
        int ang = Spec.BgAngle;
        if (ang < 0 || ang > 360) ang = 180;
        double rad = ang * Math.PI / 180.0;
        double dx = Math.Sin(rad) * 0.5;
        double dy = -Math.Cos(rad) * 0.5;
        LinearGradientBrush bg = new LinearGradientBrush();
        bg.StartPoint = new Point(0.5 - dx, 0.5 - dy);
        bg.EndPoint = new Point(0.5 + dx, 0.5 + dy);
        bg.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(from), 0));
        bg.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(to), 1));
        bg.Freeze();
        return bg;
    }

    public static void ApplyBackground(Border root)
    {
        if (root == null) return;
        root.Background = BackgroundBrush();
    }
}

// P0-B2: centralized legacy literal table. All old hard-coded hex values live here
// (ThemeSystem.cs only); Ui.Br()/MapHex() still resolve them through the active theme.
public static class LegacyHex
{
    public const string X000000 = "#000000";
    public const string X00000000 = "#00000000";
    public const string X00161B25 = "#00161B25";
    public const string X01000000 = "#01000000";
    public const string X0B1424 = "#0B1424";
    public const string X0C0E13 = "#0C0E13";
    public const string X12FFFFFF = "#12FFFFFF";
    public const string X13203A = "#13203A";
    public const string X14FFFFFF = "#14FFFFFF";
    public const string X15181E = "#15181E";
    public const string X1AFFFFFF = "#1AFFFFFF";
    public const string X1FFFFFFF = "#1FFFFFFF";
    public const string X22FFFFFF = "#22FFFFFF";
    public const string X26FFFFFF = "#26FFFFFF";
    public const string X28FFFFFF = "#28FFFFFF";
    public const string X2C5BD6 = "#2C5BD6";
    public const string X2ED573 = "#2ED573";
    public const string X2EFFFFFF = "#2EFFFFFF";
    public const string X2F6BFF = "#2F6BFF";
    public const string X30FFFFFF = "#30FFFFFF";
    public const string X33000000 = "#33000000";
    public const string X332F6BFF = "#332F6BFF";
    public const string X33FFFFFF = "#33FFFFFF";
    public const string X3AFFFFFF = "#3AFFFFFF";
    public const string X3FFFFFFF = "#3FFFFFFF";
    public const string X40FFFFFF = "#40FFFFFF";
    public const string X4ADE80 = "#4ADE80";
    public const string X4D7FB4FF = "#4D7FB4FF";
    public const string X4DA6FF = "#4DA6FF";
    public const string X5A7FB4FF = "#5A7FB4FF";
    public const string X5AD1D6 = "#5AD1D6";
    public const string X5E6E86 = "#5E6E86";
    public const string X5EFFFFFF = "#5EFFFFFF";
    public const string X66000000 = "#66000000";
    public const string X667FB4FF = "#667FB4FF";
    public const string X66FFFFFF = "#66FFFFFF";
    public const string X6FD3A8 = "#6FD3A8";
    public const string X7B61FF = "#7B61FF";
    public const string X7F8FA8 = "#7F8FA8";
    public const string X7FB4FF = "#7FB4FF";
    public const string X80FFFFFF = "#80FFFFFF";
    public const string X8C9BB2 = "#8C9BB2";
    public const string X8FA0B8 = "#8FA0B8";
    public const string X8FA3BF = "#8FA3BF";
    public const string X8FB4FF = "#8FB4FF";
    public const string X8FC0FF = "#8FC0FF";
    public const string X93A3BA = "#93A3BA";
    public const string X99060A12 = "#99060A12";
    public const string X9AA7B8 = "#9AA7B8";
    public const string X9AA8FF = "#9AA8FF";
    public const string X9AABC4 = "#9AABC4";
    public const string X9CC0FF = "#9CC0FF";
    public const string X9E000000 = "#9E000000";
    public const string X9FB0C8 = "#9FB0C8";
    public const string X9FB3D0 = "#9FB3D0";
    public const string X9FB6D6 = "#9FB6D6";
    public const string X9FC4FF = "#9FC4FF";
    public const string XA6000000 = "#A6000000";
    public const string XA9B8CE = "#A9B8CE";
    public const string XABBDD6 = "#ABBDD6";
    public const string XAEBDD3 = "#AEBDD3";
    public const string XAFCBFF = "#AFCBFF";
    public const string XB304070C = "#B304070C";
    public const string XB3DCE9FF = "#B3DCE9FF";
    public const string XB8070B12 = "#B8070B12";
    public const string XB8FFFFFF = "#B8FFFFFF";
    public const string XC2D0E4 = "#C2D0E4";
    public const string XC6DAFF = "#C6DAFF";
    public const string XC792EA = "#C792EA";
    public const string XC9D6E8 = "#C9D6E8";
    public const string XCC000000 = "#CC000000";
    public const string XCC0B1220 = "#CC0B1220";
    public const string XD7E1F2 = "#D7E1F2";
    public const string XDCE7F7 = "#DCE7F7";
    public const string XDCE9FF = "#DCE9FF";
    public const string XE6141B26 = "#E6141B26";
    public const string XE61B2740 = "#E61B2740";
    public const string XE7C35A = "#E7C35A";
    public const string XE7EEFA = "#E7EEFA";
    public const string XE8C86A = "#E8C86A";
    public const string XE8EEF8 = "#E8EEF8";
    public const string XE8FFFFFF = "#E8FFFFFF";
    public const string XE9F0FF = "#E9F0FF";
    public const string XEAF1FF = "#EAF1FF";
    public const string XEAF2FF = "#EAF2FF";
    public const string XF00B1220 = "#F00B1220";
    public const string XF0788C = "#F0788C";
    public const string XF21A2130 = "#F21A2130";
    public const string XF2A65A = "#F2A65A";
    public const string XF2F6FD = "#F2F6FD";
    public const string XF4F8FF = "#F4F8FF";
    public const string XFF121A26 = "#FF121A26";
    public const string XFF151A24 = "#FF151A24";
    public const string XFF161B25 = "#FF161B25";
    public const string XFF1E2A3A = "#FF1E2A3A";
    public const string XFF263754 = "#FF263754";
    public const string XFF2A3446 = "#FF2A3446";
    public const string XFF5C5C = "#FF5C5C";
    public const string XFF6B6B = "#FF6B6B";
    public const string XFF6FB5 = "#FF6FB5";
    public const string XFF8A8A = "#FF8A8A";
    public const string XFF9F43 = "#FF9F43";
    public const string XFFD93D = "#FFD93D";
    public const string XFFFFFF = "#FFFFFF";
    public const string X66080C12 = "#66080C12";
    public const string XE80D1119 = "#E80D1119";
    public const string XF40E141E = "#F40E141E";
    public const string X337FB4FF = "#337FB4FF";
}
