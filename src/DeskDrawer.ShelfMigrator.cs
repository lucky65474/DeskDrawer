using System;
using System.Collections.Generic;
using System.IO;

/// <summary>v1.1.0: 收纳夹位置迁移（纯文件层，不触碰 UI）。
/// 把 oldPath 内的文件逐个搬到 newPath；目标已有同名文件/文件夹时自动改名保留双方（不覆盖）；
/// 目录递归合并；跨卷走复制+删除；失败或取消时回滚已搬走的文件和本次新建的空目录。
/// 旧目录不存在或为空（用户已手动搬走）时直接算成功，只切换路径。</summary>
static class ShelfMigrator
{
    sealed class MovedFile
    {
        public string Source;
        public string Destination;
    }

    internal static bool Migrate(string oldPath, string newPath,
        Action<int, int, string> progress, Func<bool> cancelled,
        out int moved, out int renamed, out string error, out bool rolledBack,
        HashSet<string> onlyNames = null)
    {
        moved = 0;
        renamed = 0;
        error = null;
        rolledBack = false;
        string oldRoot = null;
        string newRoot = null;
        try
        {
            if (string.IsNullOrWhiteSpace(oldPath) || string.IsNullOrWhiteSpace(newPath))
            {
                error = "收纳夹路径为空";
                return false;
            }
            oldRoot = Normalize(oldPath);
            newRoot = Normalize(newPath);
            if (string.Equals(oldRoot, newRoot, StringComparison.OrdinalIgnoreCase))
                return true;
            if (File.Exists(newRoot)) { error = "新位置是一个文件，不是文件夹"; return false; }
            if (File.Exists(oldRoot)) { error = "旧的收纳夹路径是一个文件，不是文件夹"; return false; }
            // 允许新收纳盒位于旧收纳夹内部（例如旧 D:\收纳盒 → 新 D:\收纳盒\DeskDrawer收纳盒：
            // 用户选旧位置本身作为父文件夹是最自然的迁移方式）。反向（新包含旧）仍拒绝，
            // 否则会把包含旧收纳夹的整个上级目录当成迁移目标而搬走无关内容。
            bool targetInsideOld = IsSameOrAncestor(oldRoot, newRoot);
            if (IsSameOrAncestor(newRoot, oldRoot))
            {
                error = "新收纳盒不能包含旧收纳夹，也不能与旧收纳夹相同";
                return false;
            }
            if (Directory.Exists(newRoot))
            {
                try
                {
                    if ((File.GetAttributes(newRoot) & FileAttributes.ReparsePoint) != 0)
                    {
                        error = "新位置是符号链接或联接，无法迁移";
                        return false;
                    }
                }
                catch (Exception ex)
                {
                    error = "无法读取新位置：" + ex.Message;
                    return false;
                }
            }
            if (Directory.Exists(oldRoot))
            {
                string link = FindReparsePoint(oldRoot, targetInsideOld ? newRoot : null);
                if (link != null)
                {
                    error = "旧收纳夹里有符号链接或联接，自动迁移不安全：" + link;
                    return false;
                }
            }

            bool createdRoot = false;
            if (!Directory.Exists(newRoot))
            {
                Directory.CreateDirectory(newRoot);
                createdRoot = true;
            }
            if (!Directory.Exists(oldRoot))
            {
                Log.Write("shelf migrate ok old-missing new=" + newRoot);
                return true;
            }

            int total = CountFiles(oldRoot, onlyNames, newRoot);
            Log.Write("shelf migrate start old=" + oldRoot + " new=" + newRoot + " files=" + total + " selected=" + (onlyNames == null ? "all" : onlyNames.Count.ToString()) + " new-root-created=" + (createdRoot ? "1" : "0"));
            List<string> createdDirs = new List<string>();
            if (createdRoot) createdDirs.Add(newRoot);
            List<MovedFile> done = new List<MovedFile>();
            int index = 0;

            try
            {
                MoveContents(oldRoot, newRoot, done, createdDirs, ref moved, ref renamed, ref index, total, progress, cancelled, true, onlyNames, newRoot);
            }
            catch (OperationCanceledException)
            {
                error = "已取消";
                string rollbackError;
                rolledBack = Rollback(done, createdDirs, out rollbackError);
                if (!rolledBack && rollbackError != null) error += "；回滚未完成：" + rollbackError;
                Log.Write("shelf migrate cancel moved=" + moved + " rolledBack=" + (rolledBack ? "1" : "0") + " " + (rollbackError ?? ""));
                return false;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                string rollbackError;
                rolledBack = Rollback(done, createdDirs, out rollbackError);
                if (!rolledBack && rollbackError != null) error += "；回滚未完成：" + rollbackError;
                Log.Write("shelf migrate fail " + ex.Message + " moved=" + moved + " rolledBack=" + (rolledBack ? "1" : "0") + " " + (rollbackError ?? ""));
                return false;
            }

            // 旧目录此时应只剩空目录；仅当确实没有文件时删除，避免误删迁移期间新出现的文件。
            // 注意：新收纳盒位于旧收纳夹内部时绝不能递归删除旧目录，否则会把新收纳盒和已迁移内容一起删掉；
            // 此时只清理已迁空、且不在新收纳盒路径上的旧条目（例如搬空后的旧盒文件夹）。
            try
            {
                if (targetInsideOld)
                {
                    int removed = PruneOldEntries(oldRoot, newRoot, onlyNames);
                    Log.Write("shelf migrate keep nested-parent old=" + oldRoot + " new=" + newRoot + " removed-empty=" + removed);
                }
                else if (Directory.Exists(oldRoot))
                {
                    string rootOfOld = null;
                    try { rootOfOld = Path.GetPathRoot(oldRoot); } catch { }
                    if (rootOfOld != null && string.Equals(oldRoot.TrimEnd('\\'), rootOfOld.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                        Log.Write("shelf migrate keep root " + oldRoot);
                    else if (CountFiles(oldRoot, null, newRoot) == 0) Directory.Delete(oldRoot, true);
                    else Log.Write("shelf migrate warn old-root-not-empty " + oldRoot);
                }
            }
            catch (Exception ex) { Log.Write("shelf migrate old-root-delete-fail " + ex.Message); }

            Log.Write("shelf migrate ok moved=" + moved + " renamed=" + renamed + " old=" + oldRoot + " new=" + newRoot);
            return true;
        }
        catch (Exception ex)
        {
            if (error == null) error = ex.Message;
            Log.Write("shelf migrate fail " + ex.Message);
            return false;
        }
    }

    static void MoveContents(string srcDir, string dstDir, List<MovedFile> done, List<string> createdDirs,
        ref int moved, ref int renamed, ref int index, int total,
        Action<int, int, string> progress, Func<bool> cancelled,
        bool topLevel, HashSet<string> onlyNames, string skipRoot)
    {
        FileSystemInfo[] entries;
        try { entries = new DirectoryInfo(srcDir).GetFileSystemInfos(); }
        catch (Exception ex) { throw new IOException("读取旧收纳夹失败：" + srcDir + " · " + ex.Message, ex); }
        Array.Sort(entries, delegate(FileSystemInfo a, FileSystemInfo b) { return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase); });

        for (int i = 0; i < entries.Length; i++)
        {
            if (cancelled != null && cancelled()) throw new OperationCanceledException();
            FileSystemInfo e = entries[i];
            if (topLevel && onlyNames != null && !onlyNames.Contains(e.Name)) continue;
            if (!string.IsNullOrEmpty(skipRoot) && (IsSameOrAncestor(e.FullName, skipRoot) || IsSameOrAncestor(skipRoot, e.FullName)))
            {
                Log.Write("shelf migrate skip target-path " + e.FullName);
                continue;
            }
            try
            {
                if ((e.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("旧收纳夹里有符号链接或联接：" + e.FullName);
                DirectoryInfo di = e as DirectoryInfo;
                if (di != null)
                {
                    string targetDir = Path.Combine(dstDir, e.Name);
                    if (File.Exists(targetDir))
                    {
                        targetDir = UniqueDir(dstDir, e.Name);
                        renamed++;
                    }
                    if (!Directory.Exists(targetDir))
                    {
                        Directory.CreateDirectory(targetDir);
                        createdDirs.Add(targetDir);
                    }
                    MoveContents(e.FullName, targetDir, done, createdDirs, ref moved, ref renamed, ref index, total, progress, cancelled, false, null, null);
                }
                else
                {
                    string target = Path.Combine(dstDir, e.Name);
                    if (File.Exists(target) || Directory.Exists(target))
                    {
                        target = UniqueFile(dstDir, e.Name);
                        renamed++;
                    }
                    MoveFile(e.FullName, target);
                    done.Add(new MovedFile { Source = e.FullName, Destination = target });
                    moved++;
                    index++;
                    if (progress != null)
                    {
                        try { progress(index, total, e.Name); }
                        catch (Exception ex) { Log.Swallow(ex); }
                    }
                }
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { throw new IOException("迁移“" + e.Name + "”失败：" + ex.Message, ex); }
        }
    }

    static void MoveFile(string src, string dst)
    {
        ClearReadOnly(src);
        try
        {
            File.Move(src, dst);
            return;
        }
        catch (IOException)
        {
            // 跨卷（或 Move 不可用）时退化为 复制→删除；删除失败则撤掉目标副本再抛，保证可回滚。
            File.Copy(src, dst, false);
            try
            {
                try { File.SetCreationTimeUtc(dst, File.GetCreationTimeUtc(src)); } catch { }
                try { File.SetLastWriteTimeUtc(dst, File.GetLastWriteTimeUtc(src)); } catch { }
                ClearReadOnly(src);
                File.Delete(src);
            }
            catch
            {
                try { ClearReadOnly(dst); File.Delete(dst); } catch { }
                throw;
            }
        }
    }

    static void ClearReadOnly(string path)
    {
        try
        {
            FileAttributes a = File.GetAttributes(path);
            if ((a & FileAttributes.ReadOnly) != 0) File.SetAttributes(path, a & ~FileAttributes.ReadOnly);
        }
        catch { }
    }

    static string UniqueDir(string dir, string name)
    {
        for (int i = 2; i <= 999; i++)
        {
            string p = Path.Combine(dir, name + " (" + i + ")");
            if (!File.Exists(p) && !Directory.Exists(p)) return p;
        }
        return Path.Combine(dir, name + " (" + Guid.NewGuid().ToString("N").Substring(0, 8) + ")");
    }

    static string UniqueFile(string dir, string name)
    {
        string baseName = Path.GetFileNameWithoutExtension(name);
        string ext = Path.GetExtension(name);
        for (int i = 2; i <= 999; i++)
        {
            string p = Path.Combine(dir, baseName + " (" + i + ")" + ext);
            if (!File.Exists(p) && !Directory.Exists(p)) return p;
        }
        return Path.Combine(dir, baseName + " (" + Guid.NewGuid().ToString("N").Substring(0, 8) + ")" + ext);
    }

    static bool Rollback(List<MovedFile> done, List<string> createdDirs, out string error)
    {
        error = null;
        bool ok = true;
        for (int i = done.Count - 1; i >= 0; i--)
        {
            try
            {
                string src = done[i].Source;
                string dst = done[i].Destination;
                if (!File.Exists(dst)) continue;
                string dir = Path.GetDirectoryName(src);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                if (File.Exists(src)) { ok = false; Log.Write("shelf migrate rollback conflict " + src); continue; }
                MoveFile(dst, src);
            }
            catch (Exception ex)
            {
                ok = false;
                if (error == null) error = ex.Message;
                Log.Write("shelf migrate rollback fail " + ex.Message);
            }
        }
        for (int i = createdDirs.Count - 1; i >= 0; i--)
        {
            try
            {
                if (Directory.Exists(createdDirs[i]) && Directory.GetFileSystemEntries(createdDirs[i]).Length == 0)
                    Directory.Delete(createdDirs[i], false);
            }
            catch (Exception ex)
            {
                ok = false;
                if (error == null) error = ex.Message;
                Log.Write("shelf migrate rollback rmdir fail " + ex.Message);
            }
        }
        if (ok) Log.Write("shelf migrate rollback ok files=" + done.Count);
        return ok;
    }

    static string FindReparsePoint(string root, string skipRoot)
    {
        try
        {
            DirectoryInfo rootInfo = new DirectoryInfo(root);
            if ((rootInfo.Attributes & FileAttributes.ReparsePoint) != 0) return root;
        }
        catch (Exception ex) { throw new IOException("无法读取旧收纳夹：" + ex.Message, ex); }

        Stack<string> stack = new Stack<string>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            string dir = stack.Pop();
            DirectoryInfo[] subs;
            try { subs = new DirectoryInfo(dir).GetDirectories(); }
            catch (Exception ex) { throw new IOException("无法扫描旧收纳夹：" + ex.Message, ex); }
            for (int i = 0; i < subs.Length; i++)
            {
                if ((subs[i].Attributes & FileAttributes.ReparsePoint) != 0) return subs[i].FullName;
                // 目标子树不参与迁移，也不应阻止迁移；但目标是祖先/无关路径时仍要继续扫描其他内容。
                if (!string.IsNullOrEmpty(skipRoot) && IsSameOrAncestor(skipRoot, subs[i].FullName)) continue;
                stack.Push(subs[i].FullName);
            }
        }
        return null;
    }

    // 新收纳盒在旧收纳夹内部时：只清理已迁空且不在新收纳盒路径链上的旧顶层条目。
    // 返回删除的顶层条目数；任何仍有文件/无法删除的条目都会保留下来，不做破坏性删除。
    static int PruneOldEntries(string oldRoot, string keepRoot, HashSet<string> onlyNames)
    {
        int removed = 0;
        FileSystemInfo[] entries;
        try { entries = new DirectoryInfo(oldRoot).GetFileSystemInfos(); }
        catch (Exception ex) { Log.Write("shelf migrate prune-scan-fail " + ex.Message); return 0; }
        for (int i = 0; i < entries.Length; i++)
        {
            FileSystemInfo e = entries[i];
            if (IsSameOrAncestor(e.FullName, keepRoot)) continue; // 目标自身或目标所在的上级条目，保留
            if (onlyNames != null && !onlyNames.Contains(e.Name)) continue; // 未勾选的旧内容留在原位置
            DirectoryInfo di = e as DirectoryInfo;
            if (di == null) continue; // 仍存在的文件说明未迁走，保留
            try
            {
                if (DeleteIfAllEmpty(di.FullName)) removed++;
            }
            catch (Exception ex) { Log.Write("shelf migrate prune-fail " + e.FullName + " · " + ex.Message); }
        }
        return removed;
    }

    static bool DeleteIfAllEmpty(string dir)
    {
        DirectoryInfo di;
        try
        {
            if (!Directory.Exists(dir)) return false;
            di = new DirectoryInfo(dir);
            if ((di.Attributes & FileAttributes.ReparsePoint) != 0) return false;
            if (di.GetFiles().Length > 0) return false;
            DirectoryInfo[] subs = di.GetDirectories();
            for (int i = 0; i < subs.Length; i++)
                if (!DeleteIfAllEmpty(subs[i].FullName)) return false;
            Directory.Delete(dir, false);
            return true;
        }
        catch (Exception ex)
        {
            Log.Write("shelf migrate prune-dir-fail " + dir + " · " + ex.Message);
            return false;
        }
    }

    static int CountFiles(string root, HashSet<string> onlyNames, string skipRoot)
    {
        if (!Directory.Exists(root)) return 0;
        if (onlyNames != null || !string.IsNullOrEmpty(skipRoot))
        {
            int top = 0;
            FileSystemInfo[] entries = new DirectoryInfo(root).GetFileSystemInfos();
            for (int i = 0; i < entries.Length; i++)
            {
                FileSystemInfo e = entries[i];
                if (onlyNames != null && !onlyNames.Contains(e.Name)) continue;
                if (!string.IsNullOrEmpty(skipRoot) && (IsSameOrAncestor(e.FullName, skipRoot) || IsSameOrAncestor(skipRoot, e.FullName))) continue;
                if (e is DirectoryInfo) top += CountFiles(e.FullName, null, null);
                else top++;
            }
            return top;
        }
        int n = 0;
        Stack<string> stack = new Stack<string>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            string dir = stack.Pop();
            n += Directory.GetFiles(dir).Length;
            string[] subs = Directory.GetDirectories(dir);
            for (int i = 0; i < subs.Length; i++) stack.Push(subs[i]);
        }
        return n;
    }

    static string Normalize(string p)
    {
        string full = Path.GetFullPath(p);
        if (full.Length > 3) full = full.TrimEnd('\\', '/');
        return full;
    }

    static bool IsSameOrAncestor(string a, string b)
    {
        string aa = a.TrimEnd('\\') + "\\";
        string bb = b.TrimEnd('\\') + "\\";
        return bb.StartsWith(aa, StringComparison.OrdinalIgnoreCase);
    }
}
