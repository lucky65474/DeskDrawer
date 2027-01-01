using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

partial class DrawerWindow
{
    const string LaunchOpeningText = "正在打开…";
    const int LaunchMaxMs = 4000;
    readonly Dictionary<string, LaunchFxState> _launchStates = new Dictionary<string, LaunchFxState>(StringComparer.Ordinal);
    DispatcherTimer _launchTimer;

    void HookLaunchFeedback()
    {
        ShellOpen.ItemOpened += OnShellItemOpened;
    }

    // v279b QA hook: DESKDRAWER_QA_LAUNCHFX=<名称片段> 可无输入演示启动反馈（不真启动应用）；
    // DESKDRAWER_QA_LAUNCHFX_OPEN=1 时真调用 ShellOpen.OpenItem（验窗口出现即停止）。
    void QaScheduleLaunchFx()
    {
        string want = Environment.GetEnvironmentVariable("DESKDRAWER_QA_LAUNCHFX");
        if (string.IsNullOrEmpty(want)) return;
        DispatcherTimer qt = new DispatcherTimer();
        qt.Interval = TimeSpan.FromMilliseconds(1400);
        qt.Tick += delegate
        {
            qt.Stop();
            try
            {
                FileItem target = null;
                foreach (FileItem it in _items)
                {
                    if (it == null || it.Virtual != null) continue;
                    if (it.DisplayName.IndexOf(want, StringComparison.OrdinalIgnoreCase) >= 0) { target = it; break; }
                }
                if (target == null && want.IndexOf('.') >= 0)
                {
                    string p = System.IO.Path.Combine(DesktopPath, want);
                    if (System.IO.File.Exists(p)) target = new FileItem(p, false);
                }
                if (target == null) { Log.Write("qa launchfx not found " + want); return; }
                if (Environment.GetEnvironmentVariable("DESKDRAWER_QA_LAUNCHFX_OPEN") == "1")
                {
                    Log.Write("qa launchfx open " + target.DisplayName);
                    ShellOpen.OpenItem(target);
                }
                else
                {
                    StartLaunchFx(target, null);
                }
            }
            catch (Exception ex) { Log.Write("qa launchfx fail " + ex.Message); }
        };
        qt.Start();
    }

    void OnShellItemOpened(FileItem it, Process proc)
    {
        if (it == null || it.Virtual != null) return;
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(new Action(delegate { OnShellItemOpened(it, proc); }));
            return;
        }
        try { StartLaunchFx(it, proc); }
        catch (Exception ex) { Log.Write("launch fx fail " + it.Name + " " + ex.Message); }
    }

    void StartLaunchFx(FileItem it, Process proc)
    {
        string key = it.Key;
        if (string.IsNullOrEmpty(key)) return;
        RemoveLaunchFx(key, true);

        bool wb = _wbOpen && _wbTiles.ContainsKey(key);
        Border card = null;
        FrameworkElement icon = null;
        TextBlock nameBlock = null;
        if (wb)
        {
            _wbTiles.TryGetValue(key, out card);
            _wbFx.TryGetValue(key, out icon);
            _wbNameBlocks.TryGetValue(key, out nameBlock);
        }
        else
        {
            _cards.TryGetValue(key, out card);
            _cardFx.TryGetValue(key, out icon);
            _nameBlocks.TryGetValue(key, out nameBlock);
        }
        if (card == null || !card.IsVisible) return;
        if (icon == null) icon = card;

        bool reduced = Fx.ReducedMotion;
        LaunchFxState st = new LaunchFxState();
        st.Key = key;
        st.Name = it.DisplayName;
        st.Proc = proc;
        st.Reduced = reduced;
        st.StartTick = Environment.TickCount;
        st.LastTick = st.StartTick;
        st.OwnerHwnd = new WindowInteropHelper(this).Handle;
        try { st.StartFg = W.GetForegroundWindow(); } catch { st.StartFg = IntPtr.Zero; }

        if (wb)
        {
            AddLaunchText(st, nameBlock, LaunchOpeningText);
        }
        else if (_viewMode == 1)
        {
            Grid row = FindLaunchRowGrid(card);
            if (row != null)
            {
                foreach (UIElement ch in row.Children)
                {
                    if (Grid.GetColumn(ch) != 2) continue;
                    TextBlock tb = ch as TextBlock;
                    if (tb != null) { AddLaunchText(st, tb, LaunchOpeningText); break; }
                }
            }
        }
        else if (_viewMode == 2)
        {
            Grid row = FindLaunchRowGrid(card);
            if (row != null)
            {
                StackPanel two = null;
                foreach (UIElement ch in row.Children)
                {
                    if (Grid.GetColumn(ch) != 1) continue;
                    two = ch as StackPanel;
                    break;
                }
                if (two != null)
                {
                    Grid sub = null;
                    foreach (UIElement ch in two.Children)
                    {
                        Grid gg = ch as Grid;
                        if (gg != null && gg.ColumnDefinitions.Count == 2) { sub = gg; break; }
                    }
                    if (sub != null)
                    {
                        TextBlock subS = null, subT = null;
                        foreach (UIElement ch in sub.Children)
                        {
                            TextBlock tb = ch as TextBlock;
                            if (tb == null) continue;
                            if (Grid.GetColumn(tb) == 0) subS = tb;
                            else if (Grid.GetColumn(tb) == 1) subT = tb;
                        }
                        AddLaunchText(st, subS, LaunchOpeningText);
                        if (subT != null)
                        {
                            LaunchTextSlot slot = new LaunchTextSlot();
                            slot.Block = subT;
                            slot.Text = subT.Text;
                            slot.Foreground = subT.Foreground;
                            slot.Marker = "";
                            slot.Visibility = subT.Visibility;
                            st.Texts.Add(slot);
                            subT.Text = "";
                            subT.Visibility = Visibility.Collapsed;
                        }
                    }
                }
            }
        }
        else
        {
            AddLaunchText(st, nameBlock, LaunchOpeningText);
        }

        try
        {
            AdornerLayer layer = AdornerLayer.GetAdornerLayer(icon);
            if (layer != null)
            {
                LaunchMarkAdorner mark = new LaunchMarkAdorner(icon, reduced);
                layer.Add(mark);
                mark.Advance(0.0);
                st.Mark = mark;
                st.Layer = layer;
            }
        }
        catch (Exception ex) { Log.Write("launch fx adorner fail " + it.Name + " " + ex.Message); }

        _launchStates[key] = st;
        Log.Write("launch fx start " + it.DisplayName + " mode=" + _viewMode + " wb=" + (wb ? "1" : "0") + " proc=" + (proc != null ? "1" : "0") + " reduced=" + (reduced ? "1" : "0"));
        EnsureLaunchTimer();
    }

    void AddLaunchText(LaunchFxState st, TextBlock tb, string marker)
    {
        if (tb == null) return;
        LaunchTextSlot slot = new LaunchTextSlot();
        slot.Block = tb;
        slot.Text = tb.Text;
        slot.Foreground = tb.Foreground;
        slot.Marker = marker;
        slot.Visibility = tb.Visibility;
        st.Texts.Add(slot);
        tb.Text = marker;
        if (UiTheme.Accent != null) tb.Foreground = UiTheme.Accent;
    }

    Grid FindLaunchRowGrid(DependencyObject root)
    {
        Queue<DependencyObject> q = new Queue<DependencyObject>();
        q.Enqueue(root);
        while (q.Count > 0)
        {
            DependencyObject d = q.Dequeue();
            Grid g = d as Grid;
            if (g != null && g.ColumnDefinitions.Count == 4 && g.Children.Count >= 2) return g;
            int n = 0;
            try { n = VisualTreeHelper.GetChildrenCount(d); } catch { n = 0; }
            for (int i = 0; i < n; i++)
            {
                DependencyObject ch = null;
                try { ch = VisualTreeHelper.GetChild(d, i); } catch { ch = null; }
                if (ch != null) q.Enqueue(ch);
            }
        }
        return null;
    }

    void EnsureLaunchTimer()
    {
        if (_launchTimer == null)
        {
            _launchTimer = new DispatcherTimer(DispatcherPriority.Render);
            _launchTimer.Interval = TimeSpan.FromMilliseconds(16);
            _launchTimer.Tick += OnLaunchTick;
        }
        if (!_launchTimer.IsEnabled) _launchTimer.Start();
    }

    void OnLaunchTick(object sender, EventArgs e)
    {
        if (_launchStates.Count == 0) { if (_launchTimer != null) _launchTimer.Stop(); return; }
        int now = Environment.TickCount;
        List<LaunchFxState> list = new List<LaunchFxState>(_launchStates.Values);
        foreach (LaunchFxState st in list)
        {
            if (st.Fading)
            {
                double f = st.FadeMs > 0 ? (double)unchecked(now - st.FadeStart) / st.FadeMs : 1.0;
                if (f >= 1.0) { RemoveLaunchFx(st.Key, true); }
                else if (st.Mark != null) st.Mark.SetOpacity(1.0 - f);
                continue;
            }

            double dt = unchecked(now - st.LastTick) / 1000.0;
            if (dt < 0.0 || dt > 0.25) dt = 0.016;
            st.LastTick = now;
            if (st.Mark != null) st.Mark.Advance(dt);

            long age = unchecked(now - st.StartTick);
            bool window = false;
            string why = null;
            if (st.Proc != null)
            {
                try
                {
                    st.Proc.Refresh();
                    if (st.Proc.MainWindowHandle != IntPtr.Zero) { window = true; why = "window"; }
                }
                catch { }
            }
            if (!window)
            {
                try
                {
                    IntPtr fg = W.GetForegroundWindow();
                    if (fg != IntPtr.Zero && fg != st.StartFg && fg != st.OwnerHwnd && W.IsWindowVisible(fg))
                    {
                        int pid = 0;
                        uint tid = W.GetWindowThreadProcessId(fg, out pid);
                        if (tid != 0 && pid != Process.GetCurrentProcess().Id) { window = true; why = "foreground"; }
                    }
                }
                catch { }
            }

            if (window)
            {
                BeginLaunchFade(st, 180);
                Log.Write("launch fx stop " + st.Name + " reason=" + why);
            }
            else if (age >= LaunchMaxMs)
            {
                BeginLaunchFade(st, 240);
                Log.Write("launch fx stop " + st.Name + " reason=timeout");
            }
        }
        if (_launchStates.Count == 0 && _launchTimer != null) _launchTimer.Stop();
    }

    void BeginLaunchFade(LaunchFxState st, int ms)
    {
        if (st.Fading) return;
        st.Fading = true;
        st.FadeStart = Environment.TickCount;
        st.FadeMs = ms;
    }

    void RemoveLaunchFx(string key, bool restore)
    {
        LaunchFxState st = null;
        if (!_launchStates.TryGetValue(key, out st) || st == null) return;
        _launchStates.Remove(key);
        if (st.Mark != null && st.Layer != null)
        {
            try { st.Layer.Remove(st.Mark); } catch { }
        }
        if (restore)
        {
            foreach (LaunchTextSlot slot in st.Texts)
            {
                if (slot.Block == null) continue;
                if (slot.Block.Text == slot.Marker || slot.Marker == "")
                {
                    slot.Block.Text = slot.Text;
                    slot.Block.Foreground = slot.Foreground;
                    slot.Block.Visibility = slot.Visibility;
                }
            }
        }
        if (_launchStates.Count == 0 && _launchTimer != null) _launchTimer.Stop();
    }

    internal void ClearLaunchFx()
    {
        if (_launchStates.Count == 0) return;
        List<string> keys = new List<string>(_launchStates.Keys);
        foreach (string k in keys) RemoveLaunchFx(k, true);
    }
}
