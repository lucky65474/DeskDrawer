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

// v156: 视图/排序薄壳——逻辑在 SortViewController(L4)；本文件保留同签名转发与 ISortViewHost 宿主实现。
partial class DrawerWindow
{
    SortViewController _sortCtl;
    SortViewController SortCtl { get { if (_sortCtl == null) _sortCtl = new SortViewController(this); return _sortCtl; } }

    int EffectiveViewMode() { return SortCtl.EffectiveViewMode(); }
    SortMode CurrentSort() { return SortCtl.CurrentSort(); }
    void SetSort(string kind, bool desc) { SortCtl.SetSort(kind, desc); }
    void OpenSortMenu() { SortCtl.OpenSortMenu(); }
    void SetView(int mode) { SortCtl.SetView(mode); }
    void OpenViewMenuAt(Point sc) { SortCtl.OpenViewMenuAt(sc); }
    void OpenSortMenuAt(Point sc) { SortCtl.OpenSortMenuAt(sc); }
    string ViewBtnLabel() { return SortCtl.ViewBtnLabel(); }
    void OpenViewBarMenu(Point sc) { SortCtl.OpenViewBarMenu(sc); }
    void ApplyViewMode(bool rebuild) { SortCtl.ApplyViewMode(rebuild); }
    string ViewLabel() { return SortCtl.ViewLabel(); }
    string ViewGlyphCode() { return SortCtl.ViewGlyphCode(); }
    internal static string ViewGlyphCodeOf(int mode) { return SortViewController.ViewGlyphCodeOf(mode); }
    static string FmtBytes(long n) { return SortViewController.FmtBytes(n); }
    static bool IsShortcutItem(FileItem it) { return SortViewController.IsShortcutItem(it); }
    static string ItemSizeText(FileItem it) { return SortViewController.ItemSizeText(it); }
    static string ItemWhenText(FileItem it) { return SortViewController.ItemWhenText(it); }

    Settings ISortViewHost.Settings { get { return _app != null ? _app.S : null; } }
    int ISortViewHost.Tab { get { return _tab; } }
    string ISortViewHost.ShelfDir { get { return _shelfDir; } }
    int ISortViewHost.ViewMode { get { return _viewMode; } }
    void ISortViewHost.SetViewMode(int mode) { _viewMode = mode; }
    void ISortViewHost.ClearLastSignature() { _lastSig = null; }
    void ISortViewHost.ApplyWrapView(int mode) { if (_wrap != null) _wrap.SetView(mode); }
    void ISortViewHost.SetViewButtonText(string text) { if (_viewBtnTxt != null) _viewBtnTxt.Text = text; }
    void ISortViewHost.SetViewIcon(string code) { if (_viewGlyph != null) _viewGlyph.Text = code; }
    void ISortViewHost.RefreshAfterSort() { Refresh(RebuildFx.Sort); }
    void ISortViewHost.RefreshAfterView() { Refresh(RebuildFx.View); }
    void ISortViewHost.Grace(int ms) { Grace(ms); }
    void ISortViewHost.GraceAfterMenu() { GraceAfterMenu(); }
    void ISortViewHost.ScrollTop() { if (_scroll != null) _scroll.ScrollToVerticalOffset(0); }
    void ISortViewHost.PulseSortButton() { PulseSortButton(); }
    void ISortViewHost.SetFlyCheckBottom(bool v) { _flyCheckBottom = v; }
    Point ISortViewHost.MouseToScreen() { return PointToScreen(Mouse.GetPosition(this)); }
    void ISortViewHost.OpenFlyout(ContextMenu cm, Point pt) { OpenFlyout(cm, pt); }
    void ISortViewHost.AddMenuCheck(ContextMenu cm, string text, bool check, Action act) { AddMenuCheck(cm, text, check, act); }
    void ISortViewHost.AddMenuIconCheck(ContextMenu cm, string text, string glyph, bool check, Action act) { AddMenuIconCheck(cm, text, glyph, check, act); }
}
