/*
 * DeskDrawer v139-selwobble —— 选中反馈：图标钟摆晃动（替代卡片/瓦片选中框与底色）
 * ---------------------------------------------------------------------------
 *  · 选中：图标以底边中点为轴，以 WobbleDeg 幅度做阻尼摆动（SwayMs），停顿至 CycleMs 后循环；
 *  · 取消选中 / 回收：停动画并把角度归零，ScaleTransform 原样保留给 HoverDock / CardPress 复用；
 *  · reduced-motion：不动画也不建变换（调用方用静态勾/计数条兜底）；
 *  · 同一图标只有一份 RotateTransform，状态未变化时不重启动画。
 */
using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

static class SelectionFx
{
    public const double WobbleDeg = 6.5;
    public const int CycleMs = 1700;
    public const int SwayMs = 760;

    // 阻尼摆关键帧（ms → 幅度系数），末帧收 0；SwayMs 之后停顿到 CycleMs
    internal static readonly int[] SwayTimes = { 0, 95, 215, 335, 450, 555, 650, 760 };
    internal static readonly double[] SwayFactors = { 0, -1.0, 0.86, -0.58, 0.34, -0.16, 0.06, 0 };

    static readonly DependencyProperty OnProperty =
        DependencyProperty.RegisterAttached("SelFxOn", typeof(bool), typeof(SelectionFx), new PropertyMetadata(false));

    internal static bool IsAnimating(FrameworkElement el)
    {
        return el != null && (bool)el.GetValue(OnProperty);
    }

    static RotateTransform FindRotate(FrameworkElement el)
    {
        if (el == null) return null;
        Transform t = el.RenderTransform;
        if (t == null || t == Transform.Identity) return null;
        RotateTransform r = t as RotateTransform;
        if (r != null) return r;
        TransformGroup g = t as TransformGroup;
        if (g != null)
        {
            for (int i = g.Children.Count - 1; i >= 0; i--)
            {
                r = g.Children[i] as RotateTransform;
                if (r != null) return r;
            }
        }
        return null;
    }

    static RotateTransform EnsureRotate(FrameworkElement el)
    {
        RotateTransform r = FindRotate(el);
        if (r != null && !r.IsFrozen) return r;
        Transform cur = el.RenderTransform;
        TransformGroup g = cur as TransformGroup;
        if (g == null || g.IsFrozen)
        {
            g = new TransformGroup();
            if (cur != null && cur != Transform.Identity) g.Children.Add(cur);
            el.RenderTransform = g;
        }
        r = new RotateTransform(0.0);
        g.Children.Add(r);
        if (el.RenderTransformOrigin.X == 0.0 && el.RenderTransformOrigin.Y == 0.0)
            el.RenderTransformOrigin = new Point(0.5, 1.0);
        return r;
    }

    static void Start(FrameworkElement el)
    {
        RotateTransform r = EnsureRotate(el);
        if (r == null) return;
        DoubleAnimationUsingKeyFrames a = new DoubleAnimationUsingKeyFrames();
        a.Duration = new Duration(TimeSpan.FromMilliseconds(CycleMs));
        a.RepeatBehavior = RepeatBehavior.Forever;
        a.FillBehavior = FillBehavior.HoldEnd;
        for (int i = 0; i < SwayTimes.Length; i++)
        {
            EasingDoubleKeyFrame kf = new EasingDoubleKeyFrame(
                SwayFactors[i] * WobbleDeg,
                KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(SwayTimes[i])));
            if (i > 0) kf.EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut };
            a.KeyFrames.Add(kf);
        }
        // SwayMs → CycleMs：静止停顿段
        a.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(CycleMs))));
        r.BeginAnimation(RotateTransform.AngleProperty, a);
    }

    static void StopAngle(FrameworkElement el)
    {
        RotateTransform r = FindRotate(el);
        if (r == null || r.IsFrozen) return;
        r.BeginAnimation(RotateTransform.AngleProperty, null);
        r.Angle = 0.0;
    }

    /// <summary>按当前选中态开关晃动动画；状态未变化时不重启动画。</summary>
    public static void Apply(FrameworkElement el, bool on, bool reducedMotion)
    {
        if (el == null) return;
        bool want = on && !reducedMotion;
        if (IsAnimating(el) == want) return;
        el.SetValue(OnProperty, want);
        if (want) Start(el);
        else StopAngle(el);
    }

    /// <summary>回收 / 销毁前：停动画、归零、清状态（保留 ScaleTransform）。</summary>
    public static void Reset(FrameworkElement el)
    {
        if (el == null) return;
        el.SetValue(OnProperty, false);
        StopAngle(el);
    }

    /// <summary>自检用：取当前旋转角。</summary>

    /// <summary>自检用：取旋转轴心。</summary>
}
