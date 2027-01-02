using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

/// <summary>v175-watchctl: 文件监听（桌面/公共桌面/收纳夹，450ms 防抖）+ 拖到页签悬停 400ms 自动切页 + 筛选 chips 重建 + 外部变更入口，L4，壳字段经 IWatchHost 读写。</summary>
/// <summary>v1.2.2-locate: 桌面根新增文件/文件夹候选（含下载临时名改名完成）；文件夹走同一稳定确认，并按名称+新鲜度+空目录识别「新建文件夹」。</summary>
sealed class WatchController
{
    readonly IWatchHost _h;

    internal sealed class PendingNewFile
    {
        public string Path;
        public bool IsFolder;
        public bool IsNewFolder;
        public long Size = -1;
        public int Stable;
        public DateTime FirstSeenUtc = DateTime.UtcNow;
        public long Sequence;
    }

    readonly Dictionary<string, PendingNewFile> _pendingNewFiles = new Dictionary<string, PendingNewFile>(StringComparer.OrdinalIgnoreCase);
    DispatcherTimer _newFileTimer;
    FileSystemWatcher _shelfWatcher;
    long _newSeq;

    internal const double NewFolderFreshSeconds = 30.0;

    static readonly string[] NewFolderNames = new string[]
    {
        "新建文件夹", "新文件夹", "新建資料夾", "新增資料夾", "新資料夾",
        "new folder", "neuer ordner", "nouveau dossier", "nueva carpeta", "nuova cartella",
        "新しいフォルダー", "新しいフォルダ", "새 폴더", "новая папка", "nieuwe map",
        "nova pasta", "ny mappe", "nový adresář", "nová složka", "nowy folder",
        "yeni klasör", "โฟลเดอร์ใหม่", "ny folder", "naujas aplankas", "novi direktorij"
    };

    internal WatchController(IWatchHost h) { _h = h; }

internal void SetupWatchers()
    {
        AddWatch(_h.DesktopPath);
        string common = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
        if (!string.IsNullOrEmpty(common)) AddWatch(common);
        _shelfWatcher = AddWatch(_h.App.S.ShelfPath);
        if (_newFileTimer == null)
        {
            _newFileTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
            _newFileTimer.Tick += NewFileTick;
        }
    }

FileSystemWatcher AddWatch(string dir)
    {
        try
        {
            if (!Directory.Exists(dir)) return null;
            FileSystemWatcher w = new FileSystemWatcher(dir);
            w.IncludeSubdirectories = false;
            w.NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName;
            w.Created += FsChanged;
            w.Deleted += FsChanged;
            w.Renamed += FsRenamed;
            w.EnableRaisingEvents = true;
            _h.Watchers.Add(w);
            return w;
        }
        catch (Exception ex)
        {
            Log.Write("watch " + ex.Message);
            return null;
        }
    }

    internal void ReplaceShelfWatch(string dir)
    {
        try
        {
            if (_shelfWatcher != null)
            {
                try { _shelfWatcher.EnableRaisingEvents = false; } catch (Exception __ex) { Log.Swallow(__ex); }
                try { _shelfWatcher.Dispose(); } catch (Exception __ex) { Log.Swallow(__ex); }
                try { _h.Watchers.Remove(_shelfWatcher); } catch (Exception __ex) { Log.Swallow(__ex); }
                _shelfWatcher = null;
            }
        }
        catch (Exception ex) { Log.Swallow(ex); }
        _shelfWatcher = AddWatch(dir);
        Log.Write("watch shelf -> " + dir);
    }

void FsChanged(object s, FileSystemEventArgs e)
    {
        TrackDesktopChange(s, e);
        TabDataController.InvalidateScanCache();
        Debounce();
    }

    void FsRenamed(object s, RenamedEventArgs e)
    {
        TrackDesktopRename(s, e);
        TabDataController.InvalidateScanCache();
        Debounce();
    }

    bool IsDesktopWatcher(object sender)
    {
        FileSystemWatcher w = sender as FileSystemWatcher;
        if (w == null || _h == null || string.IsNullOrEmpty(_h.DesktopPath)) return false;
        try
        {
            string a = Path.GetFullPath(w.Path).TrimEnd('\\', '/');
            string b = Path.GetFullPath(_h.DesktopPath).TrimEnd('\\', '/');
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    void TrackDesktopChange(object sender, FileSystemEventArgs e)
    {
        if (!IsDesktopWatcher(sender)) return;
        if (e.ChangeType == WatcherChangeTypes.Deleted)
        {
            Dispatcher d = _h.Dispatcher;
            if (d != null) d.BeginInvoke(new Action(delegate { _pendingNewFiles.Remove(e.FullPath); }));
            return;
        }
        if (e.ChangeType == WatcherChangeTypes.Created) TrackDesktopCandidate(e.FullPath);
    }

    void TrackDesktopRename(object sender, RenamedEventArgs e)
    {
        if (!IsDesktopWatcher(sender)) return;
        try
        {
            // 重命名事件在新路径不属于桌面时是“移出桌面”，不触发自动打开
            if (!IsDirectChildOf(e.FullPath, _h.DesktopPath))
            {
                Dispatcher dOut = _h.Dispatcher;
                if (dOut != null) dOut.BeginInvoke(new Action(delegate { _pendingNewFiles.Remove(e.OldFullPath); _pendingNewFiles.Remove(e.FullPath); }));
                return;
            }
            bool oldInside = IsDirectChildOf(e.OldFullPath, _h.DesktopPath);
            // 桌面内部改名/移动（含抽屉自己的重命名）不算新增；若是待确认候选被改名/移走，同步清理。
            // v1.2.2: 待确认的「新建文件夹」在确认前被资源管理器内联改名：跟随到新路径继续高亮定位（用户已命名，不再自动改名）。
            if (oldInside && !IsTransientDesktopPath(e.OldFullPath))
            {
                Dispatcher dIn = _h.Dispatcher;
                if (dIn != null) dIn.BeginInvoke(new Action(delegate
                {
                    PendingNewFile old;
                    if (_pendingNewFiles.TryGetValue(e.OldFullPath, out old) && old != null && old.IsFolder && old.IsNewFolder)
                    {
                        _pendingNewFiles.Remove(e.OldFullPath);
                        PendingNewFile moved = new PendingNewFile();
                        moved.Path = e.FullPath;
                        moved.IsFolder = true;
                        moved.IsNewFolder = false;
                        moved.Size = old.Size;
                        moved.Stable = old.Stable;
                        moved.FirstSeenUtc = old.FirstSeenUtc;
                        moved.Sequence = old.Sequence;
                        _pendingNewFiles[e.FullPath] = moved;
                        Log.Write("auto open rename follow " + Path.GetFileName(e.OldFullPath) + " -> " + Path.GetFileName(e.FullPath));
                    }
                    else _pendingNewFiles.Remove(e.OldFullPath);
                }));
                return;
            }
            // 下载器通常先写 .crdownload/.part 等临时名，完成后再改名成正式文件；
            // 同盘从桌面外移动进来时也可能只收到 Renamed（旧路径在桌面外）。
            Dispatcher d = _h.Dispatcher;
            if (d != null) d.BeginInvoke(new Action(delegate
            {
                _pendingNewFiles.Remove(e.OldFullPath);
                TrackDesktopCandidate(e.FullPath, true);
            }));
            else { _pendingNewFiles.Remove(e.OldFullPath); TrackDesktopCandidate(e.FullPath, true); }
        }
        catch { }
    }

    internal static bool IsDirectChildOf(string path, string dir)
    {
        try
        {
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(dir)) return false;
            string p = Path.GetFullPath(path);
            string d = Path.GetFullPath(dir).TrimEnd('\\', '/');
            string pd = Path.GetDirectoryName(p);
            if (pd == null) return false;
            return string.Equals(pd.TrimEnd('\\', '/'), d, StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    internal static bool IsTransientDesktopPath(string path)
    {
        if (string.IsNullOrEmpty(path)) return true;
        string name = null;
        try { name = Path.GetFileName(path); } catch { return true; }
        if (string.IsNullOrEmpty(name)) return true;
        if (name.StartsWith("~$", StringComparison.Ordinal)) return true;
        if (name.StartsWith(".", StringComparison.Ordinal)) return true;
        string n = name.ToLowerInvariant();
        if (n.EndsWith(".tmp") || n.EndsWith(".temp") || n.EndsWith(".part") || n.EndsWith(".crdownload")
            || n.EndsWith(".download") || n.EndsWith(".opdownload") || n.EndsWith(".partial")
            || n.EndsWith(".aria2") || n.EndsWith(".!ut") || n.EndsWith(".xltd") || n.EndsWith(".bc!")
            || n.EndsWith(".tmpfile")) return true;
        return false;
    }

    /// <summary>应用/快捷方式项（.lnk/.url/.exe/.bat/.cmd）不触发自动打开。</summary>
    internal static bool IsAppItemPath(string path)
    {
        return PathUtil.IsAppItemPath(path);
    }

    /// <summary>「新建文件夹」名称判定：本地化默认名 + 可选「 (N)」重名后缀。</summary>
    internal static bool IsLikelyNewFolderName(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        string n = name.Trim();
        if (n.Length == 0) return false;
        // 去掉 " (N)" 重名后缀（半角/全角括号）
        try
        {
            System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(n, @"\s*[\(（]\s*\d+\s*[\)）]\s*$");
            if (m.Success) n = n.Substring(0, m.Index).Trim();
        }
        catch { }
        if (n.Length == 0) return false;
        for (int i = 0; i < NewFolderNames.Length; i++)
        {
            if (string.Equals(n, NewFolderNames[i], StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    internal static bool IsLikelyNewFolder(string path)
    {
        string why;
        return IsLikelyNewFolder(path, Path.GetFileName(path), out why);
    }

    /// <summary>新建文件夹 vs 移入/复制：默认名 + CreationTime 新鲜 + 空目录 + 非隐藏/系统/重解析点。</summary>
    internal static bool IsLikelyNewFolder(string path, string name, out string why)
    {
        why = "";
        try
        {
            if (!IsLikelyNewFolderName(name)) { why = "name"; return false; }
            if (!Directory.Exists(path)) { why = "nodir"; return false; }
            DirectoryInfo di = new DirectoryInfo(path);
            FileAttributes attrs = di.Attributes;
            if ((attrs & (FileAttributes.Hidden | FileAttributes.System)) != 0) { why = "attr"; return false; }
            if ((attrs & FileAttributes.ReparsePoint) != 0) { why = "reparse"; return false; }
            if (Directory.GetFileSystemEntries(path).Length != 0) { why = "not-empty"; return false; }
            double ageSec = (DateTime.UtcNow - di.CreationTimeUtc).TotalSeconds;
            if (ageSec > NewFolderFreshSeconds || ageSec < -5.0) { why = "age=" + ((int)ageSec); return false; }
            return true;
        }
        catch { why = "error"; return false; }
    }

    static bool IsHiddenOrSystem(string path)
    {
        try
        {
            FileAttributes attrs = File.GetAttributes(path);
            return (attrs & (FileAttributes.Hidden | FileAttributes.System)) != 0;
        }
        catch { return true; }
    }

    void TrackDesktopCandidate(string path, bool fromRename = false)
    {
        // FileSystemWatcher 回调在线程池线程：统一切回 UI 线程，保证状态与计时器安全
        Dispatcher d = _h.Dispatcher;
        if (d != null && !d.CheckAccess())
        {
            d.BeginInvoke(new Action(delegate { TrackDesktopCandidate(path, fromRename); }));
            return;
        }
        try
        {
            if (string.IsNullOrEmpty(path)) return;
            if (_h.AutoFocusBlocked) return;
            if (_h.SelfDrag || _h.DragArmed || _h.JobRunning() || _h.RenamingKey != null || _h.RenameItem != null) return;
            Settings s = _h.App != null ? _h.App.S : null;
            if (s == null || !s.AutoOpenNewFile) return;
            if (IsTransientDesktopPath(path)) return;
            if (IsAppItemPath(path)) return;
            bool isDir = Directory.Exists(path);
            bool isFile = !isDir && File.Exists(path);
            if (!isDir && !isFile) return;
            if (IsHiddenOrSystem(path)) return;
            if (_h.IsSelfDesktopWrite(path)) { _pendingNewFiles.Remove(path); Log.Write("auto open skip self-write " + Path.GetFileName(path)); return; }
            PendingNewFile existing;
            if (_pendingNewFiles.TryGetValue(path, out existing))
            {
                existing.IsFolder = isDir;
                return;
            }
            PendingNewFile p = new PendingNewFile();
            p.Path = path;
            p.IsFolder = isDir;
            p.Sequence = ++_newSeq;
            _pendingNewFiles[path] = p;
            Log.Write("auto open watch " + (isDir ? "folder " : "file ") + Path.GetFileName(path) + " seq=" + p.Sequence + (fromRename ? " rename" : ""));
            if (_newFileTimer != null && !_newFileTimer.IsEnabled) _newFileTimer.Start();
        }
        catch (Exception ex) { Log.Write("auto open watch fail " + ex.Message); }
    }

    internal static int ComparePending(PendingNewFile a, PendingNewFile b)
    {
        int c = a.Sequence.CompareTo(b.Sequence);
        if (c != 0) return c;
        return StringComparer.OrdinalIgnoreCase.Compare(a.Path, b.Path);
    }

    void NewFileTick(object sender, EventArgs e)
    {
        try
        {
            if (_pendingNewFiles.Count == 0)
            {
                if (_newFileTimer != null) _newFileTimer.Stop();
                return;
            }
            Settings s = _h.App != null ? _h.App.S : null;
            if (s == null || !s.AutoOpenNewFile)
            {
                _pendingNewFiles.Clear();
                if (_newFileTimer != null) _newFileTimer.Stop();
                return;
            }
            if (_h.AutoFocusBlocked)
            {
                _pendingNewFiles.Clear();
                if (_newFileTimer != null) _newFileTimer.Stop();
                return;
            }
            if (_h.RenamingKey != null || _h.RenameItem != null || _h.DragArmed || _h.SelfDrag || _h.JobRunning()) return;
            DateTime now = DateTime.UtcNow;
            List<string> keys = new List<string>(_pendingNewFiles.Keys);
            bool waiting = false;
            for (int i = 0; i < keys.Count; i++)
            {
                string path = keys[i];
                PendingNewFile p = _pendingNewFiles[path];
                try
                {
                    if (IsTransientDesktopPath(path) || IsAppItemPath(path))
                    {
                        _pendingNewFiles.Remove(path);
                        continue;
                    }
                    if (_h.IsSelfDesktopWrite(path)) { _pendingNewFiles.Remove(path); Log.Write("auto open skip self-write " + Path.GetFileName(path)); continue; }
                    bool isDir = Directory.Exists(path);
                    bool isFile = !isDir && File.Exists(path);
                    if (!isDir && !isFile)
                    {
                        _pendingNewFiles.Remove(path);
                        continue;
                    }
                    FileAttributes attrs = File.GetAttributes(path);
                    if ((attrs & (FileAttributes.Hidden | FileAttributes.System)) != 0)
                    {
                        _pendingNewFiles.Remove(path);
                        continue;
                    }
                    p.IsFolder = isDir;
                    long sig;
                    if (isDir)
                    {
                        if ((attrs & FileAttributes.ReparsePoint) != 0)
                        {
                            _pendingNewFiles.Remove(path);
                            continue;
                        }
                        sig = Directory.GetLastWriteTimeUtc(path).Ticks;
                        string why;
                        p.IsNewFolder = IsLikelyNewFolder(path, Path.GetFileName(path), out why);
                    }
                    else
                    {
                        sig = new FileInfo(path).Length;
                        p.IsNewFolder = false;
                    }
                    if (sig == p.Size) p.Stable++; else { p.Size = sig; p.Stable = 1; }
                    double ageMs = (now - p.FirstSeenUtc).TotalMilliseconds;
                    if (!(p.Stable >= 2 && ageMs >= 650.0)) waiting = true;
                }
                catch { _pendingNewFiles.Remove(path); }
            }
            if (waiting) return;
            List<PendingNewFile> ready = new List<PendingNewFile>(_pendingNewFiles.Values);
            if (ready.Count == 0) return;
            ready.Sort(ComparePending);
            List<string> paths = new List<string>();
            List<bool> folders = new List<bool>();
            List<bool> newFolders = new List<bool>();
            for (int i = 0; i < ready.Count; i++)
            {
                PendingNewFile p = ready[i];
                paths.Add(p.Path);
                folders.Add(p.IsFolder);
                newFolders.Add(p.IsFolder && p.IsNewFolder);
                _pendingNewFiles.Remove(p.Path);
            }
            Log.Write("auto open ready n=" + paths.Count + " first=" + Path.GetFileName(paths[0]) + " folder=" + (folders[0] ? "1" : "0") + " newfolder=" + (newFolders[0] ? "1" : "0"));
            if (_pendingNewFiles.Count == 0 && _newFileTimer != null) _newFileTimer.Stop();
            _h.ShowNewDesktopItems(paths, folders, newFolders);
        }
        catch (Exception ex) { Log.Write("auto open tick fail " + ex.Message); }
    }

internal void Debounce()
    {
        if (_h.RefreshTimer == null) return;
        _h.RefreshTimer.Stop();
        _h.RefreshTimer.Start();
    }

// 拖到顶部 tab 上停 400ms 自动切页，底色 alpha 从 #0E 渐到 #33 当作进度
internal void UpdateTabHover(DragEventArgs e)
    {
        try
        {
            Border[] bs = new Border[] { _h.TabApps, _h.TabFiles, _h.TabShelf };
            Border hit = null;
            int idx = -1;
            for (int i = 0; i < bs.Length; i++)
            {
                Border b = bs[i];
                if (b == null) continue;
                Point q = e.GetPosition(b);
                if (q.X >= 0 && q.Y >= 0 && q.X <= b.ActualWidth && q.Y <= b.ActualHeight) { hit = b; idx = i; break; }
            }
            if (hit == null || idx == _h.Tab)
            {
                _h.CancelTabHover();
                return;
            }
            if (_h.TabHoverBorder != hit)
            {
                _h.CancelTabHover();
                _h.TabHoverBorder = hit;
                _h.TabHoverIdx = idx;
                _h.TabHoverStart = DateTime.Now;
            }
            double ratio = Math.Min(1.0, (DateTime.Now - _h.TabHoverStart).TotalMilliseconds / 400.0);
            byte a = (byte)(14 + (0x33 - 14) * ratio);
            hit.Background = Ui.Br("#" + a.ToString("X2") + "FFFFFF");
            if (_h.TabHoverTimer == null)
            {
                _h.TabHoverTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
                _h.TabHoverTimer.Tick += _h.TabHoverTickEvent;
            }
            if (!_h.TabHoverTimer.IsEnabled) _h.TabHoverTimer.Start();
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

internal void CancelTabHover()
    {
        try
        {
            if (_h.TabHoverTimer != null) _h.TabHoverTimer.Stop();
            if (_h.TabHoverBorder != null)
            {
                _h.StyleTab(_h.TabHoverBorder, _h.Tab == _h.TabHoverIdx);
                _h.TabHoverBorder = null;
            }
            _h.TabHoverIdx = -1;
            _h.TabHoverStart = DateTime.MinValue;
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

// ---------- v43 第一批：筛选 / 新角标 / 悬停展开 / 外部变更 ----------
internal void BuildFilterChips()
    {
        if (_h.FilterBar == null) return;
        _h.FilterBar.Children.Clear();
        _h.AddFilterChip("全部", FilterKind.All);
        _h.AddFilterChip("文件夹", FilterKind.Folder);
        _h.AddFilterChip("文档", FilterKind.Doc);
        _h.AddFilterChip("图片", FilterKind.Image);
        _h.AddFilterChip("视频", FilterKind.Video);
        _h.AddFilterChip("压缩包", FilterKind.Archive);
    }

internal void ExternalChanged()
    {
        if (_h.RenamingKey != null || _h.RenameItem != null || _h.DragArmed || _h.SelfDrag || _h.JobRunning())
        {
            _h.RefreshPending = true;
            return;
        }
        _h.Refresh();
    }
}
