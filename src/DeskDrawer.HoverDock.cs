using System.Windows;

// v161: 悬停「Dock 式」放大已迁入 HoverDockController（L4）；本文件只留薄壳：
// 常量别名、懒建控制器并转发旧入口（Part.Cards / WbShell / SettingsCenter / DeskApp / SelfTest 调用点零改动）。
partial class DrawerWindow
{
    internal const double HoverDockScale = HoverDockController.Scale;      // 图标/缩略图放大倍数（标准，1.2–1.3×）
    internal const double HoverDockScaleLight = HoverDockController.ScaleLight; // v116: 轻微档放大倍数
    internal const int HoverDockInMs = HoverDockController.InMs;           // 放大时长（140–180ms，缓出）
    internal const int HoverDockOutMs = HoverDockController.OutMs;          // 移出还原时长
    internal const double HoverDockRowThumbColumn = HoverDockController.RowThumbColumn;
    internal const int HoverDockViewCard = HoverDockController.ViewCard;   // 抽屉网格/紧凑卡片
    internal const int HoverDockViewWb = HoverDockController.ViewWb;       // 工作台瓦片
    internal const int HoverDockViewRow = HoverDockController.ViewRow;     // 单行/双行列表行
    internal const int HoverDockViewCompact = HoverDockController.ViewCompact; // v290: 紧凑卡片
    internal const double HoverDockRowScale = HoverDockController.RowScale;           // v234: 列表行布局放大名义倍率（标准）
    internal const double HoverDockRowScaleLight = HoverDockController.RowScaleLight; // v234: 列表行布局放大名义倍率（轻微）
    internal const int HoverDockRowInMs = HoverDockController.RowInMs;                 // v101: 列表行进入（弹性）
    internal const int HoverDockRowOutMs = HoverDockController.RowOutMs;               // v101: 列表行退出

    HoverDockController _hdCtl;
    HoverDockController HdCtl { get { if (_hdCtl == null) _hdCtl = new HoverDockController(this); return _hdCtl; } }

    internal static double HoverDockScaleOf(int hoverScale) { return HoverDockController.ScaleOf(hoverScale); }
    internal static double HoverDockScaleForView(int view, int hoverScale) { return HoverDockController.ScaleForView(view, hoverScale); }
    internal static double HoverDockRowScaleOf(int hoverScale) { return HoverDockController.RowScaleOf(hoverScale); }
    internal static double HoverDockRowWidthOf(int s) { return HoverDockController.RowWidthOf(s); }
    internal static double HoverDockRowHeightOf(bool twoLine, int s) { return HoverDockController.RowHeightOf(twoLine, s); }
    internal static double HoverDockRowFontNameOf(int s) { return HoverDockController.RowFontNameOf(s); }
    internal static double HoverDockRowFontMetaOf(int s) { return HoverDockController.RowFontMetaOf(s); }
    internal static double HoverDockRowFontSubOf(int s) { return HoverDockController.RowFontSubOf(s); }
    internal static double HoverDockRowIconColOf(int s) { return HoverDockController.RowIconColOf(s); }
    internal static double HoverDockRowIconColAt(int s, double p) { return HoverDockController.RowIconColAt(s, p); }
    internal static void HoverDockRowSmoothProbe(out double midWidth, out double midFont, out double midIcon, out double midCol, out double midHeight, out double easedHalf) { HoverDockController.RowSmoothProbe(out midWidth, out midFont, out midIcon, out midCol, out midHeight, out easedHalf); }
    internal static double HoverDockEaseInOut(double t) { return HoverDockController.EaseInOut(t); }
    internal static double HoverDockRowThumbSizeOf(int s) { return HoverDockController.RowThumbSizeOf(s); }
    internal static bool HoverDockEnabledForMode(int mode) { return HoverDockController.EnabledForMode(mode); }
    internal void HoverDockAttach(FrameworkElement card, FrameworkElement icon, int view) { HdCtl.Attach(card, icon, view); }
    internal void HoverDockCancel(bool log) { HdCtl.Cancel(log); }
    internal void HoverDockOnSettingChanged() { HdCtl.OnSettingChanged(); }
    internal void HoverDockOnRecycle(FrameworkElement fe) { HdCtl.OnRecycle(fe); }
    internal void StartHoverDockDemo(string mode) { HdCtl.StartDemo(mode); }

    internal static void HoverDockProbe(out double iconScale, out double backScale, out double siblingShift) { HoverDockController.Probe(out iconScale, out backScale, out siblingShift); }
    internal static void HoverDockPlanProbe(int hoverScale, out double iconScale, out double shift) { HoverDockController.PlanProbe(hoverScale, out iconScale, out shift); }
    internal static void HoverDockViewPlanProbe(int view, int hoverScale, out double iconScale, out double shift) { HoverDockController.ViewPlanProbe(view, hoverScale, out iconScale, out shift); }
    internal static void HoverDockRowTargetProbe(out bool thumbUsesCell, out bool iconUsesImg, out double thumbScale, out double thumbBack, out bool allModes) { HoverDockController.RowTargetProbe(out thumbUsesCell, out iconUsesImg, out thumbScale, out thumbBack, out allModes); }
    internal static void HoverDockCancelProbe(out double iconAfter) { HoverDockController.CancelProbe(out iconAfter); }
    internal static void HoverDockRowLayoutProbe(out bool transformUnset, out bool effectUnset, out bool skinApplied, out int resetLevel, out double widthStd, out double widthLight, out double fontStd, out double fontLight, out double iconStd, out double iconLight) { HoverDockController.RowLayoutProbe(out transformUnset, out effectUnset, out skinApplied, out resetLevel, out widthStd, out widthLight, out fontStd, out fontLight, out iconStd, out iconLight); }
}
