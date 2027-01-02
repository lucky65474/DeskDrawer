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

// v166: Part.Drag.cs 687 行的拖拽编排整体搬到 L4 DragController；只经窄接口 IDragHost 访问壳。
// 行为与拆分前逐行等价（含 ShowGhost 挂件、拖拽让位、边缘自动滚动、回销毁）。
sealed class DragController
{
    readonly IDragHost _h;

    internal DragController(IDragHost h) { _h = h; }

internal void DragSelection()
    {
        List<string> outPaths = new List<string>();
        List<string> shelfPaths = new List<string>();
        foreach (string k in _h.Sel)
        {
            FileItem x = _h.FindItem(k);
            if (x == null) continue;
            if (CanDragOut(x) && !outPaths.Contains(x.Path)) outPaths.Add(x.Path);
            if (CanShelf(x) && !shelfPaths.Contains(x.Path)) shelfPaths.Add(x.Path);
        }
        if (outPaths.Count == 0 && shelfPaths.Count == 0) return;
        int n = Math.Max(outPaths.Count, shelfPaths.Count);
        bool dropped = false;
        try
        {
            System.Windows.DataObject data = new System.Windows.DataObject();
            if (outPaths.Count > 0) data.SetData(DataFormats.FileDrop, outPaths.ToArray());
            if (shelfPaths.Count > 0) data.SetData(_h.DragKeysFormat, shelfPaths.ToArray());
            DragDropEffects eff = outPaths.Count > 0
                ? (DragDropEffects.Copy | DragDropEffects.Move)
                : DragDropEffects.Move;
            _h.SelfDrag = true;
            _h.SuppressDeactivate = true;
            Log.Write("pick drag n=" + n + " out=" + outPaths.Count + " shelf=" + shelfPaths.Count);
            DragDropEffects res = DragDrop.DoDragDrop(_h.PickWindow, data, eff);
            dropped = res != DragDropEffects.None;
            if (dropped && outPaths.Count > 0) _h.NoteSelfDesktopDrop(outPaths.ToArray());
        }
        catch (Exception ex) { Log.Write("pick drag ex " + ex.Message); }
        finally
        {
            _h.SelfDrag = false;
            _h.SuppressDeactivate = false;
        }
        if (dropped)
        {
            _h.ResetPanelState();
            if (_h.PickWindow != null) _h.PickWindow.Hide();
            Log.Write("pick drag ok -> default state");
        }
        else
        {
            Log.Write("pick drag cancelled");
        }
    }

/// <summary>能不能拖到抽屉外面（桌面/资源管理器/聊天软件）</summary>
internal static bool CanDragOut(FileItem it)
    {
        if (it == null || it.Virtual != null) return false;
        if (string.IsNullOrEmpty(it.Path)) return false;
        string ext = "";
        try { ext = (Path.GetExtension(it.Path) ?? "").ToLowerInvariant(); }
        catch (Exception __ex) { Log.Swallow(__ex); }
        if (ext == ".lnk" || ext == ".url" || ext == ".exe" || ext == ".bat" || ext == ".cmd" ||
            ext == ".msi" || ext == ".appref-ms" || ext == ".scr" || ext == ".cpl" || ext == ".ps1") return false;
        return File.Exists(it.Path) || Directory.Exists(it.Path);
    }

/// <summary>能不能放进收纳盒（应用快捷方式也能进收纳，只是不能拖到桌面）</summary>
static bool CanShelf(FileItem it)
    {
        if (it == null || it.Virtual != null) return false;
        if (string.IsNullOrEmpty(it.Path)) return false;
        return File.Exists(it.Path) || Directory.Exists(it.Path);
    }

internal void BeginDrag(Border b, FileItem it)
    {
        _h.HoverDockCancelNow(true);   // v114-hover-dock: 开始拖拽取消悬停位移
        // 拖的是已勾中的卡 → 整组；否则只拖这一张（多选模式下顺手把它勾上）
        List<FileItem> group = new List<FileItem>();
        if (_h.Multi && _h.Sel.Count > 0 && _h.IsSelected(it))
        {
            foreach (string k in _h.Sel)
            {
                FileItem x = _h.FindItem(k);
                if (x != null) group.Add(x);
            }
        }
        if (group.Count == 0)
        {
            group.Add(it);
            if (_h.Multi && it.Virtual == null)
            {
                _h.Sel.Clear();
                _h.SelTab.Clear();
                _h.SelAdd(it.Key);
                _h.ApplySelectionVisual();
            }
        }

        DragOutGroup(b, group);
    }

    /// <summary>把一组项目拖出去（卡片、动作条共用一套内部拖放口径）</summary>
    internal void DragOutGroup(FrameworkElement src, List<FileItem> group)
    {
        // 先记下拖动前的多选状态：拖失败（松手没落到任何地方）要原样还回去
        _h.DragSnapMulti = _h.Multi;
        _h.DragSnapSel.Clear();
        foreach (string k in _h.Sel) _h.DragSnapSel.Add(k);

        _h.DragGroup.Clear();
        foreach (FileItem gx in group) _h.DragGroup.Add(gx);
        _h.DragInternalDropped = false;

        List<string> outPaths = new List<string>();
        List<string> shelfPaths = new List<string>();
        foreach (FileItem x in group)
        {
            if (CanDragOut(x) && !outPaths.Contains(x.Path)) outPaths.Add(x.Path);
            if (CanShelf(x) && !shelfPaths.Contains(x.Path)) shelfPaths.Add(x.Path);
        }
        if (outPaths.Count == 0 && shelfPaths.Count == 0)
        {
            Log.Write("dragout skip " + group[0].Name);
            if (_h.CountText != null) _h.CountText.Text = "这张卡不能拖出去（系统位置）";
            return;
        }

        int n = Math.Max(outPaths.Count, shelfPaths.Count);
        try
        {
            System.Windows.DataObject data = new System.Windows.DataObject();
            if (outPaths.Count > 0) data.SetData(DataFormats.FileDrop, outPaths.ToArray());
            if (shelfPaths.Count > 0) data.SetData(_h.DragKeysFormat, shelfPaths.ToArray());
            DragDropEffects eff = outPaths.Count > 0
                ? (DragDropEffects.Copy | DragDropEffects.Move)
                : DragDropEffects.Move;

            _h.SelfDrag = true;
            _h.SuppressDeactivate = true;
            _h.MiniName = group[0].DisplayName;
            _h.MiniCount = n;
            // v100: 记住抽屉现在的屏幕矩形 + 窗口位置 —— 让位是「挪走窗口」，之后要靠这个家判断光标是否回来
            try
            {
                _h.HomeTL = _h.DragWindow.PointToScreen(new Point(0, 0));
                _h.HomeBR = _h.DragWindow.PointToScreen(new Point(_h.DragWindow.ActualWidth, _h.DragWindow.ActualHeight));
                _h.HomeLeft = _h.DragWindow.Left;
                _h.HomeTop = _h.DragWindow.Top;
                _h.HomeValid = true;
                _h.DragHomeMoved = false;
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
            // v99: 抽屉保持原样，只让光标跟一张玻璃小卡；光标离开 90px 才整块让位
            ShowGhost(group[0], n);
            ShowGlow(true);
            StartDragWatch();
            if (_h.CountText != null)
                _h.CountText.Text = outPaths.Count > 0
                    ? "正在拖出 " + n + " 项…（松手放到目标位置）"
                    : "正在把 " + n + " 项拖到收纳盒…";
            Log.Write("dragout n=" + n + " out=" + outPaths.Count + " shelf=" + shelfPaths.Count);
            DragDropEffects res = DragDrop.DoDragDrop(src, data, eff);
            _h.DragDropped = res != DragDropEffects.None;
            if (_h.DragDropped && !_h.DragInternalDropped && outPaths.Count > 0) _h.NoteSelfDesktopDrop(outPaths.ToArray());
            if (_h.DragDropped && !_h.DragInternalDropped)
            {
                _h.ShowToast((res == DragDropEffects.Copy ? "已复制到 " : "已移到 ") + (string.IsNullOrEmpty(_h.DragOutTarget) ? "目标位置" : _h.DragOutTarget), 5200, n + " 项，已交给外面");
            }
            if (_h.DragDropped && !_h.DragInternalDropped)
            {
                // 松手时鼠标还落在抽屉原来的位置 -> 视为没交出去（不要把选中清掉）
                try
                {
                    System.Drawing.Point cp = System.Windows.Forms.Cursor.Position;
                    if (_h.HomeValid)
                    {
                        if (cp.X >= _h.HomeTL.X && cp.X <= _h.HomeBR.X && cp.Y >= _h.HomeTL.Y && cp.Y <= _h.HomeBR.Y)
                        {
                            _h.DragDropped = false;
                            Log.Write("drag released inside drawer -> cancel");
                        }
                    }
                    else
                    {
                        Point sp = _h.DragWindow.PointToScreen(new Point(0, 0));
                        if (cp.X >= sp.X && cp.X <= sp.X + _h.DragWindow.ActualWidth && cp.Y >= sp.Y && cp.Y <= sp.Y + _h.DragWindow.ActualHeight)
                        {
                            _h.DragDropped = false;
                            Log.Write("drag released inside drawer -> cancel");
                        }
                    }
                }
                catch (Exception __ex) { Log.Swallow(__ex); }
            }
            if (_h.CountText != null) _h.CountText.Text = _h.DragDropped ? ("已拖出 " + n + " 项") : "没有放下（取消）";
        }
        catch (Exception ex)
        {
            Log.Write("dragout " + ex.Message);
        }
        finally
        {
            HideGhost();
            ShowGlow(false);
            _h.DragOutTarget = null;
            _h.SelfDrag = false;
            _h.Grace(600);   // v101b: 拖完别继承 DragOver 留下的 60s 宽限
            Log.Write("drag end -> grace 600");
            if (_h.DragWatch != null) _h.DragWatch.Stop();
            if (_h.DragCollapsed)
            {
                _h.DragCollapsed = false;
                Log.Write("drag away -> restore");
            }
            ExitDragVisual();   // v99: 压暗 / 让位都在这里复位（无论是否让位过）
            if (_h.DragInternalDropped)
            {
                // 内部拖进文件夹/收纳盒：留在当前页，只清选择
                _h.DragInternalDropped = false;
                _h.DragDropped = false;
                _h.Multi = false;
                _h.Sel.Clear();
                _h.SelTab.Clear();
                _h.ApplySelectionVisual();
                _h.UpdateMultiVisual();
                _h.RefreshAll();
                Log.Write("drag internal ok -> stay");
            }
            else if (_h.DragDropped)
            {
                // 拖出成功：抽屉回到默认状态（多选关、勾选清空、回应用页/根目录、清搜索）
                _h.DragDropped = false;
                _h.ResetPanelState();
                Log.Write("dragout ok -> default state");
            }
            else
            {
                // 拖出失败（松手没落到任何地方）：把拖动前的多选状态原样还回去
                _h.Multi = _h.DragSnapMulti;
                _h.Sel.Clear();
                _h.SelTab.Clear();
                if (_h.DragSnapMulti)
                {
                    foreach (string k in _h.DragSnapSel) _h.SelAdd(k);
                }
                _h.ApplySelectionVisual();
                _h.UpdateMultiVisual();
                Log.Write("dragout cancelled -> restore multi=" + _h.DragSnapMulti + " sel=" + _h.Sel.Count);
            }
            _h.DragGroup.Clear();
            _h.DragWindow.Dispatcher.BeginInvoke(new Action(delegate { _h.SuppressDeactivate = false; }), DispatcherPriority.Background);
            _h.DebounceNow();
        }
    }

void ShowGhost(FileItem it, int count)
{
    try
    {
        HideGhost();
        TextBlock sub;
        DragGhost ghost = DragGhost.Build(it, count, out sub);
        _h.GhostSub = sub;
        _h.GhostWindow = ghost;
        ghost.Show();
        ghost.Follow();
    }
    catch (Exception ex) { Log.Write("ghost " + ex.Message); }
}

void HideGhost()
    {
        try
        {
            _h.GhostSub = null;
            if (_h.GhostWindow != null) { _h.GhostWindow.Close(); _h.GhostWindow = null; }
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

void ShowGlow(bool on)
    {
        _h.DragGlowWant = on;
        _h.RefreshGlow();
    }

// 光标是否已经离开窗口（物理像素比对，避开 DIP 换算）

// v100: 光标是否回到「抽屉原来的位置」（窗口挪走后不能用当前矩形判断，要用拖动开始时记下的家）
bool CursorInsideHome(int pad)
    {
        try
        {
            if (!_h.HomeValid) return true;
            System.Drawing.Point cp = System.Windows.Forms.Cursor.Position;
            return cp.X >= _h.HomeTL.X - pad && cp.X <= _h.HomeBR.X + pad
                && cp.Y >= _h.HomeTL.Y - pad && cp.Y <= _h.HomeBR.Y + pad;
        }
        catch { return true; }
    }

// v100: 把挪走的窗口挪回原位
void RestoreHomePos()
    {
        if (!_h.DragHomeMoved) return;
        _h.DragHomeMoved = false;
        try
        {
            _h.DragWindow.Left = _h.HomeLeft;
            _h.DragWindow.Top = _h.HomeTop;
            Log.Write("drag away -> home pos " + _h.HomeLeft + "," + _h.HomeTop);
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

// v100: 拖动期间窗外的看门狗不能把「挪出去的窗口」当成布局坏了去重启
internal bool IsDragBusy()
    {
        return _h.SelfDrag || _h.DragArmed || _h.DragCollapsed || _h.DragHomeMoved;
    }

// 拖出时盯着光标下的目标，换目标就提示一次（提示条 + 挂件角标）
void UpdateDragOutTarget()
    {
        try
        {
            if (_h.DragGroup.Count == 0) return;
            string tn = DragTargetName();
            if (string.Equals(tn, _h.DragOutTarget, StringComparison.Ordinal)) return;
            _h.DragOutTarget = tn;
            if (!string.IsNullOrEmpty(tn))
            {
                if (_h.GhostSub != null)
                {
                    _h.GhostSub.Text = "松开 → " + tn;
                    _h.GhostSub.Visibility = Visibility.Visible;
                }
                Log.Write("drag target " + tn);
            }
            else if (_h.GhostSub != null)
            {
                if (_h.MiniCount > 1)
                {
                    _h.GhostSub.Text = "共 " + _h.MiniCount + " 项";
                    _h.GhostSub.Visibility = Visibility.Visible;
                }
                else _h.GhostSub.Visibility = Visibility.Collapsed;
            }
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

void StartDragWatch()
    {
        if (_h.DragWatch == null)
        {
            _h.DragWatch = new DispatcherTimer();
            _h.DragWatch.Interval = TimeSpan.FromMilliseconds(90);
            _h.DragWatch.Tick += delegate { DragWatchTick(); };
        }
        _h.DragWatch.Start();
    }

// 拖出时盯光标：出了抽屉又没固定，就滑出屏外 + 透明（不 Hide，免得 Windows 中断拖放）
void DragWatchTick()
    {
        try
        {
            if (!_h.SelfDrag) { _h.DragWatch.Stop(); _h.RefreshGlow(); return; }
            _h.RefreshGlow();
            // v247c: OLE 拖动循环里 GiveFeedback 之外的兜底跟手；工作台内部拖动另由 WorkbenchPointerController 驱动
            DragGhost followGhost = _h.GhostWindow as DragGhost;
            if (followGhost != null) followGhost.Follow();
            UpdateDragOutTarget();
            if (_h.DragCollapsed)
            {
                // 光标回到抽屉原来的位置 -> 窗口挪回来、恢复网格，允许拖到文件夹卡/收纳盒/回收站上
                if (CursorInsideHome(90))
                {
                    _h.DragCollapsed = false;
                    RestoreHomePos();
                    Log.Write("drag away -> restore (back inside)");
                    ExitDragVisual();
                }
                return;
            }
            // v101: 不再「让位」——本机窗口非分层，透明/隐藏都会露黑底，抽屉留在原位最稳
        }
        catch (Exception ex) { Log.Write("dragwatch " + ex.Message); }
    }

// v101: 「让位」下线 —— 本机窗口非分层、acrylic 不参与合成，藏控件或把根底设透明，
// 系统都会把空白画成纯黑一块（用户看到的就是满屏黑板）。抽屉留在原位，只跟一张小卡。

// 从拖动挂件恢复成正常抽屉（三条路径都走这里，避免卡在黑屏）
internal void ExitDragVisual()
    {
        RestoreHomePos();
        if (_h.MainGrid != null) _h.MainGrid.Opacity = 1;
        if (_h.MiniPanel != null) _h.MiniPanel.Visibility = Visibility.Collapsed;
        RestoreHiddenVisibility(_h.DragHiddenKids);
        if (_h.RootGrid != null && _h.RootSkinSaved)
        {
            _h.RootGrid.Background = UiTheme.BackgroundBrush();
            _h.RootGrid.Effect = _h.SavedRootFx;
            _h.RootGrid.BorderThickness = _h.SavedRootBorder;
            _h.RootSkinSaved = false;
        }
    }

// 拖出时判断光标下的目标：返回「桌面」「微信」「资源管理器」等，自己身上返回 null
string DragTargetName()
    {
        try
        {
            System.Drawing.Point cp = System.Windows.Forms.Cursor.Position;
            if (_h.BinCard != null && _h.BinCard.IsVisible)
            {
                Point b0 = _h.BinCard.PointToScreen(new Point(0, 0));
                Point b1 = _h.BinCard.PointToScreen(new Point(_h.BinCard.ActualWidth, _h.BinCard.ActualHeight));
                if (cp.X >= b0.X && cp.X <= b1.X && cp.Y >= b0.Y && cp.Y <= b1.Y) return "回收站";
            }
            W.POINT pt = new W.POINT();
            pt.x = cp.X;
            pt.y = cp.Y;
            IntPtr h = W.WindowFromPoint(pt);
            if (h == IntPtr.Zero) return null;
            IntPtr root = W.GetAncestor(h, 2);
            if (root != IntPtr.Zero) h = root;
            StringBuilder cls = new StringBuilder(256);
            W.GetClassName(h, cls, 256);
            string c = cls.ToString();
            if (c.StartsWith("HwndWrapper[DeskDrawer", StringComparison.OrdinalIgnoreCase)) return null;
            if (c.StartsWith("DragGhost", StringComparison.OrdinalIgnoreCase)) return null;
            int pid;
            W.GetWindowThreadProcessId(h, out pid);
            string proc = "";
            try { proc = System.Diagnostics.Process.GetProcessById(pid).ProcessName; }
            catch (Exception __ex) { Log.Swallow(__ex); }
            if (!string.IsNullOrEmpty(proc) && proc.IndexOf("DeskDrawer", StringComparison.OrdinalIgnoreCase) >= 0) return null;
            if (c.IndexOf("Progman", StringComparison.OrdinalIgnoreCase) >= 0
                || c.IndexOf("WorkerW", StringComparison.OrdinalIgnoreCase) >= 0
                || c.IndexOf("SHELLDLL_DefView", StringComparison.OrdinalIgnoreCase) >= 0)
                return "桌面";
            string p = (proc ?? "").ToLowerInvariant();
            if (p == "wechat" || p == "weixin" || p == "wechatapp" || p == "wechatappex") return "微信";
            if (p == "explorer") return "资源管理器";
            if (p == "msedge" || p == "chrome" || p == "firefox" || p == "brave") return "浏览器";
            if (p == "qq" || p == "tim") return "QQ";
            if (p == "code") return "VS Code";
            if (p == "winword" || p == "excel" || p == "powerpnt") return "Office";
            if (p == "notepad") return "记事本";
            if (p == "wps" || p == "et" || p == "wpp") return "WPS";
            if (p == "photoshop") return "Photoshop";
            return string.IsNullOrEmpty(proc) ? null : proc;
        }
        catch { return null; }
    }

// 外部拖入：按来源允许的效果回报 Move/Copy。微信、浏览器、压缩软件常只给 Copy，
// 若目标硬报 Move，OLE 会判定效果不匹配并在松手前取消拖拽 —— 表现就是「拖了没反应、Drop 不触发」。
internal static bool WantMove(System.Windows.DragEventArgs e)
    {
        return WantMoveCore((e.KeyStates & DragDropKeyStates.ControlKey) != 0, e.AllowedEffects);
    }

internal static bool WantMoveCore(bool ctrl, DragDropEffects allowed)
    {
        if (ctrl) return false;
        return (allowed & DragDropEffects.Move) != DragDropEffects.None;
    }

// v249-proptests: 拖动视觉恢复时把隐藏子项统一还原并清空登记表（属性测试 P-DRAG-001）
internal static void RestoreHiddenVisibility(List<UIElement> kids)
    {
        if (kids == null) return;
        for (int i = 0; i < kids.Count; i++)
            if (kids[i] != null) kids[i].Visibility = Visibility.Visible;
        kids.Clear();
    }

// 拖拽时贴近内容区上下边缘自动滚：按住不放也能翻页
internal void HandleDragAutoScroll(DragEventArgs e)
    {
        try
        {
            Point p = e.GetPosition(_h.DragScroll);
            double h = _h.DragScroll.ActualHeight;
            const double edge = 26.0;
            double dy = 0;
            if (h > 60 && p.Y >= 0 && p.Y < edge) dy = -(6 + (edge - p.Y) / edge * 20);
            else if (h > 60 && p.Y > h - edge && p.Y <= h) dy = 6 + (p.Y - (h - edge)) / edge * 20;
            if (dy == 0)
            {
                if (_h.DragScrollTimer != null) _h.DragScrollTimer.Stop();
                return;
            }
            _h.DragScrollDy = dy;
            if (_h.DragScrollTimer == null)
            {
                _h.DragScrollTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
                _h.DragScrollTimer.Tick += DragScrollTick;
            }
            if (!_h.DragScrollTimer.IsEnabled) _h.DragScrollTimer.Start();
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

const double BackdropHandleWidth = 26.0;   // 右缘拉手占位，模糊底要扣掉
internal const int BackdropCacheMs = 0;   // v83c: 不缓存，每次打开重抓


void DragScrollTick(object s, EventArgs e)
    {
        try
        {
            if (_h.DragScrollDy == 0 || _h.LastDragOverAt == 0 || Environment.TickCount - _h.LastDragOverAt > 600)
            {
                _h.DragScrollTimer.Stop();
                return;
            }
            _h.DragScroll.ScrollToVerticalOffset(_h.DragScroll.VerticalOffset + _h.DragScrollDy * 0.9);
        }
        catch { _h.DragScrollTimer.Stop(); }
    }
}
