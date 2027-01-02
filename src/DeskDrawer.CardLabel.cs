using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Media;

// v130 hotfix A #1: 网格/紧凑卡片名称的确定性排版（纯逻辑，可 selftest；不依赖窗口/UI 启动）
// 根因：token v2 后网格标签从 10.5 升到 FsLabel(12)，而卡片宽度仍为 84、标签左右各 2 DIP 内边距，
// 实际文字可用宽度只有 77 DIP；WPF TextWrapping.Wrap 只会在「单词内字符」间硬折行，
// 于是 Phasmophobia → Phasmophob / ia、edclub 打字练习 → edclub 打字练 / 习（孤字）。
// 修法：网格卡片 84→90、左右边距 6→4（槽位 96→98，460 仍 4 列、520 仍 4 列、600 仍 5 列），
// 标签字号统一 FsCaption(11)、左右 0 内边距（文字宽 87 DIP）；名称先经 CardLabel.Layout 按
// 「英文词 / 空格 / 中文逐字 / 中文+紧跟的后缀(.url)」切分再贪心排两行，第二行不留孤字，
// 放不下则单行省略号截断（完整名称仍在卡片 ToolTip / 悬停预览里）。
static class CardLabel
{
    // —— 网格（4 列大图标，v131 Shell v2：卡片 108×116、列距 16、行距 10、舞台 52、图标 40、标签 12/16 两行 32） ——
    public const double GridCardWidth = 108;
    public const double GridCardHeight = 116;
    public const double GridColGap = 16;
    public const double GridRowGap = 10;
    public const double GridCardMarginH = GridColGap / 2;      // 8（槽宽 124 = 108 + 16）
    public const double GridCardMarginV = GridRowGap / 2;      // 5（行高 126 = 116 + 10）
    public const double GridItemWidth = GridCardWidth + GridColGap;            // 124（CardPanel 槽宽必须一致）
    public const double GridRowHeight = GridCardHeight + GridRowGap;           // 126
    public const double GridCardBorder = 1.5;                                  // MakeCard BorderThickness 恒 1.5
    public const double GridLabelMarginH = 0;
    public const double GridLabelPad = 8;                                      // 108 卡片 → 100 文字宽（460 卡片 96 → 88）
    public const double GridLabelWidth = 100;                                  // 520 档默认标签宽（CardLabel.GridLabelWidthFor 按卡片宽算）
    public const double GridLabelSize = Ui.FsLabel;                            // 12
    public const double GridLabelMidSize = 11.5;
    public const double GridLabelMinSize = Ui.FsCaption;                       // 11
    public const double GridLabelMaxHeight = 32;                               // 两行（行高 16）
    public const double GridLabelTop = 8;                                      // 舞台与标签间距
    public const double GridStageSize = 52;
    public const double GridStageRadius = 14;
    public const double GridIconSize = 40;

    // —— 紧凑（一行 5 个） ——
    public const double CompactCardWidth = 62;
    public const double CompactCardHeight = 82;
    public const double CompactCardMarginH = 8;
    public const double CompactCardMarginV = 5;
    public const double CompactItemWidth = 76;
    public const double CompactCardBorder = 1.5;
    public const double CompactLabelMarginH = 1;
    public const double CompactLabelWidth = CompactCardWidth - CompactCardBorder * 2 - CompactLabelMarginH * 2;   // 57
    public const double CompactLabelSize = Ui.FsCaption;                       // 11
    public const double CompactLabelMaxHeight = 18;

    // v312: 卡片内原地改名框的宽度估算（只用于编辑框，不参与常驻排版；保证常见文件名/文件夹名完整可见）
    public static double EditWidth(string name, double fontSize, double minWidth, double maxWidth)
    {
        if (string.IsNullOrEmpty(name)) return minWidth;
        double w = 16;
        for (int i = 0; i < name.Length; i++)
        {
            char c = name[i];
            w += c >= 0x2E80 ? fontSize * 1.02 : fontSize * 0.58;
        }
        if (w < minWidth) w = minWidth;
        if (w > maxWidth) w = maxWidth;
        return w;
    }

    public const int MaxLines = 2;
    public const string Ellipsis = "\u2026";

    // 量宽用的 pixelsPerDip：取 125%–150% 区间的较宽值（Display 模式在 1.5 处最宽，比 100%/175%/200% 都保守），
    // 这样不同 Windows 缩放下量宽都不会低估，避免 WPF 二次裁剪。
    public const double MeasurePixelsPerDip = 1.5;

    public const string MeasureFontFamily = "Microsoft YaHei UI, Segoe UI";

    public struct LabelLayout
    {
        public string Line1;
        public string Line2;
        public bool Truncated;
        public bool SingleLine { get { return string.IsNullOrEmpty(Line2); } }
        public string DisplayText
        {
            get { return string.IsNullOrEmpty(Line2) ? (Line1 ?? "") : ((Line1 ?? "") + "\n" + Line2); }
        }
    }

    // v131 Shell v2：网格卡片几何（纯函数，selftest 直接断言）
    public struct GridMetrics
    {
        public double CardWidth;
        public double Gap;
        public int Columns;
        public double ContentWidth;
    }

    // 520 → 108/16（4×108+3×16=480）；460 → 96/12（4×96+3×12=420）；600 → 108/16 居中（480）
    public static GridMetrics Metrics(double availableWidth)
    {
        GridMetrics m = new GridMetrics();
        double w = availableWidth > 0 ? availableWidth : (GridCardWidth * 4 + GridColGap * 3);
        double gap = w >= 480 ? GridColGap : 12;
        double card = w >= 480 ? GridCardWidth : Math.Max(80, Math.Floor((w - 3 * gap) / 4));
        int cols = Math.Max(1, Math.Min(4, (int)Math.Floor((w + gap + 0.001) / (card + gap))));
        m.Gap = gap;
        m.CardWidth = card;
        m.Columns = cols;
        m.ContentWidth = cols * card + (cols - 1) * gap;
        return m;
    }

    public static double GridLabelWidthFor(double cardWidth)
    {
        return Math.Max(40, cardWidth - GridLabelPad);
    }

    // v131：快捷方式（.url/.lnk）显示名不显扩展名；普通文件保留扩展名（完整名在 ToolTip / 预览里）
    public static string ShortcutDisplayName(string name)
    {
        if (string.IsNullOrEmpty(name)) return "";
        if (name.Length > 4 && name.EndsWith(".url", StringComparison.OrdinalIgnoreCase)) return name.Substring(0, name.Length - 4);
        if (name.Length > 4 && name.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return name.Substring(0, name.Length - 4);
        return name;
    }

    struct Unit
    {
        public string Text;
        public bool SpaceBefore;
    }

    public static LabelLayout Layout(string text, double maxWidth, double fontSize, Func<string, double> measure)
    {
        LabelLayout res = new LabelLayout();
        res.Line1 = "";
        res.Line2 = "";
        if (text == null) return res;
        string src = Normalize(text);
        if (src.Length == 0) return res;
        if (maxWidth < 8) maxWidth = 8;
        if (measure == null) measure = delegate(string s) { return Measure(s, fontSize); };
        List<Unit> units = Tokenize(src);
        if (units.Count == 0) return res;
        string whole = JoinUnits(units, 0, units.Count);
        if (measure(whole) <= maxWidth)
        {
            // v131：中英混排整行放得下但几乎占满整行时，优先沿「拉丁词 ↔ 汉字」边界分成均衡两行
            if (TryMixedBoundarySplit(units, maxWidth, measure, ref res)) return res;
            res.Line1 = whole;
            return res;
        }

        // 第一行：贪心放 token；绝不从 token 中间断开
        List<Unit> line1 = new List<Unit>();
        int i = 0;
        while (i < units.Count)
        {
            if (line1.Count == 0)
            {
                if (measure(units[i].Text) <= maxWidth) { line1.Add(units[i]); i++; continue; }
                // 单个 token 比整行还宽：只能截断为一行
                res.Line1 = Ellipsize(whole, maxWidth, measure);
                res.Truncated = true;
                return res;
            }
            List<Unit> cand = new List<Unit>(line1);
            cand.Add(units[i]);
            if (measure(JoinUnits(cand, 0, cand.Count)) <= maxWidth) { line1.Add(units[i]); i++; continue; }
            break;
        }
        if (i >= units.Count)
        {
            res.Line1 = JoinUnits(line1, 0, line1.Count);
            return res;
        }

        // 第二行：贪心放 token；放不下的余量以省略号收尾（单行/双行截断都带完整 ToolTip）
        List<Unit> line2 = new List<Unit>();
        bool truncated = false;
        while (i < units.Count)
        {
            if (line2.Count == 0)
            {
                if (measure(units[i].Text) <= maxWidth) { line2.Add(units[i]); i++; continue; }
                truncated = true;
                break;
            }
            List<Unit> cand = new List<Unit>(line2);
            cand.Add(units[i]);
            if (measure(JoinUnits(cand, 0, cand.Count)) <= maxWidth) { line2.Add(units[i]); i++; continue; }
            truncated = true;
            break;
        }

        string s1 = JoinUnits(line1, 0, line1.Count);
        string s2;
        if (truncated)
        {
            // 第二行还能放下省略号就保留整词，否则从行尾丢词直到省略号能放下（尽量不硬切英文单词）
            string base2 = JoinUnits(line2, 0, line2.Count);
            s2 = WithEllipsis(line2, maxWidth, measure);
            if (s2.Length == 0) s2 = Ellipsize(base2.Length > 0 ? base2 : whole, maxWidth, measure);
        }
        else
        {
            s2 = JoinUnits(line2, 0, line2.Count);
        }

        // 第二行只剩 1 个可见字符（如孤立的「习」）：先尝试把第一行最后一个 token 挪下来配平；
        // 配不平就退回单行省略号截断，绝不留孤字。
        if (!truncated && CountVisible(s2) == 1)
        {
            if (line1.Count > 1)
            {
                List<Unit> nl1 = new List<Unit>(line1);
                Unit moved = nl1[nl1.Count - 1];
                nl1.RemoveAt(nl1.Count - 1);
                List<Unit> nl2 = new List<Unit>();
                nl2.Add(moved);
                nl2.AddRange(line2);
                string cand1 = JoinUnits(nl1, 0, nl1.Count);
                string cand2 = JoinUnits(nl2, 0, nl2.Count);
                if (measure(cand1) <= maxWidth && measure(cand2) <= maxWidth)
                {
                    res.Line1 = cand1;
                    res.Line2 = cand2;
                    return res;
                }
            }
            res.Line1 = Ellipsize(whole, maxWidth, measure);
            res.Line2 = "";
            res.Truncated = true;
            return res;
        }

        res.Line1 = s1;
        res.Line2 = s2;
        res.Truncated = truncated;
        return res;
    }

    // v131：中英混排（edclub 打字练习）整行占宽 >80% 时沿中英边界断成两行，避免「英文+半行汉字」的拥挤感
    static bool TryMixedBoundarySplit(List<Unit> units, double maxWidth, Func<string, double> measure, ref LabelLayout res)
    {
        if (units == null || units.Count < 2) return false;
        string whole = JoinUnits(units, 0, units.Count);
        if (measure(whole) <= maxWidth * 0.80) return false;
        int split = -1;
        for (int k = 1; k < units.Count; k++)
        {
            if (!units[k].SpaceBefore) continue;
            char l = units[k - 1].Text.Length > 0 ? units[k - 1].Text[0] : ' ';
            char r = units[k].Text.Length > 0 ? units[k].Text[0] : ' ';
            if (IsCjk(l) != IsCjk(r)) { split = k; break; }
        }
        if (split <= 0) return false;
        string a = JoinUnits(units, 0, split);
        string b = JoinUnits(units, split, units.Count);
        if (measure(a) <= maxWidth && measure(b) <= maxWidth)
        {
            res.Line1 = a;
            res.Line2 = b;
            return true;
        }
        return false;
    }

    // v131 Shell v2：标签字号回退 12 → 11.5 → 11，仍放不下则两行末尾 …（由 Layout 负责截断）
    public static LabelLayout LayoutFit(string text, double maxWidth, out double fontSize)
    {
        fontSize = GridLabelSize;
        if (maxWidth < 8) maxWidth = 8;
        LabelLayout lay = Layout(text, maxWidth, GridLabelSize, null);
        if (!lay.Truncated) return lay;
        lay = Layout(text, maxWidth, GridLabelMidSize, null);
        if (!lay.Truncated) { fontSize = GridLabelMidSize; return lay; }
        lay = Layout(text, maxWidth, GridLabelMinSize, null);
        fontSize = GridLabelMinSize;
        return lay;
    }

    static string WithEllipsis(List<Unit> line, double maxWidth, Func<string, double> measure)
    {
        if (line == null || line.Count == 0) return "";
        string s = JoinUnits(line, 0, line.Count);
        if (measure(s + Ellipsis) <= maxWidth) return s + Ellipsis;
        List<Unit> trimmed = new List<Unit>(line);
        while (trimmed.Count > 0)
        {
            trimmed.RemoveAt(trimmed.Count - 1);
            if (trimmed.Count == 0) break;
            string t = JoinUnits(trimmed, 0, trimmed.Count);
            if (measure(t + Ellipsis) <= maxWidth) return t + Ellipsis;
        }
        return Ellipsize(s, maxWidth, measure);
    }

    static int CountVisible(string s)
    {
        if (string.IsNullOrEmpty(s)) return 0;
        int n = 0;
        for (int i = 0; i < s.Length; i++)
        {
            if (char.IsWhiteSpace(s[i])) continue;
            if (s[i] == Ellipsis[0]) continue;
            n++;
        }
        return n;
    }

    public static string Ellipsize(string text, double maxWidth, Func<string, double> measure)
    {
        if (string.IsNullOrEmpty(text)) return "";
        if (measure(text) <= maxWidth) return text;
        if (measure(Ellipsis) > maxWidth) return Ellipsis;
        int lo = 0, hi = text.Length;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            string cand = text.Substring(0, mid).TrimEnd() + Ellipsis;
            if (measure(cand) <= maxWidth) lo = mid; else hi = mid - 1;
        }
        if (lo > 0 && lo < text.Length && char.IsHighSurrogate(text[lo - 1]) && char.IsLowSurrogate(text[lo])) lo--;
        string prefix = text.Substring(0, lo).TrimEnd();
        if (prefix.Length == 0) return Ellipsis;
        return prefix + Ellipsis;
    }

    public static string Normalize(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        StringBuilder sb = new StringBuilder();
        bool sp = false;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (char.IsWhiteSpace(c) || c == '\u00A0')
            {
                if (sb.Length > 0) sp = true;
                continue;
            }
            if (sp) { sb.Append(' '); sp = false; }
            sb.Append(c);
        }
        return sb.ToString();
    }

    static bool IsCjk(char c)
    {
        return (c >= 0x4E00 && c <= 0x9FFF)        // CJK 统一表意
            || (c >= 0x3400 && c <= 0x4DBF)        // 扩展 A
            || (c >= 0xF900 && c <= 0xFAFF)        // 兼容表意
            || (c >= 0x3040 && c <= 0x30FF)        // 日文假名
            || (c >= 0xAC00 && c <= 0xD7AF);       // 韩文音节
    }

    static bool IsCjkPunct(char c)
    {
        return (c >= 0x3000 && c <= 0x303F)        // CJK 符号和标点
            || (c >= 0xFF01 && c <= 0xFF0F)        // 全角 ！＂＃…／
            || (c >= 0xFF1A && c <= 0xFF20)        // 全角 ：；＜＝＞？＠
            || (c >= 0xFF3B && c <= 0xFF40)        // 全角 ［＼］＾＿｀
            || (c >= 0xFF5B && c <= 0xFF65)        // 全角 ｛｜｝～ 等
            || c == 0x2014 || c == 0x2018 || c == 0x2019 || c == 0x201C || c == 0x201D
            || c == 0x2026 || c == 0x00B7;
    }

    // 英文 token 开头的收尾标点附着到前一个 token（"恐鬼症" + ".url" → "症.url"），避免下一行以 ".url" 开头
    static bool IsAttachLeading(char c)
    {
        return c == '.' || c == ',' || c == ')' || c == ']' || c == '}' || c == ';' || c == ':' || c == '!' || c == '?' || c == '%' || c == '\'' || c == '"';
    }

    // 把名称切成不可再分的排版 token：英文/数字按连续非空白串成词；中文每字一个 token；不能成对拆代理项
    public static List<string> DebugTokens(string text)
    {
        List<Unit> units = Tokenize(Normalize(text));
        List<string> outList = new List<string>();
        foreach (Unit u in units) outList.Add(u.Text);
        return outList;
    }

    static List<Unit> Tokenize(string text)
    {
        List<Unit> list = new List<Unit>();
        if (string.IsNullOrEmpty(text)) return list;
        int n = text.Length;
        int i = 0;
        bool pendingSpace = false;
        while (i < n)
        {
            char c = text[i];
            if (char.IsWhiteSpace(c)) { pendingSpace = true; i++; continue; }
            string tk;
            if (char.IsHighSurrogate(c) && i + 1 < n && char.IsLowSurrogate(text[i + 1]))
            {
                tk = text.Substring(i, 2);
                i += 2;
            }
            else if (IsCjk(c) || IsCjkPunct(c))
            {
                tk = c.ToString();
                i++;
            }
            else
            {
                int st = i;
                while (i < n)
                {
                    char ch = text[i];
                    if (char.IsWhiteSpace(ch)) break;
                    if (IsCjk(ch) || IsCjkPunct(ch)) break;
                    if (char.IsHighSurrogate(ch) && i + 1 < n && char.IsLowSurrogate(text[i + 1])) break;
                    i++;
                }
                tk = text.Substring(st, i - st);
                if (tk.Length == 0) { tk = c.ToString(); i++; }   // 安全兜底：绝不原地打转
            }
            bool sb = pendingSpace && list.Count > 0;
            pendingSpace = false;

            // 1) 英文 token 开头的收尾标点贴到上一个 token（只贴标点本身，余下部分仍是一个完整词）
            if (list.Count > 0 && tk.Length > 0 && IsAttachLeading(tk[0]))
            {
                // 1a) 点开头的后缀（.url/.lnk）整段贴到前一个 token，避免拆成「症.」+「url」
                if (tk.Length > 1 && tk[0] == '.' && char.IsLetterOrDigit(tk[1]))
                {
                    Unit prevSuffix = list[list.Count - 1];
                    prevSuffix.Text += tk;
                    list[list.Count - 1] = prevSuffix;
                    continue;
                }
                int cut = 0;
                while (cut < tk.Length && IsAttachLeading(tk[cut])) cut++;
                if (cut > 0)
                {
                    Unit prev = list[list.Count - 1];
                    prev.Text += tk.Substring(0, cut);
                    list[list.Count - 1] = prev;
                    tk = tk.Substring(cut);
                }
                if (tk.Length == 0) continue;
            }

            // 2) 中文标点粘到前一个 token（行首不出现「。，！）》」等）
            if (list.Count > 0 && IsCjkPunct(tk[0]))
            {
                Unit prev = list[list.Count - 1];
                prev.Text += tk;
                list[list.Count - 1] = prev;
                continue;
            }

            Unit u;
            u.Text = tk;
            u.SpaceBefore = sb;
            list.Add(u);
        }
        return list;
    }

    static string JoinUnits(List<Unit> units, int start, int end)
    {
        StringBuilder sb = new StringBuilder();
        for (int k = start; k < end && k < units.Count; k++)
        {
            if (k > start && units[k].SpaceBefore) sb.Append(' ');
            sb.Append(units[k].Text);
        }
        return sb.ToString();
    }

    static Typeface _typeface;
    static Typeface MeasureTypeface()
    {
        if (_typeface == null)
            _typeface = new Typeface(new FontFamily(MeasureFontFamily), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        return _typeface;
    }

    // 与 MakeCard 的 TextBlock 完全一致的字体栈 + Display 模式；ppd 取保守值 1.5
    public static double Measure(string text, double fontSize)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        try
        {
            FormattedText ft = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                MeasureTypeface(), fontSize, Brushes.White, null, TextFormattingMode.Display, MeasurePixelsPerDip);
            return ft.WidthIncludingTrailingWhitespace;
        }
        catch (Exception)
        {
            // 极端环境（无字体服务）退化估算，保证排版逻辑仍可跑
            double w = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (char.IsWhiteSpace(c)) w += fontSize * 0.30;
                else if (c < 128) w += fontSize * 0.56;
                else w += fontSize * 1.0;
            }
            return w;
        }
    }
}
