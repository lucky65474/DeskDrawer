using System;
using System.Windows.Input;

// v132-wb-foundation: workbench shell metrics (1365x991 reference), responsive column widths,
// tile widths, and the two guard policies (external drop + keyboard ownership). Pure logic, no UI
// dependency, so the selftest can assert it directly.
sealed class WbMetrics
{
    public double Width;
    public bool StripVisible;
    public bool TooNarrow;
    public double StripH;
    public double AppW, FileW, ShelfW;
    public double SideW, ShelfCanvasW;
    public double AppTileW, FileTileW, ShelfTileW;
    public int AppCols, FileCols, ShelfCols;
    public string Mode = "wide";
    public string Sig = "";
}

static class WbLayout
{
    // ---- 规范常量（decisions 第 4 条 / 样张 1365x991）----
    public const double TopH = 54;
    public const double StripH = 38;
    public const double HeadH = 31;
    public const double FootH = 44;
    public const double ColGap = 10;
    public const double SideW = 134;
    public const double WideApp = 452;
    public const double WideFile = 420;
    public const double WideShelf = 449;
    public const double BodyPadX = 12;
    public const double ZonePadX = 8;
    public const double TileGapX = 6;
    public const double NarrowSideW = 118;
    public const double WideExactMin = 1365;   // 452+10+420+10+449+24 = 1365：只有 ≥ 1365 才能三列都取满宽
    public const double ThreeColMin = 1024;    // < 1024 不再强行三列
    public const double Col5Min = 1280;        // ≥ 1280 应用 5 列 / 文件 4 列；1024–1279 收成 4 / 3 列
    public const double DockMin = 1150;        // v229: 顶栏全局工具坞 ≥1150 内联，否则折进「⋯」

    public static bool DockInline(double width)
    {
        return width >= DockMin;
    }

    public const int WideAppCols = 5, WideFileCols = 4, NarrowAppCols = 4, NarrowFileCols = 3, ShelfCols = 2;

    public static WbMetrics Compute(double width, bool stripVisible)
    {
        WbMetrics m = new WbMetrics();
        m.Width = width;
        m.StripVisible = stripVisible;
        m.StripH = stripVisible ? StripH : 0;
        m.TooNarrow = width > 0 && width < ThreeColMin;
        double inner = Math.Max(0, width - BodyPadX * 2);
        if (width <= 0 || m.TooNarrow)
        {
            m.AppW = m.FileW = m.ShelfW = m.SideW = m.ShelfCanvasW = 0;
            m.AppTileW = m.FileTileW = m.ShelfTileW = 0;
            m.AppCols = m.FileCols = m.ShelfCols = 0;
            m.Mode = "narrow";
            m.Sig = SigOf(m);
            return m;
        }
        double aw, fw, sw;
        if (width >= WideExactMin)
        {
            aw = WideApp; fw = WideFile; sw = WideShelf;
            m.Mode = "wide";
        }
        else
        {
            double usable = Math.Max(0, inner - ColGap * 2);
            double sum = WideApp + WideFile + WideShelf;
            aw = Math.Floor(usable * WideApp / sum);
            fw = Math.Floor(usable * WideFile / sum);
            sw = usable - aw - fw;
            m.Mode = "compact";
        }
        m.AppW = aw; m.FileW = fw; m.ShelfW = sw;
        m.SideW = sw >= 400 ? SideW : NarrowSideW;
        m.ShelfCanvasW = Math.Max(0, sw - 16 - m.SideW - 8);   // 盒区 padding 8+8、侧栏右边距 8
        bool wideCols = width >= Col5Min;
        m.AppCols = wideCols ? WideAppCols : NarrowAppCols;
        m.FileCols = wideCols ? WideFileCols : NarrowFileCols;
        m.ShelfCols = ShelfCols;
        m.AppTileW = TileW(aw - ZonePadX * 2, m.AppCols);
        m.FileTileW = TileW(fw - ZonePadX * 2, m.FileCols);
        m.ShelfTileW = TileW(m.ShelfCanvasW - ZonePadX * 2, m.ShelfCols);
        m.Sig = SigOf(m);
        return m;
    }

    static double TileW(double avail, int cols)
    {
        if (cols < 1 || avail <= 0) return 0;
        return Math.Max(24, Math.Floor(avail / cols) - TileGapX);
    }

    static string SigOf(WbMetrics m)
    {
        return (int)Math.Round(m.Width) + "|" + m.Mode + "|" + (int)m.AppW + "|" + (int)m.FileW + "|" + (int)m.ShelfW
            + "|" + (int)m.SideW + "|" + m.AppCols + "|" + m.FileCols + "|" + m.ShelfCols + "|" + m.StripVisible;
    }

    // 每列可用宽 = 列数 × (瓦片宽 + 6) 必须 ≤ 列宽 − 16（卡片左右 padding 8+8）
    public static bool TilesFit(WbMetrics m)
    {
        if (m == null || m.TooNarrow) return false;
        if (m.AppTileW < 24 || m.FileTileW < 24 || m.ShelfTileW < 24) return false;
        if (m.AppCols * (m.AppTileW + TileGapX) > m.AppW - ZonePadX * 2 + 0.01) return false;
        if (m.FileCols * (m.FileTileW + TileGapX) > m.FileW - ZonePadX * 2 + 0.01) return false;
        if (m.ShelfCols * (m.ShelfTileW + TileGapX) > m.ShelfCanvasW - ZonePadX * 2 + 0.01) return false;
        return true;
    }

    // 护栏 ①：工作台打开时，外部拖入只允许落进收纳盒（侧栏盒名 / 盒画布）；应用画布、文件画布、空白一律拒绝。
    public static bool WbDropAllowed(bool workbenchOpen, bool inShelfBox)
    {
        return !workbenchOpen || inShelfBox;
    }

    // 护栏 ②：工作台独占键盘。标准抽屉的快捷键不得漏到底层（工作台打开时 Part.UI 早退给它），
    // 但搜索框聚焦时普通输入要交回 TextBox；动作键位由设置里的快捷键自定义决定。
    // 返回值是动作名：
    //   close / search / undo / all / copy / cut / paste / rename / delete / open / swallow / type / pass
    public static string WbKeyPlan(Key key, ModifierKeys mods, bool searchFocused)
    {
        return WbKeyPlan(key, mods, searchFocused, null);
    }

    // v224-shortcuts: keyOf(actionId) 返回当前绑定字符串；空则回退默认键位
    public static string WbKeyPlan(Key key, ModifierKeys mods, bool searchFocused, Func<string, string> keyOf)
    {
        Func<string, string> kf = delegate(string id)
        {
            string b = keyOf != null ? keyOf(id) : null;
            return string.IsNullOrEmpty(b) ? KeyMap.DefaultOf(id) : b;
        };
        if (key == Key.Escape) return "close";
        bool ctrl = (mods & ModifierKeys.Control) == ModifierKeys.Control;
        if (KeyMap.Matches(key, mods, kf(KeyMap.Search))) return "search";
        if (searchFocused)
        {
            // 搜索框里普通输入/退格/Ctrl+A·C·X·V·Z 交给 TextBox 自己编辑；其它组合与 F1 不让落到底层
            if (ctrl && (key == Key.Z || key == Key.A || key == Key.C || key == Key.X || key == Key.V)) return "pass";
            if (ctrl || key == Key.F1) return "swallow";
            return "pass";
        }
        if (KeyMap.Matches(key, mods, kf(KeyMap.Undo))) return "undo";
        if (KeyMap.Matches(key, mods, kf(KeyMap.SelectAll))) return "all";
        if (KeyMap.Matches(key, mods, kf(KeyMap.Copy))) return "copy";
        if (KeyMap.Matches(key, mods, kf(KeyMap.Cut))) return "cut";
        if (KeyMap.Matches(key, mods, kf(KeyMap.Paste))) return "paste";
        if (KeyMap.Matches(key, mods, kf(KeyMap.Rename))) return "rename";
        if (KeyMap.Matches(key, mods, kf(KeyMap.Delete))) return "delete";
        if ((mods & ModifierKeys.Alt) == ModifierKeys.Alt) return "pass";
        if (KeyMap.IsModifierKey(key)) return "pass";
        if (ctrl) return "swallow";
        if (key == Key.Enter) return "open";
        if (key == Key.OemQuestion || key == Key.Divide) return "search";
        // v224: 方向键不再做导航，但也不让它们把控件焦点挪走
        if (key == Key.Left || key == Key.Right || key == Key.Up || key == Key.Down) return "swallow";
        if (key == Key.Tab || key == Key.Back || key == Key.PageUp || key == Key.PageDown
            || key == Key.Home || key == Key.End) return "swallow";
        if (key >= Key.F1 && key <= Key.F12) return "swallow";
        // 其余可打印键：不拦（Handled=false），由 PreviewTextInput 把字写进工作台搜索框
        return "type";
    }
}
