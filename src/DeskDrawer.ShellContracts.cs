using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

/// <summary>v148: 窗口 / 覆盖层 / 动效对装配壳的窄契约；只暴露必需能力，打断 L3/L4 → L5 的反向依赖。</summary>
interface IOverlayHost
{
    void AddOverlay(UIElement overlay);
    void RemoveOverlay(UIElement overlay);
    void RemoveOverlayAnimated(UIElement overlay);
    void OverlayOpenFx(UIElement overlay);
}

interface IMovePickerHost
{
    Settings Settings { get; }
    int PickerMove(List<FileItem> items, string destDir, string destLabel);
    void PickerCopy(List<FileItem> items, string destDir, string destLabel);
    void Toast(string msg, int ms, string sub);
    void AfterPicker();
}

interface IDrawerHost
{
    Settings S { get; }
    bool IsShellWindow(Window w);
    void SwitchTheme(string id);
    void SwitchMaterial(string id);
    void SwitchGlass(int mode);
    void ApplyGameMode();
    void ImportThemeDialog();
    void OpenThemesFolder();
    bool ApplyToggleHotkey(string binding, out string error);
    void ReplaceShelfWatcher();
}

/// <summary>v150: 活动时间线控制器的宿主契约（控制器在 L4，只经此接口访问装配壳）。</summary>
interface IActivityCenterHost
{
    bool IsUiThread { get; }
    void PostToUi(Action act);
    bool OverlayOpen { get; }
    bool IsWorkbenchOpen();
    void CloseWorkbenchForReset();
    void AddOverlay(UIElement overlay);
    void RemoveOverlayAnimated(UIElement overlay);
    void OverlayOpenFx(UIElement overlay);
    Border TcIconButton(string glyph, string tip, Action act);
    Border TcButton(string text, bool primary, Action act);
    Border ScUndoRow(UndoRec rec, string prefix);
    void UndoLast();
    List<UndoRec> LoadUndoHistory(int max);
}


/// <summary>v152: 智能集合中心覆盖层控制器的宿主契约（控制器在 L4，只经此接口访问装配壳）。</summary>
interface ISmartSetCenterHost
{
    bool IsUiThread { get; }
    void PostToUi(Action act);
    bool OverlayOpen { get; }
    Settings Settings { get; }
    Window OwnerWindow { get; }
    void AddOverlay(UIElement overlay);
    void RemoveOverlayAnimated(UIElement overlay);
    void OverlayOpenFx(UIElement overlay);
    Border TcIconButton(string glyph, string tip, Action act);
    Border TcButton(string text, bool primary, Action act);
    void ShowToast(string msg);
    void CloseSettingsCenter();
    void CloseThemeCenter();
    int CurrentTab { get; }
    int CurrentFilter { get; }
    string CurrentTag { get; }
    string CurrentQuery { get; }
    void ApplySmartSetState(int tab, int filter, string tag, string query);
}

/// <summary>v154: 设置中心覆盖层控制器的宿主契约（控制器在 L4，只经此接口访问装配壳）。</summary>
interface ISettingsCenterHost
{
    bool IsUiThread { get; }
    void PostToUi(Action act);
    bool OverlayOpen { get; }
    Settings Settings { get; }
    bool IsWorkbenchOpen();
    void CloseWorkbenchForReset();
    void AddOverlay(UIElement overlay);
    void RemoveOverlayAnimated(UIElement overlay);
    void OverlayOpenFx(UIElement overlay);
    Border TcIconButton(string glyph, string tip, Action act);
    Border TcButton(string text, bool primary, Action act);
    void OpenThemeCenter();
    void OpenOnboardingFromSettings();
    void ChangeShelfLocationInteractive();
    void OpenSettingsRulesFromSettings();
    void OpenSmartSetCenter();
    void OpenActivityCenter();
    void UndoLast();
    int UndoCount { get; }
    UndoRec UndoAt(int index);
    int DiskUndoCount();
    List<UndoRec> LoadUndoHistory(int max);
    void RefreshAfterThumbToggle();
    void SwitchGlass(int mode);
    void OnHideInCaptureChanged();
    void ApplyPointerSettings();
    void HoverDockOnSettingChanged();
    void ApplyDrawerWidth(int w);
    void GraceAfterMenu();
    void ApplyGameMode();
    void RefreshBadges();
    bool ApplyToggleHotkey(string binding, out string error);
}

/// <summary>v156: 视图/排序控制器的宿主契约（控制器在 L4，只经此接口访问装配壳）。</summary>
interface ISortViewHost
{
    Settings Settings { get; }
    int Tab { get; }
    string ShelfDir { get; }
    int ViewMode { get; }
    void SetViewMode(int mode);
    void ClearLastSignature();
    void ApplyWrapView(int mode);
    void SetViewButtonText(string text);
    void SetViewIcon(string code);
    void RefreshAfterSort();
    void RefreshAfterView();
    void Grace(int ms);
    void GraceAfterMenu();
    void ScrollTop();
    void PulseSortButton();
    void SetFlyCheckBottom(bool v);
    Point MouseToScreen();
    void OpenFlyout(ContextMenu cm, Point pt);
    void AddMenuCheck(ContextMenu cm, string text, bool check, Action act);
    void AddMenuIconCheck(ContextMenu cm, string text, string glyph, bool check, Action act);
}

/// <summary>v151: 主题中心控制器的宿主契约（控制器在 L4，只经此接口访问装配壳）。</summary>
interface IThemeCenterHost
{
    bool IsUiThread { get; }
    void PostToUi(Action act);
    bool IsWorkbenchOpen();
    void CloseWorkbenchForReset();
    void ClosePlanForReset();
    void AddOverlay(UIElement overlay);
    void RemoveOverlayAnimated(UIElement overlay);
    void OverlayOpenFx(UIElement overlay);
    void SwitchTheme(string id);
    void ImportThemeDialog();
    void OpenThemesFolder();
    void ReturnToSettingsCenter();
}

/// <summary>v157: 键盘导航控制器的宿主契约（控制器在 L4，只经此接口访问装配壳）。</summary>
interface INavHost
{
    int ItemCount { get; }
    FileItem ItemAt(int i);
    string NavKey { get; }
    IEnumerable<string> SelectedKeys { get; }
    int SelectedCount { get; }
    int NavTarget(int cur, int dCol, int dRow);
    bool IsSelected(FileItem it);
    void ClearSelection();
    void SelectKey(string key);
    void SetNavKey(string key);
    void SetMulti(bool v);
    void ApplySelectionVisual();
    void FocusKey(string key);
    Border CardOf(string key);
    void PostUiLoaded(Action act);
    void OpenShelfDir(string path);
    string ShelfPath { get; }
    int Tab { get; }
    void DeleteSelection();
    void DeleteItem(FileItem it);
}

/// <summary>v158: 重命名控制器（L4）的宿主契约；双重命名层/批量改名的字段与动作经此进出装配壳。</summary>
interface IRenameHost
{
    Settings Settings { get; }
    Window OwnerWindow { get; }
    void PostToUiInput(Action act);
    void PostToUiIdle(Action act);
    void ActivateWindow();
    void Refresh();
    void ShowWarn(string title, string msg);
    void HoverDockCancel();
    FileItem FindItem(string key);
    List<FileItem> SelectedItems();
    void ClearSelection();
    void ShowBatchRename(List<FileItem> items, Action<List<KeyValuePair<string, string>>> done);
    TextBox RenameEdit { get; }
    Border RenameOverlay { get; }
    FileItem RenameItem { get; set; }
    DispatcherTimer RenameDelay { get; set; }
    FileItem RenamePending { get; set; }
    string RenamingKey { get; set; }
    bool RenameBusy { get; set; }
    TextBox RenamePrompt { get; }
    Border RenameBox { get; }
    TextBlock RenameCounter { get; }
    Dictionary<string, TextBox> InlineEdits { get; }
    Dictionary<string, TextBlock> NameBlocks { get; }
    Dictionary<string, TextBlock> WbNameBlocks { get; }
    Grid Grid { get; }
    bool WbOpen { get; }
    Dictionary<string, Border> Cards { get; }
    Dictionary<string, Border> WbTiles { get; }
    HashSet<string> Sel { get; }
    List<UndoRec> Undo { get; }
    TextBlock CountText { get; }
    string PendingSelectPath { get; set; }
    string PendingRenamePath { get; set; }
    bool RefreshPending { get; set; }
}

/// <summary>v159: 悬停预览/缩略图队列控制器（L4）的宿主契约；预览控件与缓存字段留在装配壳，经此进出。</summary>
interface IPreviewHost
{
    HashSet<string> TextPreviewExts { get; }
    Border PreviewBox { get; }
    Popup PreviewPop { get; }
    TextBlock PreviewText { get; }
    Border PreviewImgBox { get; }
    TextBlock PreviewName { get; }
    TextBlock PreviewMeta { get; }
    DispatcherTimer PreviewTimer { get; }
    FileItem PreviewItem { get; set; }
    Dictionary<string, BitmapSource> PreviewCache { get; }
    Dictionary<string, BitmapSource> ThumbCache { get; }
    HashSet<string> ThumbQueued { get; }
    Queue<object[]> ThumbQueue { get; }
    Queue<string> ThumbOrder { get; }
    int ThumbActive { get; set; }
    Dictionary<string, Image> CardImages { get; }
    Dictionary<string, Border> Cards { get; }
    Dictionary<string, Border> WbTiles { get; }
    bool WbOpen { get; }
    List<FileItem> Items { get; }
    ScrollViewer Scroll { get; }
    Window Window { get; }
    bool IsWindowVisible { get; }
    string ItemSizeText(FileItem it);
    string ItemWhenText(FileItem it);
    void Refresh();
    void Grace(int ms);
    void PostUi(Action act);
    void PostUiBackground(Action act);
}

/// <summary>v160: 框选/滚轮/边缘自动滚控制器（L4）的宿主契约；控件与状态字段留在装配壳，经此进出。</summary>
interface IBoxSelectionHost
{
    bool OverlayOpen { get; }
    bool BoxArmed { get; set; }
    bool Boxing { get; set; }
    bool BoxCtrl { get; set; }
    bool BoxSubtract { get; set; }
    bool DragArmed { get; set; }
    bool DragMoved { get; set; }
    bool Multi { get; set; }
    string BoxPressedCard { get; set; }
    bool SuppressCardUp { set; }
    HashSet<string> BoxHit { get; }
    HashSet<string> BoxAdded { get; }
    HashSet<string> Sel { get; }
    Point BoxStartContent { get; set; }
    Point BoxStart { get; set; }
    double WheelFrac { get; set; }
    string RenamingKey { get; }
    Dictionary<string, TextBox> InlineEdits { get; }
    Dictionary<string, Border> Cards { get; }
    Dictionary<string, FileItem> ByKey { get; }
    Grid HostGrid { get; }
    FrameworkElement WrapHost { get; }
    ScrollViewer Scroll { get; }
    System.Windows.Shapes.Rectangle Rubber { get; }
    TextBlock CountText { get; }
    DispatcherTimer AutoScrollTimer { get; set; }
    bool IsAncestor(DependencyObject parent, DependencyObject child);
    bool CaptureHostMouse();
    void ReleaseHostMouse();
    void HoverDockCancel(bool log);
    void EnterWorkbench();
    void CommitInlineRename();
    void ToggleSel(FileItem it);
    void ClearSelection();
    void ApplySelectionVisual();
    void UpdateMultiVisual();
    void UpdateCountText();
    void SelAdd(string key);
    void SelRemove(string key);
    void ClearLocateHint();
}

/// <summary>v161: 悬停放大（Dock 式缩放）控制器（L4）的宿主契约；卡片/列表字段与装配状态留在壳里，经此进出。</summary>
interface IHoverDockHost
{
    Settings HoverSettings { get; }
    bool HoverBlocked(int view);
    bool HoverWbOpen { get; }
    int HoverTab { get; }
    int HoverViewMode { get; }
    Dictionary<string, Border> HoverWbTiles { get; }
    ScrollViewer HoverScroll { get; }
    UIElementCollection HoverWrapChildren { get; }
    Window HoverWindow { get; }
    bool HoverIsVisible { get; }
    FileItem FindItemByKey(string key);
    void HoverGrace(int ms);
    void HoverRefresh();
    void HoverSetTab(int index);
    void HoverEnterWorkbench();
    void HoverApplyDemoView(int view);
    void HoverRowHalo(bool suppress);
}

interface IPlanHost
{
    Settings PlanSettings { get; }
    bool OverlayOpen { get; }
    int PlanTab { get; }
    bool PlanBoxing { get; }
    HashSet<string> PlanSel { get; }
    TextBox PlanSearch { get; }
    Border SuggestBar { get; }
    FrameworkElement PlanRoot { get; set; }
    bool PlanRunning { get; set; }
    bool PlanRulesView { get; set; }
    bool PlanScanning { get; set; }
    bool IsWorkbenchOpen();
    void CloseWorkbenchForReset();
    void AddOverlay(UIElement overlay);
    void RemoveOverlayAnimated(UIElement overlay);
    void OverlayOpenFx(UIElement overlay);
    void Grace(int ms);
    void PostUi(Action act);
    void PostUiInput(Action act);
    Border BarButton(string text, string color, Action onClick);
    void SetTip(FrameworkElement el, object content);
    void UpdateBars();
    void Refresh();
    void ShowToast(string msg, int ms, string sub);
    Window OwnerWindow { get; }
    void AddMenuCheck(ContextMenu cm, string text, bool on, Action act);
    void AddMenuItem(ContextMenu cm, string text, Action act);
    void OpenFlyout(ContextMenu cm, Point p);
    bool PlanMoveOne(string src, string destDir, out string finalPath);
    void PlanPushUndo(string label, List<string> from, List<string> to, string kind);
}

// v163：动作条 / 智能建议条控制器（BarsController）的宿主契约
interface IBarHost
{
    Settings BarSettings { get; }
    Grid BarGrid { get; }
    Border ActionBar { get; set; }
    Border SuggestBar { get; set; }
    int BarTab { get; }
    TextBox BarSearch { get; }
    List<FileItem> BarItems { get; }
    HashSet<string> BarSel { get; }
    bool BarOverlayOpen { get; }
    bool BarBoxing { get; }
    bool FlyCheckBottom { get; set; }
    string SuggestFxSig { get; set; }
    FileItem FindItemByKey(string key);
    void UpdatePlanEntryFromBar();
    void OpenFlyoutBar(ContextMenu cm, Point p);
    void Grace(int ms);
    void DragOutGroupBar(FrameworkElement src, List<FileItem> items);
    void ClipboardSelectionItemsBar(List<FileItem> items, bool cut);
    void BrowseMoveToBar(List<FileItem> items);
    ContextMenu MakeCanvasBarMenuBar(List<FileItem> items);
    ContextMenu MakeZipMenuBar(List<FileItem> items);
    void BeginInlineRenameBar(FileItem it);
    void BatchRenameBar();
    void DeleteSelectionBar();
    int MoveItemsToBar(List<FileItem> items, string destDir, string destLabel, bool deferRefresh);
    void ShowToastBar(string msg, int ms, string sub);
    void SyncActionDock(bool visible, Border bar);
}

// v164：标准抽屉画布条 / 画布筛选 / 画布菜单控制器（CanvasBarController）的宿主契约
interface ICanvasBarHost
{
    int CanvasTab { get; }
    List<FileItem> CanvasItems { get; }
    Settings CanvasSettings { get; }
    string CanvasFilter { get; set; }
    string CanvasFilterScope { get; set; }
    Grid CanvasBarWrap { get; set; }
    StackPanel CanvasChips { get; set; }
    System.Windows.Shapes.Ellipse CanvasScopeDot { get; }
    Window CanvasWindow { get; }
    bool CanvasWorkbenchOpen { get; }
    string CanvasSearchQuery { get; }
    string CanvasDragKeysFormat { get; }
    bool CanvasInternalDropped { get; set; }
    double CanvasScrollOffset { get; }
    double CanvasGroupOffset(string label);
    FrameworkElement CanvasGroupHeader(string label);
    void CanvasScrollToOffset(double offset);
    void CanvasApplyFilter(string scope, string cid);
    void CanvasAfterChangeRefresh();
    void CanvasToggleCollapsed(string key);
    void CanvasShowFlyout(ContextMenu sm, Point at);
    void AddMenuItem(ContextMenu m, string text, Action click);
    void AddMenuCheck(ContextMenu m, string text, bool on, Action click);
    void ShowToast(string msg);
}

// v165：拖放 / 悬停张开 / 虚拟文件控制器（DropController）的宿主契约
interface IDropHost
{
    bool WbOpen { get; }
    bool SelfDrag { get; }
    bool OverBin { get; }
    int Tab { get; set; }
    string ShelfDir { get; set; }
    Settings DropSettings { get; }
    string DragKeysFormatKey { get; }
    int LastDragOverAt { get; set; }
    double DragScrollDy { get; set; }
    DispatcherTimer DragScrollTimer { get; }
    string DropHintLast { get; set; }
    DateTime HintAt { get; set; }
    string HintPending { get; set; }
    DispatcherTimer HintTimer { get; set; }
    Border TabHoverBorder { get; }
    int TabHoverIdx { get; }
    DateTime TabHoverStart { get; }
    string SpringKey { get; set; }
    DispatcherTimer SpringTimer { get; set; }
    ScrollViewer ScrollArea { get; }
    TextBlock CountText { get; }
    void ShowToast(string msg, int ms, string sub);
    void Grace(int ms);
    void GraceSoon();
    void SetTab(int index);
    void Refresh();
    string CurrentDir();
    string ShortDirOf(string dir);
    string ShortDirNameOf(string dir);
    void HandleDragAutoScroll(DragEventArgs e);
    void UpdateTabHover(DragEventArgs e);
    void CancelTabHover();
    void ClearCutAfterDrop();
    void WbDragOver(DragEventArgs e);
    void WbDropHandle(DragEventArgs e);
    bool WantMove(DragEventArgs e);
    bool MoveOne(string src, string destDir);
    bool CopyOne(string src, string destDir);
    void ShowDropDock(string main, string sub, bool recycle);
    void HideDropDock();
}

interface IDragHost
{
    Window DragWindow { get; }
    Window PickWindow { get; }
    Border RootGrid { get; }
    Grid MainGrid { get; }
    Border MiniPanel { get; }
    Border BinCard { get; }
    TextBlock CountText { get; }
    ScrollViewer DragScroll { get; }
    HashSet<string> Sel { get; }
    Dictionary<string, int> SelTab { get; }
    List<FileItem> DragGroup { get; }
    List<string> DragSnapSel { get; }
    List<UIElement> DragHiddenKids { get; }
    Window GhostWindow { get; set; }
    TextBlock GhostSub { get; set; }
    DispatcherTimer DragWatch { get; set; }
    DispatcherTimer DragScrollTimer { get; set; }
    bool SelfDrag { get; set; }
    bool SuppressDeactivate { get; set; }
    bool Multi { get; set; }
    bool DragSnapMulti { get; set; }
    bool DragInternalDropped { get; set; }
    bool DragDropped { get; set; }
    bool DragCollapsed { get; set; }
    bool DragArmed { get; }
    bool DragGlowWant { get; set; }
    bool HomeValid { get; set; }
    bool DragHomeMoved { get; set; }
    bool RootSkinSaved { get; set; }
    double HomeLeft { get; set; }
    double HomeTop { get; set; }
    Point HomeTL { get; set; }
    Point HomeBR { get; set; }
    string MiniName { get; set; }
    int MiniCount { get; set; }
    string DragOutTarget { get; set; }
    string DragKeysFormat { get; }
    double DragScrollDy { get; set; }
    int LastDragOverAt { get; set; }
    Effect SavedRootFx { get; set; }
    Thickness SavedRootBorder { get; set; }
    FileItem FindItem(string key);
    bool IsSelected(FileItem it);
    void SelAdd(string key);
    void ApplySelectionVisual();
    void UpdateMultiVisual();
    void RefreshAll();
    void DebounceNow();
    void ResetPanelState();
    void Grace(int ms);
    void ShowToast(string msg, int ms, string sub);
    void RefreshGlow();
    void HoverDockCancelNow(bool log);
    void NoteSelfDesktopDrop(string[] paths);
}

interface IShelfHost
{
    Settings ShelfSettings { get; }
    string ShelfDir { get; set; }
    int ShelfTab { get; set; }
    TextBox ShelfSearch { get; }
    string PendingRenamePath { get; set; }
    StackPanel ShelfBar { get; }
    StackPanel ShelfFixed { get; }
    StackPanel ShelfTail { get; }
    ScrollViewer ShelfScroll { get; }
    Dictionary<string, Border> ShelfChips { get; }
    Dictionary<string, System.Windows.Documents.Run> ShelfSizeRuns { get; }
    Dictionary<string, long[]> ShelfSizes { get; }
    TextBlock ShelfCount { get; }
    bool ShelfSelfDrag { get; }
    List<FileItem> ShelfDragGroup { get; }
    bool ShelfDragInternalDropped { get; set; }
    string DropHintLast { get; set; }
    string SpringKey { get; }
    bool SuppressDeactivate { get; set; }
    List<FileItem> ItemsList { get; }
    List<FileItem> MoveAllPending { get; set; }
    Border MoveAllConfirmBar { get; }
    TextBlock MoveAllConfirmText { get; }
    string DesktopMark { get; }
    string DragKeysFormat { get; }
    Window OwnerWindow { get; }
    void RefreshShelf();
    void GraceAfterMenu();
    void Grace(int ms);
    void GraceSoon();
    void SetTab(int index);
    void ShowToast(string msg);
    void ShowToast(string msg, int ms);
    void ShowToast(string msg, int ms, string sub);
    void ShowWarn(string title, string msg);
    ContextMenu MakeShelfMenu(string dir);
    void BeginRenameItem(FileItem it);
    List<FileItem> LoadAllItems();
    bool HasVirtualFiles(IDataObject data);
    DragDropEffects PickDropEffect(DragEventArgs e);
    void DropHint(string label);
    void StartSpring(string key);
    int DropVirtualFiles(IDataObject data, string targetDir);
    int MoveItemsTo(List<FileItem> items, string destDir, string destLabel, bool deferRefresh);
    void ClearCutAfterDrop();
    bool WantMove(DragEventArgs e);
    bool MoveOneFile(string src, string destDir);
    bool CopyOneFile(string src, string destDir);
    void InvokeShelfUi(Action a);
    void InvokeShelfUiLoaded(Action a);
}

/// <summary>v168: 菜单控制器的宿主契约（控制器在 L4，只经此接口访问装配壳）。</summary>
interface IMenusHost
{
    Settings Settings { get; }
    System.Windows.Threading.Dispatcher Dispatcher { get; }
    string DesktopPath { get; }
    HashSet<string> Sel { get; }
    bool Multi { get; set; }
    Dictionary<string, FileItem> ById { get; }
    Dictionary<string, Border> Cards { get; }
    List<FileItem> Items { get; }
    int Tab { get; }
    string ShelfDir { get; set; }
    FilterKind Filter { get; }
    string TagFilter { get; }
    ContextMenu FlyoutMenu { get; set; }
    ContextMenu FlyoutOwner { get; set; }
    MenuItem FlyoutItem { get; set; }
    MenuItem LastHoverItem { get; set; }
    int LastHoverAt { get; set; }
    int MenuCount { get; set; }
    string LastSig { get; set; }
    bool FlyCheckRight { get; set; }
    bool FlyCheckBottom { get; set; }
    Window OwnerWindow { get; }
    IMovePickerHost PickerHost { get; }
    void AddUndoMenuItem(ContextMenu cm);
    void ApplySelectionVisual();
    void AskShelfName(string dir);
    void BatchRename();
    void BrowseCopyTo(List<FileItem> items);
    void BrowseMoveTo(List<FileItem> items);
    void ClearSelection();
    void ClipboardItemOrSelection(FileItem it, bool cut);
    void CopyItemsTo(List<FileItem> items, string destDir, string destLabel);
    void CreateShelf();
    string CurrentDir();
    void DeferCanvasPick(List<FileItem> items, string scope);
    void DeleteItem(FileItem it);
    void DeleteSelection();
    void DeleteShelf(string dir);
    void EmptyBinWithConfirm();
    FileItem FindItem(string key);
    void GoUpShelf();
    void GraceAfterMenu();
    void HoverDockCancel(bool log);
    bool IsPinned(string dir);
    bool IsSelected(FileItem it);
    string ItemScopeOf(FileItem it);
    ContextMenu MakeConvertMenu(List<FileItem> items);
    MenuItem MakeSubItem(string text, string dir, string kind);
    int MoveItemsTo(List<FileItem> items, string destDir, string destLabel, bool deferRefresh = false, List<string> track = null);
    void MoveOne(string path, string destDir);
    void MoveShelfOrder(string name, int delta);
    void PasteClipboard();
    void PasteClipboardTo(string dest, string label);
    void Rebuild();
    void Refresh();
    void RenameItem(FileItem it);
    void RenameShelf(string dir);
    void SelAdd(string key);
    void SelectAllItems();
    void SetMulti(bool on);
    void SetOverride(string path, string mode);
    void SetShelfPinned(string dir, bool on);
    void SetTab(int index);
    bool ShelfPinned(string name);
    void ShowWarn(string title, string msg);
    void StartCompress(List<FileItem> items, string fmt);
    void StartExtract(List<FileItem> items, bool ownFolder);
    void StartShelfSize(string dir);
    void Toast(string msg);
    void TogglePin(string dir);
    void ToggleSel(FileItem it);
}

// v169: Part.Jobs.cs -> L4 JobsController 的宿主契约（L2）。只暴露状态属性与壳已存在的方法，不引用 L3+/控制器类型。
interface IJobsHost
{
    Settings Settings { get; }
    System.Windows.Threading.Dispatcher Dispatcher { get; }
    Window OwnerWindow { get; }
    string DesktopPath { get; }
    int Tab { get; }
    HashSet<string> Sel { get; }
    List<UndoRec> Undo { get; }
    TextBlock CountText { get; }
    Border ProgressRoot { get; }
    TextBlock ProgressText { get; }
    TextBlock ProgressCancel { get; }
    ProgressBar ProgressBar { get; }
    bool PlanRunning { get; }
    bool Multi { get; }
    bool ProgressCancelReq { get; set; }
    System.Threading.Thread ProgressThread { get; set; }
    string ProgressKind { get; set; }
    string ProgressFinal { get; set; }
    int ProgressLastTick { get; set; }
    bool SuppressDeactivate { get; set; }
    List<string> ClipPaths { get; set; }
    bool ClipCut { get; set; }
    void AddMenuItem(ContextMenu cm, string text, Action act);
    void ClearCutAfterDrop();
    void ClearCutState(bool quiet);
    string CurrentDir();
    FileItem FindItem(string key);
    void Grace(int ms);
    void GraceSoon();
    bool IsSameFolder(string path, string dir);
    bool IsSelected(FileItem it);
    void PasteTargetHint(string label);
    void Refresh();
    void RefreshCutVisual();
    void RememberDest(string dest);
    void ShowToast(string msg, int ms = 3000, string sub = null);
    void NoteSelfDesktopWrite(string path);
}

/// <summary>v170: 滚动位置记忆控制器的宿主契约（控制器在 L4，只经此接口访问装配壳）。</summary>
interface IScrollHost
{
    int ScrollTab { get; }
    string ShelfViewKey();
    Settings ScrollSettings { get; }
    ScrollViewer ScrollViewer { get; }
    Dispatcher ScrollDispatcher { get; }
    bool ScrollHostVisible { get; }
    bool WrapReady { get; }
    double WrapRowHeight { get; }
    double SnapWrapOffset(double v);
    bool Boxing { get; }
    bool DragArmed { get; }
    UIElement Overlay { get; }
    bool ScrollRestorePending { get; set; }
    int ScrollSaveBlockUntil { get; set; }
    string ScrollRestoreKey { get; set; }
    string ScrollKeyLast { get; set; }
}

interface ITabDataHost
{
    IDrawerHost App { get; }
    bool IsVisible { get; }
    System.Windows.Threading.Dispatcher Dispatcher { get; }
    string DesktopPath { get; }
    int Tab { get; set; }
    string ShelfDir { get; set; }
    List<FileItem> Items { get; set; }
    string SearchScope { get; set; }
    string CanvasFilter { get; set; }
    string CanvasFilterScope { get; set; }
    Border TabApps { get; }
    Border TabFiles { get; }
    Border TabShelf { get; }
    int ViewMode { get; set; }
    TextBlock ViewBtnTxt { get; }
    TextBlock ViewGlyph { get; }
    string RenamingKey { get; }
    FileItem RenameItem { get; }
    bool RefreshPending { get; set; }
    string LastSig { get; set; }
    int ScrollSaveBlockUntil { get; set; }
    Dictionary<string, long> SizeCache { get; }
    string SelSize { get; set; }
    bool WbOpen { get; }
    ScrollViewer Scroll { get; }
    int WrapLiveCount { get; }
    double WrapTotalHeight { get; }
    void SaveScrollNow();
    void MarkScrollRestore();
    void UpdateSearchScopeVisual();
    void StyleTab(Border b, bool active);
    void MoveTabPill(int index, bool animate);
    int EffectiveViewMode();
    string ViewBtnLabel();
    string ViewGlyphCode();
    void SetZonePage(int tab);
    void ApplyWrapView(int mode);
    void Rebuild();
    void Rebuild(RebuildFx fx);
    void RebuildWorkbench();
    void SyncClipState();
    void UpdateLayout();
    void CloseDrawer();
    bool IsNewItem(FileItem it);
    void ShowToast(string msg, int ms, string sub);
    int MoveItemsTo(List<FileItem> items, string destDir, string destLabel, bool deferRefresh);
    void CopyItemsTo(List<FileItem> items, string destDir, string destLabel);
    void OpenDrawer(bool activate);
    bool LocatePreserve { get; }
    void ClearLocateOnTab();
}

interface IClipboardHost
{
    List<string> ClipPaths { get; set; }
    bool ClipCut { get; set; }
    List<string> CardKeys { get; }
    void ApplyCardVisual(string key);
    void UpdateCountText();
    List<string> ClipFiles(out bool cut);
    int Tab { get; }
    string ShelfDir { get; }
    string ShelfPath { get; }
    string PasteHint { get; set; }
    int PasteHintUntil { get; set; }
}

interface ISelectionHost
{
    int SizeToken { get; set; }
    HashSet<string> Sel { get; }
    Dictionary<string, int> SelTab { get; }
    bool Multi { get; set; }
    string SelSize { get; set; }
    Dictionary<string, long> SizeCache { get; }
    string BaseCount { get; }
    TextBlock CountText { get; }
    bool HintBoxShown { get; set; }
    int SemHits { get; }
    TextBox SearchBox { get; }
    int ShownCount { get; }
    ScrollViewer ScrollHost { get; }
    Window PickWindow { get; set; }
    TextBlock PickTitle { get; set; }
    StackPanel PickList { get; set; }
    int PickTouch { get; set; }
    int Tab { get; }
    bool WbOpen { get; }
    List<string> ClipPaths { get; }
    bool ClipCut { get; }
    string PasteHint { get; set; }
    int PasteHintUntil { get; set; }
    System.Windows.Threading.Dispatcher Dispatcher { get; }
    List<string> CardKeys { get; }
    Window ShellWindow { get; }
    void ApplyOneCardVisual(string key);
    void UpdateBars();
    void ShowToast(string msg, int ms);
    string ClipTargetLabel();
    string ClipStatusText(string target, int n, bool cut);
    string FmtShelfSize(long bytes);
    FileItem FindItem(string key);
    void UpdateMultiVisual();
    void DragSelection();
    void UpdateWbSelVisual();
    void UpdateWbBar();
    IDrawerHost App { get; }
}

interface IAutoCollapseHost
{
    int AutoOpenGraceMs { get; }
    DispatcherTimer IdleTimer { get; }
    int ShownAt { get; }
    int CutSyncAt { get; set; }
    string RenamingKey { get; }
    FileItem RenameItem { get; }
    bool DragArmed { get; set; }
    bool Pinned { get; }
    int LeaveAt { get; set; }
    int LeaveDistPx { get; set; }
    int AutoTouchAt { get; set; }
    bool KbActivity { get; set; }
    bool KbHoldLogged { get; set; }
    Window PickWindow { get; }
    int PickTouch { get; }
    bool WbOpen { get; }
    bool Hovered { get; }
    Popup PreviewPop { get; }
    UIElement Overlay { get; }
    IDrawerHost App { get; }
    Window ShellWindow { get; }
    void SyncClipState();
    void RefreshGlow();
    bool Interacting();
    bool NeedPick();
    void CloseDrawer();
    bool SearchBusy();
    bool ChildDialogOpen();
    int GraceUntil { get; }
    bool SelfDrag { get; }
    bool WbTweening { get; }
    bool WbHArmed { get; }
    bool WbHDragging { get; }
    bool WbTArmed { get; }
    bool WbTDragging { get; }
    int MenuCount { get; }
    bool SuppressDeactivate { get; }
    bool BoxArmed { get; }
    bool Boxing { get; }
    bool JobRunning();
}

interface IWatchHost
{
    Dispatcher Dispatcher { get; }
    bool AutoFocusBlocked { get; }
    string DesktopPath { get; }
    List<FileSystemWatcher> Watchers { get; }
    DispatcherTimer RefreshTimer { get; }
    bool RefreshPending { get; set; }
    bool DrawerVisible { get; }
    void ShowNewDesktopFiles(List<string> paths);
    void ShowNewDesktopItems(List<string> paths, List<bool> isFolder, List<bool> isNewFolder);
    bool IsSelfDesktopWrite(string path);
    string RenamingKey { get; }
    FileItem RenameItem { get; }
    bool DragArmed { get; }
    bool SelfDrag { get; }
    IDrawerHost App { get; }
    bool JobRunning();
    void Refresh();
    Border TabApps { get; }
    Border TabFiles { get; }
    Border TabShelf { get; }
    int Tab { get; }
    Border TabHoverBorder { get; set; }
    int TabHoverIdx { get; set; }
    DateTime TabHoverStart { get; set; }
    DispatcherTimer TabHoverTimer { get; set; }
    void StyleTab(Border b, bool active);
    void CancelTabHover();
    void TabHoverTickEvent(object s, EventArgs e);
    StackPanel FilterBar { get; }
    void AddFilterChip(string text, FilterKind k);
}

interface IWorkbenchNavHost
{
    Border WbFilterBtn { get; }
    TextBlock WbFilterGlyph { get; }
    FilterKind Filter { get; }
    string TagFilter { get; }
    TextBox WbSearchBox { get; }
    HashSet<string> Sel { get; }
    Dictionary<string, int> SelTab { get; }
    bool Multi { get; set; }
    Dictionary<string, Border> WbTiles { get; }
    List<FileItem> WbItemsAll { get; }
    string WbNavKey { get; set; }
    string WbNavAnchor { get; set; }
    string WbShelfDir { get; set; }
    IDrawerHost App { get; }
    void ApplySelectionVisual();
    void BatchRename();
    void BeginInlineRename(FileItem it);
    void ClipboardSelectionItems(List<FileItem> items, bool cut);
    void CloseDrawer();
    void DeleteSelection();
    FileItem FindItem(string key);
    void Grace(int ms);
    void PasteClipboardTo(string dest, string label);
    void RebuildWorkbench();
    void SelAdd(string key);
    string ShortDirName(string dir);
    void UndoLast();
    void UpdateWbBar();
    void UpdateWbSelVisual();
    List<FileItem> WbSelItems();
}

interface IWorkbenchChromeHost
{
    Grid RootGrid { get; }
    Grid WbRoot { get; set; }
    Border WbBar { get; }
    Border WbTopBar { get; set; }
    TextBox WbSearchBox { get; set; }
    Border WbFilterBtn { get; set; }
    TextBlock WbFilterGlyph { get; set; }
    Border WbSortBtn { get; set; }
    Border WbLayoutBtn { get; set; }
    Border WbMoreBtn { get; set; }
    Border WbCloseBtn { get; set; }
    bool WbOpen { get; }
    bool WbTweening { get; }
    bool WbApplyingLayout { get; }
    bool FlyCheckBottom { get; set; }
    double WbW { get; set; }
    void Grace(int ms);
    void OpenFlyout(ContextMenu cm, Point pt);
    void AddWorkbenchZoneGlow(Grid root);
    void ApplyWbLayout();
    void BuildWbBody();
    void BuildWbNarrow();
    void BuildWbFoot();
    void UpdateWbBar();
    Border TopHeaderButton(string tip, string glyph, Action act);
    Border MakePinHeaderButton();
    void OpenFilterMenuFrom(Border anchor);
    void OpenWbSortMenu(Border anchor);
    void OpenWbLayoutMenu(Border anchor);
    void OpenTopMoreMenu(Border anchor);
    void OpenSettingsCenter();
    void OpenActivityCenter();
    void Refresh();
    void CloseDrawer();
    void WbScheduleSearch();
    void UpdateWbFilterVisual();
    void WbRootMouseMove(object sender, MouseEventArgs e);
    void WbRootMouseUp(object sender, MouseButtonEventArgs e);
    void WbRootMouseDown(object sender, MouseButtonEventArgs e);
    void WbRootPreviewDown(object sender, MouseButtonEventArgs e);
    void WbRootPreviewWheel(object sender, MouseWheelEventArgs e);
    IDrawerHost App { get; }
}

interface IFilterChromeHost
{
    FilterKind Filter { get; set; }
    string TagFilter { get; set; }
    bool FlyCheckRight { get; set; }
    Border FilterBtn { get; }
    TextBlock FilterGlyph { get; }
    Border PinBorder { get; }
    bool Pinned { get; set; }
    List<Border> PinButtons { get; }
    TextBlock TabAppsNum { get; }
    TextBlock TabFilesNum { get; }
    TextBlock TabShelfNum { get; }
    bool WbOpen { get; }
    IDrawerHost App { get; }
    Window ShellWindow { get; }
    void OpenSortMenuAt(Point sc);
    void AddMenuCheck(ContextMenu cm, string text, bool on, Action act);
    void AddMenuItem(ContextMenu cm, string text, Action act);
    void AddMenuIcon(ContextMenu cm, string text, string code, Action act);
    void ApplySmartSet(SmartSet set);
    void SaveCurrentAsSmartSet();
    void OpenSmartSetCenter();
    void OpenFlyout(ContextMenu cm, Point pt);
    void GraceAfterMenu();
    void PulseFilterButton();
    void Rebuild(RebuildFx fx);
    void RebuildWorkbench();
    void ApplyPinVisual();
    void SetPinned(bool on);
    void UpdateWbFilterVisual();
    List<FileItem> LoadAll();
    bool IsAppItem(FileItem it);
    StackPanel FilterBar { get; }
    void BuildFilterChips();
}

interface IWorkbenchShelfHost
{
    string WbShelfDir { get; set; }
    bool WbOpen { get; }
    StackPanel WbShelfSide { get; }
    WrapPanel WbShelfGrid { get; }
    TextBlock WbShelfTitle { get; }
    Border WbUpBtn { get; }
    Grid WbSideHost { get; }
    ScrollViewer WbShelfArea { get; }
    Border WbShelfBox { get; }
    Dictionary<string, Border> WbTiles { get; }
    HashSet<string> WbCollapsed { get; }
    string LastSig { get; set; }
    IDrawerHost App { get; }
    Window ShellWindow { get; }
    void Grace(int ms);
    void GraceAfterMenu();
    void RebuildWorkbench();
    Border WbSmallButton(string text, Action act, string tip);
    void Refresh();
    List<FileItem> LoadItems(string dir);
    bool WbSearchHit(FileItem it, string q);
    bool WbPassFilter(FileItem it);
    void RegisterWbItem(FileItem it);
    Border MakeWbTile(FileItem it, double width, string scope);
    double WbTileWidth(string scope);
    void AddMenuIcon(ContextMenu cm, string text, string code, Action act);
    void AddMenuIconCheck(ContextMenu cm, string text, string code, bool on, Action act);
    void AddMenuItem(ContextMenu cm, string text, Action act);
    void PromptNewCanvas(string scope, List<FileItem> assignItems);
    void SaveWbCollapsed();
    void ExitWorkbench();
    void OpenWbMenuAt(ContextMenu m, FrameworkElement anchor);
    void CanvasAfterChangeRefresh();
}

interface IOverlayScrollHost
{
    ScrollViewer Scroll { get; }
    Grid Layers { get; }
    Grid SbLayer { get; set; }
    Border SbThumb { get; set; }
    bool SbDragging { get; set; }
    double SbDragGrab { get; set; }
    double SbThumbH { get; set; }
    bool SbWasVis { get; set; }
}

interface ISearchChromeHost
{
    TextBox Search { get; set; }
    TextBlock Hint { get; set; }
    Border ScopeBtn { get; set; }
    TextBlock ScopeTxt { get; set; }
    string SearchScope { get; set; }
    DispatcherTimer SearchTimer { get; set; }
    TextBlock SortBtnTxt { get; set; }
    Border SortBtn { get; set; }
    StackPanel FilterBar { get; set; }
    Border FilterBtn { get; set; }
    TextBlock FilterGlyph { get; set; }
    void UpdateHint();
    void UpdateFilterVisual();
    void OpenFilterMenuFrom(Border anchor);
    void OpenSortMenuFrom(Border anchor);
    Border TopIconButton(string tip, string glyph, Action act, double size, double glyphSize, Thickness margin);
    void Rebuild(RebuildFx fx);
    void SearchChanged();
    void UpdateSearchScopeVisual();
    void CycleSearchScope();
    void SearchNow();
    IDrawerHost App { get; }
}

interface IShelfCrumbHost
{
    TextBlock ShelfTitle { get; }
    StackPanel ShelfHead { get; }
    StackPanel Crumb { get; }
    Border ShelfUp { get; }
    int Tab { get; }
    string ShelfDir { get; set; }
    string ShelfPath { get; }
    List<FileItem> Items { get; }
    TextBlock Hint { get; }
    TextBox Search { get; }
    string DragKeysFormat { get; }
    void Refresh();
    bool MoveTo(string src, string destDir);
}

interface IWorkbenchDropHost
{
    int WbDenyAt { get; set; }
    string WbHintDir { get; set; }
    int WbHintAt { get; set; }
    int LastDragOverAt { get; set; }
    string DropHintLast { get; set; }
    string HintPending { get; set; }
    bool SelfDrag { get; }
    bool DragInternalDropped { get; set; }
    Dictionary<string, List<Border>> WbOrderEls { get; }
    Grid WbRoot { get; }
    bool WbOpen { get; }
    string LastSig { get; set; }
    void ShowToast(string msg, int ms, string sub);
    string ShortDirName(string dir);
    WbDropTarget WbTargetOf(object src);
    void Grace(int ms);
    void GraceSoon();
    void StopDragAids();
    int MoveItemsTo(List<FileItem> items, string destDir, string destLabel, bool deferRefresh);
    void CopyItemsTo(List<FileItem> items, string destDir, string destLabel);
    bool HasVirtualFiles(IDataObject data);
    int DropVirtualFiles(IDataObject data, string targetDir);
    void ClearCutAfterDrop();
    void Refresh();
    void RebuildWorkbench();
    List<FileItem> WbSelItems();
    string ItemScopeOf(FileItem it);
    IDrawerHost App { get; }
    List<Border> WbDropEls { get; }
    List<string> WbDropIds { get; }
    List<string> WbDropScopes { get; }
}

interface IToastProgressHost
{
    Grid RootGrid { get; }
    Border Prog { get; set; }
    TextBlock ProgText { get; set; }
    TextBlock ProgCancel { get; set; }
    ProgressBar ProgBar { get; set; }
    bool ProgCancelReq { get; set; }
    string ProgKind { get; set; }
    Border Toast { get; set; }
    TextBlock ToastText { get; set; }
    TextBlock ToastSub { get; set; }
    Border ToastAccent { get; set; }
    DispatcherTimer ToastTimer { get; set; }
}

interface IWindowStateHost
{
    IDrawerHost App { get; }
    Window ShellWindow { get; }
    bool IsDrawerVisible { get; }
    bool Pinned { get; set; }
    List<Border> PinButtons { get; }
    TextBlock PinText { get; }
    Border PinBorder { get; }
    TextBlock GameText { get; }
    Border GameBtn { get; }
    Border StatusBtn { get; }
    TextBlock StatusText { get; }
    bool ApplyGlassCapturePolicy();
    void OpenDrawer(bool activate);
}

/// <summary>v186: 工作台生命周期（进入/退出/复位/内容释放）宿主契约。</summary>
interface IWorkbenchWindowHost
{
    IDrawerHost App { get; }
    Window ShellWindow { get; }
    Grid Grid { get; }
    Grid WbRoot { get; }
    bool WbOpen { get; set; }
    bool WbTweening { get; }
    double WbStdW { get; set; }
    double WbStdH { get; set; }
    double WbStdLeft { get; set; }
    double WbStdTop { get; set; }
    Grid HostGrid { get; }
    string WbShelfDir { get; set; }
    bool WbApplyingLayout { get; set; }
    TextBox WbSearchBox { get; }
    double WbW { get; set; }
    string WbLayoutSig { get; set; }
    WbMetrics WbMetrics { get; set; }
    string WbNavKey { get; set; }
    string WbNavAnchor { get; set; }
    string LastSig { get; set; }
    bool WbHArmed { get; set; }
    bool WbHDragging { get; set; }
    bool WbTArmed { get; set; }
    bool WbTDragging { get; set; }
    int WbDropIndex { get; set; }
    string WbHoverId { get; set; }
    string WbHoverScope { get; set; }
    string WbHoverShelf { get; set; }
    string WbHDragId { get; set; }
    string WbHDragScope { get; set; }
    StackPanel WbAppsList { get; }
    StackPanel WbFilesList { get; }
    StackPanel WbShelfSide { get; }
    WrapPanel WbShelfGrid { get; }
    Dictionary<string, Border> WbTiles { get; }
    Dictionary<string, TextBlock> WbNameBlocks { get; }
    List<FileItem> WbItemsAll { get; }
    List<Border> WbDropEls { get; }
    List<string> WbDropScopes { get; }
    List<string> WbDropIds { get; }
    Dictionary<string, List<Border>> WbOrderEls { get; }
    Dictionary<string, List<string>> WbOrderIds { get; }
    void HoverDockCancel(bool log);
    void EnsureWorkbench();
    void SettleOpenSlide();
    void LoadWbCollapsed();
    void ApplyWbLayout();
    void Grace(int ms);
    void WbMorphTo(double toW, double toH, double toLeft, double toTop, Action arrive);
    void StopWbMorph();
    void Refresh();
    void ClearWbFx();
    void SuspendGlassForMorph();
    void ResumeGlassAfterMorph();
    void GlassRevealBegin(string mode);
    void GlassRevealStable();
    void GlassRevealAbort();
}

/// <summary>v187: 覆盖层注册 / 全局鼠标钩子 / 焦点 / 面板复位 / 关闭抽屉 宿主契约。</summary>
interface IWindowLifecycleHost
{
    IDrawerHost App { get; }
    Window ShellWindow { get; }
    Grid Grid { get; }
    UIElement Overlay { get; set; }
    int OverlayCloseGen { get; set; }
    IntPtr MouseHook { get; set; }
    W.LowProc MouseProc { get; set; }
    W.LowProc MouseHookHandler { get; }
    ScrollViewer Scroll { get; }
    DispatcherTimer IdleTimer { get; }
    DispatcherTimer DragWatch { get; }
    bool DragCollapsed { get; set; }
    Window PickWindow { get; }
    bool OpenCardsFxPending { get; set; }
    bool HintBoxShown { get; set; }
    string PendingSelectPath { get; set; }
    string PendingRenamePath { get; set; }
    bool RefreshPending { get; set; }
    int GraceUntil { get; set; }
    HashSet<string> Sel { get; }
    Dictionary<string, int> SelTab { get; }
    bool Multi { get; set; }
    string ShelfDir { get; set; }
    FileItem RenameItem { get; }
    int LeaveAt { get; set; }
    int Tab { get; set; }
    int ViewMode { get; set; }
    TextBox Search { get; }
    string SearchScope { get; set; }
    Border TabApps { get; }
    Border TabFiles { get; }
    Border TabShelf { get; }
    void HoverDockCancel(bool log);
    void CloseActivityCenter();
    void CloseSmartSetCenter();
    void CloseThemeCenter();
    void CloseSettingsCenter();
    void CloseOnboarding();
    void ClosePlanForReset();
    void CloseWorkbenchForReset();
    void SaveScrollNow();
    void CancelInlineRename(bool refreshIfPending);
    void HideRename();
    void HidePreview();
    void ApplySelectionVisual();
    void UpdateSearchScopeVisual();
    void ExitDragVisual();
    void StyleTab(Border b, bool active);
    void MoveTabPill(int index, bool animate);
    int EffectiveViewMode();
    void SyncClipState();
    void SettleOpenSlide();
    void StartDrawerCloseFx();
    void SetWrapView(int mode);
    void SetZoneGlowPage(int page);
    void StopLiveGlass();
    void GlassRevealAbort();
    void ClearLocateHint();
}

/// <summary>v188-headertabsctl: HeaderTabsController 的宿主窄契约（顶栏/页签行控件槽位与 Build 期回调）。</summary>
interface IOverlayChromeHost
{
    Border Glow { get; set; }
    Border RenameOverlay { get; set; }
    TextBox RenameEdit { get; set; }
    Border PreviewBox { get; set; }
    Border PreviewImgBox { get; set; }
    TextBlock PreviewName { get; set; }
    TextBlock PreviewMeta { get; set; }
    TextBlock PreviewText { get; set; }
    Popup PreviewPop { get; set; }
    DispatcherTimer PreviewTimer { get; set; }
    FileItem PreviewItem { get; set; }
    Window ShellWindow { get; }
    Border LinkButton(string text, Action act);
    void CommitRename();
    void HideRename();
    void ShowPreview(FileItem it);
    void StartHoverDemo(string path);
    Border Mini { get; set; }
    Image MiniImg { get; set; }
    TextBlock MiniTitle { get; set; }
    TextBlock MiniBadge { get; set; }
    Border RenameBox { get; set; }
    TextBox RenamePrompt { get; set; }
    TextBlock RenameCounter { get; set; }
    string RenamingKey { get; set; }
    void CancelInlineRename(bool refreshIfPending);
    string CommitInlineRename();
    void UpdateRenameCounter();
}

interface IHeaderTabsHost
{
    Border TopMore { get; set; }
    Border PinBorder { get; set; }
    TextBlock PinText { get; set; }
    Border GameBtn { get; set; }
    TextBlock GameText { get; set; }
    Border StatusBtn { get; set; }
    TextBlock StatusText { get; set; }
    StackPanel TabStack { get; set; }
    Border TabApps { get; set; }
    Border TabFiles { get; set; }
    Border TabShelf { get; set; }
    Canvas TabLayer { get; set; }
    Border TabPill { get; set; }
    int Tab { get; }
    TextBlock TabAppsNum { get; set; }
    Border TabAppsPill { get; set; }
    TextBlock TabAppsTxt { get; set; }
    TextBlock TabFilesNum { get; set; }
    Border TabFilesPill { get; set; }
    TextBlock TabFilesTxt { get; set; }
    TextBlock TabShelfNum { get; set; }
    Border TabShelfPill { get; set; }
    TextBlock TabShelfTxt { get; set; }
    System.Windows.Threading.Dispatcher Dispatcher { get; }
    void SetTab(int index);
    void ToggleWorkbench();
    Border MakePinHeaderButton();
    Border TopHeaderButton(string tip, string glyph, Action act);
    void OpenTopMoreMenu(Border anchor);
    void CloseDrawer();
    void ApplyPinVisual();
    void ApplyGameVisual();
    Border MakeTab(string text, int index, bool active);
    void PromptNewCanvas(string scope, List<FileItem> assignItems);
    string ScopeNow();
    void MoveTabPill(int index, bool animate);
}

/// <summary>v191: 底栏构建与底栏菜单控制器的宿主契约（控制器在 L4，只经此接口访问装配壳）。</summary>
interface IFooterChromeHost
{
    IDrawerHost App { get; }
    bool WbOpen { get; }
    bool WbDockInline { get; }
    TextBlock Count { get; set; }
    System.Windows.Shapes.Ellipse ScopeDot { get; set; }
    Border ViewLink { get; set; }
    TextBlock ViewBtnTxt { get; set; }
    TextBlock ViewGlyph { get; set; }
    Border MoreLink { get; set; }
    Border MoveAll { get; set; }
    StackPanel ShelfFixed { get; set; }
    StackPanel ShelfBar { get; set; }
    StackPanel ShelfTail { get; set; }
    Grid ShelfRow { get; set; }
    ScrollViewer ShelfScroll { get; set; }
    Border ConfirmBar { get; set; }
    TextBlock ConfirmTxt { get; set; }
    Border Glow { get; set; }
    bool FlyCheckBottom { get; set; }
    bool FlyCheckRight { get; set; }
    string ViewGlyphCode();
    string ViewBtnLabel();
    void OpenViewBarMenu(Point at);
    void RunMoveAllConfirmed();
    void HideMoveAllConfirm();
    void BuildProgressPanel();
    void OpenSettingsCenter();
    void OpenActivityCenter();
    void ShowMoveAllConfirm();
    void PromptNewCanvas(string scope, List<FileItem> assignItems);
    string ScopeNow();
    void ExitWorkbench();
    void SelectAllItems();
    void ClearSelection();
    void Refresh();
    void Grace(int ms);
    void AddMenuIcon(ContextMenu cm, string text, string code, Action act);
    void AddMenuItem(ContextMenu cm, string text, Action act);
    void AddMenuItem(ContextMenu cm, string text, Action act, string key);
    void OpenFlyout(ContextMenu cm, Point at);
}

/// <summary>v193: 收纳页标题行 + 卡片内容区构建控制器的宿主契约（控制器在 L4，只经此接口访问装配壳）。</summary>
interface IContentAreaHost
{
    IDrawerHost App { get; }
    StackPanel ShelfHead { get; set; }
    Border ShelfUp { get; set; }
    StackPanel Crumb { get; set; }
    TextBlock ShelfTitle { get; set; }
    string ShelfDir { get; set; }
    TextBlock Count { get; }
    Grid Host { get; set; }
    ScrollViewer Scroll { get; set; }
    FrameworkElement Wrap { get; set; }
    TextBlock Empty { get; set; }
    int ViewMode { get; set; }
    Canvas SelLayer { get; set; }
    System.Windows.Shapes.Rectangle Rubber { get; set; }
    Grid Layers { get; }
    Grid SbLayer { get; set; }
    Border SbThumb { get; set; }
    double SbThumbH { get; }
    bool SbDragging { get; set; }
    double SbDragGrab { get; set; }
    bool Boxing { get; }
    bool ScrollRestorePending { get; }
    int ScrollSaveBlockUntil { get; }
    int ScrollSaveTick { get; set; }
    Dictionary<string, Border> Cards { get; }
    Dictionary<string, Border> Badges { get; }
    Dictionary<string, TextBlock> NameBlocks { get; }
    Dictionary<string, TextBox> InlineEdits { get; }
    Dictionary<string, Image> CardImg { get; }
    Dictionary<string, System.Windows.Shapes.Ellipse> TagDots { get; }
    Dictionary<string, FrameworkElement> NewDots { get; }
    Dictionary<string, FrameworkElement> CardFx { get; }
    Dictionary<string, FrameworkElement> SelGlows { get; }
    string DragKeysFormat { get; }
    void Refresh();
    int EffectiveViewMode();
    ContextMenu MakeHostMenu();
    bool MoveTo(string src, string destDir);
    string ParentDir(string dir);
    void HoverDockOnRecycle(FrameworkElement fe);
    void UpdateOverlayScroll();
    void SbDragTo(double y);
    void SyncBoxFromMouse();
    void SaveScrollNow();
    void Host_PreviewDown(object sender, MouseButtonEventArgs e);
    void Host_PreviewMove(object sender, MouseEventArgs e);
    void Host_PreviewUp(object sender, MouseButtonEventArgs e);
    void Host_PreviewWheel(object sender, MouseWheelEventArgs e);
    void OnLocateScrolled();
    void UpdateLocatePill();
}

/// <summary>v194: 工作台 UI/布局构建（正文三列/窄屏/底栏/区画布）宿主契约。</summary>
interface IWorkbenchLayoutHost
{
    Grid WbRoot { get; }
    double WbW { get; }
    bool WbOpen { get; }
    WbMetrics WbMetrics { get; set; }
    string WbLayoutSig { get; set; }
    bool WbApplyingLayout { get; set; }
    Grid WbBody { get; set; }
    Border WbNarrow { get; set; }
    Border WbNarrowBtn { get; set; }
    ColumnDefinition WbColApp { get; set; }
    ColumnDefinition WbColGap1 { get; set; }
    ColumnDefinition WbColFile { get; set; }
    ColumnDefinition WbColGap2 { get; set; }
    ColumnDefinition WbColShelf { get; set; }
    ColumnDefinition WbSideCol { get; set; }
    Border WbBar { get; set; }
    StackPanel WbAppsList { get; set; }
    TextBlock WbAppsCount { get; set; }
    StackPanel WbFilesList { get; set; }
    TextBlock WbFilesCount { get; set; }
    Border WbShelfBox { get; set; }
    Grid WbSideHost { get; set; }
    StackPanel WbShelfSide { get; set; }
    Border WbUpBtn { get; set; }
    TextBlock WbShelfTitle { get; set; }
    WrapPanel WbShelfGrid { get; set; }
    ScrollViewer WbShelfArea { get; set; }
    string WbShelfDir { get; set; }
    Border WbSmallButton(string text, Action act, string tip);
    void PromptNewCanvas(string scope, List<FileItem> assignItems);
    void SetWbToolDock(bool inlineMode);
    void ShowMoveAllConfirm();
    string ParentDir(string dir);
    void RebuildWorkbench();
    void ExitWorkbench();
    IDrawerHost App { get; }
}

/// <summary>v195: 工作台瓦片与选择段（瓦片构建/点击选择/选中特效/动作栏刷新）宿主契约。</summary>
interface IWorkbenchTileHost
{
    IDrawerHost App { get; }
    Grid WbRoot { get; }
    Border WbBar { get; }
    string WbShelfDir { get; set; }
    List<FileItem> WbItemsAll { get; }
    Dictionary<string, Border> WbTiles { get; }
    Dictionary<string, FrameworkElement> WbFx { get; }
    Dictionary<string, FrameworkElement> WbGlows { get; }
    Dictionary<string, TextBlock> WbNameBlocks { get; }
    Dictionary<string, TextBox> InlineEdits { get; }
    bool ShellActive { get; }
    HashSet<string> Sel { get; }
    Dictionary<string, int> SelTab { get; }
    bool Multi { get; set; }
    bool WbTArmed { get; set; }
    Point WbDown { get; set; }
    string WbNavKey { get; set; }
    string WbNavAnchor { get; set; }
    void SetTip(FrameworkElement el, object content);
    bool CanPreview(string path);
    void HoverBegin(FileItem it);
    void HoverEnd();
    void HoverDockAttach(FrameworkElement card, FrameworkElement icon, int view);
    ContextMenu MakeItemMenu(FileItem it);
    string WbMetaText(FileItem it);
    void RebuildWorkbench();
    void SelAdd(string key);
    void SelRemove(string key);
    void ApplySelectionVisual();
    void UpdateWbSelVisual();
    void UpdateWbBar();
    void SelectAllItems();
    void ClearSelection();
    void Grace(int ms);
    FileItem FindItem(string key);
    Border BarButton(string text, string color, Action onClick);
    void OpenSelNow(List<FileItem> items);
    void ClipboardSelectionItems(List<FileItem> items, bool cut);
    void OpenMovePickerFromMenu(List<FileItem> items, bool copyMode);
    void PasteClipboardTo(string dest, string label);
    string ShortDirName(string dir);
    string ItemScopeOf(FileItem it);
    void OpenWbMenu(ContextMenu m);
    ContextMenu MakeCanvasBarMenu(List<FileItem> items);
    ContextMenu MakeZipMenu(List<FileItem> items);
    void CopySelPaths(List<FileItem> items);
    void BeginInlineRename(FileItem it);
    string CommitInlineRename();
    void CancelInlineRename(bool refreshIfPending);
    void BatchRename();
    void DeleteSelection();
}

/// <summary>v196: 工作台内容重建（画布卡/瓦片/折叠与搜索防抖）宿主契约。</summary>
interface IWorkbenchContentHost
{
    IDrawerHost App { get; }
    bool WbOpen { get; }
    Grid WbRoot { get; }
    TextBox WbSearchBox { get; }
    List<FileItem> WbItemsAll { get; }
    Dictionary<string, Border> WbTiles { get; }
    HashSet<string> WbCollapsed { get; }
    string WbHoverShelf { get; set; }
    Dictionary<string, TextBlock> WbNameBlocks { get; }
    List<Border> WbDropEls { get; }
    List<string> WbDropScopes { get; }
    List<string> WbDropIds { get; }
    Dictionary<string, List<Border>> WbOrderEls { get; }
    Dictionary<string, List<string>> WbOrderIds { get; }
    StackPanel WbAppsList { get; }
    StackPanel WbFilesList { get; }
    TextBlock WbAppsCount { get; }
    TextBlock WbFilesCount { get; }
    WbMetrics WbMetrics { get; }
    double WbW { get; }
    bool WbApplyingLayout { get; }
    string WbLayoutSig { get; set; }
    System.Windows.Threading.DispatcherTimer WbSearchTimer { get; set; }
    Dictionary<string, FileItem> Known { get; }
    int SearchDebounceMs { get; }
    void HoverDockCancel(bool log);
    void HoverEnd();
    void ClearWbFx();
    void RebuildWbShelf(string q);
    void UpdateWbBar();
    void UpdateWbSelVisual();
    void UpdateWbFilterVisual();
    void ApplyWbLayout();
    void AttachWbHeaderDrag(FrameworkElement hd, string scope, string cid);
    void Grace(int ms);
    ContextMenu MakeCanvasChipMenu(string scope, string cid, bool withCollapse);
    void OpenWbMenuAt(ContextMenu m, FrameworkElement anchor);
    List<FileItem> LoadAllItems();
    bool HitQuery(FileItem it, string q);
    bool HitSemantic(FileItem it, string q);
    bool PassFilterCore(FileItem it);
    Border MakeWbTile(FileItem it, double width, string scope);
}

/// <summary>v197: 工作台指针交互（标题拖拽/瓦片拖出/根鼠标事件与落点高亮）宿主契约。</summary>
interface IWorkbenchPointerHost
{
    IDrawerHost App { get; }
    bool WbOpen { get; }
    Grid WbRoot { get; }
    Point WbDown { get; set; }
    bool WbHArmed { get; set; }
    bool WbHDragging { get; set; }
    bool WbTDragging { get; set; }
    bool WbTArmed { get; set; }
    string WbHDragId { get; set; }
    string WbHDragScope { get; set; }
    int WbDropIndex { get; set; }
    string WbHoverId { get; set; }
    string WbHoverScope { get; set; }
    string WbHoverShelf { get; set; }
    HashSet<string> Sel { get; }
    Dictionary<string, Border> WbTiles { get; }
    Dictionary<string, int> SelTab { get; }
    bool Multi { get; set; }
    List<Border> WbDropEls { get; }
    List<string> WbDropIds { get; }
    List<string> WbDropScopes { get; }
    StackPanel WbShelfSide { get; }
    Dictionary<string, List<Border>> WbOrderEls { get; }
    Dictionary<string, List<string>> WbOrderIds { get; }
    string LastSig { get; set; }
    string DesktopPath { get; }
    System.Windows.Threading.Dispatcher Dispatcher { get; }
    void HoverDockCancel(bool log);
    int WbDropIndexAt(string scope, Point p);
    WbDropTarget WbTargetOf(object src);
    List<FileItem> WbSelItems();
    void WbHintToast(string dir, bool copy);
    void WbDenyToast(string hint);
    void ExitWorkbench();
    void Refresh();
    void RebuildWorkbench();
    void DragOutGroup(FrameworkElement src, List<FileItem> group);
    void CopyItemsTo(List<FileItem> items, string destDir, string destLabel);
    int MoveItemsTo(List<FileItem> items, string destDir, string destLabel, bool deferRefresh);
    int MoveItemsTo(List<FileItem> items, string destDir, string destLabel, bool deferRefresh, List<string> track);
    void ShowToast(string msg, int ms, string sub);
    void ApplySelectionVisual();
    void UpdateWbSelVisual();
    void UpdateWbBar();
    void Grace(int ms);
    void SelAdd(string key);
    void SelRemove(string key);
    void ScheduleWbRename(string key);
    void ResetWbClick();
}

interface IOpenDrawerHost
{
    IDrawerHost App { get; }
    int AutoTouchAt { get; set; }
    Dictionary<string, Border> Cards { get; }
    bool ClosingFx { get; set; }
    bool Hovered { get; set; }
    DispatcherTimer IdleTimer { get; }
    bool KbActivity { get; set; }
    bool KbHoldLogged { get; set; }
    bool Multi { get; set; }
    bool OpenSlideActive { get; set; }
    int OpenSlideGen { get; set; }
    bool PlanRulesView { get; set; }
    Border Root { get; }
    HashSet<string> Sel { get; }
    Dictionary<string, int> SelTab { get; }
    int ShownAt { get; set; }
    bool StartTabDone { get; set; }
    int Tab { get; set; }
    Border TopMore { get; }
    int UndoLoadDone { get; set; }
    int ViewMode { get; set; }
    List<FileItem> WbItemsAll { get; }
    string WbNavAnchor { get; set; }
    string WbNavKey { get; set; }
    bool WbOpen { get; }
    bool WbTweening { get; }
    Window ShellWindow { get; }
    bool SuppressDeactivate { get; set; }
    int GlassMode { get; }
    void SetRoundCorner(bool round);
    void StartGlassAndCapture();
    void CancelCloseFx();
    void DrawerOpenFx();
    void StartOpenSlide(double from, double target);
    void ApplyWrapView(int mode);
    void LoadUndoStore();
    int EffectiveViewMode();
    void CloseWorkbenchForReset();
    void Refresh();
    void ForceScrollRestore();
    void MoveTabPill(int index, bool animate);
    void FocusContent();
    void EnterWorkbench();
    void ExitWorkbench();
    void SelAdd(string key);
    void ApplySelectionVisual();
    void UpdateWbSelVisual();
    void UpdateWbBar();
    List<FileItem> WbSelItems();
    void SetTab(int index);
    void BeginInlineRename(FileItem it);
    FileItem FindItem(string key);
    void UpdateCountText();
    void UpdateBars();
    void OpenPlanCard();
    void RebuildPlanCard();
    void OpenThemeCenter();
    void OpenSettingsCenter();
    void OpenActivityCenter();
    void OpenSmartSetCenter();
    void OpenTopMoreMenu(Border anchor);
    string ScopeNow();
    void SetCanvasFilter(string scope, string cid);
    void TryAutoPlanPrompt();
    void TryAutoOnboarding();
    void TryOfferShelfMigration();
    void UpdateAppBarReserve();
    void QaDropHint(string label);
    void CloseDrawer();
    void GlassRevealBegin(string mode);
}

interface ICardTailHost
{
    Window GhostWindow { get; }
    Dictionary<string, FrameworkElement> NewDots { get; }
    string DropHintLast { get; set; }
    bool SelfDrag { get; }
    List<FileItem> DragGroup { get; }
    bool DragInternalDropped { get; set; }
    TextBlock CountText { get; }
    Border BinCard { get; set; }
    bool OverBin { get; set; }
    bool SuppressCardUp { get; set; }
    bool DragArmed { get; set; }
    bool DragMoved { get; set; }
    Dictionary<string, Border> Cards { get; }
    Dictionary<string, Border> Badges { get; }
    Dictionary<string, FileItem> ByKey { get; }
    Dictionary<string, FileItem> Known { get; }
    string DragKeysFormat { get; }
    bool IsNewItem(FileItem it);
    bool IsSelected(FileItem it);
    void HoverBegin(FileItem it);
    void HoverEnd();
    void OnCardMouseDown(Border b, FileItem it, MouseButtonEventArgs e);
    void OnCardMouseMove(Border b, FileItem it, MouseEventArgs e);
    void OnCardMouseUp(FileItem it, MouseButtonEventArgs e);
    ContextMenu CardMenu(FileItem it);
    bool HasVirtualFiles(IDataObject data);
    DragDropEffects PickDropEffect(DragEventArgs e);
    void Grace(int ms);
    void GraceSoon();
    void DropHint(string label);
    int MoveItemsTo(List<FileItem> items, string destDir, string destLabel, bool deferRefresh);
    int DropVirtualFiles(IDataObject data, string targetDir);
    void Refresh();
    bool WantMove(DragEventArgs e);
    bool MoveTo(string src, string destDir);
    bool CopyTo(string src, string destDir);
    void ShowToast(string msg, int ms, string sub);
    void ClearCutAfterDrop();
    int DragCount(IDataObject data);
    void PushUndo(string label, List<string> from, List<string> to, string kind);
    void ToggleSel(FileItem it);
    void ApplyOneCardVisual(string key);
    bool RestyleLocateOnReset(string key, Border b);
}

interface ISurfaceInitHost
{
    IDrawerHost App { get; }
    Window ShellWindow { get; }
    Border RootBorder { get; set; }
    Grid GridRoot { get; set; }
    Grid LayersRoot { get; set; }
    int Tab { get; }
    bool MaterialOpaque { get; }
    bool GlassLiveOn { get; }
    bool GlassLiveActive { get; }
    bool PointerFxReady { get; }
    bool IsWorkbenchOpen();
    bool IsDragBusy();
    void AdoptGlassLive(object live);
    void InstallZoneGlow(Grid layers, int page);
    void InstallPointerFx(Grid layers);
    void AttachPointerFx();
    void ConfigurePointerFx(bool wpf, int lvl);
    void BuildChrome(Grid grid);
    object LiveGlass { get; }
}

/// <summary>v201-cardvisualctl: 卡片收尾/聚焦/提示/查找/视觉同步对壳的窄契约</summary>
interface ICardVisualHost
{
    int RebuildGen { get; }
    string PendingSelectPath { get; set; }
    string PendingRenamePath { get; set; }
    bool Multi { get; set; }
    void ApplySelectionVisual();
    void UpdateCountText();
    Dictionary<string, FileItem> Known { get; }
    Dictionary<string, FileItem> ByKey { get; }
    HashSet<string> Sel { get; }
    Dictionary<string, Border> Cards { get; }
    Dictionary<string, Border> Badges { get; }
    Dictionary<string, FrameworkElement> CardFx { get; }
    Dictionary<string, FrameworkElement> SelGlows { get; }
    Dictionary<string, FrameworkElement> NewDots { get; }
    Dictionary<string, System.Windows.Shapes.Ellipse> TagDots { get; }
    Border PreviewBoxSlot { get; }
    bool CardWrapReady { get; }
    Dispatcher Dispatcher { get; }
    void ApplyScrollRestore();
    void UpdateOverlayScroll();
    void ClearSelection();
    void SelAdd(string key);
    void BeginInlineRename(FileItem it);
    void BeginInlineFocus(string key);
    bool IsNewItem(FileItem it);
    bool CanPreview(string path);
    void PlayPendingRebuildFx();
    int WrapIndexOfKey(string key);
    void WrapScrollToKey(string key);
    bool IsLocateKey(string key);
    void StyleLocateCard(string key, Border b);
    void LocateScrollTop();
    void UpdateLocatePill();
}

/// <summary>v202-winctl: 构造期定时器/事件接线对壳的窄契约</summary>
interface IWindowWiringHost
{
    Window ShellWindow { get; }
    DispatcherTimer RefreshTimer { get; set; }
    DispatcherTimer IdleTimer { get; set; }
    DispatcherTimer BinTimer { get; set; }
    bool Hovered { get; set; }
    bool KbActivity { get; set; }
    bool Composing { get; set; }
    int AutoTouchAt { get; set; }
    bool Pinned { get; }
    int MenuCount { get; }
    bool SuppressDeactivate { get; }
    Window PickWindow { get; }
    int PickTouch { get; }
    string RenamingKey { get; }
    bool RenameBusy { get; }
    Dictionary<string, TextBox> InlineEdits { get; }
    TextBox SearchBox { get; }
    bool WbOpen { get; }
    UIElement Overlay { get; }
    FileItem RenameItem { get; }
    List<UndoRec> Undo { get; }
    bool ClipCut { get; }
    List<string> ClipPaths { get; }
    HashSet<string> Sel { get; }
    bool Multi { get; }
    Border RenameOverlay { get; }
    Border RenameBox { get; }
    TextBox RenamePrompt { get; }
    int GraceUntil { get; }
    void Refresh();
    void IdleTick();
    void BinTick();
    void SetupWatchers();
    bool Interacting();
    void CloseDrawer();
    void SyncClipState();
    bool WbPreviewText(TextCompositionEventArgs e);
    bool WbHandleKey(KeyEventArgs e);
    void UndoLast();
    void FocusContent();
    void SelectAllItems();
    void ClipboardSelection(bool cut);
    void PasteClipboard();
    void RenameSelectedInline();
    void NavOpen();
    void NavDelete();
    void CancelInlineRename(bool refreshIfPending);
    void HideRename();
    void ClearCutState(bool quiet);
    void ClearSelection();
    void SetMulti(bool on);
    void Grace(int ms);
    void Window_DragOver(object s, DragEventArgs e);
    void Window_Drop(object s, DragEventArgs e);
    void StopSpring();
    void StopDragAids();
    void InstallMouseHook();
    string ShortcutOf(string id);
    void ClearLocateHint();
}

/// <summary>v203-cardbuildctl: 卡片构建（MakeCard）对壳的窄契约</summary>
interface ICardBuildHost
{
    IDrawerHost App { get; }
    int ViewMode { get; }
    double WrapGridCardW { get; }
    double WrapGridGap { get; }
    Border PreviewBoxSlot { get; }
    Dictionary<string, BitmapSource> ThumbCache { get; }
    Dictionary<string, FrameworkElement> NewDots { get; }
    Dictionary<string, TextBox> InlineEdits { get; }
    Dictionary<string, TextBlock> NameBlocks { get; }
    Dictionary<string, Image> CardImg { get; }
    Dictionary<string, FrameworkElement> CardFx { get; }
    Dictionary<string, FrameworkElement> SelGlows { get; }
    Dictionary<string, System.Windows.Shapes.Ellipse> TagDots { get; }
    Window ShellWindow { get; }
    Dispatcher Dispatcher { get; }
    bool CanPreview(string path);
    void SetTip(FrameworkElement el, object content);
    void EnqueueThumb(string key, string path, object img);
    string CommitInlineRename();
    void CancelInlineRename(bool refreshIfPending);
    bool IsNewItem(FileItem it);
    string ItemSizeText(FileItem it);
    string ItemWhenText(FileItem it);
    void MakeCardTail(Border b, Grid g, FileItem it, int mode);
    bool HoverDockEnabledForMode(int mode);
    void HoverDockAttach(FrameworkElement card, FrameworkElement icon, int view);
}

/// <summary>v204-rebuildctl: 内容重建（Rebuild）对壳的窄契约</summary>
interface ICardRebuildHost
{
    IDrawerHost App { get; }
    RebuildFx RebuildFx { get; set; }
    FrameworkElement WrapArea { get; }
    string RenamingKey { get; }
    FileItem RenameItem { get; }
    bool RefreshPending { get; set; }
    Dictionary<string, Border> Cards { get; }
    Dictionary<string, Border> Badges { get; }
    Dictionary<string, FileItem> ByKey { get; }
    Dictionary<string, TextBlock> NameBlocks { get; }
    Dictionary<string, TextBox> InlineEdits { get; }
    Dictionary<string, Image> CardImg { get; }
    Dictionary<string, FrameworkElement> CardFx { get; }
    Dictionary<string, FrameworkElement> SelGlows { get; }
    Dictionary<string, System.Windows.Shapes.Ellipse> TagDots { get; }
    Dictionary<string, FrameworkElement> NewDots { get; }
    TextBox SearchBox { get; }
    string SearchScope { get; }
    List<FileItem> Items { get; }
    int Tab { get; }
    HashSet<string> Sel { get; }
    Dictionary<string, FileItem> Known { get; }
    bool Multi { get; set; }
    int ShownCount { get; set; }
    int SemHits { get; set; }
    string LastSig { get; set; }
    List<FileItem> PendingCards { get; set; }
    int RebuildGen { get; set; }
    int ViewMode { get; }
    Border ViewLink { get; }
    TextBlock ViewBtnTxt { get; }
    TextBlock ViewGlyph { get; }
    TextBlock SortBtnTxt { get; }
    TextBlock EmptySlot { get; }
    FilterKind Filter { get; }
    Border MoveAll { get; }
    StackPanel FilterBar { get; }
    Grid ShelfRow { get; }
    string BaseCount { get; set; }
    string DesktopPath { get; }
    Dispatcher Dispatcher { get; }
    void HoverDockCancel(bool log);
    void RebuildCanvasBar();
    void HidePreview();
    SortMode CurrentSort();
    bool PassFilter(FileItem it);
    string ActiveCanvasFilter();
    string ScopeNow();
    string BuildContentSig(List<FileItem> showed);
    void UpdateCountText();
    void PlayRebuildFx(RebuildFx fx);
    void UpdateTabCounts();
    string CurrentCanvasName();
    void UpdateFooterScopeDot();
    string ViewLabel();
    string ViewBtnLabel();
    string ViewGlyphCode();
    void UpdateHint();
    void RebuildShelfBar();
    void UpdateShelfTitle();
    void UpdateMultiVisual();
    void ApplyGameVisual();
    void RestoreScrollNow();
    void UpdateOverlayScroll();
    void PostRebuild(int gen);
    FrameworkElement MakeCard(FileItem it);
    FrameworkElement MakeCanvasGroupHeader(string label, int count);
    void SelRemove(string key);
}

/// <summary>v205-cardactionsctl: 卡片收尾操作（发光/回收站计时/拖拽计数/批量删除/全选/分组头/内容签名）对壳的窄契约</summary>
interface ICardActionsHost
{
    IDrawerHost App { get; }
    Window ShellWindow { get; }
    bool IsVisible { get; }
    bool Pinned { get; }
    bool DragGlowWant { get; }
    Border Glow { get; }
    HashSet<string> Sel { get; }
    List<FileItem> Items { get; }
    bool Multi { get; set; }
    bool SuppressDeactivate { get; set; }
    int Tab { get; }
    FilterKind Filter { get; }
    int ViewMode { get; }
    TextBox SearchBox { get; }
    string DragKeysFormat { get; }
    FileItem FindItem(string key);
    void PushUndo(string label, List<string> from, List<string> to, string kind);
    void ClearSelection();
    void Refresh();
    void Rebuild();
    SortMode CurrentSort();
    string ActiveCanvasFilter();
    string ScopeNow();
}

interface ICardMouseHost
{
    IDrawerHost App { get; }
    Window ShellWindow { get; }
    bool BoxArmed { get; }
    string RenamingKey { get; }
    Dictionary<string, TextBox> InlineEdits { get; }
    string ClickKey { get; set; }
    bool ClickWasSel { get; set; }
    bool ClickNoRename { get; set; }
    bool DragArmed { get; set; }
    bool DragMoved { get; set; }
    Point DragOrigin { get; set; }
    bool SuppressCardUp { get; set; }
    FileItem RenamePending { get; set; }
    DispatcherTimer RenameDelay { get; set; }
    bool Multi { get; set; }
    HashSet<string> Sel { get; }
    Dictionary<string, int> SelTab { get; }
    bool SelfDrag { get; }
    bool DragInternalDropped { get; }
    int Tab { get; }
    string ShelfDir { get; set; }
    bool IsAncestor(DependencyObject parent, DependencyObject child);
    bool IsSelected(FileItem it);
    void ToggleSel(FileItem it);
    void SelAdd(string key);
    void ApplySelectionVisual();
    void CancelPendingRename();
    void BeginInlineRename(FileItem it);
    void CommitInlineRename();
    void Refresh();
    void BeginDrag(Border b, FileItem it);
    void ClearLocateHint();
}

interface IConvertHost
{
    System.Windows.Threading.Dispatcher Dispatcher { get; }
    string ProgFinal { get; set; }
    void AddMenuItem(ContextMenu cm, string text, Action act);
    void ArmMenu(ContextMenu cm);
    void ShowToast(string msg);
    void RunJob(string title, string kind, System.Threading.ThreadStart body);
    void PostProgress(string text, double pct);
}

interface ISelfTestHooksHost
{
    IDrawerHost App { get; }
    Window ShellWindow { get; }
    bool DrawerVisible { get; }
    ScrollViewer ScrollArea { get; }
    string VisibleRowsText { get; }
    int Tab { get; }
    int ViewMode { get; }
    void OpenDrawer(bool activate);
    void CloseDrawer();
    void SetTab(int index);
    int CursorDistanceToWindowPx();
    void PushUndo(string label, List<string> from, List<string> to, string kind);
    void UndoLast();
    int UndoCount { get; }
}

/// <summary>v211-bootstrapctl: DrawerWindow 构造期初始化主体对壳的窄契约。</summary>
interface IWindowBootstrapHost
{
    IDrawerHost App { get; }
    Window ShellWindow { get; }
    Border RootBorder { get; }
    bool Pinned { get; set; }
    bool GlassOn { get; }
    bool GlassLiveOn { get; }
    void BuildUi();
    void ApplyPinVisual();
    void InitGlassLive(IntPtr cornerHwnd);
    void FallbackOpaque();
    void ApplyPointerSettings();
    void WireWindow();
}

/// <summary>v1.1: 新手向导覆盖层控制器（L4）的宿主契约。</summary>
interface IOnboardingHost
{
    Settings Settings { get; }
    Window ShellWindow { get; }
    bool TryLiveTheme(string id);
    bool TryLiveMaterial(string mat);
    void ApplyPointerFx(int level);
    bool PickShelfPath(out string chosen);
    void FinishOnboarding(bool applyAutostart, string shelfPath);
    void CloseOnboarding();
    void AddOverlay(UIElement overlay);
    void RemoveOverlayAnimated(UIElement overlay);
    void OverlayOpenFx(UIElement overlay);
    Border TcIconButton(string glyph, string tip, Action act);
    Border TcButton(string text, bool primary, Action act);
}

/// <summary>v280-glassreveal: 玻璃显现加载动画的宿主窄契约。</summary>
interface IGlassRevealHost
{
    Grid RevealLayers { get; }
    Grid RevealGrid { get; }
    bool RevealGlassMode { get; }
    bool RevealGlassAvailable { get; }
    bool RevealGlassFailed { get; }
    void RevealArmGlass(Action onFirstFrame);
    void RevealReleaseArm();
    void RevealAbortArm();
    void RevealGlassSet(double opacity);
    void RevealGlassFade(double to, int ms, Action done);
}

partial class DrawerWindow : IOnboardingHost, IOverlayHost, IMovePickerHost, IActivityCenterHost, IThemeCenterHost, ISmartSetCenterHost, ISettingsCenterHost, ISortViewHost, INavHost, IRenameHost, IPreviewHost, IBoxSelectionHost, IHoverDockHost, IPlanHost, IBarHost, ICanvasBarHost, IDropHost, IDragHost, IShelfHost, IMenusHost, IJobsHost, IScrollHost, ITabDataHost, IClipboardHost, ISelectionHost, IAutoCollapseHost, IWatchHost, IWorkbenchNavHost, IWorkbenchChromeHost, IFilterChromeHost, IWorkbenchShelfHost, IOverlayScrollHost, ISearchChromeHost,
    IShelfCrumbHost,
    IWorkbenchDropHost,
    IToastProgressHost,
    IWindowStateHost,
    IWorkbenchWindowHost,
    IWindowLifecycleHost,
    IHeaderTabsHost,
    IOverlayChromeHost,
    IFooterChromeHost,
    IContentAreaHost,
    IWorkbenchLayoutHost,
    IWorkbenchTileHost,
    IWorkbenchContentHost,
    IWorkbenchPointerHost,
    IOpenDrawerHost,
    ICardTailHost,
    ISurfaceInitHost,
    ICardVisualHost,
    IWindowWiringHost,
    ICardBuildHost,
    ICardRebuildHost,
    ICardActionsHost,
    ICardMouseHost,
    IConvertHost,
    ISelfTestHooksHost,
    IWindowBootstrapHost,
    IGlassRevealHost
{
    void IOverlayHost.AddOverlay(UIElement overlay) { AddOverlay(overlay); }
    void IOverlayHost.RemoveOverlay(UIElement overlay) { RemoveOverlay(overlay); }
    void IOverlayHost.RemoveOverlayAnimated(UIElement overlay) { RemoveOverlayAnimated(overlay); }
    void IOverlayHost.OverlayOpenFx(UIElement overlay) { OverlayOpenFx(overlay); }

    Settings IMovePickerHost.Settings { get { return Settings; } }
    int IMovePickerHost.PickerMove(List<FileItem> items, string destDir, string destLabel) { return PickerMove(items, destDir, destLabel); }
    void IMovePickerHost.PickerCopy(List<FileItem> items, string destDir, string destLabel) { PickerCopy(items, destDir, destLabel); }
    void IMovePickerHost.Toast(string msg, int ms, string sub) { Toast(msg, ms, sub); }
    void IMovePickerHost.AfterPicker() { AfterPicker(); }

    bool IActivityCenterHost.IsUiThread { get { return Dispatcher.CheckAccess(); } }
    void IActivityCenterHost.PostToUi(Action act) { Dispatcher.BeginInvoke(act); }
    bool IActivityCenterHost.OverlayOpen { get { return _overlay != null; } }
    bool IActivityCenterHost.IsWorkbenchOpen() { return IsWorkbenchOpen(); }
    void IActivityCenterHost.CloseWorkbenchForReset() { CloseWorkbenchForReset(); }
    void IActivityCenterHost.AddOverlay(UIElement overlay) { AddOverlay(overlay); }
    void IActivityCenterHost.RemoveOverlayAnimated(UIElement overlay) { RemoveOverlayAnimated(overlay); }
    void IActivityCenterHost.OverlayOpenFx(UIElement overlay) { OverlayOpenFx(overlay); }
    Border IActivityCenterHost.TcIconButton(string glyph, string tip, Action act) { return TcIconButton(glyph, tip, act); }
    Border IActivityCenterHost.TcButton(string text, bool primary, Action act) { return TcButton(text, primary, act); }
    Border IActivityCenterHost.ScUndoRow(UndoRec rec, string prefix) { return ScUndoRow(rec, prefix); }
    void IActivityCenterHost.UndoLast() { UndoLast(); }
    List<UndoRec> IActivityCenterHost.LoadUndoHistory(int max) { return LoadUndoHistory(max); }

    HashSet<string> IPreviewHost.TextPreviewExts { get { return _textPreviewExts; } }
    Border IPreviewHost.PreviewBox { get { return _previewBox; } }
    Popup IPreviewHost.PreviewPop { get { return _previewPop; } }
    TextBlock IPreviewHost.PreviewText { get { return _previewText; } }
    Border IPreviewHost.PreviewImgBox { get { return _previewImgBox; } }
    TextBlock IPreviewHost.PreviewName { get { return _previewName; } }
    TextBlock IPreviewHost.PreviewMeta { get { return _previewMeta; } }
    DispatcherTimer IPreviewHost.PreviewTimer { get { return _previewTimer; } }
    FileItem IPreviewHost.PreviewItem { get { return _previewItem; } set { _previewItem = value; } }
    Dictionary<string, BitmapSource> IPreviewHost.PreviewCache { get { return _previewCache; } }
    Dictionary<string, BitmapSource> IPreviewHost.ThumbCache { get { return _thumbCache; } }
    HashSet<string> IPreviewHost.ThumbQueued { get { return _thumbQueued; } }
    Queue<object[]> IPreviewHost.ThumbQueue { get { return _thumbQueue; } }
    Queue<string> IPreviewHost.ThumbOrder { get { return _thumbOrder; } }
    int IPreviewHost.ThumbActive { get { return _thumbActive; } set { _thumbActive = value; } }
    Dictionary<string, Image> IPreviewHost.CardImages { get { return _cardImg; } }
    Dictionary<string, Border> IPreviewHost.Cards { get { return _cards; } }
    Dictionary<string, Border> IPreviewHost.WbTiles { get { return _wbTiles; } }
    bool IPreviewHost.WbOpen { get { return _wbOpen; } }
    List<FileItem> IPreviewHost.Items { get { return _items; } }
    ScrollViewer IPreviewHost.Scroll { get { return _scroll; } }
    Window IPreviewHost.Window { get { return this; } }
    bool IPreviewHost.IsWindowVisible { get { return IsVisible; } }
    string IPreviewHost.ItemSizeText(FileItem it) { return ItemSizeText(it); }
    string IPreviewHost.ItemWhenText(FileItem it) { return ItemWhenText(it); }
    void IPreviewHost.Refresh() { Refresh(); }
    void IPreviewHost.Grace(int ms) { Grace(ms); }
    void IPreviewHost.PostUi(Action act) { Dispatcher.BeginInvoke(act); }
    void IPreviewHost.PostUiBackground(Action act) { Dispatcher.BeginInvoke(act, DispatcherPriority.Background); }
    // ===== v160: 框选/滚轮控制器 IBoxSelectionHost =====
    bool IBoxSelectionHost.OverlayOpen { get { return _overlay != null; } }
    bool IBoxSelectionHost.BoxArmed { get { return _boxArmed; } set { _boxArmed = value; } }
    bool IBoxSelectionHost.Boxing { get { return _boxing; } set { _boxing = value; } }
    bool IBoxSelectionHost.BoxCtrl { get { return _boxCtrl; } set { _boxCtrl = value; } }
    bool IBoxSelectionHost.BoxSubtract { get { return _boxSubtract; } set { _boxSubtract = value; } }
    bool IBoxSelectionHost.DragArmed { get { return _dragArmed; } set { _dragArmed = value; } }
    bool IBoxSelectionHost.DragMoved { get { return _dragMoved; } set { _dragMoved = value; } }
    bool IBoxSelectionHost.Multi { get { return _multi; } set { _multi = value; } }
    string IBoxSelectionHost.BoxPressedCard { get { return _boxPressedCard; } set { _boxPressedCard = value; } }
    bool IBoxSelectionHost.SuppressCardUp { set { _suppressCardUp = value; } }
    HashSet<string> IBoxSelectionHost.BoxHit { get { return _boxHit; } }
    HashSet<string> IBoxSelectionHost.BoxAdded { get { return _boxAdded; } }
    HashSet<string> IBoxSelectionHost.Sel { get { return _sel; } }
    Point IBoxSelectionHost.BoxStartContent { get { return _boxStartContent; } set { _boxStartContent = value; } }
    Point IBoxSelectionHost.BoxStart { get { return _boxStart; } set { _boxStart = value; } }
    double IBoxSelectionHost.WheelFrac { get { return _wheelFrac; } set { _wheelFrac = value; } }
    string IBoxSelectionHost.RenamingKey { get { return _renamingKey; } }
    Dictionary<string, TextBox> IBoxSelectionHost.InlineEdits { get { return _inlineEdits; } }
    Dictionary<string, Border> IBoxSelectionHost.Cards { get { return _cards; } }
    Dictionary<string, FileItem> IBoxSelectionHost.ByKey { get { return _byKey; } }
    Grid IBoxSelectionHost.HostGrid { get { return _host; } }
    FrameworkElement IBoxSelectionHost.WrapHost { get { return _wrap; } }
    ScrollViewer IBoxSelectionHost.Scroll { get { return _scroll; } }
    System.Windows.Shapes.Rectangle IBoxSelectionHost.Rubber { get { return _rubber; } }
    TextBlock IBoxSelectionHost.CountText { get { return _count; } }
    DispatcherTimer IBoxSelectionHost.AutoScrollTimer { get { return _autoScroll; } set { _autoScroll = value; } }
    bool IBoxSelectionHost.IsAncestor(DependencyObject parent, DependencyObject child) { return WpfTree.IsAncestorOf(parent, child); }
    bool IBoxSelectionHost.CaptureHostMouse()
    {
        try { if (_host != null) { _host.CaptureMouse(); return true; } }
        catch (Exception __ex) { Log.Swallow(__ex); }
        return false;
    }
    void IBoxSelectionHost.ReleaseHostMouse()
    {
        try { if (_host != null && _host.IsMouseCaptured) _host.ReleaseMouseCapture(); }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }
    void IBoxSelectionHost.HoverDockCancel(bool log) { HoverDockCancel(log); }
    void IBoxSelectionHost.EnterWorkbench() { EnterWorkbench(); }
    void IBoxSelectionHost.CommitInlineRename() { CommitInlineRename(); }
    void IBoxSelectionHost.ToggleSel(FileItem it) { ToggleSel(it); }
    void IBoxSelectionHost.ClearSelection() { ClearSelection(); }
    void IBoxSelectionHost.ApplySelectionVisual() { ApplySelectionVisual(); }
    void IBoxSelectionHost.UpdateMultiVisual() { UpdateMultiVisual(); }
    void IBoxSelectionHost.UpdateCountText() { UpdateCountText(); }
    void IBoxSelectionHost.SelAdd(string key) { SelAdd(key); }
    void IBoxSelectionHost.SelRemove(string key) { SelRemove(key); }
    void IBoxSelectionHost.ClearLocateHint() { ClearLocateHint(); }
    // ===== v161: 悬停放大控制器 IHoverDockHost =====
    Settings IHoverDockHost.HoverSettings { get { return _app != null ? _app.S : null; } }
    bool IHoverDockHost.HoverBlocked(int view)
    {
        if (_overlay != null || _boxing || _dragArmed || _renamingKey != null || _renameItem != null) return true;
        if (view == 1 && (_wbTDragging || _wbHDragging)) return true;
        return false;
    }
    bool IHoverDockHost.HoverWbOpen { get { return _wbOpen; } }
    int IHoverDockHost.HoverTab { get { return _tab; } }
    int IHoverDockHost.HoverViewMode { get { return _viewMode; } }
    Dictionary<string, Border> IHoverDockHost.HoverWbTiles { get { return _wbTiles; } }
    ScrollViewer IHoverDockHost.HoverScroll { get { return _scroll; } }
    UIElementCollection IHoverDockHost.HoverWrapChildren { get { return _wrap != null ? _wrap.Children : null; } }
    Window IHoverDockHost.HoverWindow { get { return this; } }
    bool IHoverDockHost.HoverIsVisible { get { return IsVisible; } }
    FileItem IHoverDockHost.FindItemByKey(string key) { return FindItem(key); }
    void IHoverDockHost.HoverGrace(int ms) { Grace(ms); }
    void IHoverDockHost.HoverRefresh() { Refresh(); }
    void IHoverDockHost.HoverSetTab(int index) { SetTab(index); }
    void IHoverDockHost.HoverEnterWorkbench() { EnterWorkbench(); }
    void IHoverDockHost.HoverApplyDemoView(int view)
    {
        _viewMode = view;   // 只改运行时视图，用于截图；不写 settings
        if (_wrap != null) _wrap.SetView(_viewMode);
        _lastSig = null;
        Refresh();
    }
    // v1.0.1: 列表行悬停不再抑制指针光晕（用户反馈文件页光晕断续、不跟手）
    void IHoverDockHost.HoverRowHalo(bool suppress)
    {
    }

    // ===== v162: IPlanHost 显式实现（整理计划控制器） =====
    Settings IPlanHost.PlanSettings { get { return _app != null ? _app.S : null; } }
    bool IPlanHost.OverlayOpen { get { return _overlay != null; } }
    int IPlanHost.PlanTab { get { return _tab; } }
    bool IPlanHost.PlanBoxing { get { return _boxing; } }
    HashSet<string> IPlanHost.PlanSel { get { return _sel; } }
    TextBox IPlanHost.PlanSearch { get { return _search; } }
    Border IPlanHost.SuggestBar { get { return _suggestBar; } }
    FrameworkElement IPlanHost.PlanRoot { get { return _planRoot; } set { _planRoot = value; } }
    bool IPlanHost.PlanRunning { get { return _planRunning; } set { _planRunning = value; } }
    bool IPlanHost.PlanRulesView { get { return _planRulesView; } set { _planRulesView = value; } }
    bool IPlanHost.PlanScanning { get { return _planScanning; } set { _planScanning = value; } }
    bool IPlanHost.IsWorkbenchOpen() { return IsWorkbenchOpen(); }
    void IPlanHost.CloseWorkbenchForReset() { CloseWorkbenchForReset(); }
    void IPlanHost.AddOverlay(UIElement overlay) { AddOverlay(overlay); }
    void IPlanHost.RemoveOverlayAnimated(UIElement overlay) { RemoveOverlayAnimated(overlay); }
    void IPlanHost.OverlayOpenFx(UIElement overlay) { OverlayOpenFx(overlay); }
    void IPlanHost.Grace(int ms) { Grace(ms); }
    void IPlanHost.PostUi(Action act) { Dispatcher.BeginInvoke(act); }
    void IPlanHost.PostUiInput(Action act) { Dispatcher.BeginInvoke(act, DispatcherPriority.Input); }
    Border IPlanHost.BarButton(string text, string color, Action onClick) { return BarButton(text, color, onClick); }
    void IPlanHost.SetTip(FrameworkElement el, object content) { SetTip(el, content); }
    void IPlanHost.UpdateBars() { UpdateBars(); }
    void IPlanHost.Refresh() { Refresh(); }
    void IPlanHost.ShowToast(string msg, int ms, string sub) { ShowToast(msg, ms, sub); }
    Window IPlanHost.OwnerWindow { get { return this; } }
    void IPlanHost.AddMenuCheck(ContextMenu cm, string text, bool on, Action act) { AddMenuCheck(cm, text, on, act); }
    void IPlanHost.AddMenuItem(ContextMenu cm, string text, Action act) { AddMenuItem(cm, text, act); }
    void IPlanHost.OpenFlyout(ContextMenu cm, Point p) { OpenFlyout(cm, p); }
    bool IPlanHost.PlanMoveOne(string src, string destDir, out string finalPath)
    {
        ConflictCtx ctx = new ConflictCtx();
        ctx.Policy = "rename";
        return MovePathJob(src, destDir, ctx, out finalPath, false);
    }
    void IPlanHost.PlanPushUndo(string label, List<string> from, List<string> to, string kind) { PushUndo(label, from, to, kind); }

    // ===== v163: IBarHost 显式实现（动作条 / 智能建议条控制器） =====
    Settings IBarHost.BarSettings { get { return _app != null ? _app.S : null; } }
    Grid IBarHost.BarGrid { get { return _grid; } }
    Border IBarHost.ActionBar { get { return _actionBar; } set { _actionBar = value; } }
    Border IBarHost.SuggestBar { get { return _suggestBar; } set { _suggestBar = value; } }
    int IBarHost.BarTab { get { return _tab; } }
    TextBox IBarHost.BarSearch { get { return _search; } }
    List<FileItem> IBarHost.BarItems { get { return _items; } }
    HashSet<string> IBarHost.BarSel { get { return _sel; } }
    bool IBarHost.BarOverlayOpen { get { return _overlay != null; } }
    bool IBarHost.BarBoxing { get { return _boxing; } }
    bool IBarHost.FlyCheckBottom { get { return _flyCheckBottom; } set { _flyCheckBottom = value; } }
    string IBarHost.SuggestFxSig { get { return _suggestFxSig; } set { _suggestFxSig = value; } }
    FileItem IBarHost.FindItemByKey(string key) { return FindItem(key); }
    void IBarHost.UpdatePlanEntryFromBar() { UpdatePlanEntry(); }
    void IBarHost.OpenFlyoutBar(ContextMenu cm, Point p) { OpenFlyout(cm, p); }
    void IBarHost.Grace(int ms) { Grace(ms); }
    void IBarHost.DragOutGroupBar(FrameworkElement src, List<FileItem> items) { DragOutGroup(src, items); }
    void IBarHost.ClipboardSelectionItemsBar(List<FileItem> items, bool cut) { ClipboardSelectionItems(items, cut); }
    void IBarHost.BrowseMoveToBar(List<FileItem> items) { BrowseMoveTo(items); }
    ContextMenu IBarHost.MakeCanvasBarMenuBar(List<FileItem> items) { return MakeCanvasBarMenu(items); }
    ContextMenu IBarHost.MakeZipMenuBar(List<FileItem> items) { return MakeZipMenu(items); }
    void IBarHost.BeginInlineRenameBar(FileItem it) { BeginInlineRename(it); }
    void IBarHost.BatchRenameBar() { BatchRename(); }
    void IBarHost.DeleteSelectionBar() { DeleteSelection(); }
    int IBarHost.MoveItemsToBar(List<FileItem> items, string destDir, string destLabel, bool deferRefresh) { return MoveItemsTo(items, destDir, destLabel, deferRefresh); }
    void IBarHost.ShowToastBar(string msg, int ms, string sub) { ShowToast(msg, ms, sub); }
    void IBarHost.SyncActionDock(bool visible, Border bar) { FooterChromeCtl.SyncActionDock(visible, bar); }

    // ---- ICanvasBarHost (v164-canvasbarctl) ----
    int ICanvasBarHost.CanvasTab { get { return _tab; } }
    List<FileItem> ICanvasBarHost.CanvasItems { get { return _items; } }
    Settings ICanvasBarHost.CanvasSettings { get { return _app != null ? _app.S : null; } }
    string ICanvasBarHost.CanvasFilter { get { return _canvasFilter; } set { _canvasFilter = value; } }
    string ICanvasBarHost.CanvasFilterScope { get { return _canvasFilterScope; } set { _canvasFilterScope = value; } }
    Grid ICanvasBarHost.CanvasBarWrap { get { return _canvasBarWrap; } set { _canvasBarWrap = value; } }
    StackPanel ICanvasBarHost.CanvasChips { get { return _canvasChips; } set { _canvasChips = value; } }
    System.Windows.Shapes.Ellipse ICanvasBarHost.CanvasScopeDot { get { return _scopeDot; } }
    Window ICanvasBarHost.CanvasWindow { get { return this; } }
    bool ICanvasBarHost.CanvasWorkbenchOpen { get { return _wbOpen; } }
    string ICanvasBarHost.CanvasSearchQuery { get { return _search != null ? (_search.Text ?? "") : ""; } }
    string ICanvasBarHost.CanvasDragKeysFormat { get { return DragKeysFormat; } }
    bool ICanvasBarHost.CanvasInternalDropped { get { return _dragInternalDropped; } set { _dragInternalDropped = value; } }
    double ICanvasBarHost.CanvasScrollOffset { get { return _scroll != null ? _scroll.VerticalOffset : 0; } }
    double ICanvasBarHost.CanvasGroupOffset(string label) { return _wrap != null ? _wrap.GroupTop(label) : -1; }
    FrameworkElement ICanvasBarHost.CanvasGroupHeader(string label)
    {
        if (_wrap == null) return null;
        UpdateLayout();
        return _wrap.GroupHeaderView(label);
    }
    void ICanvasBarHost.CanvasScrollToOffset(double offset) { if (_scroll != null) _scroll.ScrollToVerticalOffset(offset); }
    void ICanvasBarHost.CanvasApplyFilter(string scope, string cid)
    {
        _lastSig = null;
        MarkScrollRestore();
        Refresh();
        ContentSwitchFx();   // v110: 画布条切换内容轻淡入上移
        Log.Write("canvas filter scope=" + scope + " -> " + (_canvasFilter.Length == 0 ? "all" : _canvasFilter));
    }
    void ICanvasBarHost.CanvasAfterChangeRefresh()
    {
        _lastSig = null;
        Grace(6000);
        Refresh();
        if (_wbOpen) RebuildWorkbench();
        Log.Write("canvas change -> refresh");
    }
    void ICanvasBarHost.CanvasToggleCollapsed(string key)
    {
        if (_wbCollapsed.Contains(key)) _wbCollapsed.Remove(key); else _wbCollapsed.Add(key);
        SaveWbCollapsed();
        RebuildWorkbench();
        Log.Write("workbench collapse " + key + " = " + _wbCollapsed.Contains(key));
    }
    void ICanvasBarHost.CanvasShowFlyout(ContextMenu sm, Point at)
    {
        _flyCheckBottom = false;
        OpenFlyout(sm, at);
        Grace(8000);
    }
    void ICanvasBarHost.AddMenuItem(ContextMenu m, string text, Action click) { AddMenuItem(m, text, click); }
    void ICanvasBarHost.AddMenuCheck(ContextMenu m, string text, bool on, Action click) { AddMenuCheck(m, text, on, click); }
    void ICanvasBarHost.ShowToast(string msg) { ShowToast(msg); }
    // ---- v165: IDropHost ----
    bool IDropHost.WbOpen { get { return _wbOpen; } }
    bool IDropHost.SelfDrag { get { return _selfDrag; } }
    bool IDropHost.OverBin { get { return _overBin; } }
    int IDropHost.Tab { get { return _tab; } set { _tab = value; } }
    string IDropHost.ShelfDir { get { return _shelfDir; } set { _shelfDir = value; } }
    Settings IDropHost.DropSettings { get { return _app != null ? _app.S : null; } }
    string IDropHost.DragKeysFormatKey { get { return DragKeysFormat; } }
    int IDropHost.LastDragOverAt { get { return _lastDragOverAt; } set { _lastDragOverAt = value; } }
    double IDropHost.DragScrollDy { get { return _dragScrollDy; } set { _dragScrollDy = value; } }
    DispatcherTimer IDropHost.DragScrollTimer { get { return _dragScrollTimer; } }
    string IDropHost.DropHintLast { get { return _dropHintLast; } set { _dropHintLast = value; if (value == null && _footerChromeCtl != null) _footerChromeCtl.HideDropDock(); } }
    DateTime IDropHost.HintAt { get { return _hintAt; } set { _hintAt = value; } }
    string IDropHost.HintPending { get { return _hintPending; } set { _hintPending = value; } }
    DispatcherTimer IDropHost.HintTimer { get { return _hintTimer; } set { _hintTimer = value; } }
    Border IDropHost.TabHoverBorder { get { return _tabHoverBorder; } }
    int IDropHost.TabHoverIdx { get { return _tabHoverIdx; } }
    DateTime IDropHost.TabHoverStart { get { return _tabHoverStart; } }
    string IDropHost.SpringKey { get { return _springKey; } set { _springKey = value; } }
    DispatcherTimer IDropHost.SpringTimer { get { return _springTimer; } set { _springTimer = value; } }
    TextBlock IDropHost.CountText { get { return _count; } }
    ScrollViewer IDropHost.ScrollArea { get { return _scroll; } }
    void IDropHost.ShowToast(string msg, int ms, string sub) { ShowToast(msg, ms, sub); }
    void IDropHost.Grace(int ms) { Grace(ms); }
    void IDropHost.GraceSoon() { GraceSoon(); }
    void IDropHost.SetTab(int index) { SetTab(index); }
    void IDropHost.Refresh() { Refresh(); }
    string IDropHost.CurrentDir() { return CurrentDir(); }
    string IDropHost.ShortDirOf(string dir) { return ShortDir(dir); }
    string IDropHost.ShortDirNameOf(string dir) { return ShortDirName(dir); }
    void IDropHost.HandleDragAutoScroll(DragEventArgs e) { HandleDragAutoScroll(e); }
    void IDropHost.UpdateTabHover(DragEventArgs e) { UpdateTabHover(e); }
    void IDropHost.CancelTabHover() { CancelTabHover(); }
    void IDropHost.ClearCutAfterDrop() { ClearCutAfterDrop(); }
    void IDropHost.WbDragOver(DragEventArgs e) { WbDragOver(e); }
    void IDropHost.WbDropHandle(DragEventArgs e) { WbDropHandle(e); }
    bool IDropHost.WantMove(DragEventArgs e) { return WantMove(e); }
    bool IDropHost.MoveOne(string src, string destDir) { return MoveTo(src, destDir); }
    bool IDropHost.CopyOne(string src, string destDir) { return CopyTo(src, destDir); }
    void IDropHost.ShowDropDock(string main, string sub, bool recycle) { FooterChromeCtl.ShowDropDock(main, sub, recycle); }
    void IDropHost.HideDropDock() { FooterChromeCtl.HideDropDock(); }

    // ---- v166: IDragHost（Part.Drag.cs → DragController）----
    Window IDragHost.DragWindow { get { return this; } }
    Window IDragHost.PickWindow { get { return _pick; } }
    Border IDragHost.RootGrid { get { return _root; } }
    Grid IDragHost.MainGrid { get { return _grid; } }
    Border IDragHost.MiniPanel { get { return _mini; } }
    Border IDragHost.BinCard { get { return _binCard; } }
    TextBlock IDragHost.CountText { get { return _count; } }
    ScrollViewer IDragHost.DragScroll { get { return _scroll; } }
    HashSet<string> IDragHost.Sel { get { return _sel; } }
    Dictionary<string, int> IDragHost.SelTab { get { return _selTab; } }
    List<FileItem> IDragHost.DragGroup { get { return _dragGroup; } }
    List<string> IDragHost.DragSnapSel { get { return _dragSnapSel; } }
    List<UIElement> IDragHost.DragHiddenKids { get { return _dragHiddenKids; } }
    Window IDragHost.GhostWindow { get { return _ghost; } set { _ghost = value as DragGhost; } }
    TextBlock IDragHost.GhostSub { get { return _ghostSub; } set { _ghostSub = value; } }
    DispatcherTimer IDragHost.DragWatch { get { return _dragWatch; } set { _dragWatch = value; } }
    DispatcherTimer IDragHost.DragScrollTimer { get { return _dragScrollTimer; } set { _dragScrollTimer = value; } }
    bool IDragHost.SelfDrag { get { return _selfDrag; } set { _selfDrag = value; } }
    bool IDragHost.SuppressDeactivate { get { return _suppressDeactivate; } set { _suppressDeactivate = value; } }
    bool IDragHost.Multi { get { return _multi; } set { _multi = value; } }
    bool IDragHost.DragSnapMulti { get { return _dragSnapMulti; } set { _dragSnapMulti = value; } }
    bool IDragHost.DragInternalDropped { get { return _dragInternalDropped; } set { _dragInternalDropped = value; } }
    bool IDragHost.DragDropped { get { return _dragDropped; } set { _dragDropped = value; } }
    bool IDragHost.DragCollapsed { get { return _dragCollapsed; } set { _dragCollapsed = value; } }
    bool IDragHost.DragArmed { get { return _dragArmed; } }
    bool IDragHost.DragGlowWant { get { return _dragGlowWant; } set { _dragGlowWant = value; } }
    bool IDragHost.HomeValid { get { return _homeValid; } set { _homeValid = value; } }
    bool IDragHost.DragHomeMoved { get { return _dragHomeMoved; } set { _dragHomeMoved = value; } }
    bool IDragHost.RootSkinSaved { get { return _rootSkinSaved; } set { _rootSkinSaved = value; } }
    double IDragHost.HomeLeft { get { return _homeLeft; } set { _homeLeft = value; } }
    double IDragHost.HomeTop { get { return _homeTop; } set { _homeTop = value; } }
    Point IDragHost.HomeTL { get { return _homeTL; } set { _homeTL = value; } }
    Point IDragHost.HomeBR { get { return _homeBR; } set { _homeBR = value; } }
    string IDragHost.MiniName { get { return _miniName; } set { _miniName = value; } }
    int IDragHost.MiniCount { get { return _miniCount; } set { _miniCount = value; } }
    string IDragHost.DragOutTarget { get { return _dragOutTarget; } set { _dragOutTarget = value; } }
    string IDragHost.DragKeysFormat { get { return DragKeysFormat; } }
    double IDragHost.DragScrollDy { get { return _dragScrollDy; } set { _dragScrollDy = value; } }
    int IDragHost.LastDragOverAt { get { return _lastDragOverAt; } set { _lastDragOverAt = value; } }
    Effect IDragHost.SavedRootFx { get { return _savedRootFx; } set { _savedRootFx = value; } }
    Thickness IDragHost.SavedRootBorder { get { return _savedRootBorder; } set { _savedRootBorder = value; } }
    FileItem IDragHost.FindItem(string key) { return FindItem(key); }
    bool IDragHost.IsSelected(FileItem it) { return IsSelected(it); }
    void IDragHost.SelAdd(string key) { SelAdd(key); }
    void IDragHost.ApplySelectionVisual() { ApplySelectionVisual(); }
    void IDragHost.UpdateMultiVisual() { UpdateMultiVisual(); }
    void IDragHost.RefreshAll() { Refresh(); }
    void IDragHost.DebounceNow() { Debounce(); }
    void IDragHost.ResetPanelState() { ResetPanelState(); }
    void IDragHost.Grace(int ms) { Grace(ms); }
    void IDragHost.ShowToast(string msg, int ms, string sub) { ShowToast(msg, ms, sub); }
    void IDragHost.RefreshGlow() { RefreshGlow(); }
    void IDragHost.HoverDockCancelNow(bool log) { HoverDockCancel(log); }
    void IDragHost.NoteSelfDesktopDrop(string[] paths) { NoteSelfDesktopDrop(paths); }
    // ---- v167: IShelfHost ----
    Settings IShelfHost.ShelfSettings { get { return _app.S; } }
    string IShelfHost.ShelfDir { get { return _shelfDir; } set { _shelfDir = value; } }
    int IShelfHost.ShelfTab { get { return _tab; } set { _tab = value; } }
    TextBox IShelfHost.ShelfSearch { get { return _search; } }
    string IShelfHost.PendingRenamePath { get { return _pendingRenamePath; } set { _pendingRenamePath = value; } }
    StackPanel IShelfHost.ShelfBar { get { return _shelfBar; } }
    StackPanel IShelfHost.ShelfFixed { get { return _shelfFixed; } }
    StackPanel IShelfHost.ShelfTail { get { return _shelfTail; } }
    ScrollViewer IShelfHost.ShelfScroll { get { return _shelfScroll; } }
    Dictionary<string, Border> IShelfHost.ShelfChips { get { return _shelfChips; } }
    Dictionary<string, System.Windows.Documents.Run> IShelfHost.ShelfSizeRuns { get { return _shelfSizeRuns; } }
    Dictionary<string, long[]> IShelfHost.ShelfSizes { get { return _shelfSizes; } }
    TextBlock IShelfHost.ShelfCount { get { return _count; } }
    bool IShelfHost.ShelfSelfDrag { get { return _selfDrag; } }
    List<FileItem> IShelfHost.ShelfDragGroup { get { return _dragGroup; } }
    bool IShelfHost.ShelfDragInternalDropped { get { return _dragInternalDropped; } set { _dragInternalDropped = value; } }
    string IShelfHost.DropHintLast { get { return _dropHintLast; } set { _dropHintLast = value; if (value == null && _footerChromeCtl != null) _footerChromeCtl.HideDropDock(); } }
    string IShelfHost.SpringKey { get { return _springKey; } }
    bool IShelfHost.SuppressDeactivate { get { return _suppressDeactivate; } set { _suppressDeactivate = value; } }
    List<FileItem> IShelfHost.ItemsList { get { return _items; } }
    List<FileItem> IShelfHost.MoveAllPending { get { return _moveAllPending; } set { _moveAllPending = value; } }
    Border IShelfHost.MoveAllConfirmBar { get { return _confirmBar; } }
    TextBlock IShelfHost.MoveAllConfirmText { get { return _confirmTxt; } }
    string IShelfHost.DesktopMark { get { return DesktopMark; } }
    string IShelfHost.DragKeysFormat { get { return DragKeysFormat; } }
    Window IShelfHost.OwnerWindow { get { return this; } }
    void IShelfHost.RefreshShelf() { Refresh(); }
    void IShelfHost.GraceAfterMenu() { GraceAfterMenu(); }
    void IShelfHost.Grace(int ms) { Grace(ms); }
    void IShelfHost.GraceSoon() { GraceSoon(); }
    void IShelfHost.SetTab(int index) { SetTab(index); }
    void IShelfHost.ShowToast(string msg) { ShowToast(msg); }
    void IShelfHost.ShowToast(string msg, int ms) { ShowToast(msg, ms); }
    void IShelfHost.ShowToast(string msg, int ms, string sub) { ShowToast(msg, ms, sub); }
    void IShelfHost.ShowWarn(string title, string msg) { ShowWarn(title, msg); }
    ContextMenu IShelfHost.MakeShelfMenu(string dir) { return MakeShelfMenu(dir); }
    void IShelfHost.BeginRenameItem(FileItem it) { BeginRename(it); }
    List<FileItem> IShelfHost.LoadAllItems() { return LoadAll(); }
    bool IShelfHost.HasVirtualFiles(IDataObject data) { return HasVirtualFiles(data); }
    DragDropEffects IShelfHost.PickDropEffect(DragEventArgs e) { return PickDropEffect(e); }
    void IShelfHost.DropHint(string label) { DropHint(label); }
    void IShelfHost.StartSpring(string key) { StartSpring(key); }
    int IShelfHost.DropVirtualFiles(IDataObject data, string targetDir) { return DropVirtualFiles(data, targetDir); }
    int IShelfHost.MoveItemsTo(List<FileItem> items, string destDir, string destLabel, bool deferRefresh) { return MoveItemsTo(items, destDir, destLabel, deferRefresh); }
    void IShelfHost.ClearCutAfterDrop() { ClearCutAfterDrop(); }
    bool IShelfHost.WantMove(DragEventArgs e) { return WantMove(e); }
    bool IShelfHost.MoveOneFile(string src, string destDir) { return MoveTo(src, destDir); }
    bool IShelfHost.CopyOneFile(string src, string destDir) { return CopyTo(src, destDir); }
    void IShelfHost.InvokeShelfUi(Action a) { Dispatcher.BeginInvoke(a); }
    void IShelfHost.InvokeShelfUiLoaded(Action a) { Dispatcher.BeginInvoke(DispatcherPriority.Loaded, a); }
    // ---- v168: IMenusHost ----
    Settings IMenusHost.Settings { get { return _app.S; } }
    System.Windows.Threading.Dispatcher IMenusHost.Dispatcher { get { return Dispatcher; } }
    string IMenusHost.DesktopPath { get { return DesktopPath; } }
    HashSet<string> IMenusHost.Sel { get { return _sel; } }
    bool IMenusHost.Multi { get { return _multi; } set { _multi = value; } }
    Dictionary<string, FileItem> IMenusHost.ById { get { return _byKey; } }
    Dictionary<string, Border> IMenusHost.Cards { get { return _cards; } }
    List<FileItem> IMenusHost.Items { get { return _items; } }
    int IMenusHost.Tab { get { return _tab; } }
    string IMenusHost.ShelfDir { get { return _shelfDir; } set { _shelfDir = value; } }
    FilterKind IMenusHost.Filter { get { return _filter; } }
    string IMenusHost.TagFilter { get { return _tagFilter; } }
    ContextMenu IMenusHost.FlyoutMenu { get { return _flyoutMenu; } set { _flyoutMenu = value; } }
    ContextMenu IMenusHost.FlyoutOwner { get { return _flyoutOwner; } set { _flyoutOwner = value; } }
    MenuItem IMenusHost.FlyoutItem { get { return _flyoutItem; } set { _flyoutItem = value; } }
    MenuItem IMenusHost.LastHoverItem { get { return _lastHoverItem; } set { _lastHoverItem = value; } }
    int IMenusHost.LastHoverAt { get { return _lastHoverAt; } set { _lastHoverAt = value; } }
    int IMenusHost.MenuCount { get { return _menuCount; } set { _menuCount = value; } }
    string IMenusHost.LastSig { get { return _lastSig; } set { _lastSig = value; } }
    bool IMenusHost.FlyCheckRight { get { return _flyCheckRight; } set { _flyCheckRight = value; } }
    bool IMenusHost.FlyCheckBottom { get { return _flyCheckBottom; } set { _flyCheckBottom = value; } }
    Window IMenusHost.OwnerWindow { get { return this; } }
    IMovePickerHost IMenusHost.PickerHost { get { return this; } }
    void IMenusHost.AddUndoMenuItem(ContextMenu cm) { AddUndoMenuItem(cm); }
    void IMenusHost.ApplySelectionVisual() { ApplySelectionVisual(); }
    void IMenusHost.AskShelfName(string dir) { AskShelfName(dir); }
    void IMenusHost.BatchRename() { BatchRename(); }
    void IMenusHost.BrowseCopyTo(List<FileItem> items) { BrowseCopyTo(items); }
    void IMenusHost.BrowseMoveTo(List<FileItem> items) { BrowseMoveTo(items); }
    void IMenusHost.ClearSelection() { ClearSelection(); }
    void IMenusHost.ClipboardItemOrSelection(FileItem it, bool cut) { ClipboardItemOrSelection(it, cut); }
    void IMenusHost.CopyItemsTo(List<FileItem> items, string destDir, string destLabel) { CopyItemsTo(items, destDir, destLabel); }
    void IMenusHost.CreateShelf() { CreateShelf(); }
    string IMenusHost.CurrentDir() { return CurrentDir(); }
    void IMenusHost.DeferCanvasPick(List<FileItem> items, string scope) { DeferCanvasPick(items, scope); }
    void IMenusHost.DeleteItem(FileItem it) { DeleteItem(it); }
    void IMenusHost.DeleteSelection() { DeleteSelection(); }
    void IMenusHost.DeleteShelf(string dir) { DeleteShelf(dir); }
    void IMenusHost.EmptyBinWithConfirm() { EmptyBinWithConfirm(); }
    FileItem IMenusHost.FindItem(string key) { return FindItem(key); }
    void IMenusHost.GoUpShelf() { GoUpShelf(); }
    void IMenusHost.GraceAfterMenu() { GraceAfterMenu(); }
    void IMenusHost.HoverDockCancel(bool log) { HoverDockCancel(log); }
    bool IMenusHost.IsPinned(string dir) { return IsPinned(dir); }
    bool IMenusHost.IsSelected(FileItem it) { return IsSelected(it); }
    string IMenusHost.ItemScopeOf(FileItem it) { return ItemScopeOf(it); }
    ContextMenu IMenusHost.MakeConvertMenu(List<FileItem> items) { return MakeConvertMenu(items); }
    MenuItem IMenusHost.MakeSubItem(string text, string dir, string kind) { return MakeSubItem(text, dir, kind); }
    int IMenusHost.MoveItemsTo(List<FileItem> items, string destDir, string destLabel, bool deferRefresh, List<string> track) { return MoveItemsTo(items, destDir, destLabel, deferRefresh, track); }
    void IMenusHost.MoveOne(string path, string destDir) { MoveOne(path, destDir); }
    void IMenusHost.MoveShelfOrder(string name, int delta) { MoveShelfOrder(name, delta); }
    void IMenusHost.PasteClipboard() { PasteClipboard(); }
    void IMenusHost.PasteClipboardTo(string dest, string label) { PasteClipboardTo(dest, label); }
    void IMenusHost.Rebuild() { Rebuild(); }
    void IMenusHost.Refresh() { Refresh(); }
    void IMenusHost.RenameItem(FileItem it) { RenameItem(it); }
    void IMenusHost.RenameShelf(string dir) { RenameShelf(dir); }
    void IMenusHost.SelAdd(string key) { SelAdd(key); }
    void IMenusHost.SelectAllItems() { SelectAllItems(); }
    void IMenusHost.SetMulti(bool on) { SetMulti(on); }
    void IMenusHost.SetOverride(string path, string mode) { SetOverride(path, mode); }
    void IMenusHost.SetShelfPinned(string dir, bool on) { SetShelfPinned(dir, on); }
    void IMenusHost.SetTab(int index) { SetTab(index); }
    bool IMenusHost.ShelfPinned(string name) { return ShelfPinned(name); }
    void IMenusHost.ShowWarn(string title, string msg) { ShowWarn(title, msg); }
    void IMenusHost.StartCompress(List<FileItem> items, string fmt) { StartCompress(items, fmt); }
    void IMenusHost.StartExtract(List<FileItem> items, bool ownFolder) { StartExtract(items, ownFolder); }
    void IMenusHost.StartShelfSize(string dir) { StartShelfSize(dir); }
    void IMenusHost.Toast(string msg) { Toast(msg); }
    void IMenusHost.TogglePin(string dir) { TogglePin(dir); }
    void IMenusHost.ToggleSel(FileItem it) { ToggleSel(it); }

    Settings IJobsHost.Settings { get { return Settings; } }
    System.Windows.Threading.Dispatcher IJobsHost.Dispatcher { get { return Dispatcher; } }
    Window IJobsHost.OwnerWindow { get { return this; } }
    string IJobsHost.DesktopPath { get { return DesktopPath; } }
    int IJobsHost.Tab { get { return _tab; } }
    HashSet<string> IJobsHost.Sel { get { return _sel; } }
    List<UndoRec> IJobsHost.Undo { get { return _undo; } }
    TextBlock IJobsHost.CountText { get { return _count; } }
    Border IJobsHost.ProgressRoot { get { return _prog; } }
    TextBlock IJobsHost.ProgressText { get { return _progText; } }
    TextBlock IJobsHost.ProgressCancel { get { return _progCancel; } }
    ProgressBar IJobsHost.ProgressBar { get { return _progBar; } }
    bool IJobsHost.Multi { get { return _multi; } }
    bool IJobsHost.ProgressCancelReq { get { return _progCancelReq; } set { _progCancelReq = value; } }
    System.Threading.Thread IJobsHost.ProgressThread { get { return _progThread; } set { _progThread = value; } }
    string IJobsHost.ProgressKind { get { return _progKind; } set { _progKind = value; } }
    string IJobsHost.ProgressFinal { get { return _progFinal; } set { _progFinal = value; } }
    int IJobsHost.ProgressLastTick { get { return _progLastTick; } set { _progLastTick = value; } }
    bool IJobsHost.SuppressDeactivate { get { return _suppressDeactivate; } set { _suppressDeactivate = value; } }
    List<string> IJobsHost.ClipPaths { get { return _clipPaths; } set { _clipPaths = value; } }
    bool IJobsHost.ClipCut { get { return _clipCut; } set { _clipCut = value; } }
    bool IJobsHost.PlanRunning { get { return _planRunning; } }
    void IJobsHost.AddMenuItem(ContextMenu cm, string text, Action act) { AddMenuItem(cm, text, act); }
    void IJobsHost.ClearCutAfterDrop() { ClearCutAfterDrop(); }
    void IJobsHost.ClearCutState(bool quiet) { ClearCutState(quiet); }
    string IJobsHost.CurrentDir() { return CurrentDir(); }
    FileItem IJobsHost.FindItem(string key) { return FindItem(key); }
    void IJobsHost.Grace(int ms) { Grace(ms); }
    void IJobsHost.GraceSoon() { GraceSoon(); }
    bool IJobsHost.IsSameFolder(string path, string dir) { return IsSameFolder(path, dir); }
    bool IJobsHost.IsSelected(FileItem it) { return IsSelected(it); }
    void IJobsHost.PasteTargetHint(string label) { PasteTargetHint(label); }
    void IJobsHost.Refresh() { Refresh(); }
    void IJobsHost.RefreshCutVisual() { RefreshCutVisual(); }
    void IJobsHost.RememberDest(string dest) { RememberDest(dest); }
    void IJobsHost.ShowToast(string msg, int ms = 3000, string sub = null) { ShowToast(msg, ms, sub); }
    void IJobsHost.NoteSelfDesktopWrite(string path) { NoteSelfDesktopWrite(path); }
    int IScrollHost.ScrollTab { get { return _tab; } }
    string IScrollHost.ShelfViewKey() { return ShelfViewKey(); }
    Settings IScrollHost.ScrollSettings { get { return _app != null ? _app.S : null; } }
    ScrollViewer IScrollHost.ScrollViewer { get { return _scroll; } }
    System.Windows.Threading.Dispatcher IScrollHost.ScrollDispatcher { get { return Dispatcher; } }
    bool IScrollHost.ScrollHostVisible { get { return IsVisible; } }
    bool IScrollHost.WrapReady { get { return _wrap != null; } }
    double IScrollHost.WrapRowHeight { get { return _wrap != null ? _wrap.RowHeight : 0; } }
    double IScrollHost.SnapWrapOffset(double v) { return _wrap != null ? _wrap.SnapOffset(v) : v; }
    bool IScrollHost.Boxing { get { return _boxing; } }
    bool IScrollHost.DragArmed { get { return _dragArmed; } }
    UIElement IScrollHost.Overlay { get { return _overlay; } }
    bool IScrollHost.ScrollRestorePending { get { return _scrollRestorePending; } set { _scrollRestorePending = value; } }
    int IScrollHost.ScrollSaveBlockUntil { get { return _scrollSaveBlockUntil; } set { _scrollSaveBlockUntil = value; } }
    string IScrollHost.ScrollRestoreKey { get { return _scrollRestoreKey; } set { _scrollRestoreKey = value; } }
    string IScrollHost.ScrollKeyLast { get { return _scrollKeyLast; } set { _scrollKeyLast = value; } }

    IDrawerHost ISearchChromeHost.App { get { return _app; } }
    IDrawerHost IWorkbenchChromeHost.App { get { return _app; } }
    IDrawerHost IWorkbenchLayoutHost.App { get { return _app; } }
    IDrawerHost ISelectionHost.App { get { return _app; } }
    IDrawerHost ITabDataHost.App { get { return _app; } }
    bool ITabDataHost.IsVisible { get { return IsVisible; } }
    System.Windows.Threading.Dispatcher ITabDataHost.Dispatcher { get { return Dispatcher; } }
    string ITabDataHost.DesktopPath { get { return DesktopPath; } }
    int ITabDataHost.Tab { get { return _tab; } set { _tab = value; } }
    string ITabDataHost.ShelfDir { get { return _shelfDir; } set { _shelfDir = value; } }
    List<FileItem> ITabDataHost.Items { get { return _items; } set { _items = value; } }
    string ITabDataHost.SearchScope { get { return _searchScope; } set { _searchScope = value; } }
    string ITabDataHost.CanvasFilter { get { return _canvasFilter; } set { _canvasFilter = value; } }
    string ITabDataHost.CanvasFilterScope { get { return _canvasFilterScope; } set { _canvasFilterScope = value; } }
    Border ITabDataHost.TabApps { get { return _tabApps; } }
    Border ITabDataHost.TabFiles { get { return _tabFiles; } }
    Border ITabDataHost.TabShelf { get { return _tabShelf; } }
    int ITabDataHost.ViewMode { get { return _viewMode; } set { _viewMode = value; } }
    TextBlock ITabDataHost.ViewBtnTxt { get { return _viewBtnTxt; } }
    TextBlock ITabDataHost.ViewGlyph { get { return _viewGlyph; } }
    string ITabDataHost.RenamingKey { get { return _renamingKey; } }
    FileItem ITabDataHost.RenameItem { get { return _renameItem; } }
    bool ITabDataHost.RefreshPending { get { return _refreshPending; } set { _refreshPending = value; } }
    string ITabDataHost.LastSig { get { return _lastSig; } set { _lastSig = value; } }
    int ITabDataHost.ScrollSaveBlockUntil { get { return _scrollSaveBlockUntil; } set { _scrollSaveBlockUntil = value; } }
    Dictionary<string, long> ITabDataHost.SizeCache { get { return _sizeCache; } }
    string ITabDataHost.SelSize { get { return _selSize; } set { _selSize = value; } }
    bool ITabDataHost.WbOpen { get { return _wbOpen; } }
    ScrollViewer ITabDataHost.Scroll { get { return _scroll; } }
    int ITabDataHost.WrapLiveCount { get { return _wrap == null ? 0 : _wrap.LiveCount; } }
    double ITabDataHost.WrapTotalHeight { get { return _wrap == null ? 0.0 : _wrap.TotalHeight; } }
    void ITabDataHost.SaveScrollNow() { SaveScrollNow(); }
    void ITabDataHost.MarkScrollRestore() { MarkScrollRestore(); }
    void ITabDataHost.UpdateSearchScopeVisual() { UpdateSearchScopeVisual(); }
    void ITabDataHost.StyleTab(Border b, bool active) { StyleTab(b, active); }
    void ITabDataHost.MoveTabPill(int index, bool animate) { MoveTabPill(index, animate); }
    int ITabDataHost.EffectiveViewMode() { return EffectiveViewMode(); }
    string ITabDataHost.ViewBtnLabel() { return ViewBtnLabel(); }
    string ITabDataHost.ViewGlyphCode() { return ViewGlyphCode(); }
    void ITabDataHost.SetZonePage(int tab) { SetZonePage(tab); }
    void ITabDataHost.ApplyWrapView(int mode) { ApplyWrapView(mode); }
    void ITabDataHost.Rebuild() { Rebuild(); }
    void ITabDataHost.Rebuild(RebuildFx fx) { Rebuild(fx); }
    void ITabDataHost.RebuildWorkbench() { RebuildWorkbench(); }
    void ITabDataHost.SyncClipState() { SyncClipState(); }
    void ITabDataHost.UpdateLayout() { UpdateLayout(); }
    void ITabDataHost.CloseDrawer() { CloseDrawer(); }
    bool ITabDataHost.IsNewItem(FileItem it) { return IsNewItem(it); }
    void ITabDataHost.ShowToast(string msg, int ms, string sub) { ShowToast(msg, ms, sub); }
    int ITabDataHost.MoveItemsTo(List<FileItem> items, string destDir, string destLabel, bool deferRefresh) { return MoveItemsTo(items, destDir, destLabel, deferRefresh); }
    void ITabDataHost.CopyItemsTo(List<FileItem> items, string destDir, string destLabel) { CopyItemsTo(items, destDir, destLabel); }
    void ITabDataHost.OpenDrawer(bool activate) { OpenDrawer(activate); }
    bool ITabDataHost.LocatePreserve { get { return LocatePreserve; } }
    void ITabDataHost.ClearLocateOnTab() { ClearLocateHint("tab"); }


    // v172-clipctl: IClipboardHost
    List<string> IClipboardHost.ClipPaths { get { return _clipPaths; } set { _clipPaths = value; } }
    bool IClipboardHost.ClipCut { get { return _clipCut; } set { _clipCut = value; } }
    List<string> IClipboardHost.CardKeys { get { return new List<string>(_cards.Keys); } }
    void IClipboardHost.ApplyCardVisual(string key) { ApplyOneCardVisual(key); }
    void IClipboardHost.UpdateCountText() { UpdateCountText(); }
    List<string> IClipboardHost.ClipFiles(out bool cut) { return ClipFiles(out cut); }
    int IClipboardHost.Tab { get { return _tab; } }
    string IClipboardHost.ShelfDir { get { return _shelfDir; } }
    string IClipboardHost.ShelfPath { get { return _app.S.ShelfPath; } }
    string IClipboardHost.PasteHint { get { return _pasteHint; } set { _pasteHint = value; } }
    int IClipboardHost.PasteHintUntil { get { return _pasteHintUntil; } set { _pasteHintUntil = value; } }


    // v173-selctl: ISelectionHost
    int ISelectionHost.SizeToken { get { return _sizeToken; } set { _sizeToken = value; } }
    HashSet<string> ISelectionHost.Sel { get { return _sel; } }
    Dictionary<string, int> ISelectionHost.SelTab { get { return _selTab; } }
    bool ISelectionHost.Multi { get { return _multi; } set { _multi = value; } }
    string ISelectionHost.SelSize { get { return _selSize; } set { _selSize = value; } }
    Dictionary<string, long> ISelectionHost.SizeCache { get { return _sizeCache; } }
    string ISelectionHost.BaseCount { get { return _baseCount; } }
    TextBlock ISelectionHost.CountText { get { return _count; } }
    bool ISelectionHost.HintBoxShown { get { return _hintBoxShown; } set { _hintBoxShown = value; } }
    int ISelectionHost.SemHits { get { return _semHits; } }
    TextBox ISelectionHost.SearchBox { get { return _search; } }
    int ISelectionHost.ShownCount { get { return _shownCount; } }
    ScrollViewer ISelectionHost.ScrollHost { get { return _scroll; } }
    Window ISelectionHost.PickWindow { get { return _pick; } set { _pick = value; } }
    TextBlock ISelectionHost.PickTitle { get { return _pickTitle; } set { _pickTitle = value; } }
    StackPanel ISelectionHost.PickList { get { return _pickList; } set { _pickList = value; } }
    int ISelectionHost.PickTouch { get { return _pickTouch; } set { _pickTouch = value; } }
    int ISelectionHost.Tab { get { return _tab; } }
    bool ISelectionHost.WbOpen { get { return _wbOpen; } }
    List<string> ISelectionHost.ClipPaths { get { return _clipPaths; } }
    bool ISelectionHost.ClipCut { get { return _clipCut; } }
    string ISelectionHost.PasteHint { get { return _pasteHint; } set { _pasteHint = value; } }
    int ISelectionHost.PasteHintUntil { get { return _pasteHintUntil; } set { _pasteHintUntil = value; } }
    System.Windows.Threading.Dispatcher ISelectionHost.Dispatcher { get { return Dispatcher; } }
    List<string> ISelectionHost.CardKeys { get { return new List<string>(_cards.Keys); } }
    Window ISelectionHost.ShellWindow { get { return this; } }
    void ISelectionHost.ApplyOneCardVisual(string key) { ApplyOneCardVisual(key); }
    void ISelectionHost.UpdateBars() { UpdateBars(); }
    void ISelectionHost.ShowToast(string msg, int ms) { ShowToast(msg, ms); }
    string ISelectionHost.ClipTargetLabel() { return ClipCtl.ClipTargetLabel(); }
    string ISelectionHost.ClipStatusText(string target, int n, bool cut) { return ClipStatusText(target, n, cut); }
    string ISelectionHost.FmtShelfSize(long bytes) { return FmtShelfSize(bytes); }
    FileItem ISelectionHost.FindItem(string key) { return FindItem(key); }
    void ISelectionHost.UpdateMultiVisual() { UpdateMultiVisual(); }
    void ISelectionHost.DragSelection() { DragSelection(); }
    void ISelectionHost.UpdateWbSelVisual() { UpdateWbSelVisual(); }
    void ISelectionHost.UpdateWbBar() { UpdateWbBar(); }


    // v174-collapsectl: IAutoCollapseHost
    int IAutoCollapseHost.AutoOpenGraceMs { get { return AutoOpenGraceMs; } }
    DispatcherTimer IAutoCollapseHost.IdleTimer { get { return _idleTimer; } }
    int IAutoCollapseHost.ShownAt { get { return _shownAt; } }
    int IAutoCollapseHost.CutSyncAt { get { return _cutSyncAt; } set { _cutSyncAt = value; } }
    string IAutoCollapseHost.RenamingKey { get { return _renamingKey; } }
    FileItem IAutoCollapseHost.RenameItem { get { return _renameItem; } }
    bool IAutoCollapseHost.DragArmed { get { return _dragArmed; } set { _dragArmed = value; } }
    bool IAutoCollapseHost.Pinned { get { return _pinned; } }
    int IAutoCollapseHost.LeaveAt { get { return _leaveAt; } set { _leaveAt = value; } }
    int IAutoCollapseHost.LeaveDistPx { get { return _leaveDistPx; } set { _leaveDistPx = value; } }
    int IAutoCollapseHost.AutoTouchAt { get { return _autoTouchAt; } set { _autoTouchAt = value; } }
    bool IAutoCollapseHost.KbActivity { get { return _kbActivity; } set { _kbActivity = value; } }
    bool IAutoCollapseHost.KbHoldLogged { get { return _kbHoldLogged; } set { _kbHoldLogged = value; } }
    Window IAutoCollapseHost.PickWindow { get { return _pick; } }
    int IAutoCollapseHost.PickTouch { get { return _pickTouch; } }
    bool IAutoCollapseHost.WbOpen { get { return _wbOpen; } }
    bool IAutoCollapseHost.Hovered { get { return _hovered; } }
    Popup IAutoCollapseHost.PreviewPop { get { return _previewPop; } }
    UIElement IAutoCollapseHost.Overlay { get { return _overlay; } }
    IDrawerHost IAutoCollapseHost.App { get { return _app; } }
    Window IAutoCollapseHost.ShellWindow { get { return this; } }
    void IAutoCollapseHost.SyncClipState() { SyncClipState(); }
    void IAutoCollapseHost.RefreshGlow() { RefreshGlow(); }
    bool IAutoCollapseHost.Interacting() { return Interacting(); }
    bool IAutoCollapseHost.NeedPick() { return NeedPick(); }
    void IAutoCollapseHost.CloseDrawer() { CloseDrawer(); }
    bool IAutoCollapseHost.SearchBusy() { return SearchBusy(); }
    bool IAutoCollapseHost.ChildDialogOpen() { return ChildDialogOpen(); }


    // v175-watchctl: IWatchHost
    string IWatchHost.DesktopPath { get { return DesktopPath; } }
    Dispatcher IWatchHost.Dispatcher { get { return this.Dispatcher; } }
    bool IWatchHost.AutoFocusBlocked
    {
        get
        {
            return _overlay != null || _wbOpen || _menuCount > 0 || _boxing
                || (_search != null && _search.IsKeyboardFocusWithin);
        }
    }
    List<FileSystemWatcher> IWatchHost.Watchers { get { return _watchers; } }
    DispatcherTimer IWatchHost.RefreshTimer { get { return _refreshTimer; } }
    bool IWatchHost.RefreshPending { get { return _refreshPending; } set { _refreshPending = value; } }
    bool IWatchHost.DrawerVisible { get { return IsVisible; } }
    void IWatchHost.ShowNewDesktopFiles(List<string> paths) { OpenDesktopNewFiles(paths); }
    void IWatchHost.ShowNewDesktopItems(List<string> paths, List<bool> isFolder, List<bool> isNewFolder) { OpenDesktopNewItems(paths, isFolder, isNewFolder); }
    bool IWatchHost.IsSelfDesktopWrite(string path) { return IsSelfDesktopWrite(path); }
    string IWatchHost.RenamingKey { get { return _renamingKey; } }
    FileItem IWatchHost.RenameItem { get { return _renameItem; } }
    bool IWatchHost.DragArmed { get { return _dragArmed; } }
    bool IWatchHost.SelfDrag { get { return _selfDrag; } }
    IDrawerHost IWatchHost.App { get { return _app; } }
    bool IWatchHost.JobRunning() { return JobRunning(); }
    void IWatchHost.Refresh() { Refresh(); }
    Border IWatchHost.TabApps { get { return _tabApps; } }
    Border IWatchHost.TabFiles { get { return _tabFiles; } }
    Border IWatchHost.TabShelf { get { return _tabShelf; } }
    int IWatchHost.Tab { get { return _tab; } }
    Border IWatchHost.TabHoverBorder { get { return _tabHoverBorder; } set { _tabHoverBorder = value; } }
    int IWatchHost.TabHoverIdx { get { return _tabHoverIdx; } set { _tabHoverIdx = value; } }
    DateTime IWatchHost.TabHoverStart { get { return _tabHoverStart; } set { _tabHoverStart = value; } }
    DispatcherTimer IWatchHost.TabHoverTimer { get { return _tabHoverTimer; } set { _tabHoverTimer = value; } }
    void IWatchHost.StyleTab(Border b, bool active) { StyleTab(b, active); }
    void IWatchHost.CancelTabHover() { CancelTabHover(); }
    void IWatchHost.TabHoverTickEvent(object s, EventArgs e) { TabHoverTick(s, e); }
    StackPanel IWatchHost.FilterBar { get { return _filterBar; } }
    void IWatchHost.AddFilterChip(string text, FilterKind k) { AddFilterChip(text, k); }


    // v176-wbnavctl: IWorkbenchNavHost
    Border IWorkbenchNavHost.WbFilterBtn { get { return _wbFilterBtn; } }
    TextBlock IWorkbenchNavHost.WbFilterGlyph { get { return _wbFilterGlyph; } }
    FilterKind IWorkbenchNavHost.Filter { get { return _filter; } }
    string IWorkbenchNavHost.TagFilter { get { return _tagFilter; } }
    TextBox IWorkbenchNavHost.WbSearchBox { get { return _wbSearchBox; } }
    HashSet<string> IWorkbenchNavHost.Sel { get { return _sel; } }
    Dictionary<string, int> IWorkbenchNavHost.SelTab { get { return _selTab; } }
    bool IWorkbenchNavHost.Multi { get { return _multi; } set { _multi = value; } }
    Dictionary<string, Border> IWorkbenchNavHost.WbTiles { get { return _wbTiles; } }
    List<FileItem> IWorkbenchNavHost.WbItemsAll { get { return _wbItemsAll; } }
    string IWorkbenchNavHost.WbNavKey { get { return _wbNavKey; } set { _wbNavKey = value; } }
    string IWorkbenchNavHost.WbNavAnchor { get { return _wbNavAnchor; } set { _wbNavAnchor = value; } }
    string IWorkbenchNavHost.WbShelfDir { get { return _wbShelfDir; } set { _wbShelfDir = value; } }
    IDrawerHost IWorkbenchNavHost.App { get { return _app; } }
    void IWorkbenchNavHost.ApplySelectionVisual() { ApplySelectionVisual(); }
    void IWorkbenchNavHost.BatchRename() { BatchRename(); }
    void IWorkbenchNavHost.BeginInlineRename(FileItem it) { BeginInlineRename(it); }
    void IWorkbenchNavHost.ClipboardSelectionItems(List<FileItem> items, bool cut) { ClipboardSelectionItems(items, cut); }
    void IWorkbenchNavHost.CloseDrawer() { CloseDrawer(); }
    void IWorkbenchNavHost.DeleteSelection() { DeleteSelection(); }
    FileItem IWorkbenchNavHost.FindItem(string key) { return FindItem(key); }
    void IWorkbenchNavHost.Grace(int ms) { Grace(ms); }
    void IWorkbenchNavHost.PasteClipboardTo(string dest, string label) { PasteClipboardTo(dest, label); }
    void IWorkbenchNavHost.RebuildWorkbench() { RebuildWorkbench(); }
    void IWorkbenchNavHost.SelAdd(string key) { SelAdd(key); }
    string IWorkbenchNavHost.ShortDirName(string dir) { return ShortDirName(dir); }
    void IWorkbenchNavHost.UndoLast() { UndoLast(); }
    void IWorkbenchNavHost.UpdateWbBar() { UpdateWbBar(); }
    void IWorkbenchNavHost.UpdateWbSelVisual() { UpdateWbSelVisual(); }
    List<FileItem> IWorkbenchNavHost.WbSelItems() { return WbSelItems(); }


    // v177-wbchrome: IWorkbenchChromeHost
    Grid IWorkbenchChromeHost.RootGrid { get { return _grid; } }
    Grid IWorkbenchChromeHost.WbRoot { get { return _wbRoot; } set { _wbRoot = value; } }
    Border IWorkbenchChromeHost.WbBar { get { return _wbBar; } }
    Border IWorkbenchChromeHost.WbTopBar { get { return _wbTopBar; } set { _wbTopBar = value; } }
    TextBox IWorkbenchChromeHost.WbSearchBox { get { return _wbSearchBox; } set { _wbSearchBox = value; } }
    Border IWorkbenchChromeHost.WbFilterBtn { get { return _wbFilterBtn; } set { _wbFilterBtn = value; } }
    TextBlock IWorkbenchChromeHost.WbFilterGlyph { get { return _wbFilterGlyph; } set { _wbFilterGlyph = value; } }
    Border IWorkbenchChromeHost.WbSortBtn { get { return _wbSortBtn; } set { _wbSortBtn = value; } }
    Border IWorkbenchChromeHost.WbLayoutBtn { get { return _wbLayoutBtn; } set { _wbLayoutBtn = value; } }
    Border IWorkbenchChromeHost.WbMoreBtn { get { return _wbMoreBtn; } set { _wbMoreBtn = value; } }
    Border IWorkbenchChromeHost.WbCloseBtn { get { return _wbCloseBtn; } set { _wbCloseBtn = value; } }
    bool IWorkbenchChromeHost.WbOpen { get { return _wbOpen; } }
    bool IWorkbenchChromeHost.WbTweening { get { return _wbTweening; } }
    bool IWorkbenchChromeHost.WbApplyingLayout { get { return _wbApplyingLayout; } }
    bool IWorkbenchChromeHost.FlyCheckBottom { get { return _flyCheckBottom; } set { _flyCheckBottom = value; } }
    double IWorkbenchChromeHost.WbW { get { return _wbW; } set { _wbW = value; } }
    void IWorkbenchChromeHost.Grace(int ms) { Grace(ms); }
    void IWorkbenchChromeHost.OpenFlyout(ContextMenu cm, Point pt) { OpenFlyout(cm, pt); }
    void IWorkbenchChromeHost.AddWorkbenchZoneGlow(Grid root)
    {
        _wbZoneGlow = new ZoneGlowLayer(true);
        Grid.SetRowSpan(_wbZoneGlow.Layer, 3);
        Panel.SetZIndex(_wbZoneGlow.Layer, 0);
        root.Children.Add(_wbZoneGlow.Layer);
    }
    void IWorkbenchChromeHost.ApplyWbLayout() { ApplyWbLayout(); }
    void IWorkbenchChromeHost.BuildWbBody() { BuildWbBody(); }
    void IWorkbenchChromeHost.BuildWbNarrow() { BuildWbNarrow(); }
    void IWorkbenchChromeHost.BuildWbFoot() { BuildWbFoot(); }
    void IWorkbenchChromeHost.UpdateWbBar() { UpdateWbBar(); }
    Border IWorkbenchChromeHost.TopHeaderButton(string tip, string glyph, Action act) { return TopHeaderButton(tip, glyph, act); }
    Border IWorkbenchChromeHost.MakePinHeaderButton() { return MakePinHeaderButton(); }
    void IWorkbenchChromeHost.OpenFilterMenuFrom(Border anchor) { OpenFilterMenuFrom(anchor); }
    void IWorkbenchChromeHost.OpenWbSortMenu(Border anchor) { OpenWbSortMenu(anchor); }
    void IWorkbenchChromeHost.OpenWbLayoutMenu(Border anchor) { OpenWbLayoutMenu(anchor); }
    void IWorkbenchChromeHost.OpenTopMoreMenu(Border anchor) { OpenTopMoreMenu(anchor); }
    void IWorkbenchChromeHost.OpenSettingsCenter() { OpenSettingsCenter(); }
    void IWorkbenchChromeHost.OpenActivityCenter() { OpenActivityCenter(); }
    void IWorkbenchChromeHost.Refresh() { Refresh(); }
    void IWorkbenchChromeHost.CloseDrawer() { CloseDrawer(); }
    void IWorkbenchChromeHost.WbScheduleSearch() { WbScheduleSearch(); }
    void IWorkbenchChromeHost.UpdateWbFilterVisual() { UpdateWbFilterVisual(); }
    void IWorkbenchChromeHost.WbRootMouseMove(object sender, MouseEventArgs e) { WbRootMouseMove(sender, e); }
    void IWorkbenchChromeHost.WbRootMouseUp(object sender, MouseButtonEventArgs e) { WbRootMouseUp(sender, e); }
    void IWorkbenchChromeHost.WbRootMouseDown(object sender, MouseButtonEventArgs e) { WbRootMouseDown(sender, e); }
    void IWorkbenchChromeHost.WbRootPreviewDown(object sender, MouseButtonEventArgs e) { WbRootPreviewDown(sender, e); }
    void IWorkbenchChromeHost.WbRootPreviewWheel(object sender, MouseWheelEventArgs e) { WbRootPreviewWheel(sender, e); }


    // v178-filterctl: IFilterChromeHost
    FilterKind IFilterChromeHost.Filter { get { return _filter; } set { _filter = value; } }
    string IFilterChromeHost.TagFilter { get { return _tagFilter; } set { _tagFilter = value; } }
    bool IFilterChromeHost.FlyCheckRight { get { return _flyCheckRight; } set { _flyCheckRight = value; } }
    Border IFilterChromeHost.FilterBtn { get { return _filterBtn; } }
    TextBlock IFilterChromeHost.FilterGlyph { get { return _filterGlyph; } }
    Border IFilterChromeHost.PinBorder { get { return _pinBorder; } }
    bool IFilterChromeHost.Pinned { get { return _pinned; } set { _pinned = value; } }
    List<Border> IFilterChromeHost.PinButtons { get { return _pinButtons; } }
    TextBlock IFilterChromeHost.TabAppsNum { get { return _tabAppsNum; } }
    TextBlock IFilterChromeHost.TabFilesNum { get { return _tabFilesNum; } }
    TextBlock IFilterChromeHost.TabShelfNum { get { return _tabShelfNum; } }
    bool IFilterChromeHost.WbOpen { get { return _wbOpen; } }
    IDrawerHost IFilterChromeHost.App { get { return _app; } }
    Window IFilterChromeHost.ShellWindow { get { return this; } }
    void IFilterChromeHost.OpenSortMenuAt(Point sc) { OpenSortMenuAt(sc); }
    void IFilterChromeHost.AddMenuCheck(ContextMenu cm, string text, bool on, Action act) { AddMenuCheck(cm, text, on, act); }
    void IFilterChromeHost.AddMenuItem(ContextMenu cm, string text, Action act) { AddMenuItem(cm, text, act); }
    void IFilterChromeHost.AddMenuIcon(ContextMenu cm, string text, string code, Action act) { AddMenuIcon(cm, text, code, act); }
    void IFilterChromeHost.ApplySmartSet(SmartSet set) { ApplySmartSet(set); }
    void IFilterChromeHost.SaveCurrentAsSmartSet() { SaveCurrentAsSmartSet(); }
    void IFilterChromeHost.OpenSmartSetCenter() { OpenSmartSetCenter(); }
    void IFilterChromeHost.OpenFlyout(ContextMenu cm, Point pt) { OpenFlyout(cm, pt); }
    void IFilterChromeHost.GraceAfterMenu() { GraceAfterMenu(); }
    void IFilterChromeHost.PulseFilterButton() { PulseFilterButton(); }
    void IFilterChromeHost.Rebuild(RebuildFx fx) { Rebuild(fx); }
    void IFilterChromeHost.RebuildWorkbench() { RebuildWorkbench(); }
    void IFilterChromeHost.ApplyPinVisual() { ApplyPinVisual(); }
    void IFilterChromeHost.SetPinned(bool on) { SetPinned(on); }
    void IFilterChromeHost.UpdateWbFilterVisual() { UpdateWbFilterVisual(); }
    List<FileItem> IFilterChromeHost.LoadAll() { return LoadAll(); }
    bool IFilterChromeHost.IsAppItem(FileItem it) { return IsAppItem(it); }


    // v179-wbshelfctl: IWorkbenchShelfHost
    string IWorkbenchShelfHost.WbShelfDir { get { return _wbShelfDir; } set { _wbShelfDir = value; } }
    bool IWorkbenchShelfHost.WbOpen { get { return _wbOpen; } }
    StackPanel IWorkbenchShelfHost.WbShelfSide { get { return _wbShelfSide; } }
    WrapPanel IWorkbenchShelfHost.WbShelfGrid { get { return _wbShelfGrid; } }
    TextBlock IWorkbenchShelfHost.WbShelfTitle { get { return _wbShelfTitle; } }
    Border IWorkbenchShelfHost.WbUpBtn { get { return _wbUpBtn; } }
    Grid IWorkbenchShelfHost.WbSideHost { get { return _wbSideHost; } }
    ScrollViewer IWorkbenchShelfHost.WbShelfArea { get { return _wbShelfArea; } }
    Border IWorkbenchShelfHost.WbShelfBox { get { return _wbShelfBox; } }
    Dictionary<string, Border> IWorkbenchShelfHost.WbTiles { get { return _wbTiles; } }
    HashSet<string> IWorkbenchShelfHost.WbCollapsed { get { return _wbCollapsed; } }
    string IWorkbenchShelfHost.LastSig { get { return _lastSig; } set { _lastSig = value; } }
    IDrawerHost IWorkbenchShelfHost.App { get { return _app; } }
    Window IWorkbenchShelfHost.ShellWindow { get { return this; } }
    void IWorkbenchShelfHost.Grace(int ms) { Grace(ms); }
    void IWorkbenchShelfHost.GraceAfterMenu() { GraceAfterMenu(); }
    void IWorkbenchShelfHost.RebuildWorkbench() { RebuildWorkbench(); }
    Border IWorkbenchShelfHost.WbSmallButton(string text, Action act, string tip) { return WbSmallButton(text, act, tip); }
    void IWorkbenchShelfHost.Refresh() { Refresh(); }
    List<FileItem> IWorkbenchShelfHost.LoadItems(string dir) { return LoadItems(dir); }
    bool IWorkbenchShelfHost.WbSearchHit(FileItem it, string q) { return WbSearchHit(it, q); }
    bool IWorkbenchShelfHost.WbPassFilter(FileItem it) { return WbPassFilter(it); }
    void IWorkbenchShelfHost.RegisterWbItem(FileItem it) { RegisterWbItem(it); }
    Border IWorkbenchShelfHost.MakeWbTile(FileItem it, double width, string scope) { return MakeWbTile(it, width, scope); }
    double IWorkbenchShelfHost.WbTileWidth(string scope) { return WbTileWidth(scope); }
    void IWorkbenchShelfHost.AddMenuIcon(ContextMenu cm, string text, string code, Action act) { AddMenuIcon(cm, text, code, act); }
    void IWorkbenchShelfHost.AddMenuIconCheck(ContextMenu cm, string text, string code, bool on, Action act) { AddMenuIconCheck(cm, text, code, on, act); }
    void IWorkbenchShelfHost.AddMenuItem(ContextMenu cm, string text, Action act) { AddMenuItem(cm, text, act); }
    void IWorkbenchShelfHost.PromptNewCanvas(string scope, List<FileItem> assignItems) { PromptNewCanvas(scope, assignItems); }
    void IWorkbenchShelfHost.SaveWbCollapsed() { SaveWbCollapsed(); }
    void IWorkbenchShelfHost.ExitWorkbench() { ExitWorkbench(); }
    void IWorkbenchShelfHost.OpenWbMenuAt(ContextMenu m, FrameworkElement anchor) { OpenWbMenuAt(m, anchor); }
    void IWorkbenchShelfHost.CanvasAfterChangeRefresh() { ((ICanvasBarHost)this).CanvasAfterChangeRefresh(); }


    // v180-overscrollctl: IOverlayScrollHost
    ScrollViewer IOverlayScrollHost.Scroll { get { return _scroll; } }
    Grid IOverlayScrollHost.Layers { get { return _layers; } }
    Grid IOverlayScrollHost.SbLayer { get { return _sbLayer; } set { _sbLayer = value; } }
    Border IOverlayScrollHost.SbThumb { get { return _sbThumb; } set { _sbThumb = value; } }
    bool IOverlayScrollHost.SbDragging { get { return _sbDragging; } set { _sbDragging = value; } }
    double IOverlayScrollHost.SbDragGrab { get { return _sbDragGrab; } set { _sbDragGrab = value; } }
    double IOverlayScrollHost.SbThumbH { get { return _sbThumbH; } set { _sbThumbH = value; } }
    bool IOverlayScrollHost.SbWasVis { get { return _sbWasVis; } set { _sbWasVis = value; } }


    // v181-searchctl: ISearchChromeHost
    TextBox ISearchChromeHost.Search { get { return _search; } set { _search = value; } }
    TextBlock ISearchChromeHost.Hint { get { return _hint; } set { _hint = value; } }
    Border ISearchChromeHost.ScopeBtn { get { return _scopeBtn; } set { _scopeBtn = value; } }
    TextBlock ISearchChromeHost.ScopeTxt { get { return _scopeTxt; } set { _scopeTxt = value; } }
    string ISearchChromeHost.SearchScope { get { return _searchScope; } set { _searchScope = value; } }
    DispatcherTimer ISearchChromeHost.SearchTimer { get { return _searchTimer; } set { _searchTimer = value; } }
    TextBlock ISearchChromeHost.SortBtnTxt { get { return _sortBtnTxt; } set { _sortBtnTxt = value; } }
    Border ISearchChromeHost.SortBtn { get { return _sortBtn; } set { _sortBtn = value; } }
    StackPanel ISearchChromeHost.FilterBar { get { return _filterBar; } set { _filterBar = value; } }
    Border ISearchChromeHost.FilterBtn { get { return _filterBtn; } set { _filterBtn = value; } }
    TextBlock ISearchChromeHost.FilterGlyph { get { return _filterGlyph; } set { _filterGlyph = value; } }
    void ISearchChromeHost.UpdateHint() { UpdateHint(); }
    void ISearchChromeHost.UpdateFilterVisual() { UpdateFilterVisual(); }
    void ISearchChromeHost.OpenFilterMenuFrom(Border anchor) { OpenFilterMenuFrom(anchor); }
    void ISearchChromeHost.OpenSortMenuFrom(Border anchor) { OpenSortMenuFrom(anchor); }
    Border ISearchChromeHost.TopIconButton(string tip, string glyph, Action act, double size, double glyphSize, Thickness margin) { return TopIconButton(tip, glyph, act, size, glyphSize, margin); }
    void ISearchChromeHost.Rebuild(RebuildFx fx) { Rebuild(fx); }
    void ISearchChromeHost.SearchChanged() { SearchChanged(); }
    void ISearchChromeHost.UpdateSearchScopeVisual() { UpdateSearchScopeVisual(); }
    void ISearchChromeHost.CycleSearchScope() { CycleSearchScope(); }
    void ISearchChromeHost.SearchNow() { SearchNow(); }


    TextBlock IShelfCrumbHost.ShelfTitle { get { return _shelfTitle; } }
    StackPanel IShelfCrumbHost.ShelfHead { get { return _shelfHead; } }
    StackPanel IShelfCrumbHost.Crumb { get { return _crumb; } }
    Border IShelfCrumbHost.ShelfUp { get { return _shelfUp; } }
    int IShelfCrumbHost.Tab { get { return _tab; } }
    string IShelfCrumbHost.ShelfDir { get { return _shelfDir; } set { _shelfDir = value; } }
    string IShelfCrumbHost.ShelfPath { get { return _app.S.ShelfPath; } }
    List<FileItem> IShelfCrumbHost.Items { get { return _items; } }
    TextBlock IShelfCrumbHost.Hint { get { return _hint; } }
    TextBox IShelfCrumbHost.Search { get { return _search; } }
    string IShelfCrumbHost.DragKeysFormat { get { return DragKeysFormat; } }
    void IShelfCrumbHost.Refresh() { Refresh(); }
    bool IShelfCrumbHost.MoveTo(string src, string destDir) { return MoveTo(src, destDir); }

    int IWorkbenchDropHost.WbDenyAt { get { return _wbDenyAt; } set { _wbDenyAt = value; } }
    string IWorkbenchDropHost.WbHintDir { get { return _wbHintDir; } set { _wbHintDir = value; } }
    int IWorkbenchDropHost.WbHintAt { get { return _wbHintAt; } set { _wbHintAt = value; } }
    int IWorkbenchDropHost.LastDragOverAt { get { return _lastDragOverAt; } set { _lastDragOverAt = value; } }
    string IWorkbenchDropHost.DropHintLast { get { return _dropHintLast; } set { _dropHintLast = value; if (value == null && _footerChromeCtl != null) _footerChromeCtl.HideDropDock(); } }
    string IWorkbenchDropHost.HintPending { get { return _hintPending; } set { _hintPending = value; } }
    bool IWorkbenchDropHost.SelfDrag { get { return _selfDrag; } }
    bool IWorkbenchDropHost.DragInternalDropped { get { return _dragInternalDropped; } set { _dragInternalDropped = value; } }
    Dictionary<string, List<Border>> IWorkbenchDropHost.WbOrderEls { get { return _wbOrderEls; } }
    Grid IWorkbenchDropHost.WbRoot { get { return _wbRoot; } }
    bool IWorkbenchDropHost.WbOpen { get { return _wbOpen; } }
    string IWorkbenchDropHost.LastSig { get { return _lastSig; } set { _lastSig = value; } }
    void IWorkbenchDropHost.ShowToast(string msg, int ms, string sub) { ShowToast(msg, ms, sub); }
    string IWorkbenchDropHost.ShortDirName(string dir) { return ShortDirName(dir); }
    WbDropTarget IWorkbenchDropHost.WbTargetOf(object src) { return WbTargetOf(src); }
    void IWorkbenchDropHost.Grace(int ms) { Grace(ms); }
    void IWorkbenchDropHost.GraceSoon() { GraceSoon(); }
    void IWorkbenchDropHost.StopDragAids() { StopDragAids(); }
    int IWorkbenchDropHost.MoveItemsTo(List<FileItem> items, string destDir, string destLabel, bool deferRefresh) { return MoveItemsTo(items, destDir, destLabel, deferRefresh); }
    void IWorkbenchDropHost.CopyItemsTo(List<FileItem> items, string destDir, string destLabel) { CopyItemsTo(items, destDir, destLabel); }
    bool IWorkbenchDropHost.HasVirtualFiles(IDataObject data) { return HasVirtualFiles(data); }
    int IWorkbenchDropHost.DropVirtualFiles(IDataObject data, string targetDir) { return DropVirtualFiles(data, targetDir); }
    void IWorkbenchDropHost.ClearCutAfterDrop() { ClearCutAfterDrop(); }
    void IWorkbenchDropHost.Refresh() { Refresh(); }
    void IWorkbenchDropHost.RebuildWorkbench() { RebuildWorkbench(); }
    List<FileItem> IWorkbenchDropHost.WbSelItems() { return WbSelItems(); }
    string IWorkbenchDropHost.ItemScopeOf(FileItem it) { return ItemScopeOf(it); }

    Grid IToastProgressHost.RootGrid { get { return _grid; } }
    Border IToastProgressHost.Prog { get { return _prog; } set { _prog = value; } }
    TextBlock IToastProgressHost.ProgText { get { return _progText; } set { _progText = value; } }
    TextBlock IToastProgressHost.ProgCancel { get { return _progCancel; } set { _progCancel = value; } }
    ProgressBar IToastProgressHost.ProgBar { get { return _progBar; } set { _progBar = value; } }
    bool IToastProgressHost.ProgCancelReq { get { return _progCancelReq; } set { _progCancelReq = value; } }
    string IToastProgressHost.ProgKind { get { return _progKind; } set { _progKind = value; } }
    Border IToastProgressHost.Toast { get { return _toast; } set { _toast = value; } }
    TextBlock IToastProgressHost.ToastText { get { return _toastText; } set { _toastText = value; } }
    TextBlock IToastProgressHost.ToastSub { get { return _toastSub; } set { _toastSub = value; } }
    Border IToastProgressHost.ToastAccent { get { return _toastAccent; } set { _toastAccent = value; } }
    DispatcherTimer IToastProgressHost.ToastTimer { get { return _toastTimer; } set { _toastTimer = value; } }

    IDrawerHost IWindowStateHost.App { get { return _app; } }
    Window IWindowStateHost.ShellWindow { get { return this; } }
    bool IWindowStateHost.IsDrawerVisible { get { return IsVisible; } }
    bool IWindowStateHost.Pinned { get { return _pinned; } set { _pinned = value; } }
    List<Border> IWindowStateHost.PinButtons { get { return _pinButtons; } }
    TextBlock IWindowStateHost.PinText { get { return _pinText; } }
    Border IWindowStateHost.PinBorder { get { return _pinBorder; } }
    TextBlock IWindowStateHost.GameText { get { return _gameText; } }
    Border IWindowStateHost.GameBtn { get { return _gameBtn; } }
    Border IWindowStateHost.StatusBtn { get { return _statusBtn; } }
    TextBlock IWindowStateHost.StatusText { get { return _statusText; } }
    bool IWindowStateHost.ApplyGlassCapturePolicy()
    {
        if (_glassLive != null) { _glassLive.ApplyCapturePolicy(); return true; }
        return false;
    }
    void IWindowStateHost.OpenDrawer(bool activate) { OpenDrawer(activate); }

    IDrawerHost IWorkbenchWindowHost.App { get { return _app; } }
    Window IWorkbenchWindowHost.ShellWindow { get { return this; } }
    Grid IWorkbenchWindowHost.Grid { get { return _grid; } }
    Grid IWorkbenchWindowHost.WbRoot { get { return _wbRoot; } }
    bool IWorkbenchWindowHost.WbOpen { get { return _wbOpen; } set { _wbOpen = value; } }
    bool IWorkbenchWindowHost.WbTweening { get { return _wbTweening; } }
    double IWorkbenchWindowHost.WbStdW { get { return _wbStdW; } set { _wbStdW = value; } }
    double IWorkbenchWindowHost.WbStdH { get { return _wbStdH; } set { _wbStdH = value; } }
    double IWorkbenchWindowHost.WbStdLeft { get { return _wbStdLeft; } set { _wbStdLeft = value; } }
    double IWorkbenchWindowHost.WbStdTop { get { return _wbStdTop; } set { _wbStdTop = value; } }
    Grid IWorkbenchWindowHost.HostGrid { get { return _host; } }
    string IWorkbenchWindowHost.WbShelfDir { get { return _wbShelfDir; } set { _wbShelfDir = value; } }
    bool IWorkbenchWindowHost.WbApplyingLayout { get { return _wbApplyingLayout; } set { _wbApplyingLayout = value; } }
    TextBox IWorkbenchWindowHost.WbSearchBox { get { return _wbSearchBox; } }
    double IWorkbenchWindowHost.WbW { get { return _wbW; } set { _wbW = value; } }
    string IWorkbenchWindowHost.WbLayoutSig { get { return _wbLayoutSig; } set { _wbLayoutSig = value; } }
    WbMetrics IWorkbenchWindowHost.WbMetrics { get { return _wbMetrics; } set { _wbMetrics = value; } }
    string IWorkbenchWindowHost.WbNavKey { get { return _wbNavKey; } set { _wbNavKey = value; } }
    string IWorkbenchWindowHost.WbNavAnchor { get { return _wbNavAnchor; } set { _wbNavAnchor = value; } }
    string IWorkbenchWindowHost.LastSig { get { return _lastSig; } set { _lastSig = value; } }
    bool IWorkbenchWindowHost.WbHArmed { get { return _wbHArmed; } set { _wbHArmed = value; } }
    bool IWorkbenchWindowHost.WbHDragging { get { return _wbHDragging; } set { _wbHDragging = value; } }
    bool IWorkbenchWindowHost.WbTArmed { get { return _wbTArmed; } set { _wbTArmed = value; } }
    bool IWorkbenchWindowHost.WbTDragging { get { return _wbTDragging; } set { _wbTDragging = value; } }
    int IWorkbenchWindowHost.WbDropIndex { get { return _wbDropIndex; } set { _wbDropIndex = value; } }
    string IWorkbenchWindowHost.WbHoverId { get { return _wbHoverId; } set { _wbHoverId = value; } }
    string IWorkbenchWindowHost.WbHoverScope { get { return _wbHoverScope; } set { _wbHoverScope = value; } }
    string IWorkbenchWindowHost.WbHoverShelf { get { return _wbHoverShelf; } set { _wbHoverShelf = value; } }
    string IWorkbenchWindowHost.WbHDragId { get { return _wbHDragId; } set { _wbHDragId = value; } }
    string IWorkbenchWindowHost.WbHDragScope { get { return _wbHDragScope; } set { _wbHDragScope = value; } }
    StackPanel IWorkbenchWindowHost.WbAppsList { get { return _wbAppsList; } }
    StackPanel IWorkbenchWindowHost.WbFilesList { get { return _wbFilesList; } }
    StackPanel IWorkbenchWindowHost.WbShelfSide { get { return _wbShelfSide; } }
    WrapPanel IWorkbenchWindowHost.WbShelfGrid { get { return _wbShelfGrid; } }
    Dictionary<string, Border> IWorkbenchWindowHost.WbTiles { get { return _wbTiles; } }
    Dictionary<string, TextBlock> IWorkbenchWindowHost.WbNameBlocks { get { return _wbNameBlocks; } }
    List<FileItem> IWorkbenchWindowHost.WbItemsAll { get { return _wbItemsAll; } }
    List<Border> IWorkbenchWindowHost.WbDropEls { get { return _wbDropEls; } }
    List<string> IWorkbenchWindowHost.WbDropScopes { get { return _wbDropScopes; } }
    List<string> IWorkbenchWindowHost.WbDropIds { get { return _wbDropIds; } }
    Dictionary<string, List<Border>> IWorkbenchWindowHost.WbOrderEls { get { return _wbOrderEls; } }
    Dictionary<string, List<string>> IWorkbenchWindowHost.WbOrderIds { get { return _wbOrderIds; } }
    void IWorkbenchWindowHost.HoverDockCancel(bool log) { HoverDockCancel(log); }
    void IWorkbenchWindowHost.EnsureWorkbench() { EnsureWorkbench(); }
    void IWorkbenchWindowHost.SettleOpenSlide() { SettleOpenSlide(); }
    void IWorkbenchWindowHost.LoadWbCollapsed() { LoadWbCollapsed(); }
    void IWorkbenchWindowHost.ApplyWbLayout() { ApplyWbLayout(); }
    void IWorkbenchWindowHost.Grace(int ms) { Grace(ms); }
    void IWorkbenchWindowHost.WbMorphTo(double toW, double toH, double toLeft, double toTop, Action arrive) { WbMorphTo(toW, toH, toLeft, toTop, arrive); }
    void IWorkbenchWindowHost.StopWbMorph() { StopWbMorph(); }
    void IWorkbenchWindowHost.Refresh() { Refresh(); }
    void IWorkbenchWindowHost.ClearWbFx() { ClearWbFx(); }
    void IWorkbenchWindowHost.SuspendGlassForMorph() { if (_glassLive != null) { try { _glassLive.SuspendForMorph(); } catch (Exception) { } } }
    void IWorkbenchWindowHost.ResumeGlassAfterMorph() { if (_glassLive != null) { try { _glassLive.ResumeAfterMorph(); } catch (Exception) { } } }

    IDrawerHost IWindowLifecycleHost.App { get { return _app; } }
    Window IWindowLifecycleHost.ShellWindow { get { return this; } }
    UIElement IWindowLifecycleHost.Overlay { get { return _overlay; } set { _overlay = value; } }
    int IWindowLifecycleHost.OverlayCloseGen { get { return _overlayCloseGen; } set { _overlayCloseGen = value; } }
    Grid IWindowLifecycleHost.Grid { get { return _grid; } }
    IntPtr IWindowLifecycleHost.MouseHook { get { return _mouseHook; } set { _mouseHook = value; } }
    W.LowProc IWindowLifecycleHost.MouseProc { get { return _mouseProc; } set { _mouseProc = value; } }
    ScrollViewer IWindowLifecycleHost.Scroll { get { return _scroll; } }
    DispatcherTimer IWindowLifecycleHost.IdleTimer { get { return _idleTimer; } }
    DispatcherTimer IWindowLifecycleHost.DragWatch { get { return _dragWatch; } }
    bool IWindowLifecycleHost.DragCollapsed { get { return _dragCollapsed; } set { _dragCollapsed = value; } }
    Window IWindowLifecycleHost.PickWindow { get { return _pick; } }
    bool IWindowLifecycleHost.OpenCardsFxPending { get { return _openCardsFxPending; } set { _openCardsFxPending = value; } }
    bool IWindowLifecycleHost.HintBoxShown { get { return _hintBoxShown; } set { _hintBoxShown = value; } }
    string IWindowLifecycleHost.PendingSelectPath { get { return _pendingSelectPath; } set { _pendingSelectPath = value; } }
    string IWindowLifecycleHost.PendingRenamePath { get { return _pendingRenamePath; } set { _pendingRenamePath = value; } }
    bool IWindowLifecycleHost.RefreshPending { get { return _refreshPending; } set { _refreshPending = value; } }
    int IWindowLifecycleHost.GraceUntil { get { return _graceUntil; } set { _graceUntil = value; } }
    HashSet<string> IWindowLifecycleHost.Sel { get { return _sel; } }
    Dictionary<string, int> IWindowLifecycleHost.SelTab { get { return _selTab; } }
    bool IWindowLifecycleHost.Multi { get { return _multi; } set { _multi = value; } }
    string IWindowLifecycleHost.ShelfDir { get { return _shelfDir; } set { _shelfDir = value; } }
    FileItem IWindowLifecycleHost.RenameItem { get { return _renameItem; } }
    int IWindowLifecycleHost.LeaveAt { get { return _leaveAt; } set { _leaveAt = value; } }
    int IWindowLifecycleHost.Tab { get { return _tab; } set { _tab = value; } }
    int IWindowLifecycleHost.ViewMode { get { return _viewMode; } set { _viewMode = value; } }
    TextBox IWindowLifecycleHost.Search { get { return _search; } }
    string IWindowLifecycleHost.SearchScope { get { return _searchScope; } set { _searchScope = value; } }
    Border IWindowLifecycleHost.TabApps { get { return _tabApps; } }
    Border IWindowLifecycleHost.TabFiles { get { return _tabFiles; } }
    Border IWindowLifecycleHost.TabShelf { get { return _tabShelf; } }
    W.LowProc IWindowLifecycleHost.MouseHookHandler { get { return MouseHookProc; } }
    void IWindowLifecycleHost.HoverDockCancel(bool log) { HoverDockCancel(log); }
    void IWindowLifecycleHost.CloseActivityCenter() { CloseActivityCenter(); }
    void IWindowLifecycleHost.CloseSmartSetCenter() { CloseSmartSetCenter(); }
    void IWindowLifecycleHost.CloseThemeCenter() { CloseThemeCenter(); }
    void IWindowLifecycleHost.CloseSettingsCenter() { CloseSettingsCenter(); }
    void IWindowLifecycleHost.CloseOnboarding() { CloseOnboarding(); }
    void IWindowLifecycleHost.ClosePlanForReset() { ClosePlanForReset(); }
    void IWindowLifecycleHost.CloseWorkbenchForReset() { CloseWorkbenchForReset(); }
    void IWindowLifecycleHost.SaveScrollNow() { SaveScrollNow(); }
    void IWindowLifecycleHost.CancelInlineRename(bool refreshIfPending) { CancelInlineRename(refreshIfPending); }
    void IWindowLifecycleHost.HideRename() { HideRename(); }
    void IWindowLifecycleHost.HidePreview() { HidePreview(); }
    void IWindowLifecycleHost.ApplySelectionVisual() { ApplySelectionVisual(); }
    void IWindowLifecycleHost.UpdateSearchScopeVisual() { UpdateSearchScopeVisual(); }
    void IWindowLifecycleHost.ExitDragVisual() { ExitDragVisual(); }
    void IWindowLifecycleHost.StyleTab(Border b, bool active) { StyleTab(b, active); }
    void IWindowLifecycleHost.MoveTabPill(int index, bool animate) { MoveTabPill(index, animate); }
    int IWindowLifecycleHost.EffectiveViewMode() { return EffectiveViewMode(); }
    void IWindowLifecycleHost.SyncClipState() { SyncClipState(); }
    void IWindowLifecycleHost.SettleOpenSlide() { SettleOpenSlide(); }
    void IWindowLifecycleHost.StartDrawerCloseFx() { StartDrawerCloseFx(); }
    void IWindowLifecycleHost.SetWrapView(int mode) { if (_wrap != null) _wrap.SetView(mode); }
    void IWindowLifecycleHost.SetZoneGlowPage(int page) { if (_zoneGlow != null) _zoneGlow.SetPage(page); }
    void IWindowLifecycleHost.StopLiveGlass() { if (_glassLive != null) { try { _glassLive.Stop(); } catch (Exception) { } } }
    Border IHeaderTabsHost.TopMore { get { return _topMore; } set { _topMore = value; } }
    Border IHeaderTabsHost.PinBorder { get { return _pinBorder; } set { _pinBorder = value; } }
    TextBlock IHeaderTabsHost.PinText { get { return _pinText; } set { _pinText = value; } }
    Border IHeaderTabsHost.GameBtn { get { return _gameBtn; } set { _gameBtn = value; } }
    TextBlock IHeaderTabsHost.GameText { get { return _gameText; } set { _gameText = value; } }
    Border IHeaderTabsHost.StatusBtn { get { return _statusBtn; } set { _statusBtn = value; } }
    TextBlock IHeaderTabsHost.StatusText { get { return _statusText; } set { _statusText = value; } }
    StackPanel IHeaderTabsHost.TabStack { get { return _tabStack; } set { _tabStack = value; } }
    Border IHeaderTabsHost.TabApps { get { return _tabApps; } set { _tabApps = value; } }
    Border IHeaderTabsHost.TabFiles { get { return _tabFiles; } set { _tabFiles = value; } }
    Border IHeaderTabsHost.TabShelf { get { return _tabShelf; } set { _tabShelf = value; } }
    Canvas IHeaderTabsHost.TabLayer { get { return _tabLayer; } set { _tabLayer = value; } }
    Border IHeaderTabsHost.TabPill { get { return _tabPill; } set { _tabPill = value; } }
    int IHeaderTabsHost.Tab { get { return _tab; } }
    void IHeaderTabsHost.ToggleWorkbench() { ToggleWorkbench(); }
    Border IHeaderTabsHost.MakePinHeaderButton() { return MakePinHeaderButton(); }
    Border IHeaderTabsHost.TopHeaderButton(string tip, string glyph, Action act) { return TopHeaderButton(tip, glyph, act); }
    void IHeaderTabsHost.OpenTopMoreMenu(Border anchor) { OpenTopMoreMenu(anchor); }
    void IHeaderTabsHost.CloseDrawer() { CloseDrawer(); }
    void IHeaderTabsHost.ApplyPinVisual() { ApplyPinVisual(); }
    void IHeaderTabsHost.ApplyGameVisual() { ApplyGameVisual(); }
    Border IHeaderTabsHost.MakeTab(string text, int index, bool active) { return MakeTab(text, index, active); }
    void IHeaderTabsHost.PromptNewCanvas(string scope, List<FileItem> assignItems) { PromptNewCanvas(scope, assignItems); }
    string IHeaderTabsHost.ScopeNow() { return ScopeNow(); }
    void IHeaderTabsHost.MoveTabPill(int index, bool animate) { MoveTabPill(index, animate); }
    TextBlock IHeaderTabsHost.TabAppsNum { get { return _tabAppsNum; } set { _tabAppsNum = value; } }
    Border IHeaderTabsHost.TabAppsPill { get { return _tabAppsPill; } set { _tabAppsPill = value; } }
    TextBlock IHeaderTabsHost.TabAppsTxt { get { return _tabAppsTxt; } set { _tabAppsTxt = value; } }
    TextBlock IHeaderTabsHost.TabFilesNum { get { return _tabFilesNum; } set { _tabFilesNum = value; } }
    Border IHeaderTabsHost.TabFilesPill { get { return _tabFilesPill; } set { _tabFilesPill = value; } }
    TextBlock IHeaderTabsHost.TabFilesTxt { get { return _tabFilesTxt; } set { _tabFilesTxt = value; } }
    TextBlock IHeaderTabsHost.TabShelfNum { get { return _tabShelfNum; } set { _tabShelfNum = value; } }
    Border IHeaderTabsHost.TabShelfPill { get { return _tabShelfPill; } set { _tabShelfPill = value; } }
    TextBlock IHeaderTabsHost.TabShelfTxt { get { return _tabShelfTxt; } set { _tabShelfTxt = value; } }
    System.Windows.Threading.Dispatcher IHeaderTabsHost.Dispatcher { get { return Dispatcher; } }
    void IHeaderTabsHost.SetTab(int index) { SetTab(index); }
    Border IOverlayChromeHost.Glow { get { return _glow; } set { _glow = value; } }
    Border IOverlayChromeHost.RenameOverlay { get { return _renameOverlay; } set { _renameOverlay = value; } }
    TextBox IOverlayChromeHost.RenameEdit { get { return _renameEdit; } set { _renameEdit = value; } }
    Border IOverlayChromeHost.PreviewBox { get { return _previewBox; } set { _previewBox = value; } }
    Border IOverlayChromeHost.PreviewImgBox { get { return _previewImgBox; } set { _previewImgBox = value; } }
    TextBlock IOverlayChromeHost.PreviewName { get { return _previewName; } set { _previewName = value; } }
    TextBlock IOverlayChromeHost.PreviewMeta { get { return _previewMeta; } set { _previewMeta = value; } }
    TextBlock IOverlayChromeHost.PreviewText { get { return _previewText; } set { _previewText = value; } }
    Popup IOverlayChromeHost.PreviewPop { get { return _previewPop; } set { _previewPop = value; } }
    DispatcherTimer IOverlayChromeHost.PreviewTimer { get { return _previewTimer; } set { _previewTimer = value; } }
    FileItem IOverlayChromeHost.PreviewItem { get { return _previewItem; } set { _previewItem = value; } }
    Window IOverlayChromeHost.ShellWindow { get { return this; } }
    Border IOverlayChromeHost.LinkButton(string text, Action act) { return LinkButton(text, act); }
    void IOverlayChromeHost.CommitRename() { CommitRename(); }
    void IOverlayChromeHost.HideRename() { HideRename(); }
    void IOverlayChromeHost.ShowPreview(FileItem it) { ShowPreview(it); }
    void IOverlayChromeHost.StartHoverDemo(string path) { StartHoverDemo(path); }

    IDrawerHost IFooterChromeHost.App { get { return _app; } }
    bool IFooterChromeHost.WbOpen { get { return _wbOpen; } }
    bool IFooterChromeHost.WbDockInline
    {
        get
        {
            double w = _wbW > 1 ? _wbW : (_wbRoot != null ? _wbRoot.ActualWidth : 0);
            return WbLayout.DockInline(w);
        }
    }
    TextBlock IFooterChromeHost.Count { get { return _count; } set { _count = value; } }
    System.Windows.Shapes.Ellipse IFooterChromeHost.ScopeDot { get { return _scopeDot; } set { _scopeDot = value; } }
    Border IFooterChromeHost.ViewLink { get { return _viewLink; } set { _viewLink = value; } }
    TextBlock IFooterChromeHost.ViewBtnTxt { get { return _viewBtnTxt; } set { _viewBtnTxt = value; } }
    TextBlock IFooterChromeHost.ViewGlyph { get { return _viewGlyph; } set { _viewGlyph = value; } }
    Border IFooterChromeHost.MoreLink { get { return _moreLink; } set { _moreLink = value; } }
    Border IFooterChromeHost.MoveAll { get { return _moveAll; } set { _moveAll = value; } }
    StackPanel IFooterChromeHost.ShelfFixed { get { return _shelfFixed; } set { _shelfFixed = value; } }
    StackPanel IFooterChromeHost.ShelfBar { get { return _shelfBar; } set { _shelfBar = value; } }
    StackPanel IFooterChromeHost.ShelfTail { get { return _shelfTail; } set { _shelfTail = value; } }
    Grid IFooterChromeHost.ShelfRow { get { return _shelfRow; } set { _shelfRow = value; } }
    ScrollViewer IFooterChromeHost.ShelfScroll { get { return _shelfScroll; } set { _shelfScroll = value; } }
    Border IFooterChromeHost.ConfirmBar { get { return _confirmBar; } set { _confirmBar = value; } }
    TextBlock IFooterChromeHost.ConfirmTxt { get { return _confirmTxt; } set { _confirmTxt = value; } }
    Border IFooterChromeHost.Glow { get { return _glow; } set { _glow = value; } }
    bool IFooterChromeHost.FlyCheckBottom { get { return _flyCheckBottom; } set { _flyCheckBottom = value; } }
    bool IFooterChromeHost.FlyCheckRight { get { return _flyCheckRight; } set { _flyCheckRight = value; } }
    string IFooterChromeHost.ViewGlyphCode() { return ViewGlyphCode(); }
    string IFooterChromeHost.ViewBtnLabel() { return ViewBtnLabel(); }
    void IFooterChromeHost.OpenViewBarMenu(Point at) { OpenViewBarMenu(at); }
    void IFooterChromeHost.RunMoveAllConfirmed() { RunMoveAllConfirmed(); }
    void IFooterChromeHost.HideMoveAllConfirm() { HideMoveAllConfirm(); }
    void IFooterChromeHost.BuildProgressPanel() { BuildProgressPanel(); }
    void IFooterChromeHost.OpenSettingsCenter() { OpenSettingsCenter(); }
    void IFooterChromeHost.OpenActivityCenter() { OpenActivityCenter(); }
    void IFooterChromeHost.ShowMoveAllConfirm() { ShowMoveAllConfirm(); }
    void IFooterChromeHost.PromptNewCanvas(string scope, List<FileItem> assignItems) { PromptNewCanvas(scope, assignItems); }
    string IFooterChromeHost.ScopeNow() { return ScopeNow(); }
    void IFooterChromeHost.ExitWorkbench() { ExitWorkbench(); }
    void IFooterChromeHost.SelectAllItems() { SelectAllItems(); }
    void IFooterChromeHost.ClearSelection() { ClearSelection(); }
    void IFooterChromeHost.Refresh() { Refresh(); }
    void IFooterChromeHost.Grace(int ms) { Grace(ms); }
    void IFooterChromeHost.AddMenuIcon(ContextMenu cm, string text, string code, Action act) { AddMenuIcon(cm, text, code, act); }
    void IFooterChromeHost.AddMenuItem(ContextMenu cm, string text, Action act) { AddMenuItem(cm, text, act); }
    void IFooterChromeHost.AddMenuItem(ContextMenu cm, string text, Action act, string key) { AddMenuItem(cm, text, act, key); }
    void IFooterChromeHost.OpenFlyout(ContextMenu cm, Point at) { OpenFlyout(cm, at); }

    Border IOverlayChromeHost.Mini { get { return _mini; } set { _mini = value; } }
    Image IOverlayChromeHost.MiniImg { get { return _miniImg; } set { _miniImg = value; } }
    TextBlock IOverlayChromeHost.MiniTitle { get { return _miniTitle; } set { _miniTitle = value; } }
    TextBlock IOverlayChromeHost.MiniBadge { get { return _miniBadge; } set { _miniBadge = value; } }
    Border IOverlayChromeHost.RenameBox { get { return _renameBox; } set { _renameBox = value; } }
    TextBox IOverlayChromeHost.RenamePrompt { get { return _renamePrompt; } set { _renamePrompt = value; } }
    TextBlock IOverlayChromeHost.RenameCounter { get { return _renameCounter; } set { _renameCounter = value; } }
    string IOverlayChromeHost.RenamingKey { get { return _renamingKey; } set { _renamingKey = value; } }
    void IOverlayChromeHost.CancelInlineRename(bool refreshIfPending) { CancelInlineRename(refreshIfPending); }
    string IOverlayChromeHost.CommitInlineRename() { return CommitInlineRename(); }
    void IOverlayChromeHost.UpdateRenameCounter() { UpdateRenameCounter(); }

    IDrawerHost IContentAreaHost.App { get { return _app; } }
    StackPanel IContentAreaHost.ShelfHead { get { return _shelfHead; } set { _shelfHead = value; } }
    Border IContentAreaHost.ShelfUp { get { return _shelfUp; } set { _shelfUp = value; } }
    StackPanel IContentAreaHost.Crumb { get { return _crumb; } set { _crumb = value; } }
    TextBlock IContentAreaHost.ShelfTitle { get { return _shelfTitle; } set { _shelfTitle = value; } }
    string IContentAreaHost.ShelfDir { get { return _shelfDir; } set { _shelfDir = value; } }
    TextBlock IContentAreaHost.Count { get { return _count; } }
    Grid IContentAreaHost.Host { get { return _host; } set { _host = value; } }
    ScrollViewer IContentAreaHost.Scroll { get { return _scroll; } set { _scroll = value; } }
    FrameworkElement IContentAreaHost.Wrap { get { return _wrap; } set { _wrap = (CardPanel)value; } }
    TextBlock IContentAreaHost.Empty { get { return _empty; } set { _empty = value; } }
    int IContentAreaHost.ViewMode { get { return _viewMode; } set { _viewMode = value; } }
    Canvas IContentAreaHost.SelLayer { get { return _selLayer; } set { _selLayer = value; } }
    System.Windows.Shapes.Rectangle IContentAreaHost.Rubber { get { return _rubber; } set { _rubber = value; } }
    Grid IContentAreaHost.Layers { get { return _layers; } }
    Grid IContentAreaHost.SbLayer { get { return _sbLayer; } set { _sbLayer = value; } }
    Border IContentAreaHost.SbThumb { get { return _sbThumb; } set { _sbThumb = value; } }
    double IContentAreaHost.SbThumbH { get { return _sbThumbH; } }
    bool IContentAreaHost.SbDragging { get { return _sbDragging; } set { _sbDragging = value; } }
    double IContentAreaHost.SbDragGrab { get { return _sbDragGrab; } set { _sbDragGrab = value; } }
    bool IContentAreaHost.Boxing { get { return _boxing; } }
    bool IContentAreaHost.ScrollRestorePending { get { return _scrollRestorePending; } }
    int IContentAreaHost.ScrollSaveBlockUntil { get { return _scrollSaveBlockUntil; } }
    int IContentAreaHost.ScrollSaveTick { get { return _scrollSaveTick; } set { _scrollSaveTick = value; } }
    Dictionary<string, Border> IContentAreaHost.Cards { get { return _cards; } }
    Dictionary<string, Border> IContentAreaHost.Badges { get { return _badges; } }
    Dictionary<string, TextBlock> IContentAreaHost.NameBlocks { get { return _nameBlocks; } }
    Dictionary<string, TextBox> IContentAreaHost.InlineEdits { get { return _inlineEdits; } }
    Dictionary<string, Image> IContentAreaHost.CardImg { get { return _cardImg; } }
    Dictionary<string, System.Windows.Shapes.Ellipse> IContentAreaHost.TagDots { get { return _tagDots; } }
    Dictionary<string, FrameworkElement> IContentAreaHost.NewDots { get { return _newDots; } }
    Dictionary<string, FrameworkElement> IContentAreaHost.CardFx { get { return _cardFx; } }
    Dictionary<string, FrameworkElement> IContentAreaHost.SelGlows { get { return _selGlows; } }
    string IContentAreaHost.DragKeysFormat { get { return DragKeysFormat; } }
    void IContentAreaHost.Refresh() { Refresh(); }
    int IContentAreaHost.EffectiveViewMode() { return EffectiveViewMode(); }
    ContextMenu IContentAreaHost.MakeHostMenu() { return MakeHostMenu(); }
    bool IContentAreaHost.MoveTo(string src, string destDir) { return MoveTo(src, destDir); }
    string IContentAreaHost.ParentDir(string dir) { return ParentDir(dir); }
    void IContentAreaHost.HoverDockOnRecycle(FrameworkElement fe) { HoverDockOnRecycle(fe); }
    void IContentAreaHost.UpdateOverlayScroll() { UpdateOverlayScroll(); }
    void IContentAreaHost.SbDragTo(double y) { SbDragTo(y); }
    void IContentAreaHost.SyncBoxFromMouse() { SyncBoxFromMouse(); }
    void IContentAreaHost.SaveScrollNow() { SaveScrollNow(); }
    void IContentAreaHost.Host_PreviewDown(object sender, MouseButtonEventArgs e) { Host_PreviewDown(sender, e); }
    void IContentAreaHost.Host_PreviewMove(object sender, MouseEventArgs e) { Host_PreviewMove(sender, e); }
    void IContentAreaHost.Host_PreviewUp(object sender, MouseButtonEventArgs e) { Host_PreviewUp(sender, e); }
    void IContentAreaHost.Host_PreviewWheel(object sender, MouseWheelEventArgs e) { Host_PreviewWheel(sender, e); }
    void IContentAreaHost.OnLocateScrolled() { OnLocateScrolled(); }
    void IContentAreaHost.UpdateLocatePill() { UpdateLocatePill(); }

    Grid IWorkbenchLayoutHost.WbRoot { get { return _wbRoot; } }
    double IWorkbenchLayoutHost.WbW { get { return _wbW; } }
    bool IWorkbenchLayoutHost.WbOpen { get { return _wbOpen; } }
    WbMetrics IWorkbenchLayoutHost.WbMetrics { get { return _wbMetrics; } set { _wbMetrics = value; } }
    string IWorkbenchLayoutHost.WbLayoutSig { get { return _wbLayoutSig; } set { _wbLayoutSig = value; } }
    bool IWorkbenchLayoutHost.WbApplyingLayout { get { return _wbApplyingLayout; } set { _wbApplyingLayout = value; } }
    Grid IWorkbenchLayoutHost.WbBody { get { return _wbBody; } set { _wbBody = value; } }
    Border IWorkbenchLayoutHost.WbNarrow { get { return _wbNarrow; } set { _wbNarrow = value; } }
    Border IWorkbenchLayoutHost.WbNarrowBtn { get { return _wbNarrowBtn; } set { _wbNarrowBtn = value; } }
    ColumnDefinition IWorkbenchLayoutHost.WbColApp { get { return _wbColApp; } set { _wbColApp = value; } }
    ColumnDefinition IWorkbenchLayoutHost.WbColGap1 { get { return _wbColGap1; } set { _wbColGap1 = value; } }
    ColumnDefinition IWorkbenchLayoutHost.WbColFile { get { return _wbColFile; } set { _wbColFile = value; } }
    ColumnDefinition IWorkbenchLayoutHost.WbColGap2 { get { return _wbColGap2; } set { _wbColGap2 = value; } }
    ColumnDefinition IWorkbenchLayoutHost.WbColShelf { get { return _wbColShelf; } set { _wbColShelf = value; } }
    ColumnDefinition IWorkbenchLayoutHost.WbSideCol { get { return _wbSideCol; } set { _wbSideCol = value; } }
    Border IWorkbenchLayoutHost.WbBar { get { return _wbBar; } set { _wbBar = value; } }
    StackPanel IWorkbenchLayoutHost.WbAppsList { get { return _wbAppsList; } set { _wbAppsList = value; } }
    TextBlock IWorkbenchLayoutHost.WbAppsCount { get { return _wbAppsCount; } set { _wbAppsCount = value; } }
    StackPanel IWorkbenchLayoutHost.WbFilesList { get { return _wbFilesList; } set { _wbFilesList = value; } }
    TextBlock IWorkbenchLayoutHost.WbFilesCount { get { return _wbFilesCount; } set { _wbFilesCount = value; } }
    Border IWorkbenchLayoutHost.WbShelfBox { get { return _wbShelfBox; } set { _wbShelfBox = value; } }
    Grid IWorkbenchLayoutHost.WbSideHost { get { return _wbSideHost; } set { _wbSideHost = value; } }
    StackPanel IWorkbenchLayoutHost.WbShelfSide { get { return _wbShelfSide; } set { _wbShelfSide = value; } }
    Border IWorkbenchLayoutHost.WbUpBtn { get { return _wbUpBtn; } set { _wbUpBtn = value; } }
    TextBlock IWorkbenchLayoutHost.WbShelfTitle { get { return _wbShelfTitle; } set { _wbShelfTitle = value; } }
    WrapPanel IWorkbenchLayoutHost.WbShelfGrid { get { return _wbShelfGrid; } set { _wbShelfGrid = value; } }
    ScrollViewer IWorkbenchLayoutHost.WbShelfArea { get { return _wbShelfArea; } set { _wbShelfArea = value; } }
    string IWorkbenchLayoutHost.WbShelfDir { get { return _wbShelfDir; } set { _wbShelfDir = value; } }
    Border IWorkbenchLayoutHost.WbSmallButton(string text, Action act, string tip) { return WbSmallButton(text, act, tip); }
    void IWorkbenchLayoutHost.PromptNewCanvas(string scope, List<FileItem> assignItems) { PromptNewCanvas(scope, assignItems); }
    void IWorkbenchLayoutHost.SetWbToolDock(bool inlineMode) { WbChromeCtl.SetToolDockInline(inlineMode); }
    void IWorkbenchLayoutHost.ShowMoveAllConfirm() { ShowMoveAllConfirm(); }
    string IWorkbenchLayoutHost.ParentDir(string dir) { return ParentDir(dir); }
    void IWorkbenchLayoutHost.RebuildWorkbench() { RebuildWorkbench(); }
    void IWorkbenchLayoutHost.ExitWorkbench() { ExitWorkbench(); }

    IDrawerHost IWorkbenchTileHost.App { get { return _app; } }
    Grid IWorkbenchTileHost.WbRoot { get { return _wbRoot; } }
    Border IWorkbenchTileHost.WbBar { get { return _wbBar; } }
    string IWorkbenchTileHost.WbShelfDir { get { return _wbShelfDir; } set { _wbShelfDir = value; } }
    List<FileItem> IWorkbenchTileHost.WbItemsAll { get { return _wbItemsAll; } }
    Dictionary<string, Border> IWorkbenchTileHost.WbTiles { get { return _wbTiles; } }
    Dictionary<string, FrameworkElement> IWorkbenchTileHost.WbFx { get { return _wbFx; } }
    Dictionary<string, FrameworkElement> IWorkbenchTileHost.WbGlows { get { return _wbGlows; } }
    Dictionary<string, TextBlock> IWorkbenchTileHost.WbNameBlocks { get { return _wbNameBlocks; } }
    Dictionary<string, TextBox> IWorkbenchTileHost.InlineEdits { get { return _inlineEdits; } }
    bool IWorkbenchTileHost.ShellActive { get { return IsActive; } }
    HashSet<string> IWorkbenchTileHost.Sel { get { return _sel; } }
    Dictionary<string, int> IWorkbenchTileHost.SelTab { get { return _selTab; } }
    bool IWorkbenchTileHost.Multi { get { return _multi; } set { _multi = value; } }
    bool IWorkbenchTileHost.WbTArmed { get { return _wbTArmed; } set { _wbTArmed = value; } }
    Point IWorkbenchTileHost.WbDown { get { return _wbDown; } set { _wbDown = value; } }
    string IWorkbenchTileHost.WbNavKey { get { return _wbNavKey; } set { _wbNavKey = value; } }
    string IWorkbenchTileHost.WbNavAnchor { get { return _wbNavAnchor; } set { _wbNavAnchor = value; } }
    void IWorkbenchTileHost.SetTip(FrameworkElement el, object content) { SetTip(el, content); }
    bool IWorkbenchTileHost.CanPreview(string path) { return CanPreview(path); }
    void IWorkbenchTileHost.HoverBegin(FileItem it) { HoverBegin(it); }
    void IWorkbenchTileHost.HoverEnd() { HoverEnd(); }
    void IWorkbenchTileHost.HoverDockAttach(FrameworkElement card, FrameworkElement icon, int view) { HoverDockAttach(card, icon, view); }
    ContextMenu IWorkbenchTileHost.MakeItemMenu(FileItem it) { return MakeItemMenu(it); }
    string IWorkbenchTileHost.WbMetaText(FileItem it) { return WbMetaText(it); }
    void IWorkbenchTileHost.RebuildWorkbench() { RebuildWorkbench(); }
    void IWorkbenchTileHost.SelAdd(string key) { SelAdd(key); }
    void IWorkbenchTileHost.SelRemove(string key) { SelRemove(key); }
    void IWorkbenchTileHost.ApplySelectionVisual() { ApplySelectionVisual(); }
    void IWorkbenchTileHost.UpdateWbSelVisual() { UpdateWbSelVisual(); }
    void IWorkbenchTileHost.UpdateWbBar() { UpdateWbBar(); }
    void IWorkbenchTileHost.SelectAllItems() { SelectAllItems(); }
    void IWorkbenchTileHost.ClearSelection() { ClearSelection(); }
    void IWorkbenchTileHost.Grace(int ms) { Grace(ms); }
    FileItem IWorkbenchTileHost.FindItem(string key) { return FindItem(key); }
    Border IWorkbenchTileHost.BarButton(string text, string color, Action onClick) { return BarButton(text, color, onClick); }
    void IWorkbenchTileHost.OpenSelNow(List<FileItem> items) { OpenSelNow(items); }
    void IWorkbenchTileHost.ClipboardSelectionItems(List<FileItem> items, bool cut) { ClipboardSelectionItems(items, cut); }
    void IWorkbenchTileHost.OpenMovePickerFromMenu(List<FileItem> items, bool copyMode) { OpenMovePickerFromMenu(items, copyMode); }
    void IWorkbenchTileHost.PasteClipboardTo(string dest, string label) { PasteClipboardTo(dest, label); }
    string IWorkbenchTileHost.ShortDirName(string dir) { return ShortDirName(dir); }
    string IWorkbenchTileHost.ItemScopeOf(FileItem it) { return ItemScopeOf(it); }
    void IWorkbenchTileHost.OpenWbMenu(ContextMenu m) { OpenWbMenu(m); }
    ContextMenu IWorkbenchTileHost.MakeCanvasBarMenu(List<FileItem> items) { return MakeCanvasBarMenu(items); }
    ContextMenu IWorkbenchTileHost.MakeZipMenu(List<FileItem> items) { return MakeZipMenu(items); }
    void IWorkbenchTileHost.CopySelPaths(List<FileItem> items) { CopySelPaths(items); }
    void IWorkbenchTileHost.BeginInlineRename(FileItem it) { BeginInlineRename(it); }
    string IWorkbenchTileHost.CommitInlineRename() { return CommitInlineRename(); }
    void IWorkbenchTileHost.CancelInlineRename(bool refreshIfPending) { CancelInlineRename(refreshIfPending); }
    void IWorkbenchTileHost.BatchRename() { BatchRename(); }
    void IWorkbenchTileHost.DeleteSelection() { DeleteSelection(); }

    IDrawerHost IWorkbenchContentHost.App { get { return _app; } }
    bool IWorkbenchContentHost.WbOpen { get { return _wbOpen; } }
    Grid IWorkbenchContentHost.WbRoot { get { return _wbRoot; } }
    TextBox IWorkbenchContentHost.WbSearchBox { get { return _wbSearchBox; } }
    List<FileItem> IWorkbenchContentHost.WbItemsAll { get { return _wbItemsAll; } }
    Dictionary<string, Border> IWorkbenchContentHost.WbTiles { get { return _wbTiles; } }
    HashSet<string> IWorkbenchContentHost.WbCollapsed { get { return _wbCollapsed; } }
    string IWorkbenchContentHost.WbHoverShelf { get { return _wbHoverShelf; } set { _wbHoverShelf = value; } }
    Dictionary<string, TextBlock> IWorkbenchContentHost.WbNameBlocks { get { return _wbNameBlocks; } }
    List<Border> IWorkbenchContentHost.WbDropEls { get { return _wbDropEls; } }
    List<string> IWorkbenchContentHost.WbDropScopes { get { return _wbDropScopes; } }
    List<string> IWorkbenchContentHost.WbDropIds { get { return _wbDropIds; } }
    Dictionary<string, List<Border>> IWorkbenchContentHost.WbOrderEls { get { return _wbOrderEls; } }
    Dictionary<string, List<string>> IWorkbenchContentHost.WbOrderIds { get { return _wbOrderIds; } }
    StackPanel IWorkbenchContentHost.WbAppsList { get { return _wbAppsList; } }
    StackPanel IWorkbenchContentHost.WbFilesList { get { return _wbFilesList; } }
    TextBlock IWorkbenchContentHost.WbAppsCount { get { return _wbAppsCount; } }
    TextBlock IWorkbenchContentHost.WbFilesCount { get { return _wbFilesCount; } }
    WbMetrics IWorkbenchContentHost.WbMetrics { get { return _wbMetrics; } }
    double IWorkbenchContentHost.WbW { get { return _wbW; } }
    bool IWorkbenchContentHost.WbApplyingLayout { get { return _wbApplyingLayout; } }
    string IWorkbenchContentHost.WbLayoutSig { get { return _wbLayoutSig; } set { _wbLayoutSig = value; } }
    System.Windows.Threading.DispatcherTimer IWorkbenchContentHost.WbSearchTimer { get { return _wbSearchTimer; } set { _wbSearchTimer = value; } }
    Dictionary<string, FileItem> IWorkbenchContentHost.Known { get { return _known; } }
    int IWorkbenchContentHost.SearchDebounceMs { get { return WbSearchDebounceMs; } }
    void IWorkbenchContentHost.HoverDockCancel(bool log) { HoverDockCancel(log); }
    void IWorkbenchContentHost.HoverEnd() { HoverEnd(); }
    void IWorkbenchContentHost.ClearWbFx() { ClearWbFx(); }
    void IWorkbenchContentHost.RebuildWbShelf(string q) { RebuildWbShelf(q); }
    void IWorkbenchContentHost.UpdateWbBar() { UpdateWbBar(); }
    void IWorkbenchContentHost.UpdateWbSelVisual() { UpdateWbSelVisual(); }
    void IWorkbenchContentHost.UpdateWbFilterVisual() { UpdateWbFilterVisual(); }
    void IWorkbenchContentHost.ApplyWbLayout() { ApplyWbLayout(); }
    void IWorkbenchContentHost.AttachWbHeaderDrag(FrameworkElement hd, string scope, string cid) { AttachWbHeaderDrag(hd, scope, cid); }
    void IWorkbenchContentHost.Grace(int ms) { Grace(ms); }
    ContextMenu IWorkbenchContentHost.MakeCanvasChipMenu(string scope, string cid, bool withCollapse) { return MakeCanvasChipMenu(scope, cid, withCollapse); }
    void IWorkbenchContentHost.OpenWbMenuAt(ContextMenu m, FrameworkElement anchor) { OpenWbMenuAt(m, anchor); }
    List<FileItem> IWorkbenchContentHost.LoadAllItems() { return LoadAll(); }
    bool IWorkbenchContentHost.HitQuery(FileItem it, string q) { return HitQuery(it, q); }
    bool IWorkbenchContentHost.HitSemantic(FileItem it, string q) { return HitSemantic(it, q); }
    bool IWorkbenchContentHost.PassFilterCore(FileItem it) { return PassFilterCore(it); }
    Border IWorkbenchContentHost.MakeWbTile(FileItem it, double width, string scope) { return MakeWbTile(it, width, scope); }

    IDrawerHost IWorkbenchPointerHost.App { get { return _app; } }
    bool IWorkbenchPointerHost.WbOpen { get { return _wbOpen; } }
    Grid IWorkbenchPointerHost.WbRoot { get { return _wbRoot; } }
    Point IWorkbenchPointerHost.WbDown { get { return _wbDown; } set { _wbDown = value; } }
    bool IWorkbenchPointerHost.WbHArmed { get { return _wbHArmed; } set { _wbHArmed = value; } }
    bool IWorkbenchPointerHost.WbHDragging { get { return _wbHDragging; } set { _wbHDragging = value; } }
    bool IWorkbenchPointerHost.WbTDragging { get { return _wbTDragging; } set { _wbTDragging = value; } }
    bool IWorkbenchPointerHost.WbTArmed { get { return _wbTArmed; } set { _wbTArmed = value; } }
    string IWorkbenchPointerHost.WbHDragId { get { return _wbHDragId; } set { _wbHDragId = value; } }
    string IWorkbenchPointerHost.WbHDragScope { get { return _wbHDragScope; } set { _wbHDragScope = value; } }
    int IWorkbenchPointerHost.WbDropIndex { get { return _wbDropIndex; } set { _wbDropIndex = value; } }
    string IWorkbenchPointerHost.WbHoverId { get { return _wbHoverId; } set { _wbHoverId = value; } }
    string IWorkbenchPointerHost.WbHoverScope { get { return _wbHoverScope; } set { _wbHoverScope = value; } }
    string IWorkbenchPointerHost.WbHoverShelf { get { return _wbHoverShelf; } set { _wbHoverShelf = value; } }
    HashSet<string> IWorkbenchPointerHost.Sel { get { return _sel; } }
    Dictionary<string, Border> IWorkbenchPointerHost.WbTiles { get { return _wbTiles; } }
    Dictionary<string, int> IWorkbenchPointerHost.SelTab { get { return _selTab; } }
    bool IWorkbenchPointerHost.Multi { get { return _multi; } set { _multi = value; } }
    List<Border> IWorkbenchPointerHost.WbDropEls { get { return _wbDropEls; } }
    List<string> IWorkbenchPointerHost.WbDropIds { get { return _wbDropIds; } }
    List<string> IWorkbenchPointerHost.WbDropScopes { get { return _wbDropScopes; } }
    StackPanel IWorkbenchPointerHost.WbShelfSide { get { return _wbShelfSide; } }
    Dictionary<string, List<Border>> IWorkbenchPointerHost.WbOrderEls { get { return _wbOrderEls; } }
    Dictionary<string, List<string>> IWorkbenchPointerHost.WbOrderIds { get { return _wbOrderIds; } }
    string IWorkbenchPointerHost.LastSig { get { return _lastSig; } set { _lastSig = value; } }
    string IWorkbenchPointerHost.DesktopPath { get { return DesktopPath; } }
    System.Windows.Threading.Dispatcher IWorkbenchPointerHost.Dispatcher { get { return Dispatcher; } }
    void IWorkbenchPointerHost.HoverDockCancel(bool log) { HoverDockCancel(log); }
    int IWorkbenchPointerHost.WbDropIndexAt(string scope, Point p) { return WbDropIndexAt(scope, p); }
    WbDropTarget IWorkbenchPointerHost.WbTargetOf(object src) { return WbTargetOf(src); }
    List<FileItem> IWorkbenchPointerHost.WbSelItems() { return WbSelItems(); }
    void IWorkbenchPointerHost.WbHintToast(string dir, bool copy) { WbHintToast(dir, copy); }
    void IWorkbenchPointerHost.WbDenyToast(string hint) { WbDenyToast(hint); }
    void IWorkbenchPointerHost.ExitWorkbench() { ExitWorkbench(); }
    void IWorkbenchPointerHost.Refresh() { Refresh(); }
    void IWorkbenchPointerHost.RebuildWorkbench() { RebuildWorkbench(); }
    void IWorkbenchPointerHost.DragOutGroup(FrameworkElement src, List<FileItem> group) { DragOutGroup(src, group); }
    void IWorkbenchPointerHost.CopyItemsTo(List<FileItem> items, string destDir, string destLabel) { CopyItemsTo(items, destDir, destLabel); }
    int IWorkbenchPointerHost.MoveItemsTo(List<FileItem> items, string destDir, string destLabel, bool deferRefresh) { return MoveItemsTo(items, destDir, destLabel, deferRefresh); }
    int IWorkbenchPointerHost.MoveItemsTo(List<FileItem> items, string destDir, string destLabel, bool deferRefresh, List<string> track) { return MoveItemsTo(items, destDir, destLabel, deferRefresh, track); }
    void IWorkbenchPointerHost.ShowToast(string msg, int ms, string sub) { ShowToast(msg, ms, sub); }
    void IWorkbenchPointerHost.ApplySelectionVisual() { ApplySelectionVisual(); }
    void IWorkbenchPointerHost.UpdateWbSelVisual() { UpdateWbSelVisual(); }
    void IWorkbenchPointerHost.UpdateWbBar() { UpdateWbBar(); }
    void IWorkbenchPointerHost.Grace(int ms) { Grace(ms); }
    void IWorkbenchPointerHost.SelAdd(string key) { SelAdd(key); }
    void IWorkbenchPointerHost.SelRemove(string key) { SelRemove(key); }
    void IWorkbenchPointerHost.ScheduleWbRename(string key) { WbTileCtl.ScheduleDeferredRename(key); }
    void IWorkbenchPointerHost.ResetWbClick() { WbTileCtl.ResetClickState(); }
    IDrawerHost IOpenDrawerHost.App { get { return _app; } }
    int IOpenDrawerHost.AutoTouchAt { get { return _autoTouchAt; } set { _autoTouchAt = value; } }
    Dictionary<string, Border> IOpenDrawerHost.Cards { get { return _cards; } }
    bool IOpenDrawerHost.ClosingFx { get { return _closingFx; } set { _closingFx = value; } }
    bool IOpenDrawerHost.Hovered { get { return _hovered; } set { _hovered = value; } }
    DispatcherTimer IOpenDrawerHost.IdleTimer { get { return _idleTimer; } }
    bool IOpenDrawerHost.KbActivity { get { return _kbActivity; } set { _kbActivity = value; } }
    bool IOpenDrawerHost.KbHoldLogged { get { return _kbHoldLogged; } set { _kbHoldLogged = value; } }
    bool IOpenDrawerHost.Multi { get { return _multi; } set { _multi = value; } }
    bool IOpenDrawerHost.OpenSlideActive { get { return _openSlideActive; } set { _openSlideActive = value; } }
    int IOpenDrawerHost.OpenSlideGen { get { return _openSlideGen; } set { _openSlideGen = value; } }
    bool IOpenDrawerHost.PlanRulesView { get { return _planRulesView; } set { _planRulesView = value; } }
    Border IOpenDrawerHost.Root { get { return _root; } }
    HashSet<string> IOpenDrawerHost.Sel { get { return _sel; } }
    Dictionary<string, int> IOpenDrawerHost.SelTab { get { return _selTab; } }
    int IOpenDrawerHost.ShownAt { get { return _shownAt; } set { _shownAt = value; } }
    bool IOpenDrawerHost.StartTabDone { get { return _startTabDone; } set { _startTabDone = value; } }
    int IOpenDrawerHost.Tab { get { return _tab; } set { _tab = value; } }
    Border IOpenDrawerHost.TopMore { get { return _topMore; } }
    int IOpenDrawerHost.UndoLoadDone { get { return _undoLoadDone; } set { _undoLoadDone = value; } }
    int IOpenDrawerHost.ViewMode { get { return _viewMode; } set { _viewMode = value; } }
    List<FileItem> IOpenDrawerHost.WbItemsAll { get { return _wbItemsAll; } }
    string IOpenDrawerHost.WbNavAnchor { get { return _wbNavAnchor; } set { _wbNavAnchor = value; } }
    string IOpenDrawerHost.WbNavKey { get { return _wbNavKey; } set { _wbNavKey = value; } }
    bool IOpenDrawerHost.WbOpen { get { return _wbOpen; } }
    bool IOpenDrawerHost.WbTweening { get { return _wbTweening; } }
    Window IOpenDrawerHost.ShellWindow { get { return this; } }
    bool IOpenDrawerHost.SuppressDeactivate { get { return _suppressDeactivate; } set { _suppressDeactivate = value; } }
    int IOpenDrawerHost.GlassMode { get { return GlassMode; } }
    void IOpenDrawerHost.SetRoundCorner(bool round) { SetRoundCorner(round); }
    void IOpenDrawerHost.StartGlassAndCapture() { StartGlassAndCapture(); }
    void IOpenDrawerHost.CancelCloseFx() { CancelCloseFx(); }
    void IOpenDrawerHost.DrawerOpenFx() { DrawerOpenFx(); }
    void IOpenDrawerHost.StartOpenSlide(double from, double target) { StartOpenSlide(from, target); }
    void IOpenDrawerHost.ApplyWrapView(int mode) { ((ISortViewHost)this).ApplyWrapView(mode); }
    void IOpenDrawerHost.LoadUndoStore() { LoadUndoStore(); }
    int IOpenDrawerHost.EffectiveViewMode() { return EffectiveViewMode(); }
    void IOpenDrawerHost.CloseWorkbenchForReset() { CloseWorkbenchForReset(); }
    void IOpenDrawerHost.Refresh() { Refresh(); }
    void IOpenDrawerHost.ForceScrollRestore() { ForceScrollRestore(); }
    void IOpenDrawerHost.MoveTabPill(int index, bool animate) { MoveTabPill(index, animate); }
    void IOpenDrawerHost.FocusContent() { FocusContent(); }
    void IOpenDrawerHost.EnterWorkbench() { EnterWorkbench(); }
    void IOpenDrawerHost.ExitWorkbench() { ExitWorkbench(); }
    void IOpenDrawerHost.SelAdd(string key) { SelAdd(key); }
    void IOpenDrawerHost.ApplySelectionVisual() { ApplySelectionVisual(); }
    void IOpenDrawerHost.UpdateWbSelVisual() { UpdateWbSelVisual(); }
    void IOpenDrawerHost.UpdateWbBar() { UpdateWbBar(); }
    List<FileItem> IOpenDrawerHost.WbSelItems() { return WbSelItems(); }
    void IOpenDrawerHost.SetTab(int index) { SetTab(index); }
    void IOpenDrawerHost.BeginInlineRename(FileItem it) { BeginInlineRename(it); }
    FileItem IOpenDrawerHost.FindItem(string key) { return FindItem(key); }
    void IOpenDrawerHost.UpdateCountText() { UpdateCountText(); }
    void IOpenDrawerHost.UpdateBars() { UpdateBars(); }
    void IOpenDrawerHost.OpenPlanCard() { OpenPlanCard(); }
    void IOpenDrawerHost.RebuildPlanCard() { RebuildPlanCard(); }
    void IOpenDrawerHost.OpenThemeCenter() { OpenThemeCenter(); }
    void IOpenDrawerHost.OpenSettingsCenter() { OpenSettingsCenter(); }
    void IOpenDrawerHost.OpenActivityCenter() { OpenActivityCenter(); }
    void IOpenDrawerHost.OpenSmartSetCenter() { OpenSmartSetCenter(); }
    void IOpenDrawerHost.OpenTopMoreMenu(Border anchor) { OpenTopMoreMenu(anchor); }
    string IOpenDrawerHost.ScopeNow() { return ScopeNow(); }
    void IOpenDrawerHost.SetCanvasFilter(string scope, string cid) { SetCanvasFilter(scope, cid); }
    void IOpenDrawerHost.TryAutoPlanPrompt() { TryAutoPlanPrompt(); }
    void IOpenDrawerHost.TryAutoOnboarding() { TryAutoOnboarding(); }
    void IOpenDrawerHost.TryOfferShelfMigration() { TryOfferShelfMigration(); }
    void IOpenDrawerHost.UpdateAppBarReserve() { UpdateAppBarReserve(); }
void IOpenDrawerHost.QaDropHint(string label) { DropHint(label); Log.Write("qa drop hint " + label); }
    void IOpenDrawerHost.CloseDrawer() { CloseDrawer(); }
    Window ICardTailHost.GhostWindow { get { return _ghost; } }
    Dictionary<string, FrameworkElement> ICardTailHost.NewDots { get { return _newDots; } }
    string ICardTailHost.DropHintLast { get { return _dropHintLast; } set { _dropHintLast = value; if (value == null && _footerChromeCtl != null) _footerChromeCtl.HideDropDock(); } }
    bool ICardTailHost.SelfDrag { get { return _selfDrag; } }
    List<FileItem> ICardTailHost.DragGroup { get { return _dragGroup; } }
    bool ICardTailHost.DragInternalDropped { get { return _dragInternalDropped; } set { _dragInternalDropped = value; } }
    TextBlock ICardTailHost.CountText { get { return _count; } }
    Border ICardTailHost.BinCard { get { return _binCard; } set { _binCard = value; } }
    bool ICardTailHost.OverBin { get { return _overBin; } set { _overBin = value; } }
    bool ICardTailHost.SuppressCardUp { get { return _suppressCardUp; } set { _suppressCardUp = value; } }
    bool ICardTailHost.DragArmed { get { return _dragArmed; } set { _dragArmed = value; } }
    bool ICardTailHost.DragMoved { get { return _dragMoved; } set { _dragMoved = value; } }
    Dictionary<string, Border> ICardTailHost.Cards { get { return _cards; } }
    Dictionary<string, Border> ICardTailHost.Badges { get { return _badges; } }
    Dictionary<string, FileItem> ICardTailHost.ByKey { get { return _byKey; } }
    Dictionary<string, FileItem> ICardTailHost.Known { get { return _known; } }
    string ICardTailHost.DragKeysFormat { get { return DragKeysFormat; } }
    bool ICardTailHost.IsNewItem(FileItem it) { return IsNewItem(it); }
    bool ICardTailHost.IsSelected(FileItem it) { return IsSelected(it); }
    void ICardTailHost.HoverBegin(FileItem it) { HoverBegin(it); }
    void ICardTailHost.HoverEnd() { HoverEnd(); }
    void ICardTailHost.OnCardMouseDown(Border b, FileItem it, MouseButtonEventArgs e) { OnCardMouseDown(b, it, e); }
    void ICardTailHost.OnCardMouseMove(Border b, FileItem it, MouseEventArgs e) { OnCardMouseMove(b, it, e); }
    void ICardTailHost.OnCardMouseUp(FileItem it, MouseButtonEventArgs e) { OnCardMouseUp(it, e); }
    ContextMenu ICardTailHost.CardMenu(FileItem it) { return CardMenu(it); }
    bool ICardTailHost.HasVirtualFiles(IDataObject data) { return HasVirtualFiles(data); }
    DragDropEffects ICardTailHost.PickDropEffect(DragEventArgs e) { return PickDropEffect(e); }
    void ICardTailHost.Grace(int ms) { Grace(ms); }
    void ICardTailHost.GraceSoon() { GraceSoon(); }
    void ICardTailHost.DropHint(string label) { DropHint(label); }
    int ICardTailHost.MoveItemsTo(List<FileItem> items, string destDir, string destLabel, bool deferRefresh) { return MoveItemsTo(items, destDir, destLabel, deferRefresh); }
    int ICardTailHost.DropVirtualFiles(IDataObject data, string targetDir) { return DropVirtualFiles(data, targetDir); }
    void ICardTailHost.Refresh() { Refresh(); }
    bool ICardTailHost.WantMove(DragEventArgs e) { return WantMove(e); }
    bool ICardTailHost.MoveTo(string src, string destDir) { return MoveTo(src, destDir); }
    bool ICardTailHost.CopyTo(string src, string destDir) { return CopyTo(src, destDir); }
    void ICardTailHost.ShowToast(string msg, int ms, string sub) { ShowToast(msg, ms, sub); }
    void ICardTailHost.ClearCutAfterDrop() { ClearCutAfterDrop(); }
    int ICardTailHost.DragCount(IDataObject data) { return DragCount(data); }
    void ICardTailHost.PushUndo(string label, List<string> from, List<string> to, string kind) { PushUndo(label, from, to, kind); }
    void ICardTailHost.ToggleSel(FileItem it) { ToggleSel(it); }
    void ICardTailHost.ApplyOneCardVisual(string key) { ApplyOneCardVisual(key); }
    bool ICardTailHost.RestyleLocateOnReset(string key, Border b) { return RestyleLocateOnReset(key, b); }
    IDrawerHost ISurfaceInitHost.App { get { return _app; } }
    Window ISurfaceInitHost.ShellWindow { get { return this; } }
    Border ISurfaceInitHost.RootBorder { get { return _root; } set { _root = value; } }
    Grid ISurfaceInitHost.GridRoot { get { return _grid; } set { _grid = value; } }
    Grid ISurfaceInitHost.LayersRoot { get { return _layers; } set { _layers = value; } }
    int ISurfaceInitHost.Tab { get { return _tab; } }
    bool ISurfaceInitHost.MaterialOpaque { get { return MaterialOpaque; } }
    bool ISurfaceInitHost.GlassLiveOn { get { return GlassLiveOn; } }
    bool ISurfaceInitHost.GlassLiveActive { get { return _glassLive != null && !_glassLive.Unavailable; } }
    bool ISurfaceInitHost.PointerFxReady { get { return _pointerFxLayer != null; } }
    bool ISurfaceInitHost.IsWorkbenchOpen() { return IsWorkbenchOpen(); }
    bool ISurfaceInitHost.IsDragBusy() { return IsDragBusy(); }
    void ISurfaceInitHost.AdoptGlassLive(object live) { _glassLive = live as GlassLive; }
    void ISurfaceInitHost.InstallZoneGlow(Grid layers, int page)
    {
        _zoneGlow = new ZoneGlowLayer(false);
        layers.Children.Add(_zoneGlow.Layer);
        _zoneGlow.SetPage(page);
    }
    void ISurfaceInitHost.InstallPointerFx(Grid layers)
    {
        _pointerFxLayer = new PointerGlowLayer(layers);
        layers.Children.Add(_pointerFxLayer.Layer);
    }
    void ISurfaceInitHost.AttachPointerFx() { if (_pointerFxLayer != null) _pointerFxLayer.Attach(this); }
    void ISurfaceInitHost.ConfigurePointerFx(bool wpf, int lvl) { if (_pointerFxLayer != null) _pointerFxLayer.Configure(wpf, lvl); }
    void ISurfaceInitHost.BuildChrome(Grid grid)
    {
        BuildMiniBadge(grid);
        BuildRenameBox(grid);
        BuildHeader(grid);
        BuildTabs(grid);
        BuildSearchBar(grid);
        BuildShelfHead(grid);
        BuildCanvasBar(grid);
        BuildCardArea(grid);
        BuildFooter(grid);
        BuildOverlays(grid);
    }
    int ICardVisualHost.RebuildGen { get { return _rebuildGen; } }
    string ICardVisualHost.PendingSelectPath { get { return _pendingSelectPath; } set { _pendingSelectPath = value; } }
    string ICardVisualHost.PendingRenamePath { get { return _pendingRenamePath; } set { _pendingRenamePath = value; } }
    Dictionary<string, FileItem> ICardVisualHost.Known { get { return _known; } }
    Dictionary<string, FileItem> ICardVisualHost.ByKey { get { return _byKey; } }
    HashSet<string> ICardVisualHost.Sel { get { return _sel; } }
    Dictionary<string, Border> ICardVisualHost.Cards { get { return _cards; } }
    Dictionary<string, Border> ICardVisualHost.Badges { get { return _badges; } }
    Dictionary<string, FrameworkElement> ICardVisualHost.CardFx { get { return _cardFx; } }
    Dictionary<string, FrameworkElement> ICardVisualHost.SelGlows { get { return _selGlows; } }
    Dictionary<string, FrameworkElement> ICardVisualHost.NewDots { get { return _newDots; } }
    Dictionary<string, System.Windows.Shapes.Ellipse> ICardVisualHost.TagDots { get { return _tagDots; } }
    Border ICardVisualHost.PreviewBoxSlot { get { return _previewBox; } }
    bool ICardVisualHost.CardWrapReady { get { return _wrap != null && _scroll != null; } }
    Dispatcher ICardVisualHost.Dispatcher { get { return Dispatcher; } }
    void ICardVisualHost.ApplyScrollRestore() { ApplyScrollRestore(); }
    void ICardVisualHost.UpdateOverlayScroll() { UpdateOverlayScroll(); }
    void ICardVisualHost.ClearSelection() { ClearSelection(); }
    bool ICardVisualHost.Multi { get { return _multi; } set { _multi = value; } }
    void ICardVisualHost.ApplySelectionVisual() { ApplySelectionVisual(); }
    void ICardVisualHost.UpdateCountText() { UpdateCountText(); }
    void ICardVisualHost.SelAdd(string key) { SelAdd(key); }
    void ICardVisualHost.BeginInlineRename(FileItem it) { BeginInlineRename(it); }
    void ICardVisualHost.BeginInlineFocus(string key) { BeginInlineFocus(key); }
    bool ICardVisualHost.IsNewItem(FileItem it) { return IsNewItem(it); }
    bool ICardVisualHost.CanPreview(string path) { return CanPreview(path); }
    void ICardVisualHost.PlayPendingRebuildFx() { PlayRebuildFx(_rebuildFx); }
    int ICardVisualHost.WrapIndexOfKey(string key) { return _wrap == null ? -1 : _wrap.IndexOfKey(key); }
    void ICardVisualHost.WrapScrollToKey(string key) { if (_wrap != null) _wrap.ScrollToKey(key); }
    bool ICardVisualHost.IsLocateKey(string key) { return IsLocateKey(key); }
    void ICardVisualHost.StyleLocateCard(string key, Border b) { StyleLocateCard(key, b); }
    void ICardVisualHost.LocateScrollTop() { LocateScrollTop(); }
    void ICardVisualHost.UpdateLocatePill() { UpdateLocatePill(); }
    Window IWindowWiringHost.ShellWindow { get { return this; } }
    DispatcherTimer IWindowWiringHost.RefreshTimer { get { return _refreshTimer; } set { _refreshTimer = value; } }
    DispatcherTimer IWindowWiringHost.IdleTimer { get { return _idleTimer; } set { _idleTimer = value; } }
    DispatcherTimer IWindowWiringHost.BinTimer { get { return _binTimer; } set { _binTimer = value; } }
    bool IWindowWiringHost.Hovered { get { return _hovered; } set { _hovered = value; } }
    bool IWindowWiringHost.KbActivity { get { return _kbActivity; } set { _kbActivity = value; } }
    bool IWindowWiringHost.Composing { get { return _composing; } set { _composing = value; } }
    int IWindowWiringHost.AutoTouchAt { get { return _autoTouchAt; } set { _autoTouchAt = value; } }
    bool IWindowWiringHost.Pinned { get { return _pinned; } }
    int IWindowWiringHost.MenuCount { get { return _menuCount; } }
    bool IWindowWiringHost.SuppressDeactivate { get { return _suppressDeactivate; } }
    Window IWindowWiringHost.PickWindow { get { return _pick; } }
    int IWindowWiringHost.PickTouch { get { return _pickTouch; } }
    string IWindowWiringHost.RenamingKey { get { return _renamingKey; } }
    bool IWindowWiringHost.RenameBusy { get { return _renameBusy; } }
    Dictionary<string, TextBox> IWindowWiringHost.InlineEdits { get { return _inlineEdits; } }
    TextBox IWindowWiringHost.SearchBox { get { return _search; } }
    bool IWindowWiringHost.WbOpen { get { return _wbOpen; } }
    UIElement IWindowWiringHost.Overlay { get { return _overlay; } }
    FileItem IWindowWiringHost.RenameItem { get { return _renameItem; } }
    List<UndoRec> IWindowWiringHost.Undo { get { return _undo; } }
    bool IWindowWiringHost.ClipCut { get { return _clipCut; } }
    List<string> IWindowWiringHost.ClipPaths { get { return _clipPaths; } }
    HashSet<string> IWindowWiringHost.Sel { get { return _sel; } }
    bool IWindowWiringHost.Multi { get { return _multi; } }
    Border IWindowWiringHost.RenameOverlay { get { return _renameOverlay; } }
    Border IWindowWiringHost.RenameBox { get { return _renameBox; } }
    TextBox IWindowWiringHost.RenamePrompt { get { return _renamePrompt; } }
    int IWindowWiringHost.GraceUntil { get { return _graceUntil; } }
    void IWindowWiringHost.Refresh() { Refresh(); }
    void IWindowWiringHost.IdleTick() { IdleTick(); }
    void IWindowWiringHost.BinTick() { BinTick(); }
    void IWindowWiringHost.SetupWatchers() { SetupWatchers(); }
    bool IWindowWiringHost.Interacting() { return Interacting(); }
    void IWindowWiringHost.CloseDrawer() { CloseDrawer(); }
    void IWindowWiringHost.SyncClipState() { SyncClipState(); }
    bool IWindowWiringHost.WbPreviewText(TextCompositionEventArgs e) { return WbPreviewText(e); }
    bool IWindowWiringHost.WbHandleKey(KeyEventArgs e) { return WbHandleKey(e); }
    void IWindowWiringHost.UndoLast() { UndoLast(); }
    void IWindowWiringHost.FocusContent() { FocusContent(); }
    void IWindowWiringHost.SelectAllItems() { SelectAllItems(); }
    void IWindowWiringHost.ClipboardSelection(bool cut) { ClipboardSelection(cut); }
    void IWindowWiringHost.PasteClipboard() { PasteClipboard(); }
    string IWindowWiringHost.ShortcutOf(string id) { return _app != null && _app.S != null ? _app.S.GetShortcut(id) : KeyMap.DefaultOf(id); }
    void IWindowWiringHost.ClearLocateHint() { ClearLocateHint(); }
    void IWindowWiringHost.RenameSelectedInline() { RenameSelectedInline(); }
    void IWindowWiringHost.NavOpen() { NavOpen(); }
    void IWindowWiringHost.NavDelete() { NavDelete(); }
    void IWindowWiringHost.CancelInlineRename(bool refreshIfPending) { CancelInlineRename(refreshIfPending); }
    void IWindowWiringHost.HideRename() { HideRename(); }
    void IWindowWiringHost.ClearCutState(bool quiet) { ClearCutState(quiet); }
    void IWindowWiringHost.ClearSelection() { ClearSelection(); }
    void IWindowWiringHost.SetMulti(bool on) { SetMulti(on); }
    void IWindowWiringHost.Grace(int ms) { Grace(ms); }
    void IWindowWiringHost.Window_DragOver(object s, DragEventArgs e) { Window_DragOver(s, e); }
    void IWindowWiringHost.Window_Drop(object s, DragEventArgs e) { Window_Drop(s, e); }
    void IWindowWiringHost.StopSpring() { StopSpring(); }
    void IWindowWiringHost.StopDragAids() { StopDragAids(); }
    void IWindowWiringHost.InstallMouseHook() { InstallMouseHook(); }
    IDrawerHost ICardBuildHost.App { get { return _app; } }
    int ICardBuildHost.ViewMode { get { return _viewMode; } }
    double ICardBuildHost.WrapGridCardW { get { return _wrap != null ? _wrap.GridCardW : 0; } }
    double ICardBuildHost.WrapGridGap { get { return _wrap != null ? _wrap.GridGap : 0; } }
    Border ICardBuildHost.PreviewBoxSlot { get { return _previewBox; } }
    Dictionary<string, System.Windows.Media.Imaging.BitmapSource> ICardBuildHost.ThumbCache { get { return _thumbCache; } }
    Dictionary<string, FrameworkElement> ICardBuildHost.NewDots { get { return _newDots; } }
    Dictionary<string, TextBox> ICardBuildHost.InlineEdits { get { return _inlineEdits; } }
    Dictionary<string, TextBlock> ICardBuildHost.NameBlocks { get { return _nameBlocks; } }
    Dictionary<string, Image> ICardBuildHost.CardImg { get { return _cardImg; } }
    Dictionary<string, FrameworkElement> ICardBuildHost.CardFx { get { return _cardFx; } }
    Dictionary<string, FrameworkElement> ICardBuildHost.SelGlows { get { return _selGlows; } }
    Dictionary<string, System.Windows.Shapes.Ellipse> ICardBuildHost.TagDots { get { return _tagDots; } }
    Window ICardBuildHost.ShellWindow { get { return this; } }
    Dispatcher ICardBuildHost.Dispatcher { get { return Dispatcher; } }
    bool ICardBuildHost.CanPreview(string path) { return CanPreview(path); }
    void ICardBuildHost.SetTip(FrameworkElement el, object content) { SetTip(el, content); }
    void ICardBuildHost.EnqueueThumb(string key, string path, object img) { EnqueueThumb(key, path, img); }
    string ICardBuildHost.CommitInlineRename() { return CommitInlineRename(); }
    void ICardBuildHost.CancelInlineRename(bool refreshIfPending) { CancelInlineRename(refreshIfPending); }
    bool ICardBuildHost.IsNewItem(FileItem it) { return IsNewItem(it); }
    string ICardBuildHost.ItemSizeText(FileItem it) { return ItemSizeText(it); }
    string ICardBuildHost.ItemWhenText(FileItem it) { return ItemWhenText(it); }
    void ICardBuildHost.MakeCardTail(Border b, Grid g, FileItem it, int mode) { MakeCardTail(b, g, it, mode); }
    bool ICardBuildHost.HoverDockEnabledForMode(int mode) { return HoverDockEnabledForMode(mode); }
    void ICardBuildHost.HoverDockAttach(FrameworkElement card, FrameworkElement icon, int view) { HoverDockAttach(card, icon, view); }
    IDrawerHost ICardRebuildHost.App { get { return _app; } }
    RebuildFx ICardRebuildHost.RebuildFx { get { return _rebuildFx; } set { _rebuildFx = value; } }
    FrameworkElement ICardRebuildHost.WrapArea { get { return _wrap; } }
    string ICardRebuildHost.RenamingKey { get { return _renamingKey; } }
    FileItem ICardRebuildHost.RenameItem { get { return _renameItem; } }
    bool ICardRebuildHost.RefreshPending { get { return _refreshPending; } set { _refreshPending = value; } }
    Dictionary<string, Border> ICardRebuildHost.Cards { get { return _cards; } }
    Dictionary<string, Border> ICardRebuildHost.Badges { get { return _badges; } }
    Dictionary<string, FileItem> ICardRebuildHost.ByKey { get { return _byKey; } }
    Dictionary<string, TextBlock> ICardRebuildHost.NameBlocks { get { return _nameBlocks; } }
    Dictionary<string, TextBox> ICardRebuildHost.InlineEdits { get { return _inlineEdits; } }
    Dictionary<string, Image> ICardRebuildHost.CardImg { get { return _cardImg; } }
    Dictionary<string, FrameworkElement> ICardRebuildHost.CardFx { get { return _cardFx; } }
    Dictionary<string, FrameworkElement> ICardRebuildHost.SelGlows { get { return _selGlows; } }
    Dictionary<string, System.Windows.Shapes.Ellipse> ICardRebuildHost.TagDots { get { return _tagDots; } }
    Dictionary<string, FrameworkElement> ICardRebuildHost.NewDots { get { return _newDots; } }
    TextBox ICardRebuildHost.SearchBox { get { return _search; } }
    string ICardRebuildHost.SearchScope { get { return _searchScope; } }
    List<FileItem> ICardRebuildHost.Items { get { return _items; } }
    int ICardRebuildHost.Tab { get { return _tab; } }
    HashSet<string> ICardRebuildHost.Sel { get { return _sel; } }
    Dictionary<string, FileItem> ICardRebuildHost.Known { get { return _known; } }
    bool ICardRebuildHost.Multi { get { return _multi; } set { _multi = value; } }
    int ICardRebuildHost.ShownCount { get { return _shownCount; } set { _shownCount = value; } }
    int ICardRebuildHost.SemHits { get { return _semHits; } set { _semHits = value; } }
    string ICardRebuildHost.LastSig { get { return _lastSig; } set { _lastSig = value; } }
    List<FileItem> ICardRebuildHost.PendingCards { get { return _pendingCards; } set { _pendingCards = value; } }
    int ICardRebuildHost.RebuildGen { get { return _rebuildGen; } set { _rebuildGen = value; } }
    int ICardRebuildHost.ViewMode { get { return _viewMode; } }
    Border ICardRebuildHost.ViewLink { get { return _viewLink; } }
    TextBlock ICardRebuildHost.ViewBtnTxt { get { return _viewBtnTxt; } }
    TextBlock ICardRebuildHost.ViewGlyph { get { return _viewGlyph; } }
    TextBlock ICardRebuildHost.SortBtnTxt { get { return _sortBtnTxt; } }
    TextBlock ICardRebuildHost.EmptySlot { get { return _empty; } }
    FilterKind ICardRebuildHost.Filter { get { return _filter; } }
    Border ICardRebuildHost.MoveAll { get { return _moveAll; } }
    StackPanel ICardRebuildHost.FilterBar { get { return _filterBar; } }
    Grid ICardRebuildHost.ShelfRow { get { return _shelfRow; } }
    string ICardRebuildHost.BaseCount { get { return _baseCount; } set { _baseCount = value; } }
    string ICardRebuildHost.DesktopPath { get { return DesktopPath; } }
    Dispatcher ICardRebuildHost.Dispatcher { get { return Dispatcher; } }
    void ICardRebuildHost.HoverDockCancel(bool log) { HoverDockCancel(log); }
    void ICardRebuildHost.RebuildCanvasBar() { RebuildCanvasBar(); }
    void ICardRebuildHost.HidePreview() { HidePreview(); }
    SortMode ICardRebuildHost.CurrentSort() { return CurrentSort(); }
    bool ICardRebuildHost.PassFilter(FileItem it) { return PassFilter(it); }
    string ICardRebuildHost.ActiveCanvasFilter() { return ActiveCanvasFilter(); }
    string ICardRebuildHost.ScopeNow() { return ScopeNow(); }
    string ICardRebuildHost.BuildContentSig(List<FileItem> showed) { return BuildContentSig(showed); }
    void ICardRebuildHost.UpdateCountText() { UpdateCountText(); }
    void ICardRebuildHost.PlayRebuildFx(RebuildFx fx) { PlayRebuildFx(fx); }
    void ICardRebuildHost.UpdateTabCounts() { UpdateTabCounts(); }
    string ICardRebuildHost.CurrentCanvasName() { return CurrentCanvasName(); }
    void ICardRebuildHost.UpdateFooterScopeDot() { UpdateFooterScopeDot(); }
    string ICardRebuildHost.ViewLabel() { return ViewLabel(); }
    string ICardRebuildHost.ViewBtnLabel() { return ViewBtnLabel(); }
    string ICardRebuildHost.ViewGlyphCode() { return ViewGlyphCode(); }
    void ICardRebuildHost.UpdateHint() { UpdateHint(); }
    void ICardRebuildHost.RebuildShelfBar() { RebuildShelfBar(); }
    void ICardRebuildHost.UpdateShelfTitle() { UpdateShelfTitle(); }
    void ICardRebuildHost.UpdateMultiVisual() { UpdateMultiVisual(); }
    void ICardRebuildHost.ApplyGameVisual() { ApplyGameVisual(); }
    void ICardRebuildHost.RestoreScrollNow() { RestoreScrollNow(); }
    void ICardRebuildHost.UpdateOverlayScroll() { UpdateOverlayScroll(); }
    void ICardRebuildHost.PostRebuild(int gen) { PostRebuild(gen); }
    FrameworkElement ICardRebuildHost.MakeCard(FileItem it) { return MakeCard(it); }
    FrameworkElement ICardRebuildHost.MakeCanvasGroupHeader(string label, int count) { return MakeCanvasGroupHeader(label, count); }
    void ICardRebuildHost.SelRemove(string key) { SelRemove(key); }
    IDrawerHost ICardActionsHost.App { get { return _app; } }
    Window ICardActionsHost.ShellWindow { get { return this; } }
    bool ICardActionsHost.IsVisible { get { return IsVisible; } }
    bool ICardActionsHost.Pinned { get { return _pinned; } }
    bool ICardActionsHost.DragGlowWant { get { return _dragGlowWant; } }
    Border ICardActionsHost.Glow { get { return _glow; } }
    HashSet<string> ICardActionsHost.Sel { get { return _sel; } }
    List<FileItem> ICardActionsHost.Items { get { return _items; } }
    bool ICardActionsHost.Multi { get { return _multi; } set { _multi = value; } }
    bool ICardActionsHost.SuppressDeactivate { get { return _suppressDeactivate; } set { _suppressDeactivate = value; } }
    int ICardActionsHost.Tab { get { return _tab; } }
    FilterKind ICardActionsHost.Filter { get { return _filter; } }
    int ICardActionsHost.ViewMode { get { return _viewMode; } }
    TextBox ICardActionsHost.SearchBox { get { return _search; } }
    string ICardActionsHost.DragKeysFormat { get { return DragKeysFormat; } }
    FileItem ICardActionsHost.FindItem(string key) { return FindItem(key); }
    void ICardActionsHost.PushUndo(string label, List<string> from, List<string> to, string kind) { PushUndo(label, from, to, kind); }
    void ICardActionsHost.ClearSelection() { ClearSelection(); }
    void ICardActionsHost.Refresh() { Refresh(); }
    void ICardActionsHost.Rebuild() { Rebuild(); }
    SortMode ICardActionsHost.CurrentSort() { return CurrentSort(); }
    string ICardActionsHost.ActiveCanvasFilter() { return ActiveCanvasFilter(); }
    string ICardActionsHost.ScopeNow() { return ScopeNow(); }
    IDrawerHost IWorkbenchDropHost.App { get { return _app; } }
    List<Border> IWorkbenchDropHost.WbDropEls { get { return _wbDropEls; } }
    List<string> IWorkbenchDropHost.WbDropIds { get { return _wbDropIds; } }
    List<string> IWorkbenchDropHost.WbDropScopes { get { return _wbDropScopes; } }
    int IAutoCollapseHost.GraceUntil { get { return _graceUntil; } }
    bool IAutoCollapseHost.SelfDrag { get { return _selfDrag; } }
    bool IAutoCollapseHost.WbTweening { get { return _wbTweening; } }
    bool IAutoCollapseHost.WbHArmed { get { return _wbHArmed; } }
    bool IAutoCollapseHost.WbHDragging { get { return _wbHDragging; } }
    bool IAutoCollapseHost.WbTArmed { get { return _wbTArmed; } }
    bool IAutoCollapseHost.WbTDragging { get { return _wbTDragging; } }
    int IAutoCollapseHost.MenuCount { get { return _menuCount; } }
    bool IAutoCollapseHost.SuppressDeactivate { get { return _suppressDeactivate; } }
    bool IAutoCollapseHost.BoxArmed { get { return _boxArmed; } }
    bool IAutoCollapseHost.Boxing { get { return _boxing; } }
    bool IAutoCollapseHost.JobRunning() { return JobRunning(); }
    object ISurfaceInitHost.LiveGlass { get { return _glassLive; } }
    StackPanel IFilterChromeHost.FilterBar { get { return _filterBar; } }
    void IFilterChromeHost.BuildFilterChips() { BuildFilterChips(); }

    IDrawerHost ICardMouseHost.App { get { return _app; } }
    Window ICardMouseHost.ShellWindow { get { return this; } }
    bool ICardMouseHost.BoxArmed { get { return _boxArmed; } }
    string ICardMouseHost.RenamingKey { get { return _renamingKey; } }
    Dictionary<string, TextBox> ICardMouseHost.InlineEdits { get { return _inlineEdits; } }
    string ICardMouseHost.ClickKey { get { return _clickKey; } set { _clickKey = value; } }
    bool ICardMouseHost.ClickWasSel { get { return _clickWasSel; } set { _clickWasSel = value; } }
    bool ICardMouseHost.ClickNoRename { get { return _clickNoRename; } set { _clickNoRename = value; } }
    bool ICardMouseHost.DragArmed { get { return _dragArmed; } set { _dragArmed = value; } }
    bool ICardMouseHost.DragMoved { get { return _dragMoved; } set { _dragMoved = value; } }
    Point ICardMouseHost.DragOrigin { get { return _dragOrigin; } set { _dragOrigin = value; } }
    bool ICardMouseHost.SuppressCardUp { get { return _suppressCardUp; } set { _suppressCardUp = value; } }
    FileItem ICardMouseHost.RenamePending { get { return _renamePending; } set { _renamePending = value; } }
    DispatcherTimer ICardMouseHost.RenameDelay { get { return _renameDelay; } set { _renameDelay = value; } }
    bool ICardMouseHost.Multi { get { return _multi; } set { _multi = value; } }
    HashSet<string> ICardMouseHost.Sel { get { return _sel; } }
    Dictionary<string, int> ICardMouseHost.SelTab { get { return _selTab; } }
    bool ICardMouseHost.SelfDrag { get { return _selfDrag; } }
    bool ICardMouseHost.DragInternalDropped { get { return _dragInternalDropped; } }
    int ICardMouseHost.Tab { get { return _tab; } }
    string ICardMouseHost.ShelfDir { get { return _shelfDir; } set { _shelfDir = value; } }
    bool ICardMouseHost.IsAncestor(DependencyObject parent, DependencyObject child) { return WpfTree.IsAncestorOf(parent, child); }
    bool ICardMouseHost.IsSelected(FileItem it) { return IsSelected(it); }
    void ICardMouseHost.ToggleSel(FileItem it) { ToggleSel(it); }
    void ICardMouseHost.SelAdd(string key) { SelAdd(key); }
    void ICardMouseHost.ApplySelectionVisual() { ApplySelectionVisual(); }
    void ICardMouseHost.CancelPendingRename() { CancelPendingRename(); }
    void ICardMouseHost.BeginInlineRename(FileItem it) { BeginInlineRename(it); }
    void ICardMouseHost.CommitInlineRename() { CommitInlineRename(); }
    void ICardMouseHost.Refresh() { Refresh(); }
    void ICardMouseHost.BeginDrag(Border b, FileItem it) { BeginDrag(b, it); }
    void ICardMouseHost.ClearLocateHint() { ClearLocateHint(); }

    System.Windows.Threading.Dispatcher IConvertHost.Dispatcher { get { return Dispatcher; } }
    string IConvertHost.ProgFinal { get { return _progFinal; } set { _progFinal = value; } }
    void IConvertHost.AddMenuItem(ContextMenu cm, string text, Action act) { AddMenuItem(cm, text, act); }
    void IConvertHost.ArmMenu(ContextMenu cm) { ArmMenu(cm); }
    void IConvertHost.ShowToast(string msg) { ShowToast(msg); }
    void IConvertHost.RunJob(string title, string kind, System.Threading.ThreadStart body) { RunJob(title, kind, body); }
    void IConvertHost.PostProgress(string text, double pct) { PostProgress(text, pct); }

    IDrawerHost ISelfTestHooksHost.App { get { return _app; } }
    Window ISelfTestHooksHost.ShellWindow { get { return this; } }
    bool ISelfTestHooksHost.DrawerVisible { get { return IsVisible; } }
    ScrollViewer ISelfTestHooksHost.ScrollArea { get { return _scroll; } }
    string ISelfTestHooksHost.VisibleRowsText { get { return _wrap == null ? "?" : _wrap.FirstVisibleRow + "-" + _wrap.LastVisibleRow; } }
    int ISelfTestHooksHost.Tab { get { return _tab; } }
    int ISelfTestHooksHost.ViewMode { get { return _viewMode; } }
    void ISelfTestHooksHost.OpenDrawer(bool activate) { OpenDrawer(activate); }
    void ISelfTestHooksHost.CloseDrawer() { CloseDrawer(); }
    void ISelfTestHooksHost.SetTab(int index) { SetTab(index); }
    int ISelfTestHooksHost.CursorDistanceToWindowPx() { return CursorDistanceToWindowPx(); }
    void ISelfTestHooksHost.PushUndo(string label, List<string> from, List<string> to, string kind) { PushUndo(label, from, to, kind); }
    void ISelfTestHooksHost.UndoLast() { UndoLast(); }
    int ISelfTestHooksHost.UndoCount { get { return _undo.Count; } }
    IDrawerHost IWindowBootstrapHost.App { get { return _app; } }
    Window IWindowBootstrapHost.ShellWindow { get { return this; } }
    Border IWindowBootstrapHost.RootBorder { get { return _root; } }
    bool IWindowBootstrapHost.Pinned { get { return _pinned; } set { _pinned = value; } }
    bool IWindowBootstrapHost.GlassOn { get { return GlassOn; } }
    bool IWindowBootstrapHost.GlassLiveOn { get { return GlassLiveOn; } }
    void IWindowBootstrapHost.BuildUi() { BuildUi(); }
    void IWindowBootstrapHost.ApplyPinVisual() { ApplyPinVisual(); }
    void IWindowBootstrapHost.InitGlassLive(IntPtr cornerHwnd) { InitGlassLive(cornerHwnd); }
    void IWindowBootstrapHost.FallbackOpaque() { FallbackOpaque(); }
    void IWindowBootstrapHost.ApplyPointerSettings() { ApplyPointerSettings(); }
    void IWindowBootstrapHost.WireWindow() { WiringCtl.Wire(); }
    Grid IGlassRevealHost.RevealLayers { get { return _layers; } }
    Grid IGlassRevealHost.RevealGrid { get { return _grid; } }
    bool IGlassRevealHost.RevealGlassMode { get { return _app != null && _app.S != null && Settings.NormalizeMaterial(_app.S.Material) == "glass"; } }
    bool IGlassRevealHost.RevealGlassAvailable { get { return _glassLive != null && !_glassLive.Unavailable && _app != null && _app.S != null && Settings.NormalizeMaterial(_app.S.Material) == "glass"; } }
    bool IGlassRevealHost.RevealGlassFailed { get { return _glassLive == null || _glassLive.Unavailable; } }
    void IGlassRevealHost.RevealArmGlass(Action onFirstFrame) { if (_glassLive != null) _glassLive.PrepareReveal(onFirstFrame); }
    void IGlassRevealHost.RevealReleaseArm() { if (_glassLive != null) _glassLive.ReleaseRevealArm(); }
    void IGlassRevealHost.RevealAbortArm() { if (_glassLive != null) _glassLive.AbortRevealArm(); }
    void IGlassRevealHost.RevealGlassSet(double opacity) { if (_glassLive != null) _glassLive.RevealSet(opacity); }
    void IGlassRevealHost.RevealGlassFade(double to, int ms, Action done) { if (_glassLive != null) _glassLive.RevealFadeTo(to, ms, done); }
    void IOpenDrawerHost.GlassRevealBegin(string mode) { GlassRevealCtl.Begin(mode, true); }
    void IWorkbenchWindowHost.GlassRevealBegin(string mode) { GlassRevealCtl.Begin(mode, false); }
    void IWorkbenchWindowHost.GlassRevealStable() { GlassRevealCtl.Stable(); }
    void IWorkbenchWindowHost.GlassRevealAbort() { GlassRevealCtl.Abort(); }
    void IWindowLifecycleHost.GlassRevealAbort() { GlassRevealCtl.Abort(); }
    void IWindowLifecycleHost.ClearLocateHint() { ClearLocateHint(); }
}
