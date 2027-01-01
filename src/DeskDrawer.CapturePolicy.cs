using System;
using System.Runtime.InteropServices;

/// <summary>
/// v111: 截图/录屏可见性策略（对应设置项 hideInCapture，默认 0 = 可见）。
/// 语义参考岛仔设置「在截图和录屏中隐藏岛仔」：桌面上照常显示，支持的截图和录屏工具会略过它。
///   · hideInCapture = false（默认）：整窗 WDA_NONE，外部截图/录屏可以拍到抽屉；
///     真玻璃抓屏时只在 Grab 的那一瞬间临时 WDA_EXCLUDEFROMCAPTURE 排除自己，抓完立刻恢复 WDA_NONE，
///     这样既不让真玻璃抓到自己（无自反馈/重影），也不影响任何外部截图/录屏。
///   · hideInCapture = true：整窗常驻 WDA_EXCLUDEFROMCAPTURE，支持的截图/录屏工具会略过抽屉。
/// </summary>
static class CapturePolicy
{
    public const uint WDA_NONE = 0;
    public const uint WDA_EXCLUDEFROMCAPTURE = 0x11;

    [DllImport("user32.dll")]
    static extern bool SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);

    /// <summary>给整个窗口设置稳态 WDA（真玻璃暂停/未运行时、或非玻璃材质都靠它）。</summary>
    public static bool ApplyWindow(IntPtr hwnd, bool hideInCapture)
    {
        if (hwnd == IntPtr.Zero) return false;
        try { return SetWindowDisplayAffinity(hwnd, SteadyAffinity(hideInCapture)); }
        catch (Exception ex) { Log.Write("capture affinity fail " + ex.Message); return false; }
    }

    /// <summary>稳态（不抓屏的瞬间）窗口的 WDA：隐藏模式常驻排除，可见模式为 NONE。</summary>
    public static uint SteadyAffinity(bool hideInCapture)
    {
        return hideInCapture ? WDA_EXCLUDEFROMCAPTURE : WDA_NONE;
    }

    /// <summary>真玻璃抓屏瞬间的 WDA：两种模式都要排除自己，防止抓到自己形成无限反馈/重影。</summary>
    public static uint CaptureMomentAffinity(bool hideInCapture)
    {
        return WDA_EXCLUDEFROMCAPTURE;
    }

    /// <summary>抓屏结束后的 WDA：隐藏模式保持排除，可见模式立刻恢复可见。</summary>
    public static uint AfterCaptureAffinity(bool hideInCapture)
    {
        return hideInCapture ? WDA_EXCLUDEFROMCAPTURE : WDA_NONE;
    }

    /// <summary>纯函数：外部截图/录屏能否拍到这个窗口（默认 hide=false → 可见）。</summary>
    public static bool VisibleToExternalCapture(bool hideInCapture)
    {
        return !hideInCapture;
    }

    /// <summary>纯函数：真玻璃每帧是否需要在 Grab 前后临时切换 WDA（仅可见模式需要）。</summary>
    public static bool NeedsPerFrameToggle(bool hideInCapture)
    {
        return !hideInCapture;
    }
}
