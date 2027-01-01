using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

/// <summary>v176-wbnavctl: 工作台筛选按钮视觉、打字即搜、键盘快捷键（Esc 三层/撤销/全选/复制剪切粘贴/重命名/删除/Enter 打开；v224 去掉方向键与帮助），L4，壳字段经 IWorkbenchNavHost 读写。</summary>
sealed class WorkbenchNavController
{
    readonly IWorkbenchNavHost _h;

    internal WorkbenchNavController(IWorkbenchNavHost h) { _h = h; }

    internal static bool WbSelectable(FileItem it) { return it != null && it.Key != null; }

    internal void UpdateWbFilterVisual()
    {
        if (_h.WbFilterBtn == null) return;
        bool on = _h.Filter != FilterKind.All || !string.IsNullOrEmpty(_h.TagFilter);
        _h.WbFilterBtn.Background = on ? UiTheme.AccentTint : Brushes.Transparent;
        if (_h.WbFilterGlyph != null) _h.WbFilterGlyph.Foreground = on ? UiTheme.Accent : UiTheme.Text2;
        string name = _h.Filter == FilterKind.Folder ? "文件夹" : _h.Filter == FilterKind.Doc ? "文档" : _h.Filter == FilterKind.Image ? "图片" : _h.Filter == FilterKind.Video ? "视频" : _h.Filter == FilterKind.Archive ? "压缩包" : "全部";
        _h.WbFilterBtn.ToolTip = "筛选：" + name + (string.IsNullOrEmpty(_h.TagFilter) ? "" : " · 标签 #" + _h.TagFilter) + "（点击选择）";
    }

    // ================= 工作台：键盘 / 打字即搜 =================

    internal bool WbPreviewText(TextCompositionEventArgs e)
    {
        if (_h.WbSearchBox == null || _h.WbSearchBox.IsKeyboardFocusWithin) return false;
        if (Keyboard.Modifiers != ModifierKeys.None) return false;
        string t = e.Text;
        if (string.IsNullOrEmpty(t)) return false;
        if (char.IsControl(t[0])) return false;
        _h.WbSearchBox.Focus();
        _h.WbSearchBox.Text = (_h.WbSearchBox.Text ?? "") + t;
        _h.WbSearchBox.CaretIndex = _h.WbSearchBox.Text.Length;
        Log.Write("workbench type-to-search '" + t + "'");
        return true;
    }

    internal static string WbEscAction(bool searchHasText, bool hasSelection)
    {
        if (searchHasText) return "clear-search";
        if (hasSelection) return "clear-selection";
        return "close";
    }

    string WbShortcutOf(string id)
    {
        try
        {
            IDrawerHost a = _h.App;
            return a != null && a.S != null ? a.S.GetShortcut(id) : KeyMap.DefaultOf(id);
        }
        catch (Exception __ex) { Log.Swallow(__ex); return KeyMap.DefaultOf(id); }
    }

    internal bool WbHandleKey(KeyEventArgs e)
    {
        if (e.Key == Key.ImeProcessed || e.ImeProcessedKey != Key.None) return false;
        bool searchOn = _h.WbSearchBox != null && _h.WbSearchBox.IsKeyboardFocusWithin;
        string act = WbLayout.WbKeyPlan(KeyMap.EventKey(e), Keyboard.Modifiers, searchOn, WbShortcutOf);
        if (act == "close")
        {
            string escAct = WbEscAction(_h.WbSearchBox != null && !string.IsNullOrEmpty(_h.WbSearchBox.Text), _h.Sel.Count > 0);
            if (escAct == "clear-search")
            {
                _h.WbSearchBox.Text = "";
                return true;
            }
            if (escAct == "clear-selection")
            {
                _h.Sel.Clear();
                _h.SelTab.Clear();
                _h.Multi = false;
                try { _h.ApplySelectionVisual(); } catch (Exception __ex) { Log.Swallow(__ex); }
                _h.UpdateWbSelVisual();
                _h.UpdateWbBar();
                _h.Grace(2000);
                Log.Write("workbench esc -> clear selection");
                return true;
            }
            Log.Write("workbench esc -> close drawer");
            _h.CloseDrawer();
            return true;
        }
        if (act == "search")
        {
            if (_h.WbSearchBox != null) { _h.WbSearchBox.Focus(); _h.WbSearchBox.SelectAll(); }
            return true;
        }
        if (act == "undo") { _h.UndoLast(); return true; }
        if (act == "all") { WbSelectAll(); return true; }
        if (act == "copy" || act == "cut")
        {
            List<FileItem> si = _h.WbSelItems();
            if (si.Count > 0) _h.ClipboardSelectionItems(si, act == "cut");
            return true;
        }
        if (act == "paste")
        {
            string pd = _h.WbShelfDir ?? _h.App.S.ShelfPath;
            _h.PasteClipboardTo(pd, _h.ShortDirName(pd));
            return true;
        }
        if (act == "rename")
        {
            List<FileItem> rn = _h.WbSelItems();
            if (rn.Count == 1) _h.BeginInlineRename(rn[0]);
            else if (rn.Count > 1) _h.BatchRename();
            return true;
        }
        if (act == "open") { WbNavOpen(); return true; }
        if (act == "delete")
        {
            if (_h.Sel.Count > 0) _h.DeleteSelection();
            return true;
        }
        if (act == "swallow") return true;
        return false;
    }


    internal void WbSelectAll()
    {
        _h.Sel.Clear();
        _h.SelTab.Clear();
        foreach (FileItem it in _h.WbItemsAll)
        {
            if (!WbSelectable(it)) continue;
            if (_h.WbTiles.ContainsKey(it.Key)) _h.SelAdd(it.Key);
        }
        _h.Multi = _h.Sel.Count > 0;
        try { _h.ApplySelectionVisual(); } catch (Exception __ex) { Log.Swallow(__ex); }
        _h.UpdateWbSelVisual();
        _h.UpdateWbBar();
        _h.Grace(4000);
        Log.Write("workbench select all n=" + _h.Sel.Count);
    }

    internal void WbNavOpen()
    {
        FileItem it = null;
        if (_h.WbNavKey != null)
        {
            for (int i = 0; i < _h.WbItemsAll.Count; i++)
                if (_h.WbItemsAll[i] != null && _h.WbItemsAll[i].Key == _h.WbNavKey) { it = _h.WbItemsAll[i]; break; }
            if (it == null) it = _h.FindItem(_h.WbNavKey);
        }
        if (it == null) return;
        _h.Grace(4000);
        Log.Write("workbench nav open " + it.Name);
        if (it.IsDir && it.Virtual == null && _h.WbShelfDir != null
            && it.Path.StartsWith(_h.App.S.ShelfPath, StringComparison.OrdinalIgnoreCase))
        {
            _h.WbShelfDir = it.Path;
            _h.RebuildWorkbench();
        }
        else
        {
            try { ShellOpen.OpenItem(it); } catch (Exception ex) { Log.Write("workbench nav open fail " + ex.Message); }
        }
    }
}
