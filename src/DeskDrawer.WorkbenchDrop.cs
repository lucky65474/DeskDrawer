using System;
using System.Collections.Generic;
using System.IO;

// v136-wb-drop: 工作台拖放落点 / 动作路由（纯逻辑，SelfTest 可断言；不碰磁盘、不碰 WPF）
sealed class WbDropTarget
{
    public string Kind;      // canvas | shelf | blank
    public string Scope;     // canvas: CanvasStore.ScopeApp / ScopeFile
    public string CanvasId;  // canvas: 画布 id / FilterUngrouped
    public string Dir;       // shelf: 收纳盒目录
    public string Label;     // 展示名
}

sealed class WbDropDecision
{
    public bool Accept;
    public string Action = "reject";
    public string Dir;
    public string Scope;
    public string CanvasId;  // null = 未分组
    public string Label = "";
    public string Hint = "";
    public List<FileItem> Items = new List<FileItem>();
    public List<FileItem> MoveOut = new List<FileItem>();
}

static class WorkbenchDropRouter
{
    internal const string ActReject = "reject";
    internal const string ActGroup = "group";
    internal const string ActGroupClear = "group-clear";
    internal const string ActMoveGroup = "move-group";
    internal const string ActMove = "move";
    internal const string ActCopy = "copy";

    /// <summary>path 是否位于 dir 之下（不含相等）</summary>
    internal static bool UnderDir(string path, string dir)
    {
        if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(dir)) return false;
        try
        {
            string p = System.IO.Path.GetFullPath(path).TrimEnd('\\');
            string d = System.IO.Path.GetFullPath(dir).TrimEnd('\\');
            if (p.Length <= d.Length) return false;
            return p.StartsWith(d + "\\", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception) { return false; }
    }

    /// <summary>path 本身或它的直接父目录 == dir（判断「已在这个收纳盒里」）</summary>
    internal static bool SameDirAs(string path, string dir)
    {
        if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(dir)) return false;
        try
        {
            string p = path.TrimEnd('\\');
            string d = dir.TrimEnd('\\');
            if (string.Equals(p, d, StringComparison.OrdinalIgnoreCase)) return true;
            string par = System.IO.Path.GetDirectoryName(p);
            return par != null && string.Equals(par.TrimEnd('\\'), d, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception) { return false; }
    }

    internal static string LeafLabel(string dir)
    {
        if (string.IsNullOrEmpty(dir)) return "";
        string s = dir.TrimEnd('\\');
        int i = s.LastIndexOf('\\');
        return i >= 0 && i + 1 < s.Length ? s.Substring(i + 1) : s;
    }

    internal static WbDropDecision Reject(string hint)
    {
        WbDropDecision d = new WbDropDecision();
        d.Action = ActReject;
        d.Hint = hint ?? "";
        return d;
    }

    /// <summary>工作台内部拖动（瓦片 / 选中组）落到目标上的决策</summary>
    internal static WbDropDecision RouteInternal(List<FileItem> items, WbDropTarget t, bool ctrl, string shelfRoot)
    {
        if (t == null) return Reject("没有可放置的位置");
        if (items == null || items.Count == 0) return Reject("没有可移动的项");
        if (t.Kind == "shelf")
        {
            if (string.IsNullOrEmpty(t.Dir)) return Reject("这个落点无效");
            WbDropDecision d = new WbDropDecision();
            d.Dir = t.Dir;
            d.Label = string.IsNullOrEmpty(t.Label) ? LeafLabel(t.Dir) : t.Label;
            foreach (FileItem it in items)
            {
                if (it == null || it.Virtual != null || string.IsNullOrEmpty(it.Path)) continue;
                if (SameDirAs(it.Path, t.Dir)) continue;
                d.Items.Add(it);
            }
            if (d.Items.Count == 0) return Reject("已经在这个收纳盒里");
            d.Accept = true;
            d.Action = ctrl ? ActCopy : ActMove;
            return d;
        }
        if (t.Kind == "canvas")
        {
            if (t.Scope != CanvasStore.ScopeApp && t.Scope != CanvasStore.ScopeFile) return Reject("无效的画布");
            bool clear = string.IsNullOrEmpty(t.CanvasId) || t.CanvasId == CanvasStore.FilterUngrouped;
            if (!clear && CanvasStore.Find(t.Scope, t.CanvasId) == null) return Reject("画布已不存在");
            WbDropDecision d = new WbDropDecision();
            d.Scope = t.Scope;
            d.CanvasId = clear ? null : t.CanvasId;
            d.Label = clear ? "未分组" : CanvasStore.NameFor(t.Scope, t.CanvasId);
            bool fileScope = t.Scope == CanvasStore.ScopeFile;
            foreach (FileItem it in items)
            {
                if (it == null) continue;
                string sc = PathUtil.ItemScope(it);
                if (sc != t.Scope) continue;
                if (fileScope && !string.IsNullOrEmpty(shelfRoot) && UnderDir(it.Path, shelfRoot)) { d.MoveOut.Add(it); continue; }
                d.Items.Add(it);
            }
            if (d.Items.Count == 0 && d.MoveOut.Count == 0)
                return Reject(fileScope ? "这些项目不属于文件画布" : "这些项目不属于应用画布");
            d.Accept = true;
            if (d.MoveOut.Count > 0) d.Action = ActMoveGroup;
            else d.Action = clear ? ActGroupClear : ActGroup;
            d.Hint = d.Action == ActMoveGroup ? "先移到桌面，再归入画布" : "";
            return d;
        }
        return Reject("拖到收纳盒或画布");
    }

    /// <summary>外部拖入（OLE）落到目标上的决策；仅收纳盒接收</summary>
    internal static WbDropDecision RouteExternal(WbDropTarget t, bool ctrl, bool allowMove, bool allowCopy)
    {
        if (t == null) return Reject("工作台只接受拖入收纳盒");
        if (t.Kind == "shelf")
        {
            if (string.IsNullOrEmpty(t.Dir)) return Reject("这个落点无效");
            if (ctrl)
            {
                if (!allowCopy) return Reject("当前拖放源只允许移动（请松开 Ctrl）");
            }
            else if (!allowMove && !allowCopy) return Reject("当前拖放源不允许移动或复制");
            WbDropDecision d = new WbDropDecision();
            d.Accept = true;
            d.Dir = t.Dir;
            d.Label = string.IsNullOrEmpty(t.Label) ? LeafLabel(t.Dir) : t.Label;
            bool copy = ctrl || !allowMove;
            d.Action = copy ? ActCopy : ActMove;
            return d;
        }
        if (t.Kind == "canvas") return Reject("外部文件不能加入画布，请拖到收纳盒");
        return Reject("工作台只接受拖入收纳盒");
    }
}
