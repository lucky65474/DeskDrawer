// v183-wbdropctl: 工作台拖入/拖放（从 WbShell.cs 拆出的 L4 控制器，纯壳控制器化）
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

sealed class WorkbenchDropController
{
    IWorkbenchDropHost _h;
    internal WorkbenchDropController(IWorkbenchDropHost h) { _h = h; }

    internal void WbDenyToast(string hint)
    {
        int now = Environment.TickCount;
        if (unchecked(now - _h.WbDenyAt) < 1500) return;
        _h.WbDenyAt = now;
        string sub = string.IsNullOrEmpty(hint) ? "拖到收纳盒侧栏或盒画布；应用 / 文件画布不接收" : hint;
        _h.ShowToast("工作台只接受拖入收纳盒", 1800, sub);
        Log.Write("workbench drag deny " + sub);
    }

    internal void WbHintToast(string dir, bool copy)
    {
        string key = (dir ?? "") + (copy ? "|copy" : "|move");
        if (key == _h.WbHintDir && unchecked(Environment.TickCount - _h.WbHintAt) < 1500) return;
        _h.WbHintDir = key;
        _h.WbHintAt = Environment.TickCount;
        _h.ShowToast((copy ? "松开即复制到 → 「" : "松开即放入 → 「") + _h.ShortDirName(dir) + "」", 1800,
            copy ? "当前按住 Ctrl · 松开复制" : "按住 Ctrl 才是复制");
    }

    internal WbDropDecision WbRouteExternal(DragEventArgs e, WbDropTarget t)
    {
        DragDropEffects allowed = e.AllowedEffects;
        bool ctrl = (e.KeyStates & DragDropKeyStates.ControlKey) != 0;
        bool allowMove = (allowed & DragDropEffects.Move) != 0;
        bool allowCopy = (allowed & DragDropEffects.Copy) != 0;
        if (t != null && t.Kind == "shelf" && !Directory.Exists(t.Dir))
            return WorkbenchDropRouter.Reject("收纳盒目录不存在");
        return WorkbenchDropRouter.RouteExternal(t, ctrl, allowMove, allowCopy);
    }

    internal void WbDragOver(DragEventArgs e)
    {
        WbDropTarget t = _h.WbTargetOf(e.OriginalSource);
        WbDropDecision d = WbRouteExternal(e, t);
        e.Handled = true;
        if (!d.Accept)
        {
            e.Effects = DragDropEffects.None;
            WbDenyToast(d.Hint);
            return;
        }
        e.Effects = (d.Action == WorkbenchDropRouter.ActCopy) ? DragDropEffects.Copy : DragDropEffects.Move;
        _h.Grace(60000);
        _h.LastDragOverAt = Environment.TickCount;
        WbHintToast(d.Dir, d.Action == WorkbenchDropRouter.ActCopy);
    }

    internal List<FileItem> WbPathItems(string[] files)
    {
        List<FileItem> list = new List<FileItem>();
        if (files == null) return list;
        foreach (string f in files)
        {
            if (string.IsNullOrEmpty(f)) continue;
            if (!File.Exists(f) && !Directory.Exists(f)) continue;
            list.Add(new FileItem(f, Directory.Exists(f)));
        }
        return list;
    }

    internal void WbDropHandle(DragEventArgs e)
    {
        _h.DropHintLast = null;
        _h.HintPending = null;
        _h.StopDragAids();
        WbDropTarget t = _h.WbTargetOf(e.OriginalSource);
        WbDropDecision d = WbRouteExternal(e, t);
        if (!d.Accept)
        {
            WbDenyToast(d.Hint);
            e.Effects = DragDropEffects.None;
            e.Handled = true;
            return;
        }
        bool move = d.Action == WorkbenchDropRouter.ActMove;
        int n = 0;
        string dir = d.Dir;
        string label = string.IsNullOrEmpty(d.Label) ? _h.ShortDirName(dir) : d.Label;
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            List<FileItem> items = WbPathItems(e.Data.GetData(DataFormats.FileDrop) as string[]);
            if (items.Count > 0)
            {
                if (move)
                {
                    n = _h.MoveItemsTo(items, dir, label, true);   // 冲突问询 / 撤销记录 / 跨盘 / 画布迁移
                }
                else
                {
                    _h.CopyItemsTo(items, dir, label);            // 后台任务结束会 EndProgress + Refresh（工作台随之重建）
                    n = items.Count;
                }
            }
        }
        else if (_h.HasVirtualFiles(e.Data))
        {
            n = _h.DropVirtualFiles(e.Data, dir);
        }
        Log.Write("workbench drop n=" + n + " -> " + dir + " move=" + move);
        if (n > 0) _h.ShowToast((move ? "已移到 " : "已复制到 ") + "「" + label + "」", 4000, (move ? "移动" : "复制") + " " + n + " 项 · 工作台收纳盒");
        _h.GraceSoon();
        if (n > 0)
        {
            if (_h.SelfDrag) _h.DragInternalDropped = true;   // 工作台自己的 OLE 拖放落回盒里：留在工作台
            if (move)
            {
                _h.ClearCutAfterDrop();
                _h.LastSig = null;
                _h.Refresh();
                if (_h.WbOpen) _h.RebuildWorkbench();
            }
            else _h.LastSig = null;
        }
        e.Handled = true;
    }

    internal int WbDropIndexAt(string scope, Point p)
    {
        List<Border> els;
        if (!_h.WbOrderEls.TryGetValue(scope, out els) || els == null || els.Count == 0) return -1;
        for (int i = 0; i < els.Count; i++)
        {
            Border el = els[i];
            if (el == null) continue;
            try
            {
                Point tl = el.TranslatePoint(new Point(0, 0), _h.WbRoot);
                if (p.Y >= tl.Y && p.Y <= tl.Y + el.ActualHeight) return i;
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
        }
        return -1;
    }


    internal WbDropTarget WbTargetOf(object src)
        {
            DependencyObject d = src as DependencyObject;
            int guard = 0;
            string root = _h.App != null && _h.App.S != null ? _h.App.S.ShelfPath : "";
            while (d != null && d != _h.WbRoot && guard++ < 80)
            {
                FrameworkElement fe = d as FrameworkElement;
                if (fe != null)
                {
                    if (fe.Uid != null && fe.Uid.StartsWith("wbdir:", StringComparison.Ordinal))
                    {
                        string dir = fe.Uid.Substring(6);
                        WbDropTarget t = new WbDropTarget();
                        t.Kind = "shelf";
                        t.Dir = dir;
                        t.Label = (!string.IsNullOrEmpty(root) && string.Equals(dir.TrimEnd('\\'), root.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                            ? "全部收纳" : _h.ShortDirName(dir);
                        return t;
                    }
                    if ((fe.Tag as string) == "wbCard")
                    {
                        for (int i = 0; i < _h.WbDropEls.Count; i++)
                        {
                            if (!object.ReferenceEquals(_h.WbDropEls[i], fe)) continue;
                            WbDropTarget t = new WbDropTarget();
                            t.Kind = "canvas";
                            t.Scope = _h.WbDropScopes[i];
                            t.CanvasId = _h.WbDropIds[i];
                            t.Label = (t.CanvasId == CanvasStore.FilterUngrouped) ? "未分组" : CanvasStore.NameFor(t.Scope, t.CanvasId);
                            return t;
                        }
                    }
                }
                try { d = VisualTreeHelper.GetParent(d); } catch (Exception) { d = null; }
            }
            return null;
        }
}
