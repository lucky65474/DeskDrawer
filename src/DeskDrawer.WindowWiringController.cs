// v202-winctl: 构造期定时器创建与窗口事件接线（鼠标/激活/IME/输入/快捷键/拖放/Loaded）——从 Part.UI.cs 构造函数拆出的 L4 控制器
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

sealed class WindowWiringController
{
    IWindowWiringHost _h;
    internal WindowWiringController(IWindowWiringHost h) { _h = h; }

    internal void Wire()
    {
    _h.RefreshTimer = new DispatcherTimer();
    _h.RefreshTimer.Interval = TimeSpan.FromMilliseconds(450);
    _h.RefreshTimer.Tick += delegate { _h.RefreshTimer.Stop(); if (_h.ShellWindow.IsVisible) _h.Refresh(); };
    _h.IdleTimer = new DispatcherTimer();
    _h.IdleTimer.Interval = TimeSpan.FromMilliseconds(200);
    _h.IdleTimer.Tick += delegate { _h.IdleTick(); };
    _h.BinTimer = new DispatcherTimer();
    _h.BinTimer.Interval = TimeSpan.FromSeconds(3);
    _h.BinTimer.Tick += delegate { _h.BinTick(); };
    _h.BinTimer.Start();
    _h.ShellWindow.MouseEnter += delegate { _h.Hovered = true; _h.KbActivity = false; };
    // v1.2.2: 任意点击（除改名输入框内部）清除定位强调
    _h.ShellWindow.PreviewMouseDown += delegate(object s, MouseButtonEventArgs e)
    {
        object src = e.OriginalSource;
        if (_h.RenamingKey != null)
        {
            Border rb = _h.RenameBox;
            if (rb != null && rb.IsVisible && (ReferenceEquals(rb, src) || rb.IsAncestorOf(src as DependencyObject))) return;
            Border ro = _h.RenameOverlay;
            if (ro != null && ro.IsVisible && (ReferenceEquals(ro, src) || ro.IsAncestorOf(src as DependencyObject))) return;
            TextBox rp = _h.RenamePrompt;
            if (rp != null && (ReferenceEquals(rp, src) || rp.IsAncestorOf(src as DependencyObject))) return;
        }
        if (_h.InlineEdits != null)
        {
            foreach (TextBox tb in _h.InlineEdits.Values)
            {
                if (tb != null && (ReferenceEquals(tb, src) || tb.IsAncestorOf(src as DependencyObject))) return;
            }
        }
        _h.ClearLocateHint();
    };
    _h.SetupWatchers();
    _h.ShellWindow.Deactivated += delegate
    {
        Log.Write("drawer deact suppress=" + _h.SuppressDeactivate + " pinned=" + _h.Pinned + " menu=" + _h.MenuCount);
        if (_h.Pinned) return;
        if (_h.Interacting()) return;
        if (_h.PickWindow != null && _h.PickWindow.IsVisible && (_h.PickWindow.IsActive || _h.PickWindow.IsMouseOver)) return;
        // 右键菜单/弹出层抢走激活时 Deactivated 常先于 ContextMenu.Opened 触发；
        // 延后一拍再确认，避免菜单刚弹出就把抽屉关掉。
        _h.ShellWindow.Dispatcher.BeginInvoke(new Action(delegate
        {
            if (_h.Pinned) return;
            if (_h.Interacting()) return;
            if (_h.PickWindow != null && _h.PickWindow.IsVisible && (_h.PickWindow.IsActive || _h.PickWindow.IsMouseOver)) return;
            if (Environment.TickCount - _h.PickTouch < 1500) return;
            if (_h.ShellWindow.IsActive) return;
            if (_h.ShellWindow.IsMouseOver) return;
            _h.CloseDrawer();
        }), System.Windows.Threading.DispatcherPriority.Background);
    };
    _h.ShellWindow.Activated += delegate
    {
        _h.SyncClipState();
        if (_h.RenamingKey == null || _h.RenameBusy) return;
        TextBox box;
        if (!_h.InlineEdits.TryGetValue(_h.RenamingKey, out box) || box == null) return;
        _h.ShellWindow.Dispatcher.BeginInvoke(new Action(delegate
        {
            try { box.Focus(); Keyboard.Focus(box); box.SelectAll(); } catch (Exception __ex) { Log.Swallow(__ex); }
        }), DispatcherPriority.ApplicationIdle);
    };
    // v129: IME 组字保护——组字开始/更新时标记 _h.Composing；提交由 PreviewTextInput 消费并清空
    TextCompositionManager.AddPreviewTextInputStartHandler(_h.ShellWindow, delegate(object s, TextCompositionEventArgs e)
    {
        _h.KbActivity = true;
        _h.AutoTouchAt = Environment.TickCount;
        _h.Composing = true;
    });
    TextCompositionManager.AddPreviewTextInputUpdateHandler(_h.ShellWindow, delegate(object s, TextCompositionEventArgs e)
    {
        _h.KbActivity = true;
        _h.AutoTouchAt = Environment.TickCount;
        if (e.TextComposition == null || string.IsNullOrEmpty(e.TextComposition.Text)) _h.Composing = false;
    });
    // v75: 打字即搜——焦点不在搜索框时，直接敲字进搜索
    _h.ShellWindow.PreviewTextInput += delegate(object s, TextCompositionEventArgs e)
    {
        if (_h.RenamingKey == null) _h.ClearLocateHint();
        _h.KbActivity = true;
        _h.AutoTouchAt = Environment.TickCount;
        _h.Composing = false;
        if (_h.WbOpen) { if (_h.RenamingKey == null && _h.Overlay == null && _h.WbPreviewText(e)) e.Handled = true; return; }
        if (_h.SearchBox == null || _h.RenamingKey != null || _h.Overlay != null) return;
        if (_h.SearchBox.IsKeyboardFocusWithin) return;
        if (Keyboard.Modifiers != ModifierKeys.None) return;
        string t = e.Text;
        if (string.IsNullOrEmpty(t)) return;
        if (char.IsControl(t[0])) return;
        _h.SearchBox.Focus();
        _h.SearchBox.Text = (_h.SearchBox.Text ?? "") + t;
        _h.SearchBox.CaretIndex = _h.SearchBox.Text.Length;
        e.Handled = true;
        Log.Write("type-to-search '" + t + "'");
    };
    _h.ShellWindow.PreviewKeyDown += delegate(object s, KeyEventArgs e)
    {
        _h.AutoTouchAt = Environment.TickCount;   // v126: 键盘交互重置空闲计时
        _h.KbActivity = true;
        // v1.2.2: 键盘操作清除定位强调；自动重命名编辑期间打字保留，Enter/Esc 提交/取消时清除
        if (_h.RenamingKey != null) { if (e.Key == Key.Enter || e.Key == Key.Escape) _h.ClearLocateHint(); }
        else if (_h.Overlay == null) _h.ClearLocateHint();
        if (_h.Composing) return;                  // v129: 组字中的回车/空格/Esc 交给输入法，不触发搜索/快捷键
        if (_h.WbOpen) { if (_h.Overlay != null || _h.RenamingKey != null || _h.RenameItem != null) return; if (_h.WbHandleKey(e)) e.Handled = true; return; }   // v132: 工作台快捷键隔离
        Func<string, string> shortcut = _h.ShortcutOf;
        Key ek = KeyMap.EventKey(e);
        // v76: 撤销优先——焦点在搜索框里时也先走文件撤销（栈空才让 TextBox 自己撤销打字）
        if (_h.RenamingKey == null && _h.Overlay == null
            && KeyMap.Matches(e, shortcut(KeyMap.Undo))
            && (_h.Undo.Count > 0 || UndoStore.Count() > 0))
        {
            _h.UndoLast();
            e.Handled = true;
            return;
        }
        // v224: 搜索键（默认 Ctrl+F）或 “/” 进搜索（开抽屉不再默认聚焦搜索框）
        if (_h.RenamingKey == null && _h.Overlay == null && _h.SearchBox != null && !_h.SearchBox.IsKeyboardFocusWithin)
        {
            if (KeyMap.Matches(e, shortcut(KeyMap.Search)) || ek == Key.OemQuestion || ek == Key.Divide)
            {
                _h.SearchBox.Focus();
                _h.SearchBox.SelectAll();
                e.Handled = true;
                Log.Write("focus search (" + ek + ")");
                return;
            }
        }
        // v76: Esc 在搜索框里分两级——先清文字，再退回内容区
        if (e.Key == Key.Escape && _h.SearchBox != null && _h.SearchBox.IsKeyboardFocusWithin && _h.RenamingKey == null)
        {
            if (!string.IsNullOrEmpty(_h.SearchBox.Text))
            {
                _h.SearchBox.Text = "";
                e.Handled = true;
                return;
            }
            _h.FocusContent();
            e.Handled = true;
            return;
        }
        // v224: 动作键按设置中心里的自定义键位匹配
        if ((_h.SearchBox == null || !_h.SearchBox.IsKeyboardFocusWithin)
            && _h.RenamingKey == null && _h.Overlay == null)
        {
            if (KeyMap.Matches(e, shortcut(KeyMap.SelectAll))) { _h.SelectAllItems(); e.Handled = true; return; }
            if (KeyMap.Matches(e, shortcut(KeyMap.Copy))) { _h.ClipboardSelection(false); e.Handled = true; return; }
            if (KeyMap.Matches(e, shortcut(KeyMap.Cut))) { _h.ClipboardSelection(true); e.Handled = true; return; }
            if (KeyMap.Matches(e, shortcut(KeyMap.Paste))) { _h.PasteClipboard(); e.Handled = true; return; }
            if (KeyMap.Matches(e, shortcut(KeyMap.Rename))) { _h.RenameSelectedInline(); e.Handled = true; return; }
            if (KeyMap.Matches(e, shortcut(KeyMap.Delete))) { _h.NavDelete(); e.Handled = true; return; }
            if (e.Key == Key.Enter)
            {
                _h.NavOpen();
                e.Handled = true;
                return;
            }
        }
        if (_h.Overlay != null && _h.Overlay.IsKeyboardFocusWithin && e.Key == Key.Escape) return;   // 交给覆盖层自己处理 Esc
        if (_h.RenamingKey != null && e.Key == Key.Escape)
        {
            _h.CancelInlineRename(true);
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Escape)
        {
            if (_h.RenameOverlay != null && _h.RenameOverlay.Visibility == Visibility.Visible)
            {
                _h.HideRename();
                e.Handled = true;
                return;
            }
            if (_h.ClipCut && _h.ClipPaths.Count > 0)
            {
                _h.ClearCutState(false);
                e.Handled = true;
                return;
            }
            if (_h.Sel.Count > 0)
            {
                _h.ClearSelection();
                e.Handled = true;
                return;
            }
            if (_h.Multi)
            {
                _h.SetMulti(false);
                e.Handled = true;
                return;
            }
            if (_h.WbOpen)
            {
                Log.Write("workbench esc -> close drawer");
                _h.CloseDrawer();
                e.Handled = true;
                return;
            }
            _h.CloseDrawer();
        }
    };
    _h.ShellWindow.AllowDrop = true;
    _h.ShellWindow.DragOver += _h.Window_DragOver;
    _h.ShellWindow.DragLeave += delegate { try { _h.StopSpring(); if (_h.GraceUntil != 0 && unchecked(_h.GraceUntil - Environment.TickCount) > 0) _h.Grace(2000); _h.StopDragAids(); } catch (Exception ex) { Log.Write("dragleave err " + ex.GetType().Name + ": " + ex.Message); } };
    _h.ShellWindow.Drop += _h.Window_Drop;
    _h.ShellWindow.Loaded += delegate { _h.InstallMouseHook(); };
    }
}
