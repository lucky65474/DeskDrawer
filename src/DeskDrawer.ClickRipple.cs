using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

// v132 (workbench-first B1): shared click feedback — 2 rings + 1 center highlight, 240–260ms,
// rendered on one dedicated non-hit-testable layer above the content (no layout change, no scale,
// no movement). Respects Fx.ReducedMotion. Old Ui.PressFx stays untouched.
static class ClickRipple
{
    public const int RingCount = 2;
    public const int Ring1Ms = 240;
    public const int Ring2Ms = 260;
    public const double Ring1Radius = 22.0;
    public const double Ring2Radius = 28.0;
    public const double StrokeWidth = 1.4;
    public const double HighlightSize = 14.0;
    public const int LayerZIndex = 300;
    public const int MaxChildren = 30;

    static Panel _host;
    static Canvas _layer;

    static readonly DependencyProperty AttachedProperty = DependencyProperty.RegisterAttached(
        "ClickRippleAttached", typeof(bool), typeof(ClickRipple), new PropertyMetadata(false));

    public static bool LayerReady { get { return _layer != null; } }
    public static int ActiveCount { get { return _layer == null ? 0 : _layer.Children.Count; } }
    public static Canvas Layer { get { return _layer; } }

    // Called once from DrawerWindow.BuildUi after _layers is built: adds the ripple Canvas above _grid.
    public static void Install(Panel layers)
    {
        if (layers == null) return;
        if (_layer != null && ReferenceEquals(_layer.Parent, layers)) { _host = layers; return; }
        if (_layer != null && _layer.Parent is Panel)
            ((Panel)_layer.Parent).Children.Remove(_layer);
        Canvas cv = new Canvas();
        cv.IsHitTestVisible = false;
        cv.SnapsToDevicePixels = false;
        cv.ClipToBounds = false;
        Panel.SetZIndex(cv, LayerZIndex);
        layers.Children.Add(cv);
        _host = layers;
        _layer = cv;
    }

    public static void Attach(FrameworkElement el)
    {
        if (el == null) return;
        if ((bool)el.GetValue(AttachedProperty)) return;
        el.SetValue(AttachedProperty, true);
        el.PreviewMouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
        {
            FrameworkElement fe = sender as FrameworkElement;
            if (fe == null || !fe.IsEnabled) return;
            Play(fe, e.GetPosition(fe));
        };
    }

    // Pure predicate (selftest): a pulse plays only when an attached element was hit and motion is allowed.
    public static bool Applies(bool onElement, bool reducedMotion)
    {
        return onElement && !reducedMotion;
    }


    public static void Play(UIElement src, Point pInSrc)
    {
        if (src == null || _layer == null || Fx.ReducedMotion) return;
        Point lp;
        try { lp = src.TranslatePoint(pInSrc, _layer); }
        catch { return; }
        if (double.IsNaN(lp.X) || double.IsNaN(lp.Y)) return;
        PlayAt(lp);
    }

    // Dev/QA hook: pulse at a point in layer coordinates.
    public static void DemoAt(double x, double y)
    {
        if (_layer == null || Fx.ReducedMotion) return;
        PlayAt(new Point(x, y));
    }

    static void PlayAt(Point lp)
    {
        if (_layer == null) return;
        try
        {
            // keep the layer bounded even if animations are paused while the window is hidden
            while (_layer.Children.Count > MaxChildren - (RingCount + 1)) _layer.Children.RemoveAt(0);

            Color accent = Color.FromRgb(0x7C, 0x9C, 0xFF);
            if (UiTheme.Accent != null) accent = UiTheme.Accent.Color;

            // center highlight
            Ellipse hi = new Ellipse();
            hi.Width = HighlightSize; hi.Height = HighlightSize;
            hi.IsHitTestVisible = false;
            RadialGradientBrush hb = new RadialGradientBrush();
            hb.GradientStops.Add(new GradientStop(Color.FromArgb(150, accent.R, accent.G, accent.B), 0.0));
            hb.GradientStops.Add(new GradientStop(Color.FromArgb(0, accent.R, accent.G, accent.B), 1.0));
            hb.Freeze();
            hi.Fill = hb;
            Canvas.SetLeft(hi, lp.X - HighlightSize / 2.0);
            Canvas.SetTop(hi, lp.Y - HighlightSize / 2.0);
            _layer.Children.Add(hi);
            DoubleAnimation ha = new DoubleAnimation(0.95, 0.0, TimeSpan.FromMilliseconds(160));
            ha.EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut };
            ha.Completed += delegate { RemoveChild(hi); };
            hi.BeginAnimation(UIElement.OpacityProperty, ha);

            // rings: reach scales 0.15 → 1.0 (ring 2 starts a bit larger)
            AddRing(lp, accent, Ring1Radius, 0.15, 0.86, Ring1Ms);
            AddRing(lp, accent, Ring2Radius, 0.30, 0.46, Ring2Ms);
        }
        catch { }
    }

    static void AddRing(Point lp, Color accent, double radius, double startScale, double startOpacity, int ms)
    {
        Ellipse ring = new Ellipse();
        ring.Width = radius * 2.0; ring.Height = radius * 2.0;
        ring.IsHitTestVisible = false;
        SolidColorBrush sb = new SolidColorBrush(accent);
        sb.Freeze();
        ring.Stroke = sb;
        ring.StrokeThickness = StrokeWidth;
        ring.Fill = Brushes.Transparent;
        ring.RenderTransformOrigin = new Point(0.5, 0.5);
        ScaleTransform sc = new ScaleTransform(startScale, startScale);
        ring.RenderTransform = sc;
        Canvas.SetLeft(ring, lp.X - radius);
        Canvas.SetTop(ring, lp.Y - radius);
        _layer.Children.Add(ring);

        DoubleAnimation oa = new DoubleAnimation(startOpacity, 0.0, TimeSpan.FromMilliseconds(ms));
        oa.EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut };
        oa.Completed += delegate { RemoveChild(ring); };
        ring.BeginAnimation(UIElement.OpacityProperty, oa);

        DoubleAnimation sa = new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(ms));
        CubicEase ce = new CubicEase { EasingMode = EasingMode.EaseOut };
        sa.EasingFunction = ce;
        sc.BeginAnimation(ScaleTransform.ScaleXProperty, sa);
        sc.BeginAnimation(ScaleTransform.ScaleYProperty, sa);
    }

    static void RemoveChild(UIElement el)
    {
        if (el == null || _layer == null) return;
        _layer.Children.Remove(el);
    }
}
