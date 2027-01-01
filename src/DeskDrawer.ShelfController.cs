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

// v167: Part.Shelf.cs 688 行的收纳盒/收纳拼条逻辑整体搬到 L4 ShelfController；只经窄接口 IShelfHost 访问壳。
// 行为与拆分前逐行等价（含收纳盒 chip、拖放、容量统计、移动确认条、底部确认条）。
sealed class ShelfController
{
    readonly IShelfHost _h;
    readonly List<RespChip> _respChips = new List<RespChip>();
    readonly Dictionary<string, System.Windows.Documents.Run> _compactSizeRuns = new Dictionary<string, System.Windows.Documents.Run>(StringComparer.OrdinalIgnoreCase);
    Grid _respRow;
    bool _respCompact;
    bool _respFitScheduled;
    bool _respOverflow;

    internal ShelfController(IShelfHost h) { _h = h; }

    internal string ShelfViewKey()
        {
            string dir = _h.ShelfDir;
            if (string.IsNullOrEmpty(dir) && _h.ShelfSettings != null) dir = _h.ShelfSettings.ShelfPath;
            return Settings.ShelfKeyOf(dir);
        }

    internal static bool IsAppItem(FileItem it)
        {
            return PathUtil.IsAppItem(it);
        }

    // 搜索框有焦点或已经输入文字时不自动收起（用户口径：搜索时不收）
    internal bool SearchBusy()
        {
            if (_h.ShelfSearch == null) return false;
            try
            {
                // 开盘会自动聚焦搜索框；若把"有焦点"也算忙，抽屉就永远收不起来。
                // 所以只把"已经打了字"当成正在搜索（v20 实测调整）。
                return !string.IsNullOrEmpty(_h.ShelfSearch.Text);
            }
            catch { return false; }
        }

    internal string CurrentDir()
        {
            if (_h.ShelfTab == 2) return _h.ShelfDir == null ? _h.ShelfSettings.ShelfPath : _h.ShelfDir;
            return PathUtil.DesktopPath;
        }

    internal void GoUpShelf()
        {
            string root = _h.ShelfSettings.ShelfPath;
            if (_h.ShelfDir == null || string.Equals(_h.ShelfDir, root, StringComparison.OrdinalIgnoreCase)) return;
            DirectoryInfo p = Directory.GetParent(_h.ShelfDir);
            _h.ShelfDir = (p == null || !p.FullName.StartsWith(root, StringComparison.OrdinalIgnoreCase)) ? root : p.FullName;
            _h.RefreshShelf();
        }

    internal MenuItem MakeSubItem(string text, string dir, string kind)
        {
            MenuItem mi = new MenuItem();
            mi.Header = text;
            string d = dir;
            string k = kind;
            mi.Click += delegate { CreateNewAndRename(d, k); };
            return mi;
        }

    internal void CreateNewAndRename(string dir, string kind)
        {
            string p = CreateNew(dir, kind);
            if (p == null) { _h.RefreshShelf(); return; }
            _h.PendingRenamePath = p;
            _h.RefreshShelf();
        }

    internal string CreateNew(string dir, string kind)
        {
            try
            {
                Directory.CreateDirectory(dir);
                bool folder = kind == "dir";
                string baseName;
                string ext = "";
                switch (kind)
                {
                    case "dir": baseName = "新建文件夹"; break;
                    case "docx": baseName = "新建 Word 文档"; ext = ".docx"; break;
                    case "xlsx": baseName = "新建 Excel 表格"; ext = ".xlsx"; break;
                    case "pptx": baseName = "新建 PPT 演示文稿"; ext = ".pptx"; break;
                    default: baseName = "新建文本文档"; ext = ".txt"; break;
                }
                string name = baseName + ext;
                string full = System.IO.Path.Combine(dir, name);
                int i = 2;
                while (File.Exists(full) || Directory.Exists(full))
                {
                    name = baseName + " (" + i + ")" + ext;
                    full = System.IO.Path.Combine(dir, name);
                    i++;
                }
                if (folder) Directory.CreateDirectory(full);
                else Docs.Create(full, ext.TrimStart('.'));
                Log.Write("new " + (folder ? "dir " : "file ") + full);
                return full;
            }
            catch (Exception ex)
            {
                Log.Write("new " + ex.Message);
                return null;
            }
        }

    // —— 收纳盒（= ShelfPath 下的子目录，至少保留一个）——
    internal List<string> ShelfOrderList()
        {
            List<string> r = new List<string>();
            string s = _h.ShelfSettings.ShelfOrder;
            if (!string.IsNullOrEmpty(s))
                foreach (string x in s.Split(','))
                    if (x.Trim().Length > 0) r.Add(x.Trim());
            return r;
        }

    internal List<string> ShelfPinList()
        {
            List<string> r = new List<string>();
            string s = _h.ShelfSettings.ShelfPins;
            if (!string.IsNullOrEmpty(s))
                foreach (string x in s.Split(','))
                    if (x.Trim().Length > 0) r.Add(x.Trim());
            return r;
        }

    internal bool ShelfPinned(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            foreach (string x in ShelfPinList())
                if (string.Equals(x, name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

    internal void SetShelfPinned(string dir, bool on)
        {
            string name = System.IO.Path.GetFileName(dir);
            if (string.IsNullOrEmpty(name)) return;
            List<string> pins = ShelfPinList();
            pins.RemoveAll(delegate(string x) { return string.Equals(x, name, StringComparison.OrdinalIgnoreCase); });
            if (on) pins.Insert(0, name);
            _h.ShelfSettings.ShelfPins = string.Join(",", pins.ToArray());
            _h.ShelfSettings.Save();
            Log.Write("shelf pin " + name + "=" + on);
            _h.GraceAfterMenu();
            RebuildShelfBar();
        }

    internal void MoveShelfOrder(string name, int delta)
        {
            if (string.IsNullOrEmpty(name)) return;
            List<string> names = new List<string>();
            try
            {
                foreach (string d in Directory.GetDirectories(_h.ShelfSettings.ShelfPath))
                    names.Add(System.IO.Path.GetFileName(d));
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
            names.Sort(StringComparer.OrdinalIgnoreCase);
            List<string> cur = new List<string>();
            foreach (string x in ShelfOrderList())
                foreach (string n in names)
                    if (string.Equals(x, n, StringComparison.OrdinalIgnoreCase) && !cur.Contains(n)) cur.Add(n);
            foreach (string n in names) if (!cur.Contains(n)) cur.Add(n);
            int i = cur.FindIndex(delegate(string x) { return string.Equals(x, name, StringComparison.OrdinalIgnoreCase); });
            if (i < 0) return;
            int j = i + delta;
            if (j < 0 || j >= cur.Count) return;
            string t = cur[i]; cur[i] = cur[j]; cur[j] = t;
            _h.ShelfSettings.ShelfOrder = string.Join(",", cur.ToArray());
            _h.ShelfSettings.Save();
            Log.Write("shelf order " + name + " " + delta);
            _h.GraceAfterMenu();
            RebuildShelfBar();
        }

    internal void StartShelfSize(string dir)
        {
            if (string.IsNullOrEmpty(dir)) return;
            Log.Write("shelf size start " + dir);
            _h.GraceAfterMenu();
            SetShelfSizeText(dir, "  统计中…");
            Thread t = new Thread(delegate()
            {
                System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
                long bytes = 0; int items = 0;
                WalkShelf(dir, ref bytes, ref items);
                sw.Stop();
                _h.InvokeShelfUi(new Action(delegate
                {
                    _h.ShelfSizes[dir] = new long[] { bytes, items };
                    SetShelfSizeText(dir, "  " + FmtShelfSize(bytes) + " · " + items + " 项");
                    Border chip;
                    string tt = null;
                    if (_h.ShelfChips.TryGetValue(dir, out chip) && chip != null) tt = chip.ToolTip as string;
                    if (chip != null && tt != null)
                        chip.ToolTip = tt + "\n" + FmtShelfSize(bytes) + " · " + items + " 项";
                    Log.Write("shelf size " + dir + " bytes=" + bytes + " items=" + items + " ms=" + sw.ElapsedMilliseconds);
                }));
            });
            t.IsBackground = true;
            t.Start();
        }

    internal void SetShelfSizeText(string dir, string text)
        {
            System.Windows.Documents.Run r;
            if (_h.ShelfSizeRuns.TryGetValue(dir, out r) && r != null) r.Text = text;
            if (_compactSizeRuns.TryGetValue(dir, out r) && r != null) r.Text = text;
        }

    internal void WalkShelf(string dir, ref long bytes, ref int items)
        {
            try
            {
                foreach (string f in Directory.GetFiles(dir))
                {
                    try { bytes += new FileInfo(f).Length; items++; } catch (Exception __ex) { Log.Swallow(__ex); }
                }
                foreach (string d in Directory.GetDirectories(dir))
                {
                    items++;
                    WalkShelf(d, ref bytes, ref items);
                }
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
        }

    internal string FmtShelfSize(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            double v = bytes;
            string[] units = new string[] { "KB", "MB", "GB", "TB" };
            int i = -1;
            while (v >= 1024 && i < units.Length - 1) { v /= 1024; i++; }
            return v.ToString("0.#", CultureInfo.InvariantCulture) + " " + units[i];
        }

    internal void RebuildShelfBar()
        {
            if (_h.ShelfBar == null || _h.ShelfFixed == null) return;
            bool wasCompact = _respCompact;
            _h.ShelfFixed.Children.Clear();
            _h.ShelfBar.Children.Clear();
            if (_h.ShelfTail != null) _h.ShelfTail.Children.Clear();

            _respChips.Clear();
            _compactSizeRuns.Clear();
            _h.ShelfChips.Clear();
            _h.ShelfSizeRuns.Clear();
            string root = _h.ShelfSettings.ShelfPath;
            List<string> dirs = new List<string>();
            try
            {
                Directory.CreateDirectory(root);
                dirs.AddRange(Directory.GetDirectories(root));
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
            List<string> order = ShelfOrderList();
            List<string> pins = ShelfPinList();
            dirs.Sort(delegate(string a, string b)
            {
                string na = System.IO.Path.GetFileName(a);
                string nb = System.IO.Path.GetFileName(b);
                int pa = pins.FindIndex(delegate(string x) { return string.Equals(x, na, StringComparison.OrdinalIgnoreCase); });
                int pb = pins.FindIndex(delegate(string x) { return string.Equals(x, nb, StringComparison.OrdinalIgnoreCase); });
                if ((pa >= 0) != (pb >= 0)) return pa >= 0 ? -1 : 1;
                if (pa >= 0) return pa.CompareTo(pb);
                int oa = order.FindIndex(delegate(string x) { return string.Equals(x, na, StringComparison.OrdinalIgnoreCase); });
                int ob = order.FindIndex(delegate(string x) { return string.Equals(x, nb, StringComparison.OrdinalIgnoreCase); });
                if ((oa >= 0) != (ob >= 0)) return oa >= 0 ? -1 : 1;
                if (oa >= 0) return oa.CompareTo(ob);
                return StringComparer.OrdinalIgnoreCase.Compare(na, nb);
            });

            // 左边固定两个：全部收纳（收纳夹根）、桌面
            _h.ShelfFixed.Children.Add(ShelfChip("全部收纳", root, true));
            _h.ShelfFixed.Children.Add(ShelfChip("桌面", _h.DesktopMark, false));
            // 中间：所有收纳盒（置顶优先 -> 保存顺序 -> 字母序；很多时自动横向滚动）
            foreach (string d in dirs)
            {
                string nm = System.IO.Path.GetFileName(d);
                bool pin = ShelfPinned(nm);
                _h.ShelfBar.Children.Add(ShelfChip((pin ? "\uE718 " : "") + nm, d, true));
            }
            // 右边固定：新建（永远挤不掉）
            if (_h.ShelfTail != null) _h.ShelfTail.Children.Add(ShelfChip("＋ 新建收纳盒", null, false));
            foreach (RespChip rc in _respChips) rc.SetCompact(wasCompact);
            HookShelfRespRow();
            ScheduleShelfRespFit();
            ScrollActiveShelfChipIntoView(0);
        }

    void HookShelfRespRow()
        {
            Grid row = _h.ShelfFixed == null ? null : _h.ShelfFixed.Parent as Grid;
            if (ReferenceEquals(row, _respRow)) return;
            if (_respRow != null)
            {
                _respRow.SizeChanged -= RespShelfRowSizeChanged;
                _respRow.PreviewMouseWheel -= RespShelfRowPreviewWheel;
            }
            _respRow = row;
            if (_respRow != null)
            {
                _respRow.SizeChanged += RespShelfRowSizeChanged;
                _respRow.PreviewMouseWheel += RespShelfRowPreviewWheel;
            }
        }

    void RespShelfRowPreviewWheel(object sender, MouseWheelEventArgs e)
        {
            RespChip.HandleHorizontalWheel(_h.ShelfScroll, e, "resp wheel shelf");
        }

    void RespShelfRowSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (Math.Abs(e.NewSize.Width - e.PreviousSize.Width) > 0.01) ScheduleShelfRespFit();
        }

    void ScheduleShelfRespFit()
        {
            if (_respFitScheduled) return;
            _respFitScheduled = true;
            Action act = delegate { _respFitScheduled = false; HookShelfRespRow(); ApplyShelfRespFit(); };
            if (_h.ShelfFixed != null && _h.ShelfFixed.Dispatcher != null)
                _h.ShelfFixed.Dispatcher.BeginInvoke(act, DispatcherPriority.ApplicationIdle);
            else _h.InvokeShelfUiLoaded(act);
        }

    double RespChipFootprint(StackPanel panel, bool compact)
        {
            double w = 0;
            if (panel == null) return 0;
            foreach (UIElement u in panel.Children)
            {
                RespChip rc = u as RespChip;
                if (rc == null) continue;
                w += compact ? rc.CompactWidth : rc.FullWidth;
            }
            return w;
        }

    void ApplyShelfRespFit()
        {
            if (_respRow == null) return;
            double avail = _respRow.ActualWidth;
            if (avail <= 1.0) return;
            double total = 0;
            foreach (RespChip c in _respChips) total += c.FullWidth;
            bool compact = RespChip.ForceCompact || RespChip.NeedsCompact(total, avail);
            bool changed = compact != _respCompact;
            if (changed)
            {
                _respCompact = compact;
                foreach (RespChip c in _respChips) c.SetCompact(compact);
            }
            // v242b: 收纳条固定左（全部收纳/桌面）与固定右（新建）不参与滚动，只滚中间盒子；
            // 紧凑态下中间仍放不下才显示横向滚动条（shelfScroll 左右各 7 DIP margin）。
            double fixedW = RespChipFootprint(_h.ShelfFixed, compact);
            double tailW = RespChipFootprint(_h.ShelfTail, compact);
            double midW = RespChipFootprint(_h.ShelfBar, compact);
            double midAvail = avail - fixedW - tailW - 14.0;
            bool overflow = RespChip.NeedsScroll(compact, midW, midAvail);
            if (_h.ShelfScroll != null)
            {
                // v274-scrollfx: 横向滚动条由 ScrollFx 覆盖绘制（不占布局），原生条恒隐藏
                if (_h.ShelfScroll.HorizontalScrollBarVisibility != System.Windows.Controls.ScrollBarVisibility.Hidden) _h.ShelfScroll.HorizontalScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility.Hidden;
            }
            if (changed || overflow != _respOverflow)
            {
                _respOverflow = overflow;
                Log.Write("resp chips shelf compact=" + (compact ? "1" : "0") + " total=" + ((int)Math.Round(total)) + " avail=" + ((int)Math.Round(avail)) + " cov=" + (overflow ? "1" : "0") + " ctot=" + ((int)Math.Round(midW)) + " mavail=" + ((int)Math.Round(midAvail)) + " n=" + _respChips.Count);
            }
            if (changed)
            {
                if (_h.ShelfFixed != null && _h.ShelfFixed.Dispatcher != null)
                    _h.ShelfFixed.Dispatcher.BeginInvoke(new Action(delegate { ScrollActiveShelfChipIntoView(0); }), DispatcherPriority.Loaded);
                else _h.InvokeShelfUiLoaded(new Action(delegate { ScrollActiveShelfChipIntoView(0); }));
            }
        }

    // v105a: 当前收纳盒的 chip 被挤出可视区时，把它滚回视野中央（收纳条首尾不裁切）
    internal void ScrollActiveShelfChipIntoView(int tries)
        {
            if (_h.ShelfScroll == null) return;
            try
            {
                Border chip = null;
                string key = "";
                if (_h.ShelfTab == 2 && !string.IsNullOrEmpty(_h.ShelfDir))
                {
                    if (_h.ShelfChips.TryGetValue(_h.ShelfDir, out chip)) key = _h.ShelfDir;
                }
                if (chip == null)
                {
                    _h.ShelfScroll.ScrollToHorizontalOffset(0);
                    return;
                }
                double vp = _h.ShelfScroll.ViewportWidth;
                if (vp <= 1 || double.IsNaN(vp))
                {
                    if (tries < 4)
                        _h.InvokeShelfUiLoaded(new Action(delegate { ScrollActiveShelfChipIntoView(tries + 1); }));
                    return;
                }
                Point p = chip.TranslatePoint(new Point(0, 0), _h.ShelfBar);
                double chipW = chip.ActualWidth;
                double extent = _h.ShelfBar.ActualWidth;
                double max = Math.Max(0, extent - vp);
                double want = p.X - (vp - chipW) / 2.0;
                want = Math.Max(0, Math.Min(max, want));
                if (Math.Abs(_h.ShelfScroll.HorizontalOffset - want) > 0.5)
                {
                    _h.ShelfScroll.ScrollToHorizontalOffset(want);
                    Log.Write("shelf scroll to active " + key + " off=" + (int)want + " max=" + (int)max);
                }
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
        }

    internal Border ShelfChip(string label, string dir, bool real)
        {
            RespChip chip = new RespChip();
            chip.CornerRadius = new CornerRadius(RespChip.PillRadius);
            bool isDesk = dir != null && dir == _h.DesktopMark;
            bool isRoot = dir != null && !isDesk && string.Equals(dir, _h.ShelfSettings.ShelfPath, StringComparison.OrdinalIgnoreCase);
            bool active = isDesk
                ? _h.ShelfTab != 2
                : (dir != null && _h.ShelfTab == 2 && string.Equals(_h.ShelfDir, dir, StringComparison.OrdinalIgnoreCase));
            chip.BorderThickness = new Thickness(1);
            chip.Padding = new Thickness(11, 5, 11, 5);
            chip.Margin = new Thickness(0, 0, 4, 0);
            chip.Cursor = Cursors.Hand;
            bool pinned = label != null && label.StartsWith("\uE718 ");
            string labelText = pinned ? label.Substring(2) : label;
            TagInfo chipTag = real ? Tags.Get(dir) : null;
            bool hasTagColor = chipTag != null && !string.IsNullOrEmpty(chipTag.Color);
            string cachedSize = "";
            if (real && dir != null && dir != _h.DesktopMark && _h.ShelfSizes.ContainsKey(dir))
            {
                long[] __s = _h.ShelfSizes[dir];
                cachedSize = "  " + FmtShelfSize(__s[0]) + " · " + __s[1] + " 项";
            }

            // v244: full / compact 都是统一胶囊：色点（标签色优先，无标签按主题 category 稳定取色）+ 名字（+容量）；
            // compact 收起余部，悬停展开余名与容量。
            Brush chipDotBrush;
            if (hasTagColor) chipDotBrush = Ui.Br(chipTag.Color);
            else if (isDesk) chipDotBrush = RespChip.CategoryDot("desktop", "folder");
            else if (isRoot || string.IsNullOrEmpty(dir)) chipDotBrush = UiTheme.Accent;
            else chipDotBrush = RespChip.CategoryDot(dir ?? labelText, null);
            StackPanel full = new StackPanel();
            full.Orientation = Orientation.Horizontal;
            full.VerticalAlignment = VerticalAlignment.Center;
            if (pinned)
            {
                TextBlock pinGlyph = Ui.Md("\uE718", 10, active ? UiTheme.AccentText : UiTheme.Text2);
                pinGlyph.Margin = new Thickness(0, 0, 4, 0);
                pinGlyph.VerticalAlignment = VerticalAlignment.Center;
                full.Children.Add(pinGlyph);
            }
            full.Children.Add(RespChip.MakeDot(chipDotBrush, 5));
            TextBlock chipLbl = Ui.Txt(labelText, Ui.FsLabel, active ? UiTheme.AccentText : UiTheme.Text2, FontWeights.SemiBold);
            chipLbl.VerticalAlignment = VerticalAlignment.Center;
            System.Windows.Documents.Run __sz = new System.Windows.Documents.Run(cachedSize);
            __sz.FontSize = Ui.FsCaption;
            __sz.Foreground = active ? UiTheme.AccentText : UiTheme.Text3;
            chipLbl.Inlines.Add(__sz);
            full.Children.Add(chipLbl);

            StackPanel compact = new StackPanel();
            compact.Orientation = Orientation.Horizontal;
            compact.VerticalAlignment = VerticalAlignment.Center;
            if (pinned)
            {
                TextBlock pinGlyph2 = Ui.Md("\uE718", 10, active ? UiTheme.AccentText : UiTheme.Text2);
                pinGlyph2.Margin = new Thickness(0, 0, 3, 0);
                pinGlyph2.VerticalAlignment = VerticalAlignment.Center;
                compact.Children.Add(pinGlyph2);
            }
            compact.Children.Add(RespChip.MakeDot(chipDotBrush, 3));
            string firstChar, restText;
            RespChip.SplitLabel(labelText ?? "", out firstChar, out restText);
            TextBlock firstLbl = Ui.Txt(firstChar, Ui.FsLabel, active ? UiTheme.AccentText : UiTheme.Text2, FontWeights.SemiBold);
            firstLbl.VerticalAlignment = VerticalAlignment.Center;
            compact.Children.Add(firstLbl);
            TextBlock restLbl = Ui.Txt(restText, Ui.FsLabel, active ? UiTheme.AccentText : UiTheme.Text2, FontWeights.SemiBold);
            restLbl.VerticalAlignment = VerticalAlignment.Center;
            restLbl.Margin = new Thickness(0);
            System.Windows.Documents.Run __csz = new System.Windows.Documents.Run(cachedSize);
            __csz.FontSize = Ui.FsCaption;
            __csz.Foreground = active ? UiTheme.AccentText : UiTheme.Text3;
            restLbl.Inlines.Add(__csz);
            Border slot = new Border();
            slot.ClipToBounds = true;
            slot.Width = 0;
            slot.VerticalAlignment = VerticalAlignment.Center;
            slot.Child = restLbl;
            compact.Children.Add(slot);

            chip.Init(full, compact, slot, labelText ?? "", new Thickness(4, 5, 4, 5), new Thickness(0, 0, 3, 0));
            chip.SetGlassActive(active);
            _respChips.Add(chip);
            if (real && dir != null && dir != _h.DesktopMark)
            {
                _h.ShelfChips[dir] = chip;
                _h.ShelfSizeRuns[dir] = __sz;
                _compactSizeRuns[dir] = __csz;
            }
            chip.ToolTip = dir == null
                ? "新建一个收纳盒（可命名）"
                : (isDesk
                    ? "点：回到桌面（应用 / 文件页）；把卡片拖到这里 = 移回桌面"
                    : (isRoot
                        ? "点：回到全部收纳；把卡片拖到这里 = 放进收纳夹根目录"
                        : "点：进入这个收纳盒（再点一次退出）；把卡片拖到这里 = 放进这个盒子"));

            string d = dir;
            chip.MouseLeftButtonUp += delegate
            {
                if (d == null) { CreateShelf(); return; }
                if (d == _h.DesktopMark) { _h.SetTab(0); return; }
                bool sameChip = _h.ShelfTab == 2 &&
                                string.Equals(_h.ShelfDir, d, StringComparison.OrdinalIgnoreCase);
                _h.ShelfTab = 2;
                _h.SetTab(2);
                _h.ShelfDir = sameChip ? _h.ShelfSettings.ShelfPath : d;
                _h.RefreshShelf();
            };

            if (real)
            {
                // 右键：按下就先重建菜单，避免「第一次弹出上一个对象的菜单」
                chip.PreviewMouseRightButtonDown += delegate { chip.ContextMenu = _h.MakeShelfMenu(d); };
                chip.ContextMenuOpening += delegate { chip.ContextMenu = _h.MakeShelfMenu(d); };
                chip.MouseRightButtonUp += delegate(object s1, MouseButtonEventArgs e1)
                {
                    e1.Handled = true;
                    if (chip.ContextMenu != null && chip.ContextMenu.IsOpen) return;
                    ContextMenu m2 = _h.MakeShelfMenu(d);
                    m2.PlacementTarget = chip;
                    m2.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
                    m2.IsOpen = true;
                };
            }

            if (real || isDesk)
            {
                chip.AllowDrop = true;
                chip.DragOver += delegate(object s, System.Windows.DragEventArgs e)
                {
                    if (e.Data.GetDataPresent(_h.DragKeysFormat) || e.Data.GetDataPresent(DataFormats.FileDrop) || _h.HasVirtualFiles(e.Data))
                    {
                        e.Effects = _h.PickDropEffect(e);
                        _h.Grace(60000);
                        chip.SetGlassDrop(true);
                        _h.DropHint("「" + (isDesk || string.IsNullOrEmpty(d) ? "桌面" : System.IO.Path.GetFileName(d.TrimEnd('\\'))) + "」");
                        if (real && d != null && d != _h.DesktopMark &&
                            !string.Equals(_h.ShelfDir, d, StringComparison.OrdinalIgnoreCase) &&
                            !string.Equals(_h.SpringKey, d, StringComparison.OrdinalIgnoreCase))
                            _h.StartSpring(d);
                    }
                    else e.Effects = DragDropEffects.None;
                    e.Handled = true;
                };
                chip.DragLeave += delegate { chip.SetGlassDrop(false); _h.DropHintLast = null; };
                chip.Drop += delegate(object s, System.Windows.DragEventArgs e)
                {
                    chip.SetGlassDrop(false);
                    _h.DropHintLast = null;
                    string target = isDesk ? PathUtil.DesktopPath : d;
                    if (_h.ShelfSelfDrag && _h.ShelfDragGroup.Count > 0)
                    {
                        int moved = _h.MoveItemsTo(new List<FileItem>(_h.ShelfDragGroup), target, isDesk ? "桌面" : System.IO.Path.GetFileName(target), true);
                        _h.ShelfDragInternalDropped = moved > 0;
                        e.Effects = moved > 0 ? DragDropEffects.Move : DragDropEffects.None;
                        e.Handled = true;
                        return;
                    }
                    if (!e.Data.GetDataPresent(_h.DragKeysFormat) && _h.HasVirtualFiles(e.Data))
                    {
                        int vn = _h.DropVirtualFiles(e.Data, target);
                        Log.Write("chip drop virtual " + vn + " -> " + target);
                        if (_h.ShelfCount != null) _h.ShelfCount.Text = "已放进「" + System.IO.Path.GetFileName(target) + "」" + vn + " 项";
                        if (vn > 0) _h.RefreshShelf();
                        e.Handled = true;
                        return;
                    }
                    string[] paths = null;
                    if (e.Data.GetDataPresent(_h.DragKeysFormat))
                        paths = e.Data.GetData(_h.DragKeysFormat) as string[];
                    else if (e.Data.GetDataPresent(DataFormats.FileDrop))
                        paths = e.Data.GetData(DataFormats.FileDrop) as string[];
                    if (paths == null) return;
                    bool mv = _h.WantMove(e);
                    int n = 0;
                    foreach (string p in paths)
                    {
                        if (string.IsNullOrEmpty(p)) continue;
                        if (mv ? _h.MoveOneFile(p, target) : _h.CopyOneFile(p, target)) n++;
                    }
                    Log.Write("chip drop " + n + " -> " + target + " move=" + mv);
                    _h.ShowToast((mv ? "已移到 " : "已复制到 ") + "「" + Path.GetFileName(target.TrimEnd('\\')) + "」", 5200, (mv ? "移动" : "复制") + " " + n + " 项，已放好");
                    if (n > 0) _h.ClearCutAfterDrop();
                    _h.GraceSoon();
                    if (_h.ShelfCount != null)
                        _h.ShelfCount.Text = isDesk
                            ? "已移回桌面 " + n + " 项"
                            : "已放进「" + System.IO.Path.GetFileName(target) + "」" + n + " 项";
                    _h.RefreshShelf();
                    e.Handled = true;
                };
            }
            return chip;
        }

    internal void CreateShelf()
        {
            try
            {
                string root = _h.ShelfSettings.ShelfPath;
                Directory.CreateDirectory(root);
                int i = 1;
                string full;
                do
                {
                    full = System.IO.Path.Combine(root, "收纳盒 " + i);
                    i++;
                } while (Directory.Exists(full));
                Directory.CreateDirectory(full);
                Log.Write("new shelf " + full);
                _h.RefreshShelf();
                AskShelfName(full);
            }
            catch (Exception ex) { Log.Write("new shelf " + ex.Message); }
        }

    internal void RenameShelf(string dir)
        {
            AskShelfName(dir);
        }

    internal void AskShelfName(string dir)
        {
            try
            {
                // 复用抽屉里的重命名层：进收纳根目录、找到这一项、走 BeginRename
                _h.ShelfTab = 2;
                _h.SetTab(2);
                _h.ShelfDir = _h.ShelfSettings.ShelfPath;
                _h.RefreshShelf();
                string want = dir;
                foreach (FileItem it in _h.ItemsList)
                {
                    if (it.Path != null && string.Equals(it.Path, want, StringComparison.OrdinalIgnoreCase))
                    {
                        _h.BeginRenameItem(it);
                        return;
                    }
                }
            }
            catch (Exception ex) { Log.Write("shelf name " + ex.Message); }
        }

    internal void DeleteShelf(string dir)
        {
            try
            {
                string root = _h.ShelfSettings.ShelfPath;
                if (string.Equals(dir, root, StringComparison.OrdinalIgnoreCase)) return;
                int n = 0;
                try { n = Directory.GetFileSystemEntries(dir).Length; } catch (Exception __ex) { Log.Swallow(__ex); }
                if (n > 0)
                {
                    MessageBoxResult r = MessageBoxResult.Cancel;
                    _h.SuppressDeactivate = true;
                    try
                    {
                        r = System.Windows.MessageBox.Show(_h.OwnerWindow,
                            "收纳盒「" + System.IO.Path.GetFileName(dir) + "」里还有 " + n + " 项。\n\n要连同里面的东西一起删掉吗？\n整个盒子会进回收站，之后可以还原。",
                            "删除收纳盒", MessageBoxButton.OKCancel, MessageBoxImage.Warning);
                    }
                    finally { _h.SuppressDeactivate = false; }
                    if (r != MessageBoxResult.OK) return;
                }
                bool ok = W.Recycle(dir);
                Log.Write("delete shelf " + dir + " ok=" + ok + " items=" + n);
                if (!ok) { _h.ShowWarn("删除收纳盒", "删除失败，可能正被占用。"); return; }
                _h.ShelfDir = root;
                _h.RefreshShelf();
            }
            catch (Exception ex)
            {
                Log.Write("delete shelf " + ex.Message);
                _h.ShowWarn("删除收纳盒", ex.Message);
            }
        }

    internal void MoveOne(string path, string destDir)
        {
            if (MoveTo(path, destDir)) _h.RefreshShelf();
        }

    internal void SetOverride(string path, string mode)
        {
            Log.Write("override " + (mode ?? "auto") + " | " + path);
            if (mode == null) _h.ShelfSettings.Overrides.Remove(path);
            else _h.ShelfSettings.Overrides[path] = mode;
            _h.ShelfSettings.Save();
            _h.RefreshShelf();
        }

    internal void MoveAllToShelf()
        {
            List<FileItem> items = new List<FileItem>();
            foreach (FileItem it in _h.LoadAllItems())
            {
                if (it.Virtual != null) continue;
                if (!IsAppItem(it)) items.Add(it);
            }
            if (items.Count == 0) return;
            if (ConfirmMoveAll()) return;
            DoMoveAll(items);
        }

    internal static bool MoveTo(string src, string destDir)
        {
            try
            {
                Directory.CreateDirectory(destDir);
                string dst = PathUtil.UniquePath(destDir, System.IO.Path.GetFileName(src));
                if (Directory.Exists(src)) Directory.Move(src, dst);
                else File.Move(src, dst);
                return true;
            }
            catch (Exception ex)
            {
                Log.Write("move " + src + " -> " + destDir + " " + ex.Message);
                return false;
            }
        }

    // v74c：全部收纳不再弹系统对话框，改底栏确认条（见 Part.Footer.cs）
    internal void ShowMoveAllConfirm()
    {
        List<FileItem> items = new List<FileItem>();
        foreach (FileItem it in _h.LoadAllItems())
        {
            if (it.Virtual != null) continue;
            if (!IsAppItem(it)) items.Add(it);
        }
        if (items.Count == 0) { _h.ShowToast("没有可收纳的文件"); return; }
        _h.MoveAllPending = items;
        if (_h.MoveAllConfirmText != null) _h.MoveAllConfirmText.Text = "把本页 " + items.Count + " 项收进「收纳夹 › 未分类」？";
        if (_h.MoveAllConfirmBar != null) _h.MoveAllConfirmBar.Visibility = Visibility.Visible;
        _h.GraceAfterMenu();
        Log.Write("moveall confirm ask n=" + items.Count);
    }

    internal void HideMoveAllConfirm()
    {
        _h.MoveAllPending = null;
        if (_h.MoveAllConfirmBar != null) _h.MoveAllConfirmBar.Visibility = Visibility.Collapsed;
    }

    internal bool ConfirmMoveAll()
    {
        ShowMoveAllConfirm();
        return true;      // 真正的搬动由确认条的「收纳」按钮触发
    }

    internal void RunMoveAllConfirmed()
    {
        List<FileItem> items = _h.MoveAllPending;
        HideMoveAllConfirm();
        if (items == null || items.Count == 0) return;
        DoMoveAll(items);
    }

    internal void DoMoveAll(List<FileItem> items)
    {
        int n = 0;
        foreach (FileItem it in items)
        {
            if (MoveTo(it.Path, _h.ShelfSettings.ShelfPath)) n++;
        }
        Log.Write("moveall " + n);
        _h.RefreshShelf();
        if (n > 0) _h.ShowToast("已收进 " + n + " 项 · 收纳夹 › 未分类（" + KeyMap.Display(_h.ShelfSettings != null ? _h.ShelfSettings.GetShortcut(KeyMap.Undo) : KeyMap.DefaultOf(KeyMap.Undo)) + " 撤销）", 3200);
    }
}
