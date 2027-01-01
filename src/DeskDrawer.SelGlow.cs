/*
 * DeskDrawer v143-selglow —— 选中反馈第二层：选中图标右下角亮起一颗呼吸光点
 * ---------------------------------------------------------------------------
 *  · 保留 v139 的图标钟摆晃动；光点贴在图标右下角（由调用方提供的负数 margin 微调位置）；
 *  · 选中：光点亮起，光晕与内核做 AutoReverse 呼吸；取消选中/回收：停动画并收起；
 *  · reduced-motion：只显示静态光点，不启动任何动画；
 *  · 同一元素不重复重启动画；根 Grid IsHitTestVisible=false，不吃鼠标。
 */
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

static class SelGlow
{
    public const double RootSize = 16.0;
    public const double HaloSize = 16.0;
    public const double DotSize = 6.0;
    public const int PulseMs = 1300;

    static readonly DependencyProperty OnProperty =
        DependencyProperty.RegisterAttached("SelGlowOn", typeof(bool), typeof(SelGlow), new PropertyMetadata(false));

    internal static bool IsAnimating(FrameworkElement glow)
    {
        return glow != null && (bool)glow.GetValue(OnProperty);
    }

    static Color AccentColor()
    {
        SolidColorBrush sb = UiTheme.Accent as SolidColorBrush;
        if (sb != null) return sb.Color;
        return Color.FromRgb(0x7C, 0x9C, 0xFF);
    }

    static Brush MakeHaloBrush()
    {
        Color c = AccentColor();
        RadialGradientBrush b = new RadialGradientBrush();
        b.GradientStops.Add(new GradientStop(Color.FromArgb(215, c.R, c.G, c.B), 0.0));
        b.GradientStops.Add(new GradientStop(Color.FromArgb(100, c.R, c.G, c.B), 0.50));
        b.GradientStops.Add(new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 1.0));
        b.Freeze();
        return b;
    }

    static Brush MakeCoreBrush()
    {
        Color c = AccentColor();
        byte hr = (byte)(c.R + (255 - c.R) * 0.72);
        byte hg = (byte)(c.G + (255 - c.G) * 0.72);
        byte hb = (byte)(c.B + (255 - c.B) * 0.72);
        RadialGradientBrush b = new RadialGradientBrush();
        b.GradientOrigin = new Point(0.40, 0.34);
        b.Center = new Point(0.5, 0.5);
        b.GradientStops.Add(new GradientStop(Color.FromArgb(255, hr, hg, hb), 0.0));
        b.GradientStops.Add(new GradientStop(c, 0.55));
        b.GradientStops.Add(new GradientStop(c, 1.0));
        b.Freeze();
        return b;
    }

    /// <summary>创建光点（默认收起）。margin 是右下角负/正外边距，用来贴到图标右下角。</summary>
    public static Grid Create(double margin)
    {
        Grid root = new Grid();
        root.Width = RootSize;
        root.Height = RootSize;
        root.HorizontalAlignment = HorizontalAlignment.Right;
        root.VerticalAlignment = VerticalAlignment.Bottom;
        root.Margin = new Thickness(0, 0, margin, margin);
        root.IsHitTestVisible = false;
        root.Visibility = Visibility.Collapsed;

        Ellipse halo = new Ellipse();
        halo.Width = HaloSize;
        halo.Height = HaloSize;
        halo.HorizontalAlignment = HorizontalAlignment.Center;
        halo.VerticalAlignment = VerticalAlignment.Center;
        halo.Fill = MakeHaloBrush();
        halo.Opacity = 0.55;
        halo.RenderTransformOrigin = new Point(0.5, 0.5);
        halo.RenderTransform = new ScaleTransform(1.0, 1.0);
        halo.IsHitTestVisible = false;

        Ellipse core = new Ellipse();
        core.Width = DotSize;
        core.Height = DotSize;
        core.HorizontalAlignment = HorizontalAlignment.Center;
        core.VerticalAlignment = VerticalAlignment.Center;
        core.Fill = MakeCoreBrush();
        core.Stroke = UiTheme.Bg0;
        core.StrokeThickness = 1.0;
        core.IsHitTestVisible = false;

        root.Children.Add(halo);
        root.Children.Add(core);
        return root;
    }

    static Ellipse HaloOf(Grid root)
    {
        return root != null && root.Children.Count > 0 ? root.Children[0] as Ellipse : null;
    }

    static Ellipse CoreOf(Grid root)
    {
        return root != null && root.Children.Count > 1 ? root.Children[1] as Ellipse : null;
    }

    static void Stop(Ellipse halo, Ellipse core)
    {
        if (halo != null)
        {
            halo.BeginAnimation(UIElement.OpacityProperty, null);
            ScaleTransform st = halo.RenderTransform as ScaleTransform;
            if (st != null)
            {
                st.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                st.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                st.ScaleX = 1.0;
                st.ScaleY = 1.0;
            }
            halo.Opacity = 0.55;
        }
        if (core != null)
        {
            core.BeginAnimation(UIElement.OpacityProperty, null);
            core.Opacity = 1.0;
        }
    }

    static void Start(Ellipse halo, Ellipse core)
    {
        if (halo != null)
        {
            DoubleAnimation h = new DoubleAnimation(0.36, 0.96, new Duration(TimeSpan.FromMilliseconds(PulseMs)));
            h.AutoReverse = true;
            h.RepeatBehavior = RepeatBehavior.Forever;
            h.EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut };
            halo.BeginAnimation(UIElement.OpacityProperty, h);
            ScaleTransform st = halo.RenderTransform as ScaleTransform;
            if (st != null)
            {
                DoubleAnimation sx = new DoubleAnimation(0.82, 1.30, new Duration(TimeSpan.FromMilliseconds(PulseMs)));
                sx.AutoReverse = true;
                sx.RepeatBehavior = RepeatBehavior.Forever;
                sx.EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut };
                DoubleAnimation sy = new DoubleAnimation(0.82, 1.30, new Duration(TimeSpan.FromMilliseconds(PulseMs)));
                sy.AutoReverse = true;
                sy.RepeatBehavior = RepeatBehavior.Forever;
                sy.EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut };
                st.BeginAnimation(ScaleTransform.ScaleXProperty, sx);
                st.BeginAnimation(ScaleTransform.ScaleYProperty, sy);
            }
        }
        if (core != null)
        {
            DoubleAnimation c = new DoubleAnimation(0.72, 1.0, new Duration(TimeSpan.FromMilliseconds(PulseMs - 240)));
            c.AutoReverse = true;
            c.RepeatBehavior = RepeatBehavior.Forever;
            c.EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut };
            core.BeginAnimation(UIElement.OpacityProperty, c);
        }
    }

    /// <summary>按选中态打开/关闭光点；reducedMotion 时只显示静态光点。</summary>
    public static void Apply(FrameworkElement glow, bool on, bool reducedMotion)
    {
        Grid root = glow as Grid;
        if (root == null) return;
        Ellipse halo = HaloOf(root);
        Ellipse core = CoreOf(root);
        if (halo == null || core == null) return;
        if (!on)
        {
            if (IsAnimating(root)) { Stop(halo, core); root.SetValue(OnProperty, false); }
            root.Visibility = Visibility.Collapsed;
            return;
        }
        root.Visibility = Visibility.Visible;
        if (reducedMotion)
        {
            if (IsAnimating(root)) { Stop(halo, core); root.SetValue(OnProperty, false); }
            halo.Opacity = 0.62;
            core.Opacity = 1.0;
            return;
        }
        if (IsAnimating(root)) return;
        root.SetValue(OnProperty, true);
        Start(halo, core);
    }

    /// <summary>回收 / 重建前：停动画并收起。</summary>
    public static void Reset(FrameworkElement glow)
    {
        Grid root = glow as Grid;
        if (root == null) return;
        Ellipse halo = HaloOf(root);
        Ellipse core = CoreOf(root);
        if (halo != null && core != null) Stop(halo, core);
        root.SetValue(OnProperty, false);
        root.Visibility = Visibility.Collapsed;
    }
}
