// v211-bootstrapctl: DrawerWindow 构造期初始化主体——从 Part.UI.cs 拆出的 L4 控制器
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

sealed class WindowBootstrapController
{
    IWindowBootstrapHost _h;
    internal WindowBootstrapController(IWindowBootstrapHost h) { _h = h; }

    internal void Initialize()
    {
        Window win = _h.ShellWindow;
        win.Title = "抽屉";
        win.WindowStyle = WindowStyle.None;
        // v74: 不再用分层窗口。分层窗口会被系统关掉 ClearType，文字发虚；
        // 改成非分层 + DWM 亚克力后既保留背景模糊，又能恢复 ClearType。
        win.AllowsTransparency = false;
        win.Background = Brushes.Transparent;
        win.ShowInTaskbar = false;
        win.Topmost = true;
        win.ResizeMode = ResizeMode.NoResize;
        win.Width = Ui.DrawerWidth;
        win.Height = 720;
        win.WindowStartupLocation = WindowStartupLocation.Manual;
        win.FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI");
        win.UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(win, TextFormattingMode.Display);
        _h.BuildUi();
        _h.Pinned = _h.App.S.PinOpen;
        _h.ApplyPinVisual();
        // v74: 非分层窗口 + 亚克力（失败也只是退回纯深色底，不影响使用）
        // v74b: 必须赶在首次 OpenDrawer 之前把句柄建好，否则旧的自绘模糊底会先跑一次并把渐变底盖掉。
        new System.Windows.Interop.WindowInteropHelper(win).EnsureHandle();
        // v105 batch 1: fake glass disabled; the opaque theme gradient is the backdrop.
        // v105e: 恢复 DWM 系统圆角（去假玻璃时把旧 Glass.Setup 里的 FlatCorners 调用一并丢了）
        IntPtr cornerHwnd = new System.Windows.Interop.WindowInteropHelper(win).Handle;
        // v133-ghostframe: 构造期窗口处于隐藏态，必须先写 DONOTROUND；ROUND 只在 OpenDrawer Show() 之后由 SetRoundCorner(true) 设置
        Glass.FlatCorners(cornerHwnd, false);
        if (_h.GlassOn)
        {
            try
            {
                System.Windows.Shell.WindowChrome.SetWindowChrome(win, new System.Windows.Shell.WindowChrome
                {
                    CaptionHeight = 0,
                    ResizeBorderThickness = new Thickness(0),
                    GlassFrameThickness = new Thickness(-1),
                    CornerRadius = new CornerRadius(0),
                    UseAeroCaptionButtons = false
                });
                Color bg = UiTheme.Bg0.Color;
                int lum = (bg.R * 299 + bg.G * 587 + bg.B * 114) / 1000;
                int alpha = lum > 128 ? 0xD4 : 0xC0;
                int tint = (alpha << 24) | (bg.B << 16) | (bg.G << 8) | bg.R;
                Glass.Setup(win, tint);
                Log.Write("glass mode on tint=0x" + tint.ToString("X8"));
            }
            catch (Exception ex)
            {
                Log.Write("glass mode fail " + ex.Message);
                Border root = _h.RootBorder;
                if (root != null)
                {
                    root.Background = UiTheme.BackgroundBrush();
                    root.BorderThickness = new Thickness(1);
                    root.BorderBrush = UiTheme.Stroke;
                }
            }
        }
        else if (_h.GlassLiveOn)
        {
            try { _h.InitGlassLive(cornerHwnd); }
            catch (Exception ex) { Log.Write("glass live init fail " + ex.Message); _h.FallbackOpaque(); }
        }
        Log.Write("corners round hwnd=0x" + cornerHwnd.ToInt64().ToString("X") + " pref=" + Glass.GetCornerPreference(cornerHwnd) + " (hidden->DONOTROUND)");
        _h.ApplyPointerSettings();
        _h.WireWindow();
    }
}
