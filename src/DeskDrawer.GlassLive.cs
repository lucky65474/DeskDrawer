// v105g: experimental true-glass material (G1-max main A).
// Captures the desktop behind the drawer with GDI BitBlt (self excluded via WDA_EXCLUDEFROMCAPTURE;
// v230: drop CAPTUREBLT — it made the system cursor flicker at 30fps, and WDA exclusion works with plain SRCCOPY),
// feeds the frame into a WPF ps_3_0 ShaderEffect (blur + adaptive tint + rim + inner shadow).
using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using D = System.Drawing;
using DI = System.Drawing.Imaging;

sealed class GlassLiveEffect : ShaderEffect
{
    static PixelShader _ps;
    public static readonly DependencyProperty InputProperty =
        RegisterPixelShaderSamplerProperty("Input", typeof(GlassLiveEffect), 0);
    public static readonly DependencyProperty SizeProperty =
        DependencyProperty.Register("Size", typeof(Point), typeof(GlassLiveEffect),
        new UIPropertyMetadata(new Point(1.0, 1.0), PixelShaderConstantCallback(0)));
    public static readonly DependencyProperty RadiusProperty =
        DependencyProperty.Register("Radius", typeof(double), typeof(GlassLiveEffect),
        new UIPropertyMetadata(10.0, PixelShaderConstantCallback(1)));
    public static readonly DependencyProperty BlurPxProperty =
        DependencyProperty.Register("BlurPx", typeof(double), typeof(GlassLiveEffect),
        new UIPropertyMetadata(26.0, PixelShaderConstantCallback(2)));
    public static readonly DependencyProperty RefractPxProperty =
        DependencyProperty.Register("RefractPx", typeof(double), typeof(GlassLiveEffect),
        new UIPropertyMetadata(0.0, PixelShaderConstantCallback(3)));
    public static readonly DependencyProperty ChromaPxProperty =
        DependencyProperty.Register("ChromaPx", typeof(double), typeof(GlassLiveEffect),
        new UIPropertyMetadata(0.0, PixelShaderConstantCallback(4)));
    public static readonly DependencyProperty BandPxProperty =
        DependencyProperty.Register("BandPx", typeof(double), typeof(GlassLiveEffect),
        new UIPropertyMetadata(0.0, PixelShaderConstantCallback(5)));
    public static readonly DependencyProperty TintProperty =
        DependencyProperty.Register("Tint", typeof(Color), typeof(GlassLiveEffect),
        new UIPropertyMetadata(Color.FromArgb(158, 0x0E, 0x12, 0x18), PixelShaderConstantCallback(6)));
    public static readonly DependencyProperty TintBrightProperty =
        DependencyProperty.Register("TintBright", typeof(Color), typeof(GlassLiveEffect),
        new UIPropertyMetadata(Color.FromArgb(199, 0x0E, 0x12, 0x18), PixelShaderConstantCallback(7)));
    public static readonly DependencyProperty RimProperty =
        DependencyProperty.Register("Rim", typeof(Color), typeof(GlassLiveEffect),
        new UIPropertyMetadata(Colors.White, PixelShaderConstantCallback(8)));
    public static readonly DependencyProperty FxTimeProperty =
        DependencyProperty.Register("FxTime", typeof(double), typeof(GlassLiveEffect),
        new UIPropertyMetadata(0.0, PixelShaderConstantCallback(9)));
    public static readonly DependencyProperty PointerProperty =
        DependencyProperty.Register("Pointer", typeof(Point), typeof(GlassLiveEffect),
        new UIPropertyMetadata(new Point(-9999, -9999), PixelShaderConstantCallback(10)));
    public static readonly DependencyProperty HaloStrengthProperty =
        DependencyProperty.Register("HaloStrength", typeof(double), typeof(GlassLiveEffect),
        new UIPropertyMetadata(0.0, PixelShaderConstantCallback(11)));
    public static readonly DependencyProperty RippleStrengthProperty =
        DependencyProperty.Register("RippleStrength", typeof(double), typeof(GlassLiveEffect),
        new UIPropertyMetadata(0.0, PixelShaderConstantCallback(12)));
    public static readonly DependencyProperty HaloRadiusProperty =
        DependencyProperty.Register("HaloRadius", typeof(double), typeof(GlassLiveEffect),
        new UIPropertyMetadata(130.0, PixelShaderConstantCallback(13)));
    public static readonly DependencyProperty ParamsProperty =
        DependencyProperty.Register("Params", typeof(Color), typeof(GlassLiveEffect),
        new UIPropertyMetadata(Color.FromArgb(2, 19, 26, 255), PixelShaderConstantCallback(14)));
    // v107 refractive glass (shader constants c15..c18)
    public static readonly DependencyProperty EdgePxProperty =
        DependencyProperty.Register("EdgePx", typeof(double), typeof(GlassLiveEffect),
        new UIPropertyMetadata(1.5625, PixelShaderConstantCallback(15)));
    public static readonly DependencyProperty ScrimBoostProperty =
        DependencyProperty.Register("ScrimBoost", typeof(double), typeof(GlassLiveEffect),
        new UIPropertyMetadata(0.15, PixelShaderConstantCallback(16)));
    public static readonly DependencyProperty TexSizeProperty =
        DependencyProperty.Register("TexSize", typeof(Point), typeof(GlassLiveEffect),
        new UIPropertyMetadata(new Point(0, 0), PixelShaderConstantCallback(17)));
    public static readonly DependencyProperty PadProperty =
        DependencyProperty.Register("Pad", typeof(Point), typeof(GlassLiveEffect),
        new UIPropertyMetadata(new Point(0, 0), PixelShaderConstantCallback(18)));

    public GlassLiveEffect()
    {
        if (_ps == null)
            _ps = new PixelShader { UriSource = new Uri("pack://siteoforigin:,,,/glass.ps", UriKind.Absolute) };
        PixelShader = _ps;
        UpdateShaderValue(InputProperty);
        UpdateShaderValue(SizeProperty);
        UpdateShaderValue(RadiusProperty);
        UpdateShaderValue(BlurPxProperty);
        UpdateShaderValue(RefractPxProperty);
        UpdateShaderValue(ChromaPxProperty);
        UpdateShaderValue(BandPxProperty);
        UpdateShaderValue(TintProperty);
        UpdateShaderValue(TintBrightProperty);
        UpdateShaderValue(RimProperty);
        UpdateShaderValue(FxTimeProperty);
        UpdateShaderValue(PointerProperty);
        UpdateShaderValue(HaloStrengthProperty);
        UpdateShaderValue(RippleStrengthProperty);
        UpdateShaderValue(HaloRadiusProperty);
        UpdateShaderValue(ParamsProperty);
        UpdateShaderValue(EdgePxProperty);
        UpdateShaderValue(ScrimBoostProperty);
        UpdateShaderValue(TexSizeProperty);
        UpdateShaderValue(PadProperty);
    }

    public Brush Input
    {
        get { return (Brush)GetValue(InputProperty); }
        set { SetValue(InputProperty, value); UpdateShaderValue(InputProperty); }
    }
    public Point Size { get { return (Point)GetValue(SizeProperty); } set { SetValue(SizeProperty, value); } }
    public double Radius { get { return (double)GetValue(RadiusProperty); } set { SetValue(RadiusProperty, value); } }
    public double BlurPx { get { return (double)GetValue(BlurPxProperty); } set { SetValue(BlurPxProperty, value); } }
    public double RefractPx { get { return (double)GetValue(RefractPxProperty); } set { SetValue(RefractPxProperty, value); } }
    public double ChromaPx { get { return (double)GetValue(ChromaPxProperty); } set { SetValue(ChromaPxProperty, value); } }
    public double BandPx { get { return (double)GetValue(BandPxProperty); } set { SetValue(BandPxProperty, value); } }
    public Color Tint { get { return (Color)GetValue(TintProperty); } set { SetValue(TintProperty, value); } }
    public Color TintBright { get { return (Color)GetValue(TintBrightProperty); } set { SetValue(TintBrightProperty, value); } }
    public Color Rim { get { return (Color)GetValue(RimProperty); } set { SetValue(RimProperty, value); } }
    public double FxTime { get { return (double)GetValue(FxTimeProperty); } set { SetValue(FxTimeProperty, value); } }
    public Point Pointer { get { return (Point)GetValue(PointerProperty); } set { SetValue(PointerProperty, value); } }
    public double HaloStrength { get { return (double)GetValue(HaloStrengthProperty); } set { SetValue(HaloStrengthProperty, value); } }
    public double RippleStrength { get { return (double)GetValue(RippleStrengthProperty); } set { SetValue(RippleStrengthProperty, value); } }
    public double HaloRadius { get { return (double)GetValue(HaloRadiusProperty); } set { SetValue(HaloRadiusProperty, value); } }
    public Color Params { get { return (Color)GetValue(ParamsProperty); } set { SetValue(ParamsProperty, value); } }
    public double EdgePx { get { return (double)GetValue(EdgePxProperty); } set { SetValue(EdgePxProperty, value); } }
    public double ScrimBoost { get { return (double)GetValue(ScrimBoostProperty); } set { SetValue(ScrimBoostProperty, value); } }
    public Point TexSize { get { return (Point)GetValue(TexSizeProperty); } set { SetValue(TexSizeProperty, value); } }
    public Point Pad { get { return (Point)GetValue(PadProperty); } set { SetValue(PadProperty, value); } }
}

sealed class GlassLive
{
    [StructLayout(LayoutKind.Sequential)]
    struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)]
    struct BITMAPINFOHEADER
    {
        public uint biSize; public int biWidth; public int biHeight; public ushort biPlanes; public ushort biBitCount;
        public uint biCompression; public uint biSizeImage; public int biXPelsPerMeter; public int biYPelsPerMeter;
        public uint biClrUsed; public uint biClrImportant;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct BITMAPINFO
    {
        public BITMAPINFOHEADER bmiHeader; public uint bmiColors;
    }

    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hWnd, out RECT r);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hWnd);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int n);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr hdc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr hdc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO bmi, uint usage, out IntPtr bits, IntPtr hSection, uint offset);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr hdcDest, int x, int y, int w, int h, IntPtr hdcSrc, int sx, int sy, int rop);
    [DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory")] static extern void CopyMemory(IntPtr dest, IntPtr src, UIntPtr count);

    const uint WDA_NONE = 0, WDA_EXCLUDEFROMCAPTURE = 0x11;
    const int SRCCOPY = 0x00CC0020;

    sealed class Grabber : IDisposable
    {
        public readonly int W, H;
        IntPtr _memDc, _bmp, _old, _bits;

        public Grabber(int w, int h)
        {
            W = w; H = h;
            _memDc = CreateCompatibleDC(IntPtr.Zero);
            BITMAPINFO bmi = new BITMAPINFO();
            bmi.bmiHeader.biSize = (uint)Marshal.SizeOf(typeof(BITMAPINFOHEADER));
            bmi.bmiHeader.biWidth = w;
            bmi.bmiHeader.biHeight = -h;
            bmi.bmiHeader.biPlanes = 1;
            bmi.bmiHeader.biBitCount = 32;
            bmi.bmiHeader.biCompression = 0;
            _bmp = CreateDIBSection(_memDc, ref bmi, 0, out _bits, IntPtr.Zero, 0);
            if (_bmp == IntPtr.Zero) throw new Exception("CreateDIBSection failed");
            _old = SelectObject(_memDc, _bmp);
        }

        public bool Grab(int x, int y)
        {
            IntPtr scr = GetDC(IntPtr.Zero);
            if (scr == IntPtr.Zero) return false;
        // v230: SRCCOPY only. CAPTUREBLT (0x40000000) makes the desktop cursor flicker while the
        // glass capture runs at ~30fps; WDA_EXCLUDEFROMCAPTURE still works without it (probe
        // drawer\_dev\glassprobe\capblt-probe). Layered windows are simply not part of the backdrop.
        bool ok = BitBlt(_memDc, 0, 0, W, H, scr, x, y, SRCCOPY);
            ReleaseDC(IntPtr.Zero, scr);
            return ok;
        }

        public void BlitTo(WriteableBitmap wb)
        {
            wb.Lock();
            try
            {
                int stride = wb.BackBufferStride;
                int rowBytes = W * 4;
                for (int row = 0; row < H; row++)
                    CopyMemory(IntPtr.Add(wb.BackBuffer, row * stride), IntPtr.Add(_bits, row * rowBytes), new UIntPtr((uint)rowBytes));
                wb.AddDirtyRect(new Int32Rect(0, 0, W, H));
            }
            finally { wb.Unlock(); }
        }

        public void Dispose()
        {
            try { if (_old != IntPtr.Zero) SelectObject(_memDc, _old); } catch (Exception) { }
            try { if (_bmp != IntPtr.Zero) DeleteObject(_bmp); } catch (Exception) { }
            try { if (_memDc != IntPtr.Zero) DeleteDC(_memDc); } catch (Exception) { }
            _old = _bmp = _memDc = _bits = IntPtr.Zero;
        }
    }

    readonly Window _win;
    readonly double _dpi;
    readonly Image _img;
    readonly GlassLiveEffect _fx;
    readonly DispatcherTimer _timer;
    IntPtr _hwnd;
    WriteableBitmap _wb;
    Grabber _cap;
    ImageBrush _brush;
    bool _running, _failed, _first, _qaTried, _qaRunning, _fadePending;
    int _fails;
    long _fxLastTick, _ptrLastMove;
    string _dumpPath;
    bool _dumped;
    long _startedTick;
    double _ptrX, _ptrY, _halo, _haloRadius;
    bool _ptrSet;
    public bool SuppressHalo;   // v235: 列表行悬停时淡出指针光晕（防止浅色主题上文字被光晕洗得发虚）

    public Func<bool> Pause;
    public Func<int> PointerLevelOf;
    public Action Failed;
    public Func<bool> HideInCaptureOf;   // v111: 读取设置「在截图和录屏中隐藏抽屉」（默认可见）

    public GlassLive(Window win, double dpi)
    {
        _win = win;
        _dpi = dpi > 0 ? dpi : 1.0;
        _img = new Image();
        _img.Stretch = Stretch.Fill;
        _img.HorizontalAlignment = HorizontalAlignment.Stretch;
        _img.VerticalAlignment = VerticalAlignment.Stretch;
        _img.IsHitTestVisible = false;
        _img.Visibility = Visibility.Collapsed;
        _fx = new GlassLiveEffect();
        // v107 "clear" preset (values in DIP; shader wants physical px -> * _dpi)
        _fx.Radius = 16.0 * _dpi;
        _fx.BlurPx = 8.0 * _dpi;
        _fx.RefractPx = 12.0 * _dpi;
        _fx.ChromaPx = 3.0 * _dpi;
        _fx.BandPx = 24.0 * _dpi;
        _fx.EdgePx = 1.25 * _dpi;
        bool lightSurface = UiTheme.Spec != null && UiTheme.Spec.IsLight;
        if (lightSurface)
        {
            // v107c: light themes (paper Quiet) keep dark ink, so the glass must be a frosted-white
            // surface rather than the dark clear preset. High alpha is deliberate: paper's text3
            // (#5F6979, luminance ~.14) needs a light backing to stay readable on dark wallpapers.
            _fx.ScrimBoost = 0.06;
            _fx.Tint = Color.FromArgb(235, 0xF4, 0xF6, 0xFA);        // dark backdrop: a=0.92
            _fx.TintBright = Color.FromArgb(245, 0xFA, 0xFB, 0xFF);  // bright backdrop: a=0.96
            _fx.Rim = Color.FromArgb(200, 0xB8, 0xC4, 0xD6);         // cool edge on frosted paper
        }
        else
        {
            _fx.ScrimBoost = 0.15;
            _fx.Tint = Color.FromArgb(97, 0x0E, 0x12, 0x18);        // clear: a=0.38
            _fx.TintBright = Color.FromArgb(140, 0x0E, 0x12, 0x18);  // bright backdrop: a=0.55
            _fx.Rim = Color.FromArgb(230, 255, 255, 255);            // alpha 0.90
        }
        _fx.FxTime = 0.0;
        _fx.Pointer = new Point(-9999, -9999);
        _fx.HaloStrength = 0.0;
        _fx.RippleStrength = 0.0;
        _fx.HaloRadius = 120.0 * _dpi;
        _fx.Params = Color.FromArgb(2, 26, 48, 30);             // grain .0078, sheen .102, glint .188, bevel .118
        _fx.TexSize = new Point(0, 0);
        _fx.Pad = new Point(0, 0);
        _img.Effect = _fx;
        _timer = new DispatcherTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(33);
        _timer.Tick += delegate { Tick(); };
    }

    // v125: re-apply theme-dependent surface parameters without recreating the live layer.
    public void ApplySurfaceTheme()
    {
        bool light = UiTheme.Spec != null && UiTheme.Spec.IsLight;
        if (light)
        {
            _fx.ScrimBoost = 0.06;
            _fx.Tint = Color.FromArgb(235, 0xF4, 0xF6, 0xFA);
            _fx.TintBright = Color.FromArgb(245, 0xFA, 0xFB, 0xFF);
            _fx.Rim = Color.FromArgb(200, 0xB8, 0xC4, 0xD6);
        }
        else
        {
            _fx.ScrimBoost = 0.15;
            _fx.Tint = Color.FromArgb(97, 0x0E, 0x12, 0x18);
            _fx.TintBright = Color.FromArgb(140, 0x0E, 0x12, 0x18);
            _fx.Rim = Color.FromArgb(230, 255, 255, 255);
        }
        Log.Write("glass live surface theme=" + (light ? "light" : "dark"));
    }

    public Image Layer { get { return _img; } }
    public bool Unavailable { get { return _failed; } }

    bool HideRequested
    {
        get
        {
            try { return HideInCaptureOf != null && HideInCaptureOf(); }
            catch (Exception) { return false; }
        }
    }

    public bool Attach(IntPtr hwnd)
    {
        _hwnd = hwnd;
        bool hide = HideRequested;
        bool ok = false;
        try { ok = SetWindowDisplayAffinity(hwnd, CapturePolicy.SteadyAffinity(hide)); } catch (Exception) { }
        Log.Write("glass live wda=" + ok + " hide=" + (hide ? 1 : 0) + " dpi=" + _dpi.ToString("0.00") + " blur=" + _fx.BlurPx.ToString("0.0")
            + " surface=" + ((UiTheme.Spec != null && UiTheme.Spec.IsLight) ? "light" : "dark"));
        if (!ok) { _failed = true; _img.Visibility = Visibility.Collapsed; }
        return ok;
    }

    bool SetWda(uint v)
    {
        try { return SetWindowDisplayAffinity(_hwnd, v); } catch (Exception) { return false; }
    }

    public void Start()
    {
        if (_failed || _running || _hwnd == IntPtr.Zero) return;
        // v111: 默认可见（WDA_NONE）；只有 hideInCapture=1 才整窗排除，可见模式在 Tick 抓屏前后临时切换
        bool hide = HideRequested;
        if (!SetWda(CapturePolicy.SteadyAffinity(hide))) { Fail("wda false"); return; }
        Log.Write("glass live capture hide=" + (hide ? 1 : 0) + " mode=" + (hide ? "exclude" : "per-frame-toggle"));
        // v240：每次打开先藏玻璃，等首帧就绪后按 DrawerGlassIn 淡入，过渡期露出主题底色而非黑底
        // v280：玻璃显现协调器接管淡入时，首帧只回调，不自动淡入
        _fadePending = !_revealManual;
        if (_revealManual) _revealNotified = false;
        _img.BeginAnimation(UIElement.OpacityProperty, null);
        _img.Opacity = 0.0;
        _img.Visibility = Visibility.Collapsed;
        _running = true;
        _startedTick = Environment.TickCount;
        // P0-10 (staging): GLASS_DUMP / GLASS_SHOT write files and toggle WDA; only honored when DESKDRAWER_DEV=1.
        bool __devHook = Environment.GetEnvironmentVariable("DESKDRAWER_DEV") == "1";
        string __dumpEnv = Environment.GetEnvironmentVariable("DESKDRAWER_GLASS_DUMP");
        string __shotEnv = Environment.GetEnvironmentVariable("DESKDRAWER_GLASS_SHOT");
        if (!__devHook && (!string.IsNullOrEmpty(__dumpEnv) || !string.IsNullOrEmpty(__shotEnv)))
            Log.Write("glass live qa hooks ignored (dev only)");
        _dumpPath = __devHook ? __dumpEnv : null;
        _dumped = false;
        _timer.Start();
        Tick();
        if (_qaTried) return;
        _qaTried = true;
        string shot = __devHook ? __shotEnv : null;
        if (string.IsNullOrEmpty(shot)) return;
        int delay = 1600;
        try { int.TryParse(Environment.GetEnvironmentVariable("DESKDRAWER_GLASS_SHOT_DELAY"), out delay); } catch (Exception) { }
        if (delay < 400) delay = 400;
        DispatcherTimer qa = new DispatcherTimer();
        qa.Interval = TimeSpan.FromMilliseconds(delay);
        qa.Tick += delegate { qa.Stop(); DoQaShot(shot); };
        qa.Start();
        Log.Write("glass live qa shot in " + delay + "ms");
    }

    public void Stop()
    {
        _running = false;
        try { _timer.Stop(); } catch (Exception) { }
    }

    // v240：进入工作台 morph 前淡出/收起，避免窗口尺寸变化期间玻璃逐帧重建造成闪跳
    public void SuspendForMorph()
    {
        if (_failed || _hwnd == IntPtr.Zero) return;
        _running = false;
        try { _timer.Stop(); } catch (Exception) { }
        _fadePending = false;
        _img.BeginAnimation(UIElement.OpacityProperty, null);
        if (Fx.ReducedMotion || _img.Visibility != Visibility.Visible)
        {
            _img.Opacity = 0.0;
            _img.Visibility = Visibility.Collapsed;
            Log.Write("glass live morph suspend");
            return;
        }
        Fx.Fade(_img, _img.Opacity, 0.0, Fx.DrawerGlassOut, 0,
            delegate { if (!_running) _img.Visibility = Visibility.Collapsed; });
        Log.Write("glass live morph suspend fade " + Fx.DrawerGlassOut + "ms");
    }

    public void ResumeAfterMorph()
    {
        Start();
        Log.Write("glass live morph resume");
    }

    // v280：玻璃显现加载动画（drawer\docs\design\2026-12-31-glass-reveal-design.md）
    bool _revealManual;

    bool _revealNotified;

    Action _revealOnFrame;

    public void PrepareReveal(Action onFirstFrame)
    {
        _revealManual = true;
        _revealNotified = false;
        _revealOnFrame = onFirstFrame;
        _fadePending = false;
        _img.BeginAnimation(UIElement.OpacityProperty, null);
        _img.Opacity = 0.0;
        _img.Visibility = Visibility.Collapsed;
        Log.Write("glass live reveal arm");
    }

    public void ReleaseRevealArm()
    {
        _revealOnFrame = null;
        if (!_revealManual) return;
        _revealManual = false;
        _revealNotified = false;
        Log.Write("glass live reveal release");
    }

    public void AbortRevealArm()
    {
        _revealOnFrame = null;
        _revealManual = false;
        _revealNotified = false;
        _fadePending = false;
        try { _timer.Stop(); } catch (Exception) { }
        _running = false;
        _img.BeginAnimation(UIElement.OpacityProperty, null);
        _img.Opacity = 0.0;
        _img.Visibility = Visibility.Collapsed;
    }

    public void RevealSet(double opacity)
    {
        if (opacity < 0) opacity = 0;
        if (opacity > 1) opacity = 1;
        _img.BeginAnimation(UIElement.OpacityProperty, null);
        _img.Opacity = opacity;
        _img.Visibility = opacity > 0.001 ? Visibility.Visible : Visibility.Collapsed;
    }

    public void RevealFadeTo(double to, int ms, Action done)
    {
        if (to < 0) to = 0;
        if (to > 1) to = 1;
        _img.Visibility = Visibility.Visible;
        Fx.Fade(_img, _img.Opacity, to, ms, 0, delegate
        {
            _img.BeginAnimation(UIElement.OpacityProperty, null);
            _img.Opacity = to;
            if (to <= 0.001) _img.Visibility = Visibility.Collapsed;
            if (done != null) done();
        });
    }

    /// <summary>v111: 设置中心切换「在截图和录屏中隐藏抽屉」后立即生效（无需重启）。</summary>
    public void ApplyCapturePolicy()
    {
        if (_hwnd == IntPtr.Zero) return;
        bool hide = HideRequested;
        bool ok = SetWda(CapturePolicy.SteadyAffinity(hide));
        Log.Write("glass live capture apply hide=" + (hide ? 1 : 0) + " ok=" + ok);
    }

    void DoQaShot(string path)
    {
        if (_qaRunning) return;
        _qaRunning = true;
        _running = false;
        _timer.Stop();
        SetWda(WDA_NONE);
        DispatcherTimer wait = new DispatcherTimer();
        wait.Interval = TimeSpan.FromMilliseconds(320);
        wait.Tick += delegate
        {
            wait.Stop();
            try
            {
                SaveScreen(path);
                Log.Write("glass shot saved " + path);
            }
            catch (Exception ex) { Log.Write("glass shot fail " + ex.Message); }
            SetWda(CapturePolicy.SteadyAffinity(HideRequested));
            _qaRunning = false;
            _running = true;
            _timer.Start();
            string exitFlag = Environment.GetEnvironmentVariable("DESKDRAWER_DEV") == "1"
                ? Environment.GetEnvironmentVariable("DESKDRAWER_GLASS_SHOT_EXIT") : "0";
            if (exitFlag != "0") { try { Application.Current.Shutdown(); } catch (Exception) { } }
        };
        wait.Start();
    }

    static void SaveScreen(string path)
    {
        int sw = GetSystemMetrics(0), sh = GetSystemMetrics(1);
        using (D.Bitmap bmp = new D.Bitmap(sw, sh, DI.PixelFormat.Format32bppArgb))
        using (D.Graphics g = D.Graphics.FromImage(bmp))
        {
            g.CopyFromScreen(0, 0, 0, 0, new D.Size(sw, sh), D.CopyPixelOperation.SourceCopy);
            bmp.Save(path, DI.ImageFormat.Png);
        }
    }

    void Tick()
    {
        if (!_running || _failed || _win == null || !_win.IsVisible) return;
        if (Pause != null) { try { if (Pause()) return; } catch (Exception) { } }
        RECT r;
        if (!GetWindowRect(_hwnd, out r)) return;
        int w = r.Right - r.Left, h = r.Bottom - r.Top;
        if (w < 40 || h < 40) return;
        int sw = GetSystemMetrics(0), sh = GetSystemMetrics(1);
        if (r.Left >= sw || r.Top >= sh || r.Right <= 0 || r.Bottom <= 0) return;
        // v107: capture a padded rect so the refraction band can sample real backdrop pixels
        // outside the window edge (kernel reach = Refract + Chroma + 8/3 * Blur sigma).
        int pad = (int)Math.Ceiling(_fx.RefractPx + _fx.ChromaPx + _fx.BlurPx * 2.667) + 2;
        int cx = r.Left - pad, cy = r.Top - pad;
        int cw = w + pad * 2, ch = h + pad * 2;
        if (cx < 0) cx = 0;
        if (cy < 0) cy = 0;
        if (cx + cw > sw) cw = sw - cx;
        if (cy + ch > sh) ch = sh - cy;
        if (cw < w || ch < h) return;
        int ox = r.Left - cx, oy = r.Top - cy;
        if (_wb == null || _wb.PixelWidth != cw || _wb.PixelHeight != ch)
        {
            try { Recreate(cw, ch, w, h, ox, oy); } catch (Exception ex) { Log.Write("glass live recreate fail " + ex.Message); Fail("surface"); return; }
        }
        UpdatePointer(r, w, h);
        if (_cap == null) return;
        bool hideNow = HideRequested;
        bool grabbed;
        if (CapturePolicy.NeedsPerFrameToggle(hideNow))
        {
            // v111: 可见模式下只在抓屏这一瞬间排除自己（防自抓反馈/重影），BitBlt 返回后立刻恢复可见
            SetWda(CapturePolicy.CaptureMomentAffinity(hideNow));
            try { grabbed = _cap.Grab(cx, cy); }
            finally { SetWda(CapturePolicy.AfterCaptureAffinity(hideNow)); }
        }
        else
        {
            grabbed = _cap.Grab(cx, cy);
        }
        if (!grabbed)
        {
            _fails++;
            if (_fails >= 4) Fail("grab failed");
            return;
        }
        _fails = 0;
        try { _cap.BlitTo(_wb); }
        catch (Exception ex) { _fails++; Log.Write("glass live blit fail " + ex.Message); return; }
        _fx.Size = new Point(w, h);
        _fx.TexSize = new Point(cw, ch);
        _fx.Pad = new Point(ox, oy);
        // dev-only diagnostic: DESKDRAWER_GLASS_DUMP=<png path> saves the raw captured frame
        if (!_dumped && !string.IsNullOrEmpty(_dumpPath) && Environment.TickCount - _startedTick >= 3000)
        {
            _dumped = true;
            try
            {
                using (FileStream fs = File.Create(_dumpPath))
                {
                    PngBitmapEncoder enc = new PngBitmapEncoder();
                    enc.Frames.Add(BitmapFrame.Create(_wb));
                    enc.Save(fs);
                }
                Log.Write("glass dump " + w + "x" + h + " at " + r.Left + "," + r.Top + " -> " + _dumpPath);
            }
            catch (Exception ex) { Log.Write("glass dump fail " + ex.Message); }
        }
        if (_revealManual && !_revealNotified)
        {
            _revealNotified = true;
            _img.BeginAnimation(UIElement.OpacityProperty, null);
            _img.Opacity = 0.0;
            _img.Visibility = Visibility.Visible;
            Action cb = _revealOnFrame;
            _revealOnFrame = null;
            Log.Write("glass live reveal first frame " + w + "x" + h);
            if (cb != null)
            {
                try { cb(); }
                catch (Exception __rx) { Log.Write("glass live reveal callback fail " + __rx.Message); }
            }
        }
        if (_fadePending)
        {
            _fadePending = false;
            _img.Visibility = Visibility.Visible;
            _img.BeginAnimation(UIElement.OpacityProperty, null);
            if (Fx.ReducedMotion)
            {
                _img.Opacity = 1.0;
            }
            else
            {
                _img.Opacity = 0.0;
                DoubleAnimation fadeIn = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(Fx.DrawerGlassIn));
                fadeIn.EasingFunction = Fx.EaseDecel();
                fadeIn.FillBehavior = FillBehavior.HoldEnd;
                fadeIn.Completed += delegate { _img.BeginAnimation(UIElement.OpacityProperty, null); _img.Opacity = 1.0; };
                _img.BeginAnimation(UIElement.OpacityProperty, fadeIn);
                Log.Write("glass live fade in " + Fx.DrawerGlassIn + "ms");
            }
        }
        if (!_first)
        {
            _first = true;
            Log.Write("glass live first frame " + w + "x" + h + " at " + r.Left + "," + r.Top);
        }
    }

    // v235: 光晕强度目标值（静态可测）——suppress=true 时彻底淡出到 0（鼠标悬停在列表行上）
    internal static double HaloTarget(bool inside, int lvl, bool active, bool suppress)
    {
        if (!inside || suppress) return 0.0;
        if (lvl < 0) lvl = 0;
        if (lvl > 2) lvl = 2;
        double baseStr = lvl >= 2 ? 1.0 : (lvl == 1 ? 0.62 : 0.0);
        return baseStr * (active ? 1.0 : 0.35);
    }

    // v294: smoothing factor for the halo pointer. dt in seconds; 1-exp(-dt/45ms),
    // clamped to 0.25..0.70 so it never freezes and never teleports.
    internal static double PointerAlpha(double dt)
    {
        if (double.IsNaN(dt) || dt < 0.008) dt = 0.008;
        if (dt > 0.1) dt = 0.1;
        double k = 1.0 - Math.Exp(-dt / 0.045);
        if (k < 0.25) k = 0.25;
        if (k > 0.70) k = 0.70;
        return k;
    }

    void UpdatePointer(RECT r, int w, int h)
    {
        long now = Environment.TickCount;
        double dt = _fxLastTick == 0 ? 0.033 : Math.Max(0.004, Math.Min(0.1, (now - _fxLastTick) / 1000.0));
        _fxLastTick = now;
        double lx = 0.0, ly = 0.0;
        bool inside = false, force = false;
        string qa = Environment.GetEnvironmentVariable("DESKDRAWER_POINTER_AT");
        if (!string.IsNullOrEmpty(qa))
        {
            int comma = qa.IndexOf(',');
            double qx, qy;
            if (comma > 0
                && double.TryParse(qa.Substring(0, comma), NumberStyles.Float, CultureInfo.InvariantCulture, out qx)
                && double.TryParse(qa.Substring(comma + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out qy))
            {
                lx = qx; ly = qy; inside = true; force = true;
            }
        }
        if (!force)
        {
            POINT cp;
            if (GetCursorPos(out cp))
            {
                lx = cp.X - r.Left;
                ly = cp.Y - r.Top;
                inside = lx >= 0.0 && ly >= 0.0 && lx < w && ly < h;
            }
        }
        if (inside)
        {
            // v294: frame-rate independent easing — fixed time constant 45ms, clamped so a
            // slow frame never snaps (k<=0.70) and a fast frame still advances (k>=0.25).
            if (_ptrSet)
            {
                double dx = lx - _ptrX, dy = ly - _ptrY;
                double k = PointerAlpha(dt);
                if (force || dx * dx + dy * dy > 2.25) _ptrLastMove = now;
                _ptrX += dx * k; _ptrY += dy * k;
            }
            else
            {
                _ptrSet = true; _ptrLastMove = now;
                _ptrX = lx; _ptrY = ly;
            }
        }
        else
        {
            _ptrSet = false;
        }
        int lvl = 1;
        if (PointerLevelOf != null) { try { lvl = PointerLevelOf(); } catch (Exception) { lvl = 1; } }
        if (lvl < 0) lvl = 0;
        if (lvl > 2) lvl = 2;
        bool active = inside && unchecked(now - _ptrLastMove) < 1800;
        double target = HaloTarget(inside, lvl, active, ThemeFxRuntime.IsSignature);
        _halo += (target - _halo) * Math.Min(1.0, dt * 10.0);
        if (_halo < 0.004) _halo = 0.0;
        _haloRadius = (lvl >= 2 ? 150.0 : 120.0) * _dpi;
        _fx.FxTime = (now % 1000000) / 1000.0;
        _fx.Pointer = new Point(_ptrX, _ptrY);
        _fx.HaloStrength = _halo;
        _fx.RippleStrength = 0.0;
        _fx.HaloRadius = _haloRadius;
    }

    void Recreate(int cw, int ch, int w, int h, int ox, int oy)
    {
        if (_cap != null) { try { _cap.Dispose(); } catch (Exception) { } _cap = null; }
        // v113-perf: 先摘掉旧位图引用，让旧 WriteableBitmap/ImageBrush 在新图分配前就可被回收
        try { if (_img != null) _img.Source = null; } catch (Exception) { }
        try { if (_fx != null) _fx.Input = null; } catch (Exception) { }
        _wb = null;
        _brush = null;
        _wb = new WriteableBitmap(cw, ch, 96, 96, PixelFormats.Bgra32, null);
        _cap = new Grabber(cw, ch);
        _brush = new ImageBrush(_wb);
        _brush.Stretch = Stretch.Fill;
        _fx.Input = _brush;
        _img.Source = _wb;
        // v107: the padded capture extends past the window on all sides; anchor it at (ox,oy)
        _img.HorizontalAlignment = HorizontalAlignment.Left;
        _img.VerticalAlignment = VerticalAlignment.Top;
        _img.Width = cw / _dpi;
        _img.Height = ch / _dpi;
        // v107b: the capture origin is ox/oy px *outside* the window, so the padded image must sit
        // at a NEGATIVE offset. Shader maps uv*TexSize - Pad back to window-local coordinates.
        _img.Margin = new Thickness(-ox / _dpi, -oy / _dpi, 0, 0);
        _fx.Size = new Point(w, h);
        _fx.TexSize = new Point(cw, ch);
        _fx.Pad = new Point(ox, oy);
        Log.Write("glass live surface " + cw + "x" + ch + " win=" + w + "x" + h + " pad=" + ox + "," + oy);
    }

    void Fail(string why)
    {
        if (_failed) return;
        _failed = true;
        _running = false;
        try { _timer.Stop(); } catch (Exception) { }
        _img.Visibility = Visibility.Collapsed;
        Log.Write("glass live fail " + why);
        if (Failed != null) { try { Failed(); } catch (Exception) { } }
    }

    public void Dispose()
    {
        Stop();
        if (_cap != null) { try { _cap.Dispose(); } catch (Exception) { } _cap = null; }
        try { if (_img != null) _img.Source = null; } catch (Exception) { }
        try { if (_fx != null) _fx.Input = null; } catch (Exception) { }
        _wb = null;
        _brush = null;
    }
}
