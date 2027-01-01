using System;
using System.IO;

/// <summary>
/// v146 架构解耦：全局数据目录（原 Settings.Dir / Core.AppDataDir / Core.AppLocalDir 的路径逻辑）。
/// 放在最底层：Log / Settings / Tags / CanvasSystem 都只向下依赖它，Log 不再引用 Settings。
/// </summary>
static class AppPaths
{
    public static string Dir
    {
        get
        {
            string ov = Environment.GetEnvironmentVariable("DESKDRAWER_DATA_DIR");
            if (!string.IsNullOrEmpty(ov)) return ov;
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DeskDrawer");
        }
    }

    public static string LocalDir
    {
        get
        {
            string ov = Environment.GetEnvironmentVariable("DESKDRAWER_DATA_DIR");
            if (!string.IsNullOrEmpty(ov)) return ov;
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DeskDrawer");
        }
    }
}
