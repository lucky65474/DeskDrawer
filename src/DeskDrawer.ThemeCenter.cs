// v151: 主题中心覆盖层的薄转发壳（UI 实现在 ThemeCenterController.cs，L4）。
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

partial class DrawerWindow : IThemeCenterHost
{
    // 覆盖层通用小按钮（设置中心 / 智能集合收藏夹等仍在用；主题中心已自带 ActionButton）
    internal Border TcButton(string text, bool primary, Action act)
    {
        Border b = new Border();
        b.CornerRadius = new CornerRadius(Ui.RCtrl);
        b.Padding = new Thickness(10, 5, 10, 5);
        b.Margin = new Thickness(6, 0, 0, 0);
        b.Cursor = Cursors.Hand;
        b.Background = primary ? UiTheme.Accent : Brushes.Transparent;
        b.BorderBrush = primary ? UiTheme.Accent : UiTheme.Stroke;
        b.BorderThickness = new Thickness(1);
        b.Child = Ui.Txt(text, Ui.FsLabel, primary ? UiTheme.OnAccent : UiTheme.Text2,
            primary ? FontWeights.SemiBold : FontWeights.Normal);
        b.MouseEnter += delegate { Ui.HoverFade(b, 0.86, 110); };
        b.MouseLeave += delegate { Ui.HoverFade(b, 1.0, 150); };
        b.MouseLeftButtonUp += delegate
        {
            try { act(); }
            catch (Exception ex) { Log.Swallow(ex); }
        };
        Ui.PressFx(b);
        return b;
    }

    internal Border TcIconButton(string glyph, string tip, Action act)
    {
        Border b = new Border();
        b.Width = 28;
        b.Height = 28;
        b.CornerRadius = new CornerRadius(Ui.RCtrl);
        b.Background = Brushes.Transparent;
        b.Cursor = Cursors.Hand;
        b.ToolTip = tip;
        b.Child = Ui.Md(glyph, 13, UiTheme.Text2);
        b.MouseEnter += delegate { b.Background = UiTheme.HoverBg; };
        b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
        b.MouseLeftButtonUp += delegate
        {
            try { act(); }
            catch (Exception ex) { Log.Swallow(ex); }
        };
        Ui.PressFx(b);
        return b;
    }

    ThemeCenterController _tcCtl;

    ThemeCenterController ThemeCtl
    {
        get
        {
            if (_tcCtl == null) _tcCtl = new ThemeCenterController(this);
            return _tcCtl;
        }
    }

    internal void OpenThemeCenter() { ThemeCtl.Open(); }
    internal void OpenThemeCenterFromSettings() { ThemeCtl.OpenFromSettings(); }
    internal void CloseThemeCenter() { ThemeCtl.CloseSilently(); }

    bool IThemeCenterHost.IsUiThread { get { return Dispatcher.CheckAccess(); } }
    void IThemeCenterHost.PostToUi(Action act) { Dispatcher.BeginInvoke(act); }
    bool IThemeCenterHost.IsWorkbenchOpen() { return IsWorkbenchOpen(); }
    void IThemeCenterHost.CloseWorkbenchForReset() { CloseWorkbenchForReset(); }
    void IThemeCenterHost.ClosePlanForReset() { ClosePlanForReset(); }
    void IThemeCenterHost.AddOverlay(UIElement overlay) { AddOverlay(overlay); }
    void IThemeCenterHost.RemoveOverlayAnimated(UIElement overlay) { RemoveOverlayAnimated(overlay); }
    void IThemeCenterHost.OverlayOpenFx(UIElement overlay) { OverlayOpenFx(overlay); }
    void IThemeCenterHost.SwitchTheme(string id) { _app.SwitchTheme(id); }
    void IThemeCenterHost.ImportThemeDialog() { _app.ImportThemeDialog(); }
    void IThemeCenterHost.OpenThemesFolder() { _app.OpenThemesFolder(); }
    void IThemeCenterHost.ReturnToSettingsCenter() { OpenSettingsCenterFromTheme(); }
}
