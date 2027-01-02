using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;

// v125 (S4 / D1+D2): in-process theme & material switching with a 260ms crossfade veil.
// D1 theme: ThemeManager.Apply mutates the shared UiTheme brushes in place, so the built UI
//           recolours instantly; a veil painted with the OLD background fades out over 260ms.
//           Cards/chips/crumb/badges are rebuilt via Refresh() so legacy Ui.Br consumers pick
//           up the new theme's mapped colours; the shelf head labels are re-tinted explicitly.
// D2 material: opaque <-> glass(live) can be swapped live: the glass layer is created or
//           removed on the same window; acrylic (system accent) and any failure fall back to
//           ScheduleRelaunch. Kill switch: DESKDRAWER_NO_LIVE_SWITCH=1.
partial class DrawerWindow
{
    Border _liveVeil;
    int _liveSwitchGen;
    static int _liveSwitchBlockedCache = -1;

    internal static bool LiveSwitchBlocked()
    {
        if (_liveSwitchBlockedCache < 0)
        {
            string v = Environment.GetEnvironmentVariable("DESKDRAWER_NO_LIVE_SWITCH");
            v = (v ?? "").Trim().ToLowerInvariant();
            _liveSwitchBlockedCache = (v == "1" || v == "true" || v == "on" || v == "yes") ? 1 : 0;
        }
        return _liveSwitchBlockedCache == 1;
    }

    internal IntPtr LiveHwnd()
    {
        try { return new WindowInteropHelper(this).EnsureHandle(); } catch (Exception) { return IntPtr.Zero; }
    }

    void LiveVeilCancel()
    {
        _liveSwitchGen++;
        if (_liveVeil != null && _layers != null) { try { _layers.Children.Remove(_liveVeil); } catch (Exception) { } }
        _liveVeil = null;
    }

    // 260ms fade from the old surface to the new one: painted with the OLD background brush
    // (BackgroundBrush() returns a frozen brush, so it survives the in-place theme mutation).
    void LiveVeilBegin(Brush oldBg)
    {
        if (oldBg == null || _layers == null) return;
        int dur = Fx.Dur(Fx.Theme);
        if (dur <= 0) return;
        int gen = ++_liveSwitchGen;
        if (_liveVeil != null) { try { _layers.Children.Remove(_liveVeil); } catch (Exception) { } }
        Border veil = new Border();
        veil.Background = oldBg;
        veil.IsHitTestVisible = false;
        veil.Opacity = 1.0;
        _liveVeil = veil;
        _layers.Children.Add(veil);
        DoubleAnimation anim = new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(dur));
        anim.EasingFunction = Fx.EaseDecel();
        anim.Completed += delegate
        {
            if (gen != _liveSwitchGen) return;
            if (_layers != null) { try { _layers.Children.Remove(veil); } catch (Exception) { } }
            _liveVeil = null;
        };
        veil.BeginAnimation(UIElement.OpacityProperty, anim);
    }

    void ApplyLiveThemeSurface(string mat)
    {
        if (_root == null) return;
        if (mat == "glass")
        {
            _root.Background = Brushes.Transparent;
            _root.BorderThickness = new Thickness(0);
            _root.BorderBrush = UiTheme.Stroke;
            if (_glassLive != null) _glassLive.ApplySurfaceTheme();
        }
        else
        {
            _root.BorderThickness = new Thickness(1);
            _root.BorderBrush = UiTheme.Stroke;
            ThemeBackground.Setup(_root);
        }
    }

    void RetintLiveChrome()
    {
        try
        {
            if (_shelfUp != null)
            {
                _shelfUp.Background = UiTheme.HoverBg;
                _shelfUp.BorderBrush = UiTheme.Line;
                TextBlock upt = _shelfUp.Child as TextBlock;
                if (upt != null) upt.Foreground = UiTheme.Text1;
            }
            if (_shelfTitle != null) _shelfTitle.Foreground = UiTheme.Text2;
            if (_canvasBarWrap != null)
            {
                foreach (UIElement ue in _canvasBarWrap.Children)
                {
                    Border cb = ue as Border;
                    if (cb == null || (cb.Tag as string) != "wbBtn") continue;
                    cb.Background = Brushes.Transparent;
                    cb.BorderBrush = Brushes.Transparent;
                    TextBlock ctb = cb.Child as TextBlock;
                    if (ctb != null) ctb.Foreground = UiTheme.Text1;
                }
            }
        }
        catch (Exception) { }
        try { UpdateFilterVisual(); } catch (Exception) { }
    }

    // v125 D1: theme switch without relaunch. Settings (S.ThemeId) are already saved by the caller;
    // returns false when the caller must fall back to ScheduleRelaunch.
    internal bool TryLiveTheme(string id)
    {
        if (LiveSwitchBlocked()) { Log.Write("live theme skip (disabled)"); return false; }
        string mat = MaterialId;
        if (mat == "acrylic") { Log.Write("live theme skip (acrylic)"); return false; }
        ThemeSpec sp = ThemeManager.Find(id);
        if (sp == null) return false;
        try
        {
            Brush oldBg = UiTheme.BackgroundBrush();
            LiveVeilBegin(oldBg);
            ThemeService.Apply(sp);
            // v311: 即时切换主题时同步重建氛围层与主题皮肤缓存，杜绝上一主题（如海雾）的元素残留到新主题
            try { ThemeAmbientLayer.Refresh(); ThemeSkin.RefreshAll(); }
            catch (Exception __ex) { Log.Swallow(__ex); }
            // v1.2.3-themefx4: 图标微特效按 host 缓存旧主题 layer/RotateTransform——切换时先整体释放并按新主题重建
            int fxReleased = 0;
            try { fxReleased = ThemeIconFx.ReleaseAll(); }
            catch (Exception __ex) { Log.Swallow(__ex); }
            _lastSig = null;
            ApplyLiveThemeSurface(mat);
            ApplyPointerSettings();
            RetintLiveChrome();
            try { Refresh(); } catch (Exception ex) { Log.Write("live theme refresh fail " + ex.GetType().Name + " " + ex.Message); }
            try { ApplySelectionVisual(); }
            catch (Exception __ex) { Log.Swallow(__ex); }
            if (_wbOpen)
            {
                try { UpdateWbSelVisual(); }
                catch (Exception __ex) { Log.Swallow(__ex); }
            }
            Log.Write("live theme applied id=" + sp.Id + " material=" + mat + " ms=" + Fx.Theme + " fxReleased=" + fxReleased + " fxKind=" + ThemeFxRuntime.Kind + " wb=" + _wbOpen);
            return true;
        }
        catch (Exception ex)
        {
            Log.Write("live theme fail " + ex.GetType().Name + " " + ex.Message);
            LiveVeilCancel();
            return false;
        }
    }

    void RestoreOpaqueSurface()
    {
        if (_root == null) return;
        _glassLive = null;
        try
        {
            if (ThemeBackground.Layer != null) ThemeBackground.Layer.Visibility = Visibility.Visible;
        }
        catch (Exception) { }
        ThemeBackground.Setup(_root);
        _root.BorderThickness = new Thickness(1);
        _root.BorderBrush = UiTheme.Stroke;
        Background = Brushes.Transparent;
        ApplyPointerSettings();
    }

    // Dev hook (env DESKDRAWER_LIVE_SWITCH): "theme:paper" / "material:opaque" / "theme:graphite,material:glass".
    // Applies one step per 1.6s so QA can screenshot each state and verify the log lines.
    internal void RunLiveSwitchDemo(string spec)
    {
        string[] parts = (spec ?? "").Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
        int idx = 0;
        System.Windows.Threading.DispatcherTimer t = new System.Windows.Threading.DispatcherTimer();
        t.Interval = TimeSpan.FromMilliseconds(1600);
        t.Tick += delegate
        {
            if (idx >= parts.Length) { t.Stop(); Log.Write("live switch demo done"); return; }
            string item = parts[idx++].Trim();
            int at = item.IndexOf('@');
            if (at >= 0) item = item.Substring(0, at);
            int ci = item.IndexOf(':');
            string what = ci >= 0 ? item.Substring(0, ci) : item;
            string val = ci >= 0 ? item.Substring(ci + 1) : "";
            try
            {
                if (what == "theme" && val.Length > 0) _app.SwitchTheme(val);
                else if (what == "material" && val.Length > 0) _app.SwitchMaterial(val);
                else Log.Write("live switch demo skip " + item);
            }
            catch (Exception ex) { Log.Write("live switch demo fail " + ex.GetType().Name + " " + ex.Message); }
        };
        t.Start();
        Log.Write("live switch demo start " + spec);
    }

    // v125 D2: material switch without relaunch (opaque <-> glass live). Acrylic or any setup
    // failure returns false so the caller relaunches with the saved settings.
    internal bool TryLiveMaterial(string oldMat, string newMat)
    {
        if (LiveSwitchBlocked()) { Log.Write("live material skip (disabled)"); return false; }
        string cur = Settings.NormalizeMaterial(oldMat);
        string norm = Settings.NormalizeMaterial(newMat);
        if (cur == norm) return true;
        if (cur == "acrylic" || norm == "acrylic") { Log.Write("live material skip (acrylic)"); return false; }
        if (_root == null || _layers == null) return false;
        if (cur == "opaque" && norm == "glass")
        {
            try
            {
                IntPtr hwnd = LiveHwnd();
                if (hwnd == IntPtr.Zero) return false;
                Brush oldBg = UiTheme.BackgroundBrush();
                LiveVeilBegin(oldBg);
                try
                {
                    if (ThemeBackground.Layer != null) ThemeBackground.Layer.Visibility = Visibility.Collapsed;
                }
                catch (Exception) { }
                _root.Background = Brushes.Transparent;
                _root.BorderThickness = new Thickness(0);
                _root.BorderBrush = UiTheme.Stroke;
                _glassLive = null;
                try { InitGlassLive(hwnd); }
                catch (Exception ex)
                {
                    Log.Write("live material glass init fail " + ex.GetType().Name + " " + ex.Message);
                    RestoreOpaqueSurface();
                    LiveVeilCancel();
                    return false;
                }
                if (_glassLive == null || _glassLive.Unavailable)
                {
                    Log.Write("live material glass unavailable");
                    RestoreOpaqueSurface();
                    LiveVeilCancel();
                    return false;
                }
                _glassLive.Start();
                ApplyPointerSettings();
                Log.Write("live material applied " + cur + "->" + norm + " ms=" + Fx.Theme);
                return true;
            }
            catch (Exception ex)
            {
                Log.Write("live material fail " + ex.GetType().Name + " " + ex.Message);
                RestoreOpaqueSurface();
                LiveVeilCancel();
                return false;
            }
        }
        if (cur == "glass" && norm == "opaque")
        {
            try
            {
                Brush oldBg = UiTheme.BackgroundBrush();
                LiveVeilBegin(oldBg);
                GlassLive gl = _glassLive;
                _glassLive = null;
                if (gl != null)
                {
                    try { gl.Stop(); } catch (Exception) { }
                    try { if (gl.Layer != null) _layers.Children.Remove(gl.Layer); } catch (Exception) { }
                }
                ThemeBackground.EnsureLayer(_layers);
                ThemeBackground.Setup(_root);
                _root.BorderThickness = new Thickness(1);
                _root.BorderBrush = UiTheme.Stroke;
                Background = Brushes.Transparent;
                ApplyPointerSettings();
                Log.Write("live material applied " + cur + "->" + norm + " ms=" + Fx.Theme);
                return true;
            }
            catch (Exception ex)
            {
                Log.Write("live material fail " + ex.GetType().Name + " " + ex.Message);
                LiveVeilCancel();
                return false;
            }
        }
        Log.Write("live material skip (" + cur + "->" + norm + ")");
        return false;
    }
}
