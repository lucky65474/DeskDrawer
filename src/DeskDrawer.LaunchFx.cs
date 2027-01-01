using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

// v279b: 应用打开反馈的视觉与状态类型（1A 原位细弧/柔光 + 2C 不拦重复双击）
// 只叠加在图标外缘、不改变任何布局/命中区域；选中摇晃与 SelGlow 由原逻辑驱动，不被触碰。

sealed class LaunchTextSlot
{
    public TextBlock Block;
    public string Text;
    public Brush Foreground;
    public string Marker;
    public Visibility Visibility;
}

sealed class LaunchFxState
{
    public string Key;
    public string Name;
    public LaunchMarkAdorner Mark;
    public AdornerLayer Layer;
    public List<LaunchTextSlot> Texts = new List<LaunchTextSlot>();
    public Process Proc;
    public IntPtr StartFg;
    public IntPtr OwnerHwnd;
    public int StartTick;
    public int LastTick;
    public bool Fading;
    public int FadeStart;
    public int FadeMs;
    public bool Reduced;
}

sealed class LaunchMarkAdorner : Adorner
{
    readonly bool _reduced;
    double _angle = -90.0;
    double _phase;

    public LaunchMarkAdorner(UIElement adorned, bool reduced)
        : base(adorned)
    {
        IsHitTestVisible = false;
        _reduced = reduced;
    }

    public void Advance(double dt)
    {
        if (_reduced)
        {
            _angle = -90.0;
            _phase = 0.0;
        }
        else
        {
            _angle += dt * 360.0;
            if (_angle >= 270.0) _angle -= 360.0;
            _phase += dt;
        }
        InvalidateVisual();
    }

    public void SetOpacity(double opacity)
    {
        Opacity = opacity < 0.0 ? 0.0 : (opacity > 1.0 ? 1.0 : opacity);
    }

    protected override void OnRender(DrawingContext dc)
    {
        FrameworkElement el = AdornedElement as FrameworkElement;
        if (el == null) return;
        double w = el.RenderSize.Width;
        double h = el.RenderSize.Height;
        if (w < 1.0 || h < 1.0) return;

        Point c = new Point(w / 2.0, h / 2.0);
        Color ac = UiTheme.Accent != null ? UiTheme.Accent.Color : Color.FromRgb(96, 205, 255);

        // 64 DIP 柔光：14–24% Accent 呼吸，不盖住相邻卡片
        double pulse = _reduced ? 0.5 : (0.5 + 0.5 * Math.Sin(_phase * 2.0 * Math.PI / 1.4));
        byte glowAlpha = (byte)(_reduced ? 46.0 : (36.0 + 26.0 * pulse));
        RadialGradientBrush glow = new RadialGradientBrush();
        glow.Center = new Point(0.5, 0.5);
        glow.GradientOrigin = new Point(0.5, 0.5);
        glow.RadiusX = 0.5;
        glow.RadiusY = 0.5;
        glow.GradientStops.Add(new GradientStop(Color.FromArgb((byte)Math.Min(255, glowAlpha * 2), ac.R, ac.G, ac.B), 0.0));
        glow.GradientStops.Add(new GradientStop(Color.FromArgb(glowAlpha, ac.R, ac.G, ac.B), 0.45));
        glow.GradientStops.Add(new GradientStop(Color.FromArgb(0, ac.R, ac.G, ac.B), 1.0));
        glow.Freeze();
        dc.DrawEllipse(glow, null, c, 32.0, 32.0);

        // 1.5px Accent 细弧沿图标外缘；reduced-motion 下为静止圆环
        double r = Math.Max(w, h) / 2.0 + 5.0;
        Pen pen = new Pen(UiTheme.Accent, 1.5);
        pen.StartLineCap = PenLineCap.Round;
        pen.EndLineCap = PenLineCap.Round;
        pen.Freeze();
        if (_reduced)
        {
            dc.DrawEllipse(null, pen, c, r, r);
            return;
        }

        double sweep = 250.0;
        double a1 = _angle * Math.PI / 180.0;
        double a2 = (_angle + sweep) * Math.PI / 180.0;
        Point p1 = new Point(c.X + r * Math.Cos(a1), c.Y + r * Math.Sin(a1));
        Point p2 = new Point(c.X + r * Math.Cos(a2), c.Y + r * Math.Sin(a2));
        StreamGeometry geo = new StreamGeometry();
        using (StreamGeometryContext ctx = geo.Open())
        {
            ctx.BeginFigure(p1, false, false);
            ctx.ArcTo(p2, new Size(r, r), 0.0, sweep > 180.0, SweepDirection.Clockwise, true, false);
        }
        geo.Freeze();
        dc.DrawGeometry(null, pen, geo);
    }
}
