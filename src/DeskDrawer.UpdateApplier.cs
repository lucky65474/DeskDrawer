// v288-update: helper mode (--apply-update) that waits for the app to exit,
// verifies the installer, runs the Inno Setup silent upgrade and restarts the app.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

static class UpdateApplier
{
    public const string Flag = "--apply-update";

    public static int IndexOfFlag(string[] args)
    {
        if (args == null) return -1;
        for (int i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], Flag, StringComparison.OrdinalIgnoreCase)) return i;
        }
        return -1;
    }

    public static string QuoteArg(string arg)
    {
        if (arg == null) arg = "";
        StringBuilder sb = new StringBuilder();
        sb.Append('"');
        int backslashes = 0;
        for (int i = 0; i < arg.Length; i++)
        {
            char c = arg[i];
            if (c == '\\')
            {
                backslashes++;
            }
            else if (c == '"')
            {
                sb.Append('\\', backslashes * 2 + 1);
                sb.Append('"');
                backslashes = 0;
            }
            else
            {
                if (backslashes > 0) { sb.Append('\\', backslashes); backslashes = 0; }
                sb.Append(c);
            }
        }
        if (backslashes > 0) sb.Append('\\', backslashes * 2);
        sb.Append('"');
        return sb.ToString();
    }

    public static string BuildApplyArguments(string setup, string sha, string version, string installDir, int parentPid)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append(Flag);
        sb.Append(' ').Append(QuoteArg(setup));
        sb.Append(' ').Append(QuoteArg(sha));
        sb.Append(' ').Append(QuoteArg(version));
        sb.Append(' ').Append(QuoteArg(installDir));
        sb.Append(' ').Append(parentPid.ToString(CultureInfo.InvariantCulture));
        return sb.ToString();
    }

    static string CleanReason(string s)
    {
        if (string.IsNullOrEmpty(s)) return "未知错误";
        return s.Replace("\r", " ").Replace("\n", " ").Trim();
    }

    static void WriteResult(string updateDir, bool ok, string message)
    {
        try
        {
            if (string.IsNullOrEmpty(updateDir)) updateDir = Path.Combine(AppPaths.LocalDir, "update");
            Directory.CreateDirectory(updateDir);
            string text = ok ? "OK\n" + CleanReason(message) + "\n" : "FAIL\n" + CleanReason(message) + "\n";
            File.WriteAllText(Path.Combine(updateDir, "last-result.txt"), text, new UTF8Encoding(false));
        }
        catch (Exception ex) { Log.Write("update apply result write fail " + ex.Message); }
    }

    static int Fail(string updateDir, string reason)
    {
        string r = CleanReason(reason);
        Log.Write("update apply fail " + r);
        WriteResult(updateDir, false, r);
        return 1;
    }

    static bool CopyRetry(string src, string dst, int attempts)
    {
        for (int i = 0; i < attempts; i++)
        {
            try { File.Copy(src, dst, true); return true; }
            catch (Exception)
            {
                try { Thread.Sleep(250); } catch (Exception) { }
            }
        }
        return false;
    }

    static int FailWithRecover(string updateDir, string installedExe, string backupExe, string reason)
    {
        string r = CleanReason(reason);
        try
        {
            if (!string.IsNullOrEmpty(backupExe) && File.Exists(backupExe) && !string.IsNullOrEmpty(installedExe))
            {
                bool restored = CopyRetry(backupExe, installedExe, 6);
                Log.Write(restored ? "update apply restore ok" : "update apply restore fail");
            }
        }
        catch (Exception ex) { Log.Write("update apply restore fail " + ex.GetType().Name + ": " + ex.Message); }
        return Fail(updateDir, r);
    }

    static void WaitParentExit(int pid)
    {
        if (pid <= 0) return;
        Process p = null;
        try { p = Process.GetProcessById(pid); }
        catch (Exception) { return; }
        if (p == null) return;
        try
        {
            if (p.Id == Process.GetCurrentProcess().Id) return;
            bool exited = p.WaitForExit(30000);
            if (!exited) Log.Write("update apply parent wait timeout pid=" + pid.ToString(CultureInfo.InvariantCulture));
        }
        catch (Exception ex) { Log.Write("update apply parent wait fail " + ex.GetType().Name); }
        finally { try { p.Dispose(); } catch (Exception) { } }
    }

    static void WaitExeFree(string exe, int timeoutMs)
    {
        Stopwatch sw = Stopwatch.StartNew();
        while (true)
        {
            try
            {
                using (FileStream fs = new FileStream(exe, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    return;
                }
            }
            catch (Exception)
            {
                if (sw.ElapsedMilliseconds >= timeoutMs)
                {
                    Log.Write("update apply exe wait timeout ms=" + timeoutMs.ToString(CultureInfo.InvariantCulture));
                    return;
                }
                try { Thread.Sleep(150); } catch (Exception) { }
            }
        }
    }

    static string BuildTasks()
    {
        List<string> tasks = new List<string>();
        try
        {
            string desktop = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "DeskDrawer.lnk");
            if (File.Exists(desktop)) tasks.Add("desktopicon");
        }
        catch (Exception) { }
        try
        {
            string startup = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "DeskDrawer.lnk");
            if (File.Exists(startup)) tasks.Add("startup");
        }
        catch (Exception) { }
        return string.Join(",", tasks.ToArray());
    }

    public static int Run(string[] args)
    {
        int idx = IndexOfFlag(args);
        if (idx < 0 || args == null || args.Length < idx + 6)
        {
            Log.Write("update apply fail missing arguments");
            WriteResult(null, false, "参数不完整");
            return 1;
        }
        string setupPath = args[idx + 1] ?? "";
        string sha = (args[idx + 2] ?? "").Trim();
        string targetVersion = (args[idx + 3] ?? "").Trim();
        string installDir = args[idx + 4] ?? "";
        int parentPid = 0;
        int.TryParse(args[idx + 5], NumberStyles.Integer, CultureInfo.InvariantCulture, out parentPid);
        string updateDir = null;
        try
        {
            if (setupPath.Length > 0) updateDir = Path.GetDirectoryName(Path.GetFullPath(setupPath));
        }
        catch (Exception) { }
        if (string.IsNullOrEmpty(updateDir)) updateDir = Path.Combine(AppPaths.LocalDir, "update");
        string installedExe = null;
        string backupExe = null;
        try
        {
            Log.Write("update apply start setup=" + setupPath + " version=" + targetVersion + " dir=" + installDir + " parent=" + parentPid.ToString(CultureInfo.InvariantCulture));
            if (setupPath.Length == 0 || !File.Exists(setupPath)) return Fail(updateDir, "未找到更新安装包");
            string fullSetup = Path.GetFullPath(setupPath);
            updateDir = Path.GetDirectoryName(fullSetup);
            string actual = UpdateUtil.Sha256Hex(fullSetup);
            if (!string.Equals(actual, sha, StringComparison.OrdinalIgnoreCase))
                return Fail(updateDir, "安装包 SHA-256 校验失败");
            if (installDir.Length == 0 || !Directory.Exists(installDir))
                return Fail(updateDir, "安装目录不存在");
            installDir = Path.GetFullPath(installDir);
            installedExe = Path.Combine(installDir, "DeskDrawer.exe");
            if (!File.Exists(installedExe))
                return Fail(updateDir, "安装目录中没有 DeskDrawer.exe");
            if (UpdateUtil.ParseVersionParts(targetVersion) == null)
                return Fail(updateDir, "目标版本号无效");
            WaitParentExit(parentPid);
            WaitExeFree(installedExe, 10000);
            backupExe = Path.Combine(updateDir, "backup", "DeskDrawer.exe.prev");
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(backupExe));
                File.Copy(installedExe, backupExe, true);
            }
            catch (Exception ex)
            {
                Log.Write("update apply backup fail " + ex.GetType().Name + ": " + ex.Message);
                return Fail(updateDir, "备份旧版本失败");
            }
            string tasks = BuildTasks();
            string logPath = Path.Combine(updateDir, "apply-setup.log");
            string setupArgs = "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /NOCLOSEAPPLICATIONS /NORESTARTAPPLICATIONS"
                + " /DIR=" + QuoteArg(installDir)
                + " /TASKS=" + QuoteArg(tasks)
                + " /LOG=" + QuoteArg(logPath);
            Log.Write("update apply run setup=" + fullSetup + " args=" + setupArgs);
            int exitCode = -1;
            bool exited = false;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(fullSetup, setupArgs);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.WorkingDirectory = updateDir;
                using (Process p = Process.Start(psi))
                {
                    if (p == null) return FailWithRecover(updateDir, installedExe, backupExe, "无法启动安装程序");
                    exited = p.WaitForExit(240000);
                    if (!exited)
                    {
                        try { p.Kill(); } catch (Exception) { }
                        Log.Write("update apply setup timeout pid=" + p.Id.ToString(CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        exitCode = p.ExitCode;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Write("update apply setup fail " + ex.GetType().Name + ": " + ex.Message);
                return FailWithRecover(updateDir, installedExe, backupExe, "无法运行安装程序");
            }
            if (exited) Log.Write("update apply setup exit=" + exitCode.ToString(CultureInfo.InvariantCulture));
            string installedVer = File.Exists(installedExe) ? UpdateUtil.FileVersionOf(installedExe) : null;
            bool ok = exited && exitCode == 0 && File.Exists(installedExe)
                && UpdateUtil.CompareVersions(installedVer, targetVersion) >= 0;
            if (!ok)
            {
                string reason;
                if (!exited) reason = "安装超时";
                else if (exitCode != 0) reason = "安装程序退出码 " + exitCode.ToString(CultureInfo.InvariantCulture);
                else if (!File.Exists(installedExe)) reason = "安装后未找到主程序";
                else reason = "安装版本校验失败 (" + (installedVer ?? "unknown") + ")";
                return FailWithRecover(updateDir, installedExe, backupExe, reason);
            }
            WriteResult(updateDir, true, targetVersion);
            try { File.Delete(fullSetup); }
            catch (Exception ex) { Log.Write("update apply cleanup setup fail " + ex.Message); }
            Log.Write("update apply ok version=" + installedVer + " dir=" + installDir + " backup=" + backupExe);
            try
            {
                ProcessStartInfo rpsi = new ProcessStartInfo(installedExe);
                rpsi.UseShellExecute = true;
                rpsi.WorkingDirectory = installDir;
                Process.Start(rpsi);
            }
            catch (Exception ex) { Log.Write("update apply restart fail " + ex.GetType().Name + ": " + ex.Message); }
            return 0;
        }
        catch (Exception ex)
        {
            Log.Write("update apply fail exception " + ex.GetType().Name + ": " + ex.Message);
            try { WriteResult(updateDir, false, "更新异常"); } catch (Exception) { }
            return 1;
        }
    }
}
