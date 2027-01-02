using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

/// <summary>v175-watchctl: 文件监听（桌面/公共桌面/收纳夹，450ms 防抖）+ 拖到页签悬停 400ms 自动切页 + 筛选 chips 重建 + 外部变更入口，L4，壳字段经 IWatchHost 读写。</summary>
sealed class WatchController
{
    readonly IWatchHost _h;

    sealed class PendingNewFile
    {
        public string Path;
        public long Size = -1;
        public int Stable;
        public DateTime FirstSeenUtc = DateTime.UtcNow;
    }

    readonly Dictionary<string, PendingNewFile> _pendingNewFiles = new Dictionary<string, PendingNewFile>(StringComparer.OrdinalIgnoreCase);
    DispatcherTimer _newFileTimer;
    FileSystemWatcher _shelfWatcher;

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
            if (!IsDirectChildOf(e.FullPath, _h.DesktopPath)) return;
            bool oldInside = IsDirectChildOf(e.OldFullPath, _h.DesktopPath);
            // 下载器通常先写 .crdownload/.part 等临时名，完成后再改名成正式文件；
            // 同盘从桌面外移动进来时也可能只收到 Renamed（旧路径在桌面外）。
            if (oldInside && !IsTransientDesktopPath(e.OldFullPath)) return;
            Dispatcher d = _h.Dispatcher;
            if (d != null) d.BeginInvoke(new Action(delegate
            {
                _pendingNewFiles.Remove(e.OldFullPath);
                TrackDesktopCandidate(e.FullPath);
            }));
            else { _pendingNewFiles.Remove(e.OldFullPath); TrackDesktopCandidate(e.FullPath); }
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

    void TrackDesktopCandidate(string path)
    {
        // FileSystemWatcher 回调在线程池线程：统一切回 UI 线程，保证状态与计时器安全
        Dispatcher d = _h.Dispatcher;
        if (d != null && !d.CheckAccess())
        {
            d.BeginInvoke(new Action(delegate { TrackDesktopCandidate(path); }));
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
            if (Directory.Exists(path)) return;
            _pendingNewFiles[path] = new PendingNewFile { Path = path };
            Log.Write("auto open watch " + Path.GetFileName(path));
            if (_newFileTimer != null && !_newFileTimer.IsEnabled) _newFileTimer.Start();
        }
        catch (Exception ex) { Log.Write("auto open watch fail " + ex.Message); }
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
                    if (IsTransientDesktopPath(path) || Directory.Exists(path) || !File.Exists(path))
                    {
                        _pendingNewFiles.Remove(path);
                        continue;
                    }
                    FileInfo fi = new FileInfo(path);
                    if ((fi.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0)
                    {
                        _pendingNewFiles.Remove(path);
                        continue;
                    }
                    long len = fi.Length;
                    if (len == p.Size) p.Stable++; else { p.Size = len; p.Stable = 1; }
                    double ageMs = (now - p.FirstSeenUtc).TotalMilliseconds;
                    if (!(p.Stable >= 2 && ageMs >= 650.0)) waiting = true;
                }
                catch { _pendingNewFiles.Remove(path); }
            }
            if (waiting) return;
            List<string> ready = new List<string>(_pendingNewFiles.Keys);
            if (ready.Count == 0) return;
            ready.Sort(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < ready.Count; i++) _pendingNewFiles.Remove(ready[i]);
            if (_pendingNewFiles.Count == 0 && _newFileTimer != null) _newFileTimer.Stop();
            _h.ShowNewDesktopFiles(ready);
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
