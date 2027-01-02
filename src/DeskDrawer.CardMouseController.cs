using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

sealed class CardMouseController
{
    readonly ICardMouseHost _h;
    string _lastClickKey;
    int _lastClickTick;
    internal CardMouseController(ICardMouseHost h) { _h = h; }

    internal void OnCardMouseDown(Border b, FileItem it, MouseButtonEventArgs e)
    {
        if (_h.BoxArmed) return;   // 框选已经接手
        _h.ClearLocateHint();   // v1.2.2: 点击任意卡片（含目标/他项/开始打开/改名）清除定位强调
        if (_h.RenamingKey != null)
        {
            TextBox editing;
            bool onEdit = _h.InlineEdits.TryGetValue(_h.RenamingKey, out editing) && editing != null && _h.IsAncestor(editing, e.OriginalSource as DependencyObject);
            if (!onEdit)
            {
                _h.CommitInlineRename();
                e.Handled = true;
                return;
            }
        }
        _h.CancelPendingRename();
        _h.ClickKey = it.Key;
        _h.ClickWasSel = false;
        _h.ClickNoRename = it.Virtual != null;
        if (e.ClickCount == 2)
        {
            // 双击 = 打开（收纳页里的文件夹 = 进入下一层）
            _lastClickKey = null;
            _lastClickTick = 0;
            _h.ClickNoRename = true;
            _h.DragArmed = false;
            _h.DragMoved = true;
            e.Handled = true;
            if (it.IsDir && _h.Tab == 2 && it.Path != null && _h.App.S.ShelfPath != null
                && it.Path.StartsWith(_h.App.S.ShelfPath, StringComparison.OrdinalIgnoreCase))
            {
                _h.ShelfDir = it.Path;
                _h.Refresh();
                return;
            }
            ShellOpen.OpenItem(it);
            return;
        }

        // 单击：像 Windows 桌面一样，按下去就选定
        ModifierKeys mk = Keyboard.Modifiers;
        bool ctrl = (mk & ModifierKeys.Control) == ModifierKeys.Control;
        bool wasSel = _h.IsSelected(it);

        if (ctrl)
        {
            // Ctrl+单击 = 加选 / 减选，不进入拖动
            _h.ClickWasSel = false;
            _lastClickKey = null;
            _lastClickTick = 0;
            _h.ClickNoRename = true;
            _h.ToggleSel(it);
            _h.DragArmed = false;
            _h.DragMoved = false;
            e.Handled = true;
            return;
        }

        // v278-renametime: 慢双击改名要求两次单击同一项且间隔在窗口内（约 2×系统双击时间，800–1600ms）。
        // 选中很久后的第一次单击只更新时间，不直接进入改名。
        int nowTick = Environment.TickCount;
        bool recentSame = SlowRenameClickEligible(wasSel, _lastClickKey, _lastClickTick, it.Key, nowTick,
            SlowRenameWindowMs(DoubleClickMs()));
        _h.ClickWasSel = recentSame;
        if (it.Virtual == null)
        {
            _lastClickKey = it.Key;
            _lastClickTick = nowTick;
        }
        else
        {
            _lastClickKey = null;
            _lastClickTick = 0;
        }

        if (!wasSel)
        {
            // 按在未选中的卡上：先清掉旧选择，只选它
            _h.Sel.Clear();
            _h.SelTab.Clear();
            if (it.Virtual == null) _h.SelAdd(it.Key);
            _h.Multi = _h.Sel.Count > 0;
            _h.ApplySelectionVisual();
        }

        _h.DragOrigin = e.GetPosition(_h.ShellWindow);
        _h.DragMoved = false;
        _h.DragArmed = true;
        e.Handled = true;
    }

    internal void OnCardMouseUp(FileItem it, MouseButtonEventArgs e)
    {
        string ck = _h.ClickKey;
        bool wasSel = _h.ClickWasSel;
        bool noRename = _h.ClickNoRename;
        bool moved = _h.DragMoved;
        bool selfDrag = _h.SelfDrag;
        bool internalDropped = _h.DragInternalDropped;
        bool armed = _h.DragArmed;
        _h.DragArmed = false;
        bool suppress = _h.SuppressCardUp;
        _h.SuppressCardUp = false;
        _h.ClickKey = null;
        _h.ClickWasSel = false;
        _h.ClickNoRename = false;
        if (suppress) return;   // v126 Phase2 P0-1: 勾选徽标/框选松手等自己清掉的抬起不得触发单击打开/改名
        if (moved || selfDrag || internalDropped) return;
        if (e == null || e.ChangedButton != MouseButton.Left) return;
        if (!armed) return;
        // v278-renametime: 仅在慢双击窗口内再次单击同一已选中项（WPF ClickCount=1）才延迟进入改名；长间隔单击不触发。
        if (!ShouldScheduleRename(ck, it, wasSel, noRename, _h.RenamingKey != null,
            _h.Sel.Count, it != null && _h.IsSelected(it))) return;
        _lastClickKey = null;
        _lastClickTick = 0;
        _h.CancelPendingRename();
        _h.RenamePending = it;
        DispatcherTimer timer = new DispatcherTimer();
        int dblMs = DoubleClickMs();
        timer.Interval = TimeSpan.FromMilliseconds(dblMs);
        DispatcherTimer self = timer;
        timer.Tick += delegate
        {
            if (_h.RenameDelay == self) { self.Stop(); _h.RenameDelay = null; }
            FileItem p = _h.RenamePending;
            _h.RenamePending = null;
            if (p == null || !_h.ShellWindow.IsVisible || _h.RenamingKey != null) return;
            if (_h.Sel.Count != 1 || !_h.IsSelected(p)) return;
            _h.BeginInlineRename(p);
        };
        _h.RenameDelay = timer;
        timer.Start();
    }

    internal static bool ShouldScheduleRename(string clickKey, FileItem it, bool wasSel, bool noRename,
        bool renaming, int selCount, bool isSelected)
    {
        if (it == null || it.Virtual != null || !wasSel || noRename || renaming) return false;
        if (clickKey == null || clickKey != it.Key) return false;
        return selCount == 1 && isSelected;
    }

    internal static int DoubleClickMs()
    {
        int dblMs = 500;
        try { dblMs = System.Windows.Forms.SystemInformation.DoubleClickTime; } catch (Exception __ex) { Log.Swallow(__ex); }
        return dblMs > 0 ? dblMs : 500;
    }

    internal static int SlowRenameWindowMs(int dblMs)
    {
        if (dblMs <= 0) dblMs = 500;
        if (dblMs >= 800) return SlowRenameWindowMaxMs;
        int w = dblMs * 2;
        if (w < SlowRenameWindowMinMs) return SlowRenameWindowMinMs;
        return w > SlowRenameWindowMaxMs ? SlowRenameWindowMaxMs : w;
    }

    internal const int SlowRenameWindowMinMs = 800;
    internal const int SlowRenameWindowMaxMs = 1600;

    internal static bool IsRecentClick(string lastKey, int lastTick, string key, int nowTick, int windowMs)
    {
        if (string.IsNullOrEmpty(lastKey) || string.IsNullOrEmpty(key) || lastKey != key || windowMs <= 0) return false;
        int elapsed = unchecked(nowTick - lastTick);
        return elapsed >= 0 && elapsed <= windowMs;
    }

    internal static bool SlowRenameClickEligible(bool wasSelected, string lastKey, int lastTick, string key, int nowTick, int windowMs)
    {
        return wasSelected && IsRecentClick(lastKey, lastTick, key, nowTick, windowMs);
    }

internal void OnCardMouseMove(Border b, FileItem it, MouseEventArgs e)
    {
        if (!_h.DragArmed) return;
        if (e.LeftButton != MouseButtonState.Pressed) { _h.DragArmed = false; return; }
        Point p = e.GetPosition(_h.ShellWindow);
        double dragTh = _h.Multi ? 8.0 : SystemParameters.MinimumHorizontalDragDistance;
        if (Math.Abs(p.X - _h.DragOrigin.X) < dragTh &&
            Math.Abs(p.Y - _h.DragOrigin.Y) < dragTh) return;
        _h.DragArmed = false;
        _h.DragMoved = true;
        _lastClickKey = null;
        _lastClickTick = 0;
        _h.BeginDrag(b, it);
    }
}
