using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;

// v238-neutral-handle: 右缘拉手 —— 中性玻璃细条。
// v284: 以 1.1.2 之前的中性细条为基线（46×±105 感应带，无贴屏磁吸）；加宽为 5×56 → 14×104，展开用 260ms 标准弹簧（约 8% 过冲）。
// 无强调色 / 无装饰渐变 / 无彩色外发光：只用中性半透明面 + 中性 rim + 轻阴影，颜色跟随主题亮度（纸白霜白 / 石墨深灰）。
// 单击打开标准抽屉（PollCursor 轮询 GetAsyncKeyState）；置物架已移除。
sealed class HandleWindow : Window
{
    internal const double WinW = 34.0;     // 命中热区宽（贴右缘）
    internal const double WinH = 150.0;    // 命中热区高
    internal const double ThinW = 5.0;     // v284: 静止：细线宽（1.1.2 前为 4，现加宽到 5）
    internal const double ThinH = 56.0;    // 静止：细线高
    internal const double OpenW = 14.0;    // v284: 展开：细条宽（1.1.2 前为 10，现加宽到 14）
    internal const double OpenH = 104.0;   // 展开：细条高
    internal const double HotW = 46.0;        // v140b 感应带：贴右缘 46 DIP 内
    internal const double HotHalfH = 105.0;   // v140b 感应带：中心上下 ±105 DIP
    internal const double LeaveW = 72.0;      // v140b 离开回差：距右缘 72 DIP 外才收回
    internal const double LeaveHalfH = 135.0; // v140b 离开回差：中心上下 ±135 DIP 外才收回
    const double CornerR = 5.0;
    internal const int ExpandMs = 190;        // v284: 弹簧展开落定时间
    internal const int CollapseMs = 120;      // 收回仍用短缓出
    internal const double SpringOvershoot = 0.08; // v284: 弹簧最大过冲 8%
    const double SpringDecay = 6.5;               // 260ms 内收敛到终值附近
    sealed class SpringEase : IEasingFunction
    {
        public double Ease(double normalizedTime) { return SpringPosition(normalizedTime); }
    }
    internal static double SpringPosition(double t)
    {
        if (t <= 0.0) return 0.0;
        if (t >= 1.0) return 1.0;
        double omega = SpringDecay * Math.PI / -Math.Log(SpringOvershoot);
        double e = Math.Exp(-SpringDecay * t);
        return 1.0 - e * (Math.Cos(omega * t) + (SpringDecay / omega) * Math.Sin(omega * t));
    }
    const double ShadowIdle = 0.20;
    const double ShadowOpen = 0.34;
    const double PressOpacity = 0.84;

    readonly Action _openDrawer;
    readonly Grid _root;
    readonly Border _pill;
    readonly TextBlock _arrow;
    readonly ScaleTransform _pillScale;
    bool _openQueued;
    readonly DropShadowEffect _shadow;
    readonly SolidColorBrush _surfaceThin;
    readonly SolidColorBrush _surfaceOpen;
    readonly SolidColorBrush _rimThin;
    readonly SolidColorBrush _rimOpen;
    readonly DispatcherTimer _edgeTimer;
    readonly DispatcherTimer _poll;
    double _lastWaLeft, _lastWaTop, _lastWaW, _lastWaH;
    bool _expanded;
    bool _demoHover;
    bool _pressed;
    double _centerY;
    bool _pollLogged;
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hwnd);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern short GetAsyncKeyState(int vKey);
    bool _lDown;
    bool _lDownArmed;

    public HandleWindow(Action openDrawer)
    {
        _openDrawer = openDrawer;
        _demoHover = Environment.GetEnvironmentVariable("DESKDRAWER_HANDLE_HOVER") == "1";
        bool light = UiTheme.Spec != null && UiTheme.Spec.IsLight;
        Color baseColor = ResolveBaseColor(light);
        Color thinSurf = SurfaceTone(light, false, baseColor);
        Color openSurf = SurfaceTone(light, true, baseColor);
        Color thinRim = RimTone(light, false);
        Color openRim = RimTone(light, true);
        _surfaceThin = MakeBrush(thinSurf);
        _surfaceOpen = MakeBrush(openSurf);
        _rimThin = MakeBrush(thinRim);
        _rimOpen = MakeBrush(openRim);
        Color glyph = UiTheme.Text2 != null
            ? UiTheme.Text2.Color
            : (light ? Color.FromRgb(0x3E, 0x3B, 0x35) : Color.FromRgb(0xC6, 0xD1, 0xE2));
        SolidColorBrush glyphBrush = new SolidColorBrush(glyph);
        glyphBrush.Freeze();

        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        ResizeMode = ResizeMode.NoResize;
        Topmost = true;
        Width = WinW;
        Height = WinH;
        UseLayoutRounding = true;
        Title = "DeskDrawerHandle";

        _root = new Grid();
        SolidColorBrush hitBg = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));
        hitBg.Freeze();
        _root.Background = hitBg;   // v140b: alpha=1 阴影填满整块 34×150，让透明区也可被命中（逐像素 alpha=0 会穿透）
        _root.Width = WinW;
        _root.Height = WinH;
        _root.Cursor = Cursors.Hand;
        _root.MouseLeftButtonDown += delegate { RequestOpen(); };
        // v140e: 点击改由 PollCursor 轮询 GetAsyncKeyState（鼠标贴屏最右缘时 WPF MouseLeftButtonUp 可能收不到）

        _shadow = new DropShadowEffect();
        _shadow.BlurRadius = 12;
        _shadow.ShadowDepth = 0;
        _shadow.Direction = 270;
        _shadow.Opacity = ShadowIdle;
        _shadow.Color = Colors.Black;

        _pill = new Border();
        _pill.Width = OpenW;
        _pill.Height = OpenH;
        _pill.HorizontalAlignment = HorizontalAlignment.Right;
        _pill.VerticalAlignment = VerticalAlignment.Center;
        _pill.CornerRadius = LeftCapRadius;
        _pill.Background = _surfaceThin;
        _pill.BorderBrush = _rimThin;
        _pill.BorderThickness = new Thickness(1, 1, 0, 1);
        _pill.Effect = _shadow;
        _pill.IsHitTestVisible = false;
        _pill.RenderTransformOrigin = new Point(1, 0.5);
        _pillScale = new ScaleTransform((double)ThinW / OpenW, (double)ThinH / OpenH);
        _pill.RenderTransform = _pillScale;

        // 展开后在细条里淡入一个小箭头（提示可点击打开抽屉）；固定宽度与展开细条一致，保证图标居中
        _arrow = Ui.Md("\uE76B", 9.5, glyphBrush);
        _arrow.Width = OpenW;
        _arrow.TextAlignment = TextAlignment.Center;
        _arrow.HorizontalAlignment = HorizontalAlignment.Center;
        _arrow.VerticalAlignment = VerticalAlignment.Center;
        _arrow.Opacity = 0;
        _arrow.IsHitTestVisible = false;

        Grid pillHost = new Grid();
        pillHost.HorizontalAlignment = HorizontalAlignment.Right;
        pillHost.VerticalAlignment = VerticalAlignment.Center;
        pillHost.Children.Add(_pill);
        pillHost.Children.Add(_arrow);
        _root.Children.Add(pillHost);
        Content = _root;

        Log.Write("handle style neutral-thin light=" + (light ? "1" : "0")
            + " thin=" + ThinW + "x" + ThinH + " open=" + OpenW + "x" + OpenH
            + " surface=" + HexColor(thinSurf) + "/" + HexColor(openSurf)
            + " rim=" + HexColor(thinRim) + "/" + HexColor(openRim));

        SourceInitialized += delegate
        {
            try
            {
                IntPtr h = new System.Windows.Interop.WindowInteropHelper(this).Handle;
                if (h != IntPtr.Zero)
                {
                    int ex = W.GetWindowLong(h, -20);
                    W.SetWindowLong(h, -20, ex | 0x08000000 | 0x00000080);
                }
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
        };
        Loaded += delegate
        {
            Reposition(true);
            if (_demoHover)
            {
                Dispatcher.BeginInvoke(new Action(delegate { SetExpanded(true, "env"); }),
                    DispatcherPriority.ApplicationIdle);
            }
        };
        _edgeTimer = new DispatcherTimer();
        _edgeTimer.Interval = TimeSpan.FromMilliseconds(1500);
        _edgeTimer.Tick += delegate { try { Reposition(false); } catch (Exception __ex) { Log.Swallow(__ex); } };
        _edgeTimer.Start();

        // v140b: 用光标轮询代替 WPF MouseEnter/Leave（透明窗只命中可见像素，导致必须压中细线才展开）
        _poll = new DispatcherTimer(DispatcherPriority.Input);
        _poll.Interval = TimeSpan.FromMilliseconds(8);
        _poll.Tick += delegate { try { PollCursor(); } catch (Exception __ex) { Log.Swallow(__ex); } };
        _poll.Start();
    }

    internal bool IsExpanded { get { return _expanded; } }

    // WPF CornerRadius 顺序是 左上、右上、右下、左下：贴屏右缘只圆左端两角，右端保持直角。
    internal static CornerRadius LeftCapRadius
    {
        get { return new CornerRadius(CornerR, 0, 0, CornerR); }
    }

    static SolidColorBrush MakeBrush(Color c)
    {
        SolidColorBrush b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    static string HexColor(Color c)
    {
        return "#" + c.A.ToString("X2") + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2");
    }

    static Color ResolveBaseColor(bool light)
    {
        ThemeSpec spec = UiTheme.Spec;
        if (spec != null)
        {
            string hex = light ? spec.Surface : spec.Raised;
            int a, r, g, b;
            if (ThemeManager.ParseHexColor(hex, out a, out r, out g, out b))
                return Color.FromRgb((byte)r, (byte)g, (byte)b);
        }
        return light ? Color.FromRgb(0xFD, 0xFB, 0xF7) : Color.FromRgb(0x14, 0x1C, 0x28);
    }

    // 中性玻璃面色：半透明（展开时略密）；RGB 取主题浅色 Surface / 深色 Raised，不取强调色。
    internal static Color SurfaceTone(bool light, bool expanded, Color baseColor)
    {
        byte a;
        if (light) a = expanded ? (byte)0xEE : (byte)0xCC;
        else a = expanded ? (byte)0xE8 : (byte)0xCC;
        return Color.FromArgb(a, baseColor.R, baseColor.G, baseColor.B);
    }

    // 中性 rim：浅色主题暗暖灰细线，深色主题白细线；都不使用强调色。
    internal static Color RimTone(bool light, bool expanded)
    {
        if (light) return Color.FromArgb(expanded ? (byte)0x3D : (byte)0x2A, 0x2A, 0x27, 0x22);
        return Color.FromArgb(expanded ? (byte)0x40 : (byte)0x2A, 0xFF, 0xFF, 0xFF);
    }

    void ApplyPressVisual()
    {
        if (_root != null) _root.Opacity = _pressed ? PressOpacity : 1.0;
    }

    // v1.1: 按下沿即触发（快速点击不再等抬起、也不会被轮询漏掉）；按住不重复，松开只复位。
    internal static bool PollClickEdge(bool down, ref bool wasDown, ref bool armed, bool insidePill)
    {
        if (down)
        {
            if (!wasDown)
            {
                wasDown = true;
                armed = insidePill;
                return insidePill;
            }
            return false;
        }
        if (wasDown)
        {
            wasDown = false;
            armed = false;
        }
        return false;
    }

    // v284: 回到 1.1.2 之前的感应带（纯函数，便于自检）；不再有贴屏磁吸整条右缘热区。
    internal static bool InsideHandleZone(double cursorX, double cursorY, double centerY, double right, bool expanded)
    {
        double dy = Math.Abs(cursorY - centerY);
        if (expanded) return cursorX >= right - LeaveW && dy <= LeaveHalfH;
        return cursorX >= right - HotW && dy <= HotHalfH;
    }

    internal static bool InsideTapZone(double cursorX, double cursorY, double centerY, double right)
    {
        return cursorX >= right - HotW && Math.Abs(cursorY - centerY) <= HotHalfH;
    }

    // v140b: 轮询光标（物理像素→DIP）——进入右缘感应带立刻展开；离开回差带回差收回
    void PollCursor()
    {
        if (!IsVisible || _demoHover)
        {
            // v283: 隐藏/演示态早退也要清掉按键闩锁，避免重新显示后第一次点击被旧状态吞掉
            if (_lDown || _lDownArmed || _pressed)
            {
                _lDown = false;
                _lDownArmed = false;
                if (_pressed)
                {
                    _pressed = false;
                    ApplyPressVisual();
                }
            }
            return;
        }
        W.POINT pt;
        if (!W.GetCursorPos(out pt)) return;
        // 开发验收钩子：DESKDRAWER_FAKE_CURSOR=x,y（物理像素）—— 无真实鼠标时驱动轮询
        try
        {
            string fc = Environment.GetEnvironmentVariable("DESKDRAWER_FAKE_CURSOR");
            if (!string.IsNullOrEmpty(fc))
            {
                string[] ps2 = fc.Split(',');
                int fx, fy;
                if (ps2.Length == 2 && int.TryParse(ps2[0], out fx) && int.TryParse(ps2[1], out fy)) { pt.x = fx; pt.y = fy; }
            }
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        double scale = 1.0;
        IntPtr hwnd = IntPtr.Zero;
        try
        {
            hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
            {
                uint dpi = GetDpiForWindow(hwnd);
                if (dpi >= 96) scale = dpi / 96.0;
            }
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        if (scale <= 0.1) scale = 1.0;
        Rect wa = SystemParameters.WorkArea;
        double cx = pt.x / scale;
        double cy = pt.y / scale;
        bool inside = InsideHandleZone(cx, cy, _centerY, wa.Right, _expanded);
        if (!_pollLogged)
        {
            _pollLogged = true;
            Log.Write("handle poll scale=" + scale + " pt=" + pt.x + "," + pt.y + " cx=" + (int)cx + " cy=" + (int)cy
                + " cyC=" + (int)_centerY + " right=" + (int)wa.Right + " inside=" + inside);
        }
        if (inside != _expanded) SetExpanded(inside, "hover");
        // v140e: 点击检测（全局左键状态 + 可见细条区域），不依赖 WPF 命中测试
        bool ldown = (GetAsyncKeyState(0x01) & 0x8000) != 0;
        if (!ldown && inside && Environment.GetEnvironmentVariable("DESKDRAWER_QA_HANDLE_CLICK") == "1")
        {
            ldown = true;
            Environment.SetEnvironmentVariable("DESKDRAWER_QA_HANDLE_CLICK", null);
        }
        // v1.1: 点击命中区＝整条感应带（原先只有可见细条 4/10 DIP 宽，很难点中）
        bool insidePill = InsideTapZone(cx, cy, _centerY, wa.Right);
        bool pressedNow = ldown && insidePill;
        if (pressedNow != _pressed)
        {
            _pressed = pressedNow;
            ApplyPressVisual();
        }
        if (PollClickEdge(ldown, ref _lDown, ref _lDownArmed, insidePill))
        {
            Log.Write("handle click (poll)");
            RequestOpen();
        }
    }

    void RequestOpen()
    {
        if (_openQueued) return;
        _openQueued = true;
        Dispatcher.BeginInvoke(new Action(delegate
        {
            _openQueued = false;
            try { if (_openDrawer != null) _openDrawer(); }
            catch (Exception __ex) { Log.Swallow(__ex); }
        }), DispatcherPriority.Input);
    }

    internal void SetExpanded(bool on, string why)
    {
        if (_expanded == on) return;
        _expanded = on;
        double sx = on ? 1.0 : (double)ThinW / OpenW;
        double sy = on ? 1.0 : (double)ThinH / OpenH;
        double arrowOp = on ? 1.0 : 0.0;
        double shadowOp = on ? ShadowOpen : ShadowIdle;
        _pill.Background = on ? _surfaceOpen : _surfaceThin;
        _pill.BorderBrush = on ? _rimOpen : _rimThin;
        if (!on) { _pressed = false; ApplyPressVisual(); }

        if (Fx.ReducedMotion)
        {
            _pillScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            _pillScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            _arrow.BeginAnimation(UIElement.OpacityProperty, null);
            _shadow.BeginAnimation(DropShadowEffect.OpacityProperty, null);
            _pillScale.ScaleX = sx;
            _pillScale.ScaleY = sy;
            _arrow.Opacity = arrowOp;
            _shadow.Opacity = shadowOp;
        }
        else
        {
            double fromSx = _pillScale.ScaleX;
            double fromSy = _pillScale.ScaleY;
            double fromArrow = _arrow.Opacity;
            double fromShadow = _shadow.Opacity;
            CubicEase ease = new CubicEase();
            ease.EasingMode = EasingMode.EaseOut;
            if (on)
            {
                SpringEase spring = new SpringEase();
                _pillScale.BeginAnimation(ScaleTransform.ScaleXProperty, MakeAnim(fromSx, sx, ExpandMs, spring, 0));
                _pillScale.BeginAnimation(ScaleTransform.ScaleYProperty, MakeAnim(fromSy, sy, ExpandMs, spring, 0));
                _arrow.BeginAnimation(UIElement.OpacityProperty, MakeAnim(fromArrow, arrowOp, CollapseMs, ease, 55));
                _shadow.BeginAnimation(DropShadowEffect.OpacityProperty, MakeAnim(fromShadow, shadowOp, ExpandMs, spring, 0));
            }
            else
            {
                _pillScale.BeginAnimation(ScaleTransform.ScaleXProperty, MakeAnim(fromSx, sx, CollapseMs, ease, 0));
                _pillScale.BeginAnimation(ScaleTransform.ScaleYProperty, MakeAnim(fromSy, sy, CollapseMs, ease, 0));
                _arrow.BeginAnimation(UIElement.OpacityProperty, MakeAnim(fromArrow, arrowOp, 110, ease, 0));
                _shadow.BeginAnimation(DropShadowEffect.OpacityProperty, MakeAnim(fromShadow, shadowOp, CollapseMs, ease, 0));
            }
        }
        Log.Write("handle " + (on ? "expand" : "thin") + " why=" + why + " w=" + (on ? OpenW : ThinW) + " h=" + (on ? OpenH : ThinH));
    }



    static DoubleAnimation MakeAnim(double from, double to, int ms, IEasingFunction ease, int delayMs)
    {
        DoubleAnimation a = new DoubleAnimation();
        a.From = from;
        a.To = to;
        a.Duration = new Duration(TimeSpan.FromMilliseconds(ms));
        a.EasingFunction = ease;
        if (delayMs > 0) a.BeginTime = TimeSpan.FromMilliseconds(delayMs);
        a.FillBehavior = FillBehavior.HoldEnd;
        return a;
    }

    void Reposition(bool force)
    {
        Rect wa = SystemParameters.WorkArea;
        bool changed = !force
            && (Math.Abs(wa.Left - _lastWaLeft) > 0.5 || Math.Abs(wa.Top - _lastWaTop) > 0.5
                || Math.Abs(wa.Width - _lastWaW) > 0.5 || Math.Abs(wa.Height - _lastWaH) > 0.5);
        _lastWaLeft = wa.Left;
        _lastWaTop = wa.Top;
        _lastWaW = wa.Width;
        _lastWaH = wa.Height;
        double nl = wa.Right - Width;
        double nt = wa.Top + Math.Max(0, (wa.Height - Height) / 2.0);
        _centerY = nt + Height / 2.0;
        if (!force && !changed && Math.Abs(Left - nl) < 0.5 && Math.Abs(Top - nt) < 0.5) return;
        Left = nl;
        Top = nt;
        if (changed) Log.Write("handle reposition left=" + (int)Math.Round(Left) + " top=" + (int)Math.Round(Top));
    }
}
