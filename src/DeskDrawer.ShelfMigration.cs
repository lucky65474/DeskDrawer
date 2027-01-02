using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Interop;

/// <summary>1.2.0: 收纳盒位置变更（设置中心入口 + 新手向导 Finish 共用）。
/// 收纳盒固定在所选父文件夹下的 DeskDrawer收纳盒；旧用户迁移前可逐项勾选要搬运的内容。
/// 后台迁移/合并 → 全部成功后才写 settings.ini 并切换当前收纳目录；取消/失败回滚且不改设置。</summary>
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
            ShowToast("先等当前任务结束再更换收纳盒位置", 2600);
            return;
        }
        string oldPath = _app.S.ShelfPath ?? "";
        string startAt = ShelfNaming.ParentOf(oldPath);
        string chosen = null;
        _suppressDeactivate = true;
        try { chosen = W.PickFolder(new WindowInteropHelper(this).Handle, "选择放置收纳盒的父文件夹", startAt); }
        catch (Exception ex) { Log.Swallow(ex); chosen = null; }
        finally { _suppressDeactivate = false; }

        if (string.IsNullOrEmpty(chosen))
        {
            try { Grace(1200); } catch (Exception ex) { Log.Swallow(ex); }
            return;
        }
        try { Grace(1500); } catch (Exception ex) { Log.Swallow(ex); }
        string newPath = ShelfNaming.Combine(chosen);
        if (string.IsNullOrEmpty(newPath)) return;
        if (ShelfPathEqual(oldPath, newPath))
        {
            ShowToast("收纳盒位置没有变化", 2200);
            return;
        }
        StartShelfMigration(newPath, false, false, false);
    }

    /// <summary>弹勾选清单；true=继续（names 为选中项，null 表示没有可选项直接切换），false=用户选了「暂不迁移」。</summary>
    bool ConfirmShelfMove(string oldPath, string newPath, out List<string> names)
    {
        names = null;
        string oldNorm = ShelfPathNorm(oldPath);
        string newNorm = ShelfPathNorm(newPath);
        bool broad = ShelfMovePlan.IsBroadLocation(oldNorm);
        List<ShelfMoveEntry> entries = ShelfMovePlan.Scan(oldNorm, newNorm, out broad);
        if (entries.Count == 0)
        {
            names = new List<string>();
            return true;
        }
        string hint = broad
            ? ""
            : ("收纳盒会固定在新位置的「" + ShelfNaming.FixedName + "」；未勾选的内容留在原位置，新收纳盒里看不到。");
        ShelfMoveWindow win = new ShelfMoveWindow(oldNorm, newNorm, entries, broad, hint);
        bool? ok = null;
        try { ok = win.ShowDialog(); } catch (Exception ex) { Log.Swallow(ex); ok = null; }
        if ((ok == true || win.Confirmed) && !win.Dismissed)
        {
            names = win.SelectedNames;
            Log.Write("shelf move dialog ok old=" + oldNorm + " new=" + newNorm + " picked=" + names.Count + "/" + entries.Count + " broad=" + broad);
            return true;
        }
        Log.Write("shelf move dialog dismissed old=" + oldNorm + " new=" + newNorm + " broad=" + broad);
        return false;
    }

    void MarkShelfOffer(string oldPath)
    {
        if (_app == null || _app.S == null) return;
        _app.S.ShelfOfferFor = ShelfPathNorm(oldPath);
        _app.S.Save();
    }

    /// <summary>启动后为旧用户提供一次性收纳盒迁移提示（可在设置中心再次发起）。</summary>
    internal void TryOfferShelfMigration()
    {
        try
        {
            if (_app == null || _app.S == null) return;
            if (OpenPromptsSuppressed()) return;
            if (Environment.GetEnvironmentVariable("DESKDRAWER_NO_SHELF_OFFER") == "1") return;
            Settings s = _app.S;
            if (!s.OnboardingDone) return;
            string old = ShelfPathNorm(s.ShelfPath ?? "");
            if (old.Length == 0) return;
            if (ShelfMovePlan.IsFixedShelfPath(old)) return;
            if (string.Equals(ShelfPathNorm(s.ShelfOfferFor ?? ""), old, StringComparison.OrdinalIgnoreCase)) return;
            if (_shelfMigrating || JobRunning()) return;
            string newPath;
            string qaParent = Environment.GetEnvironmentVariable("DESKDRAWER_QA_SHELF_PARENT");
            if (!string.IsNullOrEmpty(qaParent))
                newPath = ShelfNaming.Combine(qaParent);
            else if (ShelfMovePlan.IsBroadLocation(old))
                newPath = ShelfNaming.Combine(old);
            else
                newPath = ShelfNaming.Combine(ShelfNaming.ParentOf(old));
            if (string.IsNullOrEmpty(newPath) || ShelfPathEqual(old, newPath))
            {
                MarkShelfOffer(old);
                return;
            }
            Log.Write("shelf offer old=" + old + " new=" + newPath);
            Dispatcher.BeginInvoke(new Action(delegate
            {
                try
                {
                    if (_shelfMigrating || JobRunning()) return;
                    List<string> names = null;
                    if (!ConfirmShelfMove(old, newPath, out names))
                    {
                        MarkShelfOffer(old);
                        return;
                    }
                    bool broadDummy = false;
                    if (names != null && names.Count == 0 && Directory.Exists(old) && ShelfMovePlan.Scan(old, newPath, out broadDummy).Count > 0)
                    {
                        MarkShelfOffer(old);
                        return;
                    }
                    MarkShelfOffer(old);
                    StartShelfMigration(newPath, false, false, false, names);
                }
                catch (Exception __ex) { Log.Swallow(__ex); }
            }), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

    internal void StartShelfMigration(string newPath, bool fromOnboarding, bool completeOnboarding, bool applyAutostart)
    {
        StartShelfMigration(newPath, fromOnboarding, completeOnboarding, applyAutostart, null);
    }

    internal void StartShelfMigration(string newPath, bool fromOnboarding, bool completeOnboarding, bool applyAutostart, List<string> pickedNames)
    {
        if (_app == null || _app.S == null) return;
        if (string.IsNullOrWhiteSpace(newPath)) return;
        string oldPath = _app.S.ShelfPath ?? "";
        if (ShelfPathEqual(oldPath, newPath))
        {
            if (fromOnboarding && completeOnboarding) OnboardingFinalize(applyAutostart);
            return;
        }
        if (_shelfMigrating || JobRunning())
        {
            ShowToast("正在忙，稍后再更换收纳盒位置", 2600);
            return;
        }
        List<string> onlyNames = pickedNames;
        if (onlyNames == null)
        {
            List<string> chosen;
            if (!ConfirmShelfMove(oldPath, newPath, out chosen))
            {
                MarkShelfOffer(oldPath);
                if (fromOnboarding && completeOnboarding) OnboardingFinalize(applyAutostart);
                return;
            }
            bool broadInfo = false;
            bool hasItems = Directory.Exists(ShelfPathNorm(oldPath)) && ShelfMovePlan.Scan(oldPath, newPath, out broadInfo).Count > 0;
            if (hasItems && (chosen == null || chosen.Count == 0))
            {
                MarkShelfOffer(oldPath);
                if (fromOnboarding && completeOnboarding) OnboardingFinalize(applyAutostart);
                return;
            }
            onlyNames = chosen != null && chosen.Count > 0 ? chosen : null;
        }
        _shelfMigrating = true;
        string oldForLog = oldPath;
        string newForLog = ShelfPathNorm(newPath);
        HashSet<string> filter = onlyNames == null ? null : new HashSet<string>(onlyNames, StringComparer.OrdinalIgnoreCase);
        int filterCount = filter == null ? -1 : filter.Count;
        Log.Write("shelf migrate request old=" + oldForLog + " new=" + newForLog + " from=" + (fromOnboarding ? "onboarding" : "settings") + " picked=" + filterCount);
        try
        {
            RunJob("正在迁移收纳盒…", "shelfmigrate", delegate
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
                        string msg = "正在迁移收纳盒 " + done + "/" + total;
                        if (!string.IsNullOrEmpty(name)) msg += " · " + name;
                        double pct = total > 0 ? (100.0 * done / total) : 0;
                        PostProgress(msg, pct);
                    }, delegate { return _progCancelReq; }, out moved, out renamed, out error, out rolledBack, filter);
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
                            ? ("已迁移收纳盒 · " + moved + " 个文件" + (renamed > 0 ? " · 重名自动改名 " + renamed + " 项" : ""))
                            : "已切换收纳盒位置";
                        ShowToast(msg, 3600);
                        if (completeOnboarding)
                        {
                            try { OnboardingFinalize(applyAutostart); } catch (Exception __ex) { Log.Swallow(__ex); }
                        }
                    }));
                }
                else
                {
                    string title = error == "已取消" ? "已取消迁移" : "收纳盒迁移失败";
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
            ShowWarn("收纳盒迁移失败", ex.Message);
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
        _app.S.ShelfOfferFor = "";
        _app.S.Save();
        try { WatchCtl.ReplaceShelfWatch(newFull); } catch (Exception ex) { Log.Swallow(ex); }
        try { _app.ReplaceShelfWatcher(); } catch (Exception ex) { Log.Swallow(ex); }
        _shelfMigrating = false;
        Log.Write("shelf migrate switch old=" + oldPath + " new=" + newFull + " moved=" + moved + " renamed=" + renamed + " tab=" + _tab + " dir=" + _shelfDir);
        try { Refresh(); } catch (Exception ex) { Log.Swallow(ex); }
        try { Grace(1600); } catch (Exception ex) { Log.Swallow(ex); }
    }
}
