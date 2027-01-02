// v200-surfacectl: 窗口外观/玻璃材质初始化/BuildUi 骨架——从 Part.UI.cs 拆出的 L4 控制器
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

sealed class SurfaceInitController
{
    ISurfaceInitHost _h;
    bool _roundCornerOn;
    internal SurfaceInitController(ISurfaceInitHost h) { _h = h; }

    internal void ApplyDrawerWidth(int w)
    {
        try
        {
            double nw = Settings.NormalizeDrawerWidth(w);
            if (_h.IsWorkbenchOpen()) { Log.Write("drawer width deferred (workbench) -> " + nw); return; }
            Window win = _h.ShellWindow;
            win.Width = nw;
            Rect wa = AppBar.WorkAreaFor(win);
            win.Left = wa.Right - nw - 1;
            Log.Write("drawer width -> " + nw + " left=" + win.Left);
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

    internal void InitGlassLive(IntPtr cornerHwnd)
    {
        string shader = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "glass.ps");
        if (!System.IO.File.Exists(shader))
        {
            Log.Write("glass live shader missing: " + shader);
            return;
        }
        double dpi = 1.0;
        try
        {
            System.Windows.Interop.HwndSource hs = System.Windows.Interop.HwndSource.FromHwnd(cornerHwnd);
            if (hs != null && hs.CompositionTarget != null) dpi = hs.CompositionTarget.TransformToDevice.M11;
        }
        catch (Exception) { }
        GlassLive live = new GlassLive(_h.ShellWindow, dpi);
        live.HideInCaptureOf = delegate { return _h.App != null && _h.App.S != null && _h.App.S.HideInCapture; };
        if (!live.Attach(cornerHwnd)) { Log.Write("glass live unavailable (wda)"); FallbackOpaque(); return; }
        live.Pause = delegate { return _h.IsDragBusy() || HoverDockController.MotionActive; };
        live.PointerLevelOf = delegate { return Fx.ReducedMotion ? 0 : (_h.App != null && _h.App.S != null ? _h.App.S.PointerFx : 1); };
        live.Failed = delegate
        {
            Log.Write("glass live fallback opaque");
            FallbackOpaque();
        };
        _h.AdoptGlassLive(live);
        Grid layers = _h.LayersRoot;
        if (layers != null) layers.Children.Insert(0, live.Layer);
        SolidColorBrush glassBase = GlassBaseBrush();
        _h.ShellWindow.Background = glassBase;
        Log.Write("glass live window base #" + glassBase.Color.R.ToString("X2") + glassBase.Color.G.ToString("X2") + glassBase.Color.B.ToString("X2"));
        Log.Write("glass live enabled dpi=" + dpi.ToString("0.00"));
        ApplyPointerSettings();
    }

    // v240：真玻璃未就绪/过渡期不再露黑底；用主题 Surface(浅)/Raised(深) 实色兜底
    internal static SolidColorBrush GlassBaseBrush()
    {
        Color c = Color.FromRgb(0x14, 0x1C, 0x28);
        try
        {
            SolidColorBrush src = (UiTheme.Spec != null && UiTheme.Spec.IsLight) ? UiTheme.Surface : UiTheme.Raised;
            if (src != null) c = src.Color;
        }
        catch (Exception) { }
        c.A = 255;
        SolidColorBrush b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    internal void FallbackOpaque()
    {
        Border root = _h.RootBorder;
        if (root == null) return;
        root.Background = UiTheme.BackgroundBrush();
        root.BorderThickness = new Thickness(1);
        root.BorderBrush = UiTheme.Stroke;
        ApplyPointerSettings();
    }

    // v133-ghostframe: 仅在可见窗口上启用 DWM 圆角；隐藏/关闭后立刻写回 DONOTROUND，避免隐藏窗口被 DWM 合成出圆角空框
    internal void SetRoundCorner(bool round)
    {
        try
        {
            IntPtr h = new System.Windows.Interop.WindowInteropHelper(_h.ShellWindow).Handle;
            if (h == IntPtr.Zero) return;
            if (_roundCornerOn == round) return;
            _roundCornerOn = round;
            bool ok = Glass.FlatCorners(h, round);
            Log.Write("corners pref=" + Glass.CornerPreference(round) + " round=" + round + " visible=" + _h.ShellWindow.IsVisible + " ok=" + ok);
        }
        catch (Exception ex) { Log.Write("corners set fail " + ex.Message); }
    }

    internal void ApplyPointerSettings()
    {
        if (!_h.PointerFxReady) return;
        int lvl = _h.App != null && _h.App.S != null ? _h.App.S.PointerFx : 1;
        bool reduced = Fx.ReducedMotion;
        if (reduced) lvl = 0;   // v113 P0-A：reduced-motion 时鼠标光晕/涟漪一并关闭（真玻璃经 PointerLevelOf 取 0）
        bool liveOk = _h.GlassLiveOn && _h.GlassLiveActive;
        bool useWpfPointer = !liveOk || ThemeFxRuntime.IsSignature;
        _h.ConfigurePointerFx(useWpfPointer, lvl);
        Log.Write("pointer fx=" + lvl + " wpf=" + useWpfPointer + (reduced ? " reduced=1" : ""));
    }

    internal void BuildUi()
    {
        Window win = _h.ShellWindow;
        Border root = new Border();
        _h.RootBorder = root;
        // v74j: 圆角交给 DWM 裁剪（太小的自绘圆角会在外面露出模糊底）
        root.CornerRadius = new CornerRadius(0);
        // v83b/v95 test switches kept for the sheen/glow blocks below
        bool alphaTest = Environment.GetEnvironmentVariable("DESKDRAWER_ALPHA_TEST") == "1";
        bool g2 = Environment.GetEnvironmentVariable("DESKDRAWER_GLASS") != "1";
        // v105 batch 1: opaque theme gradient replaces the screenshot fake-glass backdrop.
        if (_h.MaterialOpaque) root.Background = UiTheme.BackgroundBrush();
        else root.Background = Brushes.Transparent;
        root.BorderBrush = UiTheme.Stroke;
        root.BorderThickness = _h.GlassLiveOn ? new Thickness(0) : new Thickness(1);
        // v74: 非分层窗口里外阴影会被窗口边框裁掉，反而在面板内侧留一圈脏边，故去掉；
        // 改为靠 1px 亮边 + Windows 11 DWM 圆角区分边界。
        win.Content = root;

        Grid grid = new Grid();
        grid.Resources[typeof(ToolTip)] = Ui.ToolTipStyle();
        grid.Margin = new Thickness(20, 16, 20, 10);   // v131 Shell v2: 420 高 / 上下留白收敛
        _h.GridRoot = grid;
        // v105 batch 1: opaque theme surface — no screenshot/glass sheen layers.
        Grid layers = new Grid();
        _h.LayersRoot = layers;
        if (_h.MaterialOpaque) layers.Children.Add(ThemeBackground.CreateLayer());
        _h.InstallZoneGlow(layers, _h.Tab);   // v132: four-zone ambient glow (page-coloured)
        _h.InstallPointerFx(layers);
        ClickRipple.Install(layers);   // v132: shared click ripple layer (above content, IsHitTestVisible=false, ZIndex 300)
        try { ThemeAmbientLayer.SetMaterialMode(_h.GlassLiveOn, _h.MaterialOpaque); } catch (Exception __ex) { Log.Swallow(__ex); }
        try { ThemeAmbientLayer.Install(layers); } catch (Exception __ex) { Log.Swallow(__ex); }   // v310: 特色主题氛围背景层（内容之下；真玻璃层 Insert(0) 在其下）
        layers.Children.Add(grid);
        root.Child = layers;
        if (_h.MaterialOpaque) ThemeBackground.Setup(root);
        _h.AttachPointerFx();

        _h.BuildChrome(grid);
    }

internal void StartGlassAndCapture()
{
    GlassLive live = _h.LiveGlass as GlassLive;
    if (live != null)
    {
        try { live.Start(); }
        catch (Exception __gx) { Log.Swallow(__gx); }
    }
    else
    {
        try
        {
            global::System.Windows.Interop.WindowInteropHelper __ch = new global::System.Windows.Interop.WindowInteropHelper(_h.ShellWindow);
            if (__ch.Handle != IntPtr.Zero && _h.App != null && _h.App.S != null)
                CapturePolicy.ApplyWindow(__ch.Handle, _h.App.S.HideInCapture);
        }
        catch (Exception __cx) { Log.Swallow(__cx); }
    }
}
}
