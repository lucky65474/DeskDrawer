// v185-winstctl: 常开(pin)/AppBar 预留/截屏隐藏/游戏模式视觉（从 Part.Win.cs 拆出的 L4 控制器）
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

sealed class WindowStateController
{
    IWindowStateHost _h;
    internal WindowStateController(IWindowStateHost h) { _h = h; }

// ---- 常开（pin） ----
internal void OnPinnedChanged()
    {
        _h.Pinned = _h.App.S.PinOpen;
        ApplyPinVisual();
        UpdateAppBarReserve();
    }

internal void SetPinned(bool value)
    {
        _h.Pinned = value;
        _h.App.S.PinOpen = value;
        _h.App.S.Save();
        ApplyPinVisual();
        Log.Write("drawer pinned=" + value);
        if (value && !_h.IsDrawerVisible) _h.OpenDrawer(false);
        UpdateAppBarReserve();
    }

    // v103: 固定且抽屉打开时让系统工作区让出右侧 460 DIP；其它情况归还
    internal void UpdateAppBarReserve()
    {
        try
        {
            if (_h.Pinned && _h.IsDrawerVisible) AppBar.Reserve(_h.ShellWindow);
            else AppBar.Release();
        }
        catch (Exception ex) { Log.Write("appbar update fail " + ex.GetType().Name + " " + ex.Message); }
    }

// v111: 设置中心「在截图和录屏中隐藏抽屉」切换后立即生效（无需重启）
internal void OnHideInCaptureChanged()
    {
        bool hide = _h.App != null && _h.App.S != null && _h.App.S.HideInCapture;
        Log.Write("capture visibility hide=" + (hide ? 1 : 0));
        try
        {
            if (!_h.ApplyGlassCapturePolicy())
            {
                global::System.Windows.Interop.WindowInteropHelper h = new global::System.Windows.Interop.WindowInteropHelper(_h.ShellWindow);
                if (h.Handle != IntPtr.Zero) CapturePolicy.ApplyWindow(h.Handle, hide);
            }
        }
        catch (Exception ex) { Log.Write("capture visibility fail " + ex.Message); }
    }

internal void ApplyPinVisual()
    {
        for (int i = 0; i < _h.PinButtons.Count; i++)
        {
            Border b = _h.PinButtons[i];
            if (b == null) continue;
            Border vis = b.Child as Border;
            TextBlock g = b.Tag as TextBlock;
            if (vis != null) vis.Background = _h.Pinned ? UiTheme.AccentTint : Brushes.Transparent;
            if (g != null) g.Foreground = _h.Pinned ? UiTheme.Accent : UiTheme.Text2;
            b.ToolTip = _h.Pinned ? "已固定：点此取消固定" : "固定抽屉（置顶常显，不占用桌面工作区）";
        }
        if (_h.PinText != null)
            _h.PinText.Foreground = _h.Pinned ? UiTheme.Accent : UiTheme.Text2;
        if (_h.PinBorder != null)
        {
            _h.PinBorder.Background = _h.Pinned ? UiTheme.AccentTint : Brushes.Transparent;
            _h.PinBorder.ToolTip = _h.Pinned ? "已固定：点此取消固定" : "固定抽屉（置顶常显，不占用桌面工作区）";
        }
    }

// ---- 游戏/影音模式 ----
internal void OnGameModeChanged()
    {
        ApplyGameVisual();
    }

internal void ApplyGameVisual()
    {
        bool on = _h.App != null && _h.App.S != null && _h.App.S.GameMode;
        if (_h.GameBtn != null)
        {
            _h.GameBtn.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            _h.GameBtn.Background = on ? UiTheme.AccentTint : Brushes.Transparent;
            _h.GameBtn.ToolTip = on ? "游戏/影音模式已开启：右缘拉手已隐藏，可用快捷键或托盘打开抽屉" : "游戏/影音模式已关闭";
        }
        if (_h.GameText != null)
        {
            _h.GameText.Text = "影音";
            _h.GameText.Foreground = on ? UiTheme.AccentText : UiTheme.Text2;
        }
        if (_h.StatusBtn != null && _h.StatusText != null)
        {
            Settings st = _h.App != null ? _h.App.S : null;
            System.Collections.Generic.List<string> names = new System.Collections.Generic.List<string>();
            if (st != null)
            {
                if (st.HideIcons) names.Add("隐藏桌面图标");
                if (st.PinOpen) names.Add("抽屉常开");
                if (string.Equals(st.TaskbarTint, "auto", StringComparison.OrdinalIgnoreCase)) names.Add("任务栏图标自适应");
                if (st.Thumbnails) names.Add("显示图片/视频缩略图");
                if (st.GameMode) names.Add("游戏/影音模式");
            }
            if (names.Count == 0)
            {
                _h.StatusBtn.Visibility = Visibility.Collapsed;
            }
            else
            {
                _h.StatusBtn.Visibility = Visibility.Visible;
                _h.StatusText.Text = "已启 " + names.Count + " 项";
                _h.StatusBtn.ToolTip = "当前已开启的托盘功能（托盘菜单勾选可切换）：\n· " + string.Join("\n· ", names.ToArray());
            }
        }
    }
}
