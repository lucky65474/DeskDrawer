using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;

// v1.2.2-locate: 自动定位提示（C 方案）——目标卡片/行持续强调 + 窗口层小标签，保持到用户操作才消失。
// 卡片强调在 ApplyOneCardVisual 里按 key 重放（虚拟化回收/选中/悬停刷新都不丢）；标签是 _layers 上的独立 Canvas，
// 不参与卡片布局、不接收命中测试，不改卡片尺寸/底栏/toast。
partial class DrawerWindow
{
    string _locateKey;
    bool _locateFolder;
    bool _locateNew;
    bool _locateAutoRename;
    bool _locatePreserve;
    Border _locatePill;
    TextBlock _locatePillText;
    Canvas _locateCanvas;
    int _locateScrollTouch;
    double _locateSeenOffset = -1;

    bool IsLocateKey(string key)
    {
        return _locateKey != null && key != null && string.Equals(_locateKey, key, StringComparison.Ordinal);
    }

    bool LocatePreserve { get { return _locatePreserve; } }

    internal static string LocateLabelText(bool isFolder)
    {
        return isFolder ? "已定位 · 新文件夹" : "已定位 · 新文件";
    }

    internal static bool LocateScrollIsProgram(int touchUntil, int now)
    {
        return unchecked(touchUntil - now) > 0;
    }

    internal static bool LocateScrollMovedFar(double offset, double seenOffset)
    {
        return seenOffset >= 0 && Math.Abs(offset - seenOffset) > 2.0;
    }

    /// <summary>设置关闭时整条自动打开/定位/重命名链路都不执行。</summary>
    internal static bool LocateShouldOpen(Settings s)
    {
        return s != null && s.AutoOpenNewFile;
    }

    /// <summary>只有「文件夹且能确定是新建文件夹」才自动改名；文件/移入/复制文件夹只定位。</summary>
    internal static bool LocateAutoRenameFor(bool isFolder, bool isNewFolder)
    {
        return isFolder && isNewFolder;
    }

    /// <summary>滚动时是否按用户手动滚动清除定位：程序定位滚动窗口内不清，用户滚动离开 ±2px 才清。</summary>
    internal static bool LocateShouldClearOnScroll(int touchUntil, int now, double offset, double seenOffset)
    {
        if (LocateScrollIsProgram(touchUntil, now)) return false;
        return LocateScrollMovedFar(offset, seenOffset);
    }

    // v1.2.2: 抽屉自己复制/移动/拖出到桌面时，写入的路径/文件名在短时间内不触发自动打开。
    readonly object _selfWriteLock = new object();
    readonly Dictionary<string, int> _selfWritePaths = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, int> _selfWriteNames = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

    internal void NoteSelfDesktopWrite(string path, int ms = 8000)
    {
        if (string.IsNullOrEmpty(path)) return;
        try
        {
            string full = Path.GetFullPath(path);
            int until = unchecked(Environment.TickCount + ms);
            lock (_selfWriteLock)
            {
                PruneSelfWritesLocked();
                _selfWritePaths[full] = until;
            }
            Log.Write("self desktop write suppress " + Path.GetFileName(full));
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

    internal void NoteSelfDesktopDrop(string[] paths, int ms = 5000)
    {
        if (paths == null || paths.Length == 0) return;
        int until = unchecked(Environment.TickCount + ms);
        lock (_selfWriteLock)
        {
            PruneSelfWritesLocked();
            for (int i = 0; i < paths.Length; i++)
            {
                if (string.IsNullOrEmpty(paths[i])) continue;
                try
                {
                    string name = Path.GetFileName(paths[i]);
                    if (!string.IsNullOrEmpty(name)) _selfWriteNames[name] = until;
                }
                catch (Exception __ex) { Log.Swallow(__ex); }
            }
        }
        Log.Write("self desktop drag suppress n=" + paths.Length);
    }

    internal bool IsSelfDesktopWrite(string path)
    {
        if (string.IsNullOrEmpty(path)) return false;
        try
        {
            string full = Path.GetFullPath(path);
            string name = Path.GetFileName(full);
            lock (_selfWriteLock)
            {
                PruneSelfWritesLocked();
                int until;
                if (_selfWritePaths.TryGetValue(full, out until) && unchecked(until - Environment.TickCount) > 0) return true;
                if (!string.IsNullOrEmpty(name))
                {
                    if (_selfWriteNames.TryGetValue(name, out until) && unchecked(until - Environment.TickCount) > 0) return true;
                    foreach (KeyValuePair<string, int> kv in _selfWriteNames)
                    {
                        if (unchecked(kv.Value - Environment.TickCount) <= 0) continue;
                        if (LooksLikeConflictCopyName(name, kv.Key)) return true;
                    }
                }
            }
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        return false;
    }

    void PruneSelfWritesLocked()
    {
        int now = Environment.TickCount;
        if (_selfWritePaths.Count > 0)
        {
            List<string> dead = new List<string>();
            foreach (KeyValuePair<string, int> kv in _selfWritePaths)
                if (unchecked(kv.Value - now) <= 0) dead.Add(kv.Key);
            for (int i = 0; i < dead.Count; i++) _selfWritePaths.Remove(dead[i]);
        }
        if (_selfWriteNames.Count > 0)
        {
            List<string> dead2 = new List<string>();
            foreach (KeyValuePair<string, int> kv in _selfWriteNames)
                if (unchecked(kv.Value - now) <= 0) dead2.Add(kv.Key);
            for (int i = 0; i < dead2.Count; i++) _selfWriteNames.Remove(dead2[i]);
        }
    }

    /// <summary>拖出到桌面同名冲突时系统自动改名「name (2).ext」/「name (2)」也视为自身写入。</summary>
    internal static bool LooksLikeConflictCopyName(string candidate, string sourceName)
    {
        if (string.IsNullOrEmpty(candidate) || string.IsNullOrEmpty(sourceName)) return false;
        if (string.Equals(candidate, sourceName, StringComparison.OrdinalIgnoreCase)) return true;
        string stem = sourceName, ext = "";
        int dot = sourceName.LastIndexOf('.');
        if (dot > 0 && dot < sourceName.Length - 1) { stem = sourceName.Substring(0, dot); ext = sourceName.Substring(dot); }
        string prefix = stem + " (";
        if (!candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return false;
        string tail = candidate.Substring(prefix.Length);
        if (ext.Length > 0)
        {
            if (!tail.EndsWith(")" + ext, StringComparison.OrdinalIgnoreCase)) return false;
            tail = tail.Substring(0, tail.Length - 1 - ext.Length);
        }
        else
        {
            if (!tail.EndsWith(")", StringComparison.Ordinal)) return false;
            tail = tail.Substring(0, tail.Length - 1);
        }
        int num;
        return int.TryParse(tail, out num) && num >= 2;
    }

    /// <summary>设置定位目标并立即高亮当前已实例化的卡片；key 为完整路径。</summary>
    internal void SetLocateHint(string path, bool isFolder, bool autoRename)
    {
        if (string.IsNullOrEmpty(path)) return;
        if (!string.IsNullOrEmpty(_locateKey) && !string.Equals(_locateKey, path, StringComparison.Ordinal))
        {
            string old = _locateKey;
            _locateKey = null;
            Border ob;
            if (_cards != null && _cards.TryGetValue(old, out ob) && ob != null) ApplyOneCardVisual(old);
        }
        _locateKey = path;
        _locateFolder = isFolder;
        _locateNew = true;
        _locateAutoRename = autoRename;
        _locateScrollTouch = unchecked(Environment.TickCount + 1600);
        _locateSeenOffset = _scroll != null ? _scroll.VerticalOffset : -1;
        Border b;
        if (_cards != null && _cards.TryGetValue(path, out b) && b != null) ApplyOneCardVisual(path);
        Log.Write("locate hint " + (isFolder ? "folder" : "file") + " autoRename=" + (autoRename ? "1" : "0") + " " + Path.GetFileName(path));
        UpdateLocatePill();
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate { UpdateLocatePill(); }));
    }

    internal void ClearLocateHint() { ClearLocateHint("user"); }

    internal void ClearLocateHint(string reason)
    {
        if (_locateKey == null)
        {
            if (_locatePill != null && _locatePill.Visibility == Visibility.Visible) _locatePill.Visibility = Visibility.Collapsed;
            return;
        }
        string old = _locateKey;
        _locateKey = null;
        _locateAutoRename = false;
        _locateSeenOffset = -1;
        if (_locatePill != null) _locatePill.Visibility = Visibility.Collapsed;
        if (old != null && _cards != null)
        {
            Border b;
            if (_cards.TryGetValue(old, out b) && b != null) ApplyOneCardVisual(old);
        }
        Log.Write("locate clear " + reason);
    }

    static Color _locateBrushColor;
    static SolidColorBrush _locateBorderBrush;
    static SolidColorBrush _locateFillBrush;

    /// <summary>定位强调：强调色柔光描边 + 轻微强调底色（只改卡片 Border 外观，不改尺寸/布局）。</summary>
    internal void StyleLocateCard(string key, Border b)
    {
        if (b == null || !IsLocateKey(key) || UiTheme.Accent == null) return;
        Color acc = UiTheme.Accent.Color;
        if (_locateBorderBrush == null || _locateBrushColor != acc)
        {
            _locateBrushColor = acc;
            SolidColorBrush bb = new SolidColorBrush(acc); bb.Freeze(); _locateBorderBrush = bb;
            SolidColorBrush fb = new SolidColorBrush(Color.FromArgb(0x30, acc.R, acc.G, acc.B)); fb.Freeze(); _locateFillBrush = fb;
        }
        b.Background = _locateFillBrush;
        b.BorderBrush = _locateBorderBrush;
        b.BorderThickness = new Thickness(1.5);
        DropShadowEffect fx = new DropShadowEffect();
        fx.Color = acc;
        fx.ShadowDepth = 0;
        fx.BlurRadius = 16;
        fx.Opacity = 0.62;
        fx.RenderingBias = RenderingBias.Quality;
        b.Effect = fx;
    }

    /// <summary>卡片 MouseLeave/拖拽取消等会把边框重置为透明——定位中则重放强调并阻止重置。</summary>
    internal bool RestyleLocateOnReset(string key, Border b)
    {
        if (b == null || !IsLocateKey(key)) return false;
        StyleLocateCard(key, b);
        return true;
    }

    /// <summary>v1.2.2: 按首排对齐滚动到定位项所在整行/行（末尾滚到最大可滚动位置）。</summary>
    internal void LocateScrollTop()
    {
        if (_locateKey == null || _wrap == null || _scroll == null) return;
        bool hit = _wrap.ScrollToKeyTop(_locateKey);
        UpdateLayout();
        _locateSeenOffset = _scroll.VerticalOffset;
        _locateScrollTouch = unchecked(Environment.TickCount + 2400);
        Log.Write("locate scroll top " + Path.GetFileName(_locateKey) + " hit=" + (hit ? "1" : "0")
            + " off=" + _scroll.VerticalOffset.ToString("0") + " max=" + _scroll.ScrollableHeight.ToString("0"));
        UpdateLocatePill();
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate
        {
            if (_locateKey == null || _wrap == null || _scroll == null) return;
            _wrap.ScrollToKeyTop(_locateKey);
            _locateSeenOffset = _scroll.VerticalOffset;
            _locateScrollTouch = unchecked(Environment.TickCount + 1800);
            UpdateLocatePill();
        }));
    }

    /// <summary>ScrollChanged：程序定位滚动期间跟随移动胶囊；其余视为用户手动滚动 → 清除定位。</summary>
    internal void OnLocateScrolled()
    {
        if (_locateKey == null) return;
        if (_scroll != null && LocateShouldClearOnScroll(_locateScrollTouch, Environment.TickCount, _scroll.VerticalOffset, _locateSeenOffset))
        {
            ClearLocateHint("scroll");
            return;
        }
        UpdateLocatePill();
    }

    void BuildLocatePill()
    {
        if (_layers == null || _locateCanvas != null) return;
        _locateCanvas = new Canvas();
        _locateCanvas.IsHitTestVisible = false;
        _locateCanvas.HorizontalAlignment = HorizontalAlignment.Stretch;
        _locateCanvas.VerticalAlignment = VerticalAlignment.Stretch;
        _locateCanvas.ClipToBounds = false;
        Panel.SetZIndex(_locateCanvas, 150);
        _locatePill = new Border();
        _locatePill.CornerRadius = new CornerRadius(Ui.RSm);
        _locatePill.Padding = new Thickness(7, 1, 7, 2);
        _locatePill.IsHitTestVisible = false;
        _locatePill.Background = UiTheme.Accent;
        _locatePill.BorderThickness = new Thickness(0);
        Ui.Shadow(_locatePill, 8, 0.35, 2);
        _locatePillText = Ui.Txt("已定位 · 新文件", 10, UiTheme.OnAccent, FontWeights.SemiBold);
        _locatePillText.FontFamily = new FontFamily("Segoe UI Variable Text, Microsoft YaHei UI, Segoe UI");
        _locatePillText.IsHitTestVisible = false;
        _locatePill.Child = _locatePillText;
        _locatePill.Visibility = Visibility.Collapsed;
        _locateCanvas.Children.Add(_locatePill);
        _layers.Children.Add(_locateCanvas);
    }

    /// <summary>把「已定位 · 新文件/新文件夹」小标签摆到目标卡片右上角（骑上边框；不参与命中测试/布局）。</summary>
    internal void UpdateLocatePill()
    {
        if (_locateKey == null)
        {
            if (_locatePill != null) _locatePill.Visibility = Visibility.Collapsed;
            return;
        }
        if (_locateCanvas == null) BuildLocatePill();
        if (_locateCanvas == null || _locatePill == null) return;
        if (_wbOpen || _overlay != null || _tab != 1)
        {
            _locatePill.Visibility = Visibility.Collapsed;
            return;
        }
        Border b;
        if (_cards == null || !_cards.TryGetValue(_locateKey, out b) || b == null || !b.IsVisible || b.ActualWidth < 1)
        {
            _locatePill.Visibility = Visibility.Collapsed;
            return;
        }
        Point p;
        try { p = b.TranslatePoint(new Point(b.ActualWidth, 0), _locateCanvas); }
        catch (Exception __ex) { Log.Swallow(__ex); _locatePill.Visibility = Visibility.Collapsed; return; }
        if (_scroll != null && _scroll.ActualHeight > 1)
        {
            Point sp;
            try { sp = _scroll.TranslatePoint(new Point(0, 0), _locateCanvas); }
            catch { sp = new Point(0, 0); }
            if (p.Y + b.ActualHeight <= sp.Y + 1 || p.Y >= sp.Y + _scroll.ActualHeight - 1)
            {
                _locatePill.Visibility = Visibility.Collapsed;
                return;
            }
        }
        string label = LocateLabelText(_locateFolder);
        if (_locatePillText.Text != label) _locatePillText.Text = label;
        try { ThemeSkin.ApplyPill(_locatePill, _locatePillText); }
        catch (Exception __ex) { Log.Swallow(__ex); }
        _locatePill.Visibility = Visibility.Visible;
        _locatePill.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double lw = _locatePill.DesiredSize.Width;
        double lh = _locatePill.DesiredSize.Height;
        double x = p.X - 4 - lw;
        double y = p.Y - lh + 2;
        if (x < 2) x = 2;
        if (y < 2) y = 2;
        if (_locateCanvas.ActualWidth > 1 && x + lw > _locateCanvas.ActualWidth - 2) x = Math.Max(2, _locateCanvas.ActualWidth - 2 - lw);
        Canvas.SetLeft(_locatePill, x);
        Canvas.SetTop(_locatePill, y);
    }
}
