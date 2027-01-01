using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

/// <summary>
/// v109: 画布系统（标准抽屉画布条/分组头/加入画布菜单） + 工作台 v5（画布墙）。
/// v164-canvasbarctl: 标准抽屉画布条/筛选/计数/画布菜单逻辑已拆至 CanvasBarController；
/// 本文件只保留标准抽屉画布条壳字段、工作台壳字段与薄壳转发。
/// </summary>
partial class DrawerWindow
{
    // ---- 标准抽屉画布条（壳字段；控制器经 ICanvasBarHost 读写） ----
    Grid _canvasBarWrap;
    StackPanel _canvasChips;
    string _canvasFilter = "";
    string _canvasFilterScope = "";
    CanvasBarController _canvasBarCtl;
    CanvasBarController CanvasBarCtl { get { if (_canvasBarCtl == null) _canvasBarCtl = new CanvasBarController(this); return _canvasBarCtl; } }

    // ---- 工作台 v5 ----
    bool _wbOpen;
    Grid _wbRoot;
    StackPanel _wbAppsList;
    StackPanel _wbFilesList;
    TextBlock _wbAppsCount;
    TextBlock _wbFilesCount;
    StackPanel _wbShelfSide;
    WrapPanel _wbShelfGrid;
    TextBlock _wbShelfTitle;
    Border _wbUpBtn;
    Border _wbBar;
    TextBox _wbSearchBox;
    string _wbShelfDir;
    List<FileItem> _wbItemsAll = new List<FileItem>();
    Dictionary<string, Border> _wbTiles = new Dictionary<string, Border>(StringComparer.Ordinal);
    Dictionary<string, TextBlock> _wbNameBlocks = new Dictionary<string, TextBlock>(StringComparer.Ordinal);
    Dictionary<string, FrameworkElement> _wbFx = new Dictionary<string, FrameworkElement>(StringComparer.Ordinal);   // v139-selwobble: 选中晃动目标（瓦片图标）
    Dictionary<string, FrameworkElement> _wbGlows = new Dictionary<string, FrameworkElement>(StringComparer.Ordinal);   // v143-selglow: 工作台瓦片图标右下角的选中光点
    HashSet<string> _wbCollapsed = new HashSet<string>(StringComparer.Ordinal);
    internal const int WbSearchDebounceMs = 120;
    DispatcherTimer _wbSearchTimer;
    List<Border> _wbDropEls = new List<Border>();
    List<string> _wbDropScopes = new List<string>();
    List<string> _wbDropIds = new List<string>();
    Dictionary<string, List<Border>> _wbOrderEls = new Dictionary<string, List<Border>>(StringComparer.Ordinal);
    Dictionary<string, List<string>> _wbOrderIds = new Dictionary<string, List<string>>(StringComparer.Ordinal);
    double _wbStdW, _wbStdH, _wbStdLeft, _wbStdTop;
    bool _wbHArmed, _wbHDragging, _wbTArmed, _wbTDragging;
    string _wbHDragId, _wbHDragScope;
    Point _wbDown;
    int _wbDropIndex = -1;
    string _wbHoverId, _wbHoverScope;
    string _wbHoverShelf;

    // ---- v164-canvasbarctl: 薄壳转发（供其它 partial / SelfTest 调用） ----
    internal static string ItemScopeOf(FileItem it) { return CanvasBarController.ItemScopeOf(it); }
    string ScopeNow() { return CanvasBarCtl.ScopeNow(); }
    string ActiveCanvasFilter() { return CanvasBarCtl.ActiveCanvasFilter(); }
    void BuildCanvasBar(Grid grid) { CanvasBarCtl.BuildCanvasBar(grid); }
    internal static bool CanvasBarVisible(int tab, int canvasCount) { return CanvasBarController.CanvasBarVisible(tab, canvasCount); }
    internal static int CanvasScopeCount(int tab, List<FileItem> pool, IDictionary<string, string> overrides) { return CanvasBarController.CanvasScopeCount(tab, pool, overrides); }
    void RebuildCanvasBar() { CanvasBarCtl.RebuildCanvasBar(); }
    internal static int CanvasUngroupedCount(int tab, string scope, List<FileItem> pool, IDictionary<string, string> overrides) { return CanvasBarController.CanvasUngroupedCount(tab, scope, pool, overrides); }
    internal static string FooterScopeText(int tab, string canvasName, int shown) { return CanvasBarController.FooterScopeText(tab, canvasName, shown); }
    string CurrentCanvasName() { return CanvasBarCtl.CurrentCanvasName(); }
    void UpdateFooterScopeDot() { CanvasBarCtl.UpdateFooterScopeDot(); }
    void SetCanvasFilter(string scope, string cid) { CanvasBarCtl.SetCanvasFilter(scope, cid); }
    FrameworkElement MakeCanvasGroupHeader(string label, int count) { return CanvasBarCtl.MakeCanvasGroupHeader(label, count); }
    void PromptNewCanvas(string scope, List<FileItem> assignItems) { CanvasBarCtl.PromptNewCanvas(scope, assignItems); }
    ContextMenu MakeCanvasChipMenu(string scope, string cid, bool withCollapse) { return CanvasBarCtl.MakeCanvasChipMenu(scope, cid, withCollapse); }
    ContextMenu MakeCanvasAssignMenu(List<FileItem> items, string scope) { return CanvasBarCtl.MakeCanvasAssignMenu(items, scope); }
    ContextMenu MakeCanvasBarMenu(List<FileItem> items) { return CanvasBarCtl.MakeCanvasBarMenu(items); }
    void DeferCanvasPick(List<FileItem> items, string scope) { CanvasBarCtl.DeferCanvasPick(items, scope); }

    // ---- v132-wb-foundation: 工作台壳重排字段 ----
    Grid _wbBody;
    Border _wbNarrow;
    Border _wbTopBar, _wbFilterBtn, _wbSortBtn, _wbMoreBtn, _wbCloseBtn, _wbLayoutBtn, _wbShelfBox, _wbNarrowBtn;
    ScrollViewer _wbShelfArea;
    Grid _wbSideHost;
    ColumnDefinition _wbColApp, _wbColGap1, _wbColFile, _wbColGap2, _wbColShelf, _wbSideCol;
    TextBlock _wbFilterGlyph;
    ZoneGlowLayer _wbZoneGlow;
    double _wbW;
    WbMetrics _wbMetrics;
    string _wbLayoutSig = "";
    bool _wbApplyingLayout;
    string _wbNavKey;
    string _wbNavAnchor;
    int _wbDenyAt, _wbHintAt;
    string _wbHintDir;
}
