// v1.1: HKCU Run 自启读写（L1）——向导与 DeskApp 共用，避免壳层之间直接互调。
// v292: 同时注册当前用户的登录计划任务（最高启动顺序 + Priority 4 高优先级），Run 键保留为兼容兜底；
//       --autostart 启动时在 DeskApp 里短暂提升进程优先级，15 秒后恢复 Normal。
using System;
using System.Diagnostics;
using System.IO;
using System.Security;
using System.Text;
using System.Windows;
using Microsoft.Win32;

static class Autostart
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string ValueName = "DeskDrawer";
    internal const string TaskName = "DeskDrawer";
    internal const string TaskArg = "--autostart";
    internal static bool LaunchFlag;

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

    // v292: 生成“当前用户登录时启动”的计划任务 XML（Priority 4 高于默认 7 = 更高 CPU 优先级）
    internal static string BuildTaskXml(string exePath, string userId)
    {
        string exe = SecurityElement.Escape(exePath ?? "");
        string user = SecurityElement.Escape(userId ?? "");
        string arg = SecurityElement.Escape(TaskArg);
        StringBuilder sb = new StringBuilder();
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n");
        sb.Append("<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n");
        sb.Append("  <RegistrationInfo><Description>DeskDrawer 用户登录自启（高优先级）</Description></RegistrationInfo>\r\n");
        sb.Append("  <Triggers>\r\n    <LogonTrigger>\r\n      <Enabled>true</Enabled>\r\n      <UserId>").Append(user).Append("</UserId>\r\n    </LogonTrigger>\r\n  </Triggers>\r\n");
        sb.Append("  <Principals>\r\n    <Principal id=\"Author\">\r\n      <UserId>").Append(user).Append("</UserId>\r\n      <LogonType>InteractiveToken</LogonType>\r\n      <RunLevel>LeastPrivilege</RunLevel>\r\n    </Principal>\r\n  </Principals>\r\n");
        sb.Append("  <Settings>\r\n    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n    <AllowHardTerminate>true</AllowHardTerminate>\r\n    <StartWhenAvailable>true</StartWhenAvailable>\r\n    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>\r\n    <IdleSettings><StopOnIdleEnd>false</StopOnIdleEnd><RestartOnIdle>false</RestartOnIdle></IdleSettings>\r\n    <AllowStartOnDemand>true</AllowStartOnDemand>\r\n    <Enabled>true</Enabled>\r\n    <Hidden>false</Hidden>\r\n    <RunOnlyIfIdle>false</RunOnlyIfIdle>\r\n    <WakeToRun>false</WakeToRun>\r\n    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>\r\n    <Priority>4</Priority>\r\n  </Settings>\r\n");
        sb.Append("  <Actions Context=\"Author\">\r\n    <Exec>\r\n      <Command>").Append(exe).Append("</Command>\r\n      <Arguments>").Append(arg).Append("</Arguments>\r\n    </Exec>\r\n  </Actions>\r\n");
        sb.Append("</Task>\r\n");
        return sb.ToString();
    }

    static int RunSchTasks(string arguments, out string output)
    {
        output = "";
        try
        {
            ProcessStartInfo psi = new ProcessStartInfo("schtasks.exe", arguments);
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            using (Process p = Process.Start(psi))
            {
                if (p == null) return -1;
                string so = p.StandardOutput.ReadToEnd();
                string se = p.StandardError.ReadToEnd();
                if (!p.WaitForExit(8000))
                {
                    try { p.Kill(); } catch (Exception __ex) { Log.Swallow(__ex); }
                    output = "timeout";
                    return -2;
                }
                output = ((so ?? "") + " " + (se ?? "")).Trim();
                if (output.Length > 300) output = output.Substring(0, 300);
                return p.ExitCode;
            }
        }
        catch (Exception ex) { output = ex.Message; return -1; }
    }

    // v292: 注册/删除当前用户登录计划任务；失败只记日志，Run 键仍可兜底
    internal static bool SyncLogonTask(bool on, string exePath, out string detail)
    {
        detail = "";
        try
        {
            if (on)
            {
                string user = Environment.UserDomainName + "\\" + Environment.UserName;
                string xml = BuildTaskXml(exePath, user);
                string dir = Settings.Dir;
                try { Directory.CreateDirectory(dir); } catch (Exception __ex) { Log.Swallow(__ex); }
                string path = Path.Combine(dir, "autostart-task.xml");
                File.WriteAllText(path, xml, Encoding.Unicode);
                string outp;
                int rc = RunSchTasks("/Create /TN \"" + TaskName + "\" /XML \"" + path + "\" /F", out outp);
                try { File.Delete(path); } catch (Exception __ex) { Log.Swallow(__ex); }
                detail = "rc=" + rc + " " + outp;
                return rc == 0;
            }
            else
            {
                string outp;
                int rc = RunSchTasks("/Delete /TN \"" + TaskName + "\" /F", out outp);
                detail = "rc=" + rc + " " + outp;
                // 任务不存在时删除会返回非 0：off 视为成功
                return true;
            }
        }
        catch (Exception ex)
        {
            detail = ex.GetType().Name + " " + ex.Message;
            return false;
        }
    }

    public static void Set(bool on)
    {
        try
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                if (k != null)
                {
                    if (on) k.SetValue(ValueName, "\"" + ExePath() + "\"");
                    else k.DeleteValue(ValueName, false);
                }
            }
        }
        catch (Exception ex)
        {
            Log.Write("autostart run fail " + ex.Message);
        }
        string taskDetail;
        bool taskOk = SyncLogonTask(on, ExePath(), out taskDetail);
        Log.Write("autostart " + (on ? "on" : "off") + " run=ok task=" + (taskOk ? "ok" : "fail")
            + (taskOk ? "" : " " + taskDetail));
    }
}
