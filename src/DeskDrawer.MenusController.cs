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

// v168: Part.Menus.cs（1012 行）的菜单构建/标签菜单/分类覆盖/筛选判定整体搬到 L4 MenusController；只经 IMenusHost 访问壳。
// 行为与拆分前逐行等价；壳保留同名转发，外部调用点零改动。
sealed class MenusController
{
    readonly IMenusHost _h;

    internal MenusController(IMenusHost h) { _h = h; }

    // —— 空白处右键 ——
    // 菜单每次右键时现建，避免「多选模式/当前目录」等状态过期
    internal ContextMenu MakeHostMenu()
        {
            _h.HoverDockCancel(true);   // v114-hover-dock: 打开菜单取消悬停位移
            ContextMenu cm = Ui.NewMenu();
            _h.AddUndoMenuItem(cm);
            AddMenuItem(cm, "粘贴（到当前文件夹）", delegate { _h.PasteClipboard(); }, DynKey(KeyMap.Paste));
            if (_h.Sel.Count >= 2) AddMenuItem(cm, "批量重命名…（" + _h.Sel.Count + " 项）", delegate { _h.BatchRename(); });
            AddMenuItem(cm, "全选可拖项", delegate
            {
                foreach (KeyValuePair<string, FileItem> kv in _h.ById)
                {
                    if (kv.Value == null || kv.Value.Virtual != null) continue;
                    if (_h.Cards.ContainsKey(kv.Key)) _h.SelAdd(kv.Key);
                }
                _h.Multi = _h.Sel.Count > 0;
                _h.ApplySelectionVisual();
            });
            if (_h.Sel.Count > 0) AddMenuItem(cm, "清除选择", delegate { _h.ClearSelection(); });
            AddMenuRule(cm);
            string dir = _h.CurrentDir();
            AddSubMenu(cm, "新建", "\uE710", delegate { return BuildNewMenu(dir); });
            if (_h.Tab == 2)
            {
                AddMenuItem(cm, "新建收纳盒", delegate { _h.CreateShelf(); });
                if (_h.ShelfDir != null && !string.Equals(_h.ShelfDir, _h.Settings.ShelfPath, StringComparison.OrdinalIgnoreCase))
                {
                    string curShelf = _h.ShelfDir;
                    AddMenuItem(cm, "重命名这个收纳盒", delegate { _h.RenameShelf(curShelf); });
                    AddMenuItem(cm, "删除这个收纳盒", delegate { _h.DeleteShelf(curShelf); });
                }
            }
            AddMenuRule(cm);
            if (_h.Tab == 2 && _h.ShelfDir != null && !string.Equals(_h.ShelfDir, _h.Settings.ShelfPath, StringComparison.OrdinalIgnoreCase))
            {
                AddMenuItem(cm, "返回上一级", delegate { _h.GoUpShelf(); });
            }
            AddMenuItem(cm, "打开当前文件夹", delegate { ShellOpen.OpenPath(dir); });
            AddMenuItem(cm, "刷新", delegate { _h.Refresh(); });
            ArmMenu(cm);
            return cm;
        }

    internal ContextMenu BuildNewMenu(string dd)
        {
            ContextMenu sub = Ui.NewMenu();
            sub.Items.Add(_h.MakeSubItem("文本文档 (.txt)", dd, "txt"));
            sub.Items.Add(_h.MakeSubItem("Word 文档 (.docx)", dd, "docx"));
            sub.Items.Add(_h.MakeSubItem("Excel 表格 (.xlsx)", dd, "xlsx"));
            sub.Items.Add(_h.MakeSubItem("PPT 演示文稿 (.pptx)", dd, "pptx"));
            sub.Items.Add(new Separator());
            sub.Items.Add(_h.MakeSubItem("文件夹", dd, "dir"));
            if (_h.Tab == 2)
            {
                sub.Items.Add(new Separator());
                AddMenuItem(sub, "新建收纳盒", delegate { _h.CreateShelf(); });
            }
            return sub;
        }

    internal void OpenFlyout(ContextMenu sub, Point screenPx)
        {
            _h.HoverDockCancel(true);   // v114-hover-dock: 打开 flyout 取消悬停位移
            bool aRight = _h.FlyCheckRight;
            bool aBottom = _h.FlyCheckBottom;
            _h.FlyCheckRight = false;
            _h.FlyCheckBottom = false;
            try
            {
                if (_h.FlyoutMenu != null && !ReferenceEquals(_h.FlyoutMenu, sub)) _h.FlyoutMenu.IsOpen = false;
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
            _h.FlyoutMenu = sub;
            try { if (_h.FlyoutOwner != null) _h.FlyoutOwner.StaysOpen = true; } catch (Exception __ex) { Log.Swallow(__ex); }
            sub.Opened += delegate
            {
                try { Fx.MenuPopIn(sub); } catch (Exception) { }   // v110: 菜单出现淡入 + 0.97->1
                try
                {
                    double k2 = 1.0;
                    try { k2 = VisualTreeHelper.GetDpi(_h.OwnerWindow).DpiScaleX; } catch { k2 = 1.0; }
                    if (k2 <= 0) k2 = 1.0;
                    double w = sub.ActualWidth;
                    double h = sub.ActualHeight;
                    double wa = SystemParameters.WorkArea.Width;
                    double ha = SystemParameters.WorkArea.Height;
                    if (aRight && w > 0)
                    {
                        sub.HorizontalOffset -= w;
                        if (sub.HorizontalOffset < 4) sub.HorizontalOffset = 4;
                        Log.Write("flyout align right " + sub.HorizontalOffset);
                    }
                    if (aBottom && h > 0)
                    {
                        sub.VerticalOffset -= h;
                        if (sub.VerticalOffset < 4) sub.VerticalOffset = 4;
                        Log.Write("flyout align bottom " + sub.VerticalOffset);
                    }
                    // v61: 极端窄屏/缩放变化时偏移可能为负，先夹到 0，避免菜单跑到屏幕外
                    if (sub.HorizontalOffset < 0) { sub.HorizontalOffset = 0; Log.Write("flyout clamp x0"); }
                    if (sub.VerticalOffset < 0) { sub.VerticalOffset = 0; Log.Write("flyout clamp y0"); }
                    if (w > 0 && sub.HorizontalOffset + w > wa - 2)
                    {
                        double pl = 0;
                        try { pl = _h.FlyoutOwner != null ? _h.FlyoutOwner.PointToScreen(new Point(0, 0)).X / k2 : 0; } catch (Exception __ex) { Log.Swallow(__ex); }
                        double nl = pl - w - 2;
                        double maxLeft = Math.Max(4, wa - w - 4);
                        if (nl < 4) nl = Math.Max(4, wa - w - 4);
                        if (nl > maxLeft) { nl = maxLeft; Log.Write("flyout clamp left " + nl); }
                        sub.HorizontalOffset = nl;
                        Log.Write("flyout flip left " + nl);
                    }
                    if (h > 0 && sub.VerticalOffset + h > ha - 2)
                    {
                        double nt = Math.Max(4, ha - h - 4);
                        sub.VerticalOffset = nt;
                        Log.Write("flyout clamp up " + nt);
                    }
                }
                catch (Exception __ex) { Log.Swallow(__ex); }
            };
            sub.Closed += delegate
            {
                if (ReferenceEquals(_h.FlyoutMenu, sub)) { _h.FlyoutMenu = null; _h.FlyoutItem = null; }
                try { if (_h.FlyoutOwner != null) _h.FlyoutOwner.StaysOpen = false; } catch (Exception __ex) { Log.Swallow(__ex); }
            };
            ArmMenu(sub);
            double k = 1.0;
            try { k = VisualTreeHelper.GetDpi(_h.OwnerWindow).DpiScaleX; } catch { k = 1.0; }
            if (k <= 0) k = 1.0;
            sub.Placement = System.Windows.Controls.Primitives.PlacementMode.AbsolutePoint;
            sub.HorizontalOffset = screenPx.X / k;
            sub.VerticalOffset = screenPx.Y / k - 8;
            Log.Write("flyout at " + (screenPx.X / k) + "," + (screenPx.Y / k));
            _h.Dispatcher.BeginInvoke(new Action(delegate { sub.IsOpen = true; }), System.Windows.Threading.DispatcherPriority.Background);
        }

    internal void ArmMenu(ContextMenu cm)
        {
            // v107: predictive-cone submenu switching (menu-v107) replaces the old 200ms hover timer.
            MenuConeGuard g = MenuConeGuard.For(cm);
            if (g.OnLog == null) g.OnLog = delegate(string s) { Log.Write(s); };
            cm.Opened += delegate
            {
                try { Fx.MenuPopIn(cm); } catch (Exception) { }   // v110: 菜单出现淡入 + 0.97->1
                _h.MenuCount++;
                Log.Write("menu open n=" + _h.MenuCount);
            };
            cm.Closed += delegate
            {
                _h.Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (_h.MenuCount > 0) _h.MenuCount--;
                    Log.Write("menu close n=" + _h.MenuCount);
                }), DispatcherPriority.Background);
            };
        }

    internal ContextMenu MakeShelfMenu(string dir)
        {
            ContextMenu cm = Ui.NewMenu();
            string name = System.IO.Path.GetFileName(dir);
            string d = dir;
            bool isRoot = string.Equals(d, _h.Settings.ShelfPath, StringComparison.OrdinalIgnoreCase);
            AddMenuItem(cm, "打开", delegate { _h.SetTab(2); _h.ShelfDir = d; _h.Refresh(); });
            AddMenuItem(cm, "粘贴到这个收纳盒", delegate { _h.PasteClipboardTo(d, name); }, DynKey(KeyMap.Paste));
            if (!isRoot)
            {
                AddMenuItem(cm, _h.ShelfPinned(name) ? "取消置顶" : "置顶", delegate { _h.SetShelfPinned(d, !_h.ShelfPinned(name)); });
                AddMenuItem(cm, "上移", delegate { _h.MoveShelfOrder(name, -1); });
                AddMenuItem(cm, "下移", delegate { _h.MoveShelfOrder(name, 1); });
            }
            AddMenuItem(cm, "统计容量", delegate { _h.StartShelfSize(d); });
            if (!isRoot)
            {
                AddMenuItem(cm, "重命名这个收纳盒", delegate { _h.RenameShelf(d); });
                int n = 0;
                try { n = Directory.GetFileSystemEntries(d).Length; } catch (Exception __ex) { Log.Swallow(__ex); }
                AddMenuItem(cm, n == 0 ? "删除这个空收纳盒" : ("删除这个收纳盒（含 " + n + " 项）"),
                    delegate { _h.DeleteShelf(d); });
            }
            else
            {
                AddMenuItem(cm, "在资源管理器中打开", delegate { ShellOpen.OpenPath(d); });
            }
            AddMenuItem(cm, "标签颜色", delegate { OpenShelfTagMenu(d); });
            ArmMenu(cm);
            return cm;
        }

    internal ContextMenu MakeItemMenu(FileItem it)
        {
            _h.HoverDockCancel(true);   // v114-hover-dock: 打开菜单取消悬停位移
            ContextMenu cm = Ui.NewMenu();
            _h.AddUndoMenuItem(cm);
            bool virt = it.Virtual != null;
            AddCmdDyn(cm, "open", delegate { ShellOpen.OpenItem(it); });
            if (!virt)
            {
                AddCmdDyn(cm, "showinfolder", delegate { ShellOpen.RevealPath(it.Path); });
                AddCmdDyn(cm, "copypath", delegate
                {
                    try { System.Windows.Clipboard.SetText(it.Path); }
                    catch (Exception __ex) { Log.Swallow(__ex); }
                });
                AddCmdDyn(cm, "cut", delegate { _h.ClipboardItemOrSelection(it, true); });
                AddCmdDyn(cm, "copy", delegate { _h.ClipboardItemOrSelection(it, false); });
                if (it.IsDir)
                    AddCmdDyn(cm, "paste", delegate { _h.PasteClipboardTo(it.Path, it.Name); });
                AddMenuRule(cm);
                List<FileItem> arcT = new List<FileItem>();
                if (_h.Multi && _h.IsSelected(it) && _h.Sel.Count > 0)
                {
                    foreach (string mk in _h.Sel)
                    {
                        FileItem ma = _h.FindItem(mk);
                        if (ma != null && ma.Virtual == null && Arc.IsArchive(ma.Path)) arcT.Add(ma);
                    }
                }
                if (arcT.Count == 0 && Arc.IsArchive(it.Path)) arcT.Add(it);
                if (arcT.Count > 0)
                {
                    bool multiArc = arcT.Count > 1;
                    string firstStem = System.IO.Path.GetFileNameWithoutExtension(arcT[0].Path);
                    AddMenuRule(cm);
                    AddMenuItem(cm, multiArc ? ("解压 " + arcT.Count + " 个到各自所在文件夹") : "解压到当前文件夹",
                        delegate { _h.StartExtract(new List<FileItem>(arcT), false); });
                    AddMenuItem(cm, multiArc ? ("解压 " + arcT.Count + " 个到各自同名文件夹") : ("解压到「" + firstStem + "」文件夹"),
                        delegate { _h.StartExtract(new List<FileItem>(arcT), true); });
                }
                AddMenuRule(cm);
                if (_h.Multi && _h.IsSelected(it) && _h.Sel.Count >= 2)
                    AddMenuItem(cm, "批量重命名…（" + _h.Sel.Count + " 项）", delegate { _h.BatchRename(); });
                AddCmdDyn(cm, "rename", delegate { _h.RenameItem(it); });
                if (_h.Multi && _h.IsSelected(it) && _h.Sel.Count >= 2)
                    AddMenuItem(cm, "删除选中的 " + _h.Sel.Count + " 项…", delegate { _h.DeleteSelection(); });
                else
                    AddCmdDyn(cm, "delete", delegate { _h.DeleteItem(it); });
                AddCmdDyn(cm, "props", delegate { ShellOpen.ShowProperties(it.Path); });
            if (!it.IsDir && it.Virtual == null)
                AddCmdDyn(cm, "openas", delegate { ShellOpen.OpenWith(it.Path); });
                AddMenuRule(cm);
                if (_h.Multi)
                {
                    AddMenuItem(cm, _h.IsSelected(it) ? "取消勾选这一项" : "勾选这一项", delegate { _h.ToggleSel(it); });
                    AddMenuItem(cm, "全选（" + _h.Items.Count + " 项）", delegate { _h.SelectAllItems(); }, DynKey(KeyMap.SelectAll));
                    AddMenuItem(cm, "清空选择", delegate { _h.ClearSelection(); _h.Refresh(); });
                }
                else
                    AddMenuItem(cm, "进入多选（点左上角圆圈打勾）", delegate
                    {
                        _h.SetMulti(true);
                        _h.ToggleSel(it);
                        Log.Write("multiselect start " + it.Name);
                    });
            }
            if (virt && it.Name == "回收站")
            {
                int bn = W.BinCount();
                string bhead = bn > 0 ? "清空回收站（" + bn + " 项）" : "清空回收站";
                AddMenuItem(cm, bhead, delegate { _h.EmptyBinWithConfirm(); });
            }
            List<FileItem> moveT = new List<FileItem>();
            if (_h.Multi && _h.IsSelected(it) && _h.Sel.Count > 0)
            {
                foreach (string mk in _h.Sel)
                {
                    FileItem mi2 = _h.FindItem(mk);
                    if (mi2 != null) moveT.Add(mi2);
                }
            }
            if (moveT.Count == 0) moveT.Add(it);
            List<FileItem> moveCopy = new List<FileItem>(moveT);
            List<FileItem> moveReal = new List<FileItem>();
            for (int i = 0; i < moveCopy.Count; i++) if (moveCopy[i].Virtual == null) moveReal.Add(moveCopy[i]);
            if (moveReal.Count > 0)
            {
                List<FileItem> __pickerItems = new List<FileItem>(moveReal);
                AddMenuItem(cm, MenuSpec.Get("moveto").Text + "…", delegate { OpenMovePickerFromMenu(__pickerItems, false); });
                AddMenuItem(cm, MenuSpec.Get("copyto").Text + "…", delegate { OpenMovePickerFromMenu(__pickerItems, true); });
            }
            else
            {
                AddSubMenu(cm, MenuSpec.Get("moveto").Text, "\uE8DE", delegate { return MakeDestMenu(new List<FileItem>(moveCopy), false); });
                AddSubMenu(cm, MenuSpec.Get("copyto").Text, "\uE8C8", delegate { return MakeDestMenu(new List<FileItem>(moveCopy), true); });
            }
            if (it != null)
            {
                string __cvScope = _h.ItemScopeOf(it);
                if (__cvScope != null)
                {
                    List<FileItem> __cvList = new List<FileItem>();
                    if (_h.Multi && _h.IsSelected(it) && _h.Sel.Count > 0)
                    {
                        foreach (string __mk in _h.Sel)
                        {
                            FileItem __ci = _h.FindItem(__mk);
                            if (__ci != null && _h.ItemScopeOf(__ci) == __cvScope) __cvList.Add(__ci);
                        }
                    }
                    if (__cvList.Count == 0) __cvList.Add(it);
                    List<FileItem> __cvCopy = new List<FileItem>(__cvList);
                    AddMenuItem(cm, "加入画布…", delegate { _h.DeferCanvasPick(__cvCopy, __cvScope); });
                }
            }
            if (it.Virtual == null && it.IsDir)
                AddCmdDyn(cm, _h.IsPinned(it.Path) ? "unpin" : "pin", delegate { _h.TogglePin(it.Path); });

            List<FileItem> zipT = new List<FileItem>();
            for (int i = 0; i < moveT.Count; i++) if (moveT[i].Virtual == null) zipT.Add(moveT[i]);
            if (zipT.Count > 0)
            {
                string zt = zipT.Count > 1 ? ("压缩 " + zipT.Count + " 项为") : "压缩为";
                List<FileItem> zipCopy = new List<FileItem>(zipT);
                AddSubMenu(cm, zt, "\uE8B7", delegate { return MakeZipMenu(new List<FileItem>(zipCopy)); });
            }
            List<FileItem> convT = new List<FileItem>();
            for (int i = 0; i < moveT.Count; i++)
            {
                FileItem ci = moveT[i];
                if (ci.Virtual == null && !ci.IsDir && FileConverter.CanConvert(ci.Path)) convT.Add(ci);
            }
            if (convT.Count > 0)
            {
                List<FileItem> convCopy = new List<FileItem>(convT);
                AddSubMenu(cm, "转换为", "\uE8A5", delegate { return _h.MakeConvertMenu(new List<FileItem>(convCopy)); });
            }

            AddMenuRule(cm);
            if (_h.Tab != 2 && !virt)
            {
                AddMenuRule(cm);
                if (_h.Tab == 0)
                {
                    AddMenuItem(cm, "归到文件页（仅文件页显示）", delegate { _h.SetOverride(it.Path, "file"); });
                }
                else
                {
                    AddMenuItem(cm, "归到应用页（仅应用页显示）", delegate { _h.SetOverride(it.Path, "app"); });
                }
                string cur;
                if (_h.Settings.Overrides.TryGetValue(it.Path, out cur))
                {
                    AddMenuItem(cm, "恢复自动归类", delegate { _h.SetOverride(it.Path, null); });
                }
            }
            else if (_h.Tab == 2)
            {
                AddMenuItem(cm, "移回桌面", delegate { _h.MoveOne(it.Path, _h.DesktopPath); });
            }
            if (_h.Tab == 1 && it.Virtual == null && !it.IsDir)
            {
                // v104: 文件页手动归类（仅展示分组，不移动文件）
                string classPath = it.Path;
                AddSubMenu(cm, "归类为", "\uE8EC", delegate { return MakeClassMenu(classPath); });
            }
            ArmMenu(cm);
            return cm;
        }

    internal ContextMenu MakeZipMenu(List<FileItem> items)
        {
            ContextMenu cm = Ui.NewMenu();
            string[] fmts = new string[] { "zip", "rar", "7z" };
            string[] tips = new string[] { "ZIP（内置，最快）", "RAR（走 WinRAR）", "7Z（压缩率最高）" };
            for (int i = 0; i < fmts.Length; i++)
            {
                string f = fmts[i];
                string h = fmts[i].ToUpperInvariant();
                AddMenuItem(cm, h, delegate { _h.StartCompress(new List<FileItem>(items), f); });
            }
            ArmMenu(cm);
            return cm;
        }

    internal ContextMenu MakeCopyMenu(List<FileItem> items)
        {
            return MakeDestMenu(items, true);
        }

    internal ContextMenu MakeMoveMenu(List<FileItem> items)
        {
            return MakeDestMenu(items, false);
        }

        // v106: 移动到/复制到 直接打开可搜索、可钉住常用目录的面板，不再走三级菜单
    internal void OpenMovePickerFromMenu(List<FileItem> items, bool copyMode)
        {
            try
            {
                List<FileItem> picked = new List<FileItem>();
                for (int i = 0; i < items.Count; i++) if (items[i].Virtual == null) picked.Add(items[i]);
                if (picked.Count == 0) return;
                Log.Write("menu picker " + (copyMode ? "copy" : "move") + " n=" + picked.Count);
                _h.Dispatcher.BeginInvoke(new Action(delegate
                {
                    try { MovePickerWin.Open(_h.PickerHost, picked, copyMode); }
                    catch (Exception ex) { Log.Write("menu picker open fail " + ex.Message); _h.Toast("打开移动面板失败：" + ex.Message); }
                }), DispatcherPriority.ApplicationIdle);
            }
            catch (Exception ex) { Log.Swallow(ex); }
        }

        // v98：移动到 / 复制到 的目的地菜单（最近 → 桌面 → 收纳 → 浏览…）
    internal ContextMenu MakeDestMenu(List<FileItem> items, bool copyMode)
        {
            ContextMenu cm = Ui.NewMenu();
            Action<string, string> go = delegate (string dir, string label)
            {
                if (copyMode) _h.CopyItemsTo(items, dir, label);
                else _h.MoveItemsTo(items, dir, label);
                RememberDest(dir);
            };
            List<string> rec = new List<string>();
            try
            {
                if (_h.Settings.MoveRecent != null)
                {
                    for (int i = 0; i < _h.Settings.MoveRecent.Count && rec.Count < 3; i++)
                    {
                        string rp = _h.Settings.MoveRecent[i];
                        if (string.IsNullOrEmpty(rp) || !Directory.Exists(rp)) continue;
                        if (rec.Exists(delegate (string q) { return string.Equals(q, rp, StringComparison.OrdinalIgnoreCase); })) continue;
                        rec.Add(rp);
                    }
                }
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
            if (rec.Count > 0)
            {
                AddMenuGroup(cm, "最近");
                foreach (string rp in rec)
                {
                    string target = rp;
                    string label = System.IO.Path.GetFileName(target.TrimEnd('\\'));
                    if (string.IsNullOrEmpty(label)) label = target;
                    AddMenuItem(cm, label, delegate { go(target, label); }, "上次目标");
                }
                AddMenuRule(cm);
            }
            AddMenuGroup(cm, "桌面");
            AddMenuItem(cm, "桌面（根）", delegate { go(_h.DesktopPath, "桌面"); });
            List<string> deskDirs = new List<string>();
            try { deskDirs.AddRange(Directory.GetDirectories(_h.DesktopPath)); deskDirs.Sort(StringComparer.OrdinalIgnoreCase); }
            catch (Exception __ex) { Log.Swallow(__ex); }
            foreach (string dd in deskDirs)
            {
                string target = dd;
                string label = System.IO.Path.GetFileName(target);
                AddMenuItem(cm, label, delegate { go(target, label); });
            }
            AddMenuRule(cm);
            AddMenuGroup(cm, "收纳");
            AddMenuItem(cm, "全部收纳（根）", delegate { go(_h.Settings.ShelfPath, "全部收纳"); });
            List<string> dirs = new List<string>();
            try { dirs.AddRange(Directory.GetDirectories(_h.Settings.ShelfPath)); dirs.Sort(StringComparer.OrdinalIgnoreCase); }
            catch (Exception __ex) { Log.Swallow(__ex); }
            foreach (string d in dirs)
            {
                string target = d;
                string label = System.IO.Path.GetFileName(target);
                AddMenuItem(cm, label, delegate { go(target, label); });
            }
            AddMenuRule(cm);
            AddMenuItem(cm, copyMode ? "＋ 新建收纳盒并复制…" : "＋ 新建收纳盒并移入…", delegate
            {
                try
                {
                    string root = _h.Settings.ShelfPath;
                    Directory.CreateDirectory(root);
                    int idx = 1;
                    string full;
                    while (true)
                    {
                        full = System.IO.Path.Combine(root, "收纳盒 " + idx);
                        if (!Directory.Exists(full)) break;
                        idx++;
                    }
                    Directory.CreateDirectory(full);
                    go(full, "收纳盒 " + idx);
                }
                catch (Exception ex) { Log.Write("new shelf dest " + ex.Message); }
            });
            AddMenuItem(cm, "浏览…（资源管理器）", delegate
            {
                if (copyMode) _h.BrowseCopyTo(items);
                else _h.BrowseMoveTo(items);
            });
            ArmMenu(cm);
            return cm;
        }

        // v98：离线渲染菜单用（DESKDRAWER_MENUSHOT）
    internal ContextMenu BuildDestMenuForShot(List<FileItem> items, bool copyMode) { return MakeDestMenu(items, copyMode); }

        // v98j：离线渲染「文件右键菜单」用（DESKDRAWER_MENUSHOT_ITEM）
    internal ContextMenu BuildItemMenuForShot(FileItem it) { return MakeItemMenu(it); }

        // v98：组间细分隔线（比默认 Separator 细、左右留白一致）
    internal static void AddMenuRule(ContextMenu cm)
        {
            // v98i：连续两条分隔线只留一条，避免出现大片空白
            if (cm.Items.Count > 0)
            {
                MenuItem prev = cm.Items[cm.Items.Count - 1] as MenuItem;
                if (prev != null && prev.Name == "rule") return;
            }
            Border line = new Border();
            line.Height = 1;
            line.Margin = new Thickness(10, 0, 10, 0);
            line.Background = Ui.Br(LegacyHex.X3AFFFFFF);
            line.IsHitTestVisible = false;
            MenuItem it = new MenuItem();
            it.Header = line;
            it.Tag = " ";
            it.IsEnabled = false;
            it.Focusable = false;
            it.Name = "rule";
            string tpl = "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='MenuItem'>"
                + "<Border Background='" + LegacyHex.X3AFFFFFF + "' Height='1' Margin='10,0,10,0' VerticalAlignment='Center'/></ControlTemplate>";
            try { it.Template = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(tpl); }
            catch (Exception ex) { Log.Write("rule template fail " + ex.Message); }
            it.Height = 6;
            it.Margin = new Thickness(0, 2, 0, 2);
            cm.Items.Add(it);
        }

        // v98：菜单分组标题（不可点）
    internal static void AddMenuGroup(ContextMenu cm, string text)
        {
            TextBlock tb = Ui.Txt(text, Ui.FsLabel, UiTheme.Text3, FontWeights.SemiBold);
            tb.Margin = new Thickness(0, 0, 0, 0);
            Border b = new Border();
            b.Margin = new Thickness(-4, 4, 0, 1);
            b.IsHitTestVisible = false;
            b.Child = tb;
            // Tag=空格：占住模板 24px 图标列但不出字形，让组标题与本组条目文字左端对齐
            cm.Items.Add(new MenuItem { Header = b, Tag = " ", IsEnabled = false, Focusable = false });
        }

        // v98：目的地菜单里选了就记住（最多 6 条，供「最近」用）
    internal void RememberDest(string dest)
        {
            try
            {
                if (string.IsNullOrEmpty(dest)) return;
                List<string> r = _h.Settings.MoveRecent;
                if (r == null) { r = new List<string>(); _h.Settings.MoveRecent = r; }
                r.RemoveAll(delegate (string p) { return string.Equals(p, dest, StringComparison.OrdinalIgnoreCase); });
                r.Insert(0, dest);
                while (r.Count > 6) r.RemoveAt(r.Count - 1);
                _h.Settings.Save();
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
        }

    internal ContextMenu MakeMoveMenuOld(List<FileItem> items)
        {
            ContextMenu cm = Ui.NewMenu();
            AddMenuItem(cm, "桌面", delegate { _h.CopyItemsTo(items, _h.DesktopPath, "桌面"); });
            List<string> deskDirs = new List<string>();
            try
            {
                deskDirs.AddRange(Directory.GetDirectories(_h.DesktopPath));
                deskDirs.Sort(StringComparer.OrdinalIgnoreCase);
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
            foreach (string dd in deskDirs)
            {
                string target = dd;
                string label = System.IO.Path.GetFileName(target);
                AddMenuItem(cm, "桌面 · " + label, delegate { _h.CopyItemsTo(items, target, label); });
            }
            AddMenuRule(cm);
            AddMenuItem(cm, "全部收纳（收纳夹根）", delegate { _h.CopyItemsTo(items, _h.Settings.ShelfPath, "全部收纳"); });
            List<string> dirs = new List<string>();
            try
            {
                dirs.AddRange(Directory.GetDirectories(_h.Settings.ShelfPath));
                dirs.Sort(StringComparer.OrdinalIgnoreCase);
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
            if (dirs.Count > 0) cm.Items.Add(new Separator());
            foreach (string d in dirs)
            {
                string target = d;
                string label = System.IO.Path.GetFileName(target);
                AddMenuItem(cm, "收纳盒 " + label, delegate { _h.CopyItemsTo(items, target, "收纳盒 " + label); });
            }
            AddMenuRule(cm);
            AddMenuItem(cm, "新建收纳盒并复制…", delegate
            {
                try
                {
                    string root = _h.Settings.ShelfPath;
                    Directory.CreateDirectory(root);
                    int idx = 1;
                    string full;
                    while (true)
                    {
                        full = System.IO.Path.Combine(root, "收纳盒 " + idx);
                        if (!Directory.Exists(full)) break;
                        idx++;
                    }
                    Directory.CreateDirectory(full);
                    Log.Write("new shelf " + full);
                    _h.CopyItemsTo(items, full, "收纳盒 " + idx);
                }
                catch (Exception ex) { _h.ShowWarn("新建收纳盒", ex.Message); }
            });
            AddMenuItem(cm, "浏览…", delegate { _h.BrowseCopyTo(items); });
            ArmMenu(cm);
            return cm;
        }

    internal static string ColorName(string c)
        {
            switch (c.ToUpperInvariant())
            {
                case LegacyHex.XFF5C5C: return "红";
                case LegacyHex.XFF9F43: return "橙";
                case LegacyHex.XFFD93D: return "黄";
                case LegacyHex.X2ED573: return "绿";
                case LegacyHex.X4DA6FF: return "蓝";
                case LegacyHex.X7B61FF: return "紫";
                case LegacyHex.XFF6FB5: return "粉";
                case LegacyHex.X9AA7B8: return "灰";
            }
            return c;
        }

    internal ContextMenu MakeTagMenu(string path)
        {
            ContextMenu cm = Ui.NewMenu();
            TagInfo cur = Tags.Get(path);
            foreach (string c in Tags.Presets)
            {
                string cc = c;
                MenuItem mi = new MenuItem();
                StackPanel sp = new StackPanel();
                sp.Orientation = Orientation.Horizontal;
                System.Windows.Shapes.Ellipse dot = new System.Windows.Shapes.Ellipse();
                dot.Width = 9;
                dot.Height = 9;
                dot.Fill = Ui.Br(cc);
                dot.Margin = new Thickness(0, 0, 6, 0);
                dot.VerticalAlignment = VerticalAlignment.Center;
                sp.Children.Add(dot);
                sp.Children.Add(Ui.Txt(ColorName(cc), Ui.FsLabel, Ui.Br(LegacyHex.XD7E1F2), FontWeights.Normal));
                mi.Tag = (cur != null && cur.Color == cc) ? "\uE73E" : " ";
                mi.Header = sp;
                mi.Click += delegate { Tags.Set(path, cc, cur == null ? null : cur.Name); _h.GraceAfterMenu(); _h.Rebuild(); };
                cm.Items.Add(mi);
            }
            AddMenuRule(cm);
            AddMenuItem(cm, "自定义颜色…", delegate { PickTagColor(path); });
            AddMenuItem(cm, "起名…", delegate { SetTagName(path); });
            AddMenuItem(cm, "清除标签", delegate { Tags.Remove(path); _h.GraceAfterMenu(); _h.Rebuild(); });
            return cm;
        }

    internal void OpenTagMenuAtCursor(string path)
        {
            OpenFlyout(MakeTagMenu(path), _h.OwnerWindow.PointToScreen(Mouse.GetPosition(_h.OwnerWindow)));
        }

    internal void OpenShelfTagMenu(string dir)
        {
            OpenFlyout(MakeTagMenu(dir), _h.OwnerWindow.PointToScreen(Mouse.GetPosition(_h.OwnerWindow)));
        }

    internal void PickTagColor(string path)
        {
            using (WF.ColorDialog cd = new WF.ColorDialog())
            {
                cd.FullOpen = true;
                TagInfo cur = Tags.Get(path);
                if (cur != null)
                {
                    try { cd.Color = D.ColorTranslator.FromHtml(cur.Color); } catch (Exception __ex) { Log.Swallow(__ex); }
                }
                if (cd.ShowDialog() != WF.DialogResult.OK) return;
                string hex = "#" + cd.Color.R.ToString("X2") + cd.Color.G.ToString("X2") + cd.Color.B.ToString("X2");
                Tags.Set(path, hex, cur == null ? null : cur.Name);
                _h.Rebuild();
            }
        }

    internal void SetTagName(string path)
        {
            TagInfo cur = Tags.Get(path);
            string name = PromptBox.Show(_h.OwnerWindow, "标签名字（最多 " + Tags.NameMax + " 字）", cur == null ? "" : cur.Name);
            if (name == null) return;
            name = name.Trim();
            if (name.Length > Tags.NameMax) name = name.Substring(0, Tags.NameMax);
            if (cur == null)
            {
                if (name.Length == 0) return;
                Tags.Set(path, Tags.Presets[4], name);
            }
            else Tags.Set(path, cur.Color, name);
            _h.Rebuild();
        }

    internal ContextMenu CardMenu(FileItem it)
        {
            ContextMenu cm = MakeItemMenu(it);
            if (it.Virtual == null)
                AddMenuItem(cm, "标签颜色", delegate { OpenTagMenuAtCursor(it.Path); });
            return cm;
        }

    internal List<FileItem> SelectedItems()
        {
            List<FileItem> list = new List<FileItem>();
            foreach (string k in _h.Sel)
            {
                FileItem it = _h.FindItem(k);
                if (it != null && it.Virtual == null) list.Add(it);
            }
            list.Sort(delegate(FileItem a, FileItem b) { return string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase); });
            return list;
        }

    internal ContextMenu MakeMoveMenuLegacy(List<FileItem> items)
        {
            ContextMenu cm = Ui.NewMenu();
            AddMenuItem(cm, "桌面", delegate { _h.MoveItemsTo(items, _h.DesktopPath, "桌面"); });
            List<string> deskDirs = new List<string>();
            try
            {
                deskDirs.AddRange(Directory.GetDirectories(_h.DesktopPath));
                deskDirs.Sort(StringComparer.OrdinalIgnoreCase);
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
            foreach (string dd in deskDirs)
            {
                string target = dd;
                string label = System.IO.Path.GetFileName(target);
                AddMenuItem(cm, "桌面 · " + label, delegate { _h.MoveItemsTo(items, target, label); });
            }
            AddMenuRule(cm);
            AddMenuItem(cm, "全部收纳（收纳夹根）", delegate { _h.MoveItemsTo(items, _h.Settings.ShelfPath, "全部收纳"); });
            List<string> dirs = new List<string>();
            try
            {
                dirs.AddRange(Directory.GetDirectories(_h.Settings.ShelfPath));
                dirs.Sort(StringComparer.OrdinalIgnoreCase);
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
            if (dirs.Count > 0) cm.Items.Add(new Separator());
            foreach (string d in dirs)
            {
                string target = d;
                string label = System.IO.Path.GetFileName(target);
                AddMenuItem(cm, "收纳盒 " + label, delegate { _h.MoveItemsTo(items, target, "收纳盒 " + label); });
            }
            AddMenuRule(cm);
            AddMenuItem(cm, "新建收纳盒并移入…", delegate
            {
                try
                {
                    string root = _h.Settings.ShelfPath;
                    Directory.CreateDirectory(root);
                    int idx = 1;
                    string full;
                    while (true)
                    {
                        full = System.IO.Path.Combine(root, "收纳盒 " + idx);
                        if (!Directory.Exists(full)) break;
                        idx++;
                    }
                    Directory.CreateDirectory(full);
                    _h.MoveItemsTo(items, full, "收纳盒 " + idx);
                    _h.AskShelfName(full);
                }
                catch (Exception ex) { Log.Write("new shelf move " + ex.Message); }
            });
            AddMenuItem(cm, "浏览…", delegate { _h.BrowseMoveTo(items); });
            ArmMenu(cm);
            return cm;
        }

    // v96：按 id 取文案与键位，菜单文本只在 MenuSpec 里维护
    // v224-shortcuts: 可自定义的命令键位从设置读取；其余命令沿用 MenuSpec 静态表
    internal string DynKey(string id)
    {
        Settings s = _h.Settings;
        if (id == KeyMap.Cut) return KeyMap.Display(s != null ? s.GetShortcut(KeyMap.Cut) : KeyMap.DefaultOf(KeyMap.Cut));
        if (id == KeyMap.Copy) return KeyMap.Display(s != null ? s.GetShortcut(KeyMap.Copy) : KeyMap.DefaultOf(KeyMap.Copy));
        if (id == KeyMap.Paste) return KeyMap.Display(s != null ? s.GetShortcut(KeyMap.Paste) : KeyMap.DefaultOf(KeyMap.Paste));
        if (id == KeyMap.Rename) return KeyMap.Display(s != null ? s.GetShortcut(KeyMap.Rename) : KeyMap.DefaultOf(KeyMap.Rename));
        if (id == KeyMap.Delete) return KeyMap.Display(s != null ? s.GetShortcut(KeyMap.Delete) : KeyMap.DefaultOf(KeyMap.Delete));
        if (id == KeyMap.SelectAll) return KeyMap.Display(s != null ? s.GetShortcut(KeyMap.SelectAll) : KeyMap.DefaultOf(KeyMap.SelectAll));
        if (id == KeyMap.Undo) return KeyMap.Display(s != null ? s.GetShortcut(KeyMap.Undo) : KeyMap.DefaultOf(KeyMap.Undo));
        return MenuSpec.Get(id).Key;
    }

    void AddCmdDyn(ContextMenu cm, string id, Action act)
    {
        MenuCmd c = MenuSpec.Get(id);
        AddMenuItem(cm, c.Text, act, DynKey(id));
    }

    internal static void AddCmd(ContextMenu cm, string id, Action act)
    {
        MenuCmd c = MenuSpec.Get(id);
        AddMenuItem(cm, c.Text, act, c.Key);
    }

    internal static void AddMenuItem(ContextMenu cm, string text, Action act)
        {
            AddMenuItem(cm, text, act, null);
        }

    internal static void AddMenuItem(ContextMenu cm, string text, Action act, string key)
        {
            MenuItem mi = new MenuItem();
            if (string.IsNullOrEmpty(key))
            {
                mi.Header = text;
            }
            else
            {
                DockPanel dp = new DockPanel();
                TextBlock k = Ui.Txt(key, Ui.FsCaption, UiTheme.Text3, FontWeights.Normal);
                k.VerticalAlignment = VerticalAlignment.Center;
                k.Margin = new Thickness(20, 0, 0, 0);
                DockPanel.SetDock(k, Dock.Right);
                dp.Children.Add(k);
                TextBlock t = Ui.Txt(text, Ui.FsLabel, UiTheme.Text1, FontWeights.Normal);
                t.VerticalAlignment = VerticalAlignment.Center;
                dp.Children.Add(t);
                mi.Header = dp;
            }
            mi.Tag = Ui.MenuIconCode(text);
            mi.Click += delegate { act(); };
            cm.Items.Add(mi);
        }

    internal static void AddMenuIcon(ContextMenu cm, string text, string code, Action act)
        {
            AddMenuItem(cm, text, act);
            if (cm.Items.Count == 0) return;
            MenuItem mi = cm.Items[cm.Items.Count - 1] as MenuItem;
            if (mi != null && !string.IsNullOrEmpty(code)) mi.Tag = code;
        }

    internal static void AddMenuCheck(ContextMenu cm, string text, bool on, Action act)
        {
            AddMenuIconCheck(cm, text, null, on, act);
        }

    internal static void AddMenuIconCheck(ContextMenu cm, string text, string code, bool on, Action act)
        {
            AddMenuItem(cm, text, act);
            if (cm.Items.Count == 0) return;
            MenuItem mi = cm.Items[cm.Items.Count - 1] as MenuItem;
            if (mi == null) return;
            if (on) mi.Tag = "\uE73E";
            else if (!string.IsNullOrEmpty(code)) mi.Tag = code;
        }

    internal void AddSubMenu(ContextMenu cm, string text, string glyph, Func<ContextMenu> make)
        {
            MenuItem mi = new MenuItem();
            mi.Header = text;
            mi.Tag = glyph;
            try
            {
                ContextMenu sub = make();
                while (sub.Items.Count > 0)
                {
                    object it = sub.Items[0];
                    sub.Items.RemoveAt(0);
                    mi.Items.Add(it);
                }
            }
            catch (Exception ex) { Log.Write("submenu build " + ex.Message); }
            // v107: hover/open is driven by MenuConeGuard (attached to the root menu by ArmMenu).
            mi.Click += delegate { try { mi.IsSubmenuOpen = true; } catch (Exception __ex) { Log.Swallow(__ex); } };
            cm.Items.Add(mi);
        }

    internal static bool IsOpenMenu(ContextMenu cm)
        {
            try { return cm != null && cm.IsOpen; } catch { return false; }
        }

        // v104: 「归类为」子菜单（✓ 标出当前生效的组；「自动识别」= 清掉手动覆盖）
    internal ContextMenu MakeClassMenu(string path)
        {
            ContextMenu cm = Ui.NewMenu();
            string cur = null;
            if (_h.Settings != null && _h.Settings.ClassOv != null) _h.Settings.ClassOv.TryGetValue(path, out cur);
            AddMenuCheck(cm, "自动识别", cur == null, delegate { SetClassOverride(path, null); });
            for (int i = 0; i < Classify.MenuClasses.Length; i++)
            {
                string cls = Classify.MenuClasses[i];
                string c = cls;
                AddMenuCheck(cm, c, cur == cls, delegate { SetClassOverride(path, c); });
            }
            return cm;
        }

    internal void SetClassOverride(string path, string cls)
        {
            if (path == null) return;
            Log.Write("classov " + (cls ?? "auto") + " | " + path);
            if (cls == null) _h.Settings.ClassOv.Remove(path);
            else _h.Settings.ClassOv[path] = cls;
            _h.Settings.Save();
            _h.LastSig = null;
            _h.GraceAfterMenu();
            _h.Refresh();
        }

    internal void OpenChildMenu(ContextMenu parent, MenuItem mi, Func<ContextMenu> make)
        {
            try
            {
                if (_h.FlyoutMenu != null && ReferenceEquals(_h.FlyoutItem, mi) && _h.FlyoutMenu.IsOpen) return;
                if (ReferenceEquals(_h.LastHoverItem, mi) && Environment.TickCount - _h.LastHoverAt < 600) return;
                _h.LastHoverItem = mi;
                _h.LastHoverAt = Environment.TickCount;
                try { if (parent != null) parent.StaysOpen = true; } catch (Exception __ex) { Log.Swallow(__ex); }
                Point sc;
                try { sc = mi.PointToScreen(new Point(mi.ActualWidth + 2, 0)); }
                catch
                {
                    try { sc = parent.PointToScreen(new Point(parent.ActualWidth + 2, 0)); }
                    catch { sc = new Point(System.Windows.Forms.Cursor.Position.X, System.Windows.Forms.Cursor.Position.Y); }
                }
                _h.FlyoutOwner = parent;
                _h.FlyoutItem = mi;
                OpenFlyout(make(), sc);
            }
            catch (Exception ex) { Log.Write("submenu " + ex.Message); }
        }

    internal bool PassFilter(FileItem it)
        {
            if (_h.Tab == 0) return true;
            return PassFilterCore(it);
        }

    internal bool PassFilterCore(FileItem it)
        {
            if (!string.IsNullOrEmpty(_h.TagFilter))
            {
                if (it == null || it.Virtual != null) return false;
                if (!Tags.HasName(it.Path, _h.TagFilter)) return false;
            }
            if (_h.Filter == FilterKind.All) return true;
            if (it == null || it.Virtual != null) return false;
            if (it.IsDir) return _h.Filter == FilterKind.Folder;
            if (_h.Filter == FilterKind.Folder) return false;
            string e = "";
            try { e = System.IO.Path.GetExtension(it.Path).TrimStart('.').ToLowerInvariant(); } catch (Exception __ex) { Log.Swallow(__ex); }
            switch (_h.Filter)
            {
                case FilterKind.Doc: return ExtIn(e, "doc,docx,dot,dotx,xls,xlsx,xlsm,csv,ppt,pptx,pps,ppsx,pdf,txt,md,rtf,odt,ods,odp,epub");
                case FilterKind.Image: return ExtIn(e, "jpg,jpeg,png,gif,bmp,webp,tif,tiff,ico,svg,heic,raw");
                case FilterKind.Video: return ExtIn(e, "mp4,mkv,mov,avi,webm,wmv,m4v,flv,ts,mpg,mpeg,rmvb");
                case FilterKind.Archive: return ExtIn(e, "zip,rar,7z,tar,gz,tgz,bz2,xz,cab,iso,wim,jar");
            }
            return true;
        }

    internal static bool ExtIn(string ext, string csv)
        {
            if (string.IsNullOrEmpty(ext) || string.IsNullOrEmpty(csv)) return false;
            string[] arr = csv.Split(',');
            for (int i = 0; i < arr.Length; i++)
                if (string.Equals(arr[i], ext, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

    internal static bool IsNewItem(FileItem it)
        {
            if (it == null || it.Virtual != null || string.IsNullOrEmpty(it.Path)) return false;
            // v105b: 目录不再打新点；文件窗口收紧到 4 小时（上一版 8 小时仍满屏绿点）
            if (it.IsDir) return false;
            try
            {
                DateTime t = DateTime.MinValue;
                if (it.MetaLoaded)
                {
                    t = it.Modified;
                }
                else
                {
                    if (!File.Exists(it.Path)) return false;
                    t = File.GetLastWriteTime(it.Path);
                }
                if (t == DateTime.MinValue) return false;
                double h = (DateTime.Now - t).TotalHours;
                return h >= 0 && h < 4;
            }
            catch { return false; }
        }
}
