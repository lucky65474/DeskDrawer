using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using Sh = System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using D = System.Drawing;
using D2 = System.Drawing.Drawing2D;
using DI = System.Drawing.Imaging;
using WF = System.Windows.Forms;

// v169: Part.Jobs.cs（1203 行）整体迁入 L4 JobsController：进度浮层/线程任务/剪贴板/冲突询问/复制移动/压缩解压/撤销栈。
// 只经 IJobsHost 访问壳；ConflictResult/ConflictCtx 提为 L1 顶层类型（DeskDrawer.JobConflict.cs）；静态助手保留 static 并壳转发。
sealed class JobsController
{
    readonly IJobsHost _h;

    internal JobsController(IJobsHost h) { _h = h; }

    internal void ShowProgress(string title, string kind)
        {
            if (_h.ProgressRoot == null) return;
            _h.ProgressKind = kind;
            _h.ProgressCancelReq = false;
            _h.ProgressFinal = "";
            _h.ProgressText.Text = title;
            _h.ProgressCancel.Text = "取消";
            _h.ProgressBar.IsIndeterminate = (kind == "unzip" || kind == "zip");
            _h.ProgressBar.Value = 0;
            _h.ProgressRoot.Visibility = Visibility.Visible;
            _h.Grace(600000);
        }

    internal void PostProgress(string text, double pct)
        {
            try
            {
                _h.Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (_h.ProgressRoot == null || _h.ProgressRoot.Visibility != Visibility.Visible) return;
                    _h.ProgressText.Text = text;
                    if (pct >= 0)
                    {
                        int now = Environment.TickCount;
                        if (now - _h.ProgressLastTick < 110) return;
                        _h.ProgressLastTick = now;
                        _h.ProgressBar.IsIndeterminate = false;
                        _h.ProgressBar.Value = Math.Max(0, Math.Min(100, pct));
                    }
                }));
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
        }

    internal static string ShortDir(string dir)
        {
            try
            {
                string n = System.IO.Path.GetFileName(dir.TrimEnd('\\'));
                if (string.IsNullOrEmpty(n)) n = dir;
                if (n.Length <= 22) return n;
                return n.Substring(0, 8) + "…" + n.Substring(n.Length - 8);
            }
            catch { return dir; }
        }

    internal void EndProgress()
        {
            if (_h.ProgressRoot != null) _h.ProgressRoot.Visibility = Visibility.Collapsed;
            _h.ProgressThread = null;
            _h.ProgressKind = "";
            _h.GraceSoon();
            if (_h.CountText != null && !string.IsNullOrEmpty(_h.ProgressFinal)) _h.CountText.Text = _h.ProgressFinal;
            _h.ProgressFinal = "";
        }

    internal void RunJob(string title, string kind, ThreadStart body)
        {
            if (_h.ProgressThread != null && _h.ProgressThread.IsAlive)
            {
                ShowWarn("正在忙", "先等当前任务结束，或者点进度条上的「取消」。");
                return;
            }
            ShowProgress(title, kind);
            _h.ProgressThread = new Thread(delegate ()
            {
                try { body(); }
                catch (Exception ex) { Log.Write("job " + kind + " " + ex.Message); _h.ProgressFinal = "任务失败：" + ex.Message; }
                finally
                {
                    try { _h.Dispatcher.BeginInvoke(new Action(delegate { EndProgress(); _h.Refresh(); })); }
                    catch (Exception __ex) { Log.Swallow(__ex); }
                }
            });
            _h.ProgressThread.IsBackground = true;
            _h.ProgressThread.Start();
        }

    internal bool JobRunning()
        {
            return _h.PlanRunning || (_h.ProgressRoot != null && _h.ProgressRoot.Visibility == Visibility.Visible);
        }

    internal void ClipboardSelectionItems(List<FileItem> items, bool cut)
        {
            List<string> paths = new List<string>();
            if (items != null)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    FileItem it = items[i];
                    if (it == null || it.Virtual != null || string.IsNullOrEmpty(it.Path)) continue;
                    paths.Add(it.Path);
                }
            }
            if (paths.Count == 0)
            {
                bool anyVirt = false;
                if (items != null)
                    for (int i = 0; i < items.Count; i++)
                        if (items[i] != null && items[i].Virtual != null) anyVirt = true;
                if (anyVirt) _h.ShowToast("此电脑 / 回收站 等虚拟项不能" + (cut ? "剪切" : "复制"), 2200);
                return;
            }
            try
            {
                DataObject d = new DataObject();
                d.SetData(DataFormats.FileDrop, paths.ToArray());
                MemoryStream ms = new MemoryStream();
                byte[] eff = BitConverter.GetBytes(cut ? 2 : 5);
                ms.Write(eff, 0, 4);
                ms.Position = 0;
                d.SetData("Preferred DropEffect", ms);
                System.Windows.Clipboard.SetDataObject(d, true);
                _h.ClipPaths = paths;
                _h.ClipCut = cut;
                Log.Write("clipboard " + (cut ? "cut" : "copy") + " n=" + paths.Count);
                _h.RefreshCutVisual();
                _h.ShowToast((cut ? "已剪切 " : "已复制 ") + paths.Count + " 项", 1600,
                    cut ? ("底栏常亮，" + KeyMap.Display(_h.Settings != null ? _h.Settings.GetShortcut(KeyMap.Paste) : KeyMap.DefaultOf(KeyMap.Paste)) + " 粘贴 / Esc 取消") : null);
            }
            catch (Exception ex) { ShowWarn("剪贴板", ex.Message); }
        }

    internal void ClipboardSelection(bool cut)
        {
            List<FileItem> items = new List<FileItem>();
            foreach (string k in _h.Sel)
            {
                FileItem it = _h.FindItem(k);
                if (it != null) items.Add(it);
            }
            ClipboardSelectionItems(items, cut);
        }

    internal void ClipboardItemOrSelection(FileItem it, bool cut)
        {
            List<FileItem> items = new List<FileItem>();
            if (_h.Multi && _h.IsSelected(it) && _h.Sel.Count > 0)
            {
                foreach (string k in _h.Sel)
                {
                    FileItem x = _h.FindItem(k);
                    if (x != null) items.Add(x);
                }
            }
            else items.Add(it);
            ClipboardSelectionItems(items, cut);
        }

    internal List<string> ClipFiles(out bool cut)
        {
            cut = false;
            try
            {
                if (!System.Windows.Clipboard.ContainsFileDropList()) return null;
                System.Collections.Specialized.StringCollection sc = System.Windows.Clipboard.GetFileDropList();
                List<string> list = new List<string>();
                foreach (string s in sc) if (!string.IsNullOrEmpty(s)) list.Add(s);
                try
                {
                    MemoryStream ms = System.Windows.Clipboard.GetData("Preferred DropEffect") as MemoryStream;
                    if (ms != null)
                    {
                        byte[] bb = ms.ToArray();
                        if (bb.Length >= 4)
                        {
                            int v = BitConverter.ToInt32(bb, 0);
                            cut = (v & 2) != 0 && (v & 1) == 0;
                        }
                    }
                }
                catch (Exception __ex) { Log.Swallow(__ex); }
                return list;
            }
            catch { return null; }
        }

    internal void PasteClipboard()
        {
            string dest = _h.CurrentDir();
            string label = _h.Tab == 2 ? System.IO.Path.GetFileName(dest) : "桌面";
            PasteClipboardTo(dest, label);
        }

    // v52：文件夹卡 / 收纳盒 chip 的「粘贴到此」都走这里
    internal void PasteClipboardTo(string dest, string label)
        {
            bool cut;
            List<string> paths = ClipFiles(out cut);
            if (paths == null || paths.Count == 0)
            {
                if (_h.CountText != null) _h.CountText.Text = "剪贴板里没有文件";
                return;
            }
            Log.Write("paste -> " + dest + " (" + (cut ? "move" : "copy") + ") n=" + paths.Count + " label=" + label);
            _h.PasteTargetHint(label);
            RunJob(cut ? "粘贴（移动）" : "粘贴（复制）", cut ? "move" : "copy", delegate { PasteBody(paths, dest, cut, label); });
        }

    internal void PasteBody(List<string> paths, string dest, bool cut, string label)
        {
            ConflictCtx ctx = new ConflictCtx();
            int n = 0, skip = 0, same = 0;
            List<string> made = new List<string>();
            for (int i = 0; i < paths.Count; i++)
            {
                if (_h.ProgressCancelReq) break;
                string src = paths[i];
                bool isDir = Directory.Exists(src);
                if (!isDir && !File.Exists(src)) { skip++; continue; }
                if (_h.IsSameFolder(src, dest)) { skip++; same++; continue; }
                if (isDir && IsUnder(dest, src)) { skip++; continue; }
                PostProgress((cut ? "移动 " : "复制 ") + (i + 1) + "/" + paths.Count + " · " + System.IO.Path.GetFileName(src), i * 100.0 / paths.Count);
                string finalPath;
                bool ok = cut ? MovePathJob(src, dest, ctx, out finalPath) : CopyPathJob(src, dest, ctx, out finalPath);
                if (ok)
                {
                    n++;
                    if (!cut && finalPath != null) made.Add(finalPath);
                }
                else if (ctx.Cancelled) break;
                else skip++;
            }
            List<string> remain = new List<string>();
            if (cut)
            {
                for (int i = 0; i < paths.Count; i++)
                {
                    string src = paths[i];
                    bool gone = false;
                    try { gone = !Directory.Exists(src) && !File.Exists(src); } catch (Exception __ex) { Log.Swallow(__ex); }
                    if (!gone) remain.Add(src);
                }
                try
                {
                    _h.Dispatcher.Invoke(new Action(delegate
                    {
                        try
                        {
                            if (remain.Count == 0)
                            {
                                try { System.Windows.Clipboard.Clear(); } catch (Exception __ex) { Log.Swallow(__ex); }
                                _h.ClearCutState(true);
                            }
                            else
                            {
                                DataObject d2 = new DataObject();
                                d2.SetData(DataFormats.FileDrop, remain.ToArray());
                                MemoryStream ms2 = new MemoryStream();
                                byte[] eff2 = BitConverter.GetBytes(2);
                                ms2.Write(eff2, 0, 4);
                                ms2.Position = 0;
                                d2.SetData("Preferred DropEffect", ms2);
                                System.Windows.Clipboard.SetDataObject(d2, true);
                                _h.ClipPaths = remain;
                                _h.ClipCut = true;
                                _h.RefreshCutVisual();
                            }
                        }
                        catch (Exception __ex) { Log.Swallow(__ex); }
                    }));
                }
                catch (Exception __ex) { Log.Swallow(__ex); }
            }
            if (!cut && made.Count > 0) PushUndo("复制 " + made.Count + " 项 → " + label, new List<string>(paths), made, "copy");
            _h.ProgressFinal = (cut ? "已移动 " : "已复制 ") + n + " 项 → " + label
                + (_h.ProgressCancelReq ? "（已取消）" : "") + (skip > 0 ? "，跳过 " + skip + " 项" : "")
                + (cut && remain.Count > 0 ? "，还有 " + remain.Count + " 项可再粘贴" : "");
            if (n == 0 && same > 0)
            {
                // v69: 同目录粘贴原来静默 skip，看起来像失败
                string sameMsg = "已在目标文件夹里，跳过 " + same + " 项";
                _h.ProgressFinal = sameMsg;
                try { _h.Dispatcher.BeginInvoke(new Action(delegate { _h.ShowToast(sameMsg, 2600); })); } catch (Exception __ex) { Log.Swallow(__ex); }
            }
            if (n == 0 && cut && skip > 0 && !string.IsNullOrEmpty(ctx.LastError))
            {
                string failMsg = "移动失败：" + ctx.LastError;
                _h.ProgressFinal = failMsg;
                try { _h.Dispatcher.BeginInvoke(new Action(delegate { _h.ShowToast(failMsg, 5200, "源文件仍在原处"); })); } catch (Exception __ex) { Log.Swallow(__ex); }
            }
            // v69: 剪切粘贴成功后清剪切态（否则粘贴完卡片还半透明）
            if (cut && n > 0) try { _h.Dispatcher.BeginInvoke(new Action(delegate { _h.ClearCutAfterDrop(); })); } catch (Exception __ex) { Log.Swallow(__ex); }
            Log.Write((cut ? "paste move " : "paste copy ") + n + " -> " + dest + " skip=" + skip + " cancel=" + _h.ProgressCancelReq);
        }

    internal ConflictResult AskConflictUI(string name, bool isDir)
        {
            ConflictResult r = new ConflictResult();
            try
            {
                _h.Dispatcher.Invoke(new Action(delegate
                {
                    bool rem;
                    r.Policy = AskConflict(name, isDir, out rem);
                    r.Remember = rem;
                }));
            }
            catch { r.Policy = "cancel"; }
            return r;
        }


    void NoteSelfWriteIfDesktop(string destDir, string targetPath)
    {
        try
        {
            if (string.IsNullOrEmpty(destDir) || string.IsNullOrEmpty(targetPath)) return;
            string dp = _h.DesktopPath;
            if (string.IsNullOrEmpty(dp)) return;
            string a = System.IO.Path.GetFullPath(destDir).TrimEnd('\\', '/');
            string b = System.IO.Path.GetFullPath(dp).TrimEnd('\\', '/');
            if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase)) _h.NoteSelfDesktopWrite(targetPath);
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

    internal bool MovePathJob(string src, string destDir, ConflictCtx ctx, out string finalPath, bool migrate = true)
        {
            finalPath = null;
            try
            {
                Directory.CreateDirectory(destDir);
                bool isDir = Directory.Exists(src);
                string name = System.IO.Path.GetFileName(src);
                string dst = System.IO.Path.Combine(destDir, name);
                if (string.Equals(dst, src, StringComparison.OrdinalIgnoreCase)) return false;
                if (isDir && (dst.TrimEnd('\\') + "\\").StartsWith(src.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) { Log.Write("guard src-inside " + src + " -> " + dst); return false; }
                bool exists = isDir ? Directory.Exists(dst) : File.Exists(dst);
                if (exists)
                {
                    string policy = ctx.Policy;
                    if (policy == null)
                    {
                        ConflictResult cr = AskConflictUI(name, isDir);
                        policy = cr.Policy;
                        if (cr.Remember && policy != "cancel") ctx.Policy = policy;
                    }
                    if (policy == "cancel") { ctx.Cancelled = true; return false; }
                    if (policy == "skip") return false;
                    if (policy == "rename") dst = UniquePath(destDir, name);
                    else if (policy == "replace")
                    {
                        if (isDir) return false;
                        try { DeleteFileForce(dst); } catch (Exception __ex) { Log.Swallow(__ex); }
                        if (File.Exists(dst)) return false;
                    }
                }
                try
                {
                    if (isDir) Directory.Move(src, dst);
                    else File.Move(src, dst);
                }
                catch (Exception moveEx)
                {
                    bool cross = IsCrossVolume(src, dst);
                    Log.Write("move job fail " + src + " -> " + dst + " cross=" + cross + " " + moveEx.GetType().Name + ": " + moveEx.Message);
                    if (!cross) { ctx.LastError = moveEx.Message; return false; }
                    if (isDir)
                    {
                        if (!CopyDirJob(src, dst)) return false;
                        DeleteTreeForce(src);
                    }
                    else
                    {
                        if (!CopyFileJob(src, dst)) { try { File.Delete(dst); } catch (Exception __ex) { Log.Swallow(__ex); } return false; }
                        DeleteFileForce(src);
                    }
                }
                finalPath = dst;
                NoteSelfWriteIfDesktop(destDir, dst);
                if (migrate)
                {
                    Tags.Move(src, dst);
                    Classify.MoveOverride(_h.Settings, src, dst);
                    CanvasStore.MigrateKey(src, dst);   // v136: 贴纸/画布分组跟随文件走
                }
                return true;
            }
            catch (Exception ex)
            {
                ctx.LastError = ex.Message;
                Log.Write("move job " + src + " " + ex.Message);
                return false;
            }
        }

    internal bool CopyPathJob(string src, string destDir, ConflictCtx ctx, out string finalPath)
        {
            finalPath = null;
            try
            {
                Directory.CreateDirectory(destDir);
                bool isDir = Directory.Exists(src);
                string name = System.IO.Path.GetFileName(src);
                string dst = System.IO.Path.Combine(destDir, name);
                if (string.Equals(dst, src, StringComparison.OrdinalIgnoreCase)) return false;
                if (isDir && (dst.TrimEnd('\\') + "\\").StartsWith(src.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) { Log.Write("guard src-inside " + src + " -> " + dst); return false; }
                bool exists = isDir ? Directory.Exists(dst) : File.Exists(dst);
                if (exists)
                {
                    string policy = ctx.Policy;
                    if (policy == null)
                    {
                        ConflictResult cr = AskConflictUI(name, isDir);
                        policy = cr.Policy;
                        if (cr.Remember && policy != "cancel") ctx.Policy = policy;
                    }
                    if (policy == "cancel") { ctx.Cancelled = true; return false; }
                    if (policy == "skip") return false;
                    if (policy == "rename") dst = UniquePath(destDir, name);
                    else if (policy == "replace")
                    {
                        if (isDir) return false;
                        try { File.Delete(dst); } catch (Exception __ex) { Log.Swallow(__ex); }
                        if (File.Exists(dst)) return false;
                    }
                }
                if (isDir) { if (!CopyDirJob(src, dst)) return false; }
                else if (!CopyFileJob(src, dst)) return false;
                finalPath = dst;
                NoteSelfWriteIfDesktop(destDir, dst);
                return true;
            }
            catch (Exception ex)
            {
                Log.Write("copy path " + src + " " + ex.Message);
                return false;
            }
        }

    internal bool CopyFileJob(string src, string dst)
        {
            bool ok = false;
            try
            {
                using (FileStream fi = new FileStream(src, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20))
                using (FileStream fo = new FileStream(dst, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
                {
                    long total = fi.Length;
                    long done = 0;
                    byte[] buf = new byte[1 << 20];
                    int r;
                    while ((r = fi.Read(buf, 0, buf.Length)) > 0)
                    {
                        if (_h.ProgressCancelReq) { Log.Write("copy cancel " + src); break; }
                        fo.Write(buf, 0, r);
                        done += r;
                        if (total > 0)
                            PostProgress("复制 " + System.IO.Path.GetFileName(src) + " · " + (done * 100 / total) + "%", done * 100.0 / total);
                    }
                    ok = !_h.ProgressCancelReq;
                }
            }
            catch (Exception ex)
            {
                Log.Write("copy file " + src + " " + ex.Message);
                ok = false;
            }
            if (!ok) { try { if (File.Exists(dst)) File.Delete(dst); } catch (Exception __ex) { Log.Swallow(__ex); } }
            return ok;
        }

    internal bool CopyDirJob(string srcDir, string dstDir)
        {
            bool ok = true;
            try
            {
                Directory.CreateDirectory(dstDir);
                string[] fs = Directory.GetFiles(srcDir);
                for (int i = 0; i < fs.Length && ok; i++)
                {
                    if (_h.ProgressCancelReq) { ok = false; break; }
                    if (!CopyFileJob(fs[i], System.IO.Path.Combine(dstDir, System.IO.Path.GetFileName(fs[i])))) ok = false;
                }
                string[] ds = Directory.GetDirectories(srcDir);
                for (int i = 0; i < ds.Length && ok; i++)
                {
                    if (_h.ProgressCancelReq) { ok = false; break; }
                    if (!CopyDirJob(ds[i], System.IO.Path.Combine(dstDir, System.IO.Path.GetFileName(ds[i])))) ok = false;
                }
            }
            catch (Exception ex)
            {
                Log.Write("copy dir " + srcDir + " " + ex.Message);
                ok = false;
            }
            if (!ok) { try { if (Directory.Exists(dstDir)) Directory.Delete(dstDir, true); } catch (Exception __ex) { Log.Swallow(__ex); } }
            return ok;
        }

    internal void CopyItemsTo(List<FileItem> items, string destDir, string destLabel)
        {
            if (items == null || items.Count == 0) return;
            RunJob("复制", "copy", delegate
            {
                ConflictCtx ctx = new ConflictCtx();
                int n = 0, skip = 0;
                List<string> made = new List<string>();
                for (int i = 0; i < items.Count; i++)
                {
                    if (_h.ProgressCancelReq) break;
                    FileItem it2 = items[i];
                    if (it2 == null || it2.Virtual != null || string.IsNullOrEmpty(it2.Path)) { skip++; continue; }
                    if (string.IsNullOrEmpty(destDir)) { skip++; continue; }
                    if (!File.Exists(it2.Path) && !Directory.Exists(it2.Path)) { skip++; continue; }
                    if (_h.IsSameFolder(it2.Path, destDir)) { skip++; continue; }
                    if (Directory.Exists(it2.Path) && IsUnder(destDir, it2.Path)) { skip++; continue; }
                    PostProgress("复制 " + (i + 1) + "/" + items.Count + " · " + it2.DisplayName, i * 100.0 / items.Count);
                    string fp;
                    if (CopyPathJob(it2.Path, destDir, ctx, out fp)) { n++; made.Add(fp); }
                    else if (ctx.Cancelled) break;
                    else skip++;
                }
                _h.ProgressFinal = "已复制 " + n + " 项 → " + destLabel
                    + (_h.ProgressCancelReq ? "（已取消）" : "") + (skip > 0 ? "，跳过 " + skip + " 项" : "");
                if (made.Count > 0) PushUndo("复制 " + made.Count + " 项 → " + destLabel, new List<string>(), made, "copy");
                Log.Write("copy items " + n + " -> " + destDir + " skip=" + skip + " cancel=" + _h.ProgressCancelReq);
            });
        }

    internal void BrowseCopyTo(List<FileItem> items)
        {
            try
            {
                IntPtr owner = new System.Windows.Interop.WindowInteropHelper(_h.OwnerWindow).Handle;
                _h.SuppressDeactivate = true;
                string pick;
                try { pick = W.PickFolder(owner, "复制到哪个文件夹", _h.DesktopPath); }
                finally { _h.SuppressDeactivate = false; }
                if (string.IsNullOrEmpty(pick)) { Log.Write("browse copy cancel"); return; }
                CopyItemsTo(items, pick, System.IO.Path.GetFileName(pick));
                _h.RememberDest(pick);
            }
            catch (Exception ex) { ShowWarn("浏览", ex.Message); }
        }

    internal static void MergeDir(string tmp, string dest)
        {
            Directory.CreateDirectory(dest);
            string[] fs = Directory.GetFiles(tmp);
            for (int i = 0; i < fs.Length; i++)
            {
                string bt = System.IO.Path.Combine(dest, System.IO.Path.GetFileName(fs[i]));
                try { if (File.Exists(bt)) File.Delete(bt); } catch (Exception __ex) { Log.Swallow(__ex); }
                File.Move(fs[i], bt);
            }
            string[] ds = Directory.GetDirectories(tmp);
            for (int i = 0; i < ds.Length; i++)
            {
                string bd = System.IO.Path.Combine(dest, System.IO.Path.GetFileName(ds[i]));
                MergeDir(ds[i], bd);
                try { Directory.Delete(ds[i], true); } catch (Exception __ex) { Log.Swallow(__ex); }
            }
        }

    internal void StartExtract(List<FileItem> items, bool ownFolder)
        {
            List<string> paths = new List<string>();
            for (int i = 0; i < items.Count; i++) paths.Add(items[i].Path);
            if (paths.Count == 0) return;
            List<string> madeDirs = new List<string>();
            Log.Write("unzip start n=" + paths.Count + " own=" + ownFolder);
            RunJob("解压", "unzip", delegate
            {
                int ok = 0, bad = 0;
                for (int i = 0; i < paths.Count; i++)
                {
                    if (_h.ProgressCancelReq) break;
                    string p = paths[i];
                    string dest = ownFolder ? Arc.Stem(p) : System.IO.Path.GetDirectoryName(p);
                    string tmp = dest + ".dsh-tmp-" + DateTime.Now.Ticks.ToString();
                    PostProgress("解压 " + (i + 1) + "/" + paths.Count + " · " + System.IO.Path.GetFileName(p), -1);
                    string err;
                    if (Arc.Extract(p, tmp, out err))
                    {
                        if (_h.ProgressCancelReq)
                        {
                            try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch (Exception __ex) { Log.Swallow(__ex); }
                            break;
                        }
                        try
                        {
                            MergeDir(tmp, dest);
                            try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch (Exception __ex) { Log.Swallow(__ex); }
                            ok++;
                            if (ownFolder) madeDirs.Add(dest);
                        }
                        catch (Exception mx)
                        {
                            bad++; Log.Write("unzip merge " + p + " -> " + mx.Message);
                            try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch (Exception __ex) { Log.Swallow(__ex); }
                        }
                    }
                    else
                    {
                        try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch (Exception __ex) { Log.Swallow(__ex); }
                        if (_h.ProgressCancelReq) break;
                        bad++; Log.Write("unzip fail " + p + " -> " + err);
                    }
                }
                if (madeDirs.Count > 0) PushUndo("解压 " + madeDirs.Count + " 个", new List<string>(), madeDirs, "extract");
                Log.Write("unzip done ok=" + ok + " fail=" + bad + " cancel=" + _h.ProgressCancelReq);
                _h.ProgressFinal = _h.ProgressCancelReq ? ("解压已取消（完成 " + ok + " 个，临时文件已清理）")
                    : (bad > 0 ? ("解压完成 " + ok + " 个，失败 " + bad + " 个") : ("解压完成 " + ok + " 个"));
            });
        }

    /// <summary>压缩：自动命名（第一个的名字 + 格式），已存在自动加 (2)；完成静默只刷新</summary>
    internal void StartCompress(List<FileItem> items, string fmt)
        {
            List<string> paths = new List<string>();
            for (int i = 0; i < items.Count; i++) paths.Add(items[i].Path);
            if (paths.Count == 0) return;
            string dir = System.IO.Path.GetDirectoryName(paths[0]);
            string baseName = System.IO.Path.GetFileNameWithoutExtension(paths[0]);
            string outFile = System.IO.Path.Combine(dir, baseName + "." + fmt);
            string tmp = Arc.Unique(outFile + ".dsh-tmp");
            Log.Write("zip start n=" + paths.Count + " fmt=" + fmt + " -> " + outFile + " tmp=" + tmp);
            RunJob("压缩", "zip", delegate
            {
                string err;
                bool ok = Arc.Compress(paths, tmp, fmt, out err);
                string final = outFile;
                if (_h.ProgressCancelReq)
                {
                    ok = false;
                    try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception __ex) { Log.Swallow(__ex); }
                }
                else if (ok)
                {
                    try
                    {
                        final = Arc.Unique(outFile);
                        File.Move(tmp, final);
                    }
                    catch (Exception mx)
                    {
                        ok = false; err = mx.Message;
                        try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception __ex) { Log.Swallow(__ex); }
                    }
                }
                else
                {
                    try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception __ex) { Log.Swallow(__ex); }
                }
                if (ok) PushUndo("压缩 → " + System.IO.Path.GetFileName(final), new List<string>(), new List<string> { final }, "compress");
                Log.Write("zip done ok=" + ok + " -> " + final + " cancel=" + _h.ProgressCancelReq + (ok ? "" : (" err=" + err)));
                _h.ProgressFinal = _h.ProgressCancelReq ? "压缩已取消（临时包已清理）"
                    : (ok ? ("已生成 " + System.IO.Path.GetFileName(final)) : ("压缩失败：" + err));
            });
        }

    /// <summary>清空回收站：先报数量，再清（清空不可撤销）</summary>
    internal void EmptyBinWithConfirm()
        {
            try
            {
                int was = W.BinCount();
                string msg;
                if (was > 0) msg = "回收站里有 " + was + " 项。\n\n清空之后这些东西就找不回来了（不会进任何回收站）。";
                else if (was == 0) msg = "回收站现在是空的，仍然清一次吗？";
                else msg = "查不到回收站里的项目数，仍然清空吗？";
                MessageBoxResult r = MessageBoxResult.Cancel;
                _h.SuppressDeactivate = true;
                try
                {
                    r = System.Windows.MessageBox.Show(_h.OwnerWindow, msg, "清空回收站",
                        MessageBoxButton.OKCancel,
                        was > 0 ? MessageBoxImage.Warning : MessageBoxImage.Question);
                }
                finally { _h.SuppressDeactivate = false; }
                if (r != MessageBoxResult.OK) return;
                bool ok = W.EmptyBin();
                Log.Write("empty bin ok=" + ok + " was=" + was);
                if (!ok)
                {
                    ShowWarn("清空回收站", "没清成功：可能被占用，或权限不够。");
                    return;
                }
                try { Icons.Forget("shell:::{645FF040-5081-101B-9F08-00AA002F954E}"); } catch (Exception __ex) { Log.Swallow(__ex); }
                W.BinIcon.Sync(0);
                Icons.Forget(W.BinIcon.ShellPath);
                if (_h.CountText != null) _h.CountText.Text = "回收站已清空";
                _h.Refresh();
            }
            catch (Exception ex)
            {
                Log.Write("empty bin " + ex.Message);
                ShowWarn("清空回收站", ex.Message);
            }
        }

    internal void ShowWarn(string title, string text)
        {
            _h.SuppressDeactivate = true;
            try { System.Windows.MessageBox.Show(_h.OwnerWindow, text, title, MessageBoxButton.OK, MessageBoxImage.Warning); }
            finally { _h.SuppressDeactivate = false; }
        }

    internal void DeleteItem(FileItem it)
        {
            if (it.IsDir)
            {
                MessageBoxResult r = MessageBoxResult.Cancel;
                _h.SuppressDeactivate = true;
                try
                {
                    r = System.Windows.MessageBox.Show(_h.OwnerWindow,
                        "把文件夹「" + it.Name + "」移到回收站？", "删除", MessageBoxButton.OKCancel, MessageBoxImage.Question);
                }
                finally { _h.SuppressDeactivate = false; }
                if (r != MessageBoxResult.OK) return;
            }
            if (W.Recycle(it.Path))
            {
                PushUndo("删除「" + it.Name + "」", new List<string> { it.Path }, new List<string>(), "recycle");
                _h.Refresh();
            }
            else ShowWarn("删除", "删除失败，文件可能正被占用。");
        }

    internal int MoveItemsTo(List<FileItem> items, string destDir, string destLabel, bool deferRefresh = false, List<string> track = null)
        {
            ConflictCtx ctx = new ConflictCtx();
            UndoRec rec = new UndoRec();
            rec.Label = "移动到 " + destLabel;
            int n = 0, skip = 0;
            foreach (FileItem it2 in items)
            {
                if (it2 == null || it2.Virtual != null || string.IsNullOrEmpty(it2.Path)) continue;
                if (string.IsNullOrEmpty(destDir)) continue;
                if (!File.Exists(it2.Path) && !Directory.Exists(it2.Path)) continue;
                if (_h.IsSameFolder(it2.Path, destDir)) { skip++; continue; }
                if (Directory.Exists(it2.Path) && IsUnder(destDir, it2.Path)) { skip++; continue; }
                string finalPath;
                if (MovePath(it2.Path, destDir, ctx, out finalPath))
                {
                    n++;
                    rec.From.Add(it2.Path);
                    rec.To.Add(finalPath);
                    if (track != null) track.Add(finalPath);   // v136: 调用方可拿到落盘后的新路径
                }
                else if (ctx.Cancelled) break;
                else skip++;
            }
            Log.Write("move items " + n + " -> " + destDir + " skip=" + skip + " cancel=" + ctx.Cancelled);
            if (n > 0 && rec.From.Count > 0)
            {
                _h.Undo.Add(rec);
                while (_h.Undo.Count > 20) _h.Undo.RemoveAt(0);
            }
            if (_h.CountText != null)
                _h.CountText.Text = n > 0 ? ("已移动 " + n + " 项 → " + destLabel) : ("没有移动（跳过 " + skip + " 项）");
            if (n == 0 && !ctx.Cancelled && !string.IsNullOrEmpty(ctx.LastError))
                _h.ShowToast("移动失败：" + ctx.LastError, 5200, "源文件仍在原处");
            if (!deferRefresh) _h.Refresh();
            return n;
        }

    internal bool MovePath(string src, string destDir, ConflictCtx ctx, out string finalPath)
        {
            finalPath = null;
            try
            {
                Directory.CreateDirectory(destDir);
                bool isDir = Directory.Exists(src);
                string name = System.IO.Path.GetFileName(src);
                string dst = System.IO.Path.Combine(destDir, name);
                if (string.Equals(dst, src, StringComparison.OrdinalIgnoreCase)) return false;
                if (isDir && (dst.TrimEnd('\\') + "\\").StartsWith(src.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) { Log.Write("guard src-inside " + src + " -> " + dst); return false; }
                bool exists = isDir ? Directory.Exists(dst) : File.Exists(dst);
                if (exists)
                {
                    string policy = ctx.Policy;
                    if (policy == null)
                    {
                        bool remember;
                        policy = AskConflict(name, isDir, out remember);
                        if (remember && policy != "cancel") ctx.Policy = policy;
                    }
                    if (policy == "cancel") { ctx.Cancelled = true; return false; }
                    if (policy == "skip") return false;
                    if (policy == "rename") dst = UniquePath(destDir, name);
                    else if (policy == "replace")
                    {
                        if (isDir) return false;
                        try { DeleteFileForce(dst); } catch (Exception __ex) { Log.Swallow(__ex); }
                        if (File.Exists(dst)) return false;
                    }
                }
                try { MoveEntryWithVolumeFallback(src, dst, isDir); }
                catch (Exception ex)
                {
                    ctx.LastError = ex.Message;
                    Log.Write("move path fail " + src + " -> " + dst + " " + ex.Message);
                    return false;
                }
                finalPath = dst;
                NoteSelfWriteIfDesktop(destDir, dst);
                Tags.Move(src, dst);
                Classify.MoveOverride(_h.Settings, src, dst);
                CanvasStore.MigrateKey(src, dst);   // v136: 改名/移动后画布分组跟随
                return true;
            }
            catch (Exception ex)
            {
                ctx.LastError = ex.Message;
                Log.Write("move path " + src + " " + ex.Message);
                return false;
            }
        }

    internal void BrowseMoveTo(List<FileItem> items)
        {
            try
            {
                IntPtr owner = new System.Windows.Interop.WindowInteropHelper(_h.OwnerWindow).Handle;
                _h.SuppressDeactivate = true;
                string pick;
                try { pick = W.PickFolder(owner, "移动到哪个文件夹", _h.DesktopPath); }
                finally { _h.SuppressDeactivate = false; }
                if (string.IsNullOrEmpty(pick)) { Log.Write("browse move cancel"); return; }
                MoveItemsTo(items, pick, System.IO.Path.GetFileName(pick));
                _h.RememberDest(pick);
            }
            catch (Exception ex) { Log.Write("browse move " + ex.Message); }
        }

    internal string AskConflict(string name, bool isDir, out bool remember)
        {
            remember = false;
            string res = "cancel";
            Window w = new Window();
            w.Title = "已有同名项目";
            w.WindowStyle = WindowStyle.None;
            w.ResizeMode = ResizeMode.NoResize;
            w.AllowsTransparency = true;
            w.Background = Brushes.Transparent;
            w.ShowInTaskbar = false;
            w.Topmost = true;
            w.Owner = _h.OwnerWindow;
            w.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            w.Width = 420;
            w.SizeToContent = SizeToContent.Height;
            System.Windows.Media.TextOptions.SetTextFormattingMode(w, System.Windows.Media.TextFormattingMode.Display);
            System.Windows.Media.RenderOptions.SetClearTypeHint(w, System.Windows.Media.ClearTypeHint.Enabled);

            Border card = new Border();
            card.Background = UiTheme.Bg2;
            card.BorderBrush = Ui.Br(LegacyHex.X7FB4FF);
            card.BorderThickness = new Thickness(1.5);
            card.CornerRadius = new CornerRadius(Ui.RLg);
            card.Padding = new Thickness(20);
            StackPanel sp = new StackPanel();
            card.Child = sp;

            TextBlock t1 = Ui.Txt("目标里已经有同名的" + (isDir ? "文件夹" : "文件") + "：", Ui.FsLabel, Ui.Br(LegacyHex.XAEBDD3), FontWeights.Normal);
            t1.TextWrapping = TextWrapping.Wrap;
            sp.Children.Add(t1);
            TextBlock t2 = Ui.Txt(name, Ui.FsBody, Ui.Br(LegacyHex.XEAF1FF), FontWeights.SemiBold);
            t2.TextWrapping = TextWrapping.Wrap;
            t2.Margin = new Thickness(0, 8, 0, 16);
            sp.Children.Add(t2);

            WrapPanel bp = new WrapPanel();
            bp.HorizontalAlignment = HorizontalAlignment.Right;
            sp.Children.Add(bp);
            if (!isDir) bp.Children.Add(ConflictButton("替换", delegate { res = "replace"; w.Close(); }));
            bp.Children.Add(ConflictButton("跳过", delegate { res = "skip"; w.Close(); }));
            bp.Children.Add(ConflictButton("自动改名", delegate { res = "rename"; w.Close(); }));
            bp.Children.Add(ConflictButton("取消本次", delegate { res = "cancel"; w.Close(); }));

            CheckBox cb = new CheckBox();
            cb.Content = "本次全部这样处理";
            cb.Foreground = UiTheme.Text2;
            cb.Margin = new Thickness(0, 14, 0, 0);
            sp.Children.Add(cb);

            w.Content = card;
            w.KeyDown += delegate(object s2, KeyEventArgs e2)
            {
                if (e2.Key == Key.Escape) { res = "cancel"; w.Close(); }
            };
            _h.SuppressDeactivate = true;
            try { w.ShowDialog(); }
            finally { _h.SuppressDeactivate = false; }
            remember = cb.IsChecked == true;
            return res;
        }

    internal Button ConflictButton(string text, Action act)
        {
            Button b = new Button();
            b.Content = text;
            b.Margin = new Thickness(8, 0, 0, 0);
            b.Padding = new Thickness(14, 6, 14, 6);
            b.Foreground = Brushes.White;
            b.Background = Ui.Br(LegacyHex.X2EFFFFFF);
            b.BorderThickness = new Thickness(0);
            b.Cursor = System.Windows.Input.Cursors.Hand;
            b.Click += delegate { act(); };
            return b;
        }

    internal void AddUndoMenuItem(ContextMenu cm)
        {
            try
            {
                if (_h.Undo.Count == 0) return;
                UndoRec rec = _h.Undo[_h.Undo.Count - 1];
                _h.AddMenuItem(cm, "撤销：" + rec.Label, delegate { UndoLast(); });
                cm.Items.Add(new Separator());
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
        }

        /// <summary>v76: 启动时把最近 20 条撤销记录从 undo.json 装回内存栈</summary>
    internal void LoadUndoStore()
        {
            try
            {
                List<string> ls = UndoStore.Lines();
                int start = Math.Max(0, ls.Count - 20);
                for (int i = start; i < ls.Count; i++)
                {
                    string k, lb;
                    List<string> f, t;
                    if (!Core.UndoFromLine(ls[i], out k, out lb, out f, out t)) continue;
                    UndoRec rec = new UndoRec();
                    rec.Kind = k;
                    rec.Label = lb;
                    rec.From.AddRange(f);
                    rec.To.AddRange(t);
                    _h.Undo.Add(rec);
                }
                if (_h.Undo.Count > 0) Log.Write("undo load n=" + _h.Undo.Count);
            }
            catch (Exception ex) { Log.Write("undo load fail " + ex.Message); }
        }

    /// <summary>v61: 统一入栈（后台线程调用也安全）</summary>
    internal void PushUndo(string label, List<string> from, List<string> to, string kind)
        {
            Action act = delegate
            {
                UndoRec rec = new UndoRec();
                rec.Label = label;
                rec.Kind = kind;
                rec.From.AddRange(from);
                rec.To.AddRange(to);
                _h.Undo.Add(rec);
                while (_h.Undo.Count > 20) _h.Undo.RemoveAt(0);
                UndoStore.Push(rec.Kind, rec.Label, rec.From, rec.To);   // v76: 同步落盘
                Log.Write("undo push " + kind + ": " + label + " n=" + to.Count);
            };
            try
            {
                if (_h.Dispatcher.CheckAccess()) act();
                else _h.Dispatcher.Invoke(act);
            }
            catch (Exception ex) { Log.Write("undo push fail " + ex.Message); }
        }

    internal void UndoLast()
        {
            string dk, dl;
            List<string> df, dt;
            bool diskHad = UndoStore.Pop(out dk, out dl, out df, out dt);   // v76: 落盘栈同步弹出
            UndoRec rec = null;
            if (_h.Undo.Count > 0)
            {
                rec = _h.Undo[_h.Undo.Count - 1];
                _h.Undo.RemoveAt(_h.Undo.Count - 1);
            }
            else if (diskHad)
            {
                rec = new UndoRec();
                rec.Kind = dk;
                rec.Label = dl;
                rec.From.AddRange(df);
                rec.To.AddRange(dt);
                Log.Write("undo from disk " + rec.Label + " n=" + rec.To.Count);
            }
            if (rec == null) return;

            // v75: 删除的撤销 = 从回收站还原
            if (rec.Kind == "recycle")
            {
                int back = W.RestoreFromBin(rec.From);
                Log.Write("undo " + rec.Label + " (restore) n=" + back);
                if (_h.CountText != null) _h.CountText.Text = "已还原：" + rec.Label + "（" + back + " 项）";
                _h.Refresh();
                return;
            }

            // v61: 复制/解压/压缩的撤销 = 删掉本次产物
            if (rec.Kind == "copy" || rec.Kind == "extract" || rec.Kind == "compress")
            {
                int del = 0;
                for (int i = rec.To.Count - 1; i >= 0; i--)
                {
                    string t = rec.To[i];
                    try
                    {
                        if (File.Exists(t)) { File.Delete(t); del++; }
                        else if (Directory.Exists(t)) { Directory.Delete(t, true); del++; }
                    }
                    catch (Exception ex) { Log.Write("undo del fail " + t + " " + ex.Message); }
                }
                Log.Write("undo " + rec.Label + " (delete) n=" + del);
                if (_h.CountText != null) _h.CountText.Text = "已撤销：" + rec.Label + "（删除新建 " + del + " 项）";
                _h.Refresh();
                return;
            }

            int n = 0;
            List<string> leftFrom = new List<string>();
            List<string> leftTo = new List<string>();
            for (int i = rec.From.Count - 1; i >= 0; i--)
            {
                string from = rec.From[i];
                string to = rec.To[i];
                bool isDir = Directory.Exists(to);
                if (!isDir && !File.Exists(to)) continue;
                string dir = System.IO.Path.GetDirectoryName(from);
                if (string.IsNullOrEmpty(dir)) continue;
                string dst = System.IO.Path.Combine(dir, System.IO.Path.GetFileName(from));
                try
                {
                    if (File.Exists(dst) || Directory.Exists(dst)) dst = UniquePath(dir, System.IO.Path.GetFileName(from));
                    try { MoveEntryWithVolumeFallback(to, dst, isDir); }
                    catch (Exception ex)
                    {
                        Log.Write("undo fail " + to + " " + ex.Message);
                        leftFrom.Add(from); leftTo.Add(to);
                        continue;
                    }
                    Tags.Move(to, dst);
                    Classify.MoveOverride(_h.Settings, to, dst);
                    CanvasStore.MigrateKey(to, dst);   // v136: 撤销移动也迁移画布分组
                    n++;
                }
                catch (Exception ex)
                {
                    Log.Write("undo fail " + to + " " + ex.Message);
                    leftFrom.Add(from); leftTo.Add(to);
                }
            }
            if (leftFrom.Count > 0) PushUndo(rec.Label, leftFrom, leftTo, "move");
            Log.Write("undo " + rec.Label + " n=" + n);
            if (_h.CountText != null) _h.CountText.Text = n > 0 ? ("已撤销：" + rec.Label) : "撤销失败（目标可能已被占用）";
            _h.Refresh();
        }

    internal static bool IsUnder(string child, string parent)
        {
            try
            {
                string c = System.IO.Path.GetFullPath(child).TrimEnd('\\');
                string p = System.IO.Path.GetFullPath(parent).TrimEnd('\\');
                return c.StartsWith(p + "\\", StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool GetVolumePathName(string lpszFileName, StringBuilder lpszVolumePathName, int cchBufferLength);

    internal static string VolumeRootOf(string path)
    {
        try
        {
            string full = System.IO.Path.GetFullPath(path);
            string probe = (File.Exists(full) || Directory.Exists(full)) ? full : System.IO.Path.GetDirectoryName(full);
            if (string.IsNullOrEmpty(probe)) probe = full;
            StringBuilder sb = new StringBuilder(600);
            if (GetVolumePathName(probe, sb, sb.Capacity)) return sb.ToString();
        }
        catch (Exception ex) { Log.Write("volume root " + path + " " + ex.Message); }
        try { return System.IO.Path.GetPathRoot(System.IO.Path.GetFullPath(path)) ?? ""; } catch { return ""; }
    }

    /// <summary>源和目标是否真的不在同一个卷（只有真跨卷才允许“复制+删源”兜底）</summary>
    internal static bool IsCrossVolume(string src, string dst)
    {
        string a = VolumeRootOf(src);
        string b = VolumeRootOf(dst);
        if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
        return !string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }

    internal static void ClearReadOnly(string path)
    {
        try
        {
            FileAttributes a = File.GetAttributes(path);
            if ((a & FileAttributes.ReadOnly) == 0) return;
            File.SetAttributes(path, a & ~FileAttributes.ReadOnly);
        }
        catch (Exception ex) { Log.Write("clear readonly " + path + " " + ex.Message); }
    }

    internal static bool IsReparse(string path)
    {
        try { return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0; }
        catch { return false; }
    }

    internal static void DeleteFileForce(string file)
    {
        ClearReadOnly(file);
        File.Delete(file);
    }

    /// <summary>递归删除：先清只读属性，遇到符号链接/挂载点只删链接本身，绝不跟进去删目标内容</summary>
    internal static void DeleteTreeForce(string dir)
    {
        if (!IsReparse(dir))
        {
            foreach (string f in Directory.GetFiles(dir)) DeleteFileForce(f);
            foreach (string d in Directory.GetDirectories(dir)) DeleteTreeForce(d);
        }
        ClearReadOnly(dir);
        Directory.Delete(dir, false);
    }

    /// <summary>同卷移动：直接 Move；只有真跨卷才“复制+删源”；同卷移动失败原样抛出，绝不留下副本</summary>
    internal static void MoveEntryWithVolumeFallback(string src, string dst, bool isDir)
    {
        try
        {
            if (isDir) Directory.Move(src, dst);
            else File.Move(src, dst);
        }
        catch (Exception moveEx)
        {
            bool cross = IsCrossVolume(src, dst);
            Log.Write("move fail " + src + " -> " + dst + " cross=" + cross + " " + moveEx.GetType().Name + ": " + moveEx.Message);
            if (!cross) throw;
            if (isDir) { CopyDirInto(src, dst); DeleteTreeForce(src); }
            else { File.Copy(src, dst, false); DeleteFileForce(src); }
        }
    }

    /// <summary>复制到目标目录（保留来源）。微信这类虚拟文件来源用复制，不能移动它们的临时文件。</summary>
    internal static bool CopyTo(string src, string destDir)
        {
            try
            {
                Directory.CreateDirectory(destDir);
                string dst = UniquePath(destDir, System.IO.Path.GetFileName(src));
                if (Directory.Exists(src)) CopyDirInto(src, dst);
                else File.Copy(src, dst, false);
                return true;
            }
            catch (Exception ex)
            {
                Log.Write("copy " + src + " -> " + destDir + " " + ex.Message);
                return false;
            }
        }

    internal static void CopyDirInto(string srcDir, string dstDir)
        {
            Directory.CreateDirectory(dstDir);
            foreach (string f in Directory.GetFiles(srcDir))
                File.Copy(f, System.IO.Path.Combine(dstDir, System.IO.Path.GetFileName(f)), false);
            foreach (string d in Directory.GetDirectories(srcDir))
                CopyDirInto(d, System.IO.Path.Combine(dstDir, System.IO.Path.GetFileName(d)));
        }

    internal static string UniquePath(string dir, string name)
        {
            return PathUtil.UniquePath(dir, name);
    }
}
