// v171-tabctl: 切页/数据加载/快捷转发（自 DrawerWindow.Part.Win.cs 迁出，L4 控制器）
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Threading;

sealed class TabDataController
{
    internal static int DataVersion;
    readonly ITabDataHost _h;
    internal TabDataController(ITabDataHost h) { _h = h; }

    static int _lastAllUser;
    static int _lastAllCommon;
    static string _allDeskPath;
    static List<FileItem> _allDeskItems;
    static int _allDeskStamp = -1;
    static string _deepShelfRoot;
    static List<FileItem> _deepShelfItems;
    static int _deepShelfStamp = -1;


    internal static List<FileItem> LoadAllCached(string desktopPath)
    {
        if (_allDeskItems != null && _allDeskStamp == DataVersion && string.Equals(_allDeskPath, desktopPath, StringComparison.OrdinalIgnoreCase))
            return _allDeskItems;
        List<FileItem> l = LoadAll(desktopPath);
        _allDeskPath = desktopPath; _allDeskItems = l; _allDeskStamp = DataVersion;
        return l;
    }

    internal static List<FileItem> LoadShelfDeepCached(string rootPath)
    {
        if (_deepShelfItems != null && _deepShelfStamp == DataVersion && string.Equals(_deepShelfRoot, rootPath, StringComparison.OrdinalIgnoreCase))
            return _deepShelfItems;
        List<FileItem> l = LoadShelfDeep(rootPath);
        _deepShelfRoot = rootPath; _deepShelfItems = l; _deepShelfStamp = DataVersion;
        return l;
    }

    // v251-perf: 目录扫描缓存（目录 mtime 校验 + 文件监听事件整表失效），避免每次刷新整目录重扫
    sealed class ScanEntry { public DateTime Stamp; public List<FileItem> Items; }
    static readonly Dictionary<string, ScanEntry> _scanCache = new Dictionary<string, ScanEntry>(StringComparer.OrdinalIgnoreCase);
    static readonly object _scanSync = new object();
    internal static void InvalidateScanCache()
    {
        lock (_scanSync) { _scanCache.Clear(); }
    }
    static string ScanKeyOf(string dir)
    {
        if (string.IsNullOrEmpty(dir)) return null;
        try { return Path.GetFullPath(dir).TrimEnd('\\', '/').ToLowerInvariant(); }
        catch { return dir; }
    }

    internal void SetTab(int index)
        {
            // v1.2.2: 用户切页清除定位强调（自动定位过程中的程序切页用 LocatePreserve 放行）
            if (index != _h.Tab && !_h.LocatePreserve) _h.ClearLocateOnTab();
            // v84g: 切页前先保住当前页位置（SaveScrollNow 依赖旧的 _tab）
            if (index != _h.Tab && _h.Scroll != null) _h.SaveScrollNow();
            _h.Tab = index;
            _h.SetZonePage(_h.Tab);
            _h.CanvasFilter = "";
            _h.CanvasFilterScope = "";
            if (_h.SearchScope != "all") { _h.SearchScope = "all"; _h.UpdateSearchScopeVisual(); }
            _h.StyleTab(_h.TabApps, index == 0);
            _h.StyleTab(_h.TabFiles, index == 1);
            _h.StyleTab(_h.TabShelf, index == 2);
            _h.MoveTabPill(index, true);
            if (_h.App != null && _h.App.S != null)
            {
                _h.ViewMode = _h.EffectiveViewMode();
                if (_h.ViewBtnTxt != null) _h.ViewBtnTxt.Text = _h.ViewBtnLabel();
            if (_h.ViewGlyph != null) _h.ViewGlyph.Text = _h.ViewGlyphCode();
                _h.ApplyWrapView(_h.ViewMode);
                // v84diag: tab 切换后视图来源留痕（诊断「切回应用页变单行」）
                Log.Write("tab=" + index + " view=" + _h.ViewMode
                          + " ini=" + _h.App.S.ViewMode0 + "/" + _h.App.S.ViewMode1 + "/" + _h.App.S.ViewMode2
                          + " shelf=" + _h.App.S.ViewForShelf(_h.ShelfDir));
            }
            _h.LastSig = null;
            _h.ScrollSaveBlockUntil = Environment.TickCount + 1500;   // v84f: 切页布局抖动期不写盘
            _h.MarkScrollRestore();
            Refresh(RebuildFx.Tab);
            // v122 (C1): 切页：新内容 0->1 120ms(延迟40) + 上移 8->0 180ms(延迟40) + 前 8 项错峰
            // v122 (C1): 切页过渡由 Rebuild(RebuildFx.Tab) -> PostRebuild -> PlayRebuildFx 统一播放
        }

    internal void BenchLoad(string dir)
        {
            try
            {
                _h.ShelfDir = dir;
                SetTab(2);
                Stopwatch sw = Stopwatch.StartNew();
                _h.Rebuild();
                _h.UpdateLayout();
                Log.Write("bench rebuild#1(cold) live=" + _h.WrapLiveCount + " ms=" + sw.ElapsedMilliseconds + " items=" + _h.Items.Count);
                string tmp = System.IO.Path.Combine(dir, "zz-bench-" + DateTime.Now.Ticks + ".txt");
                try { File.WriteAllText(tmp, "bench"); } catch (Exception __ex) { Log.Swallow(__ex); }
                _h.Items = LoadItems(dir);
                sw.Restart();
                _h.Rebuild();
                _h.UpdateLayout();
                Log.Write("bench rebuild#2(warm) live=" + _h.WrapLiveCount + " ms=" + sw.ElapsedMilliseconds);
                try { File.Delete(tmp); } catch (Exception __ex) { Log.Swallow(__ex); }
                _h.Items = LoadItems(dir);
                sw.Restart();
                _h.Rebuild();
                _h.UpdateLayout();
                Log.Write("bench rebuild#3(warm2) live=" + _h.WrapLiveCount + " ms=" + sw.ElapsedMilliseconds);
                // v70: 滚动复用——每滚一屏只 realize 边缘行
                double span = Math.Max(0.0, _h.WrapTotalHeight - 600.0);
                sw.Restart();
                for (int k = 1; k <= 5; k++)
                {
                    _h.Scroll.ScrollToVerticalOffset(span * k / 5.0);
                    _h.UpdateLayout();
                }
                _h.Scroll.ScrollToVerticalOffset(0);
                _h.UpdateLayout();
                Log.Write("bench scroll5x live=" + _h.WrapLiveCount + " ms=" + sw.ElapsedMilliseconds + " span=" + (int)span);
                sw.Restart();
                int total = 0;
                for (int i = 0; i < _h.Items.Count; i++)
                    if (_h.Items[i].IsDir) { try { total += Directory.GetFileSystemEntries(_h.Items[i].Path).Length; } catch (Exception __ex) { Log.Swallow(__ex); } }
                Log.Write("bench rawcount ms=" + sw.ElapsedMilliseconds + " dirs=" + total);
                sw.Restart();
                total = 0;
                for (int i = 0; i < _h.Items.Count; i++)
                    if (_h.Items[i].IsDir) total += Meta.DirCount(_h.Items[i].Path, _h.Items[i].Modified);
                Log.Write("bench cachedcount ms=" + sw.ElapsedMilliseconds + " dirs=" + total);
                sw.Restart();
                int nw = 0;
                for (int i = 0; i < _h.Items.Count; i++) if (_h.IsNewItem(_h.Items[i])) nw++;
                Log.Write("bench isnew ms=" + sw.ElapsedMilliseconds + " new=" + nw);
                sw.Restart();
                for (int i = 0; i < 3000; i++) { Ui.Br(LegacyHex.XE6141B26); Ui.Br(LegacyHex.X667FB4FF); Ui.Br(LegacyHex.X4ADE80); }
                Log.Write("bench brushes 9000 ms=" + sw.ElapsedMilliseconds);
                if (Environment.GetEnvironmentVariable("DESKDRAWER_BENCH_KEEP") == "1")
                {
                    Log.Write("bench keep open items=" + _h.Items.Count + " view=" + _h.ViewMode);
                    return;
                }
                _h.ShelfDir = _h.App.S.ShelfPath;
                SetTab(0);
                _h.CloseDrawer();
            }
            catch (Exception ex) { Log.Write("bench fail " + ex.Message); }
        }

    internal void Refresh()
        {
            Refresh(RebuildFx.None);
        }

    internal void Refresh(RebuildFx fx)
        {
            if (_h.RenamingKey != null || _h.RenameItem != null) { _h.RefreshPending = true; return; }
            _h.SyncClipState();
            _h.SizeCache.Clear();
            _h.SelSize = "";
            if (_h.Tab == 2)
            {
                if (string.IsNullOrEmpty(_h.ShelfDir)) _h.ShelfDir = _h.App.S.ShelfPath;
                if (!Directory.Exists(_h.ShelfDir)) _h.ShelfDir = _h.App.S.ShelfPath;
                _h.Items = LoadItems(_h.ShelfDir);
            }
            else { _h.Items = LoadAll(_h.DesktopPath); _allDeskPath = _h.DesktopPath; _allDeskItems = _h.Items; _allDeskStamp = DataVersion + 1; }
            DataVersion++;
            _h.MarkScrollRestore();
            _h.Rebuild(fx);
            if (_h.WbOpen) _h.RebuildWorkbench();
        }

    internal static List<FileItem> LoadAll(string desktopPath)
        {
            List<FileItem> list = new List<FileItem>();
            List<FileItem> userItems = LoadItems(desktopPath);
            list.AddRange(userItems);
            string common = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
            List<FileItem> commonItems = new List<FileItem>();
            if (!string.IsNullOrEmpty(common) && !string.Equals(common, desktopPath, StringComparison.OrdinalIgnoreCase))
            {
                commonItems = LoadItems(common);
                list.AddRange(commonItems);
            }
            if (userItems.Count != _lastAllUser || commonItems.Count != _lastAllCommon)
            {
                _lastAllUser = userItems.Count;
                _lastAllCommon = commonItems.Count;
                Log.Write("loadall user=" + userItems.Count + " common=" + commonItems.Count + " commonPath=" + common);
            }
            list.Add(FileItem.MakeVirtual("此电脑", "shell:::{20D04FE0-3AEA-1069-A2D8-08002B30309D}"));
            list.Add(FileItem.MakeVirtual("回收站", "shell:::{645FF040-5081-101B-9F08-00AA002F954E}"));
            list.Add(FileItem.MakeVirtual("控制面板", "shell:::{26EE0668-A00A-44D7-9371-BEB064C98683}"));
            return list.OrderBy(delegate(FileItem x) { return x.IsDir ? 0 : 1; })
                .ThenBy(delegate(FileItem x) { return x.Name.ToLowerInvariant(); })
                .ToList();
        }

    internal static List<FileItem> LoadShelfDeep(string dir)
        {
            List<FileItem> all = new List<FileItem>();
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return all;
            try { all.AddRange(LoadItems(dir)); } catch (Exception __ex) { Log.Swallow(__ex); }
            try
            {
                foreach (string d in Directory.GetDirectories(dir))
                {
                    string nm = System.IO.Path.GetFileName(d);
                    if (nm.Equals("$RECYCLE.BIN", StringComparison.OrdinalIgnoreCase)) continue;
                    try { all.AddRange(LoadShelfDeep(d)); } catch (Exception __ex) { Log.Swallow(__ex); }
                }
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
            return all;
        }

    internal static List<FileItem> LoadItems(string dir)
        {
            List<FileItem> list = new List<FileItem>();
            string skey = ScanKeyOf(dir);
            DateTime stamp = DateTime.MinValue;
            if (skey != null)
            {
                try { stamp = Directory.GetLastWriteTimeUtc(dir); }
                catch (Exception __ex) { Log.Swallow(__ex); }
                if (stamp != DateTime.MinValue)
                {
                    lock (_scanSync)
                    {
                        ScanEntry ce;
                        if (_scanCache.TryGetValue(skey, out ce) && ce.Stamp == stamp)
                            return new List<FileItem>(ce.Items);
                    }
                }
            }
            try
            {
                if (Directory.Exists(dir))
                {
                    Stopwatch sw = Stopwatch.StartNew();
                    foreach (string d in Directory.EnumerateDirectories(dir))
                    {
                        FileItem it = new FileItem(d, true);
                        try
                        {
                            DirectoryInfo di = new DirectoryInfo(d);
                            if ((di.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                            it.Created = di.CreationTime;
                            it.Modified = di.LastWriteTime;
                            it.MetaLoaded = true;
                        }
                        catch (Exception __ex) { Log.Swallow(__ex); }
                        list.Add(it);
                    }
                    foreach (string f in Directory.EnumerateFiles(dir))
                    {
                        if (f.EndsWith("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                        FileItem it = new FileItem(f, false);
                        try
                        {
                            FileInfo fi = new FileInfo(f);
                            if ((fi.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                            it.Modified = fi.LastWriteTime;
                            it.Created = fi.CreationTime;
                            it.SizeBytes = fi.Length;
                            it.MetaLoaded = true;
                        }
                        catch (Exception __ex) { Log.Swallow(__ex); }
                        list.Add(it);
                    }
                    if (sw.ElapsedMilliseconds >= 120)
                        Log.Write("scan n=" + list.Count + " ms=" + sw.ElapsedMilliseconds + " " + dir);
                }
            }
            catch (Exception ex)
            {
                Log.Write("list " + ex.Message);
            }
            List<FileItem> sorted = list.OrderBy(delegate(FileItem x) { return x.IsDir ? 0 : 1; })
                .ThenBy(delegate(FileItem x) { return x.Name.ToLowerInvariant(); })
                .ToList();
            if (stamp != DateTime.MinValue && skey != null)
            {
                lock (_scanSync)
                {
                    if (_scanCache.Count >= 64) _scanCache.Clear();
                    ScanEntry ce2 = new ScanEntry();
                    ce2.Stamp = stamp;
                    ce2.Items = sorted;
                    _scanCache[skey] = ce2;
                    Log.Write("scan cache store n=" + sorted.Count + " " + dir);
                }
            }
            return sorted;
        }

    internal static bool IsHiddenOrSystem(string path)
        {
            try
            {
                FileAttributes a = File.GetAttributes(path);
                return (a & (FileAttributes.Hidden | FileAttributes.System)) != 0;
            }
            catch { return false; }
        }

    internal static bool HitQuery(FileItem it, string q)
        {
            if (it == null) return false;
            string name = it.DisplayName;
            if (string.IsNullOrEmpty(name)) name = it.Name;
            string __py = it.PyCache;
            if (__py == null) { __py = PyInitialsOf(name); it.PyCache = __py; }
            if (Core.MatchQuery(name, __py, q)) return true;
            // v106: 标签参与搜索（支持普通关键词或 #标签名）
            if (it.Virtual != null || string.IsNullOrEmpty(it.Path)) return false;
            TagInfo tg = Tags.Get(it.Path);
            if (tg == null || string.IsNullOrEmpty(tg.Name)) return false;
            string tq = q != null && q.StartsWith("#") ? q.Substring(1).Trim() : q;
            if (string.IsNullOrEmpty(tq)) return false;
            if (tg.Name.IndexOf(tq, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return Core.MatchQuery(tg.Name, PyInitialsOf(tg.Name), tq);
        }

    internal static string PyInitialsOf(string s)
        {
            return PathUtil.PyInitialsOf(s);
        }

        internal int PickerMove(List<FileItem> items, string destDir, string destLabel)
        {
            return _h.MoveItemsTo(items, destDir, destLabel, false);
        }

        internal void PickerCopy(List<FileItem> items, string destDir, string destLabel)
        {
            _h.CopyItemsTo(items, destDir, destLabel);
        }

        internal void Toast(string msg, int ms = 3000, string sub = null)
        {
            _h.ShowToast(msg, ms, sub);
        }

        internal bool IsPinned(string dir)
        {
            if (string.IsNullOrEmpty(dir) || _h.App == null || _h.App.S == null) return false;
            foreach (string p in _h.App.S.MovePins) if (SamePath(p, dir)) return true;
            return false;
        }

        internal void TogglePin(string dir)
        {
            if (string.IsNullOrEmpty(dir) || _h.App == null || _h.App.S == null) return;
            for (int i = _h.App.S.MovePins.Count - 1; i >= 0; i--)
                if (SamePath(_h.App.S.MovePins[i], dir))
                {
                    _h.App.S.MovePins.RemoveAt(i);
                    _h.App.S.Save();
                    Log.Write("pin off " + dir);
                    return;
                }
            _h.App.S.MovePins.Add(dir);
            _h.App.S.Save();
            Log.Write("pin on " + dir);
        }

        internal static bool SamePath(string a, string b)
        {
            if (a == null || b == null) return false;
            return string.Equals(a.TrimEnd('\\'), b.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
        }

        internal void AfterPicker()
        {
            try
            {
                if (_h.IsVisible) return;
                _h.Dispatcher.BeginInvoke(new Action(delegate
                {
                    try { if (!_h.IsVisible) _h.OpenDrawer(false); }
                    catch (Exception ex) { Log.Swallow(ex); }
                }), DispatcherPriority.ApplicationIdle);
            }
            catch (Exception ex) { Log.Swallow(ex); }
        }
}
