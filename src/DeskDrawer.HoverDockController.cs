using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

/// <summary>v161: 悬停「Dock 式」放大控制器（L4）——原 v114–v158 HoverDock.cs 的全部逻辑迁出：
/// 激活/还原/取消、设置档位、列表行目标解析与演示钩子只经 IHoverDockHost 访问装配壳；
/// 常量、DP 与自检探针的对外名称由 DrawerWindow（HoverDock.cs 薄壳）保留别名。</summary>
sealed class HoverDockController
{
    internal const double Scale = 1.10;      // v292: 停稳轻抬标准档（全视图统一）
    internal const double ScaleLight = 1.06; // v292: 轻微档放大倍数
    internal const double CompactScale = 1.10;      // v292: 全视图统一 1.10×
    internal const double CompactScaleLight = 1.06; // v292: 全视图统一 1.06×
    internal const int InMs = 170;           // v292: 停稳轻抬入场时长（ease-out）
    internal const int OutMs = 140;          // v292: 移走缓出回落（短于入场）
    internal const int LiftInMs = 170;       // v292: 入场 170ms
    internal const int LiftOutMs = 140;      // v292: 退场 140ms
    internal const int DwellMs = 120;        // v292: 停稳判定时长
    internal const int SettleQuietMs = 60;   // v292: 距最后一次指针移动至少 60ms
    internal const double LiftStd = 4.0;     // v292: 标准档上移 4 DIP
    internal const double LiftLight = 2.0;   // v292: 轻微档上移 2 DIP
    // 1.2.0: 第 3 档「经典 Dock」——恢复 1.1.7 hover dock 手感（全局默认仍是第 2 档停稳轻抬）
    internal const double DockScale = 1.26;
    internal const double DockLift = 9.0;
    internal const int DockInMs = 150;
    internal const int DockOutMs = 170;
    internal const double DockShift1 = 10.0;
    internal const double DockShift2 = 4.0;
    internal const double DockShift3 = 1.5;
    // v290: 悬停动效分层——网格/工作台/紧凑图标原地跳起再落回（慢节奏），单行/双行只做整行布局微涨、图标不跳
    internal const int HopInMs = 950;        // v291c: 单段超慢跳总时长（上浮 62% + 稍快的柔落 38%，帧同步引擎驱动）
    internal const int HopScaleMs = 520;     // v291c: 跳动伴随的平滑放大时长（入场缓出，和上浮同拍）
    internal const double CompactHopFrac = 0.75; // 紧凑跳幅 = 网格跳幅的 3/4
    internal const double HopMinPx = 6.0;
    internal const double HopMaxPx = 14.0;
    internal const double HopSizeFrac = 0.30;
    internal const double HopDefaultSize = 38.0;
    internal const double HopUpFrac = 0.62;   // v291c: 单段跳顶点时刻（占 HopInMs；62% 慢上浮、38% 稍快柔落）
    // v291c: 上浮 cubic-bezier(0.30,0.20,0.30,1) 慢起缓停（更飘）；回落 cubic-bezier(0.42,0,0.58,1) 柔落（落地零速）
    internal const double HopRiseX1 = 0.30, HopRiseY1 = 0.20, HopRiseX2 = 0.30, HopRiseY2 = 1.00;
    internal const double HopFallX1 = 0.42, HopFallY1 = 0.00, HopFallX2 = 0.58, HopFallY2 = 1.00;
    // v118: 列表行缩略图列宽（原 42 → 44）：34px 缩略图 1.26× ≈ 42.8px，列内放得下，行高/行宽不变
    internal const double RowThumbColumn = 44.0;
    internal const int ViewCard = 0;   // 抽屉网格卡片（图标/缩略图放大 + 跳）
    internal const int ViewWb = 1;     // 工作台瓦片（按网格类处理）
    internal const int ViewRow = 2;    // 单行/双行列表行（v290: 整行布局微涨，图标随行放大但不上跳）
    internal const int ViewCompact = 3; // 紧凑卡片（v290: 1.20/1.12× + 3/4 跳幅）
    // v234: 单行/双行整行悬停放大改为布局级——不用 RenderTransform、不用 Effect，文字按目标字号重新栅格化
    internal const double RowScale = 1.16;       // v272: 整行名义倍率（标准）——更明显，靠上下邻项弹性让位保证不遮挡
    internal const double RowScaleLight = 1.10;  // 整行名义倍率（轻微）
    internal const int RowInMs = 300;             // v272: 列表行进入 300ms（末端轻微回弹）
    internal const int RowOutMs = 220;            // 列表行退出 220ms（无回弹）
    internal const double RowBackStd = 1.5;       // 进入过冲（EaseOutBack c1；峰值约 7%）
    internal const double RowBackLight = 1.0;     // 轻微档过冲（约 3.5%）
    internal const double RowProgressMax = 1.25;  // 几何进度允许 >1，承载回弹 overshoot
    internal const double RowBaseWidth = 380.0;
    internal const double RowBaseIconSize = 22.0;
    internal const double RowBaseThumbSize = 34.0;
    internal const double RowSingleSlotH = 68.0;
    internal const double RowDoubleSlotH = 92.0;
    internal const double RowSizeColBase = 68.0;
    internal const double RowTimeColBase = 84.0;

    static readonly Point Origin = new Point(0.5, 0.5);   // v288: 中心轴缩放（上下对称，不越过瓦片顶边）

    readonly IHoverDockHost _h;
    FrameworkElement _card;
    FrameworkElement _icon;
    string _key;
    int _view;
    int _mode;
    double _scale = Scale;
    // v235: 列表行悬停的指针光晕抑制 + 平滑布局动画（v237: CompositionTarget.Rendering 帧同步 + Stopwatch 高精度时间 + 缓入缓出）
    FrameworkElement _haloCard;
    bool _haloOn;
    sealed class RowAnim
    {
        internal FrameworkElement Card;
        internal int Mode;
        internal double From;
        internal double To;
        internal double StartMs;
        internal double DurationMs;
    }
    readonly List<RowAnim> _rowAnims = new List<RowAnim>();
    static readonly Stopwatch RowClock = Stopwatch.StartNew();
    bool _rowRenderingHooked;
    DispatcherTimer _rowWatchdog;
    // v272: Dock 式弹性避让——目标卡上浮，同排左右邻项 / 列表上下邻项由渲染帧弹簧推让
    sealed class DockAnim
    {
        internal FrameworkElement El;
        internal TranslateTransform T;
        internal double X, Y, VX, VY, TX, TY;
    }
    readonly Dictionary<FrameworkElement, DockAnim> _dockAnims = new Dictionary<FrameworkElement, DockAnim>();
    static readonly Stopwatch DockClock = Stopwatch.StartNew();
    double _dockLastSec = -1.0;
    bool _dockHooked;
    // v292: 停稳判定——指针进入后停留 ≥DwellMs 且已静下来才触发；快扫经过不触发
    DispatcherTimer _dwellTimer;
    FrameworkElement _pendingCard, _pendingIcon;
    int _pendingView;
    double _dwellStartMs, _lastPointerMoveMs;
    readonly Stopwatch _pointerClock = Stopwatch.StartNew();

    internal HoverDockController(IHoverDockHost h) { _h = h; }

    // 1.2.0 悬停三档：1 静态 / 2 当前停稳轻抬 / 3 经典 Dock（1.1.7）
    int SettingsValue()
    {
        Settings s = _h.HoverSettings;
        return s == null ? 2 : Settings.NormalizeHoverScale(s.HoverScale);
    }

    internal static double ScaleOf(int hoverScale)
    {
        int v = Settings.NormalizeHoverScale(hoverScale);
        if (v == 1) return 1.0;
        if (v == 3) return DockScale;
        return Scale;
    }

    // v233: 单行/双行整行放大倍率（关闭 1.0 / 轻微 1.04 / 标准 1.06）；只作用于列表行
    internal static double RowScaleOf(int hoverScale)
    {
        int v = Settings.NormalizeHoverScale(hoverScale);
        return v == 3 ? RowScale : 1.0;
    }

    // v292: 所有视图统一——标准 1.10× / 轻微 1.06× / 关 1.0×
    internal static double ScaleForView(int view, int hoverScale)
    {
        int v = Settings.NormalizeHoverScale(hoverScale);
        return v == 1 ? 1.0 : (v == 3 ? DockScale : Scale);
    }

    internal static double LiftOf(int hoverScale)
    {
        int v = Settings.NormalizeHoverScale(hoverScale);
        if (v == 1) return 0.0;
        return v == 3 ? DockLift : LiftStd;
    }

    internal static double LiftForView(int view, int hoverScale) { return LiftOf(hoverScale); }

    // v292: 停稳判定纯函数（自检/QA）：进入已满 DwellMs 且距最后移动已满 SettleQuietMs
    internal static bool DwellReady(double sinceEnterMs, double sinceMoveMs)
    {
        return sinceEnterMs >= DwellMs && sinceMoveMs >= SettleQuietMs;
    }

    // 1.2.0: 列表行布局只在第 3 档（经典 Dock）启用，第 1/2 档只做基础排版
    internal static double RowWidthOf(int hoverScale)
    {
        int v = Settings.NormalizeHoverScale(hoverScale);
        return v == 3 ? RowBaseWidth * RowScale : RowBaseWidth;
    }

    internal static double RowHeightOf(bool twoLine, int hoverScale)
    {
        int v = Settings.NormalizeHoverScale(hoverScale);
        double b = twoLine ? 66.0 : 44.0;
        return v == 3 ? b + (twoLine ? 14.0 : 12.0) : b;
    }

    internal static double RowFontNameOf(int hoverScale)
    {
        int v = Settings.NormalizeHoverScale(hoverScale);
        return v == 3 ? 14.5 : 12.0;
    }

    internal static double RowFontMetaOf(int hoverScale)
    {
        int v = Settings.NormalizeHoverScale(hoverScale);
        return v == 3 ? 12.5 : 11.0;
    }

    internal static double RowFontSubOf(int hoverScale)
    {
        int v = Settings.NormalizeHoverScale(hoverScale);
        return v == 3 ? 13.5 : 12.0;
    }

    internal static double RowIconSizeOf(int hoverScale)
    {
        int v = Settings.NormalizeHoverScale(hoverScale);
        return v == 3 ? 28.0 : 22.0;
    }

    internal static double RowThumbSizeOf(int hoverScale)
    {
        int v = Settings.NormalizeHoverScale(hoverScale);
        return v == 3 ? 42.0 : 34.0;
    }

    // v235: 列表行统一图标中心栏——普通图标行与缩略图行共用同一列宽，图标/缩略图都在列内居中（不再 32 vs 44 双栏错位）
    internal static double RowIconColOf(int hoverScale)
    {
        int v = Settings.NormalizeHoverScale(hoverScale);
        return v == 3 ? 56.0 : 44.0;
    }

    internal static double RowSizeColOf(int hoverScale)
    {
        int v = Settings.NormalizeHoverScale(hoverScale);
        return v == 3 ? 80.0 : 68.0;
    }

    internal static double RowTimeColOf(int hoverScale)
    {
        int v = Settings.NormalizeHoverScale(hoverScale);
        return v == 3 ? 100.0 : 84.0;
    }

    static double Clamp01(double p) { return p < 0.0 ? 0.0 : (p > 1.0 ? 1.0 : p); }
    static double ClampP(double p) { return p < 0.0 ? 0.0 : (p > RowProgressMax ? RowProgressMax : p); }
    static double Lerp(double a, double b, double t) { return a + (b - a) * t; }

    // v235: 平滑布局放大——按档位终值在基础布局与悬停布局之间连续插值，悬停行不再瞬跳
    internal static double EaseOut(double t) { t = Clamp01(t); double u = 1.0 - t; return 1.0 - u * u * u; }
    // v237: 动画改用对称缓入缓出——EaseOut 前 1/3 就走完 ~70% 变化，在 60fps 下肉眼只有 2–3 次明显跳变
    internal static double EaseInOut(double t) { t = Clamp01(t); return t < 0.5 ? 4.0 * t * t * t : 1.0 - Math.Pow(-2.0 * t + 2.0, 3.0) / 2.0; }
    // v101: 进入用轻微 over-back 缓动（末端约 3–7% 过冲再落定），离开仍用对称缓入缓出（不回弹）
    internal static double EaseOutBack(double t, double c1) { t = Clamp01(t); double u = t - 1.0; double c3 = c1 + 1.0; return 1.0 + c3 * u * u * u + c1 * u * u; }
    internal static double RowBackOf(int hoverScale) { int v = Settings.NormalizeHoverScale(hoverScale); return v == 3 ? RowBackStd : 0.0; }
    internal static double RowWidthAt(int hoverScale, double p) { p = ClampP(p); return Lerp(RowBaseWidth, RowWidthOf(hoverScale), p); }
    internal static double RowHeightAt(bool twoLine, int hoverScale, double p) { double b = twoLine ? 66.0 : 44.0; p = ClampP(p); return Lerp(b, RowHeightOf(twoLine, hoverScale), p); }
    internal static double RowFontNameAt(int hoverScale, double p) { p = Clamp01(p); return Lerp(12.0, RowFontNameOf(hoverScale), p); }
    internal static double RowFontMetaAt(int hoverScale, double p) { p = Clamp01(p); return Lerp(11.0, RowFontMetaOf(hoverScale), p); }
    internal static double RowFontSubAt(int hoverScale, double p) { p = Clamp01(p); return Lerp(12.0, RowFontSubOf(hoverScale), p); }
    internal static double RowIconSizeAt(int hoverScale, double p) { p = ClampP(p); return Lerp(RowBaseIconSize, RowIconSizeOf(hoverScale), p); }
    internal static double RowThumbSizeAt(int hoverScale, double p) { p = ClampP(p); return Lerp(RowBaseThumbSize, RowThumbSizeOf(hoverScale), p); }
    internal static double RowIconColAt(int hoverScale, double p) { p = ClampP(p); return Lerp(44.0, RowIconColOf(hoverScale), p); }
    internal static double RowSizeColAt(int hoverScale, double p) { p = ClampP(p); return Lerp(RowSizeColBase, RowSizeColOf(hoverScale), p); }
    internal static double RowTimeColAt(int hoverScale, double p) { p = ClampP(p); return Lerp(RowTimeColBase, RowTimeColOf(hoverScale), p); }

    // ── 基础变换（静态可测） ────────────────────────────────────────────
    static CubicEase Ease()
    {
        CubicEase e = new CubicEase();
        e.EasingMode = EasingMode.EaseOut;
        return e;
    }

    static CubicEase EaseInOutEase()
    {
        CubicEase e = new CubicEase();
        e.EasingMode = EasingMode.EaseInOut;
        return e;
    }

    // v291b: 单段跳纵向轨迹（像素偏移）：0 → 最高点 → 0
    internal static double[] HopOffsets(double hopPx)
    {
        double h = Math.Abs(hopPx);
        return new double[] { 0.0, -h, 0.0 };
    }

    internal static double[] HopFractions() { return new double[] { 0.0, HopUpFrac, 1.0 }; }

    // v291c: 标准三次贝塞尔缓动（给定 x 求 y；牛顿迭代 + 二分兜底，保证单调且首尾精确）
    internal static double CubicBezierEase(double x, double x1, double y1, double x2, double y2)
    {
        double px = Clamp01(x);
        if (px <= 0.0) return 0.0;
        if (px >= 1.0) return 1.0;
        double t = px;
        for (int i = 0; i < 8; i++)
        {
            double cur = BezCoord(t, x1, x2) - px;
            if (Math.Abs(cur) < 1e-6) break;
            double sl = BezSlope(t, x1, x2);
            if (Math.Abs(sl) < 1e-6) break;
            double nt = t - cur / sl;
            if (nt < 0.0) nt = 0.0;
            if (nt > 1.0) nt = 1.0;
            if (Math.Abs(nt - t) < 1e-7) { t = nt; break; }
            t = nt;
        }
        double lo = 0.0, hi = 1.0;
        for (int i = 0; i < 12; i++)
        {
            double v = BezCoord(t, x1, x2);
            if (Math.Abs(v - px) < 1e-6) break;
            if (v < px) lo = t; else hi = t;
            t = (lo + hi) * 0.5;
        }
        return BezCoord(t, y1, y2);
    }

    static double BezCoord(double t, double p1, double p2)
    {
        double u = 1.0 - t;
        return 3.0 * u * u * t * p1 + 3.0 * u * t * t * p2 + t * t * t;
    }

    static double BezSlope(double t, double p1, double p2)
    {
        double u = 1.0 - t;
        return 3.0 * u * u * p1 + 6.0 * u * t * (p2 - p1) + 3.0 * t * t * (1.0 - p2);
    }

    internal static double HopRiseEase(double t) { return CubicBezierEase(t, HopRiseX1, HopRiseY1, HopRiseX2, HopRiseY2); }
    internal static double HopFallEase(double t) { return CubicBezierEase(t, HopFallX1, HopFallY1, HopFallX2, HopFallY2); }

    // v291c: 悬停图标帧同步引擎——缩放与位移在同一渲染帧回调里一起更新（单时钟、亚像素、随时打断、从当前实际值接管）
    sealed class IconAnim
    {
        internal FrameworkElement Icon;
        internal ScaleTransform St;
        internal TranslateTransform Tt;
        internal bool Entering;
        internal double StartMs;
        internal double FromScale;
        internal double ToScale;
        internal double ScaleMs;
        internal double FromY;
        internal double ToY;
        internal double PeakY;
        internal double UpMs;
        internal double DownMs;
        internal double DurMs;
    }

    static readonly List<IconAnim> IconAnims = new List<IconAnim>();
    static readonly Stopwatch IconClock = Stopwatch.StartNew();
    static bool _iconRenderingHooked;
    static double _iconTraceStartMs, _iconTraceLastMs, _iconTraceMaxGap;
    static int _iconTraceFrames;

    internal static bool MotionActive { get { return IconAnims.Count > 0; } }

    static bool IconTraceOn() { return Environment.GetEnvironmentVariable("DESKDRAWER_HOVER_QA_FRAMES") == "1"; }

    // v291c: 悬停慢跳专用时长——不受通用动效 350ms 红线夹取（悬停跳是用户明确要慢的装饰动画），只尊重 reducedMotion
    internal static int HopDur(int ms)
    {
        if (Fx.ReducedMotion) return 0;
        return ms < 0 ? 0 : ms;
    }

    static void HookIconLoop()
    {
        if (_iconRenderingHooked) return;
        CompositionTarget.Rendering += OnIconRendering;
        _iconRenderingHooked = true;
        _iconTraceLastMs = -1.0;
        _iconTraceMaxGap = 0.0;
        _iconTraceFrames = 0;
    }

    static void UnhookIconLoop()
    {
        if (!_iconRenderingHooked) return;
        CompositionTarget.Rendering -= OnIconRendering;
        _iconRenderingHooked = false;
    }

    static void RemoveIconAnim(FrameworkElement icon)
    {
        if (icon == null) return;
        for (int i = IconAnims.Count - 1; i >= 0; i--)
            if (ReferenceEquals(IconAnims[i].Icon, icon)) IconAnims.RemoveAt(i);
        if (IconAnims.Count == 0) UnhookIconLoop();
    }

    internal static void ClearIconAnims()
    {
        IconAnims.Clear();
        UnhookIconLoop();
    }

    static double ReadFinite(double v, double fallback)
    {
        if (double.IsNaN(v) || double.IsInfinity(v)) return fallback;
        return v;
    }

    static void StopWpfIconAnimations(ScaleTransform st, TranslateTransform tt, double curScale, double curY)
    {
        if (st != null)
        {
            st.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            st.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            st.ScaleX = curScale;
            st.ScaleY = curScale;
        }
        if (tt != null)
        {
            tt.BeginAnimation(TranslateTransform.YProperty, null);
            tt.Y = curY;
        }
    }

    static void SetIconState(FrameworkElement icon, double scale, double y)
    {
        if (icon == null) return;
        ScaleTransform st = Fx.EnsureScale(icon);
        TranslateTransform tt = Fx.EnsureTranslate(icon);
        icon.RenderTransformOrigin = Origin;
        StopWpfIconAnimations(st, tt, scale, y);
        RemoveIconAnim(icon);
    }

    static void StartIconEnter(FrameworkElement icon, double scale, double lift, int dur)
    {
        if (icon == null) return;
        ScaleTransform st = Fx.EnsureScale(icon);
        TranslateTransform tt = Fx.EnsureTranslate(icon);
        icon.RenderTransformOrigin = Origin;
        double curX = ReadFinite(st != null ? st.ScaleX : 1.0, 1.0);
        double curY = ReadFinite(tt != null ? tt.Y : 0.0, 0.0);
        StopWpfIconAnimations(st, tt, curX, curY);
        RemoveIconAnim(icon);
        IconAnim a = new IconAnim();
        a.Icon = icon; a.St = st; a.Tt = tt; a.Entering = true;
        a.FromScale = curX; a.ToScale = scale;
        a.FromY = curY; a.ToY = -lift;
        a.StartMs = IconClock.Elapsed.TotalMilliseconds;
        a.DurMs = dur;
        IconAnims.Add(a);
        HookIconLoop();
        if (IconTraceOn() && IconAnims.Count == 1) _iconTraceStartMs = a.StartMs;
    }

    static void StartIconExit(FrameworkElement icon, int ms)
    {
        if (icon == null) return;
        int dur = HopDur(ms);
        if (dur <= 0) { SetIconState(icon, 1.0, 0.0); return; }
        ScaleTransform st = Fx.EnsureScale(icon);
        TranslateTransform tt = Fx.EnsureTranslate(icon);
        icon.RenderTransformOrigin = Origin;
        double curX = ReadFinite(st != null ? st.ScaleX : 1.0, 1.0);
        double curY = ReadFinite(tt != null ? tt.Y : 0.0, 0.0);
        if (Math.Abs(curX - 1.0) < 0.0005 && Math.Abs(curY) < 0.0005)
        {
            RemoveIconAnim(icon);
            StopWpfIconAnimations(st, tt, 1.0, 0.0);
            return;
        }
        StopWpfIconAnimations(st, tt, curX, curY);
        RemoveIconAnim(icon);
        IconAnim a = new IconAnim();
        a.Icon = icon; a.St = st; a.Tt = tt; a.Entering = false;
        a.StartMs = IconClock.Elapsed.TotalMilliseconds;
        a.FromScale = curX; a.FromY = curY; a.DurMs = dur;
        IconAnims.Add(a);
        HookIconLoop();
        if (IconTraceOn() && IconAnims.Count == 1) _iconTraceStartMs = a.StartMs;
    }

    static void OnIconRendering(object sender, EventArgs e)
    {
        double now = IconClock.Elapsed.TotalMilliseconds;
        bool trace = IconTraceOn();
        if (trace && _iconRenderingHooked)
        {
            if (_iconTraceLastMs >= 0.0)
            {
                double gap = now - _iconTraceLastMs;
                if (gap > _iconTraceMaxGap) _iconTraceMaxGap = gap;
                if (gap > 34.0) Log.Write("hover motion long frame gap=" + gap.ToString("0.0") + "ms");
            }
            _iconTraceFrames++;
            _iconTraceLastMs = now;
        }
        if (IconAnims.Count == 0) { UnhookIconLoop(); return; }
        for (int i = IconAnims.Count - 1; i >= 0; i--)
        {
            IconAnim a = IconAnims[i];
            if (a.Icon == null || a.St == null || a.Tt == null) { IconAnims.RemoveAt(i); continue; }
            double el = now - a.StartMs;
            if (el < 0.0) el = 0.0;
            if (a.Entering)
            {
                // v292: 停稳轻抬——单段 ease-out 到目标并停住（不回弹、不落回）
                double p = Clamp01(a.DurMs <= 0.0 ? 1.0 : el / a.DurMs);
                double ease = EaseOut(p);
                double sc = a.FromScale + (a.ToScale - a.FromScale) * ease;
                a.St.ScaleX = sc; a.St.ScaleY = sc;
                a.Tt.Y = a.FromY + (a.ToY - a.FromY) * ease;
                if (p >= 1.0)
                {
                    a.St.ScaleX = a.ToScale; a.St.ScaleY = a.ToScale; a.Tt.Y = a.ToY;
                    IconAnims.RemoveAt(i);
                }
            }
            else
            {
                double p = Clamp01(a.DurMs <= 0.0 ? 1.0 : el / a.DurMs);
                double k = EaseInOut(p);
                double sc = a.FromScale + (1.0 - a.FromScale) * k;
                a.St.ScaleX = sc; a.St.ScaleY = sc;
                a.Tt.Y = a.FromY + (0.0 - a.FromY) * k;
                if (p >= 1.0)
                {
                    a.St.ScaleX = 1.0; a.St.ScaleY = 1.0; a.Tt.Y = 0.0;
                    IconAnims.RemoveAt(i);
                }
            }
        }
        if (IconAnims.Count == 0)
        {
            UnhookIconLoop();
            if (trace)
            {
                double span = now - _iconTraceStartMs;
                Log.Write("hover motion frames=" + _iconTraceFrames + " maxgap=" + _iconTraceMaxGap.ToString("0.0") + "ms span=" + span.ToString("0") + "ms");
            }
        }
    }

    internal static double HopPxFor(double iconSize)
    {
        double sz = iconSize > 4.0 ? iconSize : HopDefaultSize;
        double px = sz * HopSizeFrac;
        if (px < HopMinPx) px = HopMinPx;
        if (px > HopMaxPx) px = HopMaxPx;
        return px;
    }

    // v290: 按视图取跳幅——紧凑为网格类跳幅的 3/4
    internal static double HopPxForView(int view, double iconSize)
    {
        double px = HopPxFor(iconSize);
        if (view == ViewCompact) px *= CompactHopFrac;
        return px;
    }

    // v290: 列表行皮肤统一缓动——入场缓出（无过冲、柔和落定），退场缓入缓出（轻轻退场）
    internal static double RowAnimEase(bool entering, double raw)
    {
        double t = Clamp01(raw);
        return entering ? EaseOut(t) : EaseInOut(t);
    }

    static void AnimateScale(ScaleTransform st, double scale, int ms)
    {
        if (st == null) return;
        int dur = Fx.Dur(ms);
        if (dur <= 0)
        {
            st.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            st.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            st.ScaleX = scale;
            st.ScaleY = scale;
            return;
        }
        // v290: 随时打断——从当前实际缩放值接管，不跳回起点；入场缓出
        double curX = st.ScaleX; if (double.IsNaN(curX) || double.IsInfinity(curX)) curX = scale;
        double curY = st.ScaleY; if (double.IsNaN(curY) || double.IsInfinity(curY)) curY = scale;
        DoubleAnimation ax2 = new DoubleAnimation(curX, scale, TimeSpan.FromMilliseconds(dur));
        ax2.EasingFunction = Ease();
        ax2.FillBehavior = FillBehavior.HoldEnd;
        DoubleAnimation ay2 = new DoubleAnimation(curY, scale, TimeSpan.FromMilliseconds(dur));
        ay2.EasingFunction = Ease();
        ay2.FillBehavior = FillBehavior.HoldEnd;
        st.BeginAnimation(ScaleTransform.ScaleXProperty, ax2);
        st.BeginAnimation(ScaleTransform.ScaleYProperty, ay2);
    }

    static void ElementScale(FrameworkElement el, double scale, int ms, Point origin)
    {
        if (el == null) return;
        el.RenderTransformOrigin = origin;
        ScaleTransform st = Fx.EnsureScale(el);
        AnimateScale(st, scale, ms);
    }

    internal static void IconScale(FrameworkElement icon, double scale, int ms)
    {
        if (ms <= 0) RemoveIconAnim(icon);
        ElementScale(icon, scale, ms, Origin);
    }

    internal static void IconEnter(FrameworkElement icon, double scale, double lift, int ms)
    {
        if (icon == null) return;
        if (lift < 0.0) lift = 0.0;
        // 开发验收钩子：仅用于截图峰值（默认零行为）
        if (Environment.GetEnvironmentVariable("DESKDRAWER_HOVER_DOCK_HOP_HOLD") == "1")
        {
            SetIconState(icon, scale, -lift);
            return;
        }
        int dur = HopDur(ms);
        if (dur <= 0) { SetIconState(icon, scale, -lift); return; }
        StartIconEnter(icon, scale, lift, dur);
    }

    internal static void IconExit(FrameworkElement icon, int ms)
    {
        StartIconExit(icon, ms);
    }

    internal static void IconHop(FrameworkElement icon, double scale, int ms)
    {
        IconHop(icon, scale, ms, ViewCard);
    }

    internal static void IconHop(FrameworkElement icon, double scale, int ms, int view)
    {
        IconEnter(icon, scale, LiftForView(view, 2), ms);
    }

    internal static void LandHop(FrameworkElement icon, int ms)
    {
        if (icon == null) return;
        TranslateTransform tt = Fx.EnsureTranslate(icon);
        int dur = Fx.Dur(ms <= 0 ? 0 : ms);
        if (dur <= 0)
        {
            RemoveIconAnim(icon);
            tt.BeginAnimation(TranslateTransform.YProperty, null);
            tt.Y = 0.0;
            return;
        }
        // v291b: 轻轻退场——捕获当前实际 Y（可能停在半空），平滑回落，不硬切
        double curY = tt.Y;
        if (double.IsNaN(curY) || double.IsInfinity(curY)) curY = 0.0;
        DoubleAnimation a = new DoubleAnimation(curY, 0.0, TimeSpan.FromMilliseconds(dur));
        a.EasingFunction = EaseInOutEase();
        a.FillBehavior = FillBehavior.HoldEnd;
        tt.BeginAnimation(TranslateTransform.YProperty, a);
    }

    internal static TranslateTransform FindTranslate(FrameworkElement el)
    {
        if (el == null || el.RenderTransform == null) return null;
        TransformGroup g = el.RenderTransform as TransformGroup;
        if (g != null)
        {
            for (int i = 0; i < g.Children.Count; i++)
            {
                TranslateTransform t = g.Children[i] as TranslateTransform;
                if (t != null) return t;
            }
            return null;
        }
        return el.RenderTransform as TranslateTransform;
    }

    // v235: 列表行悬停皮肤——CardBuildController 造行时挂 Action<int,double>（档位 0/1/2 + 进度 p 0..1）；
    // 进度由 RowAnimTick 按帧同步缓入缓出推进，行内不带 RenderTransform/Effect
    internal static readonly DependencyProperty RowSkinProperty =
        DependencyProperty.RegisterAttached("RowSkin", typeof(Action<int, double>), typeof(HoverDockController), new PropertyMetadata(null));
    internal static readonly DependencyProperty RowSkinLevelProperty =
        DependencyProperty.RegisterAttached("RowSkinLevel", typeof(int), typeof(HoverDockController), new PropertyMetadata(0));
    internal static readonly DependencyProperty RowSkinModeProperty =
        DependencyProperty.RegisterAttached("RowSkinMode", typeof(int), typeof(HoverDockController), new PropertyMetadata(0));
    internal static readonly DependencyProperty RowSkinProgressProperty =
        DependencyProperty.RegisterAttached("RowSkinProgress", typeof(double), typeof(HoverDockController), new PropertyMetadata(0.0));

    internal static void SetRowSkin(FrameworkElement card, Action<int, double> skin)
    {
        if (card == null) return;
        card.SetValue(RowSkinProperty, skin);
    }

    static Action<int, double> GetRowSkin(FrameworkElement card)
    {
        return card == null ? null : card.GetValue(RowSkinProperty) as Action<int, double>;
    }

    internal static int RowSkinLevelOf(FrameworkElement card)
    {
        if (card == null) return 0;
        object v = card.GetValue(RowSkinLevelProperty);
        return (v is int) ? (int)v : 0;
    }

    internal static int RowSkinModeOf(FrameworkElement card)
    {
        if (card == null) return 0;
        object v = card.GetValue(RowSkinModeProperty);
        return (v is int) ? (int)v : 0;
    }

    internal static double RowSkinProgressOf(FrameworkElement card)
    {
        if (card == null) return 0.0;
        object v = card.GetValue(RowSkinProgressProperty);
        return (v is double) ? ClampP((double)v) : 0.0;
    }

    internal static void ApplyRowSkinAt(FrameworkElement card, int mode, double progress)
    {
        if (card == null) return;
        int v = mode <= 0 ? 0 : Settings.NormalizeHoverScale(mode);
        double p = v == 0 ? 0.0 : ClampP(progress);
        Action<int, double> skin = GetRowSkin(card);
        if (skin != null)
        {
            try { skin(v, p); } catch (Exception __ex) { Log.Swallow(__ex); }
        }
        card.SetValue(RowSkinModeProperty, v);
        card.SetValue(RowSkinProgressProperty, p);
        card.SetValue(RowSkinLevelProperty, p > 0.0005 ? v : 0);
    }

    internal static void ApplyRowSkin(FrameworkElement card, int level)
    {
        if (card == null) return;
        int v = level <= 0 ? 0 : Settings.NormalizeHoverScale(level);
        ApplyRowSkinAt(card, v, v == 0 ? 0.0 : 1.0);
    }

    // v235: 指针光晕抑制（列表行悬停时淡出光晕，避免浅色主题上文字像发虚；鼠标移开列表行即恢复）
    void SetHaloSuppress(bool on)
    {
        if (_haloOn == on) return;
        _haloOn = on;
        try { _h.HoverRowHalo(on); } catch (Exception __ex) { Log.Swallow(__ex); }
    }

    void SetRowHalo(FrameworkElement card, bool on)
    {
        if (on) { _haloCard = card; SetHaloSuppress(true); }
        else if (ReferenceEquals(_haloCard, card)) { _haloCard = null; SetHaloSuppress(false); }
    }

    void ClearHalo()
    {
        _haloCard = null;
        SetHaloSuppress(false);
    }

    // v237: 帧同步行悬停动画——由 CompositionTarget.Rendering 每渲染帧推一次进度（不再用 15ms Background 级 DispatcherTimer）；
    // 进度基于 Stopwatch 高精度时间；200ms 看门狗仅在窗口不可见、没有 Rendering 事件时兜底把动画走完。
    void EnsureRowLoop()
    {
        if (!_rowRenderingHooked)
        {
            CompositionTarget.Rendering += OnRowRendering;
            _rowRenderingHooked = true;
        }
        if (_rowWatchdog == null)
        {
            _rowWatchdog = new DispatcherTimer(DispatcherPriority.Background);
            _rowWatchdog.Interval = TimeSpan.FromMilliseconds(200);
            _rowWatchdog.Tick += delegate { RowAnimTick(); };
        }
        if (!_rowWatchdog.IsEnabled) _rowWatchdog.Start();
    }

    void StopRowLoop()
    {
        if (_rowRenderingHooked)
        {
            CompositionTarget.Rendering -= OnRowRendering;
            _rowRenderingHooked = false;
        }
        if (_rowWatchdog != null && _rowWatchdog.IsEnabled) _rowWatchdog.Stop();
    }

    void OnRowRendering(object sender, EventArgs e)
    {
        if (_rowAnims.Count > 0) RowAnimTick();
    }

    void RemoveRowAnim(FrameworkElement card)
    {
        for (int i = _rowAnims.Count - 1; i >= 0; i--)
            if (ReferenceEquals(_rowAnims[i].Card, card)) _rowAnims.RemoveAt(i);
    }

    void StartRowAnim(FrameworkElement card, int mode, double from, double to, int ms)
    {
        if (card == null) return;
        int v = Settings.NormalizeHoverScale(mode);
        double f = Clamp01(from);
        double t = Clamp01(to);
        if (v == 0) t = 0.0;
        RemoveRowAnim(card);
        int dur = Fx.Dur(ms);
        if (dur <= 0 || Math.Abs(t - f) < 0.0005)
        {
            ApplyRowSkinAt(card, v, t);
            if (_rowAnims.Count == 0) StopRowLoop();
            return;
        }
        ApplyRowSkinAt(card, v, f);
        RowAnim a = new RowAnim();
        a.Card = card; a.Mode = v; a.From = f; a.To = t; a.StartMs = RowClock.Elapsed.TotalMilliseconds; a.DurationMs = dur;
        _rowAnims.Add(a);
        EnsureRowLoop();
    }

    void RowAnimTick()
    {
        if (_rowAnims.Count == 0) { StopRowLoop(); return; }
        double now = RowClock.Elapsed.TotalMilliseconds;
        for (int i = _rowAnims.Count - 1; i >= 0; i--)
        {
            RowAnim a = _rowAnims[i];
            FrameworkElement card = a.Card;
            if (card == null) { _rowAnims.RemoveAt(i); continue; }
            double raw = (now - a.StartMs) / a.DurationMs;
            if (raw <= 0.0) continue;
            if (raw >= 1.0)
            {
                _rowAnims.RemoveAt(i);
                ApplyRowSkinAt(card, a.Mode, a.To);
            }
            else
            {
                // v290: 入场缓出（不再过冲回弹），退场缓入缓出
                double e = RowAnimEase(a.To > a.From, raw);
                double p = a.From + (a.To - a.From) * e;
                ApplyRowSkinAt(card, a.Mode, p);
            }
        }
        if (_rowAnims.Count == 0) StopRowLoop();
    }

    void ClearRowAnims()
    {
        StopRowLoop();
        if (_rowAnims.Count == 0) return;
        RowAnim[] arr = _rowAnims.ToArray();
        _rowAnims.Clear();
        for (int i = 0; i < arr.Length; i++)
        {
            RowAnim a = arr[i];
            if (a.Card != null) ApplyRowSkinAt(a.Card, 0, 0.0);
        }
    }

    // ── v272: Dock 式弹性避让（目标放大/上浮，邻项联动让位） ──────────────
    internal static double DockShiftOf(int hoverScale, int dist)
    {
        // 1.2.0: 仅第 3 档经典 Dock 使用；邻项按距离让位 10 / 4 / 1.5 DIP
        int v = Settings.NormalizeHoverScale(hoverScale);
        if (v != 3 || dist <= 0) return 0.0;
        if (dist == 1) return DockShift1;
        if (dist == 2) return DockShift2;
        return DockShift3;
    }

    internal static double DockLiftOf(int hoverScale)
    {
        int v = Settings.NormalizeHoverScale(hoverScale);
        return v == 3 ? DockLift : 0.0;
    }

    internal static double RowPushOf(bool twoLine, int hoverScale)
    {
        int v = Settings.NormalizeHoverScale(hoverScale);
        if (v != 3) return 0.0;
        double baseH = twoLine ? 66.0 : 44.0;
        return (RowHeightOf(twoLine, 3) - baseH) * 0.5;
    }

    static Panel FindDockPanel(FrameworkElement el)
    {
        DependencyObject p = null;
        try { p = VisualTreeHelper.GetParent(el); } catch (Exception) { return null; }
        for (int i = 0; i < 4 && p != null; i++)
        {
            Panel pan = p as Panel;
            if (pan != null) return pan;
            p = VisualTreeHelper.GetParent(p);
        }
        return null;
    }

    static TranslateTransform EnsureDockTransform(FrameworkElement el)
    {
        if (el == null) return null;
        TranslateTransform tt = el.RenderTransform as TranslateTransform;
        if (tt != null) return tt;
        if (el.RenderTransform == null || el.RenderTransform.Value.IsIdentity)
        {
            tt = new TranslateTransform();
            el.RenderTransform = tt;
            return tt;
        }
        return null;
    }

    void DockSet(FrameworkElement el, double tx, double ty)
    {
        if (el == null) return;
        DockAnim a;
        if (!_dockAnims.TryGetValue(el, out a))
        {
            if (Math.Abs(tx) < 0.01 && Math.Abs(ty) < 0.01) return;
            TranslateTransform tt = EnsureDockTransform(el);
            if (tt == null) return;
            a = new DockAnim();
            a.El = el; a.T = tt; a.X = tt.X; a.Y = tt.Y; a.VX = 0; a.VY = 0;
            _dockAnims[el] = a;
        }
        a.TX = tx; a.TY = ty;
    }

    internal static double CardLiftOf(int hoverScale) { return 0.0; }

    static void IconLift(FrameworkElement icon, double lift, int ms)
    {
        if (icon == null) return;
        TranslateTransform tt = Fx.EnsureTranslate(icon);
        double to = -lift;
        int dur = Fx.Dur(ms);
        tt.BeginAnimation(TranslateTransform.XProperty, null);
        if (dur <= 0)
        {
            tt.BeginAnimation(TranslateTransform.YProperty, null);
            tt.Y = to;
            return;
        }
        CubicEase ease = new CubicEase();
        ease.EasingMode = EasingMode.EaseOut;
        DoubleAnimation a = new DoubleAnimation(to, new Duration(TimeSpan.FromMilliseconds(dur)));
        a.EasingFunction = ease;
        a.FillBehavior = FillBehavior.HoldEnd;
        tt.BeginAnimation(TranslateTransform.YProperty, a);
    }

    void DockPlan(FrameworkElement card, int view, int scIdx)
    {
        Panel pan = FindDockPanel(card);
        if (pan == null || card == null) return;
        Rect targetSlot;
        if (!Slot(card, out targetSlot)) return;
        bool row = view == ViewRow;
        if (row)
        {
            bool twoLine = targetSlot.Height >= 84.0;
            double push = RowPushOf(twoLine, scIdx);
            int n = pan.Children.Count;
            for (int i = 0; i < n; i++)
            {
                FrameworkElement fe = pan.Children[i] as FrameworkElement;
                if (fe == null) continue;
                if (ReferenceEquals(fe, card)) { DockSet(fe, 0, 0); continue; }
                Rect sl;
                if (!Slot(fe, out sl)) continue;
                if (sl.Top < targetSlot.Top - 2.0) DockSet(fe, 0, -push);
                else if (sl.Top > targetSlot.Top + 2.0) DockSet(fe, 0, push);
                else DockSet(fe, 0, 0);
            }
        }
        else
        {
            List<FrameworkElement> peers = new List<FrameworkElement>();
            int n = pan.Children.Count;
            double tol = Math.Max(10.0, targetSlot.Height * 0.45);
            for (int i = 0; i < n; i++)
            {
                FrameworkElement fe = pan.Children[i] as FrameworkElement;
                if (fe == null) continue;
                Rect sl;
                if (!Slot(fe, out sl)) continue;
                if (Math.Abs(sl.Top - targetSlot.Top) <= tol) peers.Add(fe);
            }
            int ti = peers.IndexOf(card);
            if (ti < 0) return;
            for (int i = 0; i < peers.Count; i++)
            {
                FrameworkElement fe = peers[i];
                if (i == ti) { DockSet(fe, 0, 0); continue; }
                double sh = DockShiftOf(scIdx, Math.Abs(i - ti));
                DockSet(fe, i < ti ? -sh : sh, 0);
            }
            DockSet(card, 0, 0);
        }
        EnsureDockLoop();
    }

    void EnsureDockLoop()
    {
        if (!_dockHooked)
        {
            CompositionTarget.Rendering += OnDockRendering;
            _dockHooked = true;
            _dockLastSec = -1.0;
        }
    }

    void StopDockLoop()
    {
        if (_dockHooked)
        {
            CompositionTarget.Rendering -= OnDockRendering;
            _dockHooked = false;
        }
        _dockLastSec = -1.0;
    }

    void OnDockRendering(object sender, EventArgs e)
    {
        if (_dockAnims.Count == 0) { StopDockLoop(); return; }
        double now = DockClock.Elapsed.TotalSeconds;
        double dt = _dockLastSec < 0 ? 0.016 : now - _dockLastSec;
        _dockLastSec = now;
        DockTick(dt);
    }

    void DockTick(double dt)
    {
        if (dt <= 0) return;
        if (dt > 0.033) dt = 0.033;
        const double k = 320.0;
        const double c = 21.0;
        List<FrameworkElement> done = null;
        foreach (KeyValuePair<FrameworkElement, DockAnim> kv in _dockAnims)
        {
            DockAnim a = kv.Value;
            if (a == null || a.T == null) continue;
            StepDock(a, ref a.X, ref a.VX, a.TX, k, c, dt);
            StepDock(a, ref a.Y, ref a.VY, a.TY, k, c, dt);
            a.T.X = a.X; a.T.Y = a.Y;
            if (Math.Abs(a.X - a.TX) < 0.04 && Math.Abs(a.Y - a.TY) < 0.04 && Math.Abs(a.VX) < 0.6 && Math.Abs(a.VY) < 0.6)
            {
                a.X = a.TX; a.Y = a.TY; a.VX = 0; a.VY = 0;
                a.T.X = a.X; a.T.Y = a.Y;
                if (Math.Abs(a.TX) < 0.01 && Math.Abs(a.TY) < 0.01)
                {
                    if (done == null) done = new List<FrameworkElement>();
                    done.Add(kv.Key);
                }
            }
        }
        if (done != null)
            for (int i = 0; i < done.Count; i++) _dockAnims.Remove(done[i]);
        if (_dockAnims.Count == 0) StopDockLoop();
    }

    static void StepDock(DockAnim a, ref double x, ref double v, double target, double k, double c, double dt)
    {
        double acc = -k * (x - target) - c * v;
        v += acc * dt;
        x += v * dt;
    }

    void DockReset(bool animate)
    {
        if (_dockAnims.Count == 0) { if (!animate) StopDockLoop(); return; }
        if (!animate)
        {
            StopDockLoop();
            foreach (KeyValuePair<FrameworkElement, DockAnim> kv in _dockAnims)
            {
                DockAnim a = kv.Value;
                if (a != null && a.T != null) { a.T.X = 0; a.T.Y = 0; }
            }
            _dockAnims.Clear();
            return;
        }
        foreach (KeyValuePair<FrameworkElement, DockAnim> kv in _dockAnims)
        {
            DockAnim a = kv.Value;
            if (a != null) { a.TX = 0; a.TY = 0; }
        }
        EnsureDockLoop();
    }

    void DockClear(FrameworkElement fe)
    {
        if (fe == null) return;
        DockAnim a;
        if (_dockAnims.TryGetValue(fe, out a))
        {
            if (a != null && a.T != null) { a.T.X = 0; a.T.Y = 0; }
            _dockAnims.Remove(fe);
        }
        TranslateTransform tt = fe.RenderTransform as TranslateTransform;
        if (tt != null) { tt.X = 0; tt.Y = 0; }
    }

    internal static ScaleTransform FindScale(FrameworkElement el)
    {
        if (el == null) return null;
        Transform t = el.RenderTransform;
        ScaleTransform s = t as ScaleTransform;
        if (s != null) return s;
        TransformGroup g = t as TransformGroup;
        if (g != null)
            for (int i = 0; i < g.Children.Count; i++)
            {
                s = g.Children[i] as ScaleTransform;
                if (s != null) return s;
            }
        return null;
    }

    // 悬停目标打标：demo/验收用 FindTarget 取真实目标（列表缩略图行是 34px 圆角格 Border，而不是隐藏的 Image）
    internal static readonly DependencyProperty TargetProperty =
        DependencyProperty.RegisterAttached("HoverDockTarget", typeof(bool), typeof(HoverDockController), new PropertyMetadata(false));

    static void MarkTarget(FrameworkElement target)
    {
        if (target == null) return;
        try { target.SetValue(TargetProperty, true); } catch (Exception __ex) { Log.Swallow(__ex); }
    }

    // 列表行悬停目标解析（静态可测）：缩略图行放大 34px 圆角格，其余行放大行内图标 Image
    internal static FrameworkElement RowTarget(bool rowThumb, FrameworkElement img, FrameworkElement cell)
    {
        return rowThumb && cell != null ? cell : img;
    }

    // 所有视图都启用悬停放大（0 网格 / 1 单行 / 2 双行 / 3 紧凑）
    internal static bool EnabledForMode(int mode)
    {
        return mode >= 0 && mode <= 3;
    }

    internal static FrameworkElement FindTarget(DependencyObject root)
    {
        if (root == null) return null;
        FrameworkElement fe = root as FrameworkElement;
        if (fe != null)
        {
            object v = fe.GetValue(TargetProperty);
            if (v is bool && (bool)v) return fe;
        }
        int n = 0;
        try { n = VisualTreeHelper.GetChildrenCount(root); } catch (Exception) { return null; }
        for (int i = 0; i < n; i++)
        {
            FrameworkElement r = FindTarget(VisualTreeHelper.GetChild(root, i));
            if (r != null) return r;
        }
        return null;
    }

    // ── 挂接 ──────────────────────────────────────────────────────────
    // view=0 抽屉网格/紧凑卡片；view=1 工作台瓦片；view=2 单行/双行列表行（v234 布局级皮肤）
    internal void Attach(FrameworkElement card, FrameworkElement icon, int view)
    {
        if (card == null) return;
        MarkTarget(icon);
        card.MouseEnter += delegate
        {
            if (view == ViewRow) SetRowHalo(card, true);
            RequestEnter(card, icon, view);
        };
        card.MouseMove += delegate
        {
            _lastPointerMoveMs = _pointerClock.Elapsed.TotalMilliseconds;
        };
        card.MouseLeave += delegate
        {
            CancelPending();
            if (view == ViewRow) SetRowHalo(card, false);
            Leave(card);
        };
    }

    void EnsureDwellTimer()
    {
        if (_dwellTimer != null) return;
        _dwellTimer = new DispatcherTimer();
        _dwellTimer.Tick += DwellTick;
    }

    void CancelPending()
    {
        if (_dwellTimer != null) _dwellTimer.Stop();
        _pendingCard = null;
        _pendingIcon = null;
        _pendingView = 0;
    }

    // v292: 指针进入先等停稳（≥DwellMs 且已静止 ≥SettleQuietMs），快扫经过不触发任何动画
    void RequestEnter(FrameworkElement card, FrameworkElement icon, int view)
    {
        if (card == null) return;
        if (_h.HoverBlocked(view)) return;
        int mode = SettingsValue();
        if (mode == 1)
        {
            if (_card != null) ResetVisual(true);
            return;
        }
        if (mode == 3)
        {
            // 1.2.0: 经典 Dock 档悬停即触发，不等停稳
            if (ReferenceEquals(card, _card)) { CancelPending(); return; }
            CancelPending();
            if (_card != null) ResetVisual(true);
            Enter(card, icon, view);
            return;
        }
        if (ReferenceEquals(card, _card)) { CancelPending(); return; }
        CancelPending();
        _pendingCard = card;
        _pendingIcon = icon;
        _pendingView = view;
        double now = _pointerClock.Elapsed.TotalMilliseconds;
        _dwellStartMs = now;
        _lastPointerMoveMs = now;
        EnsureDwellTimer();
        _dwellTimer.Interval = TimeSpan.FromMilliseconds(DwellMs);
        _dwellTimer.Start();
    }

    void DwellTick(object sender, EventArgs e)
    {
        if (_pendingCard == null) { if (_dwellTimer != null) _dwellTimer.Stop(); return; }
        double now = _pointerClock.Elapsed.TotalMilliseconds;
        if (!DwellReady(now - _dwellStartMs, now - _lastPointerMoveMs))
        {
            double wait = DwellMs - (now - _dwellStartMs);
            double quietWait = SettleQuietMs - (now - _lastPointerMoveMs);
            if (quietWait > wait) wait = quietWait;
            if (wait < 20.0) wait = 20.0;
            if (_dwellTimer != null) _dwellTimer.Interval = TimeSpan.FromMilliseconds(wait);
            return;
        }
        FrameworkElement card = _pendingCard;
        FrameworkElement icon = _pendingIcon;
        int view = _pendingView;
        CancelPending();
        if (_h.HoverBlocked(view) || SettingsValue() != 2) return;
        try { if (!card.IsMouseOver) return; } catch (Exception __ex) { Log.Swallow(__ex); return; }
        Enter(card, icon, view);
    }

    static FrameworkElement FindIcon(DependencyObject root)
    {
        if (root == null) return null;
        int n = 0;
        try { n = VisualTreeHelper.GetChildrenCount(root); } catch (Exception) { return null; }
        for (int i = 0; i < n; i++)
        {
            DependencyObject ch = VisualTreeHelper.GetChild(root, i);
            Image im = ch as Image;
            if (im != null) return im;
            FrameworkElement r = FindIcon(ch);
            if (r != null) return r;
        }
        return null;
    }

    static bool Slot(FrameworkElement el, out Rect slot)
    {
        slot = Rect.Empty;
        if (el == null) return false;
        try { slot = LayoutInformation.GetLayoutSlot(el); }
        catch (Exception) { return false; }
        return slot.Width > 1.0 && slot.Height > 1.0;
    }

    void Enter(FrameworkElement card, FrameworkElement icon, int view)
    {
        if (card == null) return;
        if (ReferenceEquals(card, _card)) return;
        if (_h.HoverBlocked(view)) return;
        int scIdx = SettingsValue();
        if (scIdx == 1)
        {
            if (_card != null) ResetVisual(true);
            return;
        }
        if (_card != null) ResetVisual(true);   // v292: 换项时旧项从当前值回落，新项仍需停稳后才轻抬
        Activate(card, icon, view);
    }

    void Activate(FrameworkElement card, FrameworkElement icon, int view)
    {
        int scIdx = SettingsValue();
        if (card == null || scIdx == 1) { ResetVisual(false); return; }
        _card = card;
        _icon = icon;
        _view = view;
        _mode = scIdx;
        _key = card.Tag as string;
        if (scIdx == 3)
        {
            if (view == ViewRow)
            {
                // 经典 Dock：单双行整行布局微涨 1.16×，上下邻行让位
                _scale = RowScale;
                StartRowAnim(card, scIdx, RowSkinProgressOf(card), 1.0, RowInMs);
            }
            else
            {
                _scale = DockScale;
                IconEnter(icon, DockScale, DockLift, DockInMs);
                DockPlan(card, view, scIdx);
            }
            if (view == ViewRow) DockPlan(card, view, scIdx);
        }
        else
        {
            // 第 2 档：停稳后只轻抬图标 1.10× / 4 DIP（不铺底色、不放大行布局、不推挤邻项）
            _scale = Scale;
            if (RowSkinModeOf(card) != 0 || RowSkinProgressOf(card) > 0.0005)
            {
                RemoveRowAnim(card);
                ApplyRowSkinAt(card, 0, 0.0);
            }
            IconEnter(icon, Scale, LiftStd, LiftInMs);
        }
        try { Panel.SetZIndex(card, 10); } catch (Exception __ex) { Log.Swallow(__ex); }
    }

    void Leave(FrameworkElement card)
    {
        if (card == null || !ReferenceEquals(card, _card)) return;
        ResetVisual(true);   // 移出/切换：缓出还原
    }

    void ResetVisual(bool animate)
    {
        FrameworkElement card = _card;
        FrameworkElement icon = _icon;
        int view = _view;
        int mode = _mode;
        int ms = animate ? (mode == 3 ? (view == ViewRow ? RowOutMs : DockOutMs) : OutMs) : 0;
        DockReset(true);
        if (mode == 3 && view == ViewRow && card != null)
        {
            double pr = RowSkinProgressOf(card);
            int skinMode = RowSkinModeOf(card);
            if (skinMode == 0) skinMode = 3;
            RemoveRowAnim(card);
            if (animate && Fx.Dur(ms) > 0 && pr > 0.0005) StartRowAnim(card, skinMode, pr, 0.0, ms);
            else ApplyRowSkinAt(card, 0, 0.0);
        }
        else if (view == ViewRow && card != null && RowSkinProgressOf(card) > 0.0005)
        {
            RemoveRowAnim(card);
            ApplyRowSkinAt(card, 0, 0.0);
        }
        if (icon != null && !(mode == 3 && view == ViewRow))
        {
            StartIconExit(icon, ms);
        }
        if (card != null)
        {
            try { Panel.SetZIndex(card, 0); } catch (Exception __ex) { Log.Swallow(__ex); }
        }
        _card = null;
        _icon = null;
        _key = null;
        _view = 0;
        _mode = 0;
        _scale = Scale;
    }

    // 拖拽/框选/重命名/打开菜单/重建/切页/覆盖层出现时调用：立即取消悬停放大（不动画）
    internal void Cancel(bool log)
    {
        CancelPending();
        ClearHalo();
        bool had = _card != null;
        string k = _key;
        int v = _view;
        if (had) ResetVisual(false);
        DockReset(false);
        ClearRowAnims();
        ClearIconAnims();
        if (log && had) Log.Write("hover dock cancel view=" + v + " key=" + k);
    }

    // 设置中心切换「悬停放大」或关闭时调用——清掉当前悬停状态并立即还原布局/图标
    internal void OnSettingChanged()
    {
        CancelPending();
        ClearHalo();
        bool had = _card != null;
        string k = _key;
        if (had) ResetVisual(false);
        DockReset(false);
        ClearRowAnims();
        ClearIconAnims();
        if (had) Log.Write("hover dock reset (setting) key=" + k);
    }

    // CardPanel 回收：被回收的卡片可能是悬停项或仍在动画中，立即清掉其皮肤进度，避免复用到新条目时残留缩放
    internal void OnRecycle(FrameworkElement fe)
    {
        if (fe == null) return;
        if (ReferenceEquals(_pendingCard, fe)) CancelPending();
        if (ReferenceEquals(_haloCard, fe)) ClearHalo();
        DockClear(fe);
        RemoveRowAnim(fe);
        if (ReferenceEquals(fe, _card))
        {
            if (_view == ViewRow) ClearHalo();
            ResetVisual(false);
            return;
        }
        if (RowSkinProgressOf(fe) > 0.0005 || RowSkinModeOf(fe) != 0)
        {
            ApplyRowSkinAt(fe, 0, 0.0);
            try { Panel.SetZIndex(fe, 0); } catch (Exception __ex) { Log.Swallow(__ex); }
        }
    }

    // v248: 基准套件用（BenchSuite）：直接走真实 Enter/Leave 路径
    internal void BenchHover(FrameworkElement card, int view)
    {
        if (card == null) return;
        Enter(card, FindTarget(card), view);
    }

    // ── 自检探针（selftest 调用；不依赖可视树/动画时钟） ─────────────────
    // v132: 只验证放大与还原；siblingShift 恒 0（不再有邻项位移实现）
    internal static void Probe(out double iconScale, out double backScale, out double siblingShift)
    {
        Border host = new Border();
        Image icon = new Image();
        host.Child = icon;
        IconScale(icon, Scale, 0);
        ScaleTransform st = FindScale(icon);
        iconScale = st == null ? 0.0 : st.ScaleX;
        IconScale(icon, 1.0, 0);
        backScale = st == null ? 0.0 : st.ScaleX;
        siblingShift = DockShiftOf(2, 1);
    }

    // v272: 设置 → 实际生效值（图标倍率 + 相邻卡片让位量）（自检/验收）：放大关闭=1.0；位移永远 0（挤压邻项已删除）
    internal static void PlanProbe(int hoverScale, out double iconScale, out double shift)
    {
        int v = Settings.NormalizeHoverScale(hoverScale);
        iconScale = ScaleOf(v);
        shift = DockShiftOf(v, 1);
    }

    // v132: 按视图算生效计划——放大档位对网格/单行/双行/紧凑/工作台全部生效；位移恒 0
    internal static void ViewPlanProbe(int view, int hoverScale, out double iconScale, out double shift)
    {
        // 1.2.0: 第 3 档恢复经典 Dock——网格/工作台 1.26/紧凑 1.26，列表行走整行 1.16；第 2 档停稳轻抬 1.10
        int v = Settings.NormalizeHoverScale(hoverScale);
        bool row = view == ViewRow;
        iconScale = v == 3 && row ? RowScale : ScaleForView(view, v);
        shift = v == 3 ? (row ? RowPushOf(false, v) : DockShiftOf(v, 1)) : 0.0;
    }

    // v118: 列表行目标解析 + 放大/还原 + 全部视图启用（自检探针）
    internal static void RowTargetProbe(out bool thumbUsesCell, out bool iconUsesImg, out double thumbScale, out double thumbBack, out bool allModes)
    {
        Image img = new Image();
        Border cell = new Border();
        FrameworkElement t1 = RowTarget(true, img, cell);
        FrameworkElement t2 = RowTarget(false, img, cell);
        thumbUsesCell = ReferenceEquals(t1, cell);
        iconUsesImg = ReferenceEquals(t2, img);
        IconScale(t1, Scale, 0);
        ScaleTransform st = FindScale(t1);
        thumbScale = st == null ? 0.0 : st.ScaleX;
        IconScale(t1, 1.0, 0);
        thumbBack = st == null ? 0.0 : st.ScaleX;
        allModes = EnabledForMode(0) && EnabledForMode(1) && EnabledForMode(2) && EnabledForMode(3);
    }

    // v234: 列表行布局放大探针——卡片不带 RenderTransform/Effect，皮肤委托按档改真布局并可还原
    internal static void RowLayoutProbe(out bool transformUnset, out bool effectUnset, out bool skinApplied, out int resetLevel, out double widthStd, out double widthLight, out double fontStd, out double fontLight, out double iconStd, out double iconLight)
    {
        Border card = new Border();
        int lastLevel = -1;
        Action<int, double> skin = delegate(int lv, double p)
        {
            lastLevel = lv;
            card.Width = RowWidthOf(lv);
            double h = RowHeightOf(false, lv);
            card.Height = h;
            double vm = (RowSingleSlotH - h) / 2.0;
            card.Margin = new Thickness(2, vm, 2, vm);
        };
        SetRowSkin(card, skin);
        ApplyRowSkin(card, 3);
        double w3 = card.Width;
        double h3 = card.Height;
        ApplyRowSkin(card, 2);
        double w2 = card.Width;
        ApplyRowSkin(card, 0);
        resetLevel = lastLevel;
        transformUnset = FindScale(card) == null && h3 > 44.0 && card.Height < h3;
        effectUnset = card.Effect == null;
        skinApplied = w3 > w2 && w2 <= RowBaseWidth + 0.01 && resetLevel == 0 && RowSkinLevelOf(card) == 0;
        widthStd = RowWidthOf(3);
        widthLight = RowWidthOf(2);
        fontStd = RowFontNameOf(3);
        fontLight = RowFontNameOf(2);
        iconStd = RowIconSizeOf(3);
        iconLight = RowIconSizeOf(2);
    }

    // v235: 平滑布局放大探针——半程进度值（线性插值在 0.5 处：宽 391.4 / 字号 12.375 / 图标 23 / 列 46 / 高 46）
    internal static void RowSmoothProbe(out double midWidth, out double midFont, out double midIcon, out double midCol, out double midHeight, out double easedHalf)
    {
        Border card = new Border();
        Action<int, double> skin = delegate(int lv, double p)
        {
            card.Width = RowWidthAt(lv, p);
            double h = RowHeightAt(false, lv, p);
            card.Height = h;
            double vm = (RowSingleSlotH - h) / 2.0;
            card.Margin = new Thickness(2, Math.Max(0.0, vm), 2, Math.Max(0.0, vm));
        };
        SetRowSkin(card, skin);
        ApplyRowSkinAt(card, 3, 0.5);
        midWidth = card.Width;
        midHeight = card.Height;
        midFont = RowFontNameAt(3, 0.5);
        midIcon = RowIconSizeAt(3, 0.5);
        midCol = RowIconColAt(3, 0.5);
        easedHalf = EaseOut(0.5);
        ApplyRowSkinAt(card, 0, 0.0);
    }

    // v132: 取消/设置关闭共用还原路径——图标回 1.0（自检探针）
    internal static void CancelProbe(out double iconAfter)
    {
        Image icon = new Image();
        IconScale(icon, Scale, 0);
        IconScale(icon, 1.0, 0);
        ScaleTransform st = FindScale(icon);
        iconAfter = st == null ? 0.0 : st.ScaleX;
    }

    // ── 渲染/数值演示钩子（仅 DESKDRAWER_HOVER_DOCK_DEMO=grid|compact|row1|row2|rowthumb1|rowthumb2|wb 时由 DeskApp.Start 调起） ──
    DispatcherTimer _demoTimer;
    int _demoStep;
    int _demoPhase;
    int _demoWait;
    int _demoOpenedAt;
    string _demoMode;
    string _demoOut;
    FrameworkElement _demoCard;
    FrameworkElement _demoIcon;
    int _demoView = -1;       // 演示强制视图（0 网格 / 1 单行 / 2 双行 / 3 紧凑；-1 不强制）
    int _demoViewCode = 0;    // HoverDock 视图码（0 卡片 / 1 工作台 / 2 列表行 / 3 紧凑）
    bool _demoTabTried;
    bool _demoViewApplied;

    internal void StartDemo(string mode)
    {
        string m = (mode ?? "").Trim().ToLowerInvariant();
        _demoView = -1;
        _demoViewCode = ViewCard;
        if (m == "wb") { _demoMode = "wb"; _demoViewCode = ViewWb; }
        else if (m == "compact") { _demoMode = "compact"; _demoView = 3; _demoViewCode = ViewCompact; }
        else if (m == "row1") { _demoMode = "row1"; _demoView = 1; _demoViewCode = ViewRow; }
        else if (m == "row2") { _demoMode = "row2"; _demoView = 2; _demoViewCode = ViewRow; }
        else if (m == "rowthumb" || m == "rowthumb1") { _demoMode = "rowthumb1"; _demoView = 1; _demoViewCode = ViewRow; }
        else if (m == "rowthumb2") { _demoMode = "rowthumb2"; _demoView = 2; _demoViewCode = ViewRow; }
        else { _demoMode = "grid"; }
        _demoTabTried = false;
        _demoViewApplied = false;
        _demoOut = Environment.GetEnvironmentVariable("DESKDRAWER_HOVER_DOCK_OUT");
        _demoStep = 0;
        _demoPhase = 0;
        _demoOpenedAt = 0;
        Log.Write("hoverdock demo start mode=" + _demoMode + " view=" + _demoViewCode + " forceView=" + _demoView + " reduced=" + Fx.ReducedMotion + " out=" + (_demoOut ?? ""));
        if (_demoTimer != null) _demoTimer.Stop();
        _demoTimer = new DispatcherTimer();
        _demoTimer.Interval = TimeSpan.FromMilliseconds(250);
        _demoTimer.Tick += DemoTick;
        _demoTimer.Start();
    }

    void DemoFinish()
    {
        if (_demoTimer != null) { _demoTimer.Stop(); _demoTimer = null; }
        if (Environment.GetEnvironmentVariable("DESKDRAWER_HOVER_DOCK_EXIT") == "1")
            _h.HoverWindow.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate
            {
                try { Application.Current.Shutdown(); } catch (Exception) { }
            }));
    }

    void Shot(string path)
    {
        try
        {
            if (string.IsNullOrEmpty(path)) return;
            Window win = _h.HoverWindow;
            win.UpdateLayout();
            int w = Math.Max(1, (int)Math.Round(win.ActualWidth));
            int h = Math.Max(1, (int)Math.Round(win.ActualHeight));
            if (w < 2 || h < 2) { Log.Write("hoverdock shot fail empty"); return; }
            RenderTargetBitmap rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(win);
            PngBitmapEncoder enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            using (FileStream fs = new FileStream(path, FileMode.Create)) enc.Save(fs);
            Log.Write("hoverdock shot -> " + path + " " + w + "x" + h);
        }
        catch (Exception ex) { Log.Write("hoverdock shot fail " + ex.GetType().Name + ": " + ex.Message); }
    }

    string DemoLine(string phase)
    {
        // v292: 所有视图都只动图标本身——读图标缩放与位移
        ScaleTransform st = FindScale(_demoIcon);
        double scx = st == null ? 1.0 : st.ScaleX;
        double scy = st == null ? 1.0 : st.ScaleY;
        TranslateTransform dtt = FindTranslate(_demoIcon);
        double ty = dtt == null ? 0.0 : dtt.Y;
        string k = _demoCard == null ? "" : (_demoCard.Tag as string);
        int hdScale = SettingsValue();
        return "hoverdock demo mode=" + _demoMode + " phase=" + phase + " view=" + _demoViewCode
            + " tab=" + _h.HoverTab + " layout=" + _h.HoverViewMode
            + " key=" + k + " scale=" + scx.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)
            + "/" + scy.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)
            + " lift=" + ty.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)
            + " push=removed dwell=" + DwellMs
            + " reduced=" + Fx.ReducedMotion + " msIn=" + LiftInMs + " msOut=" + OutMs
            + " hoverScale=" + hdScale;
    }

    // 在一组卡片里挑出「中间卡」，返回中间卡（v132: 不再收集邻居位移）
    FrameworkElement PickMid(UIElementCollection kids, out FrameworkElement icon)
    {
        icon = null;
        if (kids == null) return null;
        for (int i = 0; i < kids.Count; i++)
        {
            FrameworkElement m = kids[i] as FrameworkElement;
            if (m == null) continue;
            string tag = m.Tag as string;
            if (string.IsNullOrEmpty(tag)) continue;   // 表头等无 Tag 元素跳过
            Rect ms;
            if (!Slot(m, out ms)) continue;
            FrameworkElement fe = FindIcon(m);
            if (fe == null) continue;
            icon = fe;
            return m;
        }
        return null;
    }

    // v118: 列表行演示挑选——只挑完整落在视口内的行；rowthumb 要求悬停目标是 34px 缩略图格（Border）
    FrameworkElement PickRow(UIElementCollection kids, bool wantThumb, out FrameworkElement target)
    {
        target = null;
        if (kids == null) return null;
        double top = 0, vh = 100000;
        ScrollViewer sv = _h.HoverScroll;
        if (sv != null) { top = sv.VerticalOffset; vh = sv.ViewportHeight; }
        FrameworkElement first = null;
        FrameworkElement firstT = null;
        for (int i = 0; i < kids.Count; i++)
        {
            FrameworkElement m = kids[i] as FrameworkElement;
            if (m == null) continue;
            string tag = m.Tag as string;
            if (string.IsNullOrEmpty(tag)) continue;
            Rect ms;
            if (!Slot(m, out ms)) continue;
            if (ms.Height < 8 || ms.Y < top - 1 || ms.Y + ms.Height > top + vh + 1) continue;
            // v235: row1/row2 演示优先挑真实条目（虚拟项没有真实大小/时间第二行，无法验收双行副行放大）
            if (!wantThumb && (_demoMode == "row1" || _demoMode == "row2"))
            {
                FileItem dfi = _h.FindItemByKey(tag);
                if (dfi == null || dfi.Virtual != null) continue;
            }
            FrameworkElement t = FindTarget(m);
            if (t == null) t = FindIcon(m);
            if (t == null) continue;
            bool isThumbCell = t is Border;
            if (wantThumb)
            {
                if (!isThumbCell) continue;
                target = t;
                return m;
            }
            if (first == null) { first = m; firstT = t; }
            else if (!isThumbCell) { target = t; return m; }
            else if (target == null) { target = t; return m; }
        }
        if (first != null) { target = firstT; return first; }
        return null;
    }

    void DemoTick(object sender, EventArgs e)
    {
        _demoStep++;
        if (_demoStep > 80) { Log.Write("hoverdock demo timeout mode=" + _demoMode + " phase=" + _demoPhase); DemoFinish(); return; }
        try
        {
            _h.HoverGrace(600000);
            if (!_h.HoverIsVisible) return;
            if (_demoPhase == 0)
            {
                FrameworkElement mid = null;
                FrameworkElement icon = null;
                if (_demoMode == "wb")
                {
                    if (!_h.HoverWbOpen)
                    {
                        if (_demoOpenedAt == 0) { _demoOpenedAt = Environment.TickCount; _h.HoverEnterWorkbench(); }
                        else if (unchecked(Environment.TickCount - _demoOpenedAt) > 2500) { _demoOpenedAt = Environment.TickCount; _h.HoverEnterWorkbench(); }
                        return;
                    }
                    if (_demoOpenedAt == 0) _demoOpenedAt = Environment.TickCount;
                    int openFor = unchecked(Environment.TickCount - _demoOpenedAt);
                    if (openFor < 1200) return;
                    Dictionary<string, Border> wbTiles = _h.HoverWbTiles;
                    if (wbTiles == null || wbTiles.Count < 3) return;
                    // 选瓦片最多的那个 WrapPanel（应用区）来演示
                    Dictionary<Panel, List<FrameworkElement>> groups = new Dictionary<Panel, List<FrameworkElement>>();
                    foreach (Border tb in wbTiles.Values)
                    {
                        Panel pp = null;
                        try { pp = VisualTreeHelper.GetParent(tb) as Panel; } catch (Exception) { }
                        if (pp == null) continue;
                        List<FrameworkElement> lst;
                        if (!groups.TryGetValue(pp, out lst)) { lst = new List<FrameworkElement>(); groups[pp] = lst; }
                        lst.Add(tb);
                    }
                    Panel best = null;
                    int bestN = 0;
                    foreach (KeyValuePair<Panel, List<FrameworkElement>> kv in groups)
                        if (kv.Value.Count > bestN) { bestN = kv.Value.Count; best = kv.Key; }
                    if (best == null) return;
                    _h.HoverWindow.UpdateLayout();
                    string want = Environment.GetEnvironmentVariable("DESKDRAWER_HOVER_DOCK_ITEM");
                    if (!string.IsNullOrEmpty(want))
                    {
                        foreach (KeyValuePair<string, Border> kv in wbTiles)
                        {
                            FileItem wi = _h.FindItemByKey(kv.Key);
                            if (wi == null || wi.Name == null || wi.Name.IndexOf(want, StringComparison.OrdinalIgnoreCase) < 0) continue;
                            mid = kv.Value;
                            icon = FindTarget(kv.Value);
                            if (icon == null) icon = FindIcon(kv.Value);
                            break;
                        }
                    }
                    if (mid == null) mid = PickMid(best.Children, out icon);
                    if (mid == null || icon == null) return;
                }
                else
                {
                    if (_demoView >= 0)
                    {
                        if (_demoMode.StartsWith("rowthumb") && _h.HoverTab != 1 && !_demoTabTried)
                        {
                            _demoTabTried = true;
                            _h.HoverSetTab(1);     // 文件页：桌面图片/视频 → 列表缩略图行（只切运行时页签，不写 settings）
                            return;
                        }
                        if (!_demoViewApplied || _h.HoverViewMode != _demoView)
                        {
                            _demoViewApplied = true;
                            _h.HoverApplyDemoView(_demoView);   // 只改运行时视图，用于截图；不写 settings
                            Log.Write("hoverdock demo force layout=" + _demoView + " tab=" + _h.HoverTab);
                            return;
                        }
                    }
                    UIElementCollection kids = _h.HoverWrapChildren;
                    if (kids == null || kids.Count < 1) return;
                    _h.HoverWindow.UpdateLayout();
                    if (_demoViewCode == ViewRow)
                    {
                        mid = PickRow(kids, _demoMode.StartsWith("rowthumb"), out icon);
                        if (mid == null || icon == null) return;
                    }
                    else
                    {
                        string wantG = Environment.GetEnvironmentVariable("DESKDRAWER_HOVER_DOCK_ITEM");
                        if (!string.IsNullOrEmpty(wantG))
                        {
                            foreach (UIElement u in kids)
                            {
                                FrameworkElement fe = u as FrameworkElement;
                                string tg = fe == null ? null : fe.Tag as string;
                                if (string.IsNullOrEmpty(tg) || tg.IndexOf(wantG, StringComparison.OrdinalIgnoreCase) < 0) continue;
                                icon = FindTarget(fe);
                                if (icon == null) icon = FindIcon(fe);
                                if (icon != null) { mid = fe; break; }
                            }
                        }
                        if (mid == null) mid = PickMid(kids, out icon);
                        if (mid == null || icon == null) return;
                    }
                }
                _demoCard = mid;
                _demoIcon = icon;
                if (!string.IsNullOrEmpty(_demoOut)) Shot(_demoOut + "-before.png");
                Activate(mid, icon, _demoViewCode);
                Shot(_demoOut + "-enter0.png");
                _demoPhase = 1;
                _demoWait = Environment.TickCount + LiftInMs + 150;
                return;
            }
            if (_demoPhase == 1)
            {
                if (unchecked(Environment.TickCount - _demoWait) < 0) return;
                Log.Write(DemoLine("in"));
                if (!string.IsNullOrEmpty(_demoOut)) Shot(_demoOut + "-hover.png");
                if (Environment.GetEnvironmentVariable("DESKDRAWER_HOVER_DOCK_HOLD") == "1")
                {
                    Log.Write("hoverdock demo hold mode=" + _demoMode);
                    DemoFinish();
                    return;
                }
                _demoPhase = 2;
                _demoWait = Environment.TickCount + 350;
                return;
            }
            if (_demoPhase == 2)
            {
                if (unchecked(Environment.TickCount - _demoWait) < 0) return;
                Log.Write(DemoLine("stay"));
                // 模拟鼠标移出：走与 Leave 相同的缓出还原路径
                if (_card != null && ReferenceEquals(_card, _demoCard)) Leave(_demoCard);
                else ResetVisual(true);
                _demoPhase = 3;
                _demoWait = Environment.TickCount + 550;
                return;
            }
            if (_demoPhase == 3)
            {
                if (unchecked(Environment.TickCount - _demoWait) < 0) return;
                Log.Write(DemoLine("out"));
                if (!string.IsNullOrEmpty(_demoOut)) Shot(_demoOut + "-after.png");
                Log.Write("hoverdock demo done mode=" + _demoMode);
                _demoPhase = 4;
                DemoFinish();
            }
        }
        catch (Exception ex)
        {
            Log.Write("hoverdock demo fail " + ex.GetType().Name + ": " + ex.Message);
            DemoFinish();
        }
    }
}
