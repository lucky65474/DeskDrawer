using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

// v314: 极光/蓝图/海雾/实时切换修复（1.2.3-themefx4）
// v310: 特色主题（极光 / 蓝图 / 胶片 / 森林 / 海雾）专属视觉：
//   ThemeFxRuntime     — 开关与当前主题形态判定
//   ThemeAmbientLayer  — 背景氛围层（柔色 / 网格 / 颗粒暗角 / 叶影 / 雾带），不抢内容、不参与命中测试、不改布局
//   ThemeSkin          — 定位标签主题化；v311 起选中不再给卡片加外框/底色/光晕/装饰，效果只在图标本体
//   ThemeIconFx        — 选中图标的一次性微动效（光带 / 扫描线 / 齿孔 + 指针 / 苔藓 / 水线），只作用于图标容器内
static class ThemeFxRuntime
{
    public static bool Enabled = true;

    public static string Kind
    {
        get
        {
            ThemeSpec s = ThemeManager.Current;
            return s == null ? "" : (s.FxKind ?? "");
        }
    }

    public static bool IsSignature { get { return Kind.Length > 0; } }

    public static bool Active
    {
        get { return Enabled && !Fx.ReducedMotion && IsSignature; }
    }
}

// ------------------------------ ambient background layer ------------------------------
// v325: five signature theme skins (preview-faithful): full atmosphere for opaque/light glass,
// translucent glows + edge decor only for live glass; selection no longer dims the atmosphere.
static class ThemeAmbientLayer
{
    static Grid _layer;
    static Grid _backdrop;
    static Grid _soft;
    static Canvas _edge;
    static Rectangle _veil;
    static string _kind = "";
    static bool _hooked;
    static bool _selected;
    static bool _glassLive;
    static bool _opaque;
    static double _w = 520.0, _h = 900.0;
    static Stopwatch _clock = Stopwatch.StartNew();
    static double _lastT = -1;
    static readonly List<Action<double>> _drivers = new List<Action<double>>();
    static readonly List<Action<double, double>> _lays = new List<Action<double, double>>();
    static Action _staticPose;

    static Color C(string hex)
    {
        try { return (Color)ColorConverter.ConvertFromString(hex); }
        catch (Exception) { return Colors.Transparent; }
    }

    static SolidColorBrush AB(string hex, byte alpha)
    {
        Color c = C(hex);
        SolidColorBrush b = new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B));
        b.Freeze();
        return b;
    }

    static RadialGradientBrush Blob(Color c, byte a)
    {
        RadialGradientBrush b = new RadialGradientBrush();
        b.GradientStops.Add(new GradientStop(Color.FromArgb(a, c.R, c.G, c.B), 0));
        b.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(a * 3 / 5), c.R, c.G, c.B), 0.55));
        b.GradientStops.Add(new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 1));
        b.Freeze();
        return b;
    }

    static LinearGradientBrush LinV(string topHex, byte topA, string botHex, byte botA)
    {
        Color c0 = C(topHex), c1 = C(botHex);
        LinearGradientBrush b = new LinearGradientBrush();
        b.StartPoint = new Point(0, 0); b.EndPoint = new Point(0, 1);
        b.GradientStops.Add(new GradientStop(Color.FromArgb(topA, c0.R, c0.G, c0.B), 0));
        b.GradientStops.Add(new GradientStop(Color.FromArgb(botA, c1.R, c1.G, c1.B), 1));
        b.Freeze();
        return b;
    }

    static LinearGradientBrush Band(string c0hex, byte a0, string c1hex, byte a1)
    {
        Color c0 = C(c0hex), c1 = C(c1hex);
        LinearGradientBrush b = new LinearGradientBrush();
        b.StartPoint = new Point(0, 0.5); b.EndPoint = new Point(1, 0.5);
        b.GradientStops.Add(new GradientStop(Color.FromArgb(0, c0.R, c0.G, c0.B), 0.0));
        b.GradientStops.Add(new GradientStop(Color.FromArgb(a0, c0.R, c0.G, c0.B), 0.35));
        b.GradientStops.Add(new GradientStop(Color.FromArgb(a1, c1.R, c1.G, c1.B), 0.65));
        b.GradientStops.Add(new GradientStop(Color.FromArgb(0, c1.R, c1.G, c1.B), 1.0));
        b.Freeze();
        return b;
    }

    static Ellipse BlobEl(Color c, byte a, double w, double h, double left, double top, out TranslateTransform tt)
    {
        Ellipse e = new Ellipse();
        e.Width = w; e.Height = h;
        e.Fill = Blob(c, a);
        e.HorizontalAlignment = HorizontalAlignment.Left;
        e.VerticalAlignment = VerticalAlignment.Top;
        e.Margin = new Thickness(left, top, 0, 0);
        e.IsHitTestVisible = false;
        tt = new TranslateTransform();
        e.RenderTransform = tt;
        return e;
    }

    static Grid MakeLayer()
    {
        Grid g = new Grid();
        g.IsHitTestVisible = false;
        g.HorizontalAlignment = HorizontalAlignment.Stretch;
        g.VerticalAlignment = VerticalAlignment.Stretch;
        return g;
    }

    static Canvas MakeCanvas()
    {
        Canvas c = new Canvas();
        c.IsHitTestVisible = false;
        c.HorizontalAlignment = HorizontalAlignment.Stretch;
        c.VerticalAlignment = VerticalAlignment.Stretch;
        c.ClipToBounds = true;
        return c;
    }

    static void AddBlob(Grid g, Color c, byte a, double w, double h, double left, double top, out TranslateTransform tt)
    {
        g.Children.Add(BlobEl(c, a, w, h, left, top, out tt));
    }

    internal static void Install(Grid layers)
    {
        try
        {
            if (layers == null) return;
            if (_layer == null)
            {
                _layer = MakeLayer();
                _layer.ClipToBounds = true;
                _layer.SizeChanged += OnLayerSize;
            }
            if (!ReferenceEquals(_layer.Parent, layers))
            {
                if (_layer.Parent is Panel) ((Panel)_layer.Parent).Children.Remove(_layer);
                layers.Children.Add(_layer);
            }
            Refresh();
        }
        catch (Exception ex) { Log.Swallow(ex); }
    }

    static void OnLayerSize(object sender, SizeChangedEventArgs e)
    {
        if (e.NewSize.Width > 0 && e.NewSize.Height > 0)
        {
            _w = e.NewSize.Width; _h = e.NewSize.Height;
            Relayout();
        }
    }

    static void Relayout()
    {
        for (int i = 0; i < _lays.Count; i++)
        {
            try { _lays[i](_w, _h); } catch (Exception ex) { Log.Swallow(ex); }
        }
    }

    internal static void SetMaterialMode(bool glassLive, bool opaque)
    {
        _glassLive = glassLive; _opaque = opaque;
        ApplyMaterialMode();
    }

    static void ApplyMaterialMode()
    {
        if (_layersMissing()) return;
        bool aurora = _kind == "aurora";
        if (_glassLive)
        {
            _backdrop.Visibility = Visibility.Collapsed;
            _veil.Visibility = Visibility.Collapsed;
            _soft.Opacity = aurora ? 0.88 : 0.80;
            _edge.Opacity = aurora ? 0.94 : 0.90;
        }
        else
        {
            _backdrop.Visibility = Visibility.Visible;
            _backdrop.Opacity = aurora ? 0.80 : 0.55;
            _soft.Opacity = aurora ? 0.74 : 0.55;
            _edge.Opacity = aurora ? 0.92 : 0.85;
            _veil.Visibility = Visibility.Visible;
        }
    }

    static bool _layersMissing()
    {
        return _layer == null || _backdrop == null || _soft == null || _edge == null || _veil == null;
    }

    internal static void SetSelectionActive(bool active)
    {
        if (_selected == active) return;
        _selected = active;
        ApplySelectionOpacity(true);
    }

    static void ApplySelectionOpacity(bool animate)
    {
        if (_layer == null) return;
        // v326: user confirmed option C — selecting items never dims the theme background.
        const double to = 1.0;
        _layer.BeginAnimation(UIElement.OpacityProperty, null);
        _layer.Opacity = to;
    }

    internal static void Refresh()
    {
        if (_layer == null) return;
        _layer.Children.Clear();
        _drivers.Clear();
        _lays.Clear();
        _staticPose = null;
        _backdrop = MakeLayer();
        _soft = MakeLayer();
        _edge = MakeCanvas();
        _veil = new Rectangle();
        _veil.IsHitTestVisible = false;
        _veil.HorizontalAlignment = HorizontalAlignment.Stretch;
        _veil.VerticalAlignment = VerticalAlignment.Stretch;
        try
        {
            Color vc = C(ThemeManager.Current.Surface);
            SolidColorBrush vb = new SolidColorBrush(Color.FromArgb(30, vc.R, vc.G, vc.B));
            vb.Freeze();
            _veil.Fill = vb;
        }
        catch (Exception) { _veil.Fill = Brushes.Transparent; }

        string kind = ThemeFxRuntime.Kind;
        _kind = kind;
        if (kind.Length == 0)
        {
            _layer.Visibility = Visibility.Collapsed;
            _layer.Opacity = 1.0;
            return;
        }
        _layer.Visibility = Visibility.Visible;
        try
        {
            if (kind == "aurora") BuildAurora();
            else if (kind == "blueprint") BuildBlueprint();
            else if (kind == "film") BuildFilm();
            else if (kind == "forest") BuildForest();
            else if (kind == "ocean") BuildOcean();
        }
        catch (Exception ex) { Log.Swallow(ex); }
        _layer.Children.Add(_backdrop);
        _layer.Children.Add(_soft);
        _layer.Children.Add(_veil);
        _layer.Children.Add(_edge);
        ApplyMaterialMode();
        ApplySelectionOpacity(false);
        _staticPose = delegate { for (int i = 0; i < _drivers.Count; i++) _drivers[i](0.0); };
        _lastT = -1;
        if (_staticPose != null) _staticPose();
        Relayout();
        if (!_hooked)
        {
            CompositionTarget.Rendering += OnFrame;
            _hooked = true;
        }
    }

    static void OnFrame(object sender, EventArgs e)
    {
        if (_layer == null || !_layer.IsVisible) return;
        if (ThemeFxRuntime.Kind != _kind)
        {
            try { _layer.Dispatcher.BeginInvoke(new Action(Refresh)); } catch (Exception) { }
        }
        if (!ThemeFxRuntime.Active || ThemeFxRuntime.Kind != _kind)
        {
            if (_lastT >= 0)
            {
                _lastT = -1;
                for (int i = 0; i < _drivers.Count; i++) _drivers[i](0.0);
            }
            return;
        }
        double t = _clock.Elapsed.TotalSeconds;
        if (_lastT >= 0 && t - _lastT < 0.033 && t >= _lastT) return;
        _lastT = t;
        for (int i = 0; i < _drivers.Count; i++) _drivers[i](t);
    }

    static void AddCornerGlows(string c1, byte a1, string c2, byte a2, double size, double inset)
    {
        Ellipse[] gs = new Ellipse[4];
        string[] cols = new string[] { c1, c2, c1, c2 };
        byte[] al = new byte[] { a1, a2, a1, a2 };
        for (int i = 0; i < 4; i++)
        {
            Ellipse e = new Ellipse();
            e.Width = size; e.Height = size;
            e.Fill = Blob(C(cols[i]), al[i]);
            e.IsHitTestVisible = false;
            gs[i] = e;
            _edge.Children.Add(e);
        }
        _lays.Add(delegate(double w, double h)
        {
            double x0 = inset - size / 2, y0 = inset - size / 2;
            Canvas.SetLeft(gs[0], x0); Canvas.SetTop(gs[0], y0);
            Canvas.SetLeft(gs[1], w - inset - size / 2); Canvas.SetTop(gs[1], y0);
            Canvas.SetLeft(gs[2], x0); Canvas.SetTop(gs[2], h - inset - size / 2);
            Canvas.SetLeft(gs[3], w - inset - size / 2); Canvas.SetTop(gs[3], h - inset - size / 2);
        });
    }

    // ---------- 极光 Aurora ----------
    static void BuildAurora()
    {
        TranslateTransform a, b, c, d, e;
        AddBlob(_backdrop, C("#22D6DC"), 84, 680, 520, -200, -110, out a);
        AddBlob(_backdrop, C("#A78BFA"), 86, 620, 480, 250, 320, out b);
        AddBlob(_backdrop, C("#5CE1E6"), 74, 560, 440, -140, 660, out c);
        AddBlob(_backdrop, C("#7C6CFF"), 68, 540, 420, 260, 900, out d);
        AddBlob(_backdrop, C("#3DD9C8"), 62, 500, 380, 60, 1180, out e);

        Rectangle rb1 = new Rectangle();
        rb1.Width = 430; rb1.Height = 1600;
        rb1.Fill = Band("#5CE1E6", 112, "#A78BFA", 104);
        rb1.HorizontalAlignment = HorizontalAlignment.Left;
        rb1.VerticalAlignment = VerticalAlignment.Top;
        rb1.Margin = new Thickness(-160, -360, 0, 0);
        rb1.Opacity = 0.72;
        rb1.IsHitTestVisible = false;
        TransformGroup rg1 = new TransformGroup();
        TranslateTransform rb1T = new TranslateTransform();
        rg1.Children.Add(new RotateTransform(-24));
        rg1.Children.Add(rb1T);
        rb1.RenderTransform = rg1;
        _backdrop.Children.Add(rb1);

        Rectangle rb2 = new Rectangle();
        rb2.Width = 360; rb2.Height = 1550;
        rb2.Fill = Band("#A78BFA", 96, "#3DD9C8", 84);
        rb2.HorizontalAlignment = HorizontalAlignment.Left;
        rb2.VerticalAlignment = VerticalAlignment.Top;
        rb2.Margin = new Thickness(250, -380, 0, 0);
        rb2.Opacity = 0.62;
        rb2.IsHitTestVisible = false;
        TransformGroup rg2 = new TransformGroup();
        TranslateTransform rb2T = new TranslateTransform();
        rg2.Children.Add(new RotateTransform(20));
        rg2.Children.Add(rb2T);
        rb2.RenderTransform = rg2;
        _backdrop.Children.Add(rb2);

        // v326: six bright aurora curtains (wide halo + narrow bright core), living on the soft layer
        // so translucent aurora remains visible in live-glass mode too.
        Canvas curtains = MakeCanvas();
        _soft.Children.Add(curtains);
        string[] cc = new string[] { "#5CE1E6", "#A78BFA", "#3DD9C8", "#7C6CFF", "#5CE1E6", "#B8F7FF" };
        double[] cw = new double[] { 96, 126, 104, 136, 90, 72 };
        double[] ch = new double[] { 900, 820, 960, 800, 880, 820 };
        double[] cy = new double[] { -0.16, -0.04, -0.24, 0.03, -0.12, -0.30 };
        Ellipse[] cCore = new Ellipse[6];
        Ellipse[] cHalo = new Ellipse[6];
        TranslateTransform[] cCoreT = new TranslateTransform[6];
        TranslateTransform[] cHaloT = new TranslateTransform[6];
        for (int i = 0; i < 6; i++)
        {
            TranslateTransform tk, th;
            Ellipse core = BlobEl(C(cc[i]), 150, cw[i], ch[i], 0, 0, out tk);
            Ellipse halo = BlobEl(C(cc[i]), 78, cw[i] * 2.9, ch[i] + 160, 0, 0, out th);
            core.Opacity = 0.82;
            halo.Opacity = 0.58;
            cCore[i] = core; cHalo[i] = halo;
            cCoreT[i] = tk; cHaloT[i] = th;
            curtains.Children.Add(halo);
            curtains.Children.Add(core);
        }
        _lays.Add(delegate(double w, double h)
        {
            double span = Math.Max(320.0, w + 120.0);
            for (int i = 0; i < 6; i++)
            {
                double cx = -40.0 + span * i / 5.0;
                Canvas.SetLeft(cCore[i], cx - cCore[i].Width * 0.5);
                Canvas.SetTop(cCore[i], cy[i] * h);
                Canvas.SetLeft(cHalo[i], cx - cHalo[i].Width * 0.5);
                Canvas.SetTop(cHalo[i], cy[i] * h - 80.0);
            }
        });

        TranslateTransform s1, s2;
        AddBlob(_soft, C("#5CE1E6"), 66, 640, 360, -150, -150, out s1);
        AddBlob(_soft, C("#A78BFA"), 60, 560, 330, 220, -140, out s2);

        Rectangle hair = new Rectangle();
        hair.Height = 1.4;
        hair.Fill = Band("#5CE1E6", 160, "#A78BFA", 140);
        hair.Opacity = 0.85;
        _edge.Children.Add(hair);
        _lays.Add(delegate(double w, double h)
        {
            hair.Width = Math.Max(0, w - 36);
            Canvas.SetLeft(hair, 18); Canvas.SetTop(hair, 10);
        });
        AddCornerGlows("#5CE1E6", 40, "#A78BFA", 36, 200, 6);

        _drivers.Add(delegate(double t)
        {
            a.X = Math.Sin(t * 0.19) * 80.0; a.Y = Math.Cos(t * 0.15) * 48.0;
            b.X = Math.Sin(t * 0.14 + 1.6) * 92.0; b.Y = Math.Cos(t * 0.17 + 0.6) * 54.0;
            c.X = Math.Sin(t * 0.11 + 3.0) * 64.0; c.Y = Math.Cos(t * 0.13 + 1.2) * 42.0;
            d.X = Math.Sin(t * 0.13 + 4.2) * 72.0; d.Y = Math.Cos(t * 0.12 + 2.0) * 46.0;
            e.X = Math.Sin(t * 0.10 + 5.1) * 52.0; e.Y = Math.Cos(t * 0.12 + 3.2) * 32.0;
            rb1T.X = Math.Sin(t * 0.12) * 64.0; rb2T.X = Math.Sin(t * 0.10 + 2.0) * 72.0;
            s1.X = Math.Sin(t * 0.15) * 38.0; s1.Y = Math.Cos(t * 0.12) * 20.0;
            s2.X = Math.Sin(t * 0.12 + 1.2) * 34.0; s2.Y = Math.Cos(t * 0.10 + 0.5) * 18.0;
            for (int i = 0; i < 6; i++)
            {
                double ph = i * 1.13;
                double sway = Math.Sin(t * 0.30 + ph) * 38.0 + Math.Sin(t * 0.13 + ph * 2.0) * 18.0;
                double vy = Math.Cos(t * 0.18 + ph) * 16.0;
                cCoreT[i].X = sway; cCoreT[i].Y = vy;
                cHaloT[i].X = sway * 0.85; cHaloT[i].Y = vy;
                double breathe = 0.66 + 0.24 * Math.Sin(t * 0.42 + ph * 1.7);
                cCore[i].Opacity = breathe;
                cHalo[i].Opacity = breathe * 0.72;
            }
        });
    }

    // ---------- 蓝图 Blueprint ----------
    static DrawingBrush BlueprintTiles()
    {
        GeometryGroup minor = new GeometryGroup();
        for (int x = 0; x < 40; x += 8)
            minor.Children.Add(new LineGeometry(new Point(x + 0.5, 0), new Point(x + 0.5, 40)));
        for (int y = 0; y < 40; y += 8)
            minor.Children.Add(new LineGeometry(new Point(0, y + 0.5), new Point(40, y + 0.5)));
        GeometryGroup major = new GeometryGroup();
        major.Children.Add(new LineGeometry(new Point(0, 0.5), new Point(40, 0.5)));
        major.Children.Add(new LineGeometry(new Point(0.5, 0), new Point(0.5, 40)));
        DrawingGroup dg = new DrawingGroup();
        Pen penMinor = new Pen(AB("#6FDFFF", 24), 0.8); penMinor.Freeze();
        Pen penMajor = new Pen(AB("#6FDFFF", 46), 1.0); penMajor.Freeze();
        dg.Children.Add(new GeometryDrawing(null, penMinor, minor));
        dg.Children.Add(new GeometryDrawing(null, penMajor, major));
        dg.Freeze();
        DrawingBrush db = new DrawingBrush(dg);
        db.TileMode = TileMode.Tile;
        db.Viewport = new Rect(0, 0, 40, 40);
        db.ViewportUnits = BrushMappingMode.Absolute;
        db.Stretch = Stretch.None;
        db.Freeze();
        return db;
    }

    static DrawingBrush BlueprintGrain()
    {
        DrawingGroup dg = new DrawingGroup();
        Random rnd = new Random(20270102);
        for (int i = 0; i < 200; i++)
        {
            double x = rnd.NextDouble() * 128.0, y = rnd.NextDouble() * 128.0;
            double sz = rnd.NextDouble() < 0.75 ? 1.0 : 1.5;
            bool light = rnd.NextDouble() < 0.6;
            byte a = (byte)(light ? 6 + rnd.Next(10) : 8 + rnd.Next(10));
            SolidColorBrush sb = new SolidColorBrush(light ? Color.FromArgb(a, 159, 232, 255) : Color.FromArgb(a, 0, 0, 0));
            sb.Freeze();
            RectangleGeometry rg = new RectangleGeometry(new Rect(x, y, sz, sz)); rg.Freeze();
            dg.Children.Add(new GeometryDrawing(sb, null, rg));
        }
        dg.Freeze();
        DrawingBrush db = new DrawingBrush(dg);
        db.TileMode = TileMode.Tile;
        db.Viewport = new Rect(0, 0, 128, 128);
        db.ViewportUnits = BrushMappingMode.Absolute;
        db.Stretch = Stretch.None;
        db.Freeze();
        return db;
    }

    static void BuildBlueprint()
    {
        Rectangle grid = new Rectangle();
        grid.Fill = BlueprintTiles();
        grid.IsHitTestVisible = false;
        TranslateTransform ty = new TranslateTransform();
        grid.RenderTransform = ty;
        _backdrop.Children.Add(grid);

        Rectangle grain = new Rectangle();
        grain.Fill = BlueprintGrain();
        grain.IsHitTestVisible = false;
        grain.Opacity = 0.5;
        _backdrop.Children.Add(grain);

        TranslateTransform s1, s2;
        AddBlob(_soft, C("#6FDFFF"), 34, 560, 340, -180, -130, out s1);
        AddBlob(_soft, C("#2F7FA8"), 40, 560, 380, 230, 720, out s2);

        Rectangle outer = new Rectangle();
        outer.Stroke = AB("#9FE8FF", 120); outer.StrokeThickness = 1.0; outer.Fill = null;
        Rectangle inner = new Rectangle();
        inner.Stroke = AB("#6FDFFF", 62); inner.StrokeThickness = 0.75; inner.Fill = null;
        Canvas dyn = new Canvas();
        _edge.Children.Add(outer); _edge.Children.Add(inner); _edge.Children.Add(dyn);

        _lays.Add(delegate(double w, double h)
        {
            if (w < 80 || h < 80) return;
            outer.Width = w - 20; outer.Height = h - 20;
            Canvas.SetLeft(outer, 10); Canvas.SetTop(outer, 10);
            inner.Width = w - 34; inner.Height = h - 34;
            Canvas.SetLeft(inner, 17); Canvas.SetTop(inner, 17);
            dyn.Children.Clear();
            SolidColorBrush tick = AB("#9FE8FF", 95); tick.Freeze();
            SolidColorBrush tickDim = AB("#9FE8FF", 45); tickDim.Freeze();
            // top + left rulers
            int idx = 0;
            for (double x = 26; x < w - 20; x += 16, idx++)
            {
                bool major = (idx % 4) == 0;
                Line l = new Line();
                l.X1 = x; l.X2 = x; l.Y1 = 10; l.Y2 = 10 + (major ? 9 : 4);
                l.Stroke = major ? tick : tickDim; l.StrokeThickness = major ? 1.0 : 0.7;
                dyn.Children.Add(l);
            }
            idx = 0;
            for (double y = 26; y < h - 20; y += 16, idx++)
            {
                bool major = (idx % 4) == 0;
                Line l = new Line();
                l.Y1 = y; l.Y2 = y; l.X1 = 10; l.X2 = 10 + (major ? 9 : 4);
                l.Stroke = major ? tick : tickDim; l.StrokeThickness = major ? 1.0 : 0.7;
                dyn.Children.Add(l);
            }
            // corner registration crosses
            double[] cx = new double[] { 10, w - 10, 10, w - 10 };
            double[] cy = new double[] { 10, 10, h - 10, h - 10 };
            for (int k = 0; k < 4; k++)
            {
                double dx = (k == 0 || k == 2) ? 1 : -1;
                double dy = (k < 2) ? 1 : -1;
                Line h1 = new Line(); h1.X1 = cx[k] - dx * 4; h1.X2 = cx[k] + dx * 11; h1.Y1 = cy[k]; h1.Y2 = cy[k]; h1.Stroke = tick; h1.StrokeThickness = 1.0; dyn.Children.Add(h1);
                Line v1 = new Line(); v1.Y1 = cy[k] - dy * 4; v1.Y2 = cy[k] + dy * 11; v1.X1 = cx[k]; v1.X2 = cx[k]; v1.Stroke = tick; v1.StrokeThickness = 1.0; dyn.Children.Add(v1);
            }
        });

        _drivers.Add(delegate(double t)
        {
            ty.Y = (t * 40.0 / 26.0) % 40.0;
            s1.X = Math.Sin(t * 0.12) * 20.0; s1.Y = Math.Cos(t * 0.10) * 12.0;
            s2.X = Math.Sin(t * 0.10 + 1.8) * 24.0; s2.Y = Math.Cos(t * 0.11 + 0.7) * 14.0;
        });
    }

    // ---------- 胶片 Film ----------
    static DrawingBrush FilmPerf()
    {
        DrawingGroup dg = new DrawingGroup();
        SolidColorBrush baseB = new SolidColorBrush(Color.FromArgb(168, 12, 8, 6)); baseB.Freeze();
        GeometryDrawing bg = new GeometryDrawing(baseB, null, new RectangleGeometry(new Rect(0, 0, 32, 14))); bg.Freeze();
        dg.Children.Add(bg);
        SolidColorBrush holeB = new SolidColorBrush(Color.FromArgb(168, 242, 222, 193)); holeB.Freeze();
        RectangleGeometry rg = new RectangleGeometry(new Rect(5, 3, 22, 8), 2.5, 2.5); rg.Freeze();
        dg.Children.Add(new GeometryDrawing(holeB, null, rg));
        dg.Freeze();
        DrawingBrush db = new DrawingBrush(dg);
        db.TileMode = TileMode.Tile;
        db.Viewport = new Rect(0, 0, 32, 14);
        db.ViewportUnits = BrushMappingMode.Absolute;
        db.Stretch = Stretch.None;
        db.Freeze();
        return db;
    }

    static DrawingBrush GrainTiles()
    {
        DrawingGroup dg = new DrawingGroup();
        Random rnd = new Random(12202027);
        for (int i = 0; i < 260; i++)
        {
            double x = rnd.NextDouble() * 128.0, y = rnd.NextDouble() * 128.0;
            double sz = rnd.NextDouble() < 0.75 ? 1.0 : 1.6;
            bool light = rnd.NextDouble() < 0.55;
            byte a = (byte)(light ? 8 + rnd.Next(12) : 10 + rnd.Next(16));
            SolidColorBrush sb = new SolidColorBrush(light ? Color.FromArgb(a, 255, 238, 214) : Color.FromArgb(a, 0, 0, 0));
            sb.Freeze();
            RectangleGeometry rg = new RectangleGeometry(new Rect(x, y, sz, sz)); rg.Freeze();
            dg.Children.Add(new GeometryDrawing(sb, null, rg));
        }
        dg.Freeze();
        DrawingBrush db = new DrawingBrush(dg);
        db.TileMode = TileMode.Tile;
        db.Viewport = new Rect(0, 0, 128, 128);
        db.ViewportUnits = BrushMappingMode.Absolute;
        db.Stretch = Stretch.None;
        db.Freeze();
        return db;
    }

    static void BuildFilm()
    {
        Rectangle grain = new Rectangle();
        grain.Fill = GrainTiles();
        grain.IsHitTestVisible = false;
        grain.Opacity = 0.85;
        _backdrop.Children.Add(grain);

        Rectangle vig = new Rectangle();
        RadialGradientBrush vr = new RadialGradientBrush();
        vr.GradientStops.Add(new GradientStop(Color.FromArgb(0, 12, 8, 5), 0.0));
        vr.GradientStops.Add(new GradientStop(Color.FromArgb(0, 12, 8, 5), 0.55));
        vr.GradientStops.Add(new GradientStop(Color.FromArgb(104, 10, 7, 4), 1.0));
        vr.Freeze();
        vig.Fill = vr; vig.IsHitTestVisible = false;
        _backdrop.Children.Add(vig);

        TranslateTransform w1, w2;
        Ellipse warm1 = BlobEl(C("#E6B26B"), 62, 560, 460, 240, -170, out w1);
        Ellipse warm2 = BlobEl(C("#C98A4A"), 34, 460, 380, -160, 760, out w2);
        _backdrop.Children.Add(warm1); _backdrop.Children.Add(warm2);

        TranslateTransform s1, s2;
        AddBlob(_soft, C("#E6B26B"), 46, 560, 400, 250, -180, out s1);
        AddBlob(_soft, C("#D9A05B"), 30, 460, 360, -150, 760, out s2);

        Rectangle perfTop = new Rectangle();
        perfTop.Fill = FilmPerf(); perfTop.Height = 14; perfTop.IsHitTestVisible = false;
        TranslateTransform txTop = new TranslateTransform();
        perfTop.RenderTransform = txTop;
        Rectangle perfBot = new Rectangle();
        perfBot.Fill = FilmPerf(); perfBot.Height = 14; perfBot.IsHitTestVisible = false;
        TranslateTransform txBot = new TranslateTransform();
        perfBot.RenderTransform = txBot;
        _edge.Children.Add(perfTop); _edge.Children.Add(perfBot);

        Rectangle[] lines = new Rectangle[4];
        for (int i = 0; i < 4; i++)
        {
            lines[i] = new Rectangle();
            lines[i].Height = (i % 2 == 0) ? 1.0 : 0.75;
            lines[i].Fill = AB("#E6B26B", (byte)(i % 2 == 0 ? 105 : 58));
            lines[i].IsHitTestVisible = false;
            _edge.Children.Add(lines[i]);
        }
        Canvas dyn = new Canvas();
        _edge.Children.Add(dyn);

        _lays.Add(delegate(double w, double h)
        {
            Canvas.SetLeft(perfTop, -32); Canvas.SetTop(perfTop, 0); perfTop.Width = w + 64;
            Canvas.SetLeft(perfBot, -32); Canvas.SetTop(perfBot, h - 14); perfBot.Width = w + 64;
            for (int i = 0; i < 4; i++)
            {
                lines[i].Width = Math.Max(0, w - 44);
                Canvas.SetLeft(lines[i], 22);
                Canvas.SetTop(lines[i], i == 0 ? 20 : (i == 1 ? 23 : (i == 2 ? h - 23.75 : h - 21)));
            }
            dyn.Children.Clear();
            SolidColorBrush amber = AB("#E6B26B", 120); amber.Freeze();
            double m = 30, len = 12;
            double[] xs = new double[] { m, w - m, m, w - m };
            double[] ys = new double[] { 34, 34, h - 34, h - 34 };
            for (int k = 0; k < 4; k++)
            {
                double dx = (k == 0 || k == 2) ? 1 : -1;
                double dy = (k < 2) ? 1 : -1;
                Line a1 = new Line(); a1.X1 = xs[k]; a1.X2 = xs[k] + dx * len; a1.Y1 = ys[k]; a1.Y2 = ys[k]; a1.Stroke = amber; a1.StrokeThickness = 1.0; dyn.Children.Add(a1);
                Line a2 = new Line(); a2.Y1 = ys[k]; a2.Y2 = ys[k] + dy * len; a2.X1 = xs[k]; a2.X2 = xs[k]; a2.Stroke = amber; a2.StrokeThickness = 1.0; dyn.Children.Add(a2);
            }
        });

        _drivers.Add(delegate(double t)
        {
            double s = (t * 8.0) % 32.0;
            txTop.X = s; txBot.X = -s;
            warm1.Opacity = 0.72 + 0.14 * Math.Sin(t * 0.12);
            warm2.Opacity = 0.65 + 0.12 * Math.Sin(t * 0.10 + 1.5);
            w1.X = Math.Sin(t * 0.10) * 16.0; w2.X = Math.Sin(t * 0.08 + 2.0) * 18.0;
            s1.X = Math.Sin(t * 0.09) * 22.0; s1.Y = Math.Cos(t * 0.08) * 10.0;
            s2.X = Math.Sin(t * 0.08 + 1.3) * 18.0; s2.Y = Math.Cos(t * 0.07 + 0.4) * 8.0;
        });
    }

    // ---------- 森林 Forest ----------
    static Canvas BuildVine(bool right, out TranslateTransform sway)
    {
        Canvas c = new Canvas();
        c.Width = 164; c.Height = 244;
        c.IsHitTestVisible = false;
        sway = new TranslateTransform();
        TransformGroup tg = new TransformGroup();
        if (right) tg.Children.Add(new ScaleTransform(-1, 1, 82, 0));
        tg.Children.Add(sway);
        c.RenderTransform = tg;

        Path stem = new Path();
        stem.Data = Geometry.Parse("M 4,0 C 26,22 40,60 41,102 C 42,146 36,188 58,234");
        stem.Stroke = AB("#6FD49A", 105); stem.StrokeThickness = 2.0;
        stem.StrokeStartLineCap = PenLineCap.Round; stem.StrokeEndLineCap = PenLineCap.Round;
        c.Children.Add(stem);
        Path br1 = new Path();
        br1.Data = Geometry.Parse("M 41,96 C 58,92 76,100 88,116");
        br1.Stroke = AB("#6FD49A", 74); br1.StrokeThickness = 1.3;
        c.Children.Add(br1);
        Path br2 = new Path();
        br2.Data = Geometry.Parse("M 39,156 C 22,162 12,174 6,190");
        br2.Stroke = AB("#6FD49A", 64); br2.StrokeThickness = 1.2;
        c.Children.Add(br2);

        double[][] lv = new double[][] {
            new double[]{ 8, 24, -28, 1.0, 86 }, new double[]{ 24, 44, 30, 0.9, 72 },
            new double[]{ 34, 68, -34, 1.0, 92 }, new double[]{ 46, 92, 38, 0.95, 78 },
            new double[]{ 34, 116, -30, 1.0, 88 }, new double[]{ 46, 140, 34, 0.9, 70 },
            new double[]{ 42, 166, -36, 1.0, 90 }, new double[]{ 52, 192, 30, 0.9, 74 },
            new double[]{ 58, 216, -18, 0.85, 80 },
            new double[]{ 66, 100, 62, 0.85, 66 }, new double[]{ 20, 162, -64, 0.85, 66 }
        };
        for (int i = 0; i < lv.Length; i++)
        {
            Path leaf = new Path();
            leaf.Data = Geometry.Parse("M 0,7 C 5,1 13,0 19,4 C 13,9 6,11 0,7 Z");
            leaf.Fill = AB("#8ADCB3", (byte)lv[i][4]);
            leaf.RenderTransformOrigin = new Point(0.5, 0.5);
            leaf.RenderTransform = new RotateTransform(lv[i][2]);
            leaf.IsHitTestVisible = false;
            Canvas.SetLeft(leaf, lv[i][0]); Canvas.SetTop(leaf, lv[i][1]);
            c.Children.Add(leaf);
        }
        return c;
    }

    static Canvas BuildMoss(int seed, double width, double height)
    {
        Canvas c = new Canvas();
        c.Width = width; c.Height = height;
        c.IsHitTestVisible = false;
        Random rnd = new Random(seed);
        string[] cols = new string[] { "#2F7A56", "#3F8F6A", "#57A87B", "#6FD49A", "#8ADCB3" };
        for (int i = 0; i < 22; i++)
        {
            double rx = rnd.NextDouble();
            double sz = 18 + rnd.NextDouble() * 34;
            double x = rx * width - sz * 0.5;
            double rise = height * (0.15 + 0.42 * rx);
            double y = height - rz0(rnd) * 8 - rise * (0.25 + 0.75 * rnd.NextDouble());
            Ellipse e = new Ellipse();
            e.Width = sz; e.Height = sz * 0.78;
            e.Fill = AB(cols[rnd.Next(cols.Length)], (byte)(76 + rnd.Next(58)));
            e.IsHitTestVisible = false;
            Canvas.SetLeft(e, x); Canvas.SetTop(e, y);
            c.Children.Add(e);
        }
        for (int i = 0; i < 8; i++)
        {
            double sz = 3 + rnd.NextDouble() * 4;
            Ellipse e = new Ellipse();
            e.Width = sz; e.Height = sz;
            e.Fill = AB("#B8F0C2", (byte)(90 + rnd.Next(70)));
            Canvas.SetLeft(e, rnd.NextDouble() * width); Canvas.SetTop(e, height - 8 - rnd.NextDouble() * 28);
            c.Children.Add(e);
        }
        return c;
    }

    static double rz0(Random rnd) { return rnd.NextDouble(); }

    static void BuildForest()
    {
        TranslateTransform a, b, c;
        AddBlob(_backdrop, C("#2E7D5A"), 58, 640, 500, -220, -120, out a);
        AddBlob(_backdrop, C("#5BB78A"), 42, 580, 450, 230, 300, out b);
        AddBlob(_backdrop, C("#1F5C42"), 56, 640, 480, 40, 930, out c);
        TranslateTransform d1, d2;
        AddBlob(_backdrop, C("#B8F0C2"), 26, 520, 360, -120, 120, out d1);
        AddBlob(_backdrop, C("#8ADCB3"), 18, 440, 300, 260, 640, out d2);

        TranslateTransform s1, s2;
        AddBlob(_soft, C("#6FD49A"), 42, 620, 380, -170, -140, out s1);
        AddBlob(_soft, C("#3F8F6A"), 40, 560, 380, 200, 720, out s2);

        TranslateTransform vL, vR;
        Canvas vineL = BuildVine(false, out vL);
        Canvas vineR = BuildVine(true, out vR);
        _edge.Children.Add(vineL); _edge.Children.Add(vineR);

        Canvas mossL = BuildMoss(701, 124, 56);
        Canvas mossR = BuildMoss(902, 124, 56);
        mossL.Opacity = 0.9; mossR.Opacity = 0.9;
        _edge.Children.Add(mossL); _edge.Children.Add(mossR);

        _lays.Add(delegate(double w, double h)
        {
            Canvas.SetLeft(vineL, 0); Canvas.SetTop(vineL, 0);
            Canvas.SetLeft(vineR, w - 164); Canvas.SetTop(vineR, 0);
            Canvas.SetLeft(mossL, 0); Canvas.SetTop(mossL, h - 42);
            Canvas.SetLeft(mossR, w - 124); Canvas.SetTop(mossR, h - 42);
        });

        _drivers.Add(delegate(double t)
        {
            a.X = Math.Sin(t * 0.15) * 42.0; a.Y = Math.Cos(t * 0.12) * 28.0;
            b.X = Math.Sin(t * 0.11 + 2.0) * 48.0; b.Y = Math.Cos(t * 0.14 + 0.8) * 30.0;
            c.X = Math.Sin(t * 0.09 + 4.0) * 34.0; c.Y = Math.Cos(t * 0.10 + 1.6) * 24.0;
            d1.X = Math.Sin(t * 0.14 + 0.6) * 24.0; d1.Y = Math.Cos(t * 0.11) * 12.0;
            d2.X = Math.Sin(t * 0.10 + 2.6) * 26.0; d2.Y = Math.Cos(t * 0.12 + 1.1) * 14.0;
            s1.X = Math.Sin(t * 0.12) * 26.0; s1.Y = Math.Cos(t * 0.10) * 14.0;
            s2.X = Math.Sin(t * 0.10 + 1.4) * 24.0; s2.Y = Math.Cos(t * 0.09 + 0.5) * 12.0;
            vL.Y = Math.Sin(t * 0.28) * 2.0; vR.Y = Math.Sin(t * 0.28 + 1.1) * 2.0;
            mossL.Opacity = 0.86 + 0.06 * Math.Sin(t * 0.24);
            mossR.Opacity = 0.86 + 0.06 * Math.Sin(t * 0.24 + 1.4);
            mossDapple(t);
        });
    }

    static void mossDapple(double t) { }

    // ---------- 海雾 Ocean ----------
    static void BuildOcean()
    {
        TranslateTransform a, b, c;
        AddBlob(_backdrop, C("#5AD1D6"), 46, 620, 480, -180, -110, out a);
        AddBlob(_backdrop, C("#6FDDE0"), 30, 560, 430, 300, 360, out b);
        AddBlob(_backdrop, C("#2C7F95"), 58, 600, 470, 40, 860, out c);

        Rectangle depth = new Rectangle();
        depth.VerticalAlignment = VerticalAlignment.Bottom;
        depth.Height = 250;
        depth.Fill = LinV("#04121C", 0, "#04121C", 150);
        depth.IsHitTestVisible = false;
        _backdrop.Children.Add(depth);

        TranslateTransform s1, s2;
        AddBlob(_soft, C("#5AD1D6"), 42, 620, 380, -170, -150, out s1);
        AddBlob(_soft, C("#2C7F95"), 40, 560, 360, 200, 760, out s2);

        Canvas shafts = MakeCanvas();
        _soft.Children.Add(shafts);

        Canvas bottom = MakeCanvas();
        _edge.Children.Add(bottom);
        TranslateTransform bottomT = new TranslateTransform();
        bottom.RenderTransform = bottomT;

        Rectangle hair = new Rectangle();
        hair.Height = 1.3;
        hair.Fill = Band("#5AD1D6", 150, "#9BE8EE", 120);
        hair.Opacity = 0.85;
        _edge.Children.Add(hair);
        _lays.Add(delegate(double w, double h)
        {
            hair.Width = Math.Max(0, w - 36);
            Canvas.SetLeft(hair, 18); Canvas.SetTop(hair, 10);
        });
        AddCornerGlows("#5AD1D6", 32, "#6FDDE0", 26, 190, 6);

        Canvas motes = MakeCanvas();
        _soft.Children.Add(motes);
        int nM = 26;
        Ellipse[] me = new Ellipse[nM];
        TranslateTransform[] mt = new TranslateTransform[nM];
        double[] fx = new double[nM], fy = new double[nM], ph = new double[nM], sp = new double[nM];
        Random mr = new Random(31337);
        for (int i = 0; i < nM; i++)
        {
            double sz = 1.6 + mr.NextDouble() * 2.6;
            Ellipse e = new Ellipse();
            e.Width = sz; e.Height = sz;
            e.Fill = AB(i % 3 == 0 ? "#B8F7FF" : "#7FEAF0", (byte)(46 + mr.Next(70)));
            e.IsHitTestVisible = false;
            TranslateTransform tt = new TranslateTransform();
            e.RenderTransform = tt;
            me[i] = e; mt[i] = tt;
            fx[i] = mr.NextDouble(); fy[i] = 0.08 + mr.NextDouble() * 0.82;
            ph[i] = mr.NextDouble() * 6.28; sp[i] = 0.5 + mr.NextDouble() * 0.9;
            motes.Children.Add(e);
        }

        List<Polygon> shaftPolys = new List<Polygon>();
        List<TranslateTransform> shaftTs = new List<TranslateTransform>();
        List<RotateTransform> shaftRs = new List<RotateTransform>();
        _lays.Add(delegate(double w, double h)
        {
            if (w < 80 || h < 80) return;
            shafts.Children.Clear();
            shaftPolys.Clear(); shaftTs.Clear(); shaftRs.Clear();
            for (int i = 0; i < 5; i++)
            {
                double tx = w * (0.08 + 0.14 * i) + (i % 2) * 16.0;
                double tw = 26 + (i % 2) * 12;
                double drop = 90 + (i % 3) * 26;
                Polygon p = new Polygon();
                p.Fill = LinV("#6FDDE0", (byte)(38 + (i % 2) * 10), "#2C7F95", 0);
                p.Points = new PointCollection(new Point[] {
                    new Point(tx, 0), new Point(tx + tw, 0),
                    new Point(tx + tw + drop, h * 0.78), new Point(tx + drop, h * 0.78)
                });
                p.Opacity = 0.68;
                p.IsHitTestVisible = false;
                TranslateTransform st = new TranslateTransform();
                RotateTransform sr = new RotateTransform(0, tx + tw * 0.5, 0);
                TransformGroup tg = new TransformGroup();
                tg.Children.Add(sr);
                tg.Children.Add(st);
                p.RenderTransform = tg;
                shafts.Children.Add(p);
                shaftPolys.Add(p); shaftTs.Add(st); shaftRs.Add(sr);
            }
            bottom.Children.Clear();
            double[] ys = new double[] { h - 20, h - 34, h - 50 };
            for (int k = 0; k < 3; k++)
            {
                double y = ys[k];
                StreamGeometry sg = new StreamGeometry();
                using (StreamGeometryContext ctx = sg.Open())
                {
                    ctx.BeginFigure(new Point(0, y + 4), false, false);
                    ctx.BezierTo(new Point(w * 0.18, y - 7), new Point(w * 0.32, y + 10), new Point(w * 0.5, y + 1), true, false);
                    ctx.BezierTo(new Point(w * 0.68, y - 8), new Point(w * 0.82, y + 9), new Point(w, y - 1), true, false);
                }
                sg.Freeze();
                Path wp = new Path();
                wp.Data = sg;
                wp.Stroke = AB("#7FEAF0", (byte)(26 + k * 12));
                wp.StrokeThickness = 1.0 + k * 0.15;
                wp.IsHitTestVisible = false;
                bottom.Children.Add(wp);
            }
            for (int i = 0; i < nM; i++)
            {
                Canvas.SetLeft(me[i], fx[i] * w);
                Canvas.SetTop(me[i], fy[i] * h);
            }
        });

        _drivers.Add(delegate(double t)
        {
            a.X = Math.Sin(t * 0.14) * 52.0; a.Y = Math.Cos(t * 0.11) * 34.0;
            b.X = Math.Sin(t * 0.10 + 2.2) * 60.0; b.Y = Math.Cos(t * 0.13 + 0.5) * 36.0;
            c.X = Math.Sin(t * 0.09 + 4.0) * 40.0; c.Y = Math.Cos(t * 0.10 + 1.8) * 26.0;
            s1.X = Math.Sin(t * 0.12) * 30.0; s1.Y = Math.Cos(t * 0.10) * 16.0;
            s2.X = Math.Sin(t * 0.09 + 1.7) * 26.0; s2.Y = Math.Cos(t * 0.09 + 0.6) * 14.0;
            // v326: each sea shaft gets its own slow sway + leaning, so the light beams visibly breathe.
            for (int i = 0; i < shaftTs.Count; i++)
            {
                double p = i * 1.27 + 0.4;
                shaftTs[i].X = Math.Sin(t * 0.38 + p) * 15.0 + Math.Sin(t * 0.17 + p * 0.6) * 6.0;
                shaftTs[i].Y = Math.Cos(t * 0.22 + p) * 3.0;
                shaftRs[i].Angle = Math.Sin(t * 0.31 + p) * 1.6;
                double breathe = 0.68 + 0.18 * Math.Sin(t * 0.52 + p * 1.8);
                shaftPolys[i].Opacity = Math.Max(0.34, Math.Min(0.90, breathe));
            }
            shafts.Opacity = 0.86 + 0.14 * Math.Sin(t * 0.45);
            for (int i = 0; i < nM; i++)
            {
                mt[i].X = Math.Sin(t * 0.32 * sp[i] + ph[i]) * 12.0;
                double drift = (t * 0.010 * sp[i] + ph[i] * 0.3) % 1.0;
                mt[i].Y = -drift * 64.0 - 30.0;
            }
            bottomT.X = Math.Sin(t * 0.36) * 9.0;
            bottomT.Y = Math.Cos(t * 0.27) * 2.0;
        });
    }
}

// ------------------------------ selection shapes ------------------------------
static class ThemeSkin
{
    sealed class CardState
    {
        public FrameworkElement Layer;
        public string Kind;
    }

    static ConditionalWeakTable<Border, CardState> States = new ConditionalWeakTable<Border, CardState>();

    static SolidColorBrush B(string hex)
    {
        try
        {
            SolidColorBrush b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }
        catch (Exception) { return null; }
    }

    static Color C(string hex)
    {
        try { return (Color)ColorConverter.ConvertFromString(hex); }
        catch (Exception) { return Colors.Transparent; }
    }

    static DropShadowEffect Glow(Color c, double blur, double opacity)
    {
        DropShadowEffect e = new DropShadowEffect();
        e.Color = c;
        e.BlurRadius = blur;
        e.ShadowDepth = 0;
        e.Direction = 270;
        e.Opacity = opacity;
        return e;
    }

    static Path Bracket(Brush stroke, double size, bool flipX, bool flipY)
    {
        TransformGroup tg = new TransformGroup();
        if (flipX) { ScaleTransform sx = new ScaleTransform(-1, 1); tg.Children.Add(sx); }
        if (flipY) { ScaleTransform sy = new ScaleTransform(1, -1); tg.Children.Add(sy); }
        Path p = new Path();
        p.Data = Geometry.Parse("M 0," + size.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)
            + " L 0,0 L " + size.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + ",0");
        p.Stroke = stroke;
        p.StrokeThickness = 1.5;
        p.StrokeStartLineCap = PenLineCap.Square;
        p.StrokeEndLineCap = PenLineCap.Square;
        p.Width = size; p.Height = size;
        p.Stretch = Stretch.None;
        p.IsHitTestVisible = false;
        if (tg.Children.Count > 0) p.RenderTransform = tg;
        return p;
    }

    static Border Hole(double w, double h, Brush fill, double marginRight, double marginTop)
    {
        Border hb = new Border();
        hb.Width = w; hb.Height = h;
        hb.CornerRadius = new CornerRadius(1);
        hb.Background = fill;
        hb.Margin = new Thickness(0, marginTop, marginRight, 0);
        hb.IsHitTestVisible = false;
        return hb;
    }

    static Path Leaf(double size, Brush fill)
    {
        Path p = new Path();
        p.Data = Geometry.Parse("M 0,10 C 0,3 5,0 11,0 C 11,7 7,11 0,10 Z");
        p.Fill = fill;
        p.Width = 11; p.Height = 10;
        p.Stretch = Stretch.Uniform;
        p.IsHitTestVisible = false;
        return p;
    }

    static FrameworkElement BuildDecor(Border b, string kind)
    {
        bool row = b.Width > 300.0;
        Grid layer = new Grid();
        layer.IsHitTestVisible = false;
        layer.HorizontalAlignment = HorizontalAlignment.Stretch;
        layer.VerticalAlignment = VerticalAlignment.Stretch;
        if (row) layer.Margin = new Thickness(-12, 0, -12, 0);

        if (kind == "blueprint")
        {
            Brush cy = B("#63D6F7");
            if (row)
            {
                Border bar = new Border();
                bar.Width = 2; bar.Height = 14;
                bar.CornerRadius = new CornerRadius(1);
                bar.Background = cy;
                bar.HorizontalAlignment = HorizontalAlignment.Left;
                bar.VerticalAlignment = VerticalAlignment.Center;
                bar.Margin = new Thickness(4, 0, 0, 0);
                layer.Children.Add(bar);
            }
            else
            {
                double sz = b.Width < 90 ? 8.0 : 12.0;
                Path tl = Bracket(cy, sz, false, false);
                tl.HorizontalAlignment = HorizontalAlignment.Left; tl.VerticalAlignment = VerticalAlignment.Top;
                tl.Margin = new Thickness(4, 4, 0, 0);
                Path tr = Bracket(cy, sz, true, false);
                tr.HorizontalAlignment = HorizontalAlignment.Right; tr.VerticalAlignment = VerticalAlignment.Top;
                tr.Margin = new Thickness(0, 4, 4, 0);
                Path br = Bracket(cy, sz, true, true);
                br.HorizontalAlignment = HorizontalAlignment.Right; br.VerticalAlignment = VerticalAlignment.Bottom;
                br.Margin = new Thickness(0, 0, 4, 4);
                Path bl = Bracket(cy, sz, false, true);
                bl.HorizontalAlignment = HorizontalAlignment.Left; bl.VerticalAlignment = VerticalAlignment.Bottom;
                bl.Margin = new Thickness(4, 0, 0, 4);
                layer.Children.Add(tl); layer.Children.Add(tr); layer.Children.Add(br); layer.Children.Add(bl);
            }
        }
        else if (kind == "film")
        {
            Border inner = new Border();
            inner.Margin = new Thickness(3);
            inner.BorderBrush = B("#BFD6C1A6");
            inner.BorderThickness = new Thickness(1);
            inner.CornerRadius = new CornerRadius(row ? 4 : 5);
            inner.IsHitTestVisible = false;
            layer.Children.Add(inner);
            Brush holeBrush = B("#CCF5E9D6");
            if (row)
            {
                StackPanel lp = new StackPanel();
                lp.Orientation = Orientation.Vertical;
                lp.HorizontalAlignment = HorizontalAlignment.Left;
                lp.VerticalAlignment = VerticalAlignment.Center;
                lp.Margin = new Thickness(4, 0, 0, 0);
                for (int i = 0; i < 3; i++)
                {
                    Border hb = Hole(3, 6, holeBrush, 0, i == 0 ? 0 : 2);
                    hb.VerticalAlignment = VerticalAlignment.Center;
                    lp.Children.Add(hb);
                }
                layer.Children.Add(lp);
                StackPanel rp = new StackPanel();
                rp.Orientation = Orientation.Vertical;
                rp.HorizontalAlignment = HorizontalAlignment.Right;
                rp.VerticalAlignment = VerticalAlignment.Center;
                rp.Margin = new Thickness(0, 0, 4, 0);
                for (int i = 0; i < 3; i++)
                {
                    Border hb = Hole(3, 6, holeBrush, 0, i == 0 ? 0 : 2);
                    hb.VerticalAlignment = VerticalAlignment.Center;
                    rp.Children.Add(hb);
                }
                layer.Children.Add(rp);
            }
            else
            {
                StackPanel tp = new StackPanel();
                tp.Orientation = Orientation.Horizontal;
                tp.HorizontalAlignment = HorizontalAlignment.Center;
                tp.VerticalAlignment = VerticalAlignment.Top;
                tp.Margin = new Thickness(0, 4, 0, 0);
                for (int i = 0; i < 3; i++) tp.Children.Add(Hole(6, 3, holeBrush, i == 2 ? 0 : 6, 0));
                layer.Children.Add(tp);
                StackPanel bp = new StackPanel();
                bp.Orientation = Orientation.Horizontal;
                bp.HorizontalAlignment = HorizontalAlignment.Center;
                bp.VerticalAlignment = VerticalAlignment.Bottom;
                bp.Margin = new Thickness(0, 0, 0, 4);
                for (int i = 0; i < 3; i++) bp.Children.Add(Hole(6, 3, holeBrush, i == 2 ? 0 : 6, 0));
                layer.Children.Add(bp);
            }
        }
        else if (kind == "forest")
        {
            if (row)
            {
                Border bar = new Border();
                bar.Width = 2; bar.Height = 24;
                bar.CornerRadius = new CornerRadius(1);
                bar.Background = B("#8ADCB3");
                bar.Opacity = 0.85;
                bar.HorizontalAlignment = HorizontalAlignment.Left;
                bar.VerticalAlignment = VerticalAlignment.Center;
                bar.Margin = new Thickness(4, 0, 0, 0);
                layer.Children.Add(bar);
            }
            else
            {
                Path leaf = Leaf(10, B("#5BB78A"));
                leaf.Width = b.Width < 90 ? 8 : 11; leaf.Height = b.Width < 90 ? 7 : 10;
                leaf.HorizontalAlignment = HorizontalAlignment.Left;
                leaf.VerticalAlignment = VerticalAlignment.Top;
                leaf.Margin = new Thickness(3, -1, 0, 0);
                RotateTransform rt = new RotateTransform(-22, 0.5, 0.8);
                leaf.RenderTransform = rt;
                layer.Children.Add(leaf);
            }
        }
        else if (kind == "ocean")
        {
            Border line = new Border();
            line.Height = 1.2;
            line.Background = B("#6FDDE0");
            line.Opacity = 0.85;
            line.HorizontalAlignment = HorizontalAlignment.Stretch;
            line.VerticalAlignment = VerticalAlignment.Top;
            line.Margin = new Thickness(10, 1, 10, 0);
            line.IsHitTestVisible = false;
            layer.Children.Add(line);
            if (row)
            {
                Border bar = new Border();
                bar.Width = 2; bar.Height = 18;
                bar.CornerRadius = new CornerRadius(1);
                bar.Background = B("#5AD1D6");
                bar.HorizontalAlignment = HorizontalAlignment.Left;
                bar.VerticalAlignment = VerticalAlignment.Center;
                bar.Margin = new Thickness(4, 0, 0, 0);
                layer.Children.Add(bar);
            }
        }
        return layer;
    }

    internal static void ApplyCard(Border b, bool selected, bool locate)
    {
        if (b == null) return;
        // v311: 用户定案——不要卡片外框、底板变色、外光晕与卡片级装饰；
        // 选中反馈只留在图标本体（ThemeIconFx 动效 + SelGlow 呼吸光点），定位强调/标签仍按原逻辑。
        CardState old;
        if (States.TryGetValue(b, out old) && old.Layer != null) old.Layer.Visibility = Visibility.Collapsed;
    }

    // v310: 定位标签主题化（保持「已定位 · 新文件/新文件夹」文案；只换形态/配色）
    internal static void ApplyPill(Border pill, TextBlock txt)
    {
        if (pill == null) return;
        string kind = ThemeFxRuntime.Kind;
        if (kind.Length == 0)
        {
            pill.Background = UiTheme.Accent;
            pill.BorderBrush = null;
            pill.BorderThickness = new Thickness(0);
            pill.CornerRadius = new CornerRadius(Ui.RSm);
            if (txt != null) txt.Foreground = UiTheme.OnAccent;
            return;
        }
        if (kind == "aurora")
        {
            LinearGradientBrush lg = new LinearGradientBrush(C("#7FEFF2"), C("#A082FF"), 0);
            lg.Freeze();
            pill.Background = lg;
            pill.BorderBrush = null;
            pill.BorderThickness = new Thickness(0);
            pill.CornerRadius = new CornerRadius(10);
            if (txt != null) txt.Foreground = B("#061820");
        }
        else if (kind == "blueprint")
        {
            pill.Background = B("#0B2138");
            pill.BorderBrush = B("#63D6F7");
            pill.BorderThickness = new Thickness(1);
            pill.CornerRadius = new CornerRadius(1);
            if (txt != null) txt.Foreground = B("#63D6F7");
        }
        else if (kind == "film")
        {
            pill.Background = B("#E0A458");
            pill.BorderBrush = B("#F5E7D3");
            pill.BorderThickness = new Thickness(1);
            pill.CornerRadius = new CornerRadius(3);
            if (txt != null) txt.Foreground = B("#120C08");
        }
        else if (kind == "forest")
        {
            pill.Background = B("#1F4433");
            pill.BorderBrush = B("#5BB78A");
            pill.BorderThickness = new Thickness(1);
            pill.CornerRadius = new CornerRadius(10);
            if (txt != null) txt.Foreground = B("#EAFBF2");
        }
        else if (kind == "ocean")
        {
            pill.Background = B("#0E3A40");
            pill.BorderBrush = B("#5AD1D6");
            pill.BorderThickness = new Thickness(1);
            pill.CornerRadius = new CornerRadius(10);
            if (txt != null) txt.Foreground = B("#E6FBFD");
        }
    }

    internal static void OnFxSettingChanged()
    {
        ThemeAmbientLayer.Refresh();
    }

    internal static void RefreshAll()
    {
        // 主题包/主题切换后强制重建装饰层：清空缓存，后续 ApplyCard 会按新 kind 重建
        States = new ConditionalWeakTable<Border, CardState>();
    }
}

// ------------------------------ icon micro fx ------------------------------
static class ThemeIconFx
{
    sealed class IconState
    {
        public FrameworkElement Layer;
        public string Kind;
        public bool WasSelected;
        public bool PlayedActive;
        public Action Play;
        public Action Stop;
        public Action Final;
        public Action Release;
        public Action Relayout;
        public Action Unhook;
        // v314: 极光结构探针 / 蓝图无缝扫描与真实布局边界 / 测试辅助
        public int AuroraElements;
        public bool AuroraHorizontal;
        public double AuroraMaxOpacity;
        public bool ScanSeamless;
        public Border ScanLine;
        public DoubleAnimationUsingKeyFrames ScanYAnim;
        public DoubleAnimationUsingKeyFrames ScanOAnim;
        public double ScanSpan;
        public double BpLeft, BpTop, BpRight, BpBottom;
        public double BpIconCx, BpIconCy;
    }

    static ConditionalWeakTable<Grid, IconState> States = new ConditionalWeakTable<Grid, IconState>();
    static readonly DependencyProperty OceanRotateFlagProperty =
        DependencyProperty.RegisterAttached("OceanRotateFlag", typeof(bool), typeof(ThemeIconFx), new PropertyMetadata(false));
    // v314: 跟踪持有 layer 的 host（弱引用），供实时主题切换一次性释放旧特效层
    static readonly List<WeakReference> TrackedHosts = new List<WeakReference>();

    static bool QaFxLogOn()
    {
        try { return Environment.GetEnvironmentVariable("DESKDRAWER_QA_FX") == "1"; }
        catch (Exception) { return false; }
    }

    static void TrackHost(Grid host)
    {
        if (host == null) return;
        for (int i = TrackedHosts.Count - 1; i >= 0; i--)
        {
            Grid g = TrackedHosts[i].Target as Grid;
            if (g == null || object.ReferenceEquals(g, host)) TrackedHosts.RemoveAt(i);
        }
        TrackedHosts.Add(new WeakReference(host));
    }

    static void UntrackHost(Grid host)
    {
        if (host == null) return;
        for (int i = TrackedHosts.Count - 1; i >= 0; i--)
        {
            Grid g = TrackedHosts[i].Target as Grid;
            if (g == null || object.ReferenceEquals(g, host)) TrackedHosts.RemoveAt(i);
        }
    }

    static void ReleaseState(Grid host, IconState st)
    {
        if (st == null) return;
        try { if (st.Stop != null) st.Stop(); } catch (Exception) { }
        try { if (st.Final != null) st.Final(); } catch (Exception) { }
        try { if (st.Release != null) st.Release(); } catch (Exception) { }
        try { if (st.Unhook != null) st.Unhook(); } catch (Exception) { }
        try
        {
            if (st.Layer != null && st.Layer.Parent is Panel) ((Panel)st.Layer.Parent).Children.Remove(st.Layer);
        }
        catch (Exception) { }
        st.WasSelected = false;
        st.PlayedActive = false;
    }

    static void DropHost(Grid host)
    {
        if (host == null) return;
        IconState st;
        if (States.TryGetValue(host, out st))
        {
            ReleaseState(host, st);
            States.Remove(host);
        }
        UntrackHost(host);
    }

    // v314: 实时主题切换时释放全部 host 的旧主题 layer / Transform / 动画；返回释放的 host 数
    internal static int ReleaseAll()
    {
        int n = 0;
        List<Grid> hosts = new List<Grid>();
        for (int i = 0; i < TrackedHosts.Count; i++)
        {
            Grid g = TrackedHosts[i].Target as Grid;
            if (g != null) hosts.Add(g);
        }
        for (int i = 0; i < hosts.Count; i++)
        {
            IconState st;
            if (States.TryGetValue(hosts[i], out st))
            {
                string oldKind = st != null ? st.Kind : "";
                ReleaseState(hosts[i], st);
                States.Remove(hosts[i]);
                n++;
                if (QaFxLogOn()) Log.Write("fx layer release host=" + hosts[i].GetType().Name + " kind=" + oldKind);
            }
        }
        TrackedHosts.Clear();
        return n;
    }

    static SolidColorBrush B(string hex)
    {
        try
        {
            SolidColorBrush b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }
        catch (Exception) { return null; }
    }

    static Color C(string hex)
    {
        try { return (Color)ColorConverter.ConvertFromString(hex); }
        catch (Exception) { return Colors.Transparent; }
    }

    static DropShadowEffect Glow(Color c, double blur, double opacity)
    {
        DropShadowEffect e = new DropShadowEffect();
        e.Color = c; e.BlurRadius = blur; e.ShadowDepth = 0; e.Direction = 270; e.Opacity = opacity;
        return e;
    }

    static void Clear(DependencyObject o, DependencyProperty prop)
    {
        if (o is UIElement) ((UIElement)o).BeginAnimation(prop, null);
        else if (o is Animatable) ((Animatable)o).BeginAnimation(prop, null);
    }

    static SineEase EaseSine()
    {
        SineEase e = new SineEase();
        e.EasingMode = EasingMode.EaseInOut;
        return e;
    }

    static DoubleAnimation Forever(double from, double to, double ms, bool autoReverse, double beginMs)
    {
        DoubleAnimation a = new DoubleAnimation(from, to, new Duration(TimeSpan.FromMilliseconds(ms)));
        a.AutoReverse = autoReverse;
        a.RepeatBehavior = RepeatBehavior.Forever;
        a.EasingFunction = EaseSine();
        if (beginMs > 0) a.BeginTime = TimeSpan.FromMilliseconds(beginMs);
        return a;
    }

    static Canvas MakeCanvas(double w, double h)
    {
        Canvas c = new Canvas();
        c.Width = w; c.Height = h;
        c.HorizontalAlignment = HorizontalAlignment.Left;
        c.VerticalAlignment = VerticalAlignment.Top;
        c.IsHitTestVisible = false;
        return c;
    }

    static FrameworkElement FindIcon(Grid host, FrameworkElement glow)
    {
        for (int i = host.Children.Count - 1; i >= 0; i--)
        {
            FrameworkElement fe = host.Children[i] as FrameworkElement;
            if (fe == null || object.ReferenceEquals(fe, glow)) continue;
            if (fe is Image) return fe;
        }
        for (int i = host.Children.Count - 1; i >= 0; i--)
        {
            FrameworkElement fe = host.Children[i] as FrameworkElement;
            if (fe != null && !object.ReferenceEquals(fe, glow)) return fe;
        }
        return null;
    }

    static void HostSize(Grid host, FrameworkElement icon, out double w, out double h)
    {
        w = 0; h = 0;
        if (!double.IsNaN(host.Width) && host.Width > 0) w = host.Width;
        else if (host.ActualWidth > 0) w = host.ActualWidth;
        else if (host.Parent is FrameworkElement && !double.IsNaN(((FrameworkElement)host.Parent).Width) && ((FrameworkElement)host.Parent).Width > 0) w = ((FrameworkElement)host.Parent).Width;
        else if (icon != null && !double.IsNaN(icon.Width) && icon.Width > 0) w = Math.Max(icon.Width + 12.0, 40.0);
        if (w <= 0) w = 52.0;

        if (!double.IsNaN(host.Height) && host.Height > 0) h = host.Height;
        else if (host.ActualHeight > 0) h = host.ActualHeight;
        else if (host.Parent is FrameworkElement && !double.IsNaN(((FrameworkElement)host.Parent).Height) && ((FrameworkElement)host.Parent).Height > 0) h = ((FrameworkElement)host.Parent).Height;
        else if (icon != null && !double.IsNaN(icon.Height) && icon.Height > 0) h = Math.Max(icon.Height + 12.0, 40.0);
        if (h <= 0) h = w;
    }

    static Rect IconRect(Grid host, FrameworkElement icon, double w, double h)
    {
        if (icon == null)
        {
            double fw = Math.Min(40.0, w), fh = Math.Min(40.0, h);
            return new Rect(Math.Max(0, (w - fw) / 2.0), Math.Max(0, (h - fh) / 2.0), fw, fh);
        }
        double iw = !double.IsNaN(icon.Width) && icon.Width > 0 ? icon.Width : (icon.ActualWidth > 0 ? icon.ActualWidth : 40.0);
        double ih = !double.IsNaN(icon.Height) && icon.Height > 0 ? icon.Height : (icon.ActualHeight > 0 ? icon.ActualHeight : iw);
        double x = Math.Max(0, (w - iw) / 2.0), y = Math.Max(0, (h - ih) / 2.0);
        try
        {
            if (host.IsArrangeValid && icon.IsArrangeValid)
            {
                Point p = icon.TranslatePoint(new Point(0, 0), host);
                if (!double.IsNaN(p.X) && !double.IsNaN(p.Y) && p.X >= -1 && p.Y >= -1 && p.X + iw <= w + 2 && p.Y + ih <= h + 2)
                { x = p.X; y = p.Y; }
            }
        }
        catch (Exception) { }
        return new Rect(x, y, Math.Min(iw, w), Math.Min(ih, h));
    }

    // v314: 真实布局边界——Arrange/Loaded 后按图标到宿主的真实变换矩形定位蓝图四角框
    static bool TryActualIconRect(Grid host, FrameworkElement icon, out Rect r, out double w, out double h)
    {
        r = Rect.Empty; w = 0; h = 0;
        if (host == null || icon == null) return false;
        try
        {
            double hw = host.ActualWidth, hh = host.ActualHeight;
            if (hw <= 0.5 || hh <= 0.5) return false;
            double iw = icon.ActualWidth, ih = icon.ActualHeight;
            if (iw <= 0.5 || ih <= 0.5) return false;
            Rect b = icon.TransformToAncestor(host).TransformBounds(new Rect(0, 0, iw, ih));
            if (b.Width <= 0.5 || b.Height <= 0.5) return false;
            w = hw; h = hh; r = b;
            return true;
        }
        catch (Exception) { return false; }
    }

    static void ApplyCorner(Path p, double size, double x, double y, bool flipX, bool flipY)
    {
        if (p == null) return;
        string sz = size.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        p.Width = size;
        p.Height = size;
        p.Data = Geometry.Parse("M 0," + sz + " L 0,0 L " + sz + ",0");
        p.Stretch = Stretch.None;
        p.RenderTransform = new ScaleTransform(flipX ? -1 : 1, flipY ? -1 : 1);
        Canvas.SetLeft(p, x);
        Canvas.SetTop(p, y);
    }

    static bool IsOceanRotate(RotateTransform rt)
    {
        return rt != null && (bool)rt.GetValue(OceanRotateFlagProperty);
    }

    static RotateTransform FindOceanRotate(FrameworkElement icon)
    {
        if (icon == null) return null;
        RotateTransform rt = icon.RenderTransform as RotateTransform;
        if (IsOceanRotate(rt)) return rt;
        TransformGroup tg = icon.RenderTransform as TransformGroup;
        if (tg != null)
        {
            for (int i = 0; i < tg.Children.Count; i++)
            {
                RotateTransform r = tg.Children[i] as RotateTransform;
                if (IsOceanRotate(r)) return r;
            }
        }
        return null;
    }

    static RotateTransform EnsureOceanRotate(FrameworkElement icon)
    {
        if (icon == null) return null;
        RotateTransform existing = FindOceanRotate(icon);
        if (existing != null) { icon.RenderTransformOrigin = new Point(0.5, 0.5); return existing; }
        RotateTransform rt = new RotateTransform(0);
        rt.SetValue(OceanRotateFlagProperty, true);
        Transform cur = icon.RenderTransform;
        TransformGroup tg = cur as TransformGroup;
        if (tg != null && !tg.IsFrozen) tg.Children.Add(rt);
        else
        {
            TransformGroup ng = new TransformGroup();
            if (cur != null)
            {
                Transform copy = cur.IsFrozen ? (Transform)cur.Clone() : cur;
                ng.Children.Add(copy);
            }
            ng.Children.Add(rt);
            icon.RenderTransform = ng;
        }
        icon.RenderTransformOrigin = new Point(0.5, 0.5);
        return rt;
    }

    static void DetachOceanRotate(FrameworkElement icon)
    {
        RotateTransform rt = FindOceanRotate(icon);
        if (rt == null) return;
        Clear(rt, RotateTransform.AngleProperty);
        Transform cur = icon.RenderTransform;
        if (object.ReferenceEquals(cur, rt)) { icon.RenderTransform = null; return; }
        TransformGroup tg = cur as TransformGroup;
        if (tg != null && !tg.IsFrozen)
        {
            tg.Children.Remove(rt);
            if (tg.Children.Count == 0) icon.RenderTransform = null;
        }
    }

    // v314: 海雾摇晃幅度 ±2.4° → ±4.6°，周期 3200ms → 3400ms，切换柔和且持续可辨
    internal const double OceanSwingDegrees = 4.6;
    internal const int OceanCycleMs = 3400;
    static DoubleAnimationUsingKeyFrames LastOceanAnim;

    static void PlayOceanRock(FrameworkElement icon)
    {
        RotateTransform rt = EnsureOceanRotate(icon);
        if (rt == null) return;
        Clear(rt, RotateTransform.AngleProperty);
        rt.Angle = 0;
        DoubleAnimationUsingKeyFrames a = new DoubleAnimationUsingKeyFrames();
        a.Duration = new Duration(TimeSpan.FromMilliseconds(OceanCycleMs));
        a.RepeatBehavior = RepeatBehavior.Forever;
        KeySpline soft = new KeySpline(0.42, 0.0, 0.58, 1.0);
        double sw = OceanSwingDegrees;
        a.KeyFrames.Add(new SplineDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(0)), soft));
        a.KeyFrames.Add(new SplineDoubleKeyFrame(sw, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(850)), soft));
        a.KeyFrames.Add(new SplineDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1700)), soft));
        a.KeyFrames.Add(new SplineDoubleKeyFrame(-sw, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(2550)), soft));
        a.KeyFrames.Add(new SplineDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(OceanCycleMs)), soft));
        LastOceanAnim = a;
        rt.BeginAnimation(RotateTransform.AngleProperty, a);
    }

    internal static bool OceanAnimSpecForTest(out double maxAbs, out bool hasDiscrete, out int cycleMs)
    {
        maxAbs = 0; hasDiscrete = false; cycleMs = 0;
        DoubleAnimationUsingKeyFrames a = LastOceanAnim;
        if (a == null) return false;
        cycleMs = (int)Math.Round(a.Duration.TimeSpan.TotalMilliseconds);
        foreach (DoubleKeyFrame k in a.KeyFrames)
        {
            if (k is DiscreteDoubleKeyFrame) hasDiscrete = true;
            double v = 0;
            DoubleKeyFrame dk = k as DoubleKeyFrame;
            if (dk != null) v = Math.Abs(dk.Value);
            if (v > maxAbs) maxAbs = v;
        }
        return a.RepeatBehavior == RepeatBehavior.Forever;
    }

    static void StopOceanRock(FrameworkElement icon)
    {
        RotateTransform rt = FindOceanRotate(icon);
        if (rt != null) { Clear(rt, RotateTransform.AngleProperty); rt.Angle = 0; }
        DetachOceanRotate(icon);
    }

    static Canvas AuroraRibbon(double hostW, double hostH, double x, double top, double bottom, double amp, double thick,
        string[] colors, double[] stops, out TranslateTransform tx, out SkewTransform sk)
    {
        Canvas root = new Canvas();
        root.Width = hostW; root.Height = hostH;
        root.IsHitTestVisible = false;
        root.RenderTransformOrigin = new Point(0.5, 0.5);
        TransformGroup tg = new TransformGroup();
        sk = new SkewTransform(0, 0);
        tx = new TranslateTransform(0, 0);
        tg.Children.Add(sk); tg.Children.Add(tx);
        root.RenderTransform = tg;

        double span = bottom - top;
        PathFigure fig = new PathFigure();
        fig.StartPoint = new Point(x, top);
        fig.Segments.Add(new BezierSegment(new Point(x + amp, top + span * 0.30), new Point(x - amp, top + span * 0.68), new Point(x + amp * 0.25, bottom), true));
        fig.IsClosed = false; fig.IsFilled = false;
        PathGeometry geo = new PathGeometry();
        geo.Figures.Add(fig);
        geo.Freeze();

        LinearGradientBrush lg = new LinearGradientBrush();
        lg.StartPoint = new Point(0.5, 0); lg.EndPoint = new Point(0.5, 1);
        for (int i = 0; i < colors.Length && i < stops.Length; i++) lg.GradientStops.Add(new GradientStop(C(colors[i]), stops[i]));
        lg.Freeze();

        Path glow = new Path();
        glow.Data = geo; glow.Stroke = lg;
        glow.StrokeThickness = Math.Max(1.8, thick * 3.0);
        glow.StrokeStartLineCap = PenLineCap.Round; glow.StrokeEndLineCap = PenLineCap.Round;
        BlurEffect be1 = new BlurEffect(); be1.Radius = Math.Max(2.2, thick * 1.65); glow.Effect = be1;
        glow.Opacity = 0.36; glow.IsHitTestVisible = false;

        Path core = new Path();
        core.Data = geo; core.Stroke = lg;
        core.StrokeThickness = Math.Max(0.8, thick);
        core.StrokeStartLineCap = PenLineCap.Round; core.StrokeEndLineCap = PenLineCap.Round;
        BlurEffect be2 = new BlurEffect(); be2.Radius = Math.Max(0.7, thick * 0.5); core.Effect = be2;
        core.Opacity = 0.94; core.IsHitTestVisible = false;

        root.Children.Add(glow);
        root.Children.Add(core);
        return root;
    }

    // v314: 横向极光光幕（一条水平起伏的柔和色带，颜色 青绿→紫→青，横向渐变）
    static Path AuroraBand(double hostW, double hostH, double left, double right, double baseY, double wave, double thick,
        string[] colors, double[] stops, double blur, out TranslateTransform tx, out TranslateTransform ty)
    {
        double span = right - left;
        if (span < 1.0) span = 1.0;
        PathFigure fig = new PathFigure();
        fig.StartPoint = new Point(left, baseY + wave * 0.35);
        fig.Segments.Add(new BezierSegment(new Point(left + span * 0.18, baseY - wave), new Point(left + span * 0.34, baseY + wave), new Point(left + span * 0.50, baseY), true));
        fig.Segments.Add(new BezierSegment(new Point(left + span * 0.66, baseY - wave), new Point(left + span * 0.82, baseY + wave), new Point(right, baseY - wave * 0.35), true));
        fig.IsClosed = false;
        fig.IsFilled = false;
        PathGeometry geo = new PathGeometry();
        geo.Figures.Add(fig);
        geo.Freeze();

        LinearGradientBrush lg = new LinearGradientBrush();
        lg.StartPoint = new Point(0, 0.5);
        lg.EndPoint = new Point(1, 0.5);
        int n = Math.Min(colors.Length, stops.Length);
        for (int i = 0; i < n; i++)
        {
            lg.GradientStops.Add(new GradientStop(C(colors[i]), stops[i]));
        }
        lg.Freeze();

        Path p = new Path();
        p.Data = geo;
        p.Stroke = lg;
        p.StrokeThickness = thick;
        p.StrokeStartLineCap = PenLineCap.Round;
        p.StrokeEndLineCap = PenLineCap.Round;
        p.StrokeLineJoin = PenLineJoin.Round;
        if (blur > 0.05)
        {
            BlurEffect be = new BlurEffect();
            be.Radius = blur;
            p.Effect = be;
        }
        p.IsHitTestVisible = false;
        TransformGroup tg = new TransformGroup();
        ty = new TranslateTransform(0, 0);
        tx = new TranslateTransform(0, 0);
        tg.Children.Add(ty);
        tg.Children.Add(tx);
        p.RenderTransform = tg;
        return p;
    }

    static Border FilmBand(double width, double height, double holeW, double holeH, double period, double phase, out TranslateTransform tx)
    {
        Border band = new Border();
        band.Width = width; band.Height = height;
        band.Background = B("#CC0A0603");
        band.CornerRadius = new CornerRadius(Math.Min(2.2, height / 2.0));
        band.ClipToBounds = true;
        band.IsHitTestVisible = false;
        Canvas inner = new Canvas();
        inner.Width = width; inner.Height = height;
        int n = (int)Math.Ceiling(width / period) + 3;
        Brush hole = B("#D9F5E9D6");
        for (int i = -1; i < n; i++)
        {
            Border h = new Border();
            h.Width = holeW; h.Height = holeH;
            h.CornerRadius = new CornerRadius(Math.Min(1.0, holeH / 2.0));
            h.Background = hole;
            Canvas.SetLeft(h, i * period + phase);
            Canvas.SetTop(h, (height - holeH) / 2.0);
            inner.Children.Add(h);
        }
        tx = new TranslateTransform(0, 0);
        inner.RenderTransform = tx;
        band.Child = inner;
        return band;
    }

    internal static void Apply(FrameworkElement glow, bool selected)
    {
        if (glow == null) return;
        Grid host = glow.Parent as Grid;
        if (host == null) return;
        string kind = ThemeFxRuntime.Kind;
        IconState st;
        if (!States.TryGetValue(host, out st)) st = null;
        if (kind.Length == 0)
        {
            // v314: 非特色主题（经典/纸白等）彻底移除 layer，避免切回后旧特效层残留
            if (st != null) DropHost(host);
            else UntrackHost(host);
            return;
        }
        if (st == null || st.Kind != kind || st.Layer == null)
        {
            if (st != null) DropHost(host);
            FrameworkElement icon = FindIcon(host, glow);
            IconState fresh = BuildState(host, kind, icon);
            States.Remove(host);
            States.Add(host, fresh);
            st = fresh;
            if (st.Layer != null)
            {
                st.Layer.Visibility = Visibility.Collapsed;
                host.Children.Add(st.Layer);
                Panel.SetZIndex(glow, 100);
            }
            TrackHost(host);
            if (QaFxLogOn()) Log.Write("fx layer build kind=" + kind + " host=" + host.GetType().Name + " hasIcon=" + (icon != null));
        }
        if (!selected)
        {
            if (st.WasSelected || (st.Layer != null && st.Layer.Visibility != Visibility.Collapsed))
            {
                if (st.Stop != null) st.Stop();
                if (st.Final != null) st.Final();
                if (st.Release != null) st.Release();
                if (st.Layer != null) st.Layer.Visibility = Visibility.Collapsed;
                st.WasSelected = false;
                st.PlayedActive = false;
            }
            return;
        }
        if (st.Layer != null) st.Layer.Visibility = Visibility.Visible;
        bool activePlay = ThemeFxRuntime.Active && st.Play != null;
        if (!st.WasSelected)
        {
            st.WasSelected = true;
            if (st.Stop != null) st.Stop();
            if (activePlay) { st.Play(); st.PlayedActive = true; }
            else { if (st.Final != null) st.Final(); if (st.Release != null) st.Release(); st.PlayedActive = false; }
        }
        else if (activePlay && !st.PlayedActive)
        {
            if (st.Stop != null) st.Stop();
            st.Play();
            st.PlayedActive = true;
        }
        else if (!activePlay && st.PlayedActive)
        {
            if (st.Stop != null) st.Stop();
            if (st.Final != null) st.Final();
            if (st.Release != null) st.Release();
            st.PlayedActive = false;
        }
        if (st.Relayout != null) { try { st.Relayout(); } catch (Exception) { } }
    }

    static IconState BuildState(Grid host, string kind, FrameworkElement icon)
    {
        double w, h;
        HostSize(host, icon, out w, out h);
        Rect r = IconRect(host, icon, w, h);
        Grid layer = new Grid();
        layer.IsHitTestVisible = false;
        layer.HorizontalAlignment = HorizontalAlignment.Stretch;
        layer.VerticalAlignment = VerticalAlignment.Stretch;
        layer.ClipToBounds = true;
        IconState st = new IconState();
        st.Layer = layer;
        st.Kind = kind;

        if (kind == "aurora")
        {
            // v314: 重做极光——横向起伏的 4 条柔光幕 + 1 条亮色光带 + 淡深色底纱；
            //       青绿→紫→青 横向渐变，整体在图标圆角内缓慢流动，亮度受控不洗白图标主体。
            Canvas cv = MakeCanvas(w, h);
            layer.Children.Add(cv);
            double rad = Math.Min(r.Width, r.Height) * 0.235;
            cv.Clip = new RectangleGeometry(new Rect(r.X, r.Y, r.Width, r.Height), rad, rad);
            double u = Math.Max(0.45, Math.Min(1.1, r.Width / 40.0));
            double left = r.X - r.Width * 0.20;
            double right = r.Right + r.Width * 0.20;
            double[] stops = new double[] { 0.0, 0.18, 0.38, 0.58, 0.80, 1.0 };

            Rectangle veil = new Rectangle();
            veil.Width = r.Width;
            veil.Height = r.Height;
            veil.IsHitTestVisible = false;
            LinearGradientBrush vg = new LinearGradientBrush();
            vg.StartPoint = new Point(0, 0);
            vg.EndPoint = new Point(0, 1);
            vg.GradientStops.Add(new GradientStop(C("#33061A2A"), 0.0));
            vg.GradientStops.Add(new GradientStop(C("#4D0A1C3C"), 0.50));
            vg.GradientStops.Add(new GradientStop(C("#3D0B1230"), 1.0));
            vg.Freeze();
            veil.Fill = vg;
            Canvas.SetLeft(veil, r.X);
            Canvas.SetTop(veil, r.Y);
            cv.Children.Add(veil);

            string[][] grad = new string[][]
            {
                new string[] { "#001FB8A8", "#C429C6B6", "#D44DCBD6", "#D47F5CE6", "#C43FC2E4", "#0020B0B8" },
                new string[] { "#0018A8A4", "#BC24C4B6", "#D043C8DE", "#D8785CE8", "#BE4CC8D8", "#0018A6B0" },
                new string[] { "#0014A09A", "#B426BFB0", "#CC52D4C8", "#CC7A5FDC", "#B634B8D8", "#00149AA8" },
                new string[] { "#00109890", "#A820B0A6", "#C446C8D4", "#C46E56D2", "#A424A4B6", "#00109098" },
                new string[] { "#0018C0B0", "#D036D0BE", "#E04CD4E4", "#E07860F0", "#D036BCE0", "#0018B8B8" }
            };
            double[] ys = new double[] { 0.24, 0.42, 0.61, 0.79, 0.50 };
            double[] thickFrac = new double[] { 0.34, 0.30, 0.27, 0.22, 0.075 };
            double[] waveFrac = new double[] { 0.09, 0.11, 0.10, 0.075, 0.12 };
            double[] blurPx = new double[] { 2.4, 2.8, 2.5, 2.0, 0.85 };
            double[] baseOp = new double[] { 0.48, 0.45, 0.44, 0.40, 0.70 };
            double[] moveX = new double[] { 0.12, 0.16, 0.13, 0.10, 0.18 };
            double[] moveY = new double[] { 0.05, 0.07, 0.06, 0.045, 0.09 };
            double[] durMs = new double[] { 2400, 2900, 3300, 2700, 1900 };
            int count = ys.Length;
            Path[] bands = new Path[count];
            TranslateTransform[] txs = new TranslateTransform[count];
            TranslateTransform[] tys = new TranslateTransform[count];
            double[] dx = new double[count];
            double[] dy = new double[count];
            double maxOp = 0;
            for (int i = 0; i < count; i++)
            {
                double baseY = r.Y + r.Height * ys[i];
                double thick = Math.Max(i == count - 1 ? 1.6 : 2.0, thickFrac[i] * r.Height);
                bands[i] = AuroraBand(w, h, left, right, baseY, r.Height * waveFrac[i], thick, grad[i], stops,
                    Math.Max(0.6, blurPx[i] * u), out txs[i], out tys[i]);
                bands[i].Opacity = baseOp[i];
                if (baseOp[i] > maxOp) maxOp = baseOp[i];
                dx[i] = Math.Max(1.2, r.Width * moveX[i]);
                dy[i] = Math.Max(0.8, r.Height * moveY[i]);
                cv.Children.Add(bands[i]);
            }
            st.AuroraElements = cv.Children.Count;
            st.AuroraHorizontal = true;
            st.AuroraMaxOpacity = maxOp;
            st.Final = delegate
            {
                for (int i = 0; i < count; i++)
                {
                    Clear(txs[i], TranslateTransform.XProperty);
                    Clear(tys[i], TranslateTransform.YProperty);
                    Clear(bands[i], UIElement.OpacityProperty);
                    txs[i].X = 0; tys[i].Y = 0; bands[i].Opacity = baseOp[i];
                }
            };
            st.Stop = st.Final;
            st.Play = delegate
            {
                st.Final();
                for (int i = 0; i < count; i++)
                {
                    double ph = i * 220.0;
                    txs[i].BeginAnimation(TranslateTransform.XProperty, Forever(-dx[i], dx[i], durMs[i], true, ph));
                    tys[i].BeginAnimation(TranslateTransform.YProperty, Forever(-dy[i], dy[i], durMs[i] * 0.86, true, ph * 0.6));
                    double lo = Math.Max(0.25, baseOp[i] - 0.16);
                    double hi = Math.Min(0.80, baseOp[i] + 0.12);
                    bands[i].BeginAnimation(UIElement.OpacityProperty, Forever(lo, hi, 1300 + i * 190, true, ph * 0.8));
                }
            };
        }
        else if (kind == "blueprint")
        {
            // v314: 用真实布局边界（Arrange/Loaded 后图标到宿主的 TransformBounds）按图标几何中心对称布置四角框；
            //       挂 SizeChanged/Loaded 重算，网格/紧凑/行/工作台通吃。扫描线改成无离散跳变的 2500ms 无缝循环：
            //       Y 全程线性 0→span，Opacity 0→1(160ms)→1(2000ms)→0(2350ms)→0(2500ms)，回绕瞬间不可见。
            Canvas cv = MakeCanvas(w, h);
            layer.ClipToBounds = false;
            layer.Children.Add(cv);
            Brush cy = B("#8BE4FF");
            Path tl = Corner(cy, 6, false, false);
            Path tr = Corner(cy, 6, true, false);
            Path br = Corner(cy, 6, true, true);
            Path bl = Corner(cy, 6, false, true);
            cv.Children.Add(tl); cv.Children.Add(tr); cv.Children.Add(br); cv.Children.Add(bl);

            Border scan = new Border();
            scan.Height = 1.5;
            scan.Background = cy;
            scan.Effect = Glow(C("#63D6F7"), 5, 0.85);
            scan.IsHitTestVisible = false;
            scan.Opacity = 0;
            TranslateTransform ty = new TranslateTransform(0, 0);
            scan.RenderTransform = ty;
            cv.Children.Add(scan);

            st.ScanLine = scan;
            st.ScanSeamless = true;
            st.ScanSpan = 2.0;
            st.Final = delegate
            {
                Clear(ty, TranslateTransform.YProperty);
                Clear(scan, UIElement.OpacityProperty);
                ty.Y = 0;
                scan.Opacity = 0;
            };
            st.Stop = st.Final;
            st.Play = delegate
            {
                st.Final();
                double sp = Math.Max(2.0, st.ScanSpan);
                int loop = BlueprintScanLoopMs;
                DoubleAnimationUsingKeyFrames ay = new DoubleAnimationUsingKeyFrames();
                ay.Duration = new Duration(TimeSpan.FromMilliseconds(loop));
                ay.RepeatBehavior = RepeatBehavior.Forever;
                ay.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(0))));
                ay.KeyFrames.Add(new LinearDoubleKeyFrame(sp, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(loop))));
                DoubleAnimationUsingKeyFrames ao = new DoubleAnimationUsingKeyFrames();
                ao.Duration = new Duration(TimeSpan.FromMilliseconds(loop));
                ao.RepeatBehavior = RepeatBehavior.Forever;
                ao.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(0))));
                ao.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(160))));
                ao.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(2000))));
                ao.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(2350))));
                ao.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(loop))));
                st.ScanYAnim = ay;
                st.ScanOAnim = ao;
                ty.BeginAnimation(TranslateTransform.YProperty, ay);
                scan.BeginAnimation(UIElement.OpacityProperty, ao);
            };

            Action layout = delegate
            {
                Rect rr;
                double lw, lh;
                if (!TryActualIconRect(host, icon, out rr, out lw, out lh))
                {
                    HostSize(host, icon, out lw, out lh);
                    rr = IconRect(host, icon, lw, lh);
                }
                cv.Width = lw;
                cv.Height = lh;
                double cx = rr.X + rr.Width * 0.5;
                double cyy = rr.Y + rr.Height * 0.5;
                double side = Math.Min(rr.Width, rr.Height);
                double sz = Math.Min(8.0, Math.Max(3.2, side * 0.19));
                double pad = Math.Max(1.4, side * 0.085);
                double hx = rr.Width * 0.5 + pad;
                double hy = rr.Height * 0.5 + pad;
                double L = cx - hx, T = cyy - hy, R = cx + hx, Bt = cyy + hy;
                ApplyCorner(tl, sz, L, T, false, false);
                ApplyCorner(tr, sz, R - sz, T, true, false);
                ApplyCorner(br, sz, R - sz, Bt - sz, true, true);
                ApplyCorner(bl, sz, L, Bt - sz, false, true);
                double scanW = Math.Max(2.0, rr.Width);
                scan.Width = scanW;
                Canvas.SetLeft(scan, cx - scanW * 0.5);
                Canvas.SetTop(scan, cyy - rr.Height * 0.5);
                double newSpan = Math.Max(2.0, rr.Height);
                bool spanChanged = Math.Abs(newSpan - st.ScanSpan) > 0.05;
                st.ScanSpan = newSpan;
                st.BpLeft = L; st.BpTop = T; st.BpRight = R; st.BpBottom = Bt;
                st.BpIconCx = cx; st.BpIconCy = cyy;
                if (spanChanged && st.PlayedActive && st.WasSelected && st.Play != null) st.Play();
                if (QaFxLogOn())
                {
                    System.Globalization.CultureInfo ci = System.Globalization.CultureInfo.InvariantCulture;
                    Log.Write("fx blueprint layout host=" + lw.ToString("0.0", ci) + "x" + lh.ToString("0.0", ci)
                        + " icon=" + rr.X.ToString("0.0", ci) + "," + rr.Y.ToString("0.0", ci) + "," + rr.Width.ToString("0.0", ci) + "x" + rr.Height.ToString("0.0", ci)
                        + " center=" + cx.ToString("0.0", ci) + "," + cyy.ToString("0.0", ci));
                }
            };
            st.Relayout = layout;
            layout();
            SizeChangedEventHandler onSize = delegate { layout(); };
            RoutedEventHandler onLoaded = delegate { layout(); };
            host.SizeChanged += onSize;
            host.Loaded += onLoaded;
            if (icon != null)
            {
                icon.SizeChanged += onSize;
                icon.Loaded += onLoaded;
            }
            st.Unhook = delegate
            {
                try
                {
                    host.SizeChanged -= onSize;
                    host.Loaded -= onLoaded;
                    if (icon != null)
                    {
                        icon.SizeChanged -= onSize;
                        icon.Loaded -= onLoaded;
                    }
                }
                catch (Exception) { }
            };
            try
            {
                host.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(delegate
                {
                    IconState cur;
                    if (States.TryGetValue(host, out cur) && object.ReferenceEquals(cur, st)) layout();
                }));
            }
            catch (Exception) { }
        }
        else if (kind == "film")
        {
            Canvas cv = MakeCanvas(w, h);
            layer.Children.Add(cv);
            double fo = Math.Min(4.0, Math.Min(r.X, r.Y) + 1.0);
            double L = Math.Max(0.5, r.X - fo), T = Math.Max(0.5, r.Y - fo);
            double R = Math.Min(w - 0.5, r.Right + fo), Bt = Math.Min(h - 0.5, r.Bottom + fo);
            Border inner = new Border();
            inner.Width = Math.Max(4, R - L); inner.Height = Math.Max(4, Bt - T);
            inner.BorderBrush = B("#E0A458");
            inner.BorderThickness = new Thickness(1);
            inner.Opacity = 0.8;
            inner.CornerRadius = new CornerRadius(Math.Max(3.0, Math.Min(8.0, Math.Min(r.Width, r.Height) / 5.0)));
            Canvas.SetLeft(inner, L); Canvas.SetTop(inner, T);
            cv.Children.Add(inner);

            double bandW = Math.Max(6.0, R - L);
            double bandH = Math.Max(3.5, Math.Min(7.0, r.Height * 0.16));
            double holeW = r.Width >= 30 ? 4.0 : 2.6;
            double holeH = Math.Max(1.2, bandH * 0.30);
            double gap = r.Width >= 30 ? 3.0 : 2.0;
            double period = holeW + gap;
            TranslateTransform ttx, btx;
            Border top = FilmBand(bandW, bandH, holeW, holeH, period, 0.0, out ttx);
            top.HorizontalAlignment = HorizontalAlignment.Left; top.VerticalAlignment = VerticalAlignment.Top;
            Canvas.SetLeft(top, L); Canvas.SetTop(top, Math.Max(0.0, r.Y - bandH));
            cv.Children.Add(top);
            Border bot = FilmBand(bandW, bandH, holeW, holeH, period, period / 2.0, out btx);
            bot.HorizontalAlignment = HorizontalAlignment.Left; bot.VerticalAlignment = VerticalAlignment.Top;
            Canvas.SetLeft(bot, L); Canvas.SetTop(bot, Math.Min(h - bandH, r.Bottom));
            cv.Children.Add(bot);

            Border needle = new Border();
            needle.Width = 1.5;
            needle.Height = Math.Max(6.0, r.Height * 0.34);
            needle.Background = B("#E0A458");
            needle.HorizontalAlignment = HorizontalAlignment.Left;
            needle.VerticalAlignment = VerticalAlignment.Top;
            Canvas.SetLeft(needle, r.Right - 8.0);
            Canvas.SetTop(needle, r.Y + 4.0);
            needle.RenderTransformOrigin = new Point(0.5, 1.0);
            RotateTransform rot = new RotateTransform(-15);
            needle.RenderTransform = rot;
            cv.Children.Add(needle);

            double loopMs = Math.Max(420.0, period * 110.0);
            st.Final = delegate
            {
                Clear(ttx, TranslateTransform.XProperty); Clear(btx, TranslateTransform.XProperty); Clear(rot, RotateTransform.AngleProperty);
                ttx.X = 0; btx.X = 0; rot.Angle = -15;
            };
            st.Stop = st.Final;
            st.Play = delegate
            {
                st.Final();
                DoubleAnimation a1 = new DoubleAnimation(0.0, period, new Duration(TimeSpan.FromMilliseconds(loopMs)));
                a1.RepeatBehavior = RepeatBehavior.Forever;
                ttx.BeginAnimation(TranslateTransform.XProperty, a1);
                DoubleAnimation a2 = new DoubleAnimation(0.0, period, new Duration(TimeSpan.FromMilliseconds(loopMs)));
                a2.RepeatBehavior = RepeatBehavior.Forever;
                btx.BeginAnimation(TranslateTransform.XProperty, a2);
                DoubleAnimation a3 = new DoubleAnimation(-68, -15, new Duration(TimeSpan.FromMilliseconds(520)));
                a3.DecelerationRatio = 0.55;
                a3.FillBehavior = FillBehavior.HoldEnd;
                rot.BeginAnimation(RotateTransform.AngleProperty, a3);
            };
        }
        else if (kind == "forest")
        {
            Canvas cv = MakeCanvas(w, h);
            layer.Children.Add(cv);
            double u = Math.Max(0.42, Math.Min(1.1, Math.Min(r.Width, r.Height) / 40.0));
            Brush[] clumpBrushes = new Brush[]
            {
                B("#2F7A57"), B("#4F9E6E"), B("#5BB78A"), B("#6FBF8A"), B("#8ED9A4"), B("#74C694"), B("#3F8F6A")
            };
            double[][] clumps = new double[][]
            {
                new double[] { 0.12, 0.92, 12.0, 7.0, 6, 0.92 },
                new double[] { 0.32, 0.93, 13.0, 7.5, 1, 0.94 },
                new double[] { 0.53, 0.94, 13.0, 7.0, 2, 0.92 },
                new double[] { 0.73, 0.92, 11.0, 6.5, 3, 0.93 },
                new double[] { 0.91, 0.93, 8.5, 5.5, 4, 0.90 },
                new double[] { 0.04, 0.78, 7.5, 6.5, 1, 0.90 },
                new double[] { 0.08, 0.62, 6.0, 5.5, 5, 0.88 },
                new double[] { 0.09, 0.48, 4.5, 4.0, 4, 0.80 },
                new double[] { 0.22, 0.86, 9.0, 6.0, 4, 0.90 },
                new double[] { 0.43, 0.88, 8.0, 5.0, 3, 0.86 },
                new double[] { 0.64, 0.88, 7.0, 4.8, 1, 0.82 }
            };
            List<ScaleTransform> grows = new List<ScaleTransform>();
            List<ScaleTransform> breathes = new List<ScaleTransform>();
            for (int i = 0; i < clumps.Length; i++)
            {
                double[] c = clumps[i];
                double cw = Math.Max(1.0, c[2] * u), ch = Math.Max(1.0, c[3] * u);
                double cx = r.X + c[0] * r.Width, cy = r.Y + c[1] * r.Height;
                double left = cx - cw / 2.0, top = cy - ch / 2.0;
                if (left < r.X) left = r.X;
                if (top < r.Y) top = r.Y;
                if (left + cw > r.Right) left = Math.Max(r.X, r.Right - cw);
                if (top + ch > r.Bottom) top = Math.Max(r.Y, r.Bottom - ch);
                Ellipse el = new Ellipse();
                el.Width = cw; el.Height = ch;
                el.Fill = clumpBrushes[(int)c[4]];
                el.Opacity = c[5];
                el.RenderTransformOrigin = new Point(0.5, 1.0);
                TransformGroup tg = new TransformGroup();
                ScaleTransform grow = new ScaleTransform(0.55, 0.55);
                ScaleTransform breathe = new ScaleTransform(1, 1);
                tg.Children.Add(grow); tg.Children.Add(breathe);
                el.RenderTransform = tg;
                Canvas.SetLeft(el, left); Canvas.SetTop(el, top);
                cv.Children.Add(el);
                grows.Add(grow); breathes.Add(breathe);
            }
            double[][] specs = new double[][]
            {
                new double[] { 0.26, 0.84, 2.2 }, new double[] { 0.47, 0.86, 1.9 },
                new double[] { 0.68, 0.85, 1.7 }, new double[] { 0.13, 0.67, 1.7 },
                new double[] { 0.84, 0.90, 1.5 }
            };
            string[] dewHex = new string[] { "#D8F6E1", "#BFEACB", "#D8F6E1", "#E2F8E8", "#C8EFD3" };
            List<Ellipse> dewEls = new List<Ellipse>();
            List<ScaleTransform> dewScales = new List<ScaleTransform>();
            for (int i = 0; i < specs.Length; i++)
            {
                double[] s = specs[i];
                double ds = Math.Max(1.0, s[2] * u);
                double dx = r.X + s[0] * r.Width, dy = r.Y + s[1] * r.Height;
                Ellipse de = new Ellipse();
                de.Width = ds; de.Height = ds;
                de.Fill = B(dewHex[i]);
                de.Opacity = 0.80;
                de.RenderTransformOrigin = new Point(0.5, 0.5);
                ScaleTransform dsc = new ScaleTransform(1, 1);
                de.RenderTransform = dsc;
                Canvas.SetLeft(de, Math.Max(r.X, dx - ds / 2.0));
                Canvas.SetTop(de, Math.Max(r.Y, dy - ds / 2.0));
                cv.Children.Add(de);
                dewEls.Add(de); dewScales.Add(dsc);
            }
            DropShadowEffect mossShadow = new DropShadowEffect();
            mossShadow.Color = C("#04160F"); mossShadow.BlurRadius = 4.5; mossShadow.ShadowDepth = 0.8;
            mossShadow.Direction = 270; mossShadow.Opacity = 0.42;
            cv.Effect = mossShadow;

            st.Final = delegate
            {
                for (int i = 0; i < grows.Count; i++)
                {
                    Clear(grows[i], ScaleTransform.ScaleXProperty); Clear(grows[i], ScaleTransform.ScaleYProperty);
                    grows[i].ScaleX = 1; grows[i].ScaleY = 1;
                    Clear(breathes[i], ScaleTransform.ScaleXProperty); Clear(breathes[i], ScaleTransform.ScaleYProperty);
                    breathes[i].ScaleX = 1; breathes[i].ScaleY = 1;
                }
                for (int i = 0; i < dewEls.Count; i++)
                {
                    Clear(dewEls[i], UIElement.OpacityProperty); dewEls[i].Opacity = 0.80;
                    Clear(dewScales[i], ScaleTransform.ScaleXProperty); Clear(dewScales[i], ScaleTransform.ScaleYProperty);
                    dewScales[i].ScaleX = 1; dewScales[i].ScaleY = 1;
                }
            };
            st.Stop = st.Final;
            st.Play = delegate
            {
                st.Final();
                for (int i = 0; i < grows.Count; i++)
                {
                    double delay = i * 78.0;
                    double cycle = 2500.0 + (i % 3) * 220.0;
                    double up = 340.0;
                    double hold = cycle - up - 360.0;
                    grows[i].ScaleX = 0.38; grows[i].ScaleY = 0.38;
                    // 循环“爬上来”：小团从底部冒出 → 长大停驻 → 缓缓缩回，沿路径错峰连续循环
                    DoubleAnimationUsingKeyFrames ax = new DoubleAnimationUsingKeyFrames();
                    ax.Duration = new Duration(TimeSpan.FromMilliseconds(cycle));
                    ax.RepeatBehavior = RepeatBehavior.Forever;
                    ax.BeginTime = TimeSpan.FromMilliseconds(delay);
                    ax.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.38, KeyTime.FromTimeSpan(TimeSpan.Zero)));
                    ax.KeyFrames.Add(new SplineDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(up)), new KeySpline(0.22, 0.75, 0.35, 1.0)));
                    ax.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(up + hold))));
                    ax.KeyFrames.Add(new SplineDoubleKeyFrame(0.38, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(cycle)), new KeySpline(0.55, 0.0, 0.85, 0.45)));
                    grows[i].BeginAnimation(ScaleTransform.ScaleXProperty, ax);

                    DoubleAnimationUsingKeyFrames ay = new DoubleAnimationUsingKeyFrames();
                    ay.Duration = new Duration(TimeSpan.FromMilliseconds(cycle));
                    ay.RepeatBehavior = RepeatBehavior.Forever;
                    ay.BeginTime = TimeSpan.FromMilliseconds(delay);
                    ay.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.38, KeyTime.FromTimeSpan(TimeSpan.Zero)));
                    ay.KeyFrames.Add(new SplineDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(up)), new KeySpline(0.22, 0.75, 0.35, 1.0)));
                    ay.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(up + hold))));
                    ay.KeyFrames.Add(new SplineDoubleKeyFrame(0.38, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(cycle)), new KeySpline(0.55, 0.0, 0.85, 0.45)));
                    grows[i].BeginAnimation(ScaleTransform.ScaleYProperty, ay);

                    double dur = 1500 + (i % 4) * 330;
                    breathes[i].BeginAnimation(ScaleTransform.ScaleXProperty, Forever(1.0, 1.045, dur, true, delay));
                    breathes[i].BeginAnimation(ScaleTransform.ScaleYProperty, Forever(1.0, 1.09, dur, true, delay));
                }
                for (int i = 0; i < dewEls.Count; i++)
                {
                    double delay = i * 190.0;
                    dewEls[i].BeginAnimation(UIElement.OpacityProperty, Forever(0.42, 1.0, 1200 + i * 260, true, delay));
                    dewScales[i].BeginAnimation(ScaleTransform.ScaleXProperty, Forever(0.82, 1.08, 1200 + i * 260, true, delay));
                    dewScales[i].BeginAnimation(ScaleTransform.ScaleYProperty, Forever(0.82, 1.08, 1200 + i * 260, true, delay));
                }
            };
        }
        else if (kind == "ocean")
        {
            FrameworkElement oIcon = icon;
            st.Stop = delegate { StopOceanRock(oIcon); };
            st.Final = st.Stop;
            st.Play = delegate { PlayOceanRock(oIcon); };
            st.Release = delegate { DetachOceanRotate(oIcon); };
        }
        return st;
    }

    internal static Rect IconRectForTest(Grid host, FrameworkElement icon)
    {
        double w, h;
        HostSize(host, icon, out w, out h);
        return IconRect(host, icon, w, h);
    }

    internal static bool OceanRockAttached(FrameworkElement icon)
    {
        return FindOceanRotate(icon) != null;
    }

    internal static bool OceanRockActive(FrameworkElement icon)
    {
        RotateTransform rt = FindOceanRotate(icon);
        return rt != null && rt.HasAnimatedProperties;
    }

    internal static bool OceanRockUpright(FrameworkElement icon)
    {
        RotateTransform rt = FindOceanRotate(icon);
        return rt == null || Math.Abs(rt.Angle) < 0.001;
    }

    // ---------------- v314 test hooks ----------------
    internal const int BlueprintScanLoopMs = 2500;

    // v314: 测试用重排入口（自检里独立 Measure/Arrange 不会触发布局管线的 SizeChanged，真实窗口会自动触发）
    internal static bool ReflowForTest(Grid host)
    {
        IconState st;
        if (host == null || !States.TryGetValue(host, out st) || st == null || st.Relayout == null) return false;
        st.Relayout();
        return true;
    }

    internal static string LayerKindForTest(Grid host)
    {
        if (host == null) return "";
        IconState st;
        if (States.TryGetValue(host, out st) && st != null) return st.Kind ?? "";
        return "";
    }

    internal static bool AuroraInfoForTest(Grid host, out int elements, out bool horizontal, out double maxOpacity)
    {
        elements = 0; horizontal = false; maxOpacity = 0;
        IconState st;
        if (host == null || !States.TryGetValue(host, out st) || st == null) return false;
        elements = st.AuroraElements;
        horizontal = st.AuroraHorizontal;
        maxOpacity = st.AuroraMaxOpacity;
        return st.Kind == "aurora" && elements > 0;
    }

    internal static bool BlueprintCenterAlignedForTest(Grid host, out string detail)
    {
        detail = "";
        IconState st;
        if (host == null || !States.TryGetValue(host, out st) || st == null) { detail = "no state"; return false; }
        double fcx = (st.BpLeft + st.BpRight) * 0.5;
        double fcy = (st.BpTop + st.BpBottom) * 0.5;
        double fw = st.BpRight - st.BpLeft;
        double fh = st.BpBottom - st.BpTop;
        detail = "frame=" + st.BpLeft.ToString("0.00") + "," + st.BpTop.ToString("0.00") + ".." + st.BpRight.ToString("0.00") + "," + st.BpBottom.ToString("0.00")
            + " frameC=" + fcx.ToString("0.00") + "," + fcy.ToString("0.00") + " iconC=" + st.BpIconCx.ToString("0.00") + "," + st.BpIconCy.ToString("0.00");
        return Math.Abs(fcx - st.BpIconCx) <= 0.05 && Math.Abs(fcy - st.BpIconCy) <= 0.05 && fw > 4.0 && fh > 4.0;
    }

    internal static bool BlueprintScanSeamlessForTest(Grid host)
    {
        IconState st;
        if (host == null || !States.TryGetValue(host, out st) || st == null) return false;
        if (!st.ScanSeamless || st.ScanYAnim == null || st.ScanOAnim == null) return false;
        DoubleAnimationUsingKeyFrames ay = st.ScanYAnim;
        DoubleAnimationUsingKeyFrames ao = st.ScanOAnim;
        foreach (DoubleKeyFrame k in ay.KeyFrames) if (k is DiscreteDoubleKeyFrame) return false;
        foreach (DoubleKeyFrame k in ao.KeyFrames) if (k is DiscreteDoubleKeyFrame) return false;
        if (ay.KeyFrames.Count < 2 || ao.KeyFrames.Count < 4) return false;
        LinearDoubleKeyFrame y0 = ay.KeyFrames[0] as LinearDoubleKeyFrame;
        LinearDoubleKeyFrame y1 = ay.KeyFrames[ay.KeyFrames.Count - 1] as LinearDoubleKeyFrame;
        LinearDoubleKeyFrame o0 = ao.KeyFrames[0] as LinearDoubleKeyFrame;
        LinearDoubleKeyFrame o1 = ao.KeyFrames[ao.KeyFrames.Count - 1] as LinearDoubleKeyFrame;
        if (y0 == null || y1 == null || o0 == null || o1 == null) return false;
        if (Math.Abs(y0.Value) > 0.001) return false;
        if (Math.Abs(y1.Value - st.ScanSpan) > 0.001) return false;
        if (Math.Abs(o0.Value) > 0.001 || Math.Abs(o1.Value) > 0.001) return false;
        if (Math.Abs(ay.Duration.TimeSpan.TotalMilliseconds - ao.Duration.TimeSpan.TotalMilliseconds) > 0.01) return false;
        return true;
    }

    static Path Corner(Brush stroke, double size, bool flipX, bool flipY)
    {
        TransformGroup tg = new TransformGroup();
        if (flipX) tg.Children.Add(new ScaleTransform(-1, 1));
        if (flipY) tg.Children.Add(new ScaleTransform(1, -1));
        Path p = new Path();
        p.Data = Geometry.Parse("M 0," + size.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)
            + " L 0,0 L " + size.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + ",0");
        p.Stroke = stroke;
        p.StrokeThickness = 1.2;
        p.Width = size; p.Height = size;
        p.Stretch = Stretch.None;
        p.IsHitTestVisible = false;
        if (tg.Children.Count > 0) p.RenderTransform = tg;
        return p;
    }
}
