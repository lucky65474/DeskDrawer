// v106e material P1: lightweight WPF pointer halo for opaque / acrylic materials.
// The real glass material draws its halo in glass_live.hlsl; this layer is kept hidden there.
using System;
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
    readonly DispatcherTimer _timer;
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
        _halo.Opacity = Math.Max(0.0, Math.Min(1.0, _opacity));
        bool visible = _opacity > 0.01;
        _canvas.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        if (!visible && !_inside)
        {
            _timer.Stop();
            _started = false;
        }
    }
}
