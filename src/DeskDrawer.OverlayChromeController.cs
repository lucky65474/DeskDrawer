using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;

/// <summary>v190-overlaychrome: 覆盖层构建（拖动边缘光晕/内嵌重命名卡/悬停预览 Popup 与 500ms 计时器），从 Part.UI.cs 的 BuildOverlays 迁入 L4；壳字段经 IOverlayChromeHost 读写。</summary>
sealed class OverlayChromeController
{
    readonly IOverlayChromeHost _h;

    internal OverlayChromeController(IOverlayChromeHost h) { _h = h; }

    internal void BuildOverlays(Grid grid)
    {
        // 拖动时抽屉边缘发光（覆盖在最上层，不吃鼠标）
        _h.Glow = new Border();
        _h.Glow.CornerRadius = new CornerRadius(16);
        _h.Glow.BorderThickness = new Thickness(2);
        _h.Glow.BorderBrush = Ui.Br(LegacyHex.X7FB4FF);
        _h.Glow.Opacity = 0;
        _h.Glow.IsHitTestVisible = false;
        _h.Glow.Visibility = Visibility.Collapsed;
        _h.Glow.Margin = new Thickness(-9);
        Grid.SetRow(_h.Glow, 0);
        Grid.SetRowSpan(_h.Glow, 5);
        grid.Children.Add(_h.Glow);

        // rename overlay (in-drawer editor)
        _h.RenameOverlay = new Border();
        _h.RenameOverlay.Background = Ui.Br(LegacyHex.XB304070C);
        _h.RenameOverlay.Visibility = Visibility.Collapsed;
        Grid.SetRow(_h.RenameOverlay, 0);
        Grid.SetRowSpan(_h.RenameOverlay, 5);

        Border card = new Border();
        card.Background = Ui.Br(LegacyHex.XFF151A24);
        card.BorderBrush = Ui.Br(LegacyHex.X33FFFFFF);
        card.BorderThickness = new Thickness(1);
        card.CornerRadius = new CornerRadius(Ui.RLg);
        card.Padding = new Thickness(18, 16, 18, 14);
        card.VerticalAlignment = VerticalAlignment.Center;
        card.HorizontalAlignment = HorizontalAlignment.Stretch;
        _h.RenameOverlay.Child = card;

        StackPanel sp = new StackPanel();
        sp.Children.Add(Ui.Txt("重命名", Ui.FsBody, Ui.Br(LegacyHex.XF2F6FD), FontWeights.SemiBold));
        _h.RenameEdit = new TextBox();
        _h.RenameEdit.FontSize = Ui.FsBodyS;
        _h.RenameEdit.Height = 38;
        _h.RenameEdit.Margin = new Thickness(0, 12, 0, 14);
        _h.RenameEdit.Padding = new Thickness(10, 7, 10, 7);
        _h.RenameEdit.Foreground = Ui.Br(LegacyHex.XF2F6FD);
        _h.RenameEdit.CaretBrush = Ui.Br(LegacyHex.X8FB4FF);
        _h.RenameEdit.Background = Ui.Br(LegacyHex.XFF1E2A3A);
        _h.RenameEdit.BorderBrush = Ui.Br(LegacyHex.X33FFFFFF);
        _h.RenameEdit.BorderThickness = new Thickness(1);
        _h.RenameEdit.VerticalContentAlignment = VerticalAlignment.Center;
        _h.RenameEdit.KeyDown += delegate(object s, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) { e.Handled = true; _h.CommitRename(); }
            else if (e.Key == Key.Escape) { e.Handled = true; _h.HideRename(); }
        };
        sp.Children.Add(_h.RenameEdit);

        StackPanel btns = new StackPanel();
        btns.Orientation = Orientation.Horizontal;
        btns.HorizontalAlignment = HorizontalAlignment.Right;
        Border cancel = _h.LinkButton("取消", delegate { _h.HideRename(); });
        cancel.Margin = new Thickness(0, 0, 14, 0);
        btns.Children.Add(cancel);
        Border ok = new Border();
        ok.CornerRadius = new CornerRadius(8);
        ok.Padding = new Thickness(16, 7, 16, 7);
        ok.Background = Ui.Br(LegacyHex.X2F6BFF);
        ok.Cursor = Cursors.Hand;
        ok.Child = Ui.Txt("确定", Ui.FsLabel, Ui.Br(LegacyHex.XFFFFFF), FontWeights.SemiBold);
        ok.MouseLeftButtonUp += delegate { _h.CommitRename(); };
        btns.Children.Add(ok);
        sp.Children.Add(btns);

        card.Child = sp;
        grid.Children.Add(_h.RenameOverlay);

// v43 第二段：悬停预览浮层（不参与命中测试）
        // v112: 轻量主题卡片——透明 Popup + 主题渐变圆角底 + 1px 主题描边 + 柔影；不再有矩形黑底
        _h.PreviewBox = new Border();
        _h.PreviewBox.CornerRadius = new CornerRadius(PreviewController.PreviewRadius);
        _h.PreviewBox.Background = PreviewController.PreviewCardBrush();
        _h.PreviewBox.BorderBrush = UiTheme.Stroke;
        _h.PreviewBox.BorderThickness = new Thickness(1);
        _h.PreviewBox.Padding = new Thickness(PreviewController.PreviewPadIn);
        _h.PreviewBox.Width = PreviewController.PreviewW;
        _h.PreviewBox.IsHitTestVisible = false;
        _h.PreviewBox.Visibility = Visibility.Collapsed;
        _h.PreviewBox.Effect = new DropShadowEffect
        {
            BlurRadius = 22,
            ShadowDepth = 4,
            Direction = 270,
            Opacity = (UiTheme.Spec != null && UiTheme.Spec.IsLight) ? 0.16 : 0.32,
            Color = Colors.Black,
            RenderingBias = RenderingBias.Performance
        };
        Panel.SetZIndex(_h.PreviewBox, 130);
        StackPanel pvp = new StackPanel();
        _h.PreviewImgBox = new Border();
        _h.PreviewImgBox.Width = PreviewController.PreviewImgW;
        _h.PreviewImgBox.Height = 120;
        _h.PreviewImgBox.CornerRadius = new CornerRadius(Ui.RSm);
        _h.PreviewImgBox.Background = PreviewController.WithAlpha(UiTheme.Bg0, 210);
        _h.PreviewImgBox.ClipToBounds = true;
        _h.PreviewImgBox.IsHitTestVisible = false;
        _h.PreviewImgBox.Visibility = Visibility.Collapsed;
        pvp.Children.Add(_h.PreviewImgBox);
        _h.PreviewName = Ui.Txt("", Ui.FsCaption, UiTheme.Text1, FontWeights.SemiBold);
        _h.PreviewName.Margin = new Thickness(0, 8, 0, 0);
        _h.PreviewName.TextTrimming = TextTrimming.CharacterEllipsis;
        _h.PreviewName.TextWrapping = TextWrapping.NoWrap;
        pvp.Children.Add(_h.PreviewName);
        _h.PreviewMeta = Ui.Txt("", Ui.FsCaption, UiTheme.Text2, FontWeights.Normal);
        _h.PreviewMeta.Margin = new Thickness(0, 3, 0, 0);
        _h.PreviewMeta.TextTrimming = TextTrimming.CharacterEllipsis;
        _h.PreviewMeta.TextWrapping = TextWrapping.NoWrap;
        pvp.Children.Add(_h.PreviewMeta);
        _h.PreviewText = new TextBlock();
        _h.PreviewText.FontFamily = new FontFamily("Consolas, Microsoft YaHei UI");
        _h.PreviewText.FontSize = Ui.FsCaption;
        System.Windows.Media.TextOptions.SetTextFormattingMode(_h.PreviewText, System.Windows.Media.TextFormattingMode.Display);
        _h.PreviewText.Foreground = UiTheme.Text1;
        _h.PreviewText.Opacity = 0.90;
        _h.PreviewText.TextWrapping = TextWrapping.Wrap;
        _h.PreviewText.TextTrimming = TextTrimming.CharacterEllipsis;
        _h.PreviewText.MaxHeight = 260;
        _h.PreviewText.ClipToBounds = true;
        _h.PreviewText.Margin = new Thickness(0, 8, 0, 0);
        _h.PreviewText.Visibility = Visibility.Collapsed;
        pvp.Children.Add(_h.PreviewText);
        _h.PreviewBox.Child = pvp;
        // v45：预览改为独立 Popup，放到抽屉窗口左侧外部，不遮住抽屉里的卡片
        // v112: AllowsTransparency=true + 透明外框（留 14 DIP 透明边给柔影），彻底去掉矩形黑底
        _h.PreviewPop = new Popup();
        _h.PreviewPop.AllowsTransparency = true;
        _h.PreviewPop.StaysOpen = true;
        _h.PreviewPop.PopupAnimation = PopupAnimation.None;
        _h.PreviewPop.PlacementTarget = _h.ShellWindow;
        _h.PreviewPop.Placement = PlacementMode.Relative;
        _h.PreviewPop.IsHitTestVisible = false;
        _h.PreviewPop.Focusable = false;
        Border previewWrap = new Border();
        previewWrap.Background = Brushes.Transparent;
        previewWrap.Padding = new Thickness(PreviewController.PreviewShadowPad);
        previewWrap.IsHitTestVisible = false;
        previewWrap.Child = _h.PreviewBox;
        _h.PreviewPop.Child = previewWrap;

        _h.PreviewTimer = new DispatcherTimer();
        _h.PreviewTimer.Interval = TimeSpan.FromMilliseconds(500);
        _h.PreviewTimer.Tick += delegate { _h.PreviewTimer.Stop(); _h.ShowPreview(_h.PreviewItem); };
        // v112: dev-only 预览演示钩子（DESKDRAWER_HOVER_DEMO=<文件路径>），不设环境变量时零行为
        string __hoverDemo = Environment.GetEnvironmentVariable("DESKDRAWER_HOVER_DEMO");
        if (!string.IsNullOrEmpty(__hoverDemo)) _h.StartHoverDemo(__hoverDemo);
        _h.PreviewTimer.Tick += delegate { _h.PreviewTimer.Stop(); _h.ShowPreview(_h.PreviewItem); };
    }

    internal void BuildMiniBadge(Grid grid)
    {
        // 拖动挂件：拖动时抽屉原地让位，这里只显示缩略图 + 数量（不挡落点）
        _h.Mini = new Border();
        _h.Mini.CornerRadius = new CornerRadius(Ui.RCard);
        _h.Mini.Background = Ui.Br(LegacyHex.XF21A2130);
        _h.Mini.BorderBrush = Ui.Br(LegacyHex.X7FB4FF);
        _h.Mini.BorderThickness = new Thickness(1.5);
        _h.Mini.Padding = new Thickness(14);
        _h.Mini.HorizontalAlignment = HorizontalAlignment.Center;
        _h.Mini.VerticalAlignment = VerticalAlignment.Center;
        _h.Mini.Visibility = Visibility.Collapsed;
        _h.Mini.IsHitTestVisible = false;
        StackPanel miniSp = new StackPanel();
        miniSp.HorizontalAlignment = HorizontalAlignment.Center;
        _h.MiniImg = new Image();
        _h.MiniImg.Width = 56;
        _h.MiniImg.Height = 56;
        _h.MiniImg.Stretch = Stretch.Uniform;
        _h.MiniImg.HorizontalAlignment = HorizontalAlignment.Center;
        miniSp.Children.Add(_h.MiniImg);
        _h.MiniBadge = Ui.Txt("1 项", Ui.FsBodyS, Ui.Br(LegacyHex.X9FC4FF), FontWeights.SemiBold);
        _h.MiniBadge.HorizontalAlignment = HorizontalAlignment.Center;
        _h.MiniBadge.Margin = new Thickness(0, 6, 0, 0);
        miniSp.Children.Add(_h.MiniBadge);
        _h.MiniTitle = Ui.Txt("", Ui.FsLabel, Ui.Br(LegacyHex.XAEBDD3), FontWeights.Normal);
        _h.MiniTitle.HorizontalAlignment = HorizontalAlignment.Center;
        _h.MiniTitle.TextTrimming = TextTrimming.CharacterEllipsis;
        _h.MiniTitle.MaxWidth = 118;
        _h.MiniTitle.Margin = new Thickness(0, 2, 0, 0);
        miniSp.Children.Add(_h.MiniTitle);
        _h.Mini.Child = miniSp;
        Panel.SetZIndex(_h.Mini, 90);
        Grid.SetRow(_h.Mini, 4);
        grid.Children.Add(_h.Mini);
        for (int i = 0; i < 6; i++)
        {
            RowDefinition rd = new RowDefinition();
            if (i == 4) rd.Height = new GridLength(1, GridUnitType.Star);
            else rd.Height = GridLength.Auto;
            grid.RowDefinitions.Add(rd);
        }

        // v43 改名浮层：卡片上方 400 DIP 的输入框（不挤压网格）
        Border rnb = new Border();
        rnb.CornerRadius = new CornerRadius(12);
        rnb.Background = Ui.Br(LegacyHex.XFF161B25);
        rnb.BorderBrush = Ui.Br(LegacyHex.X33FFFFFF);
        rnb.BorderThickness = new Thickness(1);
        rnb.Padding = new Thickness(10, 9, 10, 8);
        rnb.Width = 400;
        rnb.HorizontalAlignment = HorizontalAlignment.Left;
        rnb.VerticalAlignment = VerticalAlignment.Top;
        rnb.Visibility = Visibility.Collapsed;
        Panel.SetZIndex(rnb, 120);
        Grid.SetRowSpan(rnb, 6);
        StackPanel rnSp = new StackPanel();
        _h.RenamePrompt = new TextBox();
        _h.RenamePrompt.FontSize = Ui.FsBodyS;
        _h.RenamePrompt.Height = 34;
        _h.RenamePrompt.MaxLength = 255;
        _h.RenamePrompt.Foreground = Ui.Br(LegacyHex.XEAF1FF);
        _h.RenamePrompt.Background = Ui.Br(LegacyHex.XFF1E2A3A);
        _h.RenamePrompt.BorderBrush = Ui.Br(LegacyHex.X7FB4FF);
        _h.RenamePrompt.BorderThickness = new Thickness(1);
        _h.RenamePrompt.Padding = new Thickness(6, 5, 6, 5);
        _h.RenamePrompt.CaretBrush = Ui.Br(LegacyHex.X9CC0FF);
        _h.RenamePrompt.VerticalContentAlignment = VerticalAlignment.Center;
        _h.RenamePrompt.TextChanged += delegate { _h.UpdateRenameCounter(); };
        _h.RenamePrompt.KeyDown += delegate(object s2, KeyEventArgs ke)
        {
            if (ke.Key == Key.Enter) { _h.CommitInlineRename(); ke.Handled = true; }
            else if (ke.Key == Key.Escape) { _h.CancelInlineRename(true); ke.Handled = true; }
        };
        _h.RenamePrompt.LostKeyboardFocus += delegate(object s2, KeyboardFocusChangedEventArgs kf)
        {
            if (_h.RenameBox == null || _h.RenameBox.Visibility != Visibility.Visible) return;
            _h.ShellWindow.Dispatcher.BeginInvoke(new Action(delegate
            {
                if (_h.ShellWindow.IsActive && _h.RenamingKey != null && _h.RenameBox.Visibility == Visibility.Visible) _h.CommitInlineRename();
            }), DispatcherPriority.Input);
        };
        rnSp.Children.Add(_h.RenamePrompt);
        Grid rnFoot = new Grid();
        rnFoot.Margin = new Thickness(2, 5, 2, 0);
        rnFoot.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        rnFoot.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        TextBlock rnHint = Ui.Txt("Enter 确定 · Esc 取消 · 只改主名，扩展名不动", Ui.FsCaption, Ui.Br(LegacyHex.X8FA0B8), FontWeights.Normal);
        rnFoot.Children.Add(rnHint);
        _h.RenameCounter = Ui.Txt("0/255", Ui.FsCaption, Ui.Br(LegacyHex.X9AABC4), FontWeights.Normal);
        _h.RenameCounter.HorizontalAlignment = HorizontalAlignment.Right;
        Grid.SetColumn(_h.RenameCounter, 1);
        rnFoot.Children.Add(_h.RenameCounter);
        rnSp.Children.Add(rnFoot);
        rnb.Child = rnSp;
        grid.Children.Add(rnb);
        _h.RenameBox = rnb;
    }

    internal void BuildRenameBox(Grid grid)
    {
        // v43 改名浮层：卡片上方 400 DIP 的输入框（不挤压网格）
        Border rnb = new Border();
        rnb.CornerRadius = new CornerRadius(12);
        rnb.Background = Ui.Br(LegacyHex.XFF161B25);
        rnb.BorderBrush = Ui.Br(LegacyHex.X33FFFFFF);
        rnb.BorderThickness = new Thickness(1);
        rnb.Padding = new Thickness(10, 9, 10, 8);
        rnb.Width = 400;
        rnb.HorizontalAlignment = HorizontalAlignment.Left;
        rnb.VerticalAlignment = VerticalAlignment.Top;
        rnb.Visibility = Visibility.Collapsed;
        Panel.SetZIndex(rnb, 120);
        Grid.SetRowSpan(rnb, 6);
        StackPanel rnSp = new StackPanel();
        _h.RenamePrompt = new TextBox();
        _h.RenamePrompt.FontSize = Ui.FsBodyS;
        _h.RenamePrompt.Height = 34;
        _h.RenamePrompt.MaxLength = 255;
        _h.RenamePrompt.Foreground = Ui.Br(LegacyHex.XEAF1FF);
        _h.RenamePrompt.Background = Ui.Br(LegacyHex.XFF1E2A3A);
        _h.RenamePrompt.BorderBrush = Ui.Br(LegacyHex.X7FB4FF);
        _h.RenamePrompt.BorderThickness = new Thickness(1);
        _h.RenamePrompt.Padding = new Thickness(6, 5, 6, 5);
        _h.RenamePrompt.CaretBrush = Ui.Br(LegacyHex.X9CC0FF);
        _h.RenamePrompt.VerticalContentAlignment = VerticalAlignment.Center;
        _h.RenamePrompt.TextChanged += delegate { _h.UpdateRenameCounter(); };
        _h.RenamePrompt.KeyDown += delegate(object s2, KeyEventArgs ke)
        {
            if (ke.Key == Key.Enter) { _h.CommitInlineRename(); ke.Handled = true; }
            else if (ke.Key == Key.Escape) { _h.CancelInlineRename(true); ke.Handled = true; }
        };
        _h.RenamePrompt.LostKeyboardFocus += delegate(object s2, KeyboardFocusChangedEventArgs kf)
        {
            if (_h.RenameBox == null || _h.RenameBox.Visibility != Visibility.Visible) return;
            _h.ShellWindow.Dispatcher.BeginInvoke(new Action(delegate
            {
                if (_h.ShellWindow.IsActive && _h.RenamingKey != null && _h.RenameBox.Visibility == Visibility.Visible) _h.CommitInlineRename();
            }), DispatcherPriority.Input);
        };
        rnSp.Children.Add(_h.RenamePrompt);
        Grid rnFoot = new Grid();
        rnFoot.Margin = new Thickness(2, 5, 2, 0);
        rnFoot.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        rnFoot.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        TextBlock rnHint = Ui.Txt("Enter 确定 · Esc 取消 · 只改主名，扩展名不动", Ui.FsCaption, Ui.Br(LegacyHex.X8FA0B8), FontWeights.Normal);
        rnFoot.Children.Add(rnHint);
        _h.RenameCounter = Ui.Txt("0/255", Ui.FsCaption, Ui.Br(LegacyHex.X9AABC4), FontWeights.Normal);
        _h.RenameCounter.HorizontalAlignment = HorizontalAlignment.Right;
        Grid.SetColumn(_h.RenameCounter, 1);
        rnFoot.Children.Add(_h.RenameCounter);
        rnSp.Children.Add(rnFoot);
        rnb.Child = rnSp;
        grid.Children.Add(rnb);
        _h.RenameBox = rnb;

        // header
        Grid header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        StackPanel left = new StackPanel();
        left.Children.Add(Ui.Txt("抽屉", Ui.FsTitle, Ui.Br(LegacyHex.XF4F8FF), FontWeights.SemiBold));
        header.Children.Add(left);

        StackPanel tools = new StackPanel();
        tools.Orientation = Orientation.Horizontal;
        tools.VerticalAlignment = VerticalAlignment.Top;
    }

}
