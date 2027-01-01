using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

/// <summary>
/// v74: 让抽屉从「分层窗口」换成「非分层 + DWM 亚克力」。
/// 分层窗口（AllowsTransparency=true）会被系统强制关掉 ClearType，
/// 文字在 125% 缩放下只能拿到灰度抗锯齿，看着发虚；
/// 非分层窗口 + 扩展玻璃 + 亚克力可以在保留背景模糊的同时恢复 ClearType。
/// 任何一步失败都不影响可用性（只是退回不透明深色底），所以全部 try/catch。
/// </summary>
static class Glass
{
    [StructLayout(LayoutKind.Sequential)]
    public struct MARGINS
    {
        public int Left;
        public int Right;
        public int Top;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct AccentPolicy
    {
        public int AccentState;
        public int AccentFlags;
        public int GradientColor;      // 0xAABBGGRR
        public int AnimationId;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct WCA
    {
        public int Attribute;          // 19 = WCA_ACCENT_POLICY
        public IntPtr Data;
        public int SizeOfData;
    }

    [DllImport("dwmapi.dll")]
    static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGINS m);

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    [DllImport("user32.dll")]
    static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WCA data);

    const int WCA_ACCENT_POLICY = 19;
    const int ACCENT_ENABLE_BLURBEHIND = 3;
    const int ACCENT_ENABLE_ACRYLICBLURBEHIND = 4;
    const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    const int DWMWCP_ROUND = 2;
    const int DWMWCP_DONOTROUND = 1;

    /// <summary>给窗口开亚克力模糊；tint 形如 0xAABBGGRR。</summary>
    public static bool ApplyAcrylic(IntPtr hwnd, int tint, int accentState)
    {
        if (hwnd == IntPtr.Zero) return false;
        try
        {
            MARGINS m = new MARGINS();
            m.Left = -1;
            m.Right = -1;
            m.Top = -1;
            m.Bottom = -1;
            DwmExtendFrameIntoClientArea(hwnd, ref m);

            AccentPolicy pol = new AccentPolicy();
            pol.AccentState = accentState;
            pol.AccentFlags = 0;
            pol.GradientColor = tint;
            pol.AnimationId = 0;

            int size = Marshal.SizeOf(typeof(AccentPolicy));
            IntPtr ptr = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(pol, ptr, false);
                WCA wca = new WCA();
                wca.Attribute = WCA_ACCENT_POLICY;
                wca.Data = ptr;
                wca.SizeOfData = size;
                int hr = SetWindowCompositionAttribute(hwnd, ref wca);
                return hr != 0;
            }
            finally { Marshal.FreeHGlobal(ptr); }
        }
        catch (Exception ex) { Log.Write("glass acrylic fail " + ex.Message); return false; }
    }

    /// <summary>关掉 DWM 统一圆角：面板自己只有左侧两角是圆的（贴屏幕右边），
    /// 让系统再圆一次会在右缘露出背景细缝。</summary>
    public static void FlatCorners(IntPtr hwnd)
    {
        FlatCorners(hwnd, true);
    }

    /// <summary>v133-ghostframe: 隐藏窗口绝不能挂 DWMWCP_ROUND —— Win11 DWM 对隐藏 HWND 在 ROUND 状态下仍会合成
    /// 一圈 1.5px 圆角窗口边框（客户区透明，用户看到「透明空框」）。隐藏/关闭后必须写 DWMWCP_DONOTROUND(1)。</summary>
    public static int CornerPreference(bool round) { return round ? DWMWCP_ROUND : DWMWCP_DONOTROUND; }

    public static bool FlatCorners(IntPtr hwnd, bool round)
    {
        if (hwnd == IntPtr.Zero) return false;
        try
        {
            int pref = CornerPreference(round);
            int hr = DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref pref, sizeof(int));
            return hr == 0;
        }
        catch (Exception __ex) { Log.Swallow(__ex); return false; }
    }

    [DllImport("dwmapi.dll")]
    static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out int value, int size);

    public static int GetCornerPreference(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return -1;
        try
        {
            int pref;
            int hr = DwmGetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, out pref, sizeof(int));
            return hr == 0 ? pref : -1;
        }
        catch (Exception) { return -1; }
    }

    /// <summary>窗口出现后调用：先试亚克力，失败退回普通模糊，再失败就纯深色底。</summary>
    /// <summary>亚克力是否真的生效。生效时不要再跑旧的自绘模糊底，否则会盖掉渐变底。</summary>
    public static bool Active;

    public static void Setup(Window w, int tint)
    {
        if (w == null) return;
        try
        {
            IntPtr hwnd = new WindowInteropHelper(w).Handle;
            if (hwnd == IntPtr.Zero) return;
            bool ok = ApplyAcrylic(hwnd, tint, ACCENT_ENABLE_ACRYLICBLURBEHIND);
            if (!ok) ok = ApplyAcrylic(hwnd, tint, ACCENT_ENABLE_BLURBEHIND);
            Active = ok;
            FlatCorners(hwnd, w.IsVisible);   // v133: 隐藏态不设 ROUND
            Log.Write("glass setup acrylic=" + ok + " hwnd=0x" + hwnd.ToInt64().ToString("X"));
        }
        catch (Exception ex) { Log.Write("glass setup fail " + ex.Message); }
    }
}
