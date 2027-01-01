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

partial class DrawerWindow
{
public static string DesktopPath
    {
        get { return PathUtil.DesktopPath; }
    }

// v77.9：最近一次 Rebuild 的命中数（用于「没找到」提示）
int _shownCount;

    // v204-rebuildctl: 内容重建（搜索范围/排序/分组/画布/空态/滚动恢复/PostRebuild 调度）迁入 L4 ContentRebuildController
    void Rebuild() { ContentRebuildCtl.Rebuild(); }
    void Rebuild(RebuildFx fx) { ContentRebuildCtl.Rebuild(fx); }

    ContentRebuildController _rebuildCtl;
    ContentRebuildController ContentRebuildCtl { get { if (_rebuildCtl == null) _rebuildCtl = new ContentRebuildController(this); return _rebuildCtl; } }

    // v201-cardvisualctl: Rebuild 收尾/聚焦/提示/卡片视觉同步迁入 L4 CardVisualController
    void PostRebuild(int gen) { CardVisualCtl.PostRebuild(gen); }
    void FocusKey(string key) { CardVisualCtl.FocusKey(key); }

    CardVisualController _cardVisualCtl;
    CardVisualController CardVisualCtl { get { if (_cardVisualCtl == null) _cardVisualCtl = new CardVisualController(this); return _cardVisualCtl; } }

ShelfCrumbController _shelfCrumbCtl;
ShelfCrumbController ShelfCrumbCtl { get { if (_shelfCrumbCtl == null) _shelfCrumbCtl = new ShelfCrumbController(this); return _shelfCrumbCtl; } }
void UpdateMultiVisual() { ShelfCrumbCtl.UpdateMultiVisual(); }
void UpdateShelfTitle() { ShelfCrumbCtl.UpdateShelfTitle(); }
void UpdateHint() { ShelfCrumbCtl.UpdateHint(); }
string ParentDir(string dir) { return ShelfCrumbCtl.ParentDir(dir); }

void SetTip(FrameworkElement el, object content) { CardVisualCtl.SetTip(el, content); }

    // v203-cardbuildctl: 卡片构建（四视图/图标/标签/改名框/悬停预览目标）迁入 L4 CardBuildController
    FrameworkElement MakeCard(FileItem it) { return CardBuildCtl.MakeCard(it); }

    CardBuildController _cardBuildCtl;
    CardBuildController CardBuildCtl { get { if (_cardBuildCtl == null) _cardBuildCtl = new CardBuildController(this); return _cardBuildCtl; } }

    /// <summary>v199: MakeCard 尾部（多选圆圈 / 拖入落盘 / 卡片注册）迁入 L4 CardTailController</summary>
    void MakeCardTail(Border b, Grid g, FileItem it, int mode) { CardTailCtl.MakeCardTail(b, g, it, mode); }

    // v199-cardtailctl: MakeCard 尾部构建迁入 L4 CardTailController；壳保留同签名转发与懒建字段
    CardTailController _cardTailCtl;
    CardTailController CardTailCtl { get { if (_cardTailCtl == null) _cardTailCtl = new CardTailController(this); return _cardTailCtl; } }


// v201-cardvisualctl: 查找/选中判定/单卡视觉刷新迁入 L4 CardVisualController
FileItem FindItem(string key) { return CardVisualCtl.FindItem(key); }
bool IsSelected(FileItem it) { return CardVisualCtl.IsSelected(it); }
void ApplyOneCardVisual(string key) { CardVisualCtl.ApplyOneCardVisual(key); }

// v52：剪切态（跨页一致）——视觉、底栏、粘贴、Esc 都围绕这三份状态
ClipboardController _clipCtl;
ClipboardController ClipCtl { get { if (_clipCtl == null) _clipCtl = new ClipboardController(this); return _clipCtl; } }

bool IsCutPath(string path) { return ClipCtl.IsCutPath(path); }
void RefreshCutVisual() { ClipCtl.RefreshCutVisual(); }
void ClearCutState(bool quiet) { ClipCtl.ClearCutState(quiet); }
void ClearCutAfterDrop() { ClipCtl.ClearCutAfterDrop(); }
void SyncClipState() { ClipCtl.SyncClipState(); }
internal static string ClipStatusText(string target, int n, bool cut) { return ClipboardController.ClipStatusText(target, n, cut); }
void PasteTargetHint(string label) { ClipCtl.PasteTargetHint(label); }

SelectionController _selCtl;
SelectionController SelCtl { get { if (_selCtl == null) _selCtl = new SelectionController(this); return _selCtl; } }

void UpdateSelSizeAsync() { SelCtl.UpdateSelSizeAsync(); }
long CalcPathSize(string path) { return SelCtl.CalcPathSize(path); }
void UpdateCountText() { SelCtl.UpdateCountText(); }
void ApplySelectionVisual() { SelCtl.ApplySelectionVisual(); }
void SelAdd(string key) { SelCtl.SelAdd(key); }
void SelRemove(string key) { SelCtl.SelRemove(key); }
bool NeedPick() { return SelCtl.NeedPick(); }
void EnsurePick() { SelCtl.EnsurePick(); }
void UpdatePickList() { SelCtl.UpdatePickList(); }
Border MakePickRow(FileItem it) { return SelCtl.MakePickRow(it); }
void ClearSelection() { SelCtl.ClearSelection(); }
void ToggleSel(FileItem it) { SelCtl.ToggleSel(it); }
public void SetMulti(bool on) { SelCtl.SetMulti(on); }

    // v205-cardactionsctl: 卡片收尾（发光/回收站计时/拖拽计数/批量删除/全选/格式列表/短目录名/分组头/内容签名）迁入 L4 CardActionsController
    void RefreshGlow() { CardActionsCtl.RefreshGlow(); }
    void BinTick() { CardActionsCtl.BinTick(); }
    int DragCount(IDataObject data) { return CardActionsCtl.DragCount(data); }
    void DeleteSelection() { CardActionsCtl.DeleteSelection(); }
    void SelectAllItems() { CardActionsCtl.SelectAllItems(); }
    static string FormatList(IDataObject data) { return CardActionsController.FormatList(data); }
    string ShortDirName(string dir) { return CardActionsCtl.ShortDirName(dir); }
    string BuildContentSig(List<FileItem> showed) { return CardActionsCtl.BuildContentSig(showed); }

    CardActionsController _cardActionsCtl;
    CardActionsController CardActionsCtl { get { if (_cardActionsCtl == null) _cardActionsCtl = new CardActionsController(this); return _cardActionsCtl; } }

}
