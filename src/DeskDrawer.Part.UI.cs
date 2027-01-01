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
IDrawerHost _app;

CardPanel _wrap;

ScrollViewer _scroll;

TextBox _search;

DispatcherTimer _searchTimer;   // v66: 搜索输入防抖
string _searchScope = "all";   // v126 #4: 搜索范围 all/apps/files/shelf
Border _scopeBtn;
TextBlock _scopeTxt;

TextBlock _hint;

TextBlock _empty;

TextBlock _count;

TextBlock _shelfTitle;

bool _startTabDone;
    Border _tabApps;

Border _tabFiles;

Border _tabShelf;
Border _tabPill;   // v92 活动滑块
Canvas _tabLayer;
StackPanel _tabStack;

Border _moveAll;
Border _moreLink;
// v131 Shell v2: 顶栏 ⋯ / 页脚范围点 / 覆盖式滚动条（v215: 页签行「＋ 画布」已移除）
Border _topMore;
System.Windows.Shapes.Ellipse _scopeDot;
Grid _sbLayer;
Border _sbThumb;
bool _sbDragging;
double _sbDragGrab;
double _sbThumbH = 28;
bool _sbWasVis;
Border _tabAppsPill;
Border _tabFilesPill;
Border _tabShelfPill;
TextBlock _tabAppsTxt;
TextBlock _tabFilesTxt;
TextBlock _tabShelfTxt;
Border _confirmBar;
TextBlock _confirmTxt;

Border _root;

TextBlock _pinText;

Border _pinBorder;

readonly List<Border> _pinButtons = new List<Border>();

Border _gameBtn;
Border _statusBtn;
TextBlock _statusText;

TextBlock _gameText;

bool _pinned;

int _tab;   // 0=应用 1=文件 2=收纳

bool _suppressDeactivate;

int _menuCount;

bool _selfDrag;                 // 正在从抽屉里往外拖（此时抽屉自身的 Drop 不处理，避免误移文件）

bool _dragDropped;                  // 上一次拖出是否真的落到了目标（v20）

bool _dragSnapMulti;                // 拖出前的多选开关（v20：拖失败要原样还回去）

List<string> _dragSnapSel = new List<string>();

List<FileItem> _dragGroup = new List<FileItem>();

bool _dragInternalDropped;

List<UndoRec> _undo = new List<UndoRec>();
    int _undoLoadDone;                                  // v76: 首次开抽屉时从 undo.json 装载


bool _dragGlowWant;              // 拖出时"想发光"，真亮与否看鼠标/固定状态（v20）

bool _dragCollapsed;             // 拖出中已滑出屏外（v20）
bool _dragHomeMoved;             // v100: 拖动让位时窗口真的挪走了，复位时要挪回来
System.Windows.Point _homeTL, _homeBR;   // v100: 拖动开始时抽屉在屏幕上的物理矩形
double _homeLeft, _homeTop;      // v100: 让位前的窗口位置（DIP）
bool _homeValid;
Border _binCard;                 // v100: 回收站卡，拖到它上面要显示「松开 → 回收站」

DispatcherTimer _idleTimer;      // 未固定时判断鼠标是否已离开抽屉（v20）

DispatcherTimer _dragWatch;      // 拖出时盯真实光标位置（v20）

Border _renameOverlay;

TextBox _renameEdit;

FileItem _renameItem;

List<FileItem> _items = new List<FileItem>();

List<FileSystemWatcher> _watchers = new List<FileSystemWatcher>();

// v37 卡片内联改名
string _renamingKey;

bool _renameBusy;

string _pendingSelectPath;

string _pendingRenamePath;

bool _refreshPending;

readonly Dictionary<string, TextBlock> _nameBlocks = new Dictionary<string, TextBlock>(StringComparer.Ordinal);

readonly Dictionary<string, TextBox> _inlineEdits = new Dictionary<string, TextBox>(StringComparer.Ordinal);

DispatcherTimer _refreshTimer;

DispatcherTimer _binTimer;       // 回收站图标分档（v28）

// —— 多选：右键「多选」进入模式后，每张卡左上角出现空心圆，点圆打勾；勾中的可一次拖出 ——
readonly Dictionary<string, Border> _cards = new Dictionary<string, Border>(StringComparer.Ordinal);

string _navKey;   // v63: 键盘导航的当前锚点

readonly Dictionary<string, Border> _badges = new Dictionary<string, Border>(StringComparer.Ordinal);

readonly Dictionary<string, FileItem> _byKey = new Dictionary<string, FileItem>(StringComparer.Ordinal);

// 不随 Rebuild 清空的注册表：跨页选中靠它解析成真实路径
readonly Dictionary<string, FileItem> _known = new Dictionary<string, FileItem>(StringComparer.Ordinal);

readonly HashSet<string> _sel = new HashSet<string>(StringComparer.Ordinal);

bool _multi;                    // 多选模式

string _baseCount;              // 底部统计文字（不含多选提示）

string _shelfDir;               // 收纳页当前子目录

// v39：排序 / 缩略图 / 标签圆点

readonly Dictionary<string, Image> _cardImg = new Dictionary<string, Image>(StringComparer.Ordinal);

// v139-selwobble: 选中晃动的目标元素（网格=52px 舞台，行/紧凑=图标或 34px 缩略图格）
readonly Dictionary<string, FrameworkElement> _cardFx = new Dictionary<string, FrameworkElement>(StringComparer.Ordinal);
// v143-selglow: 选中呼吸光点（图标右下角）
readonly Dictionary<string, FrameworkElement> _selGlows = new Dictionary<string, FrameworkElement>(StringComparer.Ordinal);

readonly Dictionary<string, System.Windows.Shapes.Ellipse> _tagDots = new Dictionary<string, System.Windows.Shapes.Ellipse>(StringComparer.Ordinal);

// v68: 绿点常建元素（数据侧 IsNewItem 决定可见性，不再靠重建卡片）
readonly Dictionary<string, FrameworkElement> _newDots = new Dictionary<string, FrameworkElement>(StringComparer.Ordinal);

readonly Dictionary<string, BitmapSource> _thumbCache = new Dictionary<string, BitmapSource>(StringComparer.OrdinalIgnoreCase);

readonly HashSet<string> _thumbQueued = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

readonly Queue<object[]> _thumbQueue = new Queue<object[]>();

int _rebuildGen;                       // v62: 分帧渲染的代次，切页/改排序即作废旧批次

string _lastSig;                        // v66: 上次重建的内容签名，相同则跳过重建

List<FileItem> _pendingCards;          // v62: 还没建卡的项目


readonly Queue<string> _thumbOrder = new Queue<string>();

    int _thumbActive;


// v76.4: Grace = 动作后短暂保持；真正「正在交互」由 Interacting() 一处判定
int _graceUntil;
void Grace(int ms) { _graceUntil = Environment.TickCount + ms; _autoTouchAt = Environment.TickCount; }   // v126: 任何交互动作都重置 8s 空闲计时
void GraceSoon() { Grace(3000); }
void GraceAfterMenu() { Grace(8000); }
/// <summary>「现在为什么不能自动收起」只在这里定义：IdleTick / Deactivated 共用一份判据。</summary>
bool Interacting() { return AutoCollapseCtl.Interacting(); }

// v44：多选合计大小（后台算，token 防串）
readonly Dictionary<string, long> _sizeCache = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

int _sizeToken;

string _selSize = "";

// v40 剪贴板 + 进度
List<string> _clipPaths = new List<string>();

bool _clipCut;
int _cutSyncAt;      // v69: IdleTick 低频同步剪贴板的节流时间戳

// v81: 粘贴目标提示（1.6 秒）
string _pasteHint = "";

int _pasteHintUntil;

Border _prog;

TextBlock _progText;

TextBlock _progCancel;

ProgressBar _progBar;

volatile bool _progCancelReq;

Thread _progThread;

string _progKind = "";

string _progFinal = "";

int _progLastTick;

// v41 收纳盒排序/置顶/容量
Dictionary<string, Border> _shelfChips = new Dictionary<string, Border>(StringComparer.OrdinalIgnoreCase);

Dictionary<string, System.Windows.Documents.Run> _shelfSizeRuns = new Dictionary<string, System.Windows.Documents.Run>(StringComparer.OrdinalIgnoreCase);

Dictionary<string, long[]> _shelfSizes = new Dictionary<string, long[]>(StringComparer.OrdinalIgnoreCase);

Grid _host;

Point _dragOrigin;

bool _dragArmed;

// v43 第一批：筛选 / 悬停自动展开

FilterKind _filter = FilterKind.All;

string _tagFilter;   // v106: 标签筛选（与类型筛选 AND 组合；null/空 = 不限标签）

StackPanel _filterBar;

DispatcherTimer _springTimer;

string _springKey;

// v42 菜单悬停子菜单
ContextMenu _flyoutMenu;

ContextMenu _flyoutOwner;

MenuItem _flyoutItem;


// v54: flyout alignment (right = anchor right edge, bottom = anchor top edge)
bool _flyCheckRight;

bool _flyCheckBottom;




MenuItem _lastHoverItem;

int _lastHoverAt;

// v42 选中后再次单击改名
string _clickKey;

bool _clickWasSel;

bool _clickNoRename;

FileItem _renamePending;

DispatcherTimer _renameDelay;

// v42 搜索框排序按钮
TextBlock _sortBtnTxt;

TextBlock _tabAppsNum;

TextBlock _tabFilesNum;

TextBlock _tabShelfNum;

Border _filterBtn;

TextBlock _filterGlyph;

// v43 浮层改名
Border _renameBox;

TextBox _renamePrompt;

TextBlock _renameCounter;

// v43 第二段：视图切换（网格/单行/双行/紧凑）
int _viewMode;

Border _viewLink;

TextBlock _viewBtnTxt;
TextBlock _viewGlyph;

// v43 第二段：悬停预览
Border _previewBox;

Popup _previewPop;

TextBlock _previewText;

Border _previewImgBox;   // v112: 圆角图片容器（Background=ImageBrush）

TextBlock _previewName;

TextBlock _previewMeta;

DispatcherTimer _previewTimer;

FileItem _previewItem;

Dictionary<string, BitmapSource> _previewCache = new Dictionary<string, BitmapSource>(StringComparer.OrdinalIgnoreCase);

// —— 拖动反馈：抽屉边缘发光 + 跟着鼠标的虚影；以及框选、收纳盒 ——
Border _glow;

Canvas _selLayer;

Sh.Rectangle _rubber;

Point _boxStart;

Point _boxStartContent;   // 框选起点（内容坐标，滚动时锚定在内容上）

bool _boxing;

DispatcherTimer _autoScroll;

StackPanel _shelfBar;

StackPanel _shelfFixed;

StackPanel _shelfTail;

Grid _shelfRow;

ScrollViewer _shelfScroll;



Grid _grid;

Border _mini;

Image _miniImg;

TextBlock _miniTitle;

TextBlock _miniBadge;

Border _toast;                           // 抽屉内浮层提示（落盘成功/操作结果）

TextBlock _toastText;

TextBlock _toastSub;

Border _toastAccent;

DispatcherTimer _toastTimer;

string _dragOutTarget;

bool _hintBoxShown;                      // 「空白处拖动可框选」提示只在每次打开后播一次

string _dropHintLast;                    // 外部拖入落点预告去重
    bool _overBin;                           // v101: 光标压在回收站卡上（窗口级 DragOver 别再抢提示）

string _miniName = "";

int _miniCount = 1;


Effect _savedRootFx;

Thickness _savedRootBorder;

bool _rootSkinSaved;

readonly List<UIElement> _dragHiddenKids = new List<UIElement>();

bool _boxCtrl;

int _shownAt;

bool _hovered;

DragGhost _ghost;

TextBlock _ghostSub;                     // v99: 跟随小卡第二行（目标 / 多项计数）

bool _dragMoved;

bool _boxArmed;

bool _suppressCardUp;

readonly HashSet<string> _boxHit = new HashSet<string>(StringComparer.Ordinal);  // 已经「框到过」的卡，扫出去再扫回来会再切换一次

readonly HashSet<string> _boxAdded = new HashSet<string>(StringComparer.Ordinal); // 本次拖框「新加进来」的选择：扫出去就把它们撤掉

bool _boxSubtract;                                                      // Ctrl + 拖框 = 减选

readonly Dictionary<string, int> _selTab = new Dictionary<string, int>(StringComparer.Ordinal); // 每个选中项是在哪一页选中的

int _pickTouch;

Window _pick;                                                           // 已选清单（跨页多选时才出现的独立小窗）

StackPanel _pickList;

TextBlock _pickTitle;

string _boxPressedCard;                                  // 圆点上按下时记下这张卡：没拖成框就当单击切换

Border _shelfUp;                                         // 「↑ 上一级」按钮

StackPanel _shelfHead;                                   // 标题行（上一级按钮 + 面包屑 + 提示）

StackPanel _crumb;                                       // 面包屑（每级可点 / 可放）

public const string DragKeysFormat = "DeskDrawer.Keys";

public string MaterialId
{
    get
    {
        string m = _app != null && _app.S != null ? _app.S.Material : null;
        if (string.IsNullOrEmpty(m)) return "glass";
        return Settings.NormalizeMaterial(m);
    }
}
public int GlassMode { get { string m = MaterialId; return m == "glass" ? 2 : (m == "acrylic" ? 1 : 0); } }
public bool MaterialOpaque { get { return MaterialId == "opaque"; } }
public bool GlassOn { get { return MaterialId == "acrylic"; } }        // light glass (system acrylic)
public bool GlassLiveOn { get { return MaterialId == "glass"; } }      // true glass (live backdrop + shader)

// v200-surfacectl: 抽屉宽度即时应用迁入 L4 SurfaceInitController
void ApplyDrawerWidth(int w) { SurfaceInitCtl.ApplyDrawerWidth(w); }

GlassLive _glassLive;
PointerGlowLayer _pointerFxLayer;
ZoneGlowLayer _zoneGlow;
Grid _layers;

public DrawerWindow(IDrawerHost app)
{
    _app = app;
    _drawerInst = this;
    HookLaunchFeedback();
    try { this.Icon = AppIcon.LoadAppWindowIcon(); } catch { }
    WindowBootstrapCtl.Initialize();
}

public const string DesktopMark = "::desktop";

// v200-surfacectl: 玻璃/材质初始化与 BuildUi 骨架迁入 L4 SurfaceInitController
void InitGlassLive(IntPtr cornerHwnd) { SurfaceInitCtl.InitGlassLive(cornerHwnd); }
void FallbackOpaque() { SurfaceInitCtl.FallbackOpaque(); }
internal void SetRoundCorner(bool round) { SurfaceInitCtl.SetRoundCorner(round); }
internal void ApplyPointerSettings() { SurfaceInitCtl.ApplyPointerSettings(); }
void BuildUi() { SurfaceInitCtl.BuildUi(); }

// v202-winctl: 构造期定时器与窗口事件接线迁入 L4 WindowWiringController
WindowWiringController _wiringCtl;
WindowWiringController WiringCtl { get { if (_wiringCtl == null) _wiringCtl = new WindowWiringController(this); return _wiringCtl; } }


SurfaceInitController _surfaceInitCtl;
SurfaceInitController SurfaceInitCtl { get { if (_surfaceInitCtl == null) _surfaceInitCtl = new SurfaceInitController(this); return _surfaceInitCtl; } }

WindowBootstrapController _windowBootstrapCtl;
WindowBootstrapController WindowBootstrapCtl { get { if (_windowBootstrapCtl == null) _windowBootstrapCtl = new WindowBootstrapController(this); return _windowBootstrapCtl; } }


    /// <summary>v66: 从 BuildUi 抽出的界面块（纯搬运，逻辑不变）</summary>
    void BuildMiniBadge(Grid grid) { OverlayChromeCtl.BuildMiniBadge(grid); }

    /// <summary>v66: 从 BuildUi 抽出的界面块（纯搬运，逻辑不变）</summary>
    void BuildRenameBox(Grid grid) { OverlayChromeCtl.BuildRenameBox(grid); }

    HeaderTabsController _headerTabsCtl;
    HeaderTabsController HeaderTabsCtl { get { if (_headerTabsCtl == null) _headerTabsCtl = new HeaderTabsController(this); return _headerTabsCtl; } }
    void BuildHeader(Grid grid) { HeaderTabsCtl.BuildHeader(grid); }
    void BuildTabs(Grid grid) { HeaderTabsCtl.BuildTabs(grid); }

SearchChromeController _searchCtl;
SearchChromeController SearchCtl { get { if (_searchCtl == null) _searchCtl = new SearchChromeController(this); return _searchCtl; } }
void BuildSearchBar(Grid grid) { SearchCtl.BuildSearchBar(grid); }
static string SearchScopeLabel(string sc) { return SearchChromeController.SearchScopeLabel(sc); }
void UpdateSearchScopeVisual() { SearchCtl.UpdateSearchScopeVisual(); }
void CycleSearchScope() { SearchCtl.CycleSearchScope(); }
void SearchChanged() { SearchCtl.SearchChanged(); }
void SearchNow() { SearchCtl.SearchNow(); }

FilterChromeController _filterCtl;
FilterChromeController FilterChromeCtl { get { if (_filterCtl == null) _filterCtl = new FilterChromeController(this); return _filterCtl; } }

void OpenSortMenuFrom(Border anchor) { FilterChromeCtl.OpenSortMenuFrom(anchor); }

void OpenFilterMenuFrom(Border anchor) { FilterChromeCtl.OpenFilterMenuFrom(anchor); }

void SetFilterKind(FilterKind f) { FilterChromeCtl.SetFilterKind(f); }

void UpdateFilterVisual() { FilterChromeCtl.UpdateFilterVisual(); }

Border TopIconButton(string tip, string glyph, Action act) { return FilterChromeCtl.TopIconButton(tip, glyph, act); }

Border TopIconButton(string tip, string glyph, Action act, double size, double glyphSize, Thickness margin) { return FilterChromeCtl.TopIconButton(tip, glyph, act, size, glyphSize, margin); }

Border TopHeaderButton(string tip, string glyph, Action act) { return FilterChromeCtl.TopHeaderButton(tip, glyph, act); }

Border MakePinHeaderButton() { return FilterChromeCtl.MakePinHeaderButton(); }

void UpdateTabCounts() { FilterChromeCtl.UpdateTabCounts(); }

    /// <summary>v66: 从 BuildUi 抽出的界面块（纯搬运，逻辑不变）</summary>
    ContentAreaController _contentCtl;
    ContentAreaController ContentCtl { get { if (_contentCtl == null) _contentCtl = new ContentAreaController(this); return _contentCtl; } }
    void BuildShelfHead(Grid grid) { ContentCtl.BuildShelfHead(grid); }
    void BuildCardArea(Grid grid) { ContentCtl.BuildCardArea(grid); }


    /// <summary>v66: 从 BuildUi 抽出的界面块（纯搬运，逻辑不变）</summary>


OverlayScrollController _overlayScrollCtl;
OverlayScrollController OverlayScrollCtl { get { if (_overlayScrollCtl == null) _overlayScrollCtl = new OverlayScrollController(this); return _overlayScrollCtl; } }

void UpdateOverlayScroll() { OverlayScrollCtl.UpdateOverlayScroll(); }

void SbDragTo(double y) { OverlayScrollCtl.SbDragTo(y); }

    /// <summary>v66: 从 BuildUi 抽出的界面块（纯搬运，逻辑不变）</summary>
    FooterChromeController _footerChromeCtl;
    FooterChromeController FooterChromeCtl { get { if (_footerChromeCtl == null) _footerChromeCtl = new FooterChromeController(this); return _footerChromeCtl; } }
    void BuildFooter(Grid grid) { FooterChromeCtl.BuildFooter(grid); }

    /// <summary>v66: 从 BuildUi 抽出的界面块（纯搬运，逻辑不变）</summary>
    void BuildOverlays(Grid grid) { OverlayChromeCtl.BuildOverlays(grid); }
    OverlayChromeController _overlayChromeCtl;
    OverlayChromeController OverlayChromeCtl { get { if (_overlayChromeCtl == null) _overlayChromeCtl = new OverlayChromeController(this); return _overlayChromeCtl; } }


// —— v43 第二段：悬停预览（v45：Popup 外置 + PDF/文本） ——
static readonly HashSet<string> _textPreviewExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".txt", ".md", ".json", ".py", ".cs", ".js", ".ts", ".html", ".htm", ".css", ".xml",
        ".yml", ".yaml", ".log", ".ini", ".cfg", ".bat", ".ps1", ".cpp", ".h", ".hpp", ".java", ".sql", ".toml", ".csv"
    };

    Border MakeTab(string text, int index, bool active) { return HeaderTabsCtl.MakeTab(text, index, active); }
    Border LinkButton(string text, Action act) { return HeaderTabsCtl.LinkButton(text, act); }
    void MoveTabPill(int index, bool animate) { HeaderTabsCtl.MoveTabPill(index, animate); }
    void StyleTab(Border b, bool active) { HeaderTabsCtl.StyleTab(b, active); }

// —— v64：视图 / 滚动位置按「收纳盒」记忆 ——
bool _scrollRestorePending;
    int _scrollSaveBlockUntil;   // v84f: 此 tick 之前禁止把滚动位置写盘

string _scrollRestoreKey = "";

string _scrollKeyLast = "";

int _scrollSaveTick;

double _wheelFrac;   // v76.1b：滚轮小数格累积（触控板细滚动）

static int _lastAllUser = -1;

static int _lastAllCommon = -1;

internal UIElement _overlay;

// —— 拖进抽屉：普通文件（CF_HDROP）与微信这类「虚拟文件」（FileGroupDescriptorW/FileContents）——
static string _lastDragFormats = "";

static DrawerWindow _drawerInst;

IntPtr _mouseHook;

W.LowProc _mouseProc;   // v60b: 保持钩子委托引用，防 GC

int _lastDragOverAt;

DispatcherTimer _dragScrollTimer;

double _dragScrollDy;

Border _tabHoverBorder;

int _tabHoverIdx = -1;

DateTime _tabHoverStart = DateTime.MinValue;

DispatcherTimer _tabHoverTimer;

string _hintPending;

DateTime _hintAt = DateTime.MinValue;

DispatcherTimer _hintTimer;

void AddFilterChip(string label, FilterKind k) { FilterChromeCtl.AddFilterChip(label, k); }
}
