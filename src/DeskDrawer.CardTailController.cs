// v199-cardtailctl: MakeCard 尾部（多选圆圈/新绿点/目录计数/拖放/回收站/卡片注册）——从 Part.Cards.cs 拆出的 L4 控制器
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

sealed class CardTailController
{
    ICardTailHost _h;
    internal CardTailController(ICardTailHost h) { _h = h; }

    internal void MakeCardTail(Border b, Grid g, FileItem it, int mode)
    {
        // 左上角圆圈：多选模式下显示空心圆，勾中变实心勾；不可拖的项（此电脑/回收站/控制面板）不给圆圈
        Border badge = new Border();
        badge.Width = 17;
        badge.Height = 17;
        badge.CornerRadius = new CornerRadius(Ui.RPill);
        badge.Background = Ui.Br(LegacyHex.X33000000);
        badge.BorderBrush = Ui.Br(LegacyHex.X9FB6D6);
        badge.BorderThickness = new Thickness(1.4);
        badge.HorizontalAlignment = (mode == 1 || mode == 2) ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        badge.VerticalAlignment = (mode == 1 || mode == 2) ? VerticalAlignment.Center : VerticalAlignment.Top;
        badge.Margin = (mode == 1 || mode == 2) ? new Thickness(0, 0, 4, 0) : new Thickness(1, 1, 0, 0);
        badge.Visibility = Visibility.Collapsed;
        badge.Cursor = Cursors.Hand;
        TextBlock tick = Ui.Icon("\uE73E", 14, Ui.Br(LegacyHex.XFFFFFF));
        tick.HorizontalAlignment = HorizontalAlignment.Center;
        tick.VerticalAlignment = VerticalAlignment.Center;
        tick.TextAlignment = TextAlignment.Center;
        tick.Margin = new Thickness(0, -1, 0, 0);
        tick.Visibility = Visibility.Collapsed;
        badge.Child = tick;
        g.Children.Add(badge);

        if (mode != 1 && mode != 2)
        {
            Border newDot = new Border();
            // v76.2: 绿点贴到图标右上角，不再孤零零挂在卡片外角
            newDot.Width = mode == 3 ? 5 : 6;
            newDot.Height = mode == 3 ? 5 : 6;
            newDot.CornerRadius = new CornerRadius(Ui.RPill);
            newDot.Background = UiTheme.NewDot;
            newDot.BorderBrush = UiTheme.Bg0;
            newDot.BorderThickness = new Thickness(1);
            newDot.HorizontalAlignment = HorizontalAlignment.Right;
            newDot.VerticalAlignment = VerticalAlignment.Top;
            newDot.Margin = new Thickness(0, mode == 3 ? 11 : 15, mode == 3 ? 13 : 16, 0);
            newDot.IsHitTestVisible = false;
            newDot.ToolTip = "4 小时内修改";
            newDot.Visibility = (it.Virtual == null && _h.IsNewItem(it)) ? Visibility.Visible : Visibility.Collapsed;
            g.Children.Add(newDot);
            _h.NewDots[it.Key] = newDot;
        }

        if (mode != 1 && mode != 2 && it.IsDir && it.Path != null && it.Virtual == null)
        {
            try
            {
                int cnt = Meta.DirCount(it.Path, it.Modified);
                TextBlock cntTxt = Ui.Txt(cnt.ToString(), Ui.FsCaption, UiTheme.Text2, FontWeights.Normal);
                cntTxt.HorizontalAlignment = HorizontalAlignment.Right;
                cntTxt.VerticalAlignment = VerticalAlignment.Bottom;
                cntTxt.Margin = new Thickness(0, 0, mode == 3 ? 3 : 5, mode == 3 ? 4 : 7);
                cntTxt.IsHitTestVisible = false;
                g.Children.Add(cntTxt);
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
        }

        b.Child = g;
        bool canDrag = it.Virtual == null;          // 能否进多选（系统位置不给圆圈）

        // v124 hoverfix: 所有视图（含单行/双行）悬停都不铺整卡底色/边框/着色层，只放大图标/缩略图（HoverDock）；选中态由 ApplyOneCardVisual 维护
        b.MouseEnter += delegate
        {
            _h.HoverBegin(it);
        };
        b.MouseLeave += delegate { _h.HoverEnd(); };
        b.MouseLeave += delegate
        {
            // v116-hover-clean: 悬停/移出后非选中卡恒为 Transparent（选中态由 ApplyOneCardVisual 管）
            // v1.2.2: 定位强调不被 MouseLeave 冲掉
            if (_h.RestyleLocateOnReset(it.Key, b)) return;
            if (!_h.IsSelected(it))
            {
                b.Background = Brushes.Transparent;
                b.BorderBrush = Brushes.Transparent;
            }
        };
        b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { _h.OnCardMouseDown(b, it, e); };
        b.MouseMove += delegate(object s, MouseEventArgs e) { _h.OnCardMouseMove(b, it, e); };
        b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { _h.OnCardMouseUp(it, e); };
        b.GiveFeedback += delegate(object s, GiveFeedbackEventArgs e)
        {
            // v247c: GhostWindow 在拖动开始后才创建；必须动态取当前实例，不能缓存创建卡片时的 null
            DragGhost ghost = _h.GhostWindow as DragGhost;
            if (ghost != null) ghost.Follow();
        };
        b.ContextMenuOpening += delegate { b.ContextMenu = _h.CardMenu(it); };
        b.PreviewMouseRightButtonDown += delegate { b.ContextMenu = _h.CardMenu(it); };
        if (it.IsDir && it.Path != null && it.Virtual == null)
        {
            b.AllowDrop = true;
            b.DragOver += delegate(object s, System.Windows.DragEventArgs e)
            {
                if (e.Data.GetDataPresent(_h.DragKeysFormat) || e.Data.GetDataPresent(DataFormats.FileDrop) || _h.HasVirtualFiles(e.Data))
                {
                    e.Effects = _h.PickDropEffect(e);
                    _h.Grace(60000);
                    b.BorderBrush = UiTheme.Accent;
                    _h.DropHint("「" + it.DisplayName + "」");
                }
                else e.Effects = DragDropEffects.None;
                e.Handled = true;
            };
            b.DragLeave += delegate
            {
                if (!_h.RestyleLocateOnReset(it.Key, b)) b.BorderBrush = Brushes.Transparent;
                _h.DropHintLast = null;
            };
            b.Drop += delegate(object s, System.Windows.DragEventArgs e)
            {
                if (!_h.RestyleLocateOnReset(it.Key, b)) b.BorderBrush = Brushes.Transparent;
                _h.DropHintLast = null;
                if (_h.SelfDrag && _h.DragGroup.Count > 0)
                {
                    int moved = _h.MoveItemsTo(new List<FileItem>(_h.DragGroup), it.Path, it.DisplayName, true);
                    _h.DragInternalDropped = moved > 0;
                    e.Effects = moved > 0 ? DragDropEffects.Move : DragDropEffects.None;
                    e.Handled = true;
                    return;
                }
                if (!e.Data.GetDataPresent(_h.DragKeysFormat) && _h.HasVirtualFiles(e.Data))
                {
                    int vn = _h.DropVirtualFiles(e.Data, it.Path);
                    Log.Write("drop into folder virtual " + vn + " -> " + it.Path);
                    if (_h.CountText != null) _h.CountText.Text = "已放进「" + it.DisplayName + "」" + vn + " 项";
                    if (vn > 0) _h.Refresh();
                    e.Handled = true;
                    return;
                }
                string[] ds = null;
                if (e.Data.GetDataPresent(_h.DragKeysFormat)) ds = e.Data.GetData(_h.DragKeysFormat) as string[];
                else if (e.Data.GetDataPresent(DataFormats.FileDrop)) ds = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (ds == null) return;
                bool mv = _h.WantMove(e);
                int nn = 0;
                foreach (string dp in ds)
                {
                    if (string.IsNullOrEmpty(dp)) continue;
                    try
                    {
                        if (string.Equals(System.IO.Path.GetFullPath(dp).TrimEnd('\\'),
                                          System.IO.Path.GetFullPath(it.Path).TrimEnd('\\'),
                                          StringComparison.OrdinalIgnoreCase)) continue;
                    }
                    catch (Exception __ex) { Log.Swallow(__ex); }
                    if (mv ? _h.MoveTo(dp, it.Path) : _h.CopyTo(dp, it.Path)) nn++;
                }
                Log.Write("drop into folder " + nn + " -> " + it.Path + " move=" + mv);
                _h.GraceSoon();
                if (_h.CountText != null) _h.CountText.Text = "已放进「" + it.DisplayName + "」" + nn + " 项";
                _h.ShowToast((mv ? "已移到 " : "已复制到 ") + "「" + it.DisplayName + "」", 5200, (mv ? "移动" : "复制") + " " + nn + " 项，已放好");
                if (nn > 0) _h.ClearCutAfterDrop();
                _h.Refresh();
                e.Handled = true;
            };
        }
        // v99: 回收站虚拟卡也接拖放 —— 松手即移入回收站（Ctrl+Z 从回收站还原）
        const string BinClsid = "shell:::{645FF040-5081-101B-9F08-00AA002F954E}";
        bool isBinCard = it.Virtual != null
            && (string.Equals(it.Virtual, BinClsid, StringComparison.OrdinalIgnoreCase)
                || string.Equals(it.DisplayName, "回收站", StringComparison.Ordinal));
        if (isBinCard)
        {
            _h.BinCard = b;
            b.AllowDrop = true;
            b.DragOver += delegate(object s, System.Windows.DragEventArgs e)
            {
                bool has = e.Data.GetDataPresent(_h.DragKeysFormat) || e.Data.GetDataPresent(DataFormats.FileDrop);
                _h.OverBin = has;
                if (has)
                {
                    e.Effects = (e.AllowedEffects & DragDropEffects.Move) != DragDropEffects.None
                        ? DragDropEffects.Move : DragDropEffects.Copy;
                    _h.Grace(60000);
                    b.BorderBrush = UiTheme.Danger;
                    int cnt = _h.DragCount(e.Data);
                    string lab = "回收站 · 删除 " + cnt + " 项";
                    if (!string.Equals(_h.DropHintLast, lab, StringComparison.Ordinal))
                    {
                        _h.DropHint(lab);
                        Log.Write("bin hint n=" + cnt);
                    }
                }
                else e.Effects = DragDropEffects.None;
                e.Handled = true;
            };
            b.DragLeave += delegate
            {
                if (!_h.RestyleLocateOnReset(it.Key, b)) b.BorderBrush = Brushes.Transparent;
                _h.DropHintLast = null;
                _h.OverBin = false;
            };
            b.Drop += delegate(object s, System.Windows.DragEventArgs e)
            {
                if (!_h.RestyleLocateOnReset(it.Key, b)) b.BorderBrush = Brushes.Transparent;
                _h.DropHintLast = null;
                _h.OverBin = false;
                bool internalDrag = _h.SelfDrag && _h.DragGroup.Count > 0;
                List<string> paths = new List<string>();
                if (internalDrag)
                {
                    foreach (FileItem fi in _h.DragGroup)
                    {
                        if (fi == null || fi.Virtual != null || string.IsNullOrEmpty(fi.Path)) continue;
                        if (!paths.Contains(fi.Path)) paths.Add(fi.Path);
                    }
                }
                else if (e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    string[] ds0 = e.Data.GetData(DataFormats.FileDrop) as string[];
                    if (ds0 != null)
                        foreach (string dp in ds0)
                            if (!string.IsNullOrEmpty(dp) && (File.Exists(dp) || Directory.Exists(dp))) paths.Add(dp);
                }
                if (paths.Count == 0)
                {
                    e.Effects = DragDropEffects.None;
                    e.Handled = true;
                    return;
                }
                int n = 0;
                foreach (string dp in paths)
                {
                    try { if (W.Recycle(dp)) n++; }
                    catch (Exception __ex) { Log.Swallow(__ex); }
                }
                if (n > 0) _h.PushUndo("删除 " + n + " 项 → 回收站", paths, new List<string>(), "recycle");
                Log.Write("drop to bin n=" + n + "/" + paths.Count + " internal=" + internalDrag);
                _h.DragInternalDropped = internalDrag && n > 0;
                e.Effects = n > 0 ? DragDropEffects.Move : DragDropEffects.None;
                if (n > 0)
                {
                    _h.ShowToast("已移到回收站 " + n + " 项", 6000, "可在抽屉里撤销还原");
                    _h.GraceSoon();
                    if (!internalDrag) _h.Refresh();
                }
                e.Handled = true;
            };
        }
        badge.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
        {
            if (it.Virtual != null) return;
            _h.SuppressCardUp = true;
            _h.DragArmed = false;
            _h.DragMoved = false;
            _h.ToggleSel(it);
            e.Handled = true;
        };

        _h.Cards[it.Key] = b;
        _h.Badges[it.Key] = badge;
        _h.ByKey[it.Key] = it;
        _h.Known[it.Key] = it;
        _h.ApplyOneCardVisual(it.Key);
    }
}
