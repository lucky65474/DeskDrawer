using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

/// <summary>
/// v111-hotfix: 固定抽屉不再注册成 Windows AppBar，也不再让系统工作区为抽屉让位。
/// 旧版（v103–v110）在「固定且抽屉可见」时用 SHAppBarMessage(ABM_NEW/ABM_QUERYPOS/ABM_SETPOS)
/// 把屏幕右侧 460 DIP 从系统工作区里永久扣掉：最大化的窗口跟着缩小，桌面右侧留下无法使用的空白，
/// 而且截屏里也看不到抽屉。这里保留原 API 作为无副作用垫片：
///   · Reserve/Release 不再向 shell 发送任何 AppBar 消息；旧进程留下的 AppBar 注册在进程退出后由 shell 自动回收；
///   · WorkAreaFor 直接返回系统真实工作区（不再把预留宽度加回去）；
///   · ReservedWidthPx 恒为 0，Active 恒为 false；
///   · 「置顶、不抢焦点、常开」的固定语义完全由窗口自身保持，不触碰任何别人的工作区。
/// </summary>
static class AppBar
{
    [DllImport("user32.dll")]
    static extern uint GetDpiForWindow(IntPtr hWnd);

    static bool _releaseLogged;

    public static bool Active { get { return false; } }
    public static int ReservedWidthPx { get { return 0; } }

    public static double ScaleOfHandle(IntPtr h)
    {
        try
        {
            if (h != IntPtr.Zero)
            {
                uint dpi = GetDpiForWindow(h);
                if (dpi > 0) return dpi / 96.0;
            }
        }
        catch (Exception ex) { Log.Write("appbar dpi fail " + ex.Message); }
        return 1.0;
    }

    public static double ScaleOf(Window w)
    {
        try
        {
            if (w == null) return 1.0;
            IntPtr h = new WindowInteropHelper(w).Handle;
            if (h != IntPtr.Zero) return ScaleOfHandle(h);
            return VisualTreeHelper.GetDpi(w).DpiScaleX;
        }
        catch (Exception ex) { Log.Write("appbar scale fail " + ex.Message); return 1.0; }
    }

    /// <summary>v111-hotfix: 直接返回系统真实工作区（不再为「让位」加宽）。</summary>
    public static Rect WorkAreaFor(Window w)
    {
        return SystemParameters.WorkArea;
    }

    /// <summary>v111-hotfix: 固定抽屉不再占用桌面工作区：只记一次日志并返回 false。</summary>
    public static bool Reserve(Window w)
    {
        Log.Write("appbar reserve skipped (v111: no workspace reservation)");
        return false;
    }

    public static void Release()
    {
        if (_releaseLogged) return;
        _releaseLogged = true;
        Log.Write("appbar release (noop v111, workspace untouched) work=" + WorkText());
    }

    static string WorkText()
    {
        try
        {
            Rect wa = SystemParameters.WorkArea;
            return wa.Left + "," + wa.Top + " " + wa.Width + "x" + wa.Height;
        }
        catch { return "?"; }
    }
}
