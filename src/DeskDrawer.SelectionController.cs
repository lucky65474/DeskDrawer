using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

/// <summary>v173-selctl: 选择集 / 底栏计数 / 跨页已选清单 / 多选合计大小（L4，状态读写经 ISelectionHost）。</summary>
sealed class SelectionController
{
    readonly ISelectionHost _h;

    internal SelectionController(ISelectionHost h) { _h = h; }
    string Shortcut(string id)
    {
        try
        {
            IDrawerHost a = _h.App;
            return a != null && a.S != null ? a.S.GetShortcut(id) : KeyMap.DefaultOf(id);
        }
        catch (Exception __ex) { Log.Swallow(__ex); return KeyMap.DefaultOf(id); }
    }


internal void UpdateSelSizeAsync()
    {
        int token = ++_h.SizeToken;
        List<string> paths = new List<string>();
        if (_h.Multi && _h.Sel.Count >= 2)
        {
            foreach (string k in _h.Sel)
            {
                if (k == null || k.StartsWith("::", StringComparison.Ordinal)) continue;
                paths.Add(k);
            }
        }
        if (paths.Count == 0) { _h.SelSize = ""; UpdateCountText(); return; }
        _h.SelSize = "";
        UpdateCountText();
        ThreadPool.QueueUserWorkItem(delegate
        {
            long sum = 0;
            foreach (string sp in paths)
            {
                try { sum += CalcPathSize(sp); } catch (Exception __ex) { Log.Swallow(__ex); }
            }
            long total = sum;
            _h.Dispatcher.BeginInvoke(new Action(delegate
            {
                if (token != _h.SizeToken) return;
                _h.SelSize = _h.FmtShelfSize(total);
                UpdateCountText();
            }));
        });
    }

internal long CalcPathSize(string path)
    {
        long cached;
        if (_h.SizeCache.TryGetValue(path, out cached)) return cached;
        long total = 0;
        try
        {
            if (Directory.Exists(path))
            {
                foreach (string f in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
                {
                    try { total += new FileInfo(f).Length; } catch (Exception __ex) { Log.Swallow(__ex); }
                }
            }
            else if (File.Exists(path))
            {
                total = new FileInfo(path).Length;
            }
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        _h.SizeCache[path] = total;
        return total;
    }

internal void UpdateCountText()
    {
        if (_h.CountText == null || _h.BaseCount == null) return;
        string txt = _h.BaseCount;
        if (_h.Multi)
        {
            HashSet<string> dirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string k in _h.Sel)
            {
                if (k == null || k.StartsWith("::", StringComparison.Ordinal)) continue;
                string d = null;
                try { d = Path.GetDirectoryName(k); } catch (Exception __ex) { Log.Swallow(__ex); }
                if (!string.IsNullOrEmpty(d)) dirs.Add(d);
            }
            string extra = dirs.Count > 1 ? " · 分散 " + dirs.Count + " 处" : "";
            if (_h.Sel.Count >= 2) extra = extra + " · 合计 " + (_h.SelSize.Length == 0 ? "…" : _h.SelSize);
            txt = txt + " · 已选 " + _h.Sel.Count + " 项" + extra + "（拖任意项＝整组拖出）";
        }
        string clipTarget = _h.ClipTargetLabel();
        string clipLine = _h.ClipStatusText(clipTarget, _h.ClipPaths.Count, _h.ClipCut);
        if (clipLine.Length > 0)
        {
            if (_h.Multi) txt = txt + " · 剪贴板 " + _h.ClipPaths.Count;
            else txt = clipLine;
        }
        _h.CountText.ToolTip = clipLine.Length == 0 ? null
            : (KeyMap.Display(Shortcut(KeyMap.Paste)) + " 粘贴到「" + clipTarget + "」，共 " + _h.ClipPaths.Count + " 项"
               + (_h.ClipCut ? "；Esc 取消剪切" : "；Esc 清空选择时不会丢剪贴板"));
        if (_h.PasteHint.Length > 0 && unchecked(_h.PasteHintUntil - Environment.TickCount) > 0)
            txt = txt + " · 粘贴 → 「" + _h.PasteHint + "」";
        if (_h.SemHits > 0) txt = txt + " · 语义扩展 +" + _h.SemHits;
        if (_h.SearchBox != null && _h.SearchBox.Text != null && _h.SearchBox.Text.Trim().Length > 0 && _h.ShownCount == 0)
            txt = txt + " · 没找到：试试拼音首字母（如 erke）或语义词（今天 / 表格 / 二课）";
        if (!string.Equals(_h.CountText.Text, txt, StringComparison.Ordinal))
        {
            _h.CountText.Text = txt;
            Fx.TextPulse(_h.CountText, UiTheme.Text3, UiTheme.Text1, Fx.CountPulseMs);
        }
        try
        {
            _h.UpdateBars();
            if (_h.Multi)
            {
                _h.ScrollHost.Cursor = Cursors.Cross;
                if (!_h.HintBoxShown)
                {
                    _h.HintBoxShown = true;
                    _h.ShowToast("框选：空白处拖动选择（Ctrl 减选）", 2400);
                }
            }
            else _h.ScrollHost.Cursor = Cursors.Arrow;
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

internal void ApplySelectionVisual()
    {
        foreach (string k in _h.CardKeys) _h.ApplyOneCardVisual(k);
        UpdateCountText();
        UpdatePickList();
        UpdateSelSizeAsync();
        try { ThemeAmbientLayer.SetSelectionActive(_h.Sel.Count > 0 || _h.Multi); } catch { }
    }

// —— 选择集统一入口：顺手记住「这一项来自哪一页」，用于判断是否跨页 ——
internal void SelAdd(string key)
    {
        if (string.IsNullOrEmpty(key)) return;
        _h.Sel.Add(key);
        _h.SelTab[key] = _h.Tab;
    }

internal void SelRemove(string key)
    {
        if (string.IsNullOrEmpty(key)) return;
        _h.Sel.Remove(key);
        _h.SelTab.Remove(key);
    }

internal bool NeedPick()
    {
        if (_h.Sel.Count == 0) return false;
        HashSet<int> tabs = new HashSet<int>();
        foreach (string k in _h.Sel)
        {
            int t;
            if (_h.SelTab.TryGetValue(k, out t)) tabs.Add(t);
        }
        return tabs.Count >= 2;
    }

internal void EnsurePick()
    {
        if (_h.PickWindow != null) return;
        Window w = new Window();
        w.Title = "已选清单";
        w.WindowStyle = WindowStyle.None;
        w.AllowsTransparency = true;
        w.Background = Brushes.Transparent;
        w.ShowInTaskbar = false;
        w.Topmost = true;
        w.ShowActivated = false;
        w.ResizeMode = ResizeMode.NoResize;
        w.SizeToContent = SizeToContent.Height;
        w.Width = 300;
        w.WindowStartupLocation = WindowStartupLocation.Manual;
        System.Windows.Media.TextOptions.SetTextFormattingMode(w, System.Windows.Media.TextFormattingMode.Display);
        System.Windows.Media.RenderOptions.SetClearTypeHint(w, System.Windows.Media.ClearTypeHint.Enabled);
        Border outer = new Border();
        outer.CornerRadius = new CornerRadius(Ui.RLg);
        outer.Background = Ui.Br(LegacyHex.XFF121A26);
        outer.BorderBrush = Ui.Br(LegacyHex.X2EFFFFFF);
        outer.BorderThickness = new Thickness(1);
        outer.Padding = new Thickness(12, 10, 12, 12);
        outer.Margin = new Thickness(10);
        StackPanel sp = new StackPanel();
        _h.PickTitle = new TextBlock();
        _h.PickTitle.FontSize = Ui.FsLabel;
        _h.PickTitle.Foreground = Ui.Br(LegacyHex.XC2D0E4);
        _h.PickTitle.Margin = new Thickness(2, 0, 0, 8);
        _h.PickTitle.TextWrapping = TextWrapping.Wrap;
        sp.Children.Add(_h.PickTitle);
        _h.PickList = new StackPanel();
        sp.Children.Add(_h.PickList);
        outer.Child = sp;
        w.Content = outer;
        _h.PickWindow = w;
    }

internal void UpdatePickList()
    {
        _h.PickTouch = Environment.TickCount;
        bool need = NeedPick();
        if (!need)
        {
            // 鼠标还在小窗上就别急着收（点 ✕ 把跨页选成单页时会走到这里），
            // 但要继续往下重建内容，否则会留着已经删掉的那一行
            bool keep = _h.PickWindow != null && _h.PickWindow.IsVisible && _h.PickWindow.IsMouseOver && _h.Sel.Count > 0;
            if (!keep)
            {
                if (_h.PickWindow != null && _h.PickWindow.IsVisible) _h.PickWindow.Hide();
                return;
            }
        }
        EnsurePick();
        _h.PickList.Children.Clear();
        HashSet<string> dirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int shown = 0;
        foreach (string k in _h.Sel)
        {
            FileItem it = _h.FindItem(k);
            if (it == null) continue;
            if (shown < 40) _h.PickList.Children.Add(MakePickRow(it));
            shown++;
            if (!k.StartsWith("::", StringComparison.Ordinal))
            {
                string d = null;
                try { d = Path.GetDirectoryName(k); } catch (Exception __ex) { Log.Swallow(__ex); }
                if (!string.IsNullOrEmpty(d)) dirs.Add(d);
            }
        }
        _h.PickTitle.Text = "已选 " + shown + " 项"
            + (dirs.Count > 1 ? " · 分散 " + dirs.Count + " 处" : "")
            + Environment.NewLine + "拖任意一项 = 整组拖出去；× = 只去掉这一项";
        try
        {
            _h.PickWindow.Left = _h.ShellWindow.Left - _h.PickWindow.Width - 8;
            _h.PickWindow.Top = _h.ShellWindow.Top + 40;
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        if (!_h.PickWindow.IsVisible) _h.PickWindow.Show();
    }

internal Border MakePickRow(FileItem it)
    {
        Border row = new Border();
        row.CornerRadius = new CornerRadius(8);
        row.Background = Brushes.Transparent;
        row.Padding = new Thickness(6, 4, 4, 4);
        row.Margin = new Thickness(0, 0, 0, 2);
        row.Cursor = Cursors.Hand;
        Grid g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Image img = new Image();
        img.Width = 18;
        img.Height = 18;
        img.VerticalAlignment = VerticalAlignment.Center;
        try { img.Source = Icons.Get(it.Virtual != null ? it.Virtual : it.Path); } catch (Exception __ex) { Log.Swallow(__ex); }
        g.Children.Add(img);
        TextBlock tx = new TextBlock();
        tx.Text = it.DisplayName;
        tx.FontSize = Ui.FsLabel;
        tx.Foreground = Ui.Br(LegacyHex.XE8EEF8);
        tx.TextTrimming = TextTrimming.CharacterEllipsis;
        tx.VerticalAlignment = VerticalAlignment.Center;
        tx.Margin = new Thickness(4, 0, 6, 0);
        Grid.SetColumn(tx, 1);
        g.Children.Add(tx);
        Border xb = new Border();
        xb.Width = 20;
        xb.Height = 20;
        xb.CornerRadius = new CornerRadius(Ui.RPill);
        xb.Background = Brushes.Transparent;
        xb.Cursor = Cursors.Hand;
        TextBlock xt = Ui.Icon("\uE711", 14, Ui.Br(LegacyHex.X8FA0B8));
        xt.HorizontalAlignment = HorizontalAlignment.Center;
        xt.VerticalAlignment = VerticalAlignment.Center;
        xb.Child = xt;
        Grid.SetColumn(xb, 2);
        g.Children.Add(xb);
        row.Child = g;

        string key = it.Key;
        xb.MouseLeftButtonDown += delegate (object s, MouseButtonEventArgs me)
        {
            me.Handled = true;
            SelRemove(key);
            _h.Multi = _h.Sel.Count > 0;
            ApplySelectionVisual();
            _h.UpdateMultiVisual();
        };
        row.MouseEnter += delegate { row.Background = UiTheme.HoverBg; };
        row.MouseLeave += delegate { row.Background = Brushes.Transparent; };

        // 从清单里直接拖出去（拖到微信 / 资源管理器 / 聊天窗）
        bool armed = false;
        Point origin = new Point();
        row.PreviewMouseLeftButtonDown += delegate (object s, MouseButtonEventArgs me)
        {
            armed = true;
            origin = me.GetPosition(_h.PickWindow);
            try { row.CaptureMouse(); } catch (Exception __ex) { Log.Swallow(__ex); }
        };
        row.PreviewMouseMove += delegate (object s, MouseEventArgs me)
        {
            if (!armed) return;
            if (me.LeftButton != MouseButtonState.Pressed) { armed = false; return; }
            Point p = me.GetPosition(_h.PickWindow);
            if (Math.Abs(p.X - origin.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(p.Y - origin.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            armed = false;
            try { row.ReleaseMouseCapture(); } catch (Exception __ex) { Log.Swallow(__ex); }
            _h.DragSelection();
        };
        row.PreviewMouseLeftButtonUp += delegate { armed = false; try { row.ReleaseMouseCapture(); } catch (Exception __ex) { Log.Swallow(__ex); } };
        return row;
    }

internal void ClearSelection()
    {
        if (_h.Sel.Count == 0 && !_h.Multi) return;
        _h.Sel.Clear();
        _h.SelTab.Clear();
        _h.Multi = false;
        ApplySelectionVisual();
        if (_h.WbOpen) { _h.UpdateWbSelVisual(); _h.UpdateWbBar(); }
    }

// v249-proptests: 集合 + 页来源表的成对翻转（空键忽略）
internal static bool ApplyToggle(HashSet<string> sel, Dictionary<string, int> tabByKey, string key, int tab)
    {
        if (sel == null || string.IsNullOrEmpty(key)) return false;
        if (sel.Contains(key))
        {
            sel.Remove(key);
            if (tabByKey != null) tabByKey.Remove(key);
            return false;
        }
        sel.Add(key);
        if (tabByKey != null) tabByKey[key] = tab;
        return true;
    }

internal void ToggleSel(FileItem it)
    {
        if (it == null || it.Virtual != null) return;
        ApplyToggle(_h.Sel, _h.SelTab, it.Key, _h.Tab);
        _h.Multi = _h.Sel.Count > 0;
        ApplySelectionVisual();
    }

internal void SetMulti(bool on)
    {
        if (on)
        {
            _h.Multi = true;
        }
        else
        {
            _h.Sel.Clear();
            _h.SelTab.Clear();
            _h.Multi = false;
        }
        ApplySelectionVisual();
        _h.UpdateMultiVisual();
        Log.Write("selection " + (on ? "on" : "off") + " n=" + _h.Sel.Count);
    }
}
