using System;
using System.Diagnostics;
using System.Windows;

/// <summary>v149: 桌面 Shell 打开动作（原 DeskApp 静态方法），供装配壳与窗口/服务共用，避免反向依赖 DeskApp。</summary>
static class ShellOpen
{
    // v279b: 应用打开反馈（1A+2C）——打开真实项后由壳监听，图标原位细弧/柔光 +「正在打开…」
    public static event Action<FileItem, Process> ItemOpened;

    public static void OpenPath(string path)
    {
        Process __p;
        TryStartPath(path, out __p);
    }

    static bool TryStartPath(string path, out Process proc)
    {
        proc = null;
        try
        {
            proc = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            return true;
        }
        catch (Exception ex)
        {
            Log.Write("open " + path + " " + ex.Message);
        }
        return false;
    }

    public static void OpenItem(FileItem it)
    {
        if (it.Virtual != null)
        {
            try
            {
                Process.Start("explorer.exe", it.Virtual);
            }
            catch (Exception ex)
            {
                Log.Write("open virtual " + it.Virtual + " " + ex.Message);
            }
            return;
        }
        // v279b: 先发打开反馈，再启动 Shell（.lnk 走应用别名时 ShellExecute 可能阻塞数秒，反馈不等待）
        try
        {
            Action<FileItem, Process> h = ItemOpened;
            if (h != null) h(it, null);
        }
        catch (Exception ex) { Log.Write("open fx event " + ex.Message); }
        Process p;
        TryStartPath(it.Path, out p);
    }

    public static void ShowProperties(string path)
    {
        try
        {
            W.SHObjectProperties(IntPtr.Zero, 2, path, null);
        }
        catch (Exception ex)
        {
            Log.Write("props " + path + " " + ex.Message);
        }
    }

    public static void OpenWith(string path)
    {
        try
        {
            ProcessStartInfo psi = new ProcessStartInfo(path);
            psi.UseShellExecute = true;
            psi.Verb = "openas";
            Process.Start(psi);
            return;
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        try
        {
            Process.Start(new ProcessStartInfo("rundll32.exe", "shell32.dll,OpenAs_RunDLL \"" + path + "\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log.Write("openwith " + path + " " + ex.Message);
            MessageBox.Show("打开方式失败：" + ex.Message);
        }
    }

    public static void RevealPath(string path)
    {
        try
        {
            Process.Start("explorer.exe", "/select,\"" + path + "\"");
        }
        catch (Exception ex)
        {
            Log.Write("reveal " + ex.Message);
        }
    }
}
