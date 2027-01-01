// v158: 重命名控制器薄壳（逻辑全部在 DeskDrawer.RenameController.cs；字段声明仍在各 partial）。
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

partial class DrawerWindow : IRenameHost
{
    RenameController _renameCtl;
    RenameController RenameCtl { get { if (_renameCtl == null) _renameCtl = new RenameController(this); return _renameCtl; } }

    void BeginRename(FileItem it) { RenameCtl.BeginRename(it); }
    void HideRename() { RenameCtl.HideRename(); }
    void CommitRename() { RenameCtl.CommitRename(); }
    void CancelPendingRename() { RenameCtl.CancelPendingRename(); }
    string CommitInlineRename() { return RenameCtl.CommitInlineRename(); }
    void BeginInlineRename(FileItem it) { RenameCtl.BeginInlineRename(it); }
    void RenameSelectedInline() { RenameCtl.RenameSelectedInline(); }
    void UpdateRenameCounter() { RenameCtl.UpdateRenameCounter(); }
    void BeginInlineFocus(string key) { RenameCtl.BeginInlineFocus(key); }
    void CancelInlineRename(bool refreshIfPending) { RenameCtl.CancelInlineRename(refreshIfPending); }
    void BatchRename() { RenameCtl.BatchRename(); }
    void RenameItem(FileItem it) { RenameCtl.RenameItem(it); }

    Settings IRenameHost.Settings { get { return _app != null ? _app.S : null; } }
    Window IRenameHost.OwnerWindow { get { return this; } }
    void IRenameHost.PostToUiInput(Action act) { Dispatcher.BeginInvoke(act, DispatcherPriority.Input); }
    void IRenameHost.PostToUiIdle(Action act) { Dispatcher.BeginInvoke(act, DispatcherPriority.ApplicationIdle); }
    void IRenameHost.ActivateWindow() { Activate(); }
    void IRenameHost.Refresh() { Refresh(); }
    void IRenameHost.ShowWarn(string title, string msg) { ShowWarn(title, msg); }
    void IRenameHost.HoverDockCancel() { HoverDockCancel(true); }
    FileItem IRenameHost.FindItem(string key) { return FindItem(key); }
    List<FileItem> IRenameHost.SelectedItems() { return SelectedItems(); }
    void IRenameHost.ClearSelection() { ClearSelection(); }
    void IRenameHost.ShowBatchRename(List<FileItem> items, Action<List<KeyValuePair<string, string>>> done) { BatchRenameBox.Show(this, items, done); }
    TextBox IRenameHost.RenameEdit { get { return _renameEdit; } }
    Border IRenameHost.RenameOverlay { get { return _renameOverlay; } }
    FileItem IRenameHost.RenameItem { get { return _renameItem; } set { _renameItem = value; } }
    DispatcherTimer IRenameHost.RenameDelay { get { return _renameDelay; } set { _renameDelay = value; } }
    FileItem IRenameHost.RenamePending { get { return _renamePending; } set { _renamePending = value; } }
    string IRenameHost.RenamingKey { get { return _renamingKey; } set { _renamingKey = value; } }
    bool IRenameHost.RenameBusy { get { return _renameBusy; } set { _renameBusy = value; } }
    TextBox IRenameHost.RenamePrompt { get { return _renamePrompt; } }
    Border IRenameHost.RenameBox { get { return _renameBox; } }
    TextBlock IRenameHost.RenameCounter { get { return _renameCounter; } }
    Dictionary<string, TextBox> IRenameHost.InlineEdits { get { return _inlineEdits; } }
    Dictionary<string, TextBlock> IRenameHost.NameBlocks { get { return _nameBlocks; } }
    Dictionary<string, TextBlock> IRenameHost.WbNameBlocks { get { return _wbNameBlocks; } }
    Grid IRenameHost.Grid { get { return _grid; } }
    bool IRenameHost.WbOpen { get { return _wbOpen; } }
    Dictionary<string, Border> IRenameHost.Cards { get { return _cards; } }
    Dictionary<string, Border> IRenameHost.WbTiles { get { return _wbTiles; } }
    HashSet<string> IRenameHost.Sel { get { return _sel; } }
    List<UndoRec> IRenameHost.Undo { get { return _undo; } }
    TextBlock IRenameHost.CountText { get { return _count; } }
    string IRenameHost.PendingSelectPath { get { return _pendingSelectPath; } set { _pendingSelectPath = value; } }
    string IRenameHost.PendingRenamePath { get { return _pendingRenamePath; } set { _pendingRenamePath = value; } }
    bool IRenameHost.RefreshPending { get { return _refreshPending; } set { _refreshPending = value; } }
}
