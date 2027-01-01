using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

/// <summary>
/// v76 质量工程：与 UI 无关的纯逻辑内核。
/// 规则：这里的每个函数都必须被 SelfTest 断言覆盖；改行为先改测试。
/// </summary>
static class Core
{
    // v248: 质量基座（属性测试内核 PropTest/Invariants、bench suite、质量门禁）
    public const string BuildTag = "v1.1.11"; // v282-handleplus: right-edge handle bigger/faster (5x64 -> 12x128 DIP, expand 120ms) + extreme screen right edge magnet hit/click zone // v281-shelfmigrate // v280-glassreveal: reveal mask+sheen then first-frame glass/content fade for material=glass open/morph; v279-launchfx: launch feedback + auto-open new desktop file; v278-renametime: 慢双击改名加时间窗（同一项两次单击间隔 ≤ clamp(2×系统双击时间,800,1600ms)，选中很久后单击不再改名；标准抽屉+工作台） // v277e: overlay scroll adorner hides when its ScrollViewer (or ancestor) becomes invisible, killing ghost/misplaced bars (e.g. hidden standard drawer bar shot into workbench) // v277d: debug // v277c-rubber: box rubber band uses theme Accent 0x26 alpha instead of legacy hex remapped to opaque SelectedBg // v277b: header enabled-feature count is a quiet inline caption "已启 N 项" (no capsule, no green dot, no border), tooltip unchanged // v277-wbvisual: workbench visual redesign to standard drawer language (live glass root, standard chrome hidden while workbench open; lighter canvas sections with hairline; larger tile typography/labels via CardLabel; single-line workbench search with placeholder; sidebar/heading consistency; exit/reset restores standard chrome) // v276-wbrenameclick // v247d: 紧凑标签不设 ToolTip（悬停原位展开直接显示全名，回全称后还原调用方原 ToolTip，消除“中间隆起”气泡） // v247c: 标准抽屉 OLE 拖动虚影动态取 GhostWindow 跟手（CardTailController GiveFeedback + DragController DragWatchTick 兜底）；紧凑胶囊恢复悬停原位展开（画布条/收纳条共用 RespChip，150ms 展开 + 90ms 延迟收起 + 邻项平滑让位） // v247b: 收纳条三列统一顶对齐（横向滚动条出现时固定「全部收纳/桌面」不再比滚动区胶囊低一截）；v247-tabspring: 顶部页签弹性下划线（弹簧跟随+轻微拉伸）+ 仅非当前页签 hover 放大 1.05 + 移除 hover/选中灰底 // v246b-overlay-dock: 动作条与拖入提示改由底栏固定区替换页脚，紧凑标签取消悬停展开 // v238-neutral-handle: right-edge handle redesigned as neutral glass slim bar (4x56 -> 10x104, no accent / no decorative gradient / no colored glow, neutral rim + soft black shadow + press dim) // v235: 列表行悬停改平滑布局动画（150ms 缓出连续过渡行宽/行高/图标/字号/列宽），所有列表行统一 44→46→48 图标中心栏，悬停时淡出指针光晕（GlassLive/WPF）// v234: 单行/双行悬停改为布局级真排版放大（字号/图标/行高/列宽，固定左列，无 RenderTransform/Effect）// v233: 单行/双行列表行悬停改为整行一起放大（图标+文字+第二行，1.06×/轻微1.04×，不挤邻行，带轻微投影）；网格/紧凑/工作台仍只放大图标 // v232: 文件页删除旧自动归类分组，统一画布分组；画布 chip 支持拖卡片归类；组头去掉悬停灰底/手型；新建画布仅工作台；v231: 标准抽屉画布 chips 改为全部视图内定位锚点（平滑滚到分组 + 短暂点亮组头，不再筛选）；v230: 真玻璃抓屏 BitBlt 去掉 CAPTUREBLT（修鼠标悬停/移动时闪烁）；v228: 滚动容器去掉系统虚线焦点框；v138c: 抽屉离开自动收起不再被「焦点在窗内」卡住（只认 _kbActivity）// v138-island: 拉手灵动岛胶囊/卡片堆 + 贴右缘置物架面板 // v120-p0b2: P0-B2 视觉清理第一批 // v119-iconpreview: 图标缓存线程安全 + 修复旧版 .doc 图标 // v116-hover-clean: 网格/紧凑悬停去整卡底色 + 悬停放大/挤压邻项进设置 + 撤掉快速面板入口 // v115-p0a-motion: 动效 token 对齐 + reduced-motion 真开关 // v114-hover-dock: 悬停图标放大 + 同行挤压（RenderTransform）+ 工作台右缘贴齐工作区右边界 // v113-perf: 工作台退出释放可视树/位图 + 后台 GC/裁剪工作集（不改 UI/交互/视觉）// v112-hover: 悬停图标预览 // v111-hotfix2: 工作台随工作区放大 + 离开工作台自动回拉手 // v111-hotfix: 固定不再占用工作区 / 截图可见开关（默认可见）/ 工作台尺寸修复 // v107f: Word->PDF hidden (WordConversionEnabled=false), image convert kept; Help mask click-outside; MovePicker deactivate auto-close

    // ---------------- 大小文案 ----------------

    /// <summary>字节数 → 人看的大小（与旧 FmtBytes 行为一致：&lt;1024 用 B，&lt;10 保留一位小数）。</summary>
    public static string FormatSize(long n)
    {
        if (n < 1024) return n.ToString(CultureInfo.InvariantCulture) + " B";
        double k = n / 1024.0;
        if (k < 1024) return k.ToString(k < 10 ? "0.0" : "0", CultureInfo.InvariantCulture) + " KB";
        double m = k / 1024.0;
        if (m < 1024) return m.ToString(m < 10 ? "0.0" : "0", CultureInfo.InvariantCulture) + " MB";
        return (m / 1024.0).ToString("0.0", CultureInfo.InvariantCulture) + " GB";
    }

    // ---------------- 自然排序 ----------------

    /// <summary>资源管理器式自然排序：2 &lt; 10、file9 &lt; file10，大小写不敏感。</summary>
    public static int NaturalCompare(string a, string b)
    {
        if (a == null) a = "";
        if (b == null) b = "";
        int i = 0, j = 0;
        while (i < a.Length && j < b.Length)
        {
            char ca = a[i], cb = b[j];
            if (char.IsDigit(ca) && char.IsDigit(cb))
            {
                int si = i, sj = j;
                while (i < a.Length && char.IsDigit(a[i])) i++;
                while (j < b.Length && char.IsDigit(b[j])) j++;
                string na = a.Substring(si, i - si).TrimStart('0');
                string nb = b.Substring(sj, j - sj).TrimStart('0');
                if (na.Length != nb.Length) return na.Length < nb.Length ? -1 : 1;
                int c = string.CompareOrdinal(na, nb);
                if (c != 0) return c < 0 ? -1 : 1;
                continue;
            }
            if (ca != cb)
            {
                char ua = char.ToUpperInvariant(ca), ub = char.ToUpperInvariant(cb);
                if (ua != ub) return ua < ub ? -1 : 1;
            }
            i++;
            j++;
        }
        if (i < a.Length) return 1;
        if (j < b.Length) return -1;
        return string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
    }

    // ---------------- 路径 ----------------

    public static string NormPath(string p)
    {
        if (string.IsNullOrEmpty(p)) return "";
        return p.Trim().TrimEnd('\\', '/');
    }

    public static bool SamePath(string a, string b)
    {
        return string.Equals(NormPath(a), NormPath(b), StringComparison.OrdinalIgnoreCase);
    }

    public static bool Exists(string p)
    {
        if (string.IsNullOrEmpty(p)) return false;
        try { return File.Exists(p) || Directory.Exists(p); }
        catch { return false; }
    }

    /// <summary>重名自动加「 (2)」「 (3)」…（与旧 UniquePath 行为一致；目录名里的点也会被当成扩展名，保持现状）。</summary>
    public static string UniquePath(string dir, string name)
    {
        string p = Path.Combine(dir, name);
        if (!Exists(p)) return p;
        string baseName = Path.GetFileNameWithoutExtension(name);
        string ext = Path.GetExtension(name);
        for (int i = 2; i < 1000; i++)
        {
            p = Path.Combine(dir, baseName + " (" + i + ")" + ext);
            if (!Exists(p)) return p;
        }
        return Path.Combine(dir, Guid.NewGuid().ToString("N") + ext);
    }

    // ---------------- 搜索 ----------------

    /// <summary>名字包含，或拼音首字母包含（xhht -> 小红书后台）。initials 由调用方传 PyInitials(name)。</summary>
    public static bool MatchQuery(string name, string initials, string q)
    {
        if (q == null || q.Length == 0) return true;
        if (string.IsNullOrEmpty(name)) return false;
        if (name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        if (string.IsNullOrEmpty(initials)) return false;
        return initials.IndexOf(q.ToUpperInvariant(), StringComparison.Ordinal) >= 0;
    }

    // ---------------- 回收站 $I 元数据 ----------------

    /// <summary>解析 $I 文件里的原始路径：版本 8B + 大小 8B + 删除时间 8B + 字符数 4B，路径 UTF-16 自偏移 28。</summary>
    public static string ParseRecycleInfo(byte[] b)
    {
        if (b == null || b.Length < 28) return null;
        try
        {
            int chars = BitConverter.ToInt32(b, 24);
            int max = (b.Length - 28) / 2;
            if (chars <= 0 || chars > max) chars = max;
            if (chars <= 1) return null;
            string s = Encoding.Unicode.GetString(b, 28, chars * 2);
            int z = s.IndexOf('\0');
            if (z >= 0) s = s.Substring(0, z);
            return s.Length > 0 ? s : null;
        }
        catch { return null; }
    }

    // ---------------- 撤销记录编解码 ----------------

    static string B64(string s)
    {
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(s == null ? "" : s)).TrimEnd('=');
    }

    static string UnB64(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        string t = s.Replace('-', '+').Replace('_', '/');
        switch (t.Length % 4)
        {
            case 2: t += "=="; break;
            case 3: t += "="; break;
        }
        try { return Encoding.UTF8.GetString(Convert.FromBase64String(t)); }
        catch { return ""; }
    }

    static string JoinPaths(IList<string> list)
    {
        if (list == null || list.Count == 0) return "";
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < list.Count; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append(B64(list[i]));
        }
        return sb.ToString();
    }

    static List<string> SplitPaths(string s)
    {
        List<string> r = new List<string>();
        if (string.IsNullOrEmpty(s)) return r;
        string[] parts = s.Split(',');
        for (int i = 0; i < parts.Length; i++)
        {
            string v = UnB64(parts[i]);
            if (v.Length > 0) r.Add(v);
        }
        return r;
    }

    /// <summary>一条撤销记录 → 单行文本（tab 分隔，字段 base64url，路径列表逗号分隔）。</summary>
    public static string UndoToLine(string kind, string label, IList<string> from, IList<string> to)
    {
        return B64(kind) + "\t" + B64(label) + "\t" + JoinPaths(from) + "\t" + JoinPaths(to);
    }

    public static bool UndoFromLine(string line, out string kind, out string label, out List<string> from, out List<string> to)
    {
        kind = null; label = null;
        from = new List<string>(); to = new List<string>();
        if (string.IsNullOrEmpty(line)) return false;
        string[] f = line.Split('\t');
        if (f.Length < 4) return false;
        kind = UnB64(f[0]);
        label = UnB64(f[1]);
        from = SplitPaths(f[2]);
        to = SplitPaths(f[3]);
        return kind.Length > 0;
    }

    // ---------------- 自检报告路径 ----------------

    public static string AppDataDir()
    {
        string dir = Environment.GetEnvironmentVariable("DESKDRAWER_DATA_DIR");
        if (string.IsNullOrEmpty(dir)) dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DeskDrawer");
        try { if (!Directory.Exists(dir)) Directory.CreateDirectory(dir); }
        catch (Exception __ex) { Log.Swallow(__ex); }
        return dir;
    }

    public static string AppLocalDir()
    {
        string dir = Environment.GetEnvironmentVariable("DESKDRAWER_DATA_DIR");
        if (string.IsNullOrEmpty(dir)) dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DeskDrawer");
        try { if (!Directory.Exists(dir)) Directory.CreateDirectory(dir); }
        catch (Exception __ex) { Log.Swallow(__ex); }
        return dir;
    }
}

/// <summary>撤销栈落盘：%APPDATA%\DeskDrawer\undo.json，一行一条，最多 100 条，重启后仍可撤销。</summary>
static class UndoStore
{
    const int MaxLines = 100;

    public static string FilePath()
    {
        string over = Environment.GetEnvironmentVariable("DD_UNDO_FILE");
        if (!string.IsNullOrEmpty(over)) return over;
        return Path.Combine(Core.AppDataDir(), "undo.json");
    }

    public static List<string> Lines()
    {
        List<string> r = new List<string>();
        try
        {
            if (!File.Exists(FilePath())) return r;
            string[] ls = File.ReadAllLines(FilePath(), Encoding.UTF8);
            for (int i = 0; i < ls.Length; i++)
                if (!string.IsNullOrEmpty(ls[i])) r.Add(ls[i]);
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        return r;
    }

    static void Write(List<string> lines)
    {
        try
        {
            string p = FilePath();
            string dir = Path.GetDirectoryName(p);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < lines.Count; i++) sb.Append(lines[i]).Append('\n');
            File.WriteAllText(p, sb.ToString(), new UTF8Encoding(false));
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

    public static void Reset() { Write(new List<string>()); }

    public static int Count() { return Lines().Count; }

    public static void Push(string kind, string label, IList<string> from, IList<string> to)
    {
        List<string> lines = Lines();
        lines.Add(Core.UndoToLine(kind, label, from, to));
        while (lines.Count > MaxLines) lines.RemoveAt(0);
        Write(lines);
    }

    public static bool Pop(out string kind, out string label, out List<string> from, out List<string> to)
    {
        kind = null; label = null; from = new List<string>(); to = new List<string>();
        List<string> lines = Lines();
        if (lines.Count == 0) return false;
        string last = lines[lines.Count - 1];
        lines.RemoveAt(lines.Count - 1);
        Write(lines);
        return Core.UndoFromLine(last, out kind, out label, out from, out to);
    }
}
