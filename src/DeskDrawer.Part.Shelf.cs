using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

// v167: Part.Shelf.cs -> L4 ShelfController 薄壳；壳保留格子/容器字段（Part.UI.cs、Part.Footer.cs）与对外入口。
partial class DrawerWindow
{
    ShelfController _shelfCtl;
    ShelfController ShelfCtl { get { if (_shelfCtl == null) _shelfCtl = new ShelfController(this); return _shelfCtl; } }

    public static bool IsAppItem(FileItem it) { return PathUtil.IsAppItem(it); }
    string ShelfViewKey() { return ShelfCtl.ShelfViewKey(); }
    bool SearchBusy() { return ShelfCtl.SearchBusy(); }
    string CurrentDir() { return ShelfCtl.CurrentDir(); }
    void GoUpShelf() { ShelfCtl.GoUpShelf(); }
    MenuItem MakeSubItem(string text, string dir, string kind) { return ShelfCtl.MakeSubItem(text, dir, kind); }
    void CreateNewAndRename(string dir, string kind) { ShelfCtl.CreateNewAndRename(dir, kind); }
    string CreateNew(string dir, string kind) { return ShelfCtl.CreateNew(dir, kind); }
    List<string> ShelfOrderList() { return ShelfCtl.ShelfOrderList(); }
    List<string> ShelfPinList() { return ShelfCtl.ShelfPinList(); }
    bool ShelfPinned(string name) { return ShelfCtl.ShelfPinned(name); }
    void SetShelfPinned(string dir, bool on) { ShelfCtl.SetShelfPinned(dir, on); }
    void MoveShelfOrder(string name, int delta) { ShelfCtl.MoveShelfOrder(name, delta); }
    void StartShelfSize(string dir) { ShelfCtl.StartShelfSize(dir); }
    void SetShelfSizeText(string dir, string text) { ShelfCtl.SetShelfSizeText(dir, text); }
    void WalkShelf(string dir, ref long bytes, ref int items) { ShelfCtl.WalkShelf(dir, ref bytes, ref items); }
    string FmtShelfSize(long bytes) { return ShelfCtl.FmtShelfSize(bytes); }
    void RebuildShelfBar() { ShelfCtl.RebuildShelfBar(); }
    void ScrollActiveShelfChipIntoView(int tries) { ShelfCtl.ScrollActiveShelfChipIntoView(tries); }
    Border ShelfChip(string label, string dir, bool real) { return ShelfCtl.ShelfChip(label, dir, real); }
    void CreateShelf() { ShelfCtl.CreateShelf(); }
    void RenameShelf(string dir) { ShelfCtl.RenameShelf(dir); }
    void AskShelfName(string dir) { ShelfCtl.AskShelfName(dir); }
    void DeleteShelf(string dir) { ShelfCtl.DeleteShelf(dir); }
    void MoveOne(string path, string destDir) { ShelfCtl.MoveOne(path, destDir); }
    void SetOverride(string path, string mode) { ShelfCtl.SetOverride(path, mode); }
    void MoveAllToShelf() { ShelfCtl.MoveAllToShelf(); }
    void ShowMoveAllConfirm() { ShelfCtl.ShowMoveAllConfirm(); }
    void HideMoveAllConfirm() { ShelfCtl.HideMoveAllConfirm(); }
    bool ConfirmMoveAll() { return ShelfCtl.ConfirmMoveAll(); }
    void RunMoveAllConfirmed() { ShelfCtl.RunMoveAllConfirmed(); }
    void DoMoveAll(List<FileItem> items) { ShelfCtl.DoMoveAll(items); }
    public static bool MoveTo(string src, string destDir) { return ShelfController.MoveTo(src, destDir); }
}
