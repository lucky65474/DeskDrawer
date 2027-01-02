// v106e material P1: lightweight WPF pointer halo for opaque / acrylic materials.
// v325: five signature theme pointer ornaments (aurora / blueprint / film / forest / ocean).
// The real glass material draws its generic halo in glass_live.hlsl; signature themes force
// this WPF layer to draw themed ornaments instead.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

sealed class PointerGlowLayer
{
    readonly FrameworkElement _host;
    readonly Canvas _canvas;
    readonly Ellipse _halo;
    readonly Canvas _fx;
    readonly Canvas _fxBody;
    readonly DispatcherTimer _timer;
    readonly Stopwatch _clock = Stopwatch.StartNew();
    readonly List<Action<double>> _fxDrivers = new List<Action<double>>();
    string _fxKey = "";
    Point _target, _cur;
    bool _attached, _inside, _useWpf, _started;
    internal bool SuppressHalo;   // v235: 列表行悬停时淡出光晕（轻玻璃/不透明）
    int _level = 1;
    long _lastMove;
    double _opacity;
    bool _qaPointer;

    public PointerGlowLayer(FrameworkElement host)
    {
        _host = host;
        _canvas = new Canvas();
        _canvas.IsHitTestVisible = false;
        _canvas.ClipToBounds = true;
        _canvas.HorizontalAlignment = HorizontalAlignment.Stretch;
        _canvas.VerticalAlignment = VerticalAlignment.Stretch;
        _canvas.Visibility = Visibility.Collapsed;
        _halo = new Ellipse();
        _halo.IsHitTestVisible = false;
        _halo.Opacity = 0;
        _halo.Width = 220;
        _halo.Height = 220;
        Color accent = Color.FromRgb(0x9C, 0xC0, 0xFF);
        try { accent = UiTheme.Accent.Color; } catch (Exception) { }
        byte cr = (byte)(255 * 0.72 + accent.R * 0.28);
        byte cg = (byte)(255 * 0.72 + accent.G * 0.28);
        byte cb = (byte)(255 * 0.72 + accent.B * 0.28);
        RadialGradientBrush br = new RadialGradientBrush();
        br.GradientStops.Add(new GradientStop(Color.FromArgb(0, cr, cg, cb), 0.0));
        br.GradientStops.Add(new GradientStop(Color.FromArgb(16, cr, cg, cb), 0.46));
        br.GradientStops.Add(new GradientStop(Color.FromArgb(48, cr, cg, cb), 0.72));
        br.GradientStops.Add(new GradientStop(Color.FromArgb(0, cr, cg, cb), 1.0));
        br.Freeze();
        _halo.Fill = br;
        _canvas.Children.Add(_halo);

        _fx = new Canvas();
        _fx.IsHitTestVisible = false;
        _fx.HorizontalAlignment = HorizontalAlignment.Stretch;
        _fx.VerticalAlignment = VerticalAlignment.Stretch;
        _fx.Visibility = Visibility.Collapsed;
        _fxBody = new Canvas();
        _fxBody.Width = 220;
        _fxBody.Height = 220;
        _fxBody.IsHitTestVisible = false;
        _fxBody.RenderTransformOrigin = new Point(0.5, 0.5);
        _fx.Children.Add(_fxBody);
        _canvas.Children.Add(_fx);

        _timer = new DispatcherTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(16);
        _timer.Tick += delegate { Tick(); };
    }

    public UIElement Layer { get { return _canvas; } }

    public void Attach(Window win)
    {
        if (_attached || win == null) return;
        _attached = true;
        win.PreviewMouseMove += OnMove;
        win.MouseLeave += OnLeave;
    }

    public void Configure(bool useWpf, int level)
    {
        _useWpf = useWpf;
        if (level < 0) level = 0;
        if (level > 2) level = 2;
        _level = level;
        if (!_useWpf || _level == 0)
        {
            _inside = false;
            _opacity = 0;
            _halo.Opacity = 0;
            _fx.Opacity = 0;
            _canvas.Visibility = Visibility.Collapsed;
            _timer.Stop();
            _started = false;
            return;
        }
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DESKDRAWER_POINTER_AT")))
            _started = true;
        if (_started && !_timer.IsEnabled) _timer.Start();
    }

    void OnMove(object sender, MouseEventArgs e)
    {
        if (!_useWpf || _level == 0) return;
        Point p = e.GetPosition(_host);
        if (!_inside) _cur = p;
        _target = p;
        _inside = true;
        _lastMove = Environment.TickCount;
        if (!_timer.IsEnabled) _timer.Start();
        _started = true;
        if (_canvas.Visibility != Visibility.Visible) _canvas.Visibility = Visibility.Visible;
    }

    void OnLeave(object sender, MouseEventArgs e)
    {
        _inside = false;
    }

    void Tick()
    {
        if (!_useWpf || _level == 0) { _timer.Stop(); _started = false; return; }
        if (!_host.IsVisible) _inside = false;
        long now = Environment.TickCount;
        if (_useWpf && _level > 0 && !_qaPointer)
        {
            bool over = _host.IsMouseOver;
            Point mp = over ? Mouse.GetPosition(_host) : new Point();
            if (over)
            {
                if (!_inside) _cur = mp;
                if (Math.Abs(mp.X - _target.X) > 0.5 || Math.Abs(mp.Y - _target.Y) > 0.5) _lastMove = now;
                _target = mp;
                _inside = true;
                if (!_timer.IsEnabled) _timer.Start();
                _started = true;
                if (_canvas.Visibility != Visibility.Visible) _canvas.Visibility = Visibility.Visible;
            }
            else
            {
                _inside = false;
            }
        }
        string qa = Environment.GetEnvironmentVariable("DESKDRAWER_POINTER_AT");
        _qaPointer = !string.IsNullOrEmpty(qa);
        if (!string.IsNullOrEmpty(qa))
        {
            int comma = qa.IndexOf(',');
            double qx, qy;
            if (comma > 0 && double.TryParse(qa.Substring(0, comma), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out qx)
                && double.TryParse(qa.Substring(comma + 1), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out qy))
            {
                double sc = 1.0;
                try
                {
                    PresentationSource src = PresentationSource.FromVisual(_host);
                    if (src != null && src.CompositionTarget != null) sc = src.CompositionTarget.TransformToDevice.M11;
                    if (sc <= 0) sc = 1.0;
                }
                catch (Exception) { sc = 1.0; }
                _target = new Point(qx / sc, qy / sc);
                _inside = true;
                _lastMove = now;
                if (!_timer.IsEnabled) _timer.Start();
                _started = true;
            }
        }
        bool active = _inside && unchecked(now - _lastMove) < 1800;
        double targetOp = _inside ? (_level >= 2 ? 0.95 : 0.72) * (active ? 1.0 : 0.48) : 0.0;
        if (SuppressHalo) targetOp = 0.0;
        _opacity += (targetOp - _opacity) * 0.26;
        // v294: first entry snapped above (handled at OnMove/Tick), afterwards a fixed
        // 0.33 per-tick ease catches up in ~4-5 frames without teleporting.
        _cur.X += (_target.X - _cur.X) * 0.33;
        _cur.Y += (_target.Y - _cur.Y) * 0.33;
        double radius = _level >= 2 ? 150.0 : 110.0;
        _halo.Width = radius * 2.0;
        _halo.Height = radius * 2.0;
        Canvas.SetLeft(_halo, _cur.X - radius);
        Canvas.SetTop(_halo, _cur.Y - radius);
        double op = Math.Max(0.0, Math.Min(1.0, _opacity));
        bool visible = _opacity > 0.01;

        EnsureFxTheme();
        if (_fxKey.Length > 1)
        {
            // signature theme: themed ornament replaces the generic halo
            _halo.Opacity = 0;
            double sc = _level >= 2 ? 1.25 : 1.0;
            _fxBody.RenderTransform = new ScaleTransform(sc, sc);
            Canvas.SetLeft(_fxBody, _cur.X - 110.0 * sc);
            Canvas.SetTop(_fxBody, _cur.Y - 110.0 * sc);
            _fx.Opacity = op;
            double t = _clock.Elapsed.TotalSeconds;
            for (int i = 0; i < _fxDrivers.Count; i++)
            {
                try { _fxDrivers[i](t); } catch (Exception) { }
            }
            _fx.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        }
        else
        {
            _fx.Visibility = Visibility.Collapsed;
            _halo.Opacity = op;
        }
        _canvas.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        if (!visible && !_inside)
        {
            _timer.Stop();
            _started = false;
        }
    }

    // ---------- themed pointer ornaments ----------
    static Color HC(string hex)
    {
        try { return (Color)ColorConverter.ConvertFromString(hex); }
        catch (Exception) { return Colors.Transparent; }
    }

    static SolidColorBrush AB(string hex, byte a)
    {
        Color c = HC(hex);
        SolidColorBrush b = new SolidColorBrush(Color.FromArgb(a, c.R, c.G, c.B));
        b.Freeze();
        return b;
    }

    Ellipse Ring(double size, string hex, byte alpha, double thick, double dash, double gap, double startAngle, double speed)
    {
        Ellipse e = new Ellipse();
        e.Width = size; e.Height = size;
        e.Stroke = AB(hex, alpha);
        e.StrokeThickness = thick;
        e.Fill = null;
        e.IsHitTestVisible = false;
        if (dash > 0)
        {
            DoubleCollection dc = new DoubleCollection();
            dc.Add(dash); dc.Add(gap);
            e.StrokeDashArray = dc;
            e.StrokeDashCap = PenLineCap.Round;
            e.StrokeStartLineCap = PenLineCap.Round;
            e.StrokeEndLineCap = PenLineCap.Round;
        }
        Canvas.SetLeft(e, 110.0 - size / 2.0);
        Canvas.SetTop(e, 110.0 - size / 2.0);
        e.RenderTransformOrigin = new Point(0.5, 0.5);
        RotateTransform rt = new RotateTransform(startAngle);
        e.RenderTransform = rt;
        if (Math.Abs(speed) > 0.0001)
        {
            double s0 = startAngle;
            _fxDrivers.Add(delegate(double t) { rt.Angle = s0 + t * speed; });
        }
        _fxBody.Children.Add(e);
        return e;
    }

    Ellipse Glow(double size, string hex, byte alpha, double midAlpha)
    {
        Ellipse e = new Ellipse();
        e.Width = size; e.Height = size;
        e.IsHitTestVisible = false;
        RadialGradientBrush b = new RadialGradientBrush();
        Color c = HC(hex);
        b.GradientStops.Add(new GradientStop(Color.FromArgb(alpha, c.R, c.G, c.B), 0.0));
        b.GradientStops.Add(new GradientStop(Color.FromArgb((byte)midAlpha, c.R, c.G, c.B), 0.55));
        b.GradientStops.Add(new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 1.0));
        b.Freeze();
        e.Fill = b;
        Canvas.SetLeft(e, 110.0 - size / 2.0);
        Canvas.SetTop(e, 110.0 - size / 2.0);
        _fxBody.Children.Add(e);
        return e;
    }

    void AddDot(double x, double y, double size, string hex, byte alpha)
    {
        Ellipse e = new Ellipse();
        e.Width = size; e.Height = size;
        e.Fill = AB(hex, alpha);
        e.IsHitTestVisible = false;
        Canvas.SetLeft(e, x - size / 2.0);
        Canvas.SetTop(e, y - size / 2.0);
        _fxBody.Children.Add(e);
    }

    void EnsureFxTheme()
    {
        string kind = "";
        string id = "";
        try
        {
            if (ThemeFxRuntime.IsSignature) kind = ThemeFxRuntime.Kind;
            id = ThemeManager.Current.Id;
        }
        catch (Exception) { kind = ""; }
        string key = kind.Length > 0 ? (kind + "|" + id) : "|";
        if (key == _fxKey) return;
        _fxKey = key;
        _fxBody.Children.Clear();
        _fxDrivers.Clear();
        _fx.Visibility = Visibility.Collapsed;
        if (kind == "aurora") BuildAuroraFx();
        else if (kind == "blueprint") BuildBlueprintFx();
        else if (kind == "film") BuildFilmFx();
        else if (kind == "forest") BuildForestFx();
        else if (kind == "ocean") BuildOceanFx();
    }

    void BuildAuroraFx()
    {
        Glow(150, "#5CE1E6", 42, 26).Opacity = 0.9;
        Ring(170, "#A78BFA", 78, 1.1, 32, 18, 20, -9);
        Ring(146, "#5CE1E6", 110, 1.4, 26, 12, 0, 15);
        Ring(112, "#8FF4F4", 70, 1.0, 12, 22, 60, -22);
        Ring(198, "#5CE1E6", 30, 0.8, 3, 12, 0, 6);
        Ellipse dot = new Ellipse();
        dot.Width = 4.5; dot.Height = 4.5;
        dot.Fill = AB("#EEF9FF", 230);
        dot.IsHitTestVisible = false;
        _fxBody.Children.Add(dot);
        _fxDrivers.Add(delegate(double t)
        {
            double a = t * 0.55;
            double r = 73.0;
            Canvas.SetLeft(dot, 110.0 + Math.Cos(a) * r - 2.25);
            Canvas.SetTop(dot, 110.0 + Math.Sin(a) * r - 2.25);
            dot.Opacity = 0.65 + 0.35 * Math.Sin(t * 1.4);
        });
    }

    void BuildBlueprintFx()
    {
        Glow(140, "#6FDFFF", 24, 14).Opacity = 0.8;
        Ring(132, "#6FDFFF", 128, 1.2, 0, 0, 0, 0);
        Ring(166, "#9FE8FF", 66, 0.8, 4, 6, 0, 4);
        Canvas ticks = new Canvas();
        ticks.Width = 220; ticks.Height = 220;
        ticks.IsHitTestVisible = false;
        ticks.RenderTransformOrigin = new Point(0.5, 0.5);
        RotateTransform tr = new RotateTransform(0);
        ticks.RenderTransform = tr;
        for (int i = 0; i < 12; i++)
        {
            double ang = i * Math.PI / 6.0;
            double r1 = (i % 3 == 0) ? 76.0 : 72.0;
            double r2 = 80.0;
            Line ln = new Line();
            ln.X1 = 110 + Math.Cos(ang) * r1; ln.Y1 = 110 + Math.Sin(ang) * r1;
            ln.X2 = 110 + Math.Cos(ang) * r2; ln.Y2 = 110 + Math.Sin(ang) * r2;
            ln.Stroke = AB("#9FE8FF", (byte)(i % 3 == 0 ? 150 : 85));
            ln.StrokeThickness = (i % 3 == 0) ? 1.2 : 0.8;
            ticks.Children.Add(ln);
        }
        _fxBody.Children.Add(ticks);
        _fxBody.Children.Add(new Rectangle { Width = 8, Height = 8, Stroke = AB("#9FE8FF", 110), StrokeThickness = 1.0, IsHitTestVisible = false });
        Canvas.SetLeft(_fxBody.Children[_fxBody.Children.Count - 1], 106);
        Canvas.SetTop(_fxBody.Children[_fxBody.Children.Count - 1], 106);
        _fxDrivers.Add(delegate(double t) { tr.Angle = t * 5.0; });
    }

    void BuildFilmFx()
    {
        Ellipse glow = Glow(172, "#E6B26B", 52, 30);
        Ring(142, "#E6B26B", 150, 1.4, 84, 180, 18, 11);
        Ring(142, "#F2DEC1", 96, 1.0, 22, 240, 120, -8);
        Ring(176, "#E6B26B", 38, 0.8, 0, 0, 0, 0);
        Ellipse d1 = new Ellipse(); d1.Width = 4.5; d1.Height = 4.5; d1.Fill = AB("#F2DEC1", 200); d1.IsHitTestVisible = false;
        Ellipse d2 = new Ellipse(); d2.Width = 2.8; d2.Height = 2.8; d2.Fill = AB("#FFF9EE", 170); d2.IsHitTestVisible = false;
        _fxBody.Children.Add(d1); _fxBody.Children.Add(d2);
        _fxDrivers.Add(delegate(double t)
        {
            glow.Opacity = 0.72 + 0.20 * Math.Sin(t * 0.9);
            double a1 = 18.0 * Math.PI / 180.0 + Math.Sin(t * 0.35) * 0.25;
            Canvas.SetLeft(d1, 110 + Math.Cos(a1) * 52 - 2.25);
            Canvas.SetTop(d1, 110 + Math.Sin(a1) * 52 - 2.25);
            double a2 = 150.0 * Math.PI / 180.0 + Math.Sin(t * 0.35 + 1.1) * 0.25;
            Canvas.SetLeft(d2, 110 + Math.Cos(a2) * 62 - 1.4);
            Canvas.SetTop(d2, 110 + Math.Sin(a2) * 62 - 1.4);
            d1.Opacity = 0.65 + 0.35 * Math.Abs(Math.Sin(t * 0.8));
            d2.Opacity = 0.55 + 0.45 * Math.Abs(Math.Sin(t * 0.8 + 1.7));
        });
    }

    void BuildForestFx()
    {
        Ellipse glow = Glow(164, "#6FD49A", 48, 26);
        Ring(118, "#8ADCB3", 64, 1.0, 2, 10, 40, 8);
        Ring(168, "#6FD49A", 34, 0.8, 18, 34, 0, -5);
        int n = 6;
        Ellipse[] dots = new Ellipse[n];
        double[] ph = new double[] { 0.2, 1.0, 1.9, 2.8, 3.7, 4.8 };
        for (int i = 0; i < n; i++)
        {
            Ellipse e = new Ellipse();
            double sz = i % 2 == 0 ? 4.2 : 3.0;
            e.Width = sz; e.Height = sz;
            e.Fill = AB("#B8F0C2", (byte)(170 + (i % 2) * 30));
            e.IsHitTestVisible = false;
            dots[i] = e;
            _fxBody.Children.Add(e);
        }
        _fxDrivers.Add(delegate(double t)
        {
            glow.Opacity = 0.78 + 0.14 * Math.Sin(t * 0.5);
            for (int i = 0; i < n; i++)
            {
                double a = ph[i] + t * (0.22 + (i % 3) * 0.05);
                double rr = 42.0 + (i % 3) * 13.0 + Math.Sin(t * 0.7 + ph[i] * 2.0) * 7.0;
                double x = 110.0 + Math.Cos(a) * rr;
                double y = 110.0 + Math.Sin(a * 1.13 + ph[i]) * rr * 0.88;
                Canvas.SetLeft(dots[i], x - dots[i].Width / 2.0);
                Canvas.SetTop(dots[i], y - dots[i].Height / 2.0);
                dots[i].Opacity = 0.35 + 0.65 * Math.Abs(Math.Sin(t * 0.9 + ph[i] * 1.4));
            }
        });
    }

    void BuildOceanFx()
    {
        Glow(170, "#5AD1D6", 44, 24).Opacity = 0.9;
        Ring(136, "#B8F7FF", 140, 1.3, 54, 160, 20, 9);
        Ring(112, "#5AD1D6", 110, 1.0, 26, 180, 70, -7);
        Ring(184, "#A78BFA", 34, 0.8, 30, 70, 0, 5);
        int nr = 3;
        Ellipse[] rip = new Ellipse[nr];
        for (int i = 0; i < nr; i++)
        {
            Ellipse e = new Ellipse();
            e.Stroke = AB("#9BE8EE", 170);
            e.StrokeThickness = i == 0 ? 1.3 : 1.0;
            e.Fill = null;
            e.IsHitTestVisible = false;
            rip[i] = e;
            _fxBody.Children.Add(e);
        }
        _fxDrivers.Add(delegate(double t)
        {
            for (int i = 0; i < nr; i++)
            {
                double phase = ((t * 16.0 + i * 16.0) % 48.0) / 48.0;
                double sz = 44.0 + phase * 54.0;
                rip[i].Width = sz; rip[i].Height = sz;
                Canvas.SetLeft(rip[i], 110.0 - sz / 2.0);
                Canvas.SetTop(rip[i], 110.0 - sz / 2.0);
                rip[i].Opacity = (1.0 - phase) * 0.62;
            }
        });
    }
}
