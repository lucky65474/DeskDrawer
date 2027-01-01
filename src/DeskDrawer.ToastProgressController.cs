// v184-toastctl: 进度浮层 + 抽屉内 toast（从 Part.Win.cs 拆出的 L4 控制器，纯壳控制器化）
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

sealed class ToastProgressController
{
    IToastProgressHost _h;
    internal ToastProgressController(IToastProgressHost h) { _h = h; }

internal void BuildProgressPanel()
    {
        Border b = new Border();
        b.Background = UiTheme.Bg2;
        b.BorderBrush = Ui.Br(LegacyHex.X7FB4FF);
        b.BorderThickness = new Thickness(1);
        b.CornerRadius = new CornerRadius(Ui.RMd);
        b.Padding = new Thickness(12, 9, 12, 9);
        b.Margin = new Thickness(0, 0, 0, 34);
        b.VerticalAlignment = VerticalAlignment.Bottom;
        b.HorizontalAlignment = HorizontalAlignment.Stretch;
        b.Visibility = Visibility.Collapsed;
        b.IsHitTestVisible = true;
        Panel.SetZIndex(b, 200);
        Grid.SetRowSpan(b, 6);
        Grid g = new Grid();
        g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _h.ProgText = Ui.Txt("", Ui.FsCaption, Ui.Br(LegacyHex.XEAF1FF), FontWeights.SemiBold);
        _h.ProgText.TextTrimming = TextTrimming.CharacterEllipsis;
        g.Children.Add(_h.ProgText);
        _h.ProgCancel = Ui.Txt("取消", Ui.FsCaption, UiTheme.Danger, FontWeights.SemiBold);
        _h.ProgCancel.HorizontalAlignment = HorizontalAlignment.Right;
        _h.ProgCancel.Cursor = System.Windows.Input.Cursors.Hand;
        _h.ProgCancel.Margin = new Thickness(10, 0, 0, 0);
        _h.ProgCancel.MouseLeftButtonUp += delegate
        {
            _h.ProgCancelReq = true;
            if (_h.ProgKind == "unzip" || _h.ProgKind == "zip") Arc.Cancel();
            if (_h.ProgCancel != null) _h.ProgCancel.Text = "取消中…";
        };
        Grid.SetColumn(_h.ProgCancel, 1);
        g.Children.Add(_h.ProgCancel);
        _h.ProgBar = new ProgressBar();
        _h.ProgBar.Height = 7;
        _h.ProgBar.Margin = new Thickness(0, 8, 0, 0);
        _h.ProgBar.Minimum = 0;
        _h.ProgBar.Maximum = 100;
        _h.ProgBar.Foreground = Ui.Br(LegacyHex.X7FB4FF);
        _h.ProgBar.Background = Ui.Br(LegacyHex.X33FFFFFF);
        _h.ProgBar.BorderThickness = new Thickness(0);
        Grid.SetRow(_h.ProgBar, 1);
        Grid.SetColumnSpan(_h.ProgBar, 2);
        g.Children.Add(_h.ProgBar);
        b.Child = g;
        _h.Prog = b;
        _h.RootGrid.Children.Add(b);
    }

/// <summary>抽屉内浮层提示：大号两行 + 左侧色条，默认 4 秒后收起，不阻塞操作</summary>
internal void ShowToast(string msg, int ms = 3000, string sub = null)
    {
        if (string.IsNullOrEmpty(msg)) return;
        try
        {
            if (_h.Toast == null)
            {
                _h.ToastSub = Ui.Txt("", Ui.FsLabel, UiTheme.AccentText, FontWeights.Normal);
                _h.ToastSub.Margin = new Thickness(0, 3, 0, 0);
                _h.ToastSub.TextWrapping = TextWrapping.NoWrap;
                _h.ToastSub.Visibility = Visibility.Collapsed;
                _h.ToastText = Ui.Txt("", Ui.FsSection, Ui.Br(LegacyHex.XFFFFFF), FontWeights.SemiBold);
                _h.ToastText.TextWrapping = TextWrapping.NoWrap;
                StackPanel stack = new StackPanel();
                stack.Children.Add(_h.ToastText);
                stack.Children.Add(_h.ToastSub);
                _h.ToastAccent = new Border();
                _h.ToastAccent.Width = 4;
                _h.ToastAccent.CornerRadius = new CornerRadius(Ui.RXs);
                _h.ToastAccent.Background = UiTheme.Accent;
                _h.ToastAccent.Margin = new Thickness(0, 1, 12, 1);
                DockPanel dp = new DockPanel();
                dp.LastChildFill = true;
                dp.Children.Add(_h.ToastAccent);
                dp.Children.Add(stack);
                _h.Toast = new Border();
                _h.Toast.Background = UiTheme.Bg2;   // v103: 不透明底，文字不发虚
                _h.Toast.BorderBrush = UiTheme.Stroke;
                _h.Toast.BorderThickness = new Thickness(1.5);
                _h.Toast.CornerRadius = new CornerRadius(Ui.RMd);
                _h.Toast.Padding = new Thickness(16, 11, 22, 12);
                _h.Toast.HorizontalAlignment = HorizontalAlignment.Center;
                _h.Toast.VerticalAlignment = VerticalAlignment.Bottom;
                _h.Toast.Margin = new Thickness(0, 0, 0, 92);
                _h.Toast.IsHitTestVisible = false;
                _h.Toast.Visibility = Visibility.Collapsed;
                _h.Toast.Opacity = 1;
                _h.Toast.Child = dp;
                Panel.SetZIndex(_h.Toast, 310);   // v132: 压过工作台（Z200）
                Grid.SetRowSpan(_h.Toast, 6);
                _h.RootGrid.Children.Add(_h.Toast);
            }
            _h.ToastText.Text = msg;
            if (_h.ToastSub != null)
            {
                _h.ToastSub.Text = sub ?? "";
                _h.ToastSub.Visibility = string.IsNullOrEmpty(sub) ? Visibility.Collapsed : Visibility.Visible;
            }
            _h.Toast.Opacity = 1;
            _h.Toast.Visibility = Visibility.Visible;
            if (_h.ToastTimer == null)
            {
                _h.ToastTimer = new DispatcherTimer();
                _h.ToastTimer.Tick += delegate
                {
                    _h.ToastTimer.Stop();
                    if (_h.Toast != null) _h.Toast.Visibility = Visibility.Collapsed;
                };
            }
            _h.ToastTimer.Stop();
            _h.ToastTimer.Interval = TimeSpan.FromMilliseconds(ms);
            _h.ToastTimer.Start();
            Log.Write("toast " + msg + (string.IsNullOrEmpty(sub) ? "" : " | " + sub));
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }
}
