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


class Settings
{
    public bool HideIcons = true;
    public bool AutoStart = true;
    public string ShelfPath = "";
    public bool MovedShelf = false;
    public string ShelfOfferFor = "";
    public bool PinOpen = false;     // 抽屉常开（默认一直展开，全屏游戏时自动让位）
    // v84b「鼠标离开就收」的判定参数：不是一离开就收，而是按光标离窗口多远分档 + 连续在外时长
    public bool AutoCollapse = true; // 总开关：关掉后只有切窗口 / Esc 才会收
    public int LeaveEdgeMs = 1200;   // 贴着窗口边缘（<= leaveEdgePx）离开，宽容 1.2s
    public int LeaveMidMs = 700;     // 中距离离开
    public int LeaveFarMs = 260;     // 远离（>= leaveFarPx）几乎立刻收
    public int LeaveEdgePx = 60;     // 「贴边」距离（DIP）
    public int LeaveFarPx = 220;     // 「远离」距离（DIP）
    public string TaskbarTint = "auto";   // 任务栏图标自适应：auto=按亮度自动切深浅，off=不干预
    public string ThemeId = "graphite";   // v105: fluent / graphite / paper (invalid -> graphite)
    // 全屏白名单：这些程序的窗口铺满屏幕时不算「该让位的全屏」，抽屉和拉手继续显示（分号分隔，进程名或标题包含即命中）
    public string FullscreenExempt = "DeepSeek Harness;msedge;chrome;firefox;Code;potplayermini64;vlc;mpv;Video.UI";
    // 游戏/影音模式：开 = 拉手彻底不显示，抽屉只能靠 Ctrl+Shift+D 或托盘打开；
    // 关 = 拉手常显在桌面（真独占全屏时仍按现有规则临时让位）。
    public bool GameMode = false;   // 只在本次运行内有效，不写配置：每次启动都从关闭开始
    // v39：每个 tab 的排序（kind:1=升序 kind:0=降序）与缩略图开关
    public string Sort0 = "name:1";
    public string Sort1 = "name:1";
    public string Sort2 = "name:1";
    public bool Thumbnails = true;
    // v106e: 材质与主题解耦：opaque（不透明）/ acrylic（轻玻璃，系统亚克力）/ glass（真玻璃，实时后景+着色器）
    public string Material = "glass";
    // 鼠标周围光晕：0 关 / 1 轻微（默认）/ 2 明显
    public int PointerFx = 1;
    // v111: 截图/录屏可见性（参考岛仔「在截图和录屏中隐藏岛仔」）：false=默认可见（外部截图能拍到抽屉），true=支持的截图/录屏工具会略过抽屉
    public bool HideInCapture = false;
    // v113 P0-A：减少动效（默认 false=跟随系统；true 时强制 reduced-motion；ini 键 reduceMotion）
    public bool ReduceMotion = false;
    // v310-signature: 主题特色动效（ini 键 themeFx，默认 1；0=静态特色配色/边框/标签）
    public int ThemeFx = 1;
    // v144-clickselect: 「单击直接启动应用」已移除；单击只负责选中，打开走双击 / 回车。
    // v116-hover-clean: 悬停放大 0 关 / 1 轻微 1.15× / 2 标准 1.26×（默认标准）
    // v132-wb-foundation: 挤压邻项（hoverPush）已彻底删除——旧 ini 的 hoverPush 行忽略且不再回写
    public int HoverScale = 2;
    public static int NormalizeHoverScale(int v) { return v < 1 ? 1 : (v > 3 ? 3 : v); }
    // v121 B3: 标准抽屉宽度三档 460/520/600（默认 520，ini 键 drawerWidth）
    public int DrawerWidth = 520;
    public static int NormalizeDrawerWidth(int v) { return v == 460 ? 460 : (v == 600 ? 600 : 520); }
    // 兼容 v105f/v105g 的旧 glass=0/1/2 调用点（读写 Material）
    public int Glass
    {
        get { return Material == "glass" ? 2 : (Material == "acrylic" ? 1 : 0); }
        set { Material = value >= 2 ? "glass" : (value == 1 ? "acrylic" : "opaque"); }
    }
    public static string NormalizeMaterial(string v)
    {
        string m = (v ?? "").Trim().ToLowerInvariant();
        if (m == "glass" || m == "2" || m == "trueglass" || m == "true") return "glass";
        if (m == "acrylic" || m == "light" || m == "1") return "acrylic";
        return "opaque";
    }
    // v43：视图 0 网格 / 1 单行 / 2 双行 / 3 紧凑（按 tab 记忆：应用/文件/收纳）
    public int ViewMode = 0;   // 兼容旧配置：没有 viewMode0/1/2 时作为三者默认值
    public int ViewMode0 = 0;
    public string SuggestIgnore = "";   // 智能建议被忽略的批次（桶|数量，逗号分隔）
    public int ViewMode1 = 0;
    public int ViewMode2 = 0;
    public bool AutoPlanPrompt = false;   // v105d: 打开抽屉时自动弹出整理计划（仍需用户确认才会移动）
    public bool OnboardingDone = false;   // v1.1: 首次启动向导是否已完成/跳过（设置 › 关于 可重新运行）
    public bool AutoOpenNewFile = true;   // v279: 桌面出现新文件（拖入/下载完成）时自动打开抽屉、切到文件页并选中
    public bool UpdateAutoCheck = true;   // v288-update: 启动约 5 秒后后台自动检查更新
    // v64：每个收纳盒独立记视图 + 滚动位置（key=目录名，根目录记 __shelf__）
    public Dictionary<string, int> ShelfView = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, double> ShelfScroll = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

    public static string B64(string s)
    {
        try { return Convert.ToBase64String(Encoding.UTF8.GetBytes(s == null ? "" : s)); }
        catch { return ""; }
    }

    public static string UnB64(string s)
    {
        try { return Encoding.UTF8.GetString(Convert.FromBase64String(s == null ? "" : s)); }
        catch { return ""; }
    }

    public static string ShelfKeyOf(string dir)
    {
        if (string.IsNullOrEmpty(dir)) return "__shelf__";
        string t = dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string n = Path.GetFileName(t);
        return string.IsNullOrEmpty(n) ? t.ToLowerInvariant() : n;
    }

    public int ViewForShelf(string dir)
    {
        int m;
        if (ShelfView.TryGetValue(ShelfKeyOf(dir), out m) && m >= 0 && m <= 3) return m;
        return ViewForTab(2);
    }

    public void SetViewForShelf(string dir, int m)
    {
        if (m < 0 || m > 3) m = 0;
        ShelfView[ShelfKeyOf(dir)] = m;
        ViewMode = m;
    }

    public double ScrollFor(string key)
    {
        double v;
        if (!string.IsNullOrEmpty(key) && ShelfScroll.TryGetValue(key, out v) && v > 0) return v;
        return 0;
    }

    public void SetScrollFor(string key, double v)
    {
        if (string.IsNullOrEmpty(key)) return;
        if (v < 0) v = 0;
        ShelfScroll[key] = v;
    }

    public int ViewForTab(int tab)
    {
        int m = tab == 0 ? ViewMode0 : (tab == 1 ? ViewMode1 : ViewMode2);
        return (m < 0 || m > 3) ? 0 : m;
    }

    public void SetViewForTab(int tab, int m)
    {
        if (m < 0 || m > 3) m = 0;
        if (tab == 0) ViewMode0 = m; else if (tab == 1) ViewMode1 = m; else ViewMode2 = m;
        ViewMode = m;
    }
    // v41：收纳盒顺序 / 置顶（逗号分隔的盒子目录名）
    public string ShelfOrder = "";
    public string ShelfPins = "";
    public Dictionary<string, string> Overrides = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    // v104: 文件页归类覆盖（完整路径 -> 组名）；v232 起不再有自动分组开关（旧 fileGroup 键忽略）
    public Dictionary<string, string> ClassOv = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    // v105 整理计划：组名 -> 目标收纳盒目录名（空串=不整理）；ReadDocContent=识别时读文档正文
    public Dictionary<string, string> BoxMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    public bool ReadDocContent = true;
    // v106d: 分类规则用户关键词（类名 -> 以 | 分隔的关键词；无条目=用内置规则）
    public Dictionary<string, string> RuleKw = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    public List<string> MovePins = new List<string>();                                  // 移动面板里钉住的位置（完整目录路径）
    public Dictionary<string, string> MoveLast = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); // 扩展名 -> 上次移动目标
    public List<string> MoveRecent = new List<string>();                               // 移动面板「最近」列表（最多 6 条）
    public string MoveLastDir = "";                                                     // 移动面板上次浏览的目录（v96c）
    public string SmartSets = "";                                                       // v106f F7: saved smart sets (encoded list)
    public string WbCollapsed = "";                                                     // v134-wb-canvas: workbench collapsed canvases (B64, | separated)
    // v224-shortcuts: 可自定义快捷键（完整绑定文本，如 Ctrl+Shift+D；非法/空时回退默认）
    public string KeyToggleDrawer = KeyMap.DefaultToggleDrawer;
    public string KeySearch = KeyMap.DefaultSearch;
    public string KeyRename = KeyMap.DefaultRename;
    public string KeyDelete = KeyMap.DefaultDelete;
    public string KeySelectAll = KeyMap.DefaultSelectAll;
    public string KeyCopy = KeyMap.DefaultCopy;
    public string KeyCut = KeyMap.DefaultCut;
    public string KeyPaste = KeyMap.DefaultPaste;
    public string KeyUndo = KeyMap.DefaultUndo;

    public string GetShortcut(string id)
    {
        string b;
        switch (id)
        {
            case KeyMap.ToggleDrawer: b = KeyToggleDrawer; break;
            case KeyMap.Search: b = KeySearch; break;
            case KeyMap.Rename: b = KeyRename; break;
            case KeyMap.Delete: b = KeyDelete; break;
            case KeyMap.SelectAll: b = KeySelectAll; break;
            case KeyMap.Copy: b = KeyCopy; break;
            case KeyMap.Cut: b = KeyCut; break;
            case KeyMap.Paste: b = KeyPaste; break;
            case KeyMap.Undo: b = KeyUndo; break;
            default: b = ""; break;
        }
        if (string.IsNullOrEmpty(b)) return KeyMap.DefaultOf(id);
        string norm, err;
        if (KeyMap.TryNormalizeBinding(id, b, out norm, out err)) return norm;
        return KeyMap.DefaultOf(id);
    }

    public void SetShortcut(string id, string binding)
    {
        switch (id)
        {
            case KeyMap.ToggleDrawer: KeyToggleDrawer = binding ?? ""; break;
            case KeyMap.Search: KeySearch = binding ?? ""; break;
            case KeyMap.Rename: KeyRename = binding ?? ""; break;
            case KeyMap.Delete: KeyDelete = binding ?? ""; break;
            case KeyMap.SelectAll: KeySelectAll = binding ?? ""; break;
            case KeyMap.Copy: KeyCopy = binding ?? ""; break;
            case KeyMap.Cut: KeyCut = binding ?? ""; break;
            case KeyMap.Paste: KeyPaste = binding ?? ""; break;
            case KeyMap.Undo: KeyUndo = binding ?? ""; break;
        }
    }


    public static string Dir
    {
        get { return AppPaths.Dir; }
    }

    public static string FilePath
    {
        get { return Path.Combine(Dir, "settings.ini"); }
    }

    public static Settings Load()
    {
        Settings s = new Settings();
        try
        {
            if (File.Exists(FilePath))
            {
                string[] lines = File.ReadAllLines(FilePath);
                bool legacyView = false;
                bool tabView = false;
                bool materialSeen = false;
                foreach (string line in lines)
                {
                    int i = line.IndexOf('=');
                    if (i <= 0) continue;
                    string k = line.Substring(0, i).Trim();
                    string v = line.Substring(i + 1).Trim();
                    switch (k)
                    {
                        case "hideIcons": s.HideIcons = (v == "1"); break;
                        case "autoStart": s.AutoStart = (v == "1"); break;
            case "shelf": s.ShelfPath = v; break;
            case "movedShelf": s.MovedShelf = (v == "1"); break;
            case "shelfOfferFor": s.ShelfOfferFor = v; break;
                        case "pinOpen": s.PinOpen = (v == "1"); break;
                        case "taskbarTint": s.TaskbarTint = v; break;
                        case "fullscreenExempt": s.FullscreenExempt = v; break;
                        case "sort0": s.Sort0 = SortCodec.Normalize(v); break;
                        case "sort1": s.Sort1 = SortCodec.Normalize(v); break;
                        case "sort2": s.Sort2 = SortCodec.Normalize(v); break;
                        case "thumbnails": s.Thumbnails = (v == "1" || v.ToLowerInvariant() == "true"); break;
                        case "autoCollapse": s.AutoCollapse = (v == "1" || v.ToLowerInvariant() == "true"); break;
                        case "reduceMotion": s.ReduceMotion = (v == "1" || v.ToLowerInvariant() == "true"); break;
                        case "themeFx": { int tfx; if (int.TryParse(v, out tfx)) s.ThemeFx = tfx == 0 ? 0 : 1; break; }
            case "hoverScale":
            {
                int hs;
                if (int.TryParse(v, out hs)) s.HoverScale = NormalizeHoverScale(hs <= 1 ? 1 : hs);
                break;
            }
                        case "autoPlanPrompt": s.AutoPlanPrompt = (v == "1" || v.ToLowerInvariant() == "true"); break;
                        case "onboardingDone": s.OnboardingDone = (v == "1" || v.ToLowerInvariant() == "true"); break;
                        case "autoOpenNewFile": s.AutoOpenNewFile = (v == "1" || v.ToLowerInvariant() == "true"); break;
                        case "updateAutoCheck": s.UpdateAutoCheck = (v == "1" || v.ToLowerInvariant() == "true"); break;
                        case "glass":
                            {
                                if (materialSeen) break;
                                string gv = v.ToLowerInvariant();
                                s.Glass = (gv == "2" || gv == "trueglass") ? 2 : ((gv == "1" || gv == "true") ? 1 : 0);
                                break;
                            }
                        case "material":
                            s.Material = NormalizeMaterial(v);
                            materialSeen = true;
                            break;
                        case "pointerFx":
                            {
                                int pf;
                                if (int.TryParse(v, out pf)) s.PointerFx = Math.Max(0, Math.Min(2, pf));
                                break;
                            }
                        case "hideInCapture":
                            s.HideInCapture = (v == "1" || v.ToLowerInvariant() == "true");
                            break;
                        case "drawerWidth": { int dwv; if (int.TryParse(v, out dwv)) s.DrawerWidth = NormalizeDrawerWidth(dwv); break; }
                        case "leaveEdgeMs": int.TryParse(v, out s.LeaveEdgeMs); break;
                        case "leaveMidMs": int.TryParse(v, out s.LeaveMidMs); break;
                        case "leaveFarMs": int.TryParse(v, out s.LeaveFarMs); break;
                        case "leaveEdgePx": int.TryParse(v, out s.LeaveEdgePx); break;
                        case "leaveFarPx": int.TryParse(v, out s.LeaveFarPx); break;
                        case "viewMode": legacyView = true; int.TryParse(v, out s.ViewMode); if (s.ViewMode < 0 || s.ViewMode > 3) s.ViewMode = 0; break;
                        case "viewMode0": tabView = true; int.TryParse(v, out s.ViewMode0); break;
                        case "viewMode1": tabView = true; int.TryParse(v, out s.ViewMode1); break;
                        case "viewMode2": tabView = true; int.TryParse(v, out s.ViewMode2); break;
                        case "shelfView":
                            foreach (string seg in v.Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                            {
                                int eq = seg.LastIndexOf('=');
                                if (eq <= 0) continue;
                                string kk = UnB64(seg.Substring(0, eq));
                                int mm;
                                if (kk.Length > 0 && int.TryParse(seg.Substring(eq + 1), out mm) && mm >= 0 && mm <= 3) s.ShelfView[kk] = mm;
                            }
                            break;
                        case "shelfScroll":
                            foreach (string seg in v.Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                            {
                                int eq = seg.LastIndexOf('=');
                                if (eq <= 0) continue;
                                string kk = UnB64(seg.Substring(0, eq));
                                double dd;
                                if (kk.Length > 0 && double.TryParse(seg.Substring(eq + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out dd) && dd > 0) s.ShelfScroll[kk] = dd;
                            }
                            break;
                        case "shelfOrder": s.ShelfOrder = v; break;
                        case "movePins":
                            foreach (string seg in v.Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                            {
                                string pp = UnB64(seg);
                                if (pp.Length > 0 && !s.MovePins.Contains(pp)) s.MovePins.Add(pp);
                            }
                            break;
                        case "moveLastDir": s.MoveLastDir = UnB64(v); break;
                case "moveRecent":
                            foreach (string seg in v.Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                            {
                                string rp = UnB64(seg);
                                if (rp.Length > 0 && !s.MoveRecent.Contains(rp)) s.MoveRecent.Add(rp);
                            }
                            break;
                        case "moveLast":
                            foreach (string seg in v.Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                            {
                                int me = seg.IndexOf('=');
                                if (me <= 0) continue;
                                string ext = UnB64(seg.Substring(0, me));
                                string mp = UnB64(seg.Substring(me + 1));
                                if (ext.Length > 0 && mp.Length > 0) s.MoveLast[ext] = mp;
                            }
                            break;

                        case "shelfPins": s.ShelfPins = v; break;
                        case "ov":
                            {
                                int bar = v.IndexOf('|');
                                if (bar > 0)
                                {
                                    string mode = v.Substring(0, bar);
                                    string path = v.Substring(bar + 1);
                                    if ((mode == "app" || mode == "file") && path.Length > 0) s.Overrides[path] = mode;
                                }
                                break;
                            }
                        case "classov":
                            {
                                int bar = v.IndexOf('|');
                                if (bar > 0)
                                {
                                    string cls = v.Substring(0, bar);
                                    string path = v.Substring(bar + 1);
                                    if (ClassModel.IsMenuClass(cls) && path.Length > 0) s.ClassOv[path] = cls;
                                }
                                break;
                            }
                        case "theme":
                            // v105 batch 3: keep the raw id here. Installed theme packs are scanned
                            // later (ThemeManager.Init) - normalizing before that would drop packs to graphite.
                            s.ThemeId = (v ?? "").Trim().ToLowerInvariant();
                            break;
                        case "boxmap":
                            {
                                int bbar = v.IndexOf('|');
                                if (bbar > 0)
                                {
                                    string bcls = v.Substring(0, bbar);
                                    string bbox = UnB64(v.Substring(bbar + 1));
                                    if (ClassModel.IsMenuClass(bcls) && bbox.Length <= 40) s.BoxMap[bcls] = bbox;
                                }
                                break;
                            }
                        case "readDocContent":
                            s.ReadDocContent = v != "0";
                            break;
                        case "rulekw":
                            {
                                int rbar = v.IndexOf('|');
                                if (rbar > 0)
                                {
                                    string rcls = v.Substring(0, rbar);
                                    string rkw = ClassModel.NormalizeKw(UnB64(v.Substring(rbar + 1)));
                                    if (ClassModel.IsEditableClass(rcls) && rkw.Length > 0) s.RuleKw[rcls] = rkw;
                                }
                                break;
                            }
                        case "smartSets":
                            s.SmartSets = v ?? "";
                            break;
                        case "wbCollapsed":
                            s.WbCollapsed = v ?? "";
                            break;
                        case "keyToggleDrawer": s.KeyToggleDrawer = KeyMap.NormalizeFor(KeyMap.ToggleDrawer, v); break;
                        case "keySearch": s.KeySearch = KeyMap.NormalizeFor(KeyMap.Search, v); break;
                        case "keyRename": s.KeyRename = KeyMap.NormalizeFor(KeyMap.Rename, v); break;
                        case "keyDelete": s.KeyDelete = KeyMap.NormalizeFor(KeyMap.Delete, v); break;
                        case "keySelectAll": s.KeySelectAll = KeyMap.NormalizeFor(KeyMap.SelectAll, v); break;
                        case "keyCopy": s.KeyCopy = KeyMap.NormalizeFor(KeyMap.Copy, v); break;
                        case "keyCut": s.KeyCut = KeyMap.NormalizeFor(KeyMap.Cut, v); break;
                        case "keyPaste": s.KeyPaste = KeyMap.NormalizeFor(KeyMap.Paste, v); break;
                        case "keyUndo": s.KeyUndo = KeyMap.NormalizeFor(KeyMap.Undo, v); break;
                    }
                }
                if (legacyView && !tabView)
                {
                    s.ViewMode0 = s.ViewMode1 = s.ViewMode2 = s.ViewMode;
                }
            }
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        if (string.IsNullOrEmpty(s.ShelfPath))
        {
            string dd = Environment.GetEnvironmentVariable("DESKDRAWER_DATA_DIR");
            s.ShelfPath = !string.IsNullOrEmpty(dd)
                ? ShelfNaming.Combine(dd)
                : ShelfNaming.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        }
        return s;
    }

    public void Save()
    {
        lock (FilePath)
        {
            SaveCore();
        }
    }

    void SaveCore()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            List<string> lines = new List<string>();
            lines.Add("hideIcons=" + (HideIcons ? "1" : "0"));
            lines.Add("autoStart=" + (AutoStart ? "1" : "0"));
        lines.Add("shelf=" + ShelfPath);
        lines.Add("movedShelf=" + (MovedShelf ? "1" : "0"));
        lines.Add("shelfOfferFor=" + ShelfOfferFor);
            lines.Add("pinOpen=" + (PinOpen ? "1" : "0"));
            lines.Add("taskbarTint=" + TaskbarTint);
            lines.Add("fullscreenExempt=" + FullscreenExempt);
            lines.Add("sort0=" + Sort0);
            lines.Add("sort1=" + Sort1);
            lines.Add("sort2=" + Sort2);
            lines.Add("thumbnails=" + (Thumbnails ? "1" : "0"));
            lines.Add("autoCollapse=" + (AutoCollapse ? "1" : "0"));
            lines.Add("autoPlanPrompt=" + (AutoPlanPrompt ? "1" : "0"));
            lines.Add("onboardingDone=" + (OnboardingDone ? "1" : "0"));
            lines.Add("autoOpenNewFile=" + (AutoOpenNewFile ? "1" : "0"));
            lines.Add("updateAutoCheck=" + (UpdateAutoCheck ? "1" : "0"));
            lines.Add("material=" + Material);
            lines.Add("pointerFx=" + PointerFx);
            lines.Add("hideInCapture=" + (HideInCapture ? "1" : "0"));
            lines.Add("reduceMotion=" + (ReduceMotion ? "1" : "0"));
            lines.Add("themeFx=" + (ThemeFx == 0 ? "0" : "1"));
            lines.Add("hoverScale=" + NormalizeHoverScale(HoverScale));
            lines.Add("drawerWidth=" + NormalizeDrawerWidth(DrawerWidth));
            lines.Add("glass=" + Glass);
            lines.Add("leaveEdgeMs=" + LeaveEdgeMs);
            lines.Add("leaveMidMs=" + LeaveMidMs);
            lines.Add("leaveFarMs=" + LeaveFarMs);
            lines.Add("leaveEdgePx=" + LeaveEdgePx);
            lines.Add("leaveFarPx=" + LeaveFarPx);
            lines.Add("viewMode=" + ViewMode);
            lines.Add("viewMode0=" + ViewMode0);
            lines.Add("viewMode1=" + ViewMode1);
            lines.Add("viewMode2=" + ViewMode2);
            {
                StringBuilder sview = new StringBuilder();
                foreach (KeyValuePair<string, int> kv in ShelfView)
                {
                    if (sview.Length > 0) sview.Append(';');
                    sview.Append(B64(kv.Key)).Append('=').Append(kv.Value);
                }
                lines.Add("shelfView=" + sview);
                StringBuilder sscr = new StringBuilder();
                foreach (KeyValuePair<string, double> kv in ShelfScroll)
                {
                    if (sscr.Length > 0) sscr.Append(';');
                    sscr.Append(B64(kv.Key)).Append('=').Append(kv.Value.ToString(CultureInfo.InvariantCulture));
                }
                lines.Add("shelfScroll=" + sscr);
            }
            lines.Add("shelfOrder=" + ShelfOrder);
            {
                StringBuilder pin = new StringBuilder();
                foreach (string pp in MovePins)
                {
                    if (pp.Length == 0) continue;
                    if (pin.Length > 0) pin.Append(';');
                    pin.Append(B64(pp));
                }
                lines.Add("movePins=" + pin);
                StringBuilder rec = new StringBuilder();
                foreach (string rp in MoveRecent)
                {
                    if (rp.Length == 0) continue;
                    if (rec.Length > 0) rec.Append(';');
                    rec.Append(B64(rp));
                }
                lines.Add("moveRecent=" + rec);
                StringBuilder last = new StringBuilder();
                lines.Add("moveLastDir=" + B64(MoveLastDir ?? ""));
        foreach (KeyValuePair<string, string> kv in MoveLast)
                {
                    if (last.Length > 0) last.Append(';');
                    last.Append(B64(kv.Key)).Append('=').Append(B64(kv.Value));
                }
                lines.Add("moveLast=" + last);
            }
            lines.Add("smartSets=" + (SmartSets ?? ""));
            lines.Add("wbCollapsed=" + (WbCollapsed ?? ""));
            lines.Add("keyToggleDrawer=" + GetShortcut(KeyMap.ToggleDrawer));
            lines.Add("keySearch=" + GetShortcut(KeyMap.Search));
            lines.Add("keyRename=" + GetShortcut(KeyMap.Rename));
            lines.Add("keyDelete=" + GetShortcut(KeyMap.Delete));
            lines.Add("keySelectAll=" + GetShortcut(KeyMap.SelectAll));
            lines.Add("keyCopy=" + GetShortcut(KeyMap.Copy));
            lines.Add("keyCut=" + GetShortcut(KeyMap.Cut));
            lines.Add("keyPaste=" + GetShortcut(KeyMap.Paste));
            lines.Add("keyUndo=" + GetShortcut(KeyMap.Undo));

            lines.Add("shelfPins=" + ShelfPins);
            lines.Add("theme=" + (string.IsNullOrEmpty(ThemeId) ? "graphite" : ThemeId));
                foreach (KeyValuePair<string, string> kv in ClassOv)
            {
                lines.Add("classov=" + kv.Value + "|" + kv.Key);
            }
                foreach (KeyValuePair<string, string> kv in Overrides)
            {
                lines.Add("ov=" + kv.Value + "|" + kv.Key);
            }
            lines.Add("readDocContent=" + (ReadDocContent ? "1" : "0"));
            foreach (KeyValuePair<string, string> kv in BoxMap)
            {
                lines.Add("boxmap=" + kv.Key + "|" + B64(kv.Value ?? ""));
            }
            foreach (KeyValuePair<string, string> kv in RuleKw)
            {
                if (ClassModel.IsEditableClass(kv.Key) && !string.IsNullOrEmpty(kv.Value))
                    lines.Add("rulekw=" + kv.Key + "|" + B64(kv.Value));
            }
            File.WriteAllLines(FilePath, lines.ToArray());
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }
}
