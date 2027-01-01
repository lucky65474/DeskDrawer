using System;
using System.IO;
using System.Windows;
using System.Windows.Interop;

/// <summary>v1.1.0: 收纳夹位置变更（设置中心入口 + 新手向导 Finish 共用）。
/// 选新目录 → 后台迁移/合并 → 全部成功后才写 settings.ini 并切换_当前收纳目录；取消/失败回滚且不改设置。</summary>
partial class DrawerWindow
{
    bool _shelfMigrating;

    internal static string ShelfPathNorm(string p)
    {
        if (string.IsNullOrWhiteSpace(p)) return "";
        try
        {
            string full = Path.GetFullPath(p);
            if (full.Length > 3) full = full.TrimEnd('\\', '/');
            return full;
        }
        catch { return p.Trim().TrimEnd('\\', '/'); }
    }

    internal static bool ShelfPathEqual(string a, string b)
    {
        string na = ShelfPathNorm(a);
        string nb = ShelfPathNorm(b);
        if (na.Length == 0 || nb.Length == 0) return na.Length == nb.Length;
        return string.Equals(na, nb, StringComparison.OrdinalIgnoreCase);
    }

    static bool ShelfIsUnder(string path, string root)
    {
        string nr = ShelfPathNorm(root);
        if (nr.Length == 0) return false;
        string np = ShelfPathNorm(path);
        if (np.Length == 0) return false;
        string prefix = nr.TrimEnd('\\') + "\\";
        return np.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    internal void ChangeShelfLocationInteractive()
    {
        if (_app == null || _app.S == null) return;
        if (_shelfMigrating || JobRunning())
        {
            ShowToast("先等当前任务结束再更换收纳夹位置", 2600);
            return;
        }
        string oldPath = _app.S.ShelfPath ?? "";
        string chosen = null;
        _suppressDeactivate = true;
        try { chosen = W.PickFolder(new WindowInteropHelper(this).Handle, "选择新的收纳夹位置", oldPath); }
        catch (Exception ex) { Log.Swallow(ex); chosen = null; }
        finally { _suppressDeactivate = false; }

        if (string.IsNullOrEmpty(chosen))
        {
            try { Grace(1200); } catch (Exception ex) { Log.Swallow(ex); }
            return;
        }
        try { Grace(1500); } catch (Exception ex) { Log.Swallow(ex); }
        if (ShelfPathEqual(oldPath, chosen))
        {
            ShowToast("收纳夹位置没有变化", 2200);
            return;
        }
        StartShelfMigration(chosen, false, false, false);
    }

    internal void StartShelfMigration(string newPath, bool fromOnboarding, bool completeOnboarding, bool applyAutostart)
    {
        if (_app == null || _app.S == null) return;
        if (string.IsNullOrWhiteSpace(newPath)) return;
        string oldPath = _app.S.ShelfPath ?? "";
        if (ShelfPathEqual(oldPath, newPath)) return;
        if (_shelfMigrating || JobRunning())
        {
            ShowToast("正在忙，稍后再更换收纳夹位置", 2600);
            return;
        }
        _shelfMigrating = true;
        string oldForLog = oldPath;
        string newForLog = newPath;
        Log.Write("shelf migrate request old=" + oldForLog + " new=" + newForLog + " from=" + (fromOnboarding ? "onboarding" : "settings"));
        try
        {
            RunJob("正在迁移收纳夹…", "shelfmigrate", delegate
            {
                int moved = 0;
                int renamed = 0;
                string error = null;
                bool rolledBack = false;
                bool ok = false;
                try
                {
                    ok = ShelfMigrator.Migrate(oldForLog, newForLog, delegate(int done, int total, string name)
                    {
                        string msg = "正在迁移收纳夹 " + done + "/" + total;
                        if (!string.IsNullOrEmpty(name)) msg += " · " + name;
                        double pct = total > 0 ? (100.0 * done / total) : 0;
                        PostProgress(msg, pct);
                    }, delegate { return _progCancelReq; }, out moved, out renamed, out error, out rolledBack);
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                    ok = false;
                    Log.Swallow(ex);
                }

                if (ok)
                {
                    Dispatcher.Invoke(new Action(delegate { ApplyShelfPathAfterMigration(newForLog, moved, renamed); }));
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        string msg = (moved > 0 || renamed > 0)
                            ? ("已迁移收纳夹 · " + moved + " 个文件" + (renamed > 0 ? " · 重名自动改名 " + renamed + " 项" : ""))
                            : "已切换收纳夹位置";
                        ShowToast(msg, 3600);
                        if (completeOnboarding)
                        {
                            try { OnboardingFinalize(applyAutostart); } catch (Exception __ex) { Log.Swallow(__ex); }
                        }
                    }));
                }
                else
                {
                    string title = error == "已取消" ? "已取消迁移" : "收纳夹迁移失败";
                    string text;
                    if (error == "已取消")
                    {
                        text = rolledBack ? "已取消，原有文件保持不变。" : "已取消，但部分文件未能回滚；请检查旧、新两个文件夹。";
                    }
                    else
                    {
                        text = (string.IsNullOrEmpty(error) ? "未知错误" : error)
                            + (rolledBack ? "\n\n已回滚，原有文件保持不变。" : "\n\n回滚未完全成功，请检查旧、新两个文件夹。");
                    }
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        _shelfMigrating = false;
                        ShowWarn(title, text);
                    }));
                }
            });
        }
        catch (Exception ex)
        {
            _shelfMigrating = false;
            Log.Swallow(ex);
            ShowWarn("收纳夹迁移失败", ex.Message);
        }
    }

    void ApplyShelfPathAfterMigration(string newPath, int moved, int renamed)
    {
        if (_app == null || _app.S == null)
        {
            _shelfMigrating = false;
            return;
        }
        string oldPath = _app.S.ShelfPath ?? "";
        string newFull = ShelfPathNorm(newPath);
        string curDir = _shelfDir;
        if (!string.IsNullOrEmpty(curDir) && !ShelfPathEqual(curDir, oldPath) && ShelfIsUnder(curDir, oldPath))
        {
            string oldFull = ShelfPathNorm(oldPath);
            string rel = curDir.Substring(oldFull.Length).TrimStart('\\', '/');
            string mapped = string.IsNullOrEmpty(rel) ? newFull : Path.Combine(newFull, rel);
            _shelfDir = Directory.Exists(mapped) ? mapped : newFull;
        }
        else if (string.IsNullOrEmpty(curDir) || ShelfPathEqual(curDir, oldPath) || !Directory.Exists(curDir))
        {
            _shelfDir = newFull;
        }

        _app.S.ShelfPath = newFull;
        _app.S.MovedShelf = true;
        _app.S.Save();
        try { WatchCtl.ReplaceShelfWatch(newFull); } catch (Exception ex) { Log.Swallow(ex); }
        try { _app.ReplaceShelfWatcher(); } catch (Exception ex) { Log.Swallow(ex); }
        _shelfMigrating = false;
        Log.Write("shelf migrate switch old=" + oldPath + " new=" + newFull + " moved=" + moved + " renamed=" + renamed + " tab=" + _tab + " dir=" + _shelfDir);
        try { Refresh(); } catch (Exception ex) { Log.Swallow(ex); }
        try { Grace(1600); } catch (Exception ex) { Log.Swallow(ex); }
    }
}
