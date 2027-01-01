using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

// v280：玻璃显现加载动画（drawer\docs\design\2026-12-31-glass-reveal-design.md）
// 仅 material=glass 生效：不透明主题底 + 1.2s 扫光 → 首帧就绪后擦亮为真玻璃。
sealed class GlassRevealController
{
    internal const int TimeoutMs = 800;
    internal const int SheenMs = 1200;
    internal const int GlassFadeMs = 240;
    internal const int ContentFadeMs = 180;
    internal const int ContentDelayMs = 20;
    internal const int SheenFadeMs = 160;
    internal const int OutMs = 160;

    readonly IGlassRevealHost _h;
    DispatcherTimer _timer;
    Grid _mask;
    Border _sheen;
    TranslateTransform _sheenMove;
    Canvas _sheenHost;
    Stopwatch _sw = new Stopwatch();
    bool _active;
    bool _stable;
    bool _firstFrame;
    bool _go;
    int _gen;
    string _mode = "";

    internal GlassRevealController(IGlassRevealHost host)
    {
        _h = host;
    }

    internal static bool Eligible(bool glassMode, bool reduced)
    {
        return glassMode && !reduced;
    }

    internal static bool ShouldGo(bool stable, bool firstFrame)
    {
        return stable && firstFrame;
    }

    internal static bool ShouldTimeout(int elapsedMs, bool failed)
    {
        return failed || elapsedMs >= TimeoutMs;
    }

    internal static int FadeMsFor(bool reduced, int normalMs)
    {
        return reduced ? 0 : normalMs;
    }

    internal void Begin(string mode, bool geometryStable)
    {
        if (!Eligible(_h.RevealGlassMode, Fx.ReducedMotion))
        {
            Log.Write("glass reveal skip mode=" + mode + " reason=" + (Fx.ReducedMotion ? "reduced" : "not-glass"));
            return;
        }
        if (!_h.RevealGlassAvailable)
        {
            Log.Write("glass reveal skip mode=" + mode + " reason=no-glass");
            return;
        }
        Grid grid = _h.RevealGrid;
        Grid layers = _h.RevealLayers;
        if (grid == null || layers == null)
        {
            Log.Write("glass reveal skip mode=" + mode + " reason=no-layers");
            return;
        }
        AbortCore(false);
        _gen++;
        _active = true;
        _go = false;
        _stable = geometryStable;
        _firstFrame = false;
        _mode = mode;
        grid.BeginAnimation(UIElement.OpacityProperty, null);
        grid.Opacity = 0.0;
        BuildMask(layers);
        if (_timer == null)
        {
            _timer = new DispatcherTimer(DispatcherPriority.Input);
            _timer.Interval = TimeSpan.FromMilliseconds(12);
            _timer.Tick += Tick;
        }
        _h.RevealArmGlass(FirstFrame);
        _sw.Reset();
        _sw.Start();
        _timer.Start();
        Log.Write("glass reveal start mode=" + mode + " stable=" + (geometryStable ? 1 : 0));
    }

    internal void Stable()
    {
        if (!_active || _go) return;
        _stable = true;
        TryGo();
    }

    void FirstFrame()
    {
        if (!_active || _go) return;
        _firstFrame = true;
        TryGo();
    }

    void TryGo()
    {
        if (!_active || _go) return;
        if (ShouldGo(_stable, _firstFrame)) Go(false);
    }

    void Tick(object sender, EventArgs e)
    {
        if (!_active || _go)
        {
            if (_timer != null) _timer.Stop();
            return;
        }
        bool failed = _h.RevealGlassFailed;
        int elapsed = (int)_sw.Elapsed.TotalMilliseconds;
        if (ShouldTimeout(elapsed, failed))
        {
            Log.Write("glass reveal timeout ms=" + elapsed + " failed=" + (failed ? 1 : 0));
            Go(true);
            return;
        }
        TryGo();
    }

    internal static DoubleAnimation MakeSweepAnim()
    {
        DoubleAnimation sweep = new DoubleAnimation(-300.0, 1600.0, TimeSpan.FromMilliseconds(SheenMs));
        CubicEase ease = new CubicEase();
        ease.EasingMode = EasingMode.EaseInOut;
        sweep.EasingFunction = ease;
        sweep.FillBehavior = FillBehavior.HoldEnd;
        return sweep;
    }

    void StopSweep()
    {
        if (_sheenMove != null) _sheenMove.BeginAnimation(TranslateTransform.XProperty, null);
    }

    void BuildMask(Grid layers)
    {
        _mask = new Grid();
        _mask.Background = SurfaceInitController.GlassBaseBrush();
        _mask.Opacity = 1.0;
        _mask.IsHitTestVisible = true;
        Panel.SetZIndex(_mask, 400);

        _sheenHost = new Canvas();
        _sheenHost.IsHitTestVisible = false;
        _sheenHost.ClipToBounds = false;
        _sheenHost.HorizontalAlignment = HorizontalAlignment.Stretch;
        _sheenHost.VerticalAlignment = VerticalAlignment.Stretch;

        bool light = UiTheme.Spec != null && UiTheme.Spec.IsLight;
        Color c = light ? Color.FromRgb(0x74, 0x78, 0x80) : Color.FromRgb(0xFF, 0xFF, 0xFF);
        byte a = light ? (byte)0x20 : (byte)0x2A;
        LinearGradientBrush brush = new LinearGradientBrush();
        brush.StartPoint = new Point(0, 0);
        brush.EndPoint = new Point(1, 1);
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 0.0));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(a, c.R, c.G, c.B), 0.5));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 1.0));
        brush.Freeze();

        _sheen = new Border();
        _sheen.Width = 200;
        _sheen.Height = 1800;
        _sheen.Background = brush;
        _sheen.IsHitTestVisible = false;
        _sheen.Opacity = 1.0;
        _sheen.RenderTransformOrigin = new Point(0.5, 0.5);
        TransformGroup tg = new TransformGroup();
        tg.Children.Add(new RotateTransform(-18));
        _sheenMove = new TranslateTransform();
        tg.Children.Add(_sheenMove);
        _sheen.RenderTransform = tg;
        Canvas.SetLeft(_sheen, -320);
        Canvas.SetTop(_sheen, -450);
        _sheenHost.Children.Add(_sheen);
        _sheenMove.BeginAnimation(TranslateTransform.XProperty, MakeSweepAnim());

        _mask.Children.Add(_sheenHost);
        layers.Children.Add(_mask);
    }



    void Go(bool timeout)
    {
        _go = true;
        StopSweep();
        if (_timer != null) _timer.Stop();
        double elapsed = _sw.Elapsed.TotalMilliseconds;
        Log.Write("glass reveal " + (timeout ? "timeout" : "ready") + " ms=" + elapsed.ToString("0"));
        int g = _gen;
        Grid grid = _h.RevealGrid;
        Grid layers = _h.RevealLayers;
        Grid mask = _mask;
        Border sheen = _sheen;
        if (timeout)
        {
            _h.RevealReleaseArm();
            _h.RevealGlassSet(0.0);
            if (grid != null) Fx.Fade(grid, 0.0, 1.0, OutMs, 0, null);
            if (mask != null)
                Fx.Fade(mask, mask.Opacity, 0.0, OutMs, 0, delegate { Finish(g, true); });
            else
                Finish(g, true);
            return;
        }
        _h.RevealGlassSet(0.0);
        _h.RevealGlassFade(1.0, GlassFadeMs, null);
        if (grid != null) Fx.Fade(grid, 0.0, 1.0, ContentFadeMs, ContentDelayMs, null);
        if (sheen != null) Fx.Fade(sheen, sheen.Opacity, 0.0, SheenFadeMs, ContentDelayMs, null);
        if (mask != null)
            Fx.Fade(mask, mask.Opacity, 0.0, GlassFadeMs, 0, delegate { Finish(g, false); });
        else
            Finish(g, false);
    }

    void Finish(int gen, bool timeout)
    {
        if (gen != _gen) return;
        RemoveMask();
        _h.RevealReleaseArm();
        double ms = _sw.Elapsed.TotalMilliseconds;
        Log.Write("glass reveal done mode=" + _mode + " timeout=" + (timeout ? 1 : 0) + " ms=" + ms.ToString("0"));
        _active = false;
    }

    internal void Abort()
    {
        if (!_active && _mask == null) return;
        AbortCore(true);
        Log.Write("glass reveal abort mode=" + _mode);
    }

    void AbortCore(bool restore)
    {
        _gen++;
        _active = false;
        _go = false;
        if (_timer != null) _timer.Stop();
        _h.RevealAbortArm();
        RemoveMask();
        if (restore)
        {
            Grid grid = _h.RevealGrid;
            if (grid != null)
            {
                grid.BeginAnimation(UIElement.OpacityProperty, null);
                grid.Opacity = 1.0;
            }
        }
    }

    void RemoveMask()
    {
        StopSweep();
        _sheenMove = null;
        Grid layers = _h.RevealLayers;
        if (_mask != null && layers != null)
        {
            try { layers.Children.Remove(_mask); } catch (Exception) { }
        }
        _mask = null;
        _sheen = null;
        _sheenHost = null;
    }
}

partial class DrawerWindow
{
    GlassRevealController _glassRevealCtl;

    GlassRevealController GlassRevealCtl
    {
        get
        {
            if (_glassRevealCtl == null) _glassRevealCtl = new GlassRevealController(this);
            return _glassRevealCtl;
        }
    }
}
