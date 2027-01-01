// v205-cardactionsctl: 卡片收尾（发光/回收站计时/拖拽计数/批量删除/全选/格式列表/短目录名/分组头/内容签名）——从 Part.Cards.cs 拆出的 L4 控制器
using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

sealed class CardActionsController
{
    ICardActionsHost _h;
    internal CardActionsController(ICardActionsHost h) { _h = h; }

// 发光分两套（v20）：固定时整段常亮；未固定时只有鼠标还在抽屉里才亮
internal void RefreshGlow()
    {
        if (_h.Glow == null) return;
        bool on = _h.DragGlowWant && (_h.Pinned || _h.ShellWindow.IsMouseOver);
        _h.Glow.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        _h.Glow.Opacity = on ? 0.85 : 0;
    }

// 未固定时：鼠标离开抽屉 200ms 自动收回拉手（v20）
/// <summary>每 3 秒看一次回收站项数，档位变了就换图标并刷新自己的卡片（v28）</summary>
internal void BinTick()
    {
        try
        {
            int n = W.BinCount();
            if (n < 0) return;
            if (!W.BinIcon.Sync(n)) return;
            Icons.Forget(W.BinIcon.ShellPath);
            if (_h.IsVisible) _h.Refresh();
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

/// <summary>v99: 拖过来的项数（FileDrop 优先，其次内部 DragKeys）</summary>
internal int DragCount(IDataObject data)
{
    try
    {
        if (data == null) return 1;
        if (data.GetDataPresent(DataFormats.FileDrop))
        {
            string[] ds = data.GetData(DataFormats.FileDrop) as string[];
            if (ds != null && ds.Length > 0) return ds.Length;
        }
        if (data.GetDataPresent(_h.DragKeysFormat))
        {
            string[] ks = data.GetData(_h.DragKeysFormat) as string[];
            if (ks != null && ks.Length > 0) return ks.Length;
        }
    }
    catch (Exception __ex) { Log.Swallow(__ex); }
    return 1;
}

/// <summary>v61: 多选批量删除（统一一次确认，走回收站）</summary>
internal void DeleteSelection()
    {
        List<FileItem> list = new List<FileItem>();
        foreach (string k in _h.Sel)
        {
            FileItem mi = _h.FindItem(k);
            if (mi != null && mi.Virtual == null) list.Add(mi);
        }
        if (list.Count == 0) return;
        MessageBoxResult r = MessageBoxResult.Cancel;
        _h.SuppressDeactivate = true;
        try
        {
            r = System.Windows.MessageBox.Show(_h.ShellWindow,
                "把选中的 " + list.Count + " 项移到回收站？", "删除", MessageBoxButton.OKCancel, MessageBoxImage.Question);
        }
        finally { _h.SuppressDeactivate = false; }
        if (r != MessageBoxResult.OK) return;
        int n = 0;
        List<string> gone = new List<string>();
        foreach (FileItem mi in list)
        {
            try { if (W.Recycle(mi.Path)) { n++; gone.Add(mi.Path); } } catch (Exception __ex) { Log.Swallow(__ex); }
        }
        if (n > 0) _h.PushUndo("删除 " + n + " 项 → 回收站", gone, new List<string>(), "recycle");
        Log.Write("delete sel n=" + n + "/" + list.Count);
        _h.ClearSelection();
        _h.Refresh();
    }

/// <summary>v61: 全选当前页（跳过虚拟项）</summary>
internal void SelectAllItems()
    {
        _h.Sel.Clear();
        foreach (FileItem it2 in _h.Items)
        {
            if (it2 == null || it2.Virtual != null) continue;
            _h.Sel.Add(it2.Key);
        }
        _h.Multi = _h.Sel.Count > 0;
        _h.Rebuild();
        Log.Write("select all n=" + _h.Sel.Count);
    }

internal static string FormatList(IDataObject data)
    {
        try { return string.Join("|", data.GetFormats()); }
        catch { return "?"; }
    }

internal string ShortDirName(string dir)
    {
        try
        {
            if (string.Equals(dir.TrimEnd('\\'), PathUtil.DesktopPath.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return "桌面";
            string nm = System.IO.Path.GetFileName(dir.TrimEnd('\\'));
            return string.IsNullOrEmpty(nm) ? dir : nm;
        }
        catch { return dir; }
    }

/// <summary>v66: 只把「影响卡片外观的东西」算进签名——路径/名字/大小/时间/标签色 + 排序/筛选/搜索/视图</summary>
internal string BuildContentSig(List<FileItem> showed)
{
    try
    {
        StringBuilder sb = new StringBuilder(192 + showed.Count * 80);
        sb.Append(_h.Tab).Append('|').Append(_h.CurrentSort().ToString()).Append('|');
        sb.Append((int)_h.Filter).Append('|');
        sb.Append(_h.ViewMode).Append('|').Append(_h.SearchBox == null ? "" : (_h.SearchBox.Text ?? "")).Append('\n');
        sb.Append('|').Append(_h.ActiveCanvasFilter()).Append('|').Append(CanvasStore.Sig(_h.ScopeNow(), showed)).Append('\n');
        for (int i = 0; i < showed.Count; i++)
        {
            FileItem it = showed[i];
            sb.Append(it.Key).Append('\t').Append(it.Name);
            if (!string.IsNullOrEmpty(it.Path))
            {
                try
                {
                    // v251-perf: 元数据已随扫描缓存（MetaLoaded），不再逐项 FileInfo/DirectoryInfo 访问磁盘
                    if (it.MetaLoaded)
                    {
                        if (it.IsDir) sb.Append('\t').Append(it.Modified.Ticks);
                        else sb.Append('\t').Append(it.SizeBytes < 0 ? 0 : it.SizeBytes).Append('\t').Append(it.Modified.Ticks);
                    }
                    else if (it.IsDir)
                    {
                        System.IO.DirectoryInfo di = new System.IO.DirectoryInfo(it.Path);
                        sb.Append('\t').Append(di.Exists ? di.LastWriteTimeUtc.Ticks : 0);
                    }
                    else
                    {
                        System.IO.FileInfo fi = new System.IO.FileInfo(it.Path);
                        sb.Append('\t').Append(fi.Exists ? fi.Length : 0).Append('\t').Append(fi.Exists ? fi.LastWriteTimeUtc.Ticks : 0);
                    }
                }
                catch { sb.Append("\t?"); }
                TagInfo tg = Tags.Get(it.Path);
                if (tg != null && tg.Color != null) sb.Append('\t').Append(tg.Color);
            }
            if (_h.Tab == 1) sb.Append("\t#").Append(Classify.ClassOf(it, _h.App.S));   // v104: 归类变化也要重建
            sb.Append('\n');
        }
        return sb.ToString();
    }
    catch (Exception ex) { Log.Write("sig fail " + ex.Message); return null; }
}
}
