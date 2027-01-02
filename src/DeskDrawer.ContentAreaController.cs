using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Sh = System.Windows.Shapes;

/// <summary>v193-contentctl: 收纳页标题行（上一级 + 面包屑）与卡片内容区（CardPanel + 覆盖式滚动条）构建从 Part.UI.cs 的 BuildShelfHead/BuildCardArea 迁入 L4；壳字段经 IContentAreaHost 读写。</summary>
sealed class ContentAreaController
{
    readonly IContentAreaHost _h;

    internal ContentAreaController(IContentAreaHost h) { _h = h; }

    internal void BuildShelfHead(Grid grid)
    {
        // 当前收纳盒标题 + 「↑ 上一级」（只在收纳页显示）
        StackPanel shelfHead = new StackPanel();
        shelfHead.Orientation = Orientation.Horizontal;
        shelfHead.Margin = new Thickness(0, 10, 0, 0);
        shelfHead.Visibility = Visibility.Collapsed;
        _h.ShelfHead = shelfHead;

        Border upB = new Border();
        _h.ShelfUp = upB;
        upB.CornerRadius = new CornerRadius(8);
        upB.Background = Ui.Br(LegacyHex.X1FFFFFFF);
        upB.BorderBrush = Ui.Br(LegacyHex.X3FFFFFFF);
        upB.BorderThickness = new Thickness(1);
        upB.Padding = new Thickness(9, 3, 9, 3);
        upB.Margin = new Thickness(0, 0, 8, 0);
        upB.Cursor = Cursors.Hand;
        upB.VerticalAlignment = VerticalAlignment.Center;
        upB.Visibility = Visibility.Collapsed;
        upB.Child = Ui.Txt("↑ 上一级", Ui.FsCaption, Ui.Br(LegacyHex.XDCE9FF), FontWeights.Normal);
        upB.ToolTip = "回到上一层收纳盒；把卡片拖到这里 = 存到上一级";
        upB.MouseLeftButtonUp += delegate
        {
            string upDir = _h.ParentDir(_h.ShelfDir);
            if (upDir != null) { _h.ShelfDir = upDir; _h.Refresh(); }
        };
        upB.AllowDrop = true;
        upB.DragOver += delegate(object s1, System.Windows.DragEventArgs e)
        {
            if (e.Data.GetDataPresent(_h.DragKeysFormat) || e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effects = DragDropEffects.Move;
                e.Handled = true;
            }
        };
        upB.Drop += delegate(object s1, System.Windows.DragEventArgs e)
        {
            string upDir = _h.ParentDir(_h.ShelfDir);
            if (upDir == null) { e.Handled = true; return; }
            string[] keys = null;
            if (e.Data.GetDataPresent(_h.DragKeysFormat)) keys = e.Data.GetData(_h.DragKeysFormat) as string[];
            else if (e.Data.GetDataPresent(DataFormats.FileDrop)) keys = e.Data.GetData(DataFormats.FileDrop) as string[];
            int nn = 0;
            if (keys != null)
                foreach (string k in keys)
                {
                    try
                    {
                        if (upDir.StartsWith(k + "\\", StringComparison.OrdinalIgnoreCase)) continue;  // 不能把文件夹放进自己里面
                    }
                    catch (Exception __ex) { Log.Swallow(__ex); }
                    if (_h.MoveTo(k, upDir)) nn++;
                }
            Log.Write("drop to parent " + nn + " -> " + upDir);
            _h.ShelfDir = upDir;
            if (_h.Count != null) _h.Count.Text = "已放到上一级 " + nn + " 项";
            _h.Refresh();
            e.Handled = true;
        };
        shelfHead.Children.Add(upB);

        _h.Crumb = new StackPanel();
        _h.Crumb.Orientation = Orientation.Horizontal;
        _h.Crumb.VerticalAlignment = VerticalAlignment.Center;
        _h.Crumb.Margin = new Thickness(0, 0, 6, 0);
        shelfHead.Children.Add(_h.Crumb);

        _h.ShelfTitle = Ui.Txt("", Ui.FsLabel, Ui.Br(LegacyHex.XABBDD6), FontWeights.Normal);
        _h.ShelfTitle.VerticalAlignment = VerticalAlignment.Center;
        _h.ShelfTitle.TextTrimming = TextTrimming.CharacterEllipsis;
        _h.ShelfTitle.Visibility = Visibility.Visible;
        shelfHead.Children.Add(_h.ShelfTitle);

        Grid.SetRow(shelfHead, 3);
        grid.Children.Add(shelfHead);

    }

    internal void BuildCardArea(Grid grid)
    {
        // content
        Grid host = new Grid();
        _h.Host = host;
        host.Margin = new Thickness(0, 8, 0, 0);   // v131: host mt8 + scrollBox pt4 = 12
        _h.Scroll = new ScrollViewer();
        _h.Scroll.FocusVisualStyle = null;   // v228: 滚动容器不画系统虚线焦点框（键盘焦点/快捷键行为保留）
        _h.Scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;   // v131: 覆盖式滚动条不占布局宽
        _h.Scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        Ui.DarkScrollBars(_h.Scroll);
        CardPanel wrap = new CardPanel();
        _h.Wrap = wrap;
        wrap.HorizontalAlignment = HorizontalAlignment.Center;   // 行在可用宽度里居中，两侧留出可框选的空白
        wrap.Margin = new Thickness(0, 0, 0, 0);
        _h.Host.Background = System.Windows.Media.Brushes.Transparent;   // 空白处也要能接住鼠标，否则无法从空白起框
        _h.ViewMode = _h.EffectiveViewMode();
        wrap.SetView(_h.ViewMode);
        _h.Scroll.Content = wrap;
        wrap.OnRecycle = delegate(FrameworkElement fe)
        {
            _h.HoverDockOnRecycle(fe);   // v114-hover-dock: 回收前清掉悬停缩放/位移，避免复用到新条目时残留
            string rk = fe == null ? null : fe.Tag as string;
            if (rk == null) return;
            _h.Cards.Remove(rk);
            _h.Badges.Remove(rk);
            _h.NameBlocks.Remove(rk);
            _h.InlineEdits.Remove(rk);
            _h.CardImg.Remove(rk);
            _h.TagDots.Remove(rk);
            _h.NewDots.Remove(rk);
            FrameworkElement __fx;
            if (_h.CardFx.TryGetValue(rk, out __fx)) { SelectionFx.Reset(__fx); _h.CardFx.Remove(rk); }
            FrameworkElement __gl;
            if (_h.SelGlows.TryGetValue(rk, out __gl)) { SelGlow.Reset(__gl); _h.SelGlows.Remove(rk); }
        };
        Border scrollBox = new Border();
        scrollBox.Padding = new Thickness(0, 4, 0, 20);   // v131: 内容 pt4；覆盖式滚动条叠在右侧 20 内边距，不再为滚动条预留列宽
        scrollBox.Background = System.Windows.Media.Brushes.Transparent;
        scrollBox.Child = _h.Scroll;
        host.Children.Add(scrollBox);
        _h.Empty = Ui.Txt("", Ui.FsLabel, UiTheme.Text3, FontWeights.Normal);
        _h.Empty.HorizontalAlignment = HorizontalAlignment.Center;
        _h.Empty.VerticalAlignment = VerticalAlignment.Center;
        _h.Empty.TextAlignment = TextAlignment.Center;
        _h.Empty.IsHitTestVisible = false;
        host.Children.Add(_h.Empty);

        host.Background = Brushes.Transparent;     // 让空白区域也能收到鼠标
        host.ContextMenuOpening += delegate { host.ContextMenu = _h.MakeHostMenu(); };
        host.PreviewMouseRightButtonDown += delegate { host.ContextMenu = _h.MakeHostMenu(); };

        // 框选覆盖层（不吃鼠标，只在空白处按住拖动时画框）
        _h.SelLayer = new Canvas();
        _h.SelLayer.IsHitTestVisible = false;
        _h.Rubber = new Sh.Rectangle();
        // v277c: 框选填充必须是随主题 accent 的低透明度同色，不能用 Ui.Br("#332F6BFF")
        // （legacy 角色表会把它映射成不透明的 SelectedBg，框选会变成一整块实心色盖住卡片）
        Color rubAccent = UiTheme.Accent.Color;
        SolidColorBrush rubFill = new SolidColorBrush(Color.FromArgb(0x26, rubAccent.R, rubAccent.G, rubAccent.B));
        rubFill.Freeze();
        SolidColorBrush rubStroke = new SolidColorBrush(rubAccent);
        rubStroke.Freeze();
        _h.Rubber.Fill = rubFill;
        _h.Rubber.Stroke = rubStroke;
        _h.Rubber.StrokeThickness = 1.2;
        _h.Rubber.RadiusX = 6;
        _h.Rubber.RadiusY = 6;
        _h.Rubber.Visibility = Visibility.Collapsed;
        _h.SelLayer.Children.Add(_h.Rubber);
        _h.SelLayer.ClipToBounds = true;
        host.Children.Add(_h.SelLayer);
        host.PreviewMouseLeftButtonDown += _h.Host_PreviewDown;
        host.PreviewMouseMove += _h.Host_PreviewMove;
        host.PreviewMouseLeftButtonUp += _h.Host_PreviewUp;
        host.PreviewMouseWheel += _h.Host_PreviewWheel;
        _h.Scroll.ScrollChanged += delegate
        {
            _h.OnLocateScrolled();
            _h.UpdateOverlayScroll();
            if (_h.Boxing) _h.SyncBoxFromMouse();
            if (ScrollStateController.ShouldDeferScrollSave(_h.ScrollRestorePending, _h.ScrollSaveBlockUntil, Environment.TickCount)) return;
            int now = Environment.TickCount;
                // v76.1b：不再延迟吸附，滚轮本身按行对齐
            if (now - _h.ScrollSaveTick >= 1500)
            {
                _h.ScrollSaveTick = now;
                _h.SaveScrollNow();
            }
        };
        _h.Scroll.SizeChanged += delegate { _h.UpdateOverlayScroll(); _h.UpdateLocatePill(); };
        host.SizeChanged += delegate { _h.UpdateOverlayScroll(); _h.UpdateLocatePill(); };
        wrap.SizeChanged += delegate { _h.UpdateOverlayScroll(); _h.UpdateLocatePill(); };
        host.Loaded += delegate { _h.UpdateOverlayScroll(); _h.UpdateLocatePill(); };

        Grid.SetRow(host, 4);
        grid.Children.Add(host);

        // v131 Shell v2: 覆盖式（overlay）滚动条——12 DIP 命中带 / 4 DIP 滑块，叠在右侧 20 DIP 内边距里，不占列宽、不挤卡片
        Grid sbWrap = new Grid();
        sbWrap.Width = 12;
        sbWrap.HorizontalAlignment = HorizontalAlignment.Left;   // 位置由 UpdateOverlayScroll 按 _h.Scroll 视口计算（挂在 _h.Layers 上）
        sbWrap.VerticalAlignment = VerticalAlignment.Top;
        sbWrap.Background = Brushes.Transparent;
        sbWrap.Visibility = Visibility.Collapsed;
        _h.SbLayer = sbWrap;
        _h.SbThumb = new Border();
        _h.SbThumb.Width = 4;
        _h.SbThumb.CornerRadius = new CornerRadius(2);
        _h.SbThumb.Background = UiTheme.Text3;
        _h.SbThumb.Opacity = 0.55;
        _h.SbThumb.HorizontalAlignment = HorizontalAlignment.Center;
        _h.SbThumb.VerticalAlignment = VerticalAlignment.Top;
        sbWrap.Children.Add(_h.SbThumb);
        sbWrap.MouseEnter += delegate { if (_h.SbThumb != null) _h.SbThumb.Opacity = 0.9; };
        sbWrap.MouseLeave += delegate { if (_h.SbThumb != null && !_h.SbDragging) _h.SbThumb.Opacity = 0.55; };
        sbWrap.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
        {
            if (_h.Scroll == null || _h.SbThumb == null) return;
            double y = e.GetPosition(sbWrap).Y;
            double top = _h.SbThumb.Margin.Top;
            if (y >= top && y <= top + _h.SbThumbH) _h.SbDragGrab = y - top;
            else _h.SbDragGrab = _h.SbThumbH / 2.0;
            _h.SbDragging = true;
            sbWrap.CaptureMouse();
            e.Handled = true;
            _h.SbDragTo(y);
        };
        sbWrap.MouseMove += delegate(object s, MouseEventArgs e)
        {
            if (_h.SbDragging && e.LeftButton == MouseButtonState.Pressed) _h.SbDragTo(e.GetPosition(sbWrap).Y);
        };
        sbWrap.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
        {
            if (!_h.SbDragging) return;
            _h.SbDragging = false;
            sbWrap.ReleaseMouseCapture();
            if (_h.SbThumb != null) _h.SbThumb.Opacity = 0.55;
            e.Handled = true;
        };
        sbWrap.MouseWheel += delegate(object s, MouseWheelEventArgs e)
        {
            if (_h.Scroll == null) return;
            _h.Scroll.ScrollToVerticalOffset(_h.Scroll.VerticalOffset - e.Delta / 120.0 * 60.0);
            e.Handled = true;
        };
        Panel.SetZIndex(sbWrap, 30);
        if (_h.Layers != null)
        {
            // 挂到铺满窗口内区的 _h.Layers 上：grid 是带 20 DIP 内边距的内容盒，Grid 的子元素伸出自身盒外不会绘制；
            // _h.Layers 覆盖整窗内区，滚动条落在右侧 20 DIP 内边距里（不占列宽、不挤卡片）。
            _h.Layers.Children.Add(sbWrap);
            _h.Layers.SizeChanged += delegate { _h.UpdateOverlayScroll(); };
        }
        else grid.Children.Add(sbWrap);   // 兜底

    }
}
