// v1.1: HKCU Run 自启读写（L1）——向导与 DeskApp 共用，避免壳层之间直接互调。
using System;
using System.Windows;
using Microsoft.Win32;
using System.Diagnostics;

static class Autostart
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string ValueName = "DeskDrawer";

    static string ExePath()
    {
        try { return Process.GetCurrentProcess().MainModule.FileName; }
        catch { return Application.ResourceAssembly.Location; }
    }

    public static bool IsEnabled()
    {
        try
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey))
            {
                return k != null && k.GetValue(ValueName) != null;
            }
        }
        catch { return false; }
    }

    public static void Set(bool on)
    {
        try
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                if (k == null) return;
                if (on) k.SetValue(ValueName, "\"" + ExePath() + "\"");
                else k.DeleteValue(ValueName, false);
            }
        }
        catch (Exception ex)
        {
            Log.Write("autostart " + ex.Message);
        }
    }
}
