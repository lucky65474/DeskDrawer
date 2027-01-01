using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

// v169: Part.Jobs.cs -> L4 JobsController 薄壳：保留同签名转发（含 static），状态字段仍在部分类里，IJobsHost 显式实现见 ShellContracts.cs。
partial class DrawerWindow
{
    JobsController _jobsCtl;
    JobsController JobsCtl { get { if (_jobsCtl == null) _jobsCtl = new JobsController(this); return _jobsCtl; } }

    internal void ShowProgress(string title, string kind) { JobsCtl.ShowProgress(title, kind); }
    internal void PostProgress(string text, double pct) { JobsCtl.PostProgress(text, pct); }
    internal static string ShortDir(string dir) { return JobsController.ShortDir(dir); }
    internal void EndProgress() { JobsCtl.EndProgress(); }
    internal void RunJob(string title, string kind, ThreadStart body) { JobsCtl.RunJob(title, kind, body); }
    internal bool JobRunning() { return JobsCtl.JobRunning(); }
    internal void ClipboardSelectionItems(List<FileItem> items, bool cut) { JobsCtl.ClipboardSelectionItems(items, cut); }
    internal void ClipboardSelection(bool cut) { JobsCtl.ClipboardSelection(cut); }
    internal void ClipboardItemOrSelection(FileItem it, bool cut) { JobsCtl.ClipboardItemOrSelection(it, cut); }
    internal List<string> ClipFiles(out bool cut) { return JobsCtl.ClipFiles(out cut); }
    internal void PasteClipboard() { JobsCtl.PasteClipboard(); }
    internal void PasteClipboardTo(string dest, string label) { JobsCtl.PasteClipboardTo(dest, label); }
    internal void PasteBody(List<string> paths, string dest, bool cut, string label) { JobsCtl.PasteBody(paths, dest, cut, label); }
    internal ConflictResult AskConflictUI(string name, bool isDir) { return JobsCtl.AskConflictUI(name, isDir); }
    internal bool MovePathJob(string src, string destDir, ConflictCtx ctx, out string finalPath, bool migrate = true) { return JobsCtl.MovePathJob(src, destDir, ctx, out finalPath, migrate); }
    internal bool CopyPathJob(string src, string destDir, ConflictCtx ctx, out string finalPath) { return JobsCtl.CopyPathJob(src, destDir, ctx, out finalPath); }
    internal bool CopyFileJob(string src, string dst) { return JobsCtl.CopyFileJob(src, dst); }
    internal bool CopyDirJob(string srcDir, string dstDir) { return JobsCtl.CopyDirJob(srcDir, dstDir); }
    internal void CopyItemsTo(List<FileItem> items, string destDir, string destLabel) { JobsCtl.CopyItemsTo(items, destDir, destLabel); }
    internal void BrowseCopyTo(List<FileItem> items) { JobsCtl.BrowseCopyTo(items); }
    internal static void MergeDir(string tmp, string dest) { JobsController.MergeDir(tmp, dest); }
    internal void StartExtract(List<FileItem> items, bool ownFolder) { JobsCtl.StartExtract(items, ownFolder); }
    internal void StartCompress(List<FileItem> items, string fmt) { JobsCtl.StartCompress(items, fmt); }
    internal void EmptyBinWithConfirm() { JobsCtl.EmptyBinWithConfirm(); }
    internal void ShowWarn(string title, string text) { JobsCtl.ShowWarn(title, text); }
    internal void DeleteItem(FileItem it) { JobsCtl.DeleteItem(it); }
    internal int MoveItemsTo(List<FileItem> items, string destDir, string destLabel, bool deferRefresh = false, List<string> track = null) { return JobsCtl.MoveItemsTo(items, destDir, destLabel, deferRefresh, track); }
    internal bool MovePath(string src, string destDir, ConflictCtx ctx, out string finalPath) { return JobsCtl.MovePath(src, destDir, ctx, out finalPath); }
    internal void BrowseMoveTo(List<FileItem> items) { JobsCtl.BrowseMoveTo(items); }
    internal string AskConflict(string name, bool isDir, out bool remember) { return JobsCtl.AskConflict(name, isDir, out remember); }
    internal Button ConflictButton(string text, Action act) { return JobsCtl.ConflictButton(text, act); }
    internal void AddUndoMenuItem(ContextMenu cm) { JobsCtl.AddUndoMenuItem(cm); }
    internal void LoadUndoStore() { JobsCtl.LoadUndoStore(); }
    internal void PushUndo(string label, List<string> from, List<string> to, string kind) { JobsCtl.PushUndo(label, from, to, kind); }
    internal void UndoLast() { JobsCtl.UndoLast(); }
    internal static bool IsUnder(string child, string parent) { return JobsController.IsUnder(child, parent); }
    internal static string VolumeRootOf(string path) { return JobsController.VolumeRootOf(path); }
    internal static bool IsCrossVolume(string src, string dst) { return JobsController.IsCrossVolume(src, dst); }
    internal static void ClearReadOnly(string path) { JobsController.ClearReadOnly(path); }
    internal static bool IsReparse(string path) { return JobsController.IsReparse(path); }
    internal static void DeleteFileForce(string file) { JobsController.DeleteFileForce(file); }
    internal static void DeleteTreeForce(string dir) { JobsController.DeleteTreeForce(dir); }
    internal static void MoveEntryWithVolumeFallback(string src, string dst, bool isDir) { JobsController.MoveEntryWithVolumeFallback(src, dst, isDir); }
    internal static bool CopyTo(string src, string destDir) { return JobsController.CopyTo(src, destDir); }
    internal static void CopyDirInto(string srcDir, string dstDir) { JobsController.CopyDirInto(srcDir, dstDir); }
    internal static string UniquePath(string dir, string name) { return JobsController.UniquePath(dir, name); }
}
