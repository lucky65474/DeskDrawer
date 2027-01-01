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

// v157: 键盘导航薄壳——逻辑在 NavController(L4)；本文件只保留卡片鼠标事件入口与 INavHost 宿主实现。
partial class DrawerWindow
{
    NavController _navCtl;
    NavController NavCtl { get { if (_navCtl == null) _navCtl = new NavController(this); return _navCtl; } }

    int NavIndex() { return NavCtl.NavIndex(); }
    FileItem NavItem() { return NavCtl.NavItem(); }
    void NavOpen() { NavCtl.NavOpen(); }
    void NavDelete() { NavCtl.NavDelete(); }

    int INavHost.ItemCount { get { return _items.Count; } }
    FileItem INavHost.ItemAt(int i) { return _items[i]; }
    string INavHost.NavKey { get { return _navKey; } }
    IEnumerable<string> INavHost.SelectedKeys { get { return _sel; } }
    int INavHost.SelectedCount { get { return _sel.Count; } }
    int INavHost.NavTarget(int cur, int dCol, int dRow) { return _wrap.NavTarget(cur, dCol, dRow); }
    bool INavHost.IsSelected(FileItem it) { return IsSelected(it); }
    void INavHost.ClearSelection() { _sel.Clear(); _selTab.Clear(); }
    void INavHost.SelectKey(string key) { SelAdd(key); }
    void INavHost.SetNavKey(string key) { _navKey = key; }
    void INavHost.SetMulti(bool v) { _multi = v; }
    void INavHost.ApplySelectionVisual() { ApplySelectionVisual(); }
    void INavHost.FocusKey(string key) { FocusKey(key); }
    Border INavHost.CardOf(string key)
    {
        if (_cards == null) return null;
        Border nb;
        if (!_cards.TryGetValue(key, out nb)) return null;
        return nb;
    }
    void INavHost.PostUiLoaded(Action act) { Dispatcher.BeginInvoke(DispatcherPriority.Loaded, act); }
    void INavHost.OpenShelfDir(string path) { _shelfDir = path; Refresh(); }
    string INavHost.ShelfPath { get { return _app != null && _app.S != null ? _app.S.ShelfPath : null; } }
    int INavHost.Tab { get { return _tab; } }
    void INavHost.DeleteSelection() { DeleteSelection(); }
    void INavHost.DeleteItem(FileItem it) { DeleteItem(it); }

    CardMouseController _cardMouseCtl;
    CardMouseController CardMouseCtl { get { if (_cardMouseCtl == null) _cardMouseCtl = new CardMouseController(this); return _cardMouseCtl; } }
    void OnCardMouseDown(Border b, FileItem it, MouseButtonEventArgs e) { CardMouseCtl.OnCardMouseDown(b, it, e); }
    void OnCardMouseUp(FileItem it, MouseButtonEventArgs e) { CardMouseCtl.OnCardMouseUp(it, e); }
    void OnCardMouseMove(Border b, FileItem it, MouseEventArgs e) { CardMouseCtl.OnCardMouseMove(b, it, e); }
}
