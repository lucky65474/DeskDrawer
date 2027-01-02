// v203-cardbuildctl: 卡片构建（网格/单行/双行/紧凑四视图、图标与标签圆点、内联改名框、悬停目标）——从 Part.Cards.cs MakeCard 拆出的 L4 控制器
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Sh = System.Windows.Shapes;

sealed class CardBuildController
{
    ICardBuildHost _h;
    internal CardBuildController(ICardBuildHost h) { _h = h; }

internal FrameworkElement MakeCard(FileItem it)
    {
        int mode = _h.ViewMode;
        bool rowMode = mode == 1 || mode == 2;
        Border b = new Border();
        // v131 Shell v2: 网格卡片 108×116（460 档 96）、列距 16（460 档 12）由 CardPanel.GridCardW/GridGap 提供；标签 12/16 两行
        double gcw = _h.WrapGridCardW > 1 ? _h.WrapGridCardW : CardLabel.GridCardWidth;
        double ggap = _h.WrapGridGap > 1 ? _h.WrapGridGap : CardLabel.GridColGap;
        double gridLabelW = CardLabel.GridLabelWidthFor(gcw);
        b.Width = mode == 0 ? gcw : (mode == 3 ? CardLabel.CompactCardWidth : 380);
        b.Height = mode == 0 ? CardLabel.GridCardHeight : (mode == 1 ? 44 : (mode == 2 ? 66 : CardLabel.CompactCardHeight));
        Thickness baseMargin = mode == 0 ? new Thickness(ggap / 2, CardLabel.GridCardMarginV, ggap / 2, CardLabel.GridCardMarginV) : (mode == 3 ? new Thickness(CardLabel.CompactCardMarginH, CardLabel.CompactCardMarginV, CardLabel.CompactCardMarginH, CardLabel.CompactCardMarginV) : (mode == 1 ? new Thickness(2, 6, 2, 6) : new Thickness(2, 7, 2, 7)));
        b.Margin = baseMargin;
        b.HorizontalAlignment = rowMode ? HorizontalAlignment.Left : HorizontalAlignment.Center;   // v234: 列表行左对齐，悬停只向右长，左缘不漂
        b.CornerRadius = new CornerRadius(Ui.RCard);
        b.Background = Brushes.Transparent;
        b.Cursor = Cursors.Hand;
        // 悬浮放大已有「上浮+整排让位」反馈，不再弹名称气泡
        b.BorderThickness = new Thickness(1.5);   // v107: constant thickness so hover/selection/drop never reflows the card
        b.Tag = it.Key;
        ClickRipple.Attach(b);   // v132: 共享点击水波（卡片/图标）
        b.Focusable = true;
        b.FocusVisualStyle = Ui.FocusRingStyle();   // v126 draft: 键盘焦点环 2px（鼠标点击不显示）
        // v103: 去掉悬停/按下的缩放动画（RenderTransform 缩放期间文字会发虚）
        // v234: 单行/双行悬停改为布局级皮肤（见下方 rowSkin）：字号/图标/行高/列宽真排版，不靠位图缩放

        double iconSize = mode == 3 ? 26 : (mode == 0 ? CardLabel.GridIconSize : 22);
        StackPanel sp = new StackPanel();
        sp.VerticalAlignment = VerticalAlignment.Center;
        Image img = new Image();
        img.Width = iconSize;
        img.Height = iconSize;
        img.Stretch = Stretch.Uniform;
        img.HorizontalAlignment = HorizontalAlignment.Center;
        string thumbPath = it.Virtual != null ? it.Virtual : it.Path;
        img.Tag = thumbPath;
        BitmapSource src = null;
        bool thumbing = _h.App.S.Thumbnails && Thumbs.Candidate(thumbPath);
        if (thumbing) _h.ThumbCache.TryGetValue(thumbPath, out src);
        if (src == null) Icons.TryGetLargeCached(thumbPath, 96, out src);
        if (src != null) img.Source = src;
        if (thumbing && !_h.ThumbCache.ContainsKey(thumbPath)) _h.EnqueueThumb(it.Key, thumbPath, img);
        if (src == null)
        {
            // v251-perf: 图标提取移出 UI 线程（异步 STA 队列；命中缓存零等待）
            Image __img = img;
            Icons.GetLargeAsync(thumbPath, 96, delegate(BitmapSource ibs)
            {
                if (ibs != null && __img.Source == null && object.ReferenceEquals(__img.Tag, thumbPath)) __img.Source = ibs;
            });
        }
        FrameworkElement rowIcon = img;   // v118-hover-all-views: 列表行悬停目标（缩略图行=34px 圆角格，普通行=图标）

        // v131 Shell v2: 网格标签 12/16 Semibold（超长回退 11.5/11），固定两行位 32；紧凑仍是 11 单行省略
        TextBlock nm = Ui.Txt(it.DisplayName, mode == 0 ? CardLabel.GridLabelSize : (mode == 3 ? Ui.FsCaption : Ui.FsLabel), UiTheme.Text1, mode == 0 ? FontWeights.SemiBold : FontWeights.Normal);
        TextBox edit = new TextBox();
        edit.Name = "InlineEdit";
        edit.Text = it.DisplayName;
        edit.FontSize = mode == 0 ? Ui.FsLabel : Ui.FsCaption;
        edit.Height = 26;
        edit.Width = mode == 3 ? CardLabel.EditWidth(it.DisplayName, edit.FontSize, 56, 136)
            : (mode == 0 ? CardLabel.EditWidth(it.DisplayName, edit.FontSize, gridLabelW, 156) : 78);
        edit.Padding = new Thickness(3, 0, 3, 0);
        edit.TextAlignment = TextAlignment.Center;
        edit.VerticalContentAlignment = VerticalAlignment.Center;
        edit.Foreground = UiTheme.Text1;
        edit.Background = UiTheme.SelectedBg;
        edit.BorderBrush = UiTheme.Accent;
        edit.BorderThickness = new Thickness(1);
        edit.Margin = mode == 0 ? new Thickness(0) : new Thickness(2, 4, 2, 0);
        edit.Visibility = Visibility.Collapsed;
        edit.KeyDown += delegate(object s, KeyEventArgs ke)
        {
            if (ke.Key == Key.Enter) { _h.CommitInlineRename(); ke.Handled = true; }
            else if (ke.Key == Key.Escape) { _h.CancelInlineRename(true); ke.Handled = true; }
        };
        edit.LostKeyboardFocus += delegate(object s, KeyboardFocusChangedEventArgs kf)
        {
            TextBox tb = s as TextBox;
            if (tb == null || tb.Visibility != Visibility.Visible) return;
            _h.Dispatcher.BeginInvoke(new Action(delegate { if (_h.ShellWindow.IsActive) _h.CommitInlineRename(); }), DispatcherPriority.Input);
        };

        Grid rowGrid = null, rowIconBox = null, rowThumbBox = null;
        Border rowThumbCell = null;
        bool rowThumb = false;
        TextBlock rowSz = null, rowTm = null, rowSubS = null, rowSubT = null;
        FrameworkElement hoverTarget = null;   // v137-hoverfix: 网格视图整块舞台参与悬停放大
        Grid selGlow = null;   // v143-selglow: 选中呼吸光点
        Grid g = new Grid();
        if (mode == 1 || mode == 2)
        {
            g.Margin = new Thickness(12, 0, 12, 0);
            Grid row = new Grid();
            rowGrid = row;
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(HoverDockController.RowIconColOf(0)) });   // v235: 统一 44 图标中心栏
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(68) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(84) });
            img.VerticalAlignment = VerticalAlignment.Center;
            img.HorizontalAlignment = HorizontalAlignment.Center;
            rowThumb = _h.App.S.Thumbnails && !it.IsDir && Thumbs.Candidate(thumbPath) && _h.CanPreview(thumbPath);
            if (rowThumb)
            {
                // v118: 缩略图列 42 → 44；v234: 行内缩略图改为布局尺寸 34→36（悬停），列宽 44 固定、不靠 RenderTransform
                row.ColumnDefinitions[0].Width = new GridLength(HoverDockController.RowIconColOf(0));   // v235: 与普通图标行共用同一中心栏
                Border cell = new Border();
                cell.Width = 34; cell.Height = 34;
                cell.CornerRadius = new CornerRadius(Ui.RRow);
                cell.Background = UiTheme.HoverBg;
                cell.ClipToBounds = true;
                Grid thumbBox = new Grid();
                Image fb = new Image();
                fb.Source = img.Source; fb.Width = 20; fb.Height = 20; fb.Stretch = Stretch.Uniform;
                thumbBox.Children.Add(fb);
                cell.Child = thumbBox;
                Grid cellBox = new Grid();
                cellBox.Width = 34; cellBox.Height = 34;
                cellBox.HorizontalAlignment = HorizontalAlignment.Center;
                cellBox.VerticalAlignment = VerticalAlignment.Center;
                rowThumbBox = cellBox;
                rowThumbCell = cell;
                cellBox.Children.Add(cell);
                selGlow = SelGlow.Create(-5);
                cellBox.Children.Add(selGlow);
                rowIcon = cellBox;
                Grid.SetColumn(cellBox, 0);
                row.Children.Add(cellBox);
                img.Visibility = Visibility.Collapsed;
                BitmapSource hit = null;
                if (_h.ThumbCache.TryGetValue(thumbPath, out hit) && hit != null)
                {
                    cell.Background = new ImageBrush(hit) { Stretch = Stretch.UniformToFill };
                    fb.Visibility = Visibility.Collapsed;
                }
                else
                {
                    // v94b: 圆角靠 Border.Background=ImageBrush 呈现，不再用会被裁坏的 Image 子元素
                    cell.Tag = "rwthumb";
                    _h.EnqueueThumb(it.Key, thumbPath, cell);
                }
            }
            else
            {
                Grid iconBox = new Grid();
                iconBox.Width = iconSize; iconBox.Height = iconSize;
                iconBox.HorizontalAlignment = HorizontalAlignment.Center;
                iconBox.VerticalAlignment = VerticalAlignment.Center;
                iconBox.Children.Add(img);
                selGlow = SelGlow.Create(-6);
                iconBox.Children.Add(selGlow);
                rowIcon = iconBox;
                rowIconBox = iconBox;
                Grid.SetColumn(iconBox, 0);
                row.Children.Add(iconBox);
            }
            nm.TextAlignment = TextAlignment.Left;
            nm.TextWrapping = TextWrapping.NoWrap;
            nm.TextTrimming = TextTrimming.CharacterEllipsis;
            // v68: 绿点常建，可见性由 ApplyOneCardVisual 按数据切换（折叠时不占位，与旧外观一致）
            FrameworkElement nmWrap = nm;
            DockPanel dpn = new DockPanel();
            dpn.LastChildFill = true;
            Sh.Ellipse newDot = new Sh.Ellipse();
            newDot.Width = 5;
            newDot.Height = 5;
            newDot.Fill = UiTheme.NewDot;
            newDot.VerticalAlignment = VerticalAlignment.Center;
            newDot.Margin = new Thickness(0, 0, 6, 0);
            newDot.Visibility = (it.Virtual == null && _h.IsNewItem(it)) ? Visibility.Visible : Visibility.Collapsed;
            DockPanel.SetDock(newDot, Dock.Left);
            dpn.Children.Add(newDot);
            dpn.Children.Add(nm);
            nmWrap = dpn;
            _h.NewDots[it.Key] = newDot;
            FrameworkElement nameHost = nmWrap;
            if (mode == 1)
            {
                nm.VerticalAlignment = VerticalAlignment.Center;
                nmWrap.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(nmWrap, 1);
                row.Children.Add(nmWrap);
                TextBlock sz = Ui.Txt(_h.ItemSizeText(it), Ui.FsCaption, UiTheme.Text3, FontWeights.Normal);
                rowSz = sz;
                sz.TextAlignment = TextAlignment.Right;
                sz.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(sz, 2);
                row.Children.Add(sz);
                TextBlock tm = Ui.Txt(_h.ItemWhenText(it), Ui.FsCaption, UiTheme.Text3, FontWeights.Normal);
                rowTm = tm;
                tm.TextAlignment = TextAlignment.Right;
                tm.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(tm, 3);
                row.Children.Add(tm);
            }
            else
            {
                StackPanel two = new StackPanel();
                two.VerticalAlignment = VerticalAlignment.Center;
                nm.VerticalAlignment = VerticalAlignment.Top;
                two.Children.Add(nmWrap);
                // v61: 双行第二行改成「大小 … 时间」两端对齐，长文件名不再把时间挤走
                string msz = _h.ItemSizeText(it);
                string mwh = _h.ItemWhenText(it);
                Grid sub = new Grid();
                sub.Margin = new Thickness(_h.IsNewItem(it) ? 12 : 0, 3, 0, 0);
                sub.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                sub.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                TextBlock subS = Ui.Txt(msz, Ui.FsLabel, UiTheme.Text3, FontWeights.Normal);
                rowSubS = subS;
                subS.TextTrimming = TextTrimming.CharacterEllipsis;
                Grid.SetColumn(subS, 0);
                sub.Children.Add(subS);
                TextBlock subT = Ui.Txt(mwh, Ui.FsLabel, UiTheme.Text3, FontWeights.Normal);
                rowSubT = subT;
                subT.TextAlignment = TextAlignment.Right;
                subT.Margin = new Thickness(10, 0, 0, 0);
                Grid.SetColumn(subT, 1);
                sub.Children.Add(subT);
                two.Children.Add(sub);
                Grid.SetColumn(two, 1);
                Grid.SetColumnSpan(two, 3);
                row.Children.Add(two);
                nameHost = two;
            }
            // v235: 列表行平滑布局皮肤——progress 0..1 连续插值行宽/行高/图标/缩略图/字号/列宽（统一 44→46→48 图标中心栏），行槽位不变、左缘固定
            Action<int, double> rowSkin = delegate(int level, double progress)
            {
                int v = Settings.NormalizeHoverScale(level);
                double p = progress;
                double w = HoverDockController.RowWidthAt(v, p);
                double rh = HoverDockController.RowHeightAt(mode == 2, v, p);
                b.Width = w;
                b.Height = rh;
                double slotH = mode == 1 ? HoverDockController.RowSingleSlotH : HoverDockController.RowDoubleSlotH;
                double vm = Math.Max(0.0, (slotH - rh) / 2.0);
                b.Margin = new Thickness(2, vm, 2, vm);
                b.HorizontalAlignment = HorizontalAlignment.Left;
                double ic = HoverDockController.RowIconSizeAt(v, p);
                if (rowThumb)
                {
                    double ts = HoverDockController.RowThumbSizeAt(v, p);
                    if (rowThumbCell != null) { rowThumbCell.Width = ts; rowThumbCell.Height = ts; }
                    if (rowThumbBox != null) { rowThumbBox.Width = ts; rowThumbBox.Height = ts; }
                }
                else
                {
                    if (rowIconBox != null) { rowIconBox.Width = ic; rowIconBox.Height = ic; }
                    img.Width = ic;
                    img.Height = ic;
                }
                rowGrid.ColumnDefinitions[0].Width = new GridLength(HoverDockController.RowIconColAt(v, p));
                rowGrid.ColumnDefinitions[2].Width = new GridLength(HoverDockController.RowSizeColAt(v, p));
                rowGrid.ColumnDefinitions[3].Width = new GridLength(HoverDockController.RowTimeColAt(v, p));
                nm.FontSize = HoverDockController.RowFontNameAt(v, p);
                if (mode == 1)
                {
                    if (rowSz != null) rowSz.FontSize = HoverDockController.RowFontMetaAt(v, p);
                    if (rowTm != null) rowTm.FontSize = HoverDockController.RowFontMetaAt(v, p);
                }
                else
                {
                    if (rowSubS != null) rowSubS.FontSize = HoverDockController.RowFontSubAt(v, p);
                    if (rowSubT != null) rowSubT.FontSize = HoverDockController.RowFontSubAt(v, p);
                }
                // v237: Width/Height/列宽/字号变更本身会失效布局，不必每帧再显式 InvalidateMeasure
            };
            HoverDockController.SetRowSkin(b, rowSkin);

            // v312: 单行/双行也改为行内原地编辑，编辑框放进 row 的名称列，不遮整行数据列
            edit.Width = double.NaN;
            edit.HorizontalAlignment = HorizontalAlignment.Stretch;
            edit.Height = 26;
            edit.VerticalAlignment = VerticalAlignment.Center;
            edit.Margin = new Thickness(0, 0, 6, 0);
            edit.TextAlignment = TextAlignment.Left;
            edit.FontSize = Ui.FsLabel;
            edit.IsHitTestVisible = true;
            edit.Tag = nameHost;   // 聚焦时隐藏整个名称容器（双行含第二行子文本），结束后恢复
            Grid.SetColumn(edit, 1);
            if (mode == 2) Grid.SetColumnSpan(edit, 3);
            Panel.SetZIndex(edit, 5);
            row.Children.Add(edit);
            g.Children.Add(row);
        }
        else
        {
            nm.TextAlignment = TextAlignment.Center;
            if (mode == 0)
            {
                // v137d: 舞台不画白底/描边（用户不要标准态白底），只做 52×52 的悬停缩放载体：图标直接落在卡片背景上，悬停整块放大仍保持内边距
                Border stage = new Border();
                stage.Width = CardLabel.GridStageSize;
                stage.Height = CardLabel.GridStageSize;
                stage.CornerRadius = new CornerRadius(CardLabel.GridStageRadius);
                stage.Background = Brushes.Transparent;
                stage.BorderBrush = Brushes.Transparent;
                stage.BorderThickness = new Thickness(0);
                stage.HorizontalAlignment = HorizontalAlignment.Center;
                img.HorizontalAlignment = HorizontalAlignment.Center;
                img.VerticalAlignment = VerticalAlignment.Center;
                Grid stageInner = new Grid();
                stageInner.Children.Add(img);
                selGlow = SelGlow.Create(0);
                stageInner.Children.Add(selGlow);
                stage.Child = stageInner;
                sp.Children.Add(stage);
                hoverTarget = stage;
                g.Margin = new Thickness(0, 4, 0, 0);   // v137-hoverfix: 内容居中带上移 2px，给舞台向上放大（13.5px）留余量
                double fitSize = CardLabel.GridLabelSize;
                CardLabel.LabelLayout lay = CardLabel.LayoutFit(it.DisplayName, gridLabelW, out fitSize);
                nm.FontSize = fitSize;
                nm.FontWeight = FontWeights.SemiBold;
                nm.Text = lay.DisplayText;
                nm.TextWrapping = TextWrapping.NoWrap;
                nm.TextTrimming = TextTrimming.None;
                nm.Width = gridLabelW;
                nm.Height = CardLabel.GridLabelMaxHeight;
                nm.LineHeight = 16;
                nm.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
                nm.VerticalAlignment = VerticalAlignment.Center;
                Grid slot = new Grid();
                slot.Width = gridLabelW;
                slot.Height = CardLabel.GridLabelMaxHeight;
                slot.Margin = new Thickness(CardLabel.GridLabelMarginH, CardLabel.GridLabelTop, CardLabel.GridLabelMarginH, 0);
                edit.Margin = new Thickness(0);
                edit.Width = CardLabel.EditWidth(it.DisplayName, edit.FontSize, gridLabelW, 156);
                edit.HorizontalAlignment = HorizontalAlignment.Center;
                edit.VerticalAlignment = VerticalAlignment.Center;
                slot.Children.Add(nm);
                slot.Children.Add(edit);
                sp.Children.Add(slot);
            }
            else
            {
                Grid iconBox = new Grid();
                iconBox.Width = iconSize; iconBox.Height = iconSize;
                iconBox.Children.Add(img);
                selGlow = SelGlow.Create(-6);
                iconBox.Children.Add(selGlow);
                rowIcon = iconBox;
                sp.Children.Add(iconBox);
                // 紧凑视图：单行省略号截断（不拆词）+ 完整 ToolTip
                edit.HorizontalAlignment = HorizontalAlignment.Center;
                nm.TextWrapping = TextWrapping.NoWrap;
                nm.TextTrimming = TextTrimming.CharacterEllipsis;
                nm.MaxHeight = CardLabel.CompactLabelMaxHeight;
                nm.Margin = new Thickness(CardLabel.CompactLabelMarginH, 4, CardLabel.CompactLabelMarginH, 0);
                sp.Children.Add(nm);
                sp.Children.Add(edit);
            }
            g.Children.Add(sp);
        }
        _h.InlineEdits[it.Key] = edit;
        _h.NameBlocks[it.Key] = nm;
        _h.CardImg[it.Key] = img;
        _h.CardFx[it.Key] = hoverTarget ?? rowIcon;   // v139-selwobble: 选中时晃动图标本身（网格舞台/行图标/缩略图格）
        if (selGlow != null) _h.SelGlows[it.Key] = selGlow;   // v143-selglow

        // v68: 标签圆点常建，颜色/提示/可见性由 ApplyOneCardVisual 按 Tags 刷新
        TagInfo __tg = Tags.Get(it.Path);
        System.Windows.Shapes.Ellipse __dot = new System.Windows.Shapes.Ellipse();
        __dot.Width = 10;
        __dot.Height = 10;
        __dot.Stroke = Ui.Br(LegacyHex.XCC000000);
        __dot.StrokeThickness = 1.0;
        __dot.HorizontalAlignment = HorizontalAlignment.Left;
        __dot.VerticalAlignment = VerticalAlignment.Top;
        __dot.Margin = new Thickness(6, 6, 0, 0);
        __dot.IsHitTestVisible = false;
        if (__tg != null && !string.IsNullOrEmpty(__tg.Color))
        {
            __dot.Fill = Ui.Br(__tg.Color);
            __dot.ToolTip = string.IsNullOrEmpty(__tg.Name) ? "标签" : __tg.Name;
            __dot.Visibility = Visibility.Visible;
        }
        else
        {
            __dot.Fill = Brushes.Transparent;
            __dot.Visibility = Visibility.Collapsed;
        }
        Panel.SetZIndex(__dot, 2);
        g.Children.Add(__dot);
        _h.TagDots[it.Key] = __dot;

        // v82: 被体积/页数挡掉的 PDF 打个「PDF」小标，提醒这是 PDF 只是没出图
        if (mode != 1 && mode != 2 && !it.IsDir && it.Virtual == null && it.Path != null
            && it.Path.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)
            && Pdf.TooBig(it.Path))
        {
            TextBlock pdfTag = Ui.Txt("PDF", Ui.FsCaption, Ui.Br(LegacyHex.X9FB3D0), FontWeights.SemiBold);
            pdfTag.Opacity = 0.9;
            pdfTag.IsHitTestVisible = false;
            pdfTag.HorizontalAlignment = HorizontalAlignment.Left;
            pdfTag.VerticalAlignment = VerticalAlignment.Top;
            pdfTag.Margin = mode == 3 ? new Thickness(33, 17, 0, 0) : new Thickness(64, 44, 0, 0);
            Panel.SetZIndex(pdfTag, 3);
            g.Children.Add(pdfTag);
        }
        _h.MakeCardTail(b, g, it, mode);
        if (mode == 0 || mode == 3) Fx.CardPress(b);   // v110/v121: 按下 0.97 回弹只用于磁贴；行视图不缩放（不挤压行内排版）
        // v118: 所有视图都挂悬停放大——网格/工作台放大图标/缩略图（view=0/1）、紧凑（view=3，1.20× + 3/4 跳幅）；
        // v290: 单行/双行走布局级皮肤（view=2）：整行平滑微涨、图标随行放大不上跳，不挤压邻行、不铺底色、不用 RenderTransform
        if (_h.HoverDockEnabledForMode(mode))
            _h.HoverDockAttach(b, hoverTarget ?? rowIcon, (mode == 1 || mode == 2) ? HoverDockController.ViewRow : (mode == 3 ? HoverDockController.ViewCompact : HoverDockController.ViewCard));
        return b;
    }
}
