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
    ScrollStateController _scrollStateCtl;
    ScrollStateController ScrollStateCtl { get { if (_scrollStateCtl == null) _scrollStateCtl = new ScrollStateController(this); return _scrollStateCtl; } }

    string ScrollKeyNow() { return ScrollStateCtl.ScrollKeyNow(); }
    void SaveScrollNow() { ScrollStateCtl.SaveScrollNow(); }
    void MarkScrollRestore() { ScrollStateCtl.MarkScrollRestore(); }
    void ForceScrollRestore() { ScrollStateCtl.ForceScrollRestore(); }
    void ApplyScrollRestore() { ScrollStateCtl.ApplyScrollRestore(); }
    void RestoreScrollNow() { ScrollStateCtl.RestoreScrollNow(); }



void ApplyScrollRestoreRetry() { ScrollStateCtl.ApplyScrollRestoreRetry(); }
void SnapScrollToRow() { ScrollStateCtl.SnapScrollToRow(); }
// v171-tabctl: 切页/数据加载/快捷转发迁入 L4 TabDataController，此处仅留懒建与转发
TabDataController _tabDataCtl;
TabDataController TabDataCtl
{
    get { if (_tabDataCtl == null) _tabDataCtl = new TabDataController(this); return _tabDataCtl; }
}

void SetZonePage(int tab)
{
    if (_zoneGlow != null) { _zoneGlow.SetPage(tab); Log.Write("zone glow page=" + tab); }
}

void ApplyWrapView(int mode)
{
    if (_wrap != null) _wrap.SetView(mode);
}

void SetTab(int index) { TabDataCtl.SetTab(index); }

public void BenchLoad(string dir) { TabDataCtl.BenchLoad(dir); }

public void Refresh() { TabDataCtl.Refresh(); }

public void Refresh(RebuildFx fx) { TabDataCtl.Refresh(fx); }

static List<FileItem> LoadAll() { return TabDataController.LoadAll(DesktopPath); }

static List<FileItem> LoadShelfDeep(string dir) { return TabDataController.LoadShelfDeep(dir); }

static List<FileItem> LoadItems(string dir) { return TabDataController.LoadItems(dir); }

static bool IsHiddenOrSystem(string path) { return TabDataController.IsHiddenOrSystem(path); }

static bool HitQuery(FileItem it, string q) { return TabDataController.HitQuery(it, q); }

internal static string PyInitialsOf(string s) { return TabDataController.PyInitialsOf(s); }

internal int PickerMove(List<FileItem> items, string destDir, string destLabel) { return TabDataCtl.PickerMove(items, destDir, destLabel); }

internal void PickerCopy(List<FileItem> items, string destDir, string destLabel) { TabDataCtl.PickerCopy(items, destDir, destLabel); }

internal void Toast(string msg, int ms = 3000, string sub = null) { TabDataCtl.Toast(msg, ms, sub); }

internal bool IsPinned(string dir) { return TabDataCtl.IsPinned(dir); }

internal void TogglePin(string dir) { TabDataCtl.TogglePin(dir); }

internal static bool SamePath(string a, string b) { return TabDataController.SamePath(a, b); }

internal Settings Settings { get { return _app == null ? null : _app.S; } }

internal void AfterPicker() { TabDataCtl.AfterPicker(); }


AutoCollapseController _autoCollapseCtl;
AutoCollapseController AutoCollapseCtl { get { if (_autoCollapseCtl == null) _autoCollapseCtl = new AutoCollapseController(this); return _autoCollapseCtl; } }

void IdleTick() { AutoCollapseCtl.IdleTick(); }

int CursorDistanceToWindowPx() { return AutoCollapseCtl.CursorDistanceToWindowPx(); }

internal static int LeaveDelayMs(int distPx, int edgePx, int farPx, int msEdge, int msMid, int msFar, bool hovered)
{
    return AutoCollapseController.LeaveDelayMs(distPx, edgePx, farPx, msEdge, msMid, msFar, hovered);
}

    // ================= v84b 离开意图判定 =================
    // 旧版只要 MouseLeave 一个 tick（200ms）就收，鼠标一离开抽屉右缘去点别处就消失。
    // 新规则：按「鼠标离窗口多远」分档要不同的连续在外时长，距离越近越宽容；
    // 光标回到抽屉或自身弹层立刻清零，不会误收。
    int _leaveAt;        // 第一次判定「在外面」的 TickCount（0 = 在里头）
    int _leaveDistPx;    // 最近一次测到的光标到窗口边缘距离（物理像素）
    // v141: 恢复离开即收（用户 2026-12-27）：不再等 8s 空闲；按离窗距离分档，离开越远收得越快
    const int AutoOpenGraceMs = 700;
    int _autoTouchAt;    // 最近一次交互（悬停/按键/Grace 保活动作）的 TickCount
    bool _kbActivity;    // v127: 最近一次真实输入是键盘/输入法（指针移动后清除）——键盘用户不自动收
bool _composing;     // v129: IME 组字中；组字期间不触发搜索/快捷键
    bool _kbHoldLogged;

/// <summary>除抽屉自身、已选清单、右缘拉手之外，是否还有可见子窗口</summary>
bool ChildDialogOpen() { return AutoCollapseCtl.ChildDialogOpen(); }

/// <summary>解压：ownFolder=true 解到同名文件夹，否则解到压缩包所在目录；解完静默只刷新</summary>
// ================= v40 进度 / 剪贴板 / 复制 =================
    ToastProgressController _toastProgCtl;
    ToastProgressController ToastProgCtl { get { if (_toastProgCtl == null) _toastProgCtl = new ToastProgressController(this); return _toastProgCtl; } }
    void BuildProgressPanel() { ToastProgCtl.BuildProgressPanel(); }
    void ShowToast(string msg, int ms = 3000, string sub = null) { ToastProgCtl.ShowToast(msg, ms, sub); }


    WindowLifecycleController _lifeCtl;
    WindowLifecycleController LifeCtl { get { if (_lifeCtl == null) _lifeCtl = new WindowLifecycleController(this); return _lifeCtl; } }
    internal void AddOverlay(UIElement e) { LifeCtl.AddOverlay(e); }
    internal void RemoveOverlay(UIElement e) { LifeCtl.RemoveOverlay(e); }
    void InstallMouseHook() { LifeCtl.InstallMouseHook(); }
    void FocusContent() { LifeCtl.FocusContent(); }
    void ResetPanelState() { LifeCtl.ResetPanelState(); }
    public void CloseDrawer() { LifeCtl.CloseDrawer(); }

WatchController _watchCtl;
WatchController WatchCtl { get { if (_watchCtl == null) _watchCtl = new WatchController(this); return _watchCtl; } }

void SetupWatchers() { WatchCtl.SetupWatchers(); }

void Debounce() { WatchCtl.Debounce(); }

void UpdateTabHover(DragEventArgs e) { WatchCtl.UpdateTabHover(e); }

void CancelTabHover() { WatchCtl.CancelTabHover(); }


// ---------- v43 第一批：筛选 / 新角标 / 悬停展开 / 外部变更 ----------
void BuildFilterChips() { WatchCtl.BuildFilterChips(); }

public void ExternalChanged() { WatchCtl.ExternalChanged(); }

public void OpenDrawer(bool activate) { OpenCtl.OpenDrawer(activate); QaScheduleLaunchFx(); }

// v198-openctl: 开抽屉主流程迁入 L4 DrawerOpenController；壳保留同签名转发、懒建字段与玻璃/抓屏桥接
DrawerOpenController _openCtl;
DrawerOpenController OpenCtl { get { if (_openCtl == null) _openCtl = new DrawerOpenController(this); return _openCtl; } }

void StartGlassAndCapture() { SurfaceInitCtl.StartGlassAndCapture(); }

    // v279: 桌面新文件自动打开——打开抽屉、清掉搜索/筛选、切到文件页并定位选中新文件
    int _suppressOpenPromptsUntil;
    internal bool OpenPromptsSuppressed() { return unchecked(_suppressOpenPromptsUntil - Environment.TickCount) > 0; }

    internal void OpenDesktopNewFiles(List<string> paths) { OpenDesktopNewItems(paths, null, null); }

    /// <summary>v1.2.2-locate: 桌面根新增文件/文件夹 → 打开文件页、清除搜索/筛选/画布筛选、定位首位并滚到首排；
    /// 首个是「新建文件夹」时进入内联重命名。paths 已按检测顺序（sequence）排序。</summary>
    internal void OpenDesktopNewItems(List<string> paths, List<bool> isFolder, List<bool> isNewFolder)
    {
        try
        {
            if (paths == null || paths.Count == 0) return;
            if (!LocateShouldOpen(_app == null ? null : _app.S)) return;
            int ti = -1;
            string target = null;
            bool tFolder = false;
            bool tNew = false;
            for (int i = 0; i < paths.Count; i++)
            {
                string p = paths[i];
                if (string.IsNullOrEmpty(p)) continue;
                bool isDir = isFolder != null && i < isFolder.Count && isFolder[i];
                if (!WatchController.IsDirectChildOf(p, DesktopPath)) continue;
                if (isDir ? !Directory.Exists(p) : !File.Exists(p)) continue;
                ti = i; target = p; tFolder = isDir;
                tNew = isDir && isNewFolder != null && i < isNewFolder.Count && isNewFolder[i];
                break;
            }
            if (target == null) return;
            bool autoRename = LocateAutoRenameFor(tFolder, tNew);
            _suppressOpenPromptsUntil = unchecked(Environment.TickCount + 1800);
            _locatePreserve = true;
            try
            {
                bool needOpen = !IsVisible || _wbOpen;
                if (needOpen)
                {
                    _pendingSelectPath = null;
                    _pendingRenamePath = null;
                    OpenDrawer(false);
                }
                // 清空搜索 / 类型筛选 / 标签筛选 / 画布筛选
                if (_search != null && _search.Text.Length > 0) _search.Text = "";
                if (_filter != FilterKind.All || _tagFilter != null)
                {
                    _filter = FilterKind.All;
                    _tagFilter = null;
                    UpdateFilterVisual();
                }
                _canvasFilter = "";
                _canvasFilterScope = "";
                if (_searchScope != "all") { _searchScope = "all"; UpdateSearchScopeVisual(); }
                SetLocateHint(target, tFolder, autoRename);
                _pendingSelectPath = target;
                _pendingRenamePath = autoRename ? target : null;
                if (_tab != 1) SetTab(1);
                else
                {
                    _lastSig = null;
                    Refresh();
                }
                Log.Write("auto open new items n=" + paths.Count + " target=" + Path.GetFileName(target)
                    + " kind=" + (tFolder ? "folder" : "file") + " newfolder=" + (tNew ? "1" : "0")
                    + " autoRename=" + (autoRename ? "1" : "0") + " tab=" + _tab + " idx=" + ti);
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate { UpdateLocatePill(); }));
            }
            finally { _locatePreserve = false; }
        }
        catch (Exception ex) { Log.Swallow(ex); }
    }

    /// <summary>v76: 开抽屉时的落点焦点——内容区滚动器，而不是搜索框（否则 Ctrl+Z 被 TextBox 抢走）</summary>





    WindowStateController _winStateCtl;
    WindowStateController WinStateCtl { get { if (_winStateCtl == null) _winStateCtl = new WindowStateController(this); return _winStateCtl; } }
    public void OnPinnedChanged() { WinStateCtl.OnPinnedChanged(); }
    void SetPinned(bool value) { WinStateCtl.SetPinned(value); }
    void UpdateAppBarReserve() { WinStateCtl.UpdateAppBarReserve(); }
    internal void OnHideInCaptureChanged() { WinStateCtl.OnHideInCaptureChanged(); }
    void ApplyPinVisual() { WinStateCtl.ApplyPinVisual(); }
    public void OnGameModeChanged()
    {
        WinStateCtl.OnGameModeChanged();
        if (_wbChromeCtl != null)
        {
            try { _wbChromeCtl.RefreshDockGame(); }
            catch (Exception __ex) { Log.Swallow(__ex); }
        }
    }
    void ApplyGameVisual() { WinStateCtl.ApplyGameVisual(); }

    SelfTestHooksController _selfTestHooksCtl;
    SelfTestHooksController SelfTestHooksCtl { get { if (_selfTestHooksCtl == null) _selfTestHooksCtl = new SelfTestHooksController(this); return _selfTestHooksCtl; } }
    public void ScrollSelfTest() { SelfTestHooksCtl.ScrollSelfTest(); }
    public void SwitchSelfTest() { SelfTestHooksCtl.SwitchSelfTest(); }
    public void LeaveSelfTest() { SelfTestHooksCtl.LeaveSelfTest(); }
    public void ViewSelfTest() { SelfTestHooksCtl.ViewSelfTest(); }
}
