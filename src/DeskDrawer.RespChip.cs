using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

/// <summary>
/// v242-respchips / v244-chipglass: 响应式标签（1A+2B）。
/// 全称与紧凑共用「色点 + 文字 + 计数」语法；整条放不下时整行切紧凑（色点 + 首字 + 计数），
/// 鼠标悬停时原位展开余名（150ms），玻璃胶囊表面随悬停/选中/拖入切换；离开后 120ms 收回。
/// </summary>
sealed class RespChip : Border
{
    internal const int OpenMs = 150;
    internal const int CloseMs = 120;
    internal const int LeaveDelayMs = 90;
    internal const double FitSlack = 0.5;
    internal const double PillRadius = 14.0;

    static readonly Stopwatch _clock = Stopwatch.StartNew();
    // v286: 悬停弹性（独立 RenderTransform，不改布局与槽位）
    static RespChip _hoverChip;
    double _fxScale = 1.0, _fxShift = 0.0, _fxVelScale = 0.0, _fxVelShift = 0.0;
    double _fxTargetScale = 1.0, _fxTargetShift = 0.0;
    bool _fxRunning;
    long _fxLastTicks;
    ScaleTransform _fxScaleTransform;
    TranslateTransform _fxShiftTransform;

    FrameworkElement _fullView;
    FrameworkElement _compactView;
    Border _slot;
    string _label = "";
    object _fullTooltip;
    bool _hasFullTooltip;
    bool _suppressTooltip;
    double _slotNatural;
    double _fullWidth;
    double _compactWidth;
    bool _compactMode;
    bool _expanded;
    bool _animating;
    double _animFrom;
    double _animTo;
    double _animStartMs;
    int _animDurMs;
    DispatcherTimer _leaveTimer;
    Thickness _fullPadding;
    Thickness _fullMargin;
    Thickness _compactPadding;
    Thickness _compactMargin;
    bool _glassActive;
    bool _glassHover;
    bool _glassDrop;
    Border _glassSheen;
    Brush _fillIdle, _fillHover, _fillActive;
    Brush _rimIdle, _rimHover, _rimActive, _rimActiveHot;

    internal double FullWidth { get { return _fullWidth; } }
    internal double CompactWidth { get { return _compactWidth; } }
    internal double SlotNaturalWidth { get { return _slotNatural; } }
    internal bool IsCompactMode { get { return _compactMode; } }
    internal bool IsExpanded { get { return _expanded; } }
    internal string ChipLabel { get { return _label; } }

    internal static bool ForceCompact
    {
        get { return string.Equals(Environment.GetEnvironmentVariable("DESKDRAWER_RESP_FORCE"), "compact", StringComparison.OrdinalIgnoreCase); }
    }

    internal static string HoverDemoLabel
    {
        get { return Environment.GetEnvironmentVariable("DESKDRAWER_RESP_HOVER") ?? ""; }
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (!_compactMode || _suppressTooltip || e.Property != ToolTipProperty) return;
        if (e.NewValue == null) return;
        _fullTooltip = e.NewValue;
        _hasFullTooltip = true;
        _suppressTooltip = true;
        try { ToolTip = null; }
        finally { _suppressTooltip = false; }
    }

    static bool DevLogOn
    {
        get { return ForceCompact || HoverDemoLabel.Length > 0; }
    }

    internal void Init(FrameworkElement fullView, FrameworkElement compactView, Border slot, string label)
    {
        Init(fullView, compactView, slot, label, Padding, Margin);
    }

    internal void Init(FrameworkElement fullView, FrameworkElement compactView, Border slot, string label, Thickness compactPadding, Thickness compactMargin)
    {
        _fullView = fullView;
        _compactView = compactView;
        _slot = slot;
        _label = label ?? "";
        _fullPadding = Padding;
        _fullMargin = Margin;
        _compactPadding = compactPadding;
        _compactMargin = compactMargin;
        _glassSheen = new Border();
        _glassSheen.Height = 1;
        _glassSheen.CornerRadius = new CornerRadius(0.5);
        _glassSheen.HorizontalAlignment = HorizontalAlignment.Stretch;
        _glassSheen.VerticalAlignment = VerticalAlignment.Top;
        _glassSheen.Margin = new Thickness(12, 0, 12, 0);
        _glassSheen.Background = FrozenBrush(Color.FromArgb(UiTheme.Spec != null && UiTheme.Spec.IsLight ? (byte)235 : (byte)120, 255, 255, 255));
        _glassSheen.IsHitTestVisible = false;
        Grid root = new Grid();
        root.Children.Add(_fullView);
        root.Children.Add(_compactView);
        root.Children.Add(_glassSheen);
        Child = root;
        _fullView.Visibility = Visibility.Visible;
        _compactView.Visibility = Visibility.Collapsed;
        _slot.Width = 0;

        // v242b: 全名/紧凑各自用真实 Padding 量宽（边距单独加回），避免紧凑态沿用全名的厚胶囊撑破一行
        Padding = _fullPadding;
        Margin = new Thickness(0);
        InvalidateMeasure();
        Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        _fullWidth = DesiredSize.Width + _fullMargin.Left + _fullMargin.Right;

        _fullView.Visibility = Visibility.Collapsed;
        _compactView.Visibility = Visibility.Visible;
        Padding = _compactPadding;
        InvalidateMeasure();
        Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        _compactWidth = DesiredSize.Width + _compactMargin.Left + _compactMargin.Right;

        _slot.Width = double.NaN;
        _slot.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        _slotNatural = _slot.DesiredSize.Width;
        _slot.Width = 0;

        _fullView.Visibility = Visibility.Visible;
        _compactView.Visibility = Visibility.Collapsed;
        Padding = _fullPadding;
        Margin = _fullMargin;
        InvalidateMeasure();

        MouseEnter += OnChipMouseEnter;
        MouseLeave += OnChipMouseLeave;
        Unloaded += OnChipUnloaded;

        string hover = HoverDemoLabel;
        if (ForceCompact && hover.Length > 0 && _label.IndexOf(hover, StringComparison.Ordinal) >= 0)
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                SetCompact(true);
                SetExpanded(true);
                OnChipMouseEnter(this, null);
            }), DispatcherPriority.Loaded);
        }
    }

    internal static void SplitLabel(string label, out string badge, out string rest)
    {
        string s = (label ?? "").Trim();
        if (s.Length == 0)
        {
            badge = "·";
            rest = "";
            return;
        }
        string first = StringInfo.GetNextTextElement(s);
        badge = first;
        rest = s.Substring(first.Length);
    }

    internal static bool NeedsCompact(double fullTotal, double available)
    {
        if (available <= 1.0) return false;
        return fullTotal > available + FitSlack;
    }

    internal static bool NeedsScroll(bool compact, double compactTotal, double available)
    {
        if (!compact || available <= 1.0) return false;
        return compactTotal > available + FitSlack;
    }

    // v245-wheelhscroll: 溢出标签条把鼠标滚轮映射为横向滚动（每格 60 DIP，触控板按 delta 比例）。
    internal const double WheelStepPx = 60.0;
    internal const double WheelNotchDelta = 120.0;

    internal static double WheelHorizontalTarget(double current, double max, int delta)
    {
        if (max <= 0.0 || delta == 0) return current;
        double want = current - (delta / WheelNotchDelta) * WheelStepPx;
        if (want < 0.0) return 0.0;
        if (want > max) return max;
        return want;
    }

    internal static bool HandleHorizontalWheel(ScrollViewer sv, MouseWheelEventArgs e, string logTag)
    {
        if (sv == null || e == null || e.Delta == 0) return false;
        double max = sv.ScrollableWidth;
        if (max <= FitSlack) return false;
        double cur = sv.HorizontalOffset;
        double want = WheelHorizontalTarget(cur, max, e.Delta);
        bool atEdge = (e.Delta > 0 && cur <= 0.5) || (e.Delta < 0 && cur >= max - 0.5);
        if (atEdge) ScrollFx.Bounce(sv, true, e.Delta);
        if (Math.Abs(want - cur) > 0.05) sv.ScrollToHorizontalOffset(want);
        if (Environment.GetEnvironmentVariable("DESKDRAWER_LOG_WHEEL") == "1")
            Log.Write(logTag + " off=" + cur.ToString("0.0") + " -> " + want.ToString("0.0") + " max=" + max.ToString("0.0") + " delta=" + e.Delta);
        e.Handled = true;
        return true;
    }

    internal static Color Opaque(Color c)
    {
        if (c.A == 255) return c;
        return Color.FromArgb(255, c.R, c.G, c.B);
    }

    internal static SolidColorBrush FrozenBrush(Color c)
    {
        SolidColorBrush b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    static double Channel(double v)
    {
        double s = v / 255.0;
        return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
    }

    internal static double Luminance(Color c)
    {
        return 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);
    }

    internal static double ContrastRatio(Color a, Color b)
    {
        double la = Luminance(Opaque(a));
        double lb = Luminance(Opaque(b));
        if (la < lb) { double t = la; la = lb; lb = t; }
        return (la + 0.05) / (lb + 0.05);
    }

    internal static Color PickInk(Color bg)
    {
        bg = Opaque(bg);
        Color a = UiTheme.Text1 != null ? Opaque(UiTheme.Text1.Color) : Color.FromRgb(20, 24, 31);
        Color b = UiTheme.Bg2 != null ? Opaque(UiTheme.Bg2.Color) : Colors.White;
        double ca = ContrastRatio(bg, a);
        double cb = ContrastRatio(bg, b);
        return ca >= cb ? a : b;
    }

    internal static Border MakeBadge(string glyph, Color bgColor, bool outline)
    {
        Color bg = Opaque(bgColor);
        Border badge = new Border();
        badge.Width = 16;
        badge.Height = 16;
        badge.CornerRadius = new CornerRadius(Ui.RXs);
        badge.Background = FrozenBrush(bg);
        if (outline)
        {
            badge.BorderBrush = UiTheme.Stroke;
            badge.BorderThickness = new Thickness(1);
        }
        badge.VerticalAlignment = VerticalAlignment.Center;
        badge.ClipToBounds = true;
        TextBlock t = Ui.Txt(glyph, Ui.FsCaption, FrozenBrush(PickInk(bg)), FontWeights.SemiBold);
        t.HorizontalAlignment = HorizontalAlignment.Center;
        t.VerticalAlignment = VerticalAlignment.Center;
        t.TextAlignment = TextAlignment.Center;
        t.TextTrimming = TextTrimming.None;
        t.Margin = new Thickness(0);
        badge.Child = t;
        return badge;
    }

    // v244: 统一胶囊 —— 6px 色点；紧凑态用色点 + 首字 + 余部 slot + 计数，不再用彩色小方块徽标。
    internal static Border MakeDot(Brush brush, double rightMargin)
    {
        Border dot = new Border();
        dot.Width = 6;
        dot.Height = 6;
        dot.CornerRadius = new CornerRadius(3);
        dot.Background = brush ?? UiTheme.Text3;
        dot.Margin = new Thickness(0, 0, rightMargin, 0);
        dot.VerticalAlignment = VerticalAlignment.Center;
        dot.IsHitTestVisible = false;
        return dot;
    }

    // 收纳盒无自定义标签色时，用主题 category 色按名字稳定散列取色（与主题同步，不引入新 hex）。
    internal static Brush CategoryDot(string key, string forcedCategory)
    {
        string hex = null;
        if (UiTheme.Spec != null && UiTheme.Spec.Categories != null)
        {
            string cat = forcedCategory;
            if (string.IsNullOrEmpty(cat))
            {
                string[] keys = new string[] { "folder", "report", "cert", "study", "video", "mod", "tool", "image", "audio" };
                int h = 0;
                string k = key ?? "";
                for (int i = 0; i < k.Length; i++) h = (h * 31 + k[i]) & 0x7fffffff;
                cat = keys[h % keys.Length];
            }
            UiTheme.Spec.Categories.TryGetValue(cat, out hex);
        }
        if (string.IsNullOrEmpty(hex)) return UiTheme.Text3;
        return Ui.Br(hex);
    }

    static LinearGradientBrush GlassGradient(Color c, byte top, byte mid, byte bottom)
    {
        LinearGradientBrush b = new LinearGradientBrush();
        b.StartPoint = new Point(0.5, 0);
        b.EndPoint = new Point(0.5, 1);
        b.GradientStops.Add(new GradientStop(Color.FromArgb(top, c.R, c.G, c.B), 0.0));
        b.GradientStops.Add(new GradientStop(Color.FromArgb(mid, c.R, c.G, c.B), 0.48));
        b.GradientStops.Add(new GradientStop(Color.FromArgb(bottom, c.R, c.G, c.B), 1.0));
        b.Freeze();
        return b;
    }

    void EnsureGlassBrushes()
    {
        if (_fillIdle != null) return;
        bool light = UiTheme.Spec == null || UiTheme.Spec.IsLight;
        Color raised = UiTheme.Raised != null ? Opaque(UiTheme.Raised.Color) : Colors.White;
        Color accent = UiTheme.Accent != null ? Opaque(UiTheme.Accent.Color) : Color.FromRgb(0x7C, 0x9C, 0xFF);
        Color white = Colors.White;
        if (light)
        {
            _fillIdle = GlassGradient(raised, 184, 112, 76);
            _fillHover = GlassGradient(raised, 228, 164, 124);
            _fillActive = GlassGradient(accent, 112, 78, 54);
        }
        else
        {
            _fillIdle = GlassGradient(white, 48, 24, 16);
            _fillHover = GlassGradient(white, 76, 44, 30);
            _fillActive = GlassGradient(accent, 104, 68, 44);
        }
        _rimIdle = FrozenBrush(Color.FromArgb(light ? (byte)212 : (byte)64, 255, 255, 255));
        _rimHover = FrozenBrush(Color.FromArgb(light ? (byte)250 : (byte)112, 255, 255, 255));
        _rimActive = FrozenBrush(Color.FromArgb(light ? (byte)155 : (byte)165, accent.R, accent.G, accent.B));
        _rimActiveHot = FrozenBrush(Color.FromArgb(light ? (byte)215 : (byte)220, accent.R, accent.G, accent.B));
    }

    void ApplyGlassState()
    {
        if (_fullView == null) return;
        EnsureGlassBrushes();
        if (_glassDrop)
        {
            Background = _fillActive;
            BorderBrush = UiTheme.Accent;
        }
        else if (_glassActive)
        {
            Background = _fillActive;
            BorderBrush = _rimActive;
        }
        else
        {
            Background = _fillIdle;
            BorderBrush = _rimIdle;
        }
        BorderThickness = new Thickness(_glassDrop ? 1.5 : 1.0);
    }

    internal void SetGlassActive(bool active)
    {
        _glassActive = active;
        ApplyGlassState();
    }

    internal void SetGlassDrop(bool hot)
    {
        _glassDrop = hot;
        ApplyGlassState();
    }

    internal void SetGlassHover(bool hover)
    {
        if (_glassHover == hover) return;
        _glassHover = hover;
        ApplyGlassState();
    }

    internal static bool HoverShouldExpand(bool compact) { return compact; }

    internal void SetCompact(bool compact)
    {
        if (_compactMode == compact) return;
        _compactMode = compact;
        if (compact)
        {
            if (!_hasFullTooltip && ToolTip != null)
            {
                _fullTooltip = ToolTip;
                _hasFullTooltip = true;
            }
            if (_hasFullTooltip)
            {
                _suppressTooltip = true;
                try { ToolTip = null; }
                finally { _suppressTooltip = false; }
            }
        }
        else if (_hasFullTooltip)
        {
            object saved = _fullTooltip;
            _fullTooltip = null;
            _hasFullTooltip = false;
            ToolTip = saved;
        }
        if (_fullView != null)
        {
            Padding = compact ? _compactPadding : _fullPadding;
            Margin = compact ? _compactMargin : _fullMargin;
        }
        CancelLeaveTimer();
        StopAnim();
        _expanded = false;
        if (_slot != null) _slot.Width = 0;
        if (_fullView != null) _fullView.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        if (_compactView != null) _compactView.Visibility = compact ? Visibility.Visible : Visibility.Collapsed;
        InvalidateMeasure();
    }

    internal void SetExpanded(bool expand)
    {
        if (!_compactMode || _slot == null) return;
        _expanded = expand;
        double target = expand ? _slotNatural : 0.0;
        double from = _slot.Width;
        if (double.IsNaN(from) || double.IsInfinity(from)) from = 0.0;
        int dur = Fx.Dur(expand ? OpenMs : CloseMs);
        if (DevLogOn) Log.Write("resp chip " + (expand ? "expand" : "collapse") + " " + _label + " from=" + ((int)Math.Round(from)) + " to=" + ((int)Math.Round(target)) + " ms=" + dur);
        if (dur <= 0 || Math.Abs(target - from) < 0.2)
        {
            StopAnim();
            _slot.Width = target;
            return;
        }
        _animFrom = from;
        _animTo = target;
        _animDurMs = dur;
        _animStartMs = _clock.Elapsed.TotalMilliseconds;
        if (!_animating)
        {
            _animating = true;
            CompositionTarget.Rendering += OnAnimFrame;
        }
    }

    void OnAnimFrame(object sender, EventArgs e)
    {
        if (!_animating || _slot == null) { StopAnim(); return; }
        double t = (_clock.Elapsed.TotalMilliseconds - _animStartMs) / _animDurMs;
        if (t < 0) t = 0;
        if (t > 1) t = 1;
        double v = _animFrom + (_animTo - _animFrom) * Fx.EaseInOutCubic(t);
        _slot.Width = v;
        if (t >= 1.0)
        {
            StopAnim();
            _slot.Width = _animTo;
        }
    }

    void StopAnim()
    {
        if (_animating)
        {
            _animating = false;
            CompositionTarget.Rendering -= OnAnimFrame;
        }
    }

    void CancelLeaveTimer()
    {
        if (_leaveTimer != null)
        {
            _leaveTimer.Stop();
            _leaveTimer = null;
        }
    }

    void EnsureHoverTransform()
    {
        if (_fxScaleTransform != null) return;
        _fxScaleTransform = new ScaleTransform(1.0, 1.0);
        _fxShiftTransform = new TranslateTransform(0.0, 0.0);
        TransformGroup g = new TransformGroup();
        g.Children.Add(_fxScaleTransform);
        g.Children.Add(_fxShiftTransform);
        RenderTransform = g;
        RenderTransformOrigin = new Point(0.5, 0.5);
    }

    void ApplyHoverTransform()
    {
        EnsureHoverTransform();
        _fxScaleTransform.ScaleX = _fxScale;
        _fxScaleTransform.ScaleY = _fxScale;
        _fxShiftTransform.X = _fxShift;
        _fxShiftTransform.Y = 0.0;
    }

    internal void SetHoverMotion(double scale, double shift, bool snap)
    {
        if (!snap && !Fx.ReducedMotion && Math.Abs(_fxTargetScale - scale) < 0.0001 && Math.Abs(_fxTargetShift - shift) < 0.01 &&
            (_fxRunning || (Math.Abs(_fxScale - scale) < 0.0005 && Math.Abs(_fxShift - shift) < 0.01))) return;
        _fxTargetScale = scale;
        _fxTargetShift = shift;
        if (snap || Fx.ReducedMotion)
        {
            StopHoverMotion();
            _fxScale = scale;
            _fxShift = shift;
            _fxVelScale = 0.0;
            _fxVelShift = 0.0;
            ApplyHoverTransform();
            return;
        }
        if (!_fxRunning)
        {
            _fxLastTicks = Stopwatch.GetTimestamp();
            _fxRunning = true;
            CompositionTarget.Rendering += OnHoverFrame;
        }
    }

    void StopHoverMotion()
    {
        if (!_fxRunning) return;
        _fxRunning = false;
        CompositionTarget.Rendering -= OnHoverFrame;
    }

    void OnHoverFrame(object sender, EventArgs e)
    {
        if (!_fxRunning) return;
        long now = Stopwatch.GetTimestamp();
        double dt = (now - _fxLastTicks) / (double)Stopwatch.Frequency;
        _fxLastTicks = now;
        if (dt < 0.0) dt = 0.0;
        if (dt > 0.05) dt = 0.05;
        if (dt > 0.0)
        {
            int steps = (int)Math.Ceiling(dt / 0.012);
            if (steps < 1) steps = 1;
            double h = dt / steps;
            const double k = 300.0;
            const double c = 18.0;
            for (int i = 0; i < steps; i++)
            {
                _fxVelScale += (-k * (_fxScale - _fxTargetScale) - c * _fxVelScale) * h;
                _fxScale += _fxVelScale * h;
                _fxVelShift += (-k * (_fxShift - _fxTargetShift) - c * _fxVelShift) * h;
                _fxShift += _fxVelShift * h;
            }
            if (Math.Abs(_fxScale - _fxTargetScale) < 0.0005 && Math.Abs(_fxVelScale) < 0.005)
            {
                _fxScale = _fxTargetScale;
                _fxVelScale = 0.0;
            }
            if (Math.Abs(_fxShift - _fxTargetShift) < 0.02 && Math.Abs(_fxVelShift) < 0.1)
            {
                _fxShift = _fxTargetShift;
                _fxVelShift = 0.0;
            }
            ApplyHoverTransform();
        }
        if (Math.Abs(_fxScale - _fxTargetScale) < 0.0001 && Math.Abs(_fxVelScale) < 0.001 &&
            Math.Abs(_fxShift - _fxTargetShift) < 0.005 && Math.Abs(_fxVelShift) < 0.01)
        {
            _fxScale = _fxTargetScale;
            _fxShift = _fxTargetShift;
            _fxVelScale = 0.0;
            _fxVelShift = 0.0;
            ApplyHoverTransform();
            StopHoverMotion();
        }
    }

    static Panel FindChipPanel(RespChip chip)
    {
        DependencyObject d = null;
        try { d = VisualTreeHelper.GetParent(chip); }
        catch (Exception __ex) { Log.Swallow(__ex); }
        if (d == null)
        {
            try { d = LogicalTreeHelper.GetParent(chip); }
            catch (Exception __ex) { Log.Swallow(__ex); }
        }
        int guard = 0;
        while (d != null && guard++ < 10)
        {
            Panel p = d as Panel;
            if (p != null)
            {
                for (int i = 0; i < p.Children.Count; i++)
                {
                    RespChip rc = p.Children[i] as RespChip;
                    if (rc != null && !ReferenceEquals(rc, chip)) return p;
                }
            }
            try { d = VisualTreeHelper.GetParent(d); }
            catch (Exception __ex) { Log.Swallow(__ex); break; }
        }
        return null;
    }

    internal static void HoverSpecOf(int d, out double scale, out double shift)
    {
        scale = 1.0;
        shift = 0.0;
        if (d == 0) scale = 1.07;
        else if (d == -1) { scale = 1.012; shift = -1.5; }
        else if (d == 1) { scale = 1.012; shift = 1.5; }
        else if (d == -2) { shift = -0.5; }
        else if (d == 2) { shift = 0.5; }
    }

    static void ApplyHoverGroup(RespChip center, bool on)
    {
        if (center == null) return;
        Panel p = FindChipPanel(center);
        if (p == null)
        {
            center.SetHoverMotion(on ? 1.07 : 1.0, 0.0, false);
            return;
        }
        int centerIdx = -1;
        List<RespChip> chips = new List<RespChip>();
        for (int i = 0; i < p.Children.Count; i++)
        {
            RespChip rc = p.Children[i] as RespChip;
            if (rc != null)
            {
                chips.Add(rc);
                if (ReferenceEquals(rc, center)) centerIdx = chips.Count - 1;
            }
        }
        for (int i = 0; i < chips.Count; i++)
        {
            RespChip rc = chips[i];
            if (!on || centerIdx < 0) { rc.SetHoverMotion(1.0, 0.0, false); continue; }
            int d = i - centerIdx;
            if (d == 0) rc.SetHoverMotion(1.07, 0.0, false);
            else if (d == -1) rc.SetHoverMotion(1.012, -1.5, false);
            else if (d == 1) rc.SetHoverMotion(1.012, 1.5, false);
            else if (d == -2) rc.SetHoverMotion(1.0, -0.5, false);
            else if (d == 2) rc.SetHoverMotion(1.0, 0.5, false);
            else rc.SetHoverMotion(1.0, 0.0, false);
        }
    }

    void BeginHoverMotion()
    {
        if (ReferenceEquals(_hoverChip, this)) return;
        if (_hoverChip != null) ApplyHoverGroup(_hoverChip, false);
        _hoverChip = this;
        ApplyHoverGroup(this, true);
    }

    void EndHoverMotion()
    {
        if (!ReferenceEquals(_hoverChip, this)) return;
        _hoverChip = null;
        ApplyHoverGroup(this, false);
    }

    void OnChipMouseEnter(object sender, MouseEventArgs e)
    {
        SetGlassHover(true);
        BeginHoverMotion();
        if (!HoverShouldExpand(_compactMode)) return;
        CancelLeaveTimer();
        if (!_expanded) SetExpanded(true);
    }

    void OnChipMouseLeave(object sender, MouseEventArgs e)
    {
        SetGlassHover(false);
        EndHoverMotion();
        if (!HoverShouldExpand(_compactMode) || !_expanded) return;
        CancelLeaveTimer();
        DispatcherTimer t = new DispatcherTimer(DispatcherPriority.Input);
        t.Interval = TimeSpan.FromMilliseconds(LeaveDelayMs);
        t.Tick += delegate
        {
            CancelLeaveTimer();
            SetExpanded(false);
        };
        _leaveTimer = t;
        t.Start();
    }

    void OnChipUnloaded(object sender, RoutedEventArgs e)
    {
        EndHoverMotion();
        StopHoverMotion();
        CancelLeaveTimer();
        StopAnim();
    }
}
