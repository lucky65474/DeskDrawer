/*
 * DeskDrawer v110 —— 统一动效工具（Fx）
 * ---------------------------------------------------------------------------
 * 全应用唯一的时长 / 缓动 / 位移 token 与 WPF 安全的动效助手。
 * 约定：
 *   - 只动 RenderTransform / Opacity（必要时 Effect），绝不每帧改布局属性；
 *   - 任何时长被 Dur() 夹在 [0, MaxDuration=350ms]；
 *   - reduced-motion（DESKDRAWER_MOTION=0 最高优先 / DESKDRAWER_REDUCED=1 / 设置 reduceMotion / 系统关闭动画 / MinAnimate=0）时一律直接跳到终态；
 *   - 动画结束后把属性清成静态终值，不残留 HoldEnd 动画（避免悬停/选中视觉被覆盖）。
 * 纯逻辑（Reduced / Dur / StaggerDelay / LerpRect / AnchorRight / 缓动函数）由 SelfTest 覆盖。
 */
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

static partial class Fx
{
    // ── 时长 token（ms）· v113 P0-A 对齐 visual-motion §3.0 ────────────
    public const int Instant = 0;        // 直接切换
    public const int Micro = 90;         // 微反馈：按下 / 内容壳淡入
    public const int Fast = 140;         // 快速：菜单 / 覆盖层退场
    public const int Base = 180;         // 标准：卡片入场 / 子窗退场
    public const int Med = 220;          // 中：抽屉滑入 / 覆盖层卡片入场
    public const int Slow = 260;         // 慢：主题 crossfade（P0-D）
    public const int Morph = 300;        // morph / 共享元素（P1-1 预留）
    public const int MaxDuration = 350;  // 红线：超过 350ms 即迟钝
    // v239: 标准抽屉开/合柔性节奏（用户 1A 2B）
    public const int DrawerOpen = 260;       // 打开：窗口自右缘滑入（ease-in-out）
    public const int DrawerOpenFade = 180;   // 打开：内容壳淡入（v113: 90）
    public const int DrawerOpenFadeDelay = 30; // 打开：内容淡入稍晚开始
    public const int DrawerOpenCard = 220;   // 打开：首屏卡片入场时长（v113: 180）
    public const int DrawerOpenStagger = 20; // 打开：首屏卡片错峰步长（v113: 14）
    public const int DrawerCloseFade = 120;  // 关闭：内容壳淡出（v113: 80）
    public const int DrawerCloseSlide = 140; // 关闭：内容下滑时长（v113: 110）
    public const double DrawerCloseSlideY = 6.0; // 关闭：内容下滑距离（v113: 4）
    public const int DrawerGlassIn = 160;    // v240: 真玻璃首帧淡入（打开/工作台落定后）
    public const int DrawerGlassOut = 110;   // v240: 进入工作台 morph 前玻璃淡出
    // 语义时长（v113 P0-A）
    public const int CloseDrawer = 180;  // 抽屉关·外壳右移（v239: 160→180）
    public const int CloseOverlay = 160; // 覆盖层卡片退场
    public const int CloseWindow = 180;  // 独立小窗退场
    public const int ScrimIn = 160;      // 遮罩 0→1
    public const int ScrimOut = 120;     // 遮罩 1→0
    public const int ContentOut = 80;    // 旧内容淡出
    public const int ContentIn = 120;    // 新内容淡入
    public const int ContentDelay = 40;  // 新内容延迟
    public const int MenuIn = 140;       // 菜单入场
    public const int MenuOut = 90;       // 菜单退场
    public const int SubIn = 120;        // 子菜单入场
    public const int SubOut = 80;        // 子菜单退场
    public const int Theme = 260;        // 主题 crossfade
    // 旧名兼容别名（v110 调用点不动）
    public const int DurFast = Fast;
    public const int DurBase = Base;
    public const int DurMed = Med;
    public const int DurSlow = Slow;
    public const int DurOverlayIn = Med;
    public const int DurOverlayOut = CloseOverlay;

    // ── 节奏 token ─────────────────────────────────────────────────────
    public const int StaggerMs = 14;      // 卡片错峰步长（前 5 卡/行，累计 30–140）
    public const int StaggerMax = 140;    // 错峰总延迟上限
    public const int StaggerRow = 12;     // 列表 8 行，累计 0–96
    public const int StaggerGroup = 10;   // 覆盖层组 ≤8，累计 40–110
    public const int StaggerShelf = 20;   // 置物架卡 ×4
    public const int StaggerView = 12;    // 视图切换 ×8，总 ≤200
    public const int WindowTweenMs = 300; // 标准抽屉 ↔ 工作台 morph（v239: 220→300 + ease-in-out）

    // ── 位移 / 缩放 token ─────────────────────────────────────────────
    public const double SlideDist = 8.0;        // 内容上移 / 覆盖层卡片上移 6–10 DIP
    public const double OverlaySlide = 8.0;
    public const double OverlayCardFrom = 0.97; // 覆盖层卡片 0.97 → 1
    public const double OverlayOutCardTo = 0.98;// 覆盖层卡片关闭缩到 0.98
    public const double DrawerSlidePx = 40.0;   // 抽屉自右缘滑入距离（DIP，v239: 24→40）
    public const double DrawerContentSlideY = 10.0; // 抽屉内容自下上移 10 → 0（替换原 X 14）
    public const double DrawerCloseX = 40.0;    // 抽屉关闭向右收合（v239: 16→40，与打开对称）
    public const double WbContentSlideX = 16.0; // 工作台内容自右轻滑（v239: 24→16）
    public const double PressDown = 0.97;       // 按下缩小
    public const double PressReboundPeak = 1.004; // 释放回弹峰值（过冲 ≤1.02）
    public const double MenuFrom = 0.97;        // 菜单出现缩放起点
    public const double WindowInFrom = 0.985;   // 独立小窗入场缩放起点
    public const double WindowInY = 8.0;        // 独立小窗入场位移
    public const double WindowOutTo = 0.985;    // 独立小窗退场缩放终点

    // ══════════════════════════════════════════════════════════════════
    // 纯逻辑（不碰 UI，可离线自检）
    // ══════════════════════════════════════════════════════════════════

    /// <summary>reduced-motion 判定（v110 旧口径，保留行为不变）：env="0"/"off"/"false" 强制开启；否则看系统「在 Windows 中显示动画」。</summary>
    public static bool Reduced(bool clientAreaAnimation, string env)
    {
        if (env == "0" || env == "off" || env == "false") return true;
        return !clientAreaAnimation;
    }

    // ── v113 P0-A：reduced-motion 真开关 ────────────────────────────────
    // 判定链（任一为真）：DESKDRAWER_MOTION∈{0,off,false}（最高优先） → DESKDRAWER_REDUCED=="1"
    //                     → 设置「减少动效」 → !SystemParameters.ClientAreaAnimation → MinAnimate=="0"
    static bool _settingReduced;
    static bool _minAnimateOff;
    static int _reducedLogged = -1;

    /// <summary>纯函数判定链，供自检与 ReducedMotion 共用（minAnimate 传 MinAnimate=="0" 的结果）。</summary>
    public static bool ReducedDetailed(bool caa, string env, string qaEnv, bool setting, bool minAnimate)
    {
        if (env == "0" || env == "off" || env == "false") return true;
        if (qaEnv == "1") return true;
        if (setting) return true;
        if (!caa) return true;
        if (minAnimate) return true;
        return false;
    }

    public static void ApplySettingReduced(bool on) { _settingReduced = on; }

    /// <summary>重读 HKCU\Control Panel\Desktop\WindowMetrics 的 MinAnimate（=="0" 视为关闭系统动画）。</summary>
    public static void RefreshReduced()
    {
        try
        {
            object v = null;
            using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop\WindowMetrics"))
            {
                if (k != null) v = k.GetValue("MinAnimate");
            }
            _minAnimateOff = v != null && Convert.ToString(v) == "0";
        }
        catch (Exception) { _minAnimateOff = false; }
    }

    /// <summary>位掩码：1 env-off(DESKDRAWER_MOTION=0) / 2 env-reduced(DESKDRAWER_REDUCED=1) / 4 setting / 8 SPI(ClientAreaAnimation=false) / 16 MinAnimate=0。</summary>
    public static int ReduceReason()
    {
        int r = 0;
        try
        {
            string env = Environment.GetEnvironmentVariable("DESKDRAWER_MOTION");
            if (env == "0" || env == "off" || env == "false") r |= 1;
            if (Environment.GetEnvironmentVariable("DESKDRAWER_REDUCED") == "1") r |= 2;
            if (_settingReduced) r |= 4;
            bool caa = true;
            try { caa = SystemParameters.ClientAreaAnimation; } catch (Exception) { caa = true; }
            if (!caa) r |= 8;
            if (_minAnimateOff) r |= 16;
        }
        catch (Exception) { }
        return r;
    }

    /// <summary>状态变化时写一条 motion reduced=… reason=… 日志（验收用；重复状态不刷屏）。</summary>
    public static void LogReducedOnce()
    {
        try
        {
            int r = ReduceReason();
            bool on = ReducedMotion;
            int key = (on ? 1 : 0) | (r << 1);
            if (key == _reducedLogged) return;
            _reducedLogged = key;
            Log.Write("motion reduced=" + (on ? 1 : 0) + " reason=" + r);
        }
        catch (Exception) { }
    }

    public static bool ReducedMotion
    {
        get
        {
            try
            {
                string env = Environment.GetEnvironmentVariable("DESKDRAWER_MOTION");
                if (env == "0" || env == "off" || env == "false") return true;
                if (Environment.GetEnvironmentVariable("DESKDRAWER_REDUCED") == "1") return true;
                if (_settingReduced) return true;
                if (!SystemParameters.ClientAreaAnimation) return true;
                if (_minAnimateOff) return true;
                return false;
            }
            catch (Exception) { return false; }
        }
    }

    static Fx() { RefreshReduced(); }

    /// <summary>有效时长：夹到 [0, MaxDuration]；reduced-motion 返回 0（调用方走终态分支）。</summary>
    public static int Dur(int ms)
    {
        if (ms < 0) ms = 0;
        if (ms > MaxDuration) ms = MaxDuration;
        if (ReducedMotion) return 0;
        return ms;
    }

    public static double Clamp01(double t) { return t < 0 ? 0 : (t > 1 ? 1 : t); }
    public static double Lerp(double a, double b, double t) { return a + (b - a) * t; }
    public static double EaseOutCubic(double t) { t = Clamp01(t); double u = 1.0 - t; return 1.0 - u * u * u; }
    public static double EaseInCubic(double t) { t = Clamp01(t); return t * t * t; }
    public static double EaseInOutCubic(double t) { t = Clamp01(t); if (t < 0.5) return 4.0 * t * t * t; double u = -2.0 * t + 2.0; return 1.0 - u * u * u / 2.0; }

    // ── 缓动工厂（v113 P0-A）────────────────────────────────────────────
    // 规范 §3.0：standard(0.2,0,0,1) / decel(0,0,0,1) 在 .NET 4.0 无 KeySpline 直达，用 CubicEase 近似（均近似 EaseOut）。
    public static IEasingFunction EaseStandard() { CubicEase e = new CubicEase(); e.EasingMode = EasingMode.EaseOut; return e; }
    public static IEasingFunction EaseDecel() { CubicEase e = new CubicEase(); e.EasingMode = EasingMode.EaseOut; return e; }
    public static IEasingFunction EaseAccel() { CubicEase e = new CubicEase(); e.EasingMode = EasingMode.EaseIn; return e; }
    public static IEasingFunction EaseInOut() { CubicEase e = new CubicEase(); e.EasingMode = EasingMode.EaseInOut; return e; }
 // 备用（P1-1 近似）
    public static IEasingFunction BackOut(double amplitude) { BackEase b = new BackEase(); b.Amplitude = amplitude; b.EasingMode = EasingMode.EaseOut; return b; }


    /// <summary>卡片错峰延迟：index*step，封顶 maxMs。</summary>
    public static int StaggerDelay(int index, int stepMs, int maxMs)
    {
        if (index < 0) index = 0;
        if (stepMs <= 0) stepMs = StaggerMs;
        if (maxMs <= 0) maxMs = StaggerMax;
        int d = index * stepMs;
        return d > maxMs ? maxMs : d;
    }

    public static Rect LerpRect(Rect a, Rect b, double t)
    {
        t = Clamp01(t);
        return new Rect(Lerp(a.X, b.X, t), Lerp(a.Y, b.Y, t), Lerp(a.Width, b.Width, t), Lerp(a.Height, b.Height, t));
    }

    /// <summary>右缘锚定的窗口补间：右缘从 from.Right 线性补到 to.Right（两者相等时即恒不动），宽/高/顶随 t 变化（抽屉 ↔ 工作台 morph）。</summary>
    public static Rect AnchorRight(Rect from, Rect to, double t)
    {
        t = Clamp01(t);
        if (t >= 1.0) return to;
        if (t <= 0.0) return from;
        double right = Lerp(from.Right, to.Right, t);
        double w = Lerp(from.Width, to.Width, t);
        double h = Lerp(from.Height, to.Height, t);
        return new Rect(right - w, Lerp(from.Top, to.Top, t), w, h);
    }

    public static double PressScaleFor(bool down) { return down ? PressDown : 1.0; }

    /// <summary>按压缩放回弹曲线（纯函数，供自检）：0ms→PressDown(.97)、85ms→PressReboundPeak(1.004)、120ms→1.0。</summary>
    public static double PressReboundAt(int ms)
    {
        if (ms <= 0) return PressDown;
        if (ms >= 120) return 1.0;
        if (ms <= 85) return PressDown + (PressReboundPeak - PressDown) * (ms / 85.0);
        return PressReboundPeak + (1.0 - PressReboundPeak) * ((ms - 85) / 35.0);
    }

    static void Run(Action a)
    {
        if (a == null) return;
        try { a(); } catch (Exception) { }
    }

    // ══════════════════════════════════════════════════════════════════
    // RenderTransform 准备
    // ══════════════════════════════════════════════════════════════════

    public static TranslateTransform EnsureTranslate(FrameworkElement el)
    {
        if (el == null) return null;
        TranslateTransform tt = el.RenderTransform as TranslateTransform;
        if (tt != null && !tt.IsFrozen) return tt;
        TransformGroup tg = el.RenderTransform as TransformGroup;
        if (tg != null && !tg.IsFrozen)
        {
            for (int i = 0; i < tg.Children.Count; i++)
            {
                TranslateTransform t2 = tg.Children[i] as TranslateTransform;
                if (t2 != null && !t2.IsFrozen) return t2;
            }
            tt = new TranslateTransform(0, 0);
            tg.Children.Add(tt);
            return tt;
        }
        Transform old = el.RenderTransform;
        tg = new TransformGroup();
        if (old != null && !old.IsFrozen) tg.Children.Add(old);
        tt = new TranslateTransform(0, 0);
        tg.Children.Add(tt);
        el.RenderTransform = tg;
        return tt;
    }

    public static ScaleTransform EnsureScale(FrameworkElement el)
    {
        if (el == null) return null;
        ScaleTransform st = el.RenderTransform as ScaleTransform;
        if (st != null && !st.IsFrozen)
        {
            if (el.RenderTransformOrigin.X == 0 && el.RenderTransformOrigin.Y == 0) el.RenderTransformOrigin = new Point(0.5, 0.5);
            return st;
        }
        TransformGroup tg = el.RenderTransform as TransformGroup;
        if (tg != null && !tg.IsFrozen)
        {
            for (int i = 0; i < tg.Children.Count; i++)
            {
                ScaleTransform s2 = tg.Children[i] as ScaleTransform;
                if (s2 != null && !s2.IsFrozen) return s2;
            }
            st = new ScaleTransform(1, 1);
            tg.Children.Add(st);
            return st;
        }
        Transform old = el.RenderTransform;
        tg = new TransformGroup();
        if (old != null && !old.IsFrozen) tg.Children.Add(old);
        st = new ScaleTransform(1, 1);
        tg.Children.Add(st);
        el.RenderTransform = tg;
        if (el.RenderTransformOrigin.X == 0 && el.RenderTransformOrigin.Y == 0) el.RenderTransformOrigin = new Point(0.5, 0.5);
        return st;
    }

    public static void ResetOpacity(UIElement el, double value)
    {
        if (el == null) return;
        el.BeginAnimation(UIElement.OpacityProperty, null);
        el.Opacity = value;
    }

    public static void ResetSlide(FrameworkElement el)
    {
        if (el == null) return;
        TranslateTransform tt = el.RenderTransform as TranslateTransform;
        TransformGroup tg = el.RenderTransform as TransformGroup;
        if (tt == null && tg != null)
        {
            for (int i = 0; i < tg.Children.Count; i++)
            {
                TranslateTransform t2 = tg.Children[i] as TranslateTransform;
                if (t2 != null) { tt = t2; break; }
            }
        }
        if (tt == null || tt.IsFrozen) return;
        tt.BeginAnimation(TranslateTransform.XProperty, null);
        tt.BeginAnimation(TranslateTransform.YProperty, null);
        tt.X = 0;
        tt.Y = 0;
    }

    public static void ResetScale(FrameworkElement el)
    {
        if (el == null) return;
        ScaleTransform st = el.RenderTransform as ScaleTransform;
        TransformGroup tg = el.RenderTransform as TransformGroup;
        if (st == null && tg != null)
        {
            for (int i = 0; i < tg.Children.Count; i++)
            {
                ScaleTransform s2 = tg.Children[i] as ScaleTransform;
                if (s2 != null) { st = s2; break; }
            }
        }
        if (st == null || st.IsFrozen) return;
        st.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        st.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        st.ScaleX = 1;
        st.ScaleY = 1;
    }

    // ══════════════════════════════════════════════════════════════════
    // 基础动画
    // ══════════════════════════════════════════════════════════════════

    public static void Fade(UIElement el, double from, double to, int ms, int delayMs, Action done)
    {
        if (el == null) { Run(done); return; }
        int d = Dur(ms);
        if (d <= 0 || (delayMs > 0 && ReducedMotion))
        {
            // v113 P0-A：reduced / 0ms 时直写终值并立即 done，不挂 delayMs 延迟
            ResetOpacity(el, to);
            Run(done);
            return;
        }
        ResetOpacity(el, from);
        DoubleAnimation a = new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(d));
        a.EasingFunction = to < from ? EaseAccel() : EaseDecel();
        a.FillBehavior = FillBehavior.HoldEnd;
        if (delayMs > 0) a.BeginTime = TimeSpan.FromMilliseconds(delayMs);
        a.Completed += delegate
        {
            ResetOpacity(el, to);
            Run(done);
        };
        el.BeginAnimation(UIElement.OpacityProperty, a);
    }

    public static void FadeIn(UIElement el, int ms, int delayMs)
    {
        Fade(el, 0, 1, ms <= 0 ? DurFast : ms, delayMs, null);
    }


    public static void Slide(FrameworkElement el, double fromX, double fromY, double toX, double toY, int ms, int delayMs, bool easeIn, Action done)
    {
        if (el == null) { Run(done); return; }
        TranslateTransform tt = EnsureTranslate(el);
        if (tt == null) { Run(done); return; }
        int d = Dur(ms);
        tt.BeginAnimation(TranslateTransform.XProperty, null);
        tt.BeginAnimation(TranslateTransform.YProperty, null);
        if (d <= 0)
        {
            tt.X = toX; tt.Y = toY;
            Run(done);
            return;
        }
        tt.X = fromX; tt.Y = fromY;
        IEasingFunction ease = easeIn ? EaseAccel() : EaseDecel();
        DoubleAnimation ax = new DoubleAnimation(fromX, toX, TimeSpan.FromMilliseconds(d));
        ax.EasingFunction = ease;
        ax.FillBehavior = FillBehavior.HoldEnd;
        DoubleAnimation ay = new DoubleAnimation(fromY, toY, TimeSpan.FromMilliseconds(d));
        ay.EasingFunction = ease;
        ay.FillBehavior = FillBehavior.HoldEnd;
        if (delayMs > 0)
        {
            ax.BeginTime = TimeSpan.FromMilliseconds(delayMs);
            ay.BeginTime = TimeSpan.FromMilliseconds(delayMs);
        }
        ay.Completed += delegate
        {
            tt.BeginAnimation(TranslateTransform.XProperty, null);
            tt.BeginAnimation(TranslateTransform.YProperty, null);
            tt.X = toX;
            tt.Y = toY;
            Run(done);
        };
        tt.BeginAnimation(TranslateTransform.XProperty, ax);
        tt.BeginAnimation(TranslateTransform.YProperty, ay);
    }


    public static void Scale(FrameworkElement el, double from, double to, int ms, int delayMs, bool overshoot, Action done)
    {
        if (el == null) { Run(done); return; }
        ScaleTransform st = EnsureScale(el);
        if (st == null) { Run(done); return; }
        int d = Dur(ms);
        st.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        st.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        if (d <= 0)
        {
            st.ScaleX = to; st.ScaleY = to;
            Run(done);
            return;
        }
        st.ScaleX = from; st.ScaleY = from;
        DoubleAnimation a = new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(d));
        if (overshoot)
        {
            a.EasingFunction = BackOut(0.35);
        }
        else
        {
            a.EasingFunction = EaseDecel();
        }
        a.FillBehavior = FillBehavior.HoldEnd;
        if (delayMs > 0) a.BeginTime = TimeSpan.FromMilliseconds(delayMs);
        a.Completed += delegate
        {
            st.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            st.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            st.ScaleX = to;
            st.ScaleY = to;
            Run(done);
        };
        st.BeginAnimation(ScaleTransform.ScaleXProperty, a);
        st.BeginAnimation(ScaleTransform.ScaleYProperty, a);
    }


    // ══════════════════════════════════════════════════════════════════
    // 组合动效
    // ══════════════════════════════════════════════════════════════════

    /// <summary>首屏卡片错峰（v113 P0-A）：按可见子项索引 i*StaggerMs（i 小于 maxCards，delay ≤ StaggerMax），淡入 + 上移；其余卡直接终态。</summary>
    public static void StaggerCards(CardPanel panel, int maxCards, double dy, int ms)
    {
        StaggerCards(panel, maxCards, dy, ms, StaggerMs);
    }

    /// <summary>首屏卡片错峰（v239：可指定步长，供开抽屉放慢用）。</summary>
    public static void StaggerCards(CardPanel panel, int maxCards, double dy, int ms, int stepMs)
    {
        if (panel == null) return;
        if (ReducedMotion) return;
        List<FrameworkElement> cards = panel.LiveInOrder();
        if (cards == null || cards.Count == 0) return;
        int n = cards.Count;
        if (maxCards > 0 && n > maxCards) n = maxCards;
        for (int i = 0; i < n; i++)
        {
            FrameworkElement el = cards[i];
            if (el == null) continue;
            int dd = StaggerDelay(i, stepMs, StaggerMax);
            Fade(el, 0, 1, ms, dd, null);
            Slide(el, 0, dy, 0, 0, ms, dd, false, null);
        }
    }

    /// <summary>覆盖层解剖：card = 有子元素的 Border；dim = 无子元素的遮罩 Border（没有则为 null）。</summary>
    public static void DiscoverOverlay(UIElement root, out FrameworkElement card, out UIElement dim)
    {
        card = null;
        dim = null;
        Panel rootPanel = root as Panel;
        if (rootPanel == null) return;
        for (int i = 0; i < rootPanel.Children.Count; i++)
        {
            Border b = rootPanel.Children[i] as Border;
            if (b == null) continue;
            if (b.Child == null)
            {
                if (dim == null) dim = b;
            }
            else if (card == null)
            {
                card = b;
            }
        }
        if (card == null)
        {
            for (int i = 0; i < rootPanel.Children.Count; i++)
            {
                Panel host = rootPanel.Children[i] as Panel;
                if (host == null) continue;
                for (int j = 0; j < host.Children.Count; j++)
                {
                    Border b = host.Children[j] as Border;
                    if (b != null && b.Child != null) { card = b; break; }
                }
                if (card != null) break;
            }
        }
    }

    /// <summary>遮罩 0→1（ScrimIn 160）+ 卡片 0.97→1、上移 8 DIP 淡入（Med 220，v113 P0-A 对齐 §3.7）。</summary>
    public static void OverlayIn(UIElement root)
    {
        if (root == null) return;
        FrameworkElement card;
        UIElement dim;
        DiscoverOverlay(root, out card, out dim);
        if (ReducedMotion)
        {
            if (card != null) { ResetOpacity(card, 1.0); ResetSlide(card); ResetScale(card); }
            if (dim != null) ResetOpacity(dim, 1.0);
            ResetOpacity(root, 1.0);
            return;
        }
        if (dim != null) Fade(dim, 0, 1, ScrimIn, 0, null);
        else Fade(root, 0, 1, ScrimIn, 0, null);
        if (card != null)
        {
            Fade(card, 0, 1, Med, 0, null);
            Slide(card, 0, OverlaySlide, 0, 0, Med, 0, false, null);
            Scale(card, OverlayCardFrom, 1, Med, 0, false, null);
        }
    }

    /// <summary>关闭反向（v113 P0-A）：遮罩 1→0 ScrimOut(120) accel + 卡片淡出 + 缩到 0.98（CloseOverlay 160），无位移；done 只会被调用一次。</summary>
    public static void OverlayOut(UIElement root, int ms, Action done)
    {
        if (root == null) { Run(done); return; }
        FrameworkElement card;
        UIElement dim;
        DiscoverOverlay(root, out card, out dim);
        if (ReducedMotion) { Run(done); return; }
        int d = ms <= 0 ? CloseOverlay : ms;
        bool fired = false;
        Action once = delegate
        {
            if (fired) return;
            fired = true;
            Run(done);
        };
        if (dim != null) Fade(dim, 1, 0, ScrimOut, 0, null);
        else Fade(root, 1, 0, ScrimOut, 0, once);
        if (card != null)
        {
            Fade(card, 1, 0, d, 0, once);
            Scale(card, 1, OverlayOutCardTo, d, 0, false, null);
        }
        else if (dim != null)
        {
            Fade(root, 1, 0, d, 0, once);
        }
    }

    /// <summary>菜单 / 预测锥子菜单出现（v113 P0-A）：淡入 + 0.97→1 缩放 + 上移 4（MenuIn 140 decel，原点左上）。</summary>
    public static void MenuPopIn(FrameworkElement el)
    {
        if (el == null || ReducedMotion) return;
        try
        {
            el.RenderTransformOrigin = new Point(0, 0);
            Fade(el, 0, 1, MenuIn, 0, null);
            Scale(el, MenuFrom, 1, MenuIn, 0, false, null);
            Slide(el, 0, -4, 0, 0, MenuIn, 0, false, null);
        }
        catch (Exception) { }
    }

    /// <summary>卡片/按钮按下（v113 P0-A）：按下 0.97/90ms；释放 .97→1.004@85ms→1.0@120ms 回弹（过冲上限 ≤1.02）。</summary>
    public static void CardPress(FrameworkElement el)
    {
        if (el == null) return;
        bool down = false;
        el.MouseLeftButtonDown += delegate
        {
            if (ReducedMotion) return;
            down = true;
            PressAnim(el, true);
        };
        el.MouseLeftButtonUp += delegate
        {
            if (!down) return;
            down = false;
            PressAnim(el, false);
        };
        el.MouseLeave += delegate
        {
            if (!down) return;
            down = false;
            PressAnim(el, false);
        };
        el.LostMouseCapture += delegate
        {
            if (!down) return;
            down = false;
            PressAnim(el, false);
        };
    }

    static void PressAnim(FrameworkElement el, bool down)
    {
        if (el == null) return;
        ScaleTransform st = EnsureScale(el);
        if (st == null) return;
        if (ReducedMotion)
        {
            st.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            st.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            st.ScaleX = 1.0;
            st.ScaleY = 1.0;
            return;
        }
        if (down)
        {
            DoubleAnimation a = new DoubleAnimation(PressDown, TimeSpan.FromMilliseconds(Micro));
            QuadraticEase q = new QuadraticEase();
            q.EasingMode = EasingMode.EaseOut;
            a.EasingFunction = q;
            a.FillBehavior = FillBehavior.HoldEnd;
            st.BeginAnimation(ScaleTransform.ScaleXProperty, a);
            st.BeginAnimation(ScaleTransform.ScaleYProperty, a);
            return;
        }
        // 释放回弹：.97 → 1.004 @85ms（EaseOut 段）→ 1.0 @120ms（EaseIn 段），总 120ms
        DoubleAnimationUsingKeyFrames kf = new DoubleAnimationUsingKeyFrames();
        kf.FillBehavior = FillBehavior.HoldEnd;
        EasingDoubleKeyFrame k0 = new EasingDoubleKeyFrame(PressDown, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(0)));
        EasingDoubleKeyFrame k1 = new EasingDoubleKeyFrame(PressReboundPeak, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(85)));
        k1.EasingFunction = EaseDecel();
        EasingDoubleKeyFrame k2 = new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(120)));
        k2.EasingFunction = EaseAccel();
        kf.KeyFrames.Add(k0);
        kf.KeyFrames.Add(k1);
        kf.KeyFrames.Add(k2);
        kf.Completed += delegate
        {
            st.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            st.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            st.ScaleX = 1.0;
            st.ScaleY = 1.0;
        };
        st.BeginAnimation(ScaleTransform.ScaleXProperty, kf);
        st.BeginAnimation(ScaleTransform.ScaleYProperty, kf);
    }

    /// <summary>独立小窗（MovePickerWin 等）内容打开：淡入 + from→1 缩放 + dy→0 上移；reduced 直接写终态。</summary>
    public static void WindowPopIn(FrameworkElement content, double from, int ms, double dy)
    {
        if (content == null) return;
        if (ReducedMotion)
        {
            ResetOpacity(content, 1.0);
            ResetSlide(content);
            ResetScale(content);
            return;
        }
        Fade(content, 0, 1, ms, 0, null);
        Scale(content, from, 1, ms, 0, false, null);
        Slide(content, 0, dy, 0, 0, ms, 0, false, null);
    }

    /// <summary>独立小窗内容关闭（v113 P0-A）：淡出 + 缩到 0.985（CloseWindow 180，无位移），done 后调用方再真正 Hide/Close。</summary>
    public static void WindowPopOut(FrameworkElement content, int ms, Action done)
    {
        if (content == null || ReducedMotion) { Run(done); return; }
        int d = ms <= 0 ? CloseWindow : ms;
        Scale(content, 1, WindowOutTo, d, 0, false, null);
        Fade(content, 1, 0, d, 0, done);
    }
}
