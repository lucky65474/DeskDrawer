using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

// v168: Part.Menus.cs -> L4 MenusController 薄壳；壳保留同名转发（静态/实例）与 IMenusHost 显式实现（ShellContracts.cs）。
partial class DrawerWindow
{
    MenusController _menusCtl;
    MenusController MenusCtl { get { if (_menusCtl == null) _menusCtl = new MenusController(this); return _menusCtl; } }

    internal ContextMenu MakeHostMenu() { return MenusCtl.MakeHostMenu(); }
    internal ContextMenu BuildNewMenu(string dd) { return MenusCtl.BuildNewMenu(dd); }
    internal void OpenFlyout(ContextMenu sub, Point screenPx) { MenusCtl.OpenFlyout(sub, screenPx); }
    internal void ArmMenu(ContextMenu cm) { MenusCtl.ArmMenu(cm); }
    internal ContextMenu MakeShelfMenu(string dir) { return MenusCtl.MakeShelfMenu(dir); }
    internal ContextMenu MakeItemMenu(FileItem it) { return MenusCtl.MakeItemMenu(it); }
    internal ContextMenu MakeZipMenu(List<FileItem> items) { return MenusCtl.MakeZipMenu(items); }
    internal ContextMenu MakeCopyMenu(List<FileItem> items) { return MenusCtl.MakeCopyMenu(items); }
    internal ContextMenu MakeMoveMenu(List<FileItem> items) { return MenusCtl.MakeMoveMenu(items); }
    internal void OpenMovePickerFromMenu(List<FileItem> items, bool copyMode) { MenusCtl.OpenMovePickerFromMenu(items, copyMode); }
    internal ContextMenu MakeDestMenu(List<FileItem> items, bool copyMode) { return MenusCtl.MakeDestMenu(items, copyMode); }
    internal ContextMenu BuildDestMenuForShot(List<FileItem> items, bool copyMode) { return MenusCtl.BuildDestMenuForShot(items, copyMode); }
    internal ContextMenu BuildItemMenuForShot(FileItem it) { return MenusCtl.BuildItemMenuForShot(it); }
    internal static void AddMenuRule(ContextMenu cm) { MenusController.AddMenuRule(cm); }
    internal static void AddMenuGroup(ContextMenu cm, string text) { MenusController.AddMenuGroup(cm, text); }
    internal void RememberDest(string dest) { MenusCtl.RememberDest(dest); }
    internal ContextMenu MakeMoveMenuOld(List<FileItem> items) { return MenusCtl.MakeMoveMenuOld(items); }
    internal static string ColorName(string c) { return MenusController.ColorName(c); }
    internal ContextMenu MakeTagMenu(string path) { return MenusCtl.MakeTagMenu(path); }
    internal void OpenTagMenuAtCursor(string path) { MenusCtl.OpenTagMenuAtCursor(path); }
    internal void OpenShelfTagMenu(string dir) { MenusCtl.OpenShelfTagMenu(dir); }
    internal void PickTagColor(string path) { MenusCtl.PickTagColor(path); }
    internal void SetTagName(string path) { MenusCtl.SetTagName(path); }
    internal ContextMenu CardMenu(FileItem it) { return MenusCtl.CardMenu(it); }
    internal List<FileItem> SelectedItems() { return MenusCtl.SelectedItems(); }
    internal ContextMenu MakeMoveMenuLegacy(List<FileItem> items) { return MenusCtl.MakeMoveMenuLegacy(items); }
    internal static void AddCmd(ContextMenu cm, string id, Action act) { MenusController.AddCmd(cm, id, act); }
    internal static void AddMenuItem(ContextMenu cm, string text, Action act) { MenusController.AddMenuItem(cm, text, act); }
    internal static void AddMenuItem(ContextMenu cm, string text, Action act, string key) { MenusController.AddMenuItem(cm, text, act, key); }
    internal static void AddMenuIcon(ContextMenu cm, string text, string code, Action act) { MenusController.AddMenuIcon(cm, text, code, act); }
    internal static void AddMenuCheck(ContextMenu cm, string text, bool on, Action act) { MenusController.AddMenuCheck(cm, text, on, act); }
    internal static void AddMenuIconCheck(ContextMenu cm, string text, string code, bool on, Action act) { MenusController.AddMenuIconCheck(cm, text, code, on, act); }
    internal void AddSubMenu(ContextMenu cm, string text, string glyph, Func<ContextMenu> make) { MenusCtl.AddSubMenu(cm, text, glyph, make); }
    internal static bool IsOpenMenu(ContextMenu cm) { return MenusController.IsOpenMenu(cm); }
    internal ContextMenu MakeClassMenu(string path) { return MenusCtl.MakeClassMenu(path); }
    internal void SetClassOverride(string path, string cls) { MenusCtl.SetClassOverride(path, cls); }
    internal void OpenChildMenu(ContextMenu parent, MenuItem mi, Func<ContextMenu> make) { MenusCtl.OpenChildMenu(parent, mi, make); }
    internal bool PassFilter(FileItem it) { return MenusCtl.PassFilter(it); }
    internal bool PassFilterCore(FileItem it) { return MenusCtl.PassFilterCore(it); }
    internal static bool ExtIn(string ext, string csv) { return MenusController.ExtIn(ext, csv); }
    internal static bool IsNewItem(FileItem it) { return MenusController.IsNewItem(it); }
}
