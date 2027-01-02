// v195-wbtilectl: 工作台瓦片构建 / 点击选择 / 选中特效 / 动作栏刷新——从 WbShell.cs 拆出的 L4 控制器
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

sealed class WorkbenchTileController
{
    IWorkbenchTileHost _h;
    internal WorkbenchTileController(IWorkbenchTileHost h) { _h = h; }
    DispatcherTimer _wbRenameTimer;
    string _wbRenameKey;
    bool _wbTileWasSelected;
    string _wbLastClickKey;
    int _wbLastClickTick;

    internal void ResetClickState()
    {
        _wbTileWasSelected = false;
        _wbLastClickKey = null;
        _wbLastClickTick = 0;
    }

    internal void CancelDeferredRename()
    {
        try { if (_wbRenameTimer != null) _wbRenameTimer.Stop(); } catch (Exception __ex) { Log.Swallow(__ex); }
        _wbRenameTimer = null;
        _wbRenameKey = null;
    }

    internal static bool ShouldDeferWbRename(bool wasSelOnDown, string key, FileItem it, int selCount,
        bool containsKey, bool workbenchVisible)
    {
        if (!wasSelOnDown || it == null || it.Virtual != null || key == null) return false;
        if (!workbenchVisible) return false;
        return selCount == 1 && containsKey && key == it.Key;
    }

    internal void ScheduleDeferredRename(string key)
    {
        bool wasSel = _wbTileWasSelected;
        _wbTileWasSelected = false;
        CancelDeferredRename();
        FileItem it = string.IsNullOrEmpty(key) ? null : _h.FindItem(key);
        if (!ShouldDeferWbRename(wasSel, key, it, _h.Sel.Count, _h.Sel.Contains(key), _h.WbRoot.IsVisible)) return;
        int dblMs = CardMouseController.DoubleClickMs();
        DispatcherTimer timer = new DispatcherTimer();
        timer.Interval = TimeSpan.FromMilliseconds(dblMs);
        DispatcherTimer self = timer;
        timer.Tick += delegate
        {
            if (_wbRenameTimer == self) { self.Stop(); _wbRenameTimer = null; }
            string k = _wbRenameKey;
            _wbRenameKey = null;
            if (k == null || k != key) return;
            if (!_h.WbRoot.IsVisible || _h.WbTArmed) return;
            if (_h.Sel.Count != 1 || !_h.Sel.Contains(key)) return;
            FileItem cur = _h.FindItem(key);
            if (cur == null || cur.Virtual != null) return;
            _h.BeginInlineRename(cur);
        };
        _wbRenameTimer = timer;
        _wbRenameKey = key;
        timer.Start();
    }
    string Shortcut(string id)
    {
        try
        {
            IDrawerHost a = _h.App;
            return a != null && a.S != null ? a.S.GetShortcut(id) : KeyMap.DefaultOf(id);
        }
        catch (Exception __ex) { Log.Swallow(__ex); return KeyMap.DefaultOf(id); }
    }

    internal Border MakeWbTile(FileItem it, double width, string scope)
    {
        Border b = new Border();
        b.Width = width;
        b.Margin = new Thickness(3, 3, 3, 3);
        b.Padding = new Thickness(2, 8, 2, 1);   // v137-hoverfix: 上下总内边距仍 9（不改瓦片高，避免滚动条挤掉第 5 列），顶部余量 9 ≥ 放大上探 7.8
        b.CornerRadius = new CornerRadius(Ui.RCtrl);
        b.Background = Brushes.Transparent;
        b.BorderBrush = Brushes.Transparent;
        b.BorderThickness = new Thickness(1);
        b.Cursor = Cursors.Hand;
        b.Tag = "wbTile";
        ClickRipple.Attach(b);   // v132: 工作台瓦片共享水波
        StackPanel sp = new StackPanel();
        sp.Orientation = Orientation.Vertical;
        sp.HorizontalAlignment = HorizontalAlignment.Center;
        Image wbImg = null;
        FrameworkElement wbFxTarget = null;
        Grid wbGlow = null;
        try
        {
            Image img = new Image();
            int isz = width >= 110 ? 38 : (width >= 84 ? 34 : 32);
            img.Width = isz;
            img.Height = isz;
            img.Source = Icons.GetLarge(it.Virtual != null ? it.Virtual : it.Path, 96);   // v137-hoverfix: 高分辨率图标
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            Grid wbIconBox = new Grid();
            wbIconBox.Width = isz; wbIconBox.Height = isz;
            wbIconBox.Children.Add(img);
            wbGlow = SelGlow.Create(-5.5);   // v143-selglow: 光点中心落在图标右下角内 2.5px
            wbIconBox.Children.Add(wbGlow);
            sp.Children.Add(wbIconBox);
            wbImg = img;
            wbFxTarget = wbIconBox;
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        double nameFs;
        CardLabel.LabelLayout lay = CardLabel.LayoutFit(it.Name, Math.Max(20, width - 8), out nameFs);
        TextBlock t = Ui.Txt(lay.DisplayText, nameFs, UiTheme.Text1, FontWeights.SemiBold);
        t.HorizontalAlignment = HorizontalAlignment.Center;
        t.TextAlignment = TextAlignment.Center;
        // v277-wbvisual: 名称复用 CardLabel.LayoutFit（词边界换行 + 12→11.5→11 字号回退 + …），不把单词从中间劈开
        t.TextWrapping = TextWrapping.NoWrap;
        t.TextTrimming = TextTrimming.None;
        t.LineHeight = 16;
        t.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
        t.MaxHeight = 32;
        t.VerticalAlignment = VerticalAlignment.Top;
        t.Width = Math.Max(20, width - 8);
        t.Margin = new Thickness(0, 6, 0, 0);
        sp.Children.Add(t);
        _h.WbNameBlocks[it.Key] = t;
        // v312: 工作台瓦片同样使用卡片内原地编辑（与标准抽屉卡片同一套 InlineEdits/提交链路）
        TextBox wbEdit = new TextBox();
        wbEdit.Name = "InlineEdit";
        wbEdit.Text = it.DisplayName;
        wbEdit.FontSize = nameFs;
        wbEdit.Height = 26;
        wbEdit.Width = CardLabel.EditWidth(it.DisplayName, nameFs, Math.Max(20, width - 8), 150);
        wbEdit.HorizontalAlignment = HorizontalAlignment.Center;
        wbEdit.Padding = new Thickness(2, 0, 2, 0);
        wbEdit.TextAlignment = TextAlignment.Center;
        wbEdit.VerticalContentAlignment = VerticalAlignment.Center;
        wbEdit.Foreground = UiTheme.Text1;
        wbEdit.Background = UiTheme.SelectedBg;
        wbEdit.BorderBrush = UiTheme.Accent;
        wbEdit.BorderThickness = new Thickness(1);
        wbEdit.Margin = new Thickness(0, 6, 0, 0);
        wbEdit.Visibility = Visibility.Collapsed;
        wbEdit.IsHitTestVisible = true;
        wbEdit.KeyDown += delegate(object s, KeyEventArgs ke)
        {
            if (ke.Key == Key.Enter) { _h.CommitInlineRename(); ke.Handled = true; }
            else if (ke.Key == Key.Escape) { _h.CancelInlineRename(true); ke.Handled = true; }
        };
        wbEdit.LostKeyboardFocus += delegate(object s, KeyboardFocusChangedEventArgs kf)
        {
            TextBox tb = s as TextBox;
            if (tb == null || tb.Visibility != Visibility.Visible) return;
            tb.Dispatcher.BeginInvoke(new Action(delegate { if (_h.ShellActive) _h.CommitInlineRename(); }), System.Windows.Threading.DispatcherPriority.Input);
        };
        sp.Children.Add(wbEdit);
        _h.InlineEdits[it.Key] = wbEdit;
        if (scope != CanvasStore.ScopeApp && it.Virtual == null)
        {
            string meta = _h.WbMetaText(it);
            if (meta.Length > 0)
            {
                TextBlock mt = Ui.Txt(meta, Ui.FsCaption, UiTheme.Text3, FontWeights.Normal);
                mt.HorizontalAlignment = HorizontalAlignment.Center;
                mt.TextAlignment = TextAlignment.Center;
                mt.TextWrapping = TextWrapping.NoWrap;
                mt.TextTrimming = TextTrimming.CharacterEllipsis;
                mt.Width = Math.Max(20, width - 8);
                mt.Margin = new Thickness(0, 1, 0, 0);
                sp.Children.Add(mt);
            }
        }
        b.Child = sp;
        if (wbFxTarget != null) _h.WbFx[it.Key] = wbFxTarget;   // v139-selwobble: 选中晃动挂在图标盒上（v143：连同光点一起晃）
        if (wbGlow != null) _h.WbGlows[it.Key] = wbGlow;
        _h.HoverDockAttach(b, wbFxTarget ?? (FrameworkElement)wbImg, 1);   // v114-hover-dock: 工作台瓦片悬停放大
        b.MouseEnter += delegate { _h.HoverBegin(it); };
        b.MouseLeave += delegate { _h.HoverEnd(); };
        // v139-selwobble: 选中不再画框；选中态由 UpdateWbSelVisual 驱动图标晃动
        b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
        {
            e.Handled = true;
            WbTileDown(it, e);
        };
        b.PreviewMouseRightButtonDown += delegate { b.ContextMenu = _h.MakeItemMenu(it); };
        b.ContextMenuOpening += delegate { b.ContextMenu = _h.MakeItemMenu(it); };
        return b;
    }

    internal void WbTileDown(FileItem it, MouseButtonEventArgs e)
    {
        CancelDeferredRename();
        _wbTileWasSelected = false;
        if (e.ClickCount == 2)
        {
            _wbLastClickKey = null;
            _wbLastClickTick = 0;
            Log.Write("workbench open " + it.Name);
            if (it.IsDir && it.Virtual == null && _h.WbShelfDir != null
                && it.Path.StartsWith(_h.App.S.ShelfPath, StringComparison.OrdinalIgnoreCase))
            {
                _h.WbShelfDir = it.Path;
                _h.RebuildWorkbench();
            }
            else
            {
                try { ShellOpen.OpenItem(it); } catch (Exception ex) { Log.Write("workbench open fail " + ex.Message); }
            }
            return;
        }
        bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control;
        bool wasSel = _h.Sel.Contains(it.Key);
        int nowTick = Environment.TickCount;
        bool recentSame = false;
        if (!ctrl && it.Virtual == null)
            recentSame = CardMouseController.SlowRenameClickEligible(wasSel, _wbLastClickKey, _wbLastClickTick,
                it.Key, nowTick, CardMouseController.SlowRenameWindowMs(CardMouseController.DoubleClickMs()));
        if (ctrl)
        {
            _wbLastClickKey = null;
            _wbLastClickTick = 0;
            if (wasSel) _h.SelRemove(it.Key);
            else _h.SelAdd(it.Key);
        }
        else
        {
            // v218-wbmulti: 按在已选中的瓦片上保留整组选择（可直接拖走）；否则单选
            if (!wasSel)
            {
                _h.Sel.Clear();
                _h.SelTab.Clear();
                _h.SelAdd(it.Key);
            }
            _wbTileWasSelected = recentSame;   // v278-renametime: 仅慢双击窗口内的第二次单击才进入改名
            _h.WbTArmed = true;
            _h.WbDown = e.GetPosition(_h.WbRoot);
            if (it.Virtual == null)
            {
                _wbLastClickKey = it.Key;
                _wbLastClickTick = nowTick;
            }
            else
            {
                _wbLastClickKey = null;
                _wbLastClickTick = 0;
            }
        }
        _h.WbNavKey = it.Key;
        _h.WbNavAnchor = it.Key;
        _h.Multi = _h.Sel.Count > 0;
        try { _h.ApplySelectionVisual(); } catch (Exception __ex) { Log.Swallow(__ex); }
        _h.UpdateWbSelVisual();
        _h.UpdateWbBar();
        _h.Grace(4000);
        Log.Write("workbench select n=" + _h.Sel.Count);
    }

    internal void ClearWbFx()
    {
        // v139-selwobble: 重建前停掉所有瓦片图标的选中晃动，避免动画残留
        foreach (KeyValuePair<string, FrameworkElement> kv in _h.WbFx) SelectionFx.Reset(kv.Value);
        _h.WbFx.Clear();
        foreach (KeyValuePair<string, FrameworkElement> kv in _h.WbGlows) SelGlow.Reset(kv.Value);
        _h.WbGlows.Clear();
    }

    internal void UpdateWbSelVisual()
    {
        // v139-selwobble: 去掉选中框/底色，改为图标自身晃动（reduced-motion 关闭，靠底栏计数提示）
        foreach (KeyValuePair<string, Border> kv in _h.WbTiles)
        {
            bool on = _h.Sel.Contains(kv.Key);
            kv.Value.Background = Brushes.Transparent;
            kv.Value.BorderBrush = Brushes.Transparent;
            FrameworkElement fx = null;
            if (_h.WbFx.TryGetValue(kv.Key, out fx))
            {
                if (ThemeFxRuntime.IsSignature) SelectionFx.Reset(fx);
                else SelectionFx.Apply(fx, on, Fx.ReducedMotion);
            }
            FrameworkElement gl = null;
            if (_h.WbGlows.TryGetValue(kv.Key, out gl)) SelGlow.Apply(gl, on, Fx.ReducedMotion);
            // v310: 工作台瓦片按网格/紧凑形态套特色主题选中皮肤与图标微动效
            try { ThemeSkin.ApplyCard(kv.Value, on, false); }
            catch (Exception __ex) { Log.Swallow(__ex); }
            if (gl != null)
            {
                try { ThemeIconFx.Apply(gl, on); }
                catch (Exception __ex2) { Log.Swallow(__ex2); }
            }
        }
    }

    internal List<FileItem> WbSelItems()
    {
        List<FileItem> r = new List<FileItem>();
        foreach (string k in _h.Sel)
        {
            if (k == null) continue;
            FileItem it = null;
            for (int i = 0; i < _h.WbItemsAll.Count; i++)
                if (_h.WbItemsAll[i].Key == k) { it = _h.WbItemsAll[i]; break; }
            if (it == null) it = _h.FindItem(k);
            if (it != null) r.Add(it);
        }
        return r;
    }

    internal void UpdateWbBar()
    {
        if (_h.WbBar == null) return;
        List<FileItem> items = WbSelItems();
        StackPanel sp = new StackPanel();
        sp.Orientation = Orientation.Horizontal;
        sp.VerticalAlignment = VerticalAlignment.Center;
        TextBlock cnt = Ui.Txt(items.Count == 0 ? "未选择任何项" : "已选 " + items.Count + " 项", Ui.FsCaption,
            items.Count == 0 ? UiTheme.Text2 : UiTheme.AccentText, FontWeights.SemiBold);
        cnt.VerticalAlignment = VerticalAlignment.Center;
        cnt.Margin = new Thickness(6, 0, 8, 0);
        sp.Children.Add(cnt);
        if (items.Count == 0)
        {
            sp.Children.Add(WbSelectAllPill());
            _h.WbBar.Child = sp;
            return;
        }
        Border clr = new Border();
        clr.Background = Brushes.Transparent;
        clr.CornerRadius = new CornerRadius(Ui.RCtrl);
        clr.Padding = new Thickness(4, 2, 8, 2);
        clr.Margin = new Thickness(0, 0, 6, 0);
        clr.Cursor = Cursors.Hand;
        clr.VerticalAlignment = VerticalAlignment.Center;
        clr.ToolTip = "清空选择（Esc）";
        StackPanel clrSp = new StackPanel();
        clrSp.Orientation = Orientation.Horizontal;
        clrSp.VerticalAlignment = VerticalAlignment.Center;
        TextBlock clrX = Ui.Txt("\u00D7", Ui.FsLabel, UiTheme.Text3, FontWeights.Normal);
        clrX.VerticalAlignment = VerticalAlignment.Center;
        clrX.Margin = new Thickness(0, 0, 4, 0);
        clrSp.Children.Add(clrX);
        TextBlock clrT = Ui.Txt("清空选择", Ui.FsCaption, UiTheme.Text2, FontWeights.SemiBold);
        clrT.VerticalAlignment = VerticalAlignment.Center;
        clrSp.Children.Add(clrT);
        clr.Child = clrSp;
        clr.MouseEnter += delegate { clr.Background = UiTheme.HoverBg; clrT.Foreground = UiTheme.Text1; clrX.Foreground = UiTheme.Text1; };
        clr.MouseLeave += delegate { clr.Background = Brushes.Transparent; clrT.Foreground = UiTheme.Text2; clrX.Foreground = UiTheme.Text3; };
        clr.MouseLeftButtonUp += delegate
        {
            _h.Grace(2500);
            try { _h.ClearSelection(); } catch (Exception __ex) { Log.Swallow(__ex); }
        };
        Ui.PressFx(clr);
        sp.Children.Add(clr);
        if (items.Count > 0)
        {
            List<FileItem> snap = new List<FileItem>(items);
            List<FileItem> real = new List<FileItem>();
            for (int i = 0; i < snap.Count; i++)
                if (snap[i].Virtual == null) real.Add(snap[i]);
            sp.Children.Add(_h.BarButton("打开", LegacyHex.XF2F6FD, delegate { _h.OpenSelNow(snap); }));
            if (real.Count > 0)
            {
                sp.Children.Add(_h.BarButton("复制", LegacyHex.XF2F6FD, delegate { _h.ClipboardSelectionItems(snap, false); }));
                sp.Children.Add(_h.BarButton("剪切", LegacyHex.XF2F6FD, delegate { _h.ClipboardSelectionItems(snap, true); }));
                sp.Children.Add(_h.BarButton("复制到…", LegacyHex.XF2F6FD, delegate { _h.OpenMovePickerFromMenu(snap, true); }));
                sp.Children.Add(_h.BarButton("移动到…", LegacyHex.XF2F6FD, delegate { _h.OpenMovePickerFromMenu(snap, false); }));
            }
            sp.Children.Add(_h.BarButton("粘贴", LegacyHex.XF2F6FD, delegate
            {
                string pd = _h.WbShelfDir ?? _h.App.S.ShelfPath;
                _h.PasteClipboardTo(pd, _h.ShortDirName(pd));
            }));
            List<FileItem> canvItems = new List<FileItem>();
            for (int i = 0; i < snap.Count; i++)
            {
                FileItem it = snap[i];
                if (_h.ItemScopeOf(it) == null) continue;
                if (!string.IsNullOrEmpty(it.Path) && JobsController.IsUnder(it.Path, _h.App.S.ShelfPath)) continue;
                canvItems.Add(it);
            }
            if (canvItems.Count > 0)
                sp.Children.Add(_h.BarButton("加入画布…", LegacyHex.XF2F6FD, delegate { _h.OpenWbMenu(_h.MakeCanvasBarMenu(canvItems)); }));
            bool hasFile = false;
            for (int i = 0; i < real.Count; i++)
                if (!real[i].IsDir) { hasFile = true; break; }
            if (hasFile) sp.Children.Add(_h.BarButton("压缩…", LegacyHex.XF2F6FD, delegate { _h.OpenWbMenu(_h.MakeZipMenu(real)); }));
            if (real.Count > 0)
            {
                sp.Children.Add(_h.BarButton("复制路径", LegacyHex.XF2F6FD, delegate { _h.CopySelPaths(snap); }));
                sp.Children.Add(_h.BarButton("重命名", LegacyHex.XDCE9FF, delegate
                {
                    if (real.Count == 1) _h.BeginInlineRename(real[0]);
                    else _h.BatchRename();
                }));
                sp.Children.Add(_h.BarButton("删除", "#DANGER", delegate { _h.DeleteSelection(); }));
            }
        }
        _h.WbBar.Child = sp;
    }

    Border WbSelectAllPill()
    {
        Border b = new Border();
        b.CornerRadius = new CornerRadius(Ui.RCtrl);
        b.Background = UiTheme.AccentTint;
        b.Padding = new Thickness(9, 4, 9, 4);
        b.Margin = new Thickness(0, 0, 4, 0);
        b.Cursor = Cursors.Hand;
        b.VerticalAlignment = VerticalAlignment.Center;
        string key = Shortcut(KeyMap.SelectAll);
        b.ToolTip = "全选（" + key + "）";
        StackPanel s = new StackPanel();
        s.Orientation = Orientation.Horizontal;
        s.VerticalAlignment = VerticalAlignment.Center;
        TextBlock t = Ui.Txt("全选", Ui.FsCaption, UiTheme.AccentText, FontWeights.SemiBold);
        t.VerticalAlignment = VerticalAlignment.Center;
        s.Children.Add(t);
        TextBlock k = Ui.Txt(key, Ui.FsCaption, UiTheme.AccentText, FontWeights.Normal);
        k.VerticalAlignment = VerticalAlignment.Center;
        k.Margin = new Thickness(6, 0, 0, 0);
        k.Opacity = 0.72;
        s.Children.Add(k);
        b.Child = s;
        b.MouseEnter += delegate { b.Opacity = 0.86; };
        b.MouseLeave += delegate { b.Opacity = 1.0; };
        b.MouseLeftButtonUp += delegate
        {
            _h.Grace(2500);
            try { _h.SelectAllItems(); } catch (Exception __ex) { Log.Swallow(__ex); }
        };
        Ui.PressFx(b);
        return b;
    }
}
