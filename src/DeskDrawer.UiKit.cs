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


static class Ui
{
    // v67: 颜色刷缓存（每张卡片要几十次 Br 调用，原先每次都解析字符串并新建 brush）
    static readonly Dictionary<string, SolidColorBrush> _brCache = new Dictionary<string, SolidColorBrush>(StringComparer.Ordinal);
    static readonly object _brLock = new object();

    // v67b: 对照开关，DESKDRAWER_NOCACHE=1 时退回每次新建（用于 A/B 测量）
    static readonly bool _noCache = string.Equals(Environment.GetEnvironmentVariable("DESKDRAWER_NOCACHE"), "1", StringComparison.Ordinal);

    public static SolidColorBrush Br(string hex)
    {
        if (string.IsNullOrEmpty(hex)) hex = LegacyHex.X00000000;
        hex = ThemeManager.MapHex(hex);   // v105: legacy literal -> active theme role
        if (_noCache) return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        lock (_brLock)
        {
            SolidColorBrush hit;
            if (_brCache.TryGetValue(hex, out hit)) return hit;
            SolidColorBrush b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            if (_brCache.Count > 1024) _brCache.Clear();
            _brCache[hex] = b;
            return b;
        }
    }

    // v125b: frozen private copy of a shared theme brush, for Style setters and template SetValue.
    // WPF seals styles/templates and freezes Freezables they hold; sharing the live UiTheme instance there
    // would freeze it on first use and detach every earlier element from later live theme switches.
    internal static SolidColorBrush Fz(Brush b)
    {
        SolidColorBrush s = b as SolidColorBrush;
        if (s == null) { SolidColorBrush t = new SolidColorBrush(Colors.Transparent); t.Freeze(); return t; }
        SolidColorBrush c = new SolidColorBrush(s.Color);
        c.Freeze();
        return c;
    }

    // v105: called when the active theme changes; the next UI build re-populates the cache.
    public static void ResetThemeCaches()
    {
        lock (_brLock) { _brCache.Clear(); }
        _sbStyle = null;
        _tipStyle = null;
        _focusRingStyle = null;
    }

    public static TextBlock Txt(string text, double size, Brush fg, FontWeight weight)
    {
        TextBlock t = new TextBlock();
        t.Text = text;
        t.FontSize = size;
        t.Foreground = fg;
        t.FontWeight = weight;
        t.TextTrimming = TextTrimming.CharacterEllipsis;
        // v90: 数字一律等宽，翻动/对齐时不抖（ai-ui-detox 规则 7）
        System.Windows.Documents.Typography.SetNumeralAlignment(t, global::System.Windows.FontNumeralAlignment.Tabular);
        TextOptions.SetTextFormattingMode(t, TextFormattingMode.Display);   // v103: 像素对齐，避免 125% 缩放下发虚
        return t;
    }

    // v121 B3: 标准抽屉默认尺寸（DIP）；宽度三档 460/520/600（设置中心「抽屉宽度」）
    public const double DrawerWidth = 520, DrawerHeight = 900, DrawerWidthCompact = 460, DrawerWidthWide = 600;

    // v90: 圆角阶梯 12(卡/菜单/搜索) / 8(按钮/输入) / 6(菜单内行)；内 = 外 - pad
    // v147: radii live in UiMetrics (L0) so UiTheme.Set no longer references Ui; these forward for callers.
    public static double RCard { get { return UiMetrics.RCard; } set { UiMetrics.RCard = value; } }
    public static double RCtrl { get { return UiMetrics.RCtrl; } set { UiMetrics.RCtrl = value; } }
    public static double RRow { get { return UiMetrics.RRow; } set { UiMetrics.RRow = value; } }
    public static double RPanel { get { return UiMetrics.RPanel; } set { UiMetrics.RPanel = value; } }
    // P0-B2: 5-tier radius scale (4 / 8 / 12 / 16 / pill) + 7-tier type scale.
    public const double RXs = 4, RSm = 8, RMd = 12, RLg = 16, RPill = 999;
    public const double FsDisplay = 28, FsTitle = 20, FsSection = 16, FsWordmark = 15, FsBody = 14, FsBodyS = 13, FsLabel = 12, FsCaption = 11;
    public const double OverlayWidth = 488;   // v123: 覆盖层统一卡宽（设置/主题/计划/历史/集合/帮助/快速面板）

    static System.Windows.Style _focusRingStyle;
    // v121 B3: 键盘焦点环（2px UiTheme.FocusRing，圆角 RSm，外扩 3px；只在键盘聚焦时由 WPF 显示）
    public static System.Windows.Style FocusRingStyle()
    {
        if (_focusRingStyle != null) return _focusRingStyle;
        System.Windows.FrameworkElementFactory fe = new System.Windows.FrameworkElementFactory(typeof(Border));
        fe.SetValue(Border.MarginProperty, new Thickness(-3));
        fe.SetValue(Border.BorderBrushProperty, Fz(UiTheme.FocusRing));
        fe.SetValue(Border.BorderThicknessProperty, new Thickness(2));
        fe.SetValue(Border.CornerRadiusProperty, new CornerRadius(RSm));
        fe.SetValue(UIElement.SnapsToDevicePixelsProperty, true);
        System.Windows.Controls.ControlTemplate ct = new System.Windows.Controls.ControlTemplate(typeof(Control));
        ct.VisualTree = fe;
        ct.Seal();
        System.Windows.Style st = new System.Windows.Style(typeof(Control));
        st.Setters.Add(new Setter(Control.TemplateProperty, ct));
        st.Seal();
        _focusRingStyle = st;
        return st;
    }

    public static void Shadow(FrameworkElement el, double blur, double opacity, double depth)
    {
        el.Effect = new System.Windows.Media.Effects.DropShadowEffect
        {
            BlurRadius = blur, ShadowDepth = depth, Opacity = opacity,
            Color = Colors.Black, Direction = 270,
            RenderingBias = System.Windows.Media.Effects.RenderingBias.Performance
        };
    }

    public static void Pop(FrameworkElement el, double to, int ms)
    {
        ScaleTransform st = el.RenderTransform as ScaleTransform;
        if (st == null)
        {
            st = new ScaleTransform(1, 1);
            el.RenderTransform = st;
            el.RenderTransformOrigin = new Point(0.5, 0.5);
        }
        System.Windows.Media.Animation.DoubleAnimation a =
            new System.Windows.Media.Animation.DoubleAnimation(to, TimeSpan.FromMilliseconds(ms));
        a.EasingFunction = new System.Windows.Media.Animation.QuadraticEase
            { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut };
        st.BeginAnimation(ScaleTransform.ScaleXProperty, a);
        st.BeginAnimation(ScaleTransform.ScaleYProperty, a);
    }

    public static void FadeIn(FrameworkElement el, int ms)
    {
        System.Windows.Media.Animation.DoubleAnimation a =
            new System.Windows.Media.Animation.DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(ms));
        a.EasingFunction = new System.Windows.Media.Animation.QuadraticEase
            { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut };
        el.BeginAnimation(UIElement.OpacityProperty, a);
    }

    // v107d: click feedback (glass bottom-nav reference) — press scales 0.94 in 90ms, release springs back in 120ms.
    // Pure RenderTransform (no layout), respects the system reduce-animations setting, leaves click handlers intact.
    public static void PressFx(FrameworkElement el)
    {
        if (el == null) return;
        ClickRipple.Attach(el);   // v132: shared water ripple on top of the existing press scale
        bool down = false;
        el.MouseLeftButtonDown += delegate
        {
            if (!System.Windows.SystemParameters.ClientAreaAnimation || Fx.ReducedMotion) return;
            down = true;
            PressScale(el, Fx.PressDown, 90);
        };
        el.MouseLeftButtonUp += delegate
        {
            if (!down) return;
            down = false;
            PressScale(el, 1.0, 140);
        };
        el.MouseLeave += delegate
        {
            if (!down) return;
            down = false;
            PressScale(el, 1.0, 140);
        };
        el.LostMouseCapture += delegate
        {
            if (!down) return;
            down = false;
            PressScale(el, 1.0, 140);
        };
    }

    // v222: hover opacity transition — same easing language as PressFx, fully reduced-motion aware.
    public static void HoverFade(FrameworkElement el, double target, int ms)
    {
        if (el == null) return;
        if (Fx.ReducedMotion || !System.Windows.SystemParameters.ClientAreaAnimation)
        {
            el.BeginAnimation(UIElement.OpacityProperty, null);
            el.Opacity = target;
            return;
        }
        System.Windows.Media.Animation.DoubleAnimation a =
            new System.Windows.Media.Animation.DoubleAnimation(el.Opacity, target, TimeSpan.FromMilliseconds(ms));
        a.EasingFunction = new System.Windows.Media.Animation.QuadraticEase
            { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut };
        el.BeginAnimation(UIElement.OpacityProperty, a);
    }

    static void PressScale(FrameworkElement el, double to, int ms)
    {
        System.Windows.Media.ScaleTransform st = el.RenderTransform as System.Windows.Media.ScaleTransform;
        if (st == null)
        {
            st = new System.Windows.Media.ScaleTransform(1, 1);
            el.RenderTransform = st;
            el.RenderTransformOrigin = new Point(0.5, 0.5);
        }
        System.Windows.Media.Animation.DoubleAnimation a =
            new System.Windows.Media.Animation.DoubleAnimation(to, TimeSpan.FromMilliseconds(ms));
        if (to < 1.0)
        {
            a.EasingFunction = new System.Windows.Media.Animation.QuadraticEase
                { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut };
        }
        else
        {
            // v110: 释放时轻微回弹（BackEase 过冲）
            System.Windows.Media.Animation.BackEase bk = new System.Windows.Media.Animation.BackEase();
            bk.Amplitude = 0.3;
            bk.EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut;
            a.EasingFunction = bk;
        }
        st.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleXProperty, a);
        st.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty, a);
    }

    static readonly string[] GlyphKeys = new string[]
    {
        "打开所在文件夹", "打开方式", "打开", "复制路径", "复制到", "复制", "剪切", "粘贴",
        "重命名", "清空回收站", "删除", "属性", "解压", "压缩", "移动到", "标签",
        "取消置顶", "置顶", "上移", "下移", "升序", "降序", "统计容量", "新建", "排序",
        "撤销", "勾选", "取消勾选", "进入多选", "归到", "恢复自动归类", "名称", "类型", "大小", "修改时间"
    };
    static readonly string[] GlyphCodes = new string[]
    {
        "\uE838", "\uE8A7", "\uE8E5", "\uE8C8", "\uE8C8", "\uE8C8", "\uE8C6", "\uE77F",
        "\uE8AC", "\uE74D", "\uE74D", "\uE946", "\uE838", "\uE8B7", "\uE8DE", "\uE790",
        "\uE718", "\uE718", "\uE74A", "\uE74B", "\uE74A", "\uE74B", "\uE9D9", "\uE710", "\uE8CB",
        "\uE7A7", "\uE73E", "\uE73E", "\uE73E", "\uE8A5", "\uE893", "\uE8A5", "\uE8B7", "\uE7C3", "\uE916"
    };

    // P0-B2: 原 Ui.Glyph 自动匹配改为菜单图标码（Fluent/MDL2 码位），不再拼字符图标。
    public static string MenuIconCode(string text)
    {
        if (text == null) return "";
        string t = text.Trim();
        while (t.Length > 0 && (t[0] == '\u2713' || t[0] == ' ')) t = t.Substring(1);
        for (int i = 0; i < GlyphKeys.Length; i++)
            if (t.StartsWith(GlyphKeys[i], StringComparison.Ordinal)) return GlyphCodes[i];
        return "";
    }

    public static ContextMenu NewMenu()
    {
        ContextMenu cm = new ContextMenu();
        cm.Background = UiTheme.Bg2;
        cm.Foreground = UiTheme.Text1;
        cm.BorderBrush = UiTheme.Stroke;
        cm.BorderThickness = new Thickness(1);
        cm.Padding = new Thickness(3);
        cm.MinWidth = 200;
        cm.HasDropShadow = false;
        cm.FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI");
        ControlTemplate ct = new ControlTemplate(typeof(ContextMenu));
        FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
        bd.SetValue(Border.BackgroundProperty, Fz(UiTheme.Bg2));
        bd.SetValue(Border.BorderBrushProperty, Fz(UiTheme.Stroke));
        bd.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(Ui.RMd));
        FrameworkElementFactory sv = new FrameworkElementFactory(typeof(ScrollViewer));
        sv.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Hidden);
        sv.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled);
        sv.SetValue(ScrollViewer.PaddingProperty, new Thickness(4));
        sv.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter)));
        bd.AppendChild(sv);
        ct.VisualTree = bd;
        cm.Template = ct;
        // v103: 菜单去掉投影和半透明底（会让文字发虚），清晰优先

        // 条目：图标列 + 文字 + 整行悬停高亮
        ControlTemplate mit = new ControlTemplate(typeof(MenuItem));
        FrameworkElementFactory row = new FrameworkElementFactory(typeof(Border));
        row.SetValue(Border.CornerRadiusProperty, new CornerRadius(Ui.RSm));
        row.SetValue(Border.MarginProperty, new Thickness(2, 1, 2, 1));
        row.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(MenuItem.BackgroundProperty));
        FrameworkElementFactory dock = new FrameworkElementFactory(typeof(DockPanel));
        FrameworkElementFactory ic = new FrameworkElementFactory(typeof(TextBlock));
        ic.SetValue(TextBlock.FontFamilyProperty, new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"));
        ic.SetValue(TextBlock.FontSizeProperty, Ui.FsLabel);
        ic.SetValue(TextBlock.ForegroundProperty, Fz(UiTheme.AccentText));
        ic.SetValue(TextBlock.WidthProperty, 24.0);
        ic.SetValue(TextBlock.TextAlignmentProperty, TextAlignment.Center);
        ic.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
        ic.SetValue(TextBlock.TextProperty, new TemplateBindingExtension(FrameworkElement.TagProperty));
        ic.SetValue(DockPanel.DockProperty, Dock.Left);
        FrameworkElementFactory hd = new FrameworkElementFactory(typeof(ContentPresenter));
        hd.SetValue(ContentPresenter.ContentSourceProperty, "Header");
        hd.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
        hd.SetValue(ContentPresenter.MarginProperty, new Thickness(0, 7, 10, 7));
        dock.AppendChild(ic);
        FrameworkElementFactory subArrow = new FrameworkElementFactory(typeof(TextBlock));
        subArrow.Name = "subArrow";
        subArrow.SetValue(TextBlock.FontFamilyProperty, new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"));
        subArrow.SetValue(TextBlock.FontSizeProperty, 9.0);
        subArrow.SetValue(TextBlock.ForegroundProperty, Fz(UiTheme.Text3));
        subArrow.SetValue(TextBlock.TextProperty, "\uE76C");
        subArrow.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
        subArrow.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 4, 0));
        subArrow.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed);
        subArrow.SetValue(DockPanel.DockProperty, Dock.Right);
        dock.AppendChild(subArrow);
        dock.AppendChild(hd);
        row.AppendChild(dock);

        // 子菜单：原生 Popup（属于同一个 ContextMenu，父菜单不会被关掉）
        FrameworkElementFactory wrap = new FrameworkElementFactory(typeof(Grid));
        FrameworkElementFactory pop = new FrameworkElementFactory(typeof(Popup));
        pop.SetValue(Popup.PlacementProperty, PlacementMode.Right);
        pop.SetValue(Popup.AllowsTransparencyProperty, false);
        pop.SetValue(Popup.StaysOpenProperty, true);
        pop.SetValue(Popup.PopupAnimationProperty, PopupAnimation.None);
        pop.SetValue(Popup.HorizontalOffsetProperty, 2.0);
        pop.SetValue(Popup.VerticalOffsetProperty, -6.0);
        pop.SetValue(Popup.IsOpenProperty, new TemplateBindingExtension(MenuItem.IsSubmenuOpenProperty));
        FrameworkElementFactory subbd = new FrameworkElementFactory(typeof(Border));
        subbd.SetValue(Border.BackgroundProperty, Fz(UiTheme.Bg2));
        subbd.SetValue(Border.BorderBrushProperty, Fz(UiTheme.Stroke));
        subbd.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        subbd.SetValue(Border.CornerRadiusProperty, new CornerRadius(Ui.RMd));
        subbd.SetValue(Border.PaddingProperty, new Thickness(4));
        subbd.SetValue(Border.MarginProperty, new Thickness(4, 0, 0, 0));
        subbd.SetValue(FrameworkElement.MinWidthProperty, 200.0);
        FrameworkElementFactory subsv = new FrameworkElementFactory(typeof(ScrollViewer));
        subsv.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Hidden);
        subsv.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled);
        subsv.SetValue(ScrollViewer.PaddingProperty, new Thickness(4));
        subsv.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter)));
        subbd.AppendChild(subsv);
        pop.AppendChild(subbd);
        wrap.AppendChild(row);
        wrap.AppendChild(pop);
        mit.VisualTree = wrap;
        Trigger tsub = new Trigger();
        tsub.Property = ItemsControl.HasItemsProperty;
        tsub.Value = true;
        tsub.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "subArrow"));
        mit.Triggers.Add(tsub);

        Style st = new Style(typeof(MenuItem));
        st.Setters.Add(new Setter(MenuItem.TemplateProperty, mit));
        st.Setters.Add(new Setter(MenuItem.ForegroundProperty, Fz(UiTheme.Text1)));
        st.Setters.Add(new Setter(MenuItem.BackgroundProperty, Brushes.Transparent));
        st.Setters.Add(new Setter(MenuItem.PaddingProperty, new Thickness(0)));
        st.Setters.Add(new Setter(MenuItem.FontSizeProperty, Ui.FsLabel));
        st.Setters.Add(new Setter(MenuItem.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
        Trigger tr = new Trigger();
        tr.Property = MenuItem.IsHighlightedProperty;
        tr.Value = true;
        tr.Setters.Add(new Setter(MenuItem.BackgroundProperty, Fz(UiTheme.HoverBg)));
        st.Triggers.Add(tr);
        Trigger tdis = new Trigger();
        tdis.Property = MenuItem.IsEnabledProperty;
        tdis.Value = false;
        tdis.Setters.Add(new Setter(MenuItem.ForegroundProperty, Br(LegacyHex.X66FFFFFF)));
        st.Triggers.Add(tdis);
        cm.Resources.Add(typeof(MenuItem), st);

        Style sep = new Style(typeof(Separator));
        sep.Setters.Add(new Setter(Separator.MarginProperty, new Thickness(12, 4, 12, 4)));
        sep.Setters.Add(new Setter(Separator.HeightProperty, 1.0));
        sep.Setters.Add(new Setter(Separator.BackgroundProperty, Fz(UiTheme.Stroke)));
        cm.Resources.Add(typeof(Separator), sep);
        cm.Resources[typeof(ScrollBar)] = DarkScrollBarStyle();
        return cm;
    }

    // P0-B2: unified Fluent Icons entry. Sizes are restricted to the icon scale 14/16/18/20/24/32.
    public static TextBlock Icon(string code, double size, Brush fg)
    {
        if (size != 14 && size != 16 && size != 18 && size != 20 && size != 24 && size != 32) size = 16;
        return Md(code, size, fg);
    }

    // v80: 图标 TextBlock；P0-B2 改 Fluent Icons（带 MDL2 回退）
    public static TextBlock Md(string code, double size, Brush fg)
    {
        TextBlock t = new TextBlock();
        t.Text = code;
        t.FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        t.FontSize = size;
        t.Foreground = fg;
        t.VerticalAlignment = VerticalAlignment.Center;
        t.IsHitTestVisible = false;
        return t;
    }

    // v80: 深色极简滚动条——隐藏箭头按钮、透明轨道、6px 圆角滑块，挂到元素资源上即时生效
    static Style _sbStyle;

    public static void DarkScrollBars(FrameworkElement host)
    {
        if (host == null) return;
        host.Resources[typeof(ScrollBar)] = DarkScrollBarStyle();
    }

    public static Style DarkScrollBarStyle()
    {
        if (_sbStyle != null) return _sbStyle;
        // v80.2: 命中区 12px（好拖）与视觉宽度 4px（细胶囊）解耦；Thumb 用 4px 外扩边距居中
        string vs = @"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                 xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
                 TargetType='ScrollBar'>
  <Grid x:Name='g' Background='" + LegacyHex.X01000000 + @"'>
    <Track x:Name='PART_Track' Orientation='{TemplateBinding Orientation}' Focusable='False'>
      <Track.Minimum>
        <Binding Path='Minimum' RelativeSource='{RelativeSource TemplatedParent}' Mode='OneWay'/>
      </Track.Minimum>
      <Track.Maximum>
        <Binding Path='Maximum' RelativeSource='{RelativeSource TemplatedParent}' Mode='OneWay'/>
      </Track.Maximum>
      <Track.ViewportSize>
        <Binding Path='ViewportSize' RelativeSource='{RelativeSource TemplatedParent}' Mode='OneWay'/>
      </Track.ViewportSize>
      <Track.Value>
        <Binding Path='Value' RelativeSource='{RelativeSource TemplatedParent}' Mode='TwoWay'/>
      </Track.Value>
      <Track.DecreaseRepeatButton>
        <RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Background='Transparent'
                      Focusable='False' IsTabStop='False'/>
      </Track.DecreaseRepeatButton>
      <Track.IncreaseRepeatButton>
        <RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Background='Transparent'
                      Focusable='False' IsTabStop='False'/>
      </Track.IncreaseRepeatButton>
      <Track.Thumb>
        <Thumb MinHeight='30' MinWidth='30' Focusable='False' Cursor='Hand'>
          <Thumb.Template>
            <ControlTemplate TargetType='Thumb'>
              <Border x:Name='thumb' Margin='4.5' CornerRadius='" + Ui.RXs + @"' Background='" + LegacyHex.X33FFFFFF + @"'/>
              <ControlTemplate.Triggers>
                <Trigger Property='IsMouseOver' Value='True'>
                  <Setter TargetName='thumb' Property='Margin' Value='3'/>
                  <Setter TargetName='thumb' Property='CornerRadius' Value='" + Ui.RXs + @"'/>
                  <Setter TargetName='thumb' Property='Background' Value='" + LegacyHex.X80FFFFFF + @"'/>
                </Trigger>
                <Trigger Property='IsDragging' Value='True'>
                  <Setter TargetName='thumb' Property='Margin' Value='3'/>
                  <Setter TargetName='thumb' Property='CornerRadius' Value='" + Ui.RXs + @"'/>
                  <Setter TargetName='thumb' Property='Background' Value='" + LegacyHex.XB3DCE9FF + @"'/>
                </Trigger>
              </ControlTemplate.Triggers>
            </ControlTemplate>
          </Thumb.Template>
        </Thumb>
      </Track.Thumb>
    </Track>
  </Grid>
  <ControlTemplate.Triggers>
    <Trigger Property='Orientation' Value='Vertical'>
      <Setter TargetName='PART_Track' Property='IsDirectionReversed' Value='True'/>
    </Trigger>
  </ControlTemplate.Triggers>
</ControlTemplate>";
        ControlTemplate tmpl = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(vs);

        Style st = new Style(typeof(ScrollBar));
        st.Setters.Add(new Setter(ScrollBar.TemplateProperty, tmpl));
        st.Setters.Add(new Setter(ScrollBar.BackgroundProperty, Brushes.Transparent));
        st.Setters.Add(new Setter(ScrollBar.BorderThicknessProperty, new Thickness(0)));
        st.Setters.Add(new Setter(ScrollBar.FocusableProperty, false));
        st.Setters.Add(new Setter(ScrollBar.WidthProperty, 12.0));

        Trigger ht = new Trigger();
        ht.Property = ScrollBar.OrientationProperty;
        ht.Value = Orientation.Horizontal;
        ht.Setters.Add(new Setter(ScrollBar.WidthProperty, double.NaN));
        ht.Setters.Add(new Setter(ScrollBar.HeightProperty, 12.0));
        ht.Setters.Add(new Setter(ScrollBar.MarginProperty, new Thickness(4, 0, 4, 2)));
        st.Triggers.Add(ht);

        Trigger vt = new Trigger();
        vt.Property = ScrollBar.OrientationProperty;
        vt.Value = Orientation.Vertical;
        vt.Setters.Add(new Setter(ScrollBar.HeightProperty, double.NaN));
        vt.Setters.Add(new Setter(ScrollBar.MarginProperty, new Thickness(0, 6, 3, 6)));
        st.Triggers.Add(vt);

        st.Seal();
        _sbStyle = st;
        return st;
    }

    // v105 batch 1: themed tooltip (dark/light via UiTheme, rounded, no white system chrome)
    static Style _tipStyle;
    public static Style ToolTipStyle()
    {
        if (_tipStyle != null) return _tipStyle;
        string x = @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ToolTip'>
  <Border Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='8' Padding='{TemplateBinding Padding}'>
    <ContentPresenter/>
  </Border>
</ControlTemplate>";
        Style st = new Style(typeof(ToolTip));
        st.Setters.Add(new Setter(ToolTip.TemplateProperty, (ControlTemplate)System.Windows.Markup.XamlReader.Parse(x)));
        st.Setters.Add(new Setter(ToolTip.BackgroundProperty, Fz(UiTheme.Bg2)));
        st.Setters.Add(new Setter(ToolTip.ForegroundProperty, Fz(UiTheme.Text1)));
        st.Setters.Add(new Setter(ToolTip.BorderBrushProperty, Fz(UiTheme.Stroke)));
        st.Setters.Add(new Setter(ToolTip.BorderThicknessProperty, new Thickness(1)));
        st.Setters.Add(new Setter(ToolTip.PaddingProperty, new Thickness(9, 5, 9, 5)));   // v112: 收紧
        st.Setters.Add(new Setter(FrameworkElement.MaxWidthProperty, 360.0));              // v112: 长提示换行，不再拉出宽大黑条
        st.Setters.Add(new Setter(ToolTip.FontSizeProperty, Ui.FsLabel));
        st.Setters.Add(new Setter(ToolTip.FontFamilyProperty, new FontFamily("Segoe UI Variable Text, Microsoft YaHei UI, Segoe UI")));
        st.Setters.Add(new Setter(ToolTip.HasDropShadowProperty, false));
        st.Seal();
        _tipStyle = st;
        return st;
    }

    // v223: overlay panels use a full-size transparent host Grid above the scrim for centering the card.
    // That Grid is hit-testable and would otherwise swallow clicks outside the card, so the dim's
    // close handler never fires. Attach the dismiss handler on the host itself: close only when the
    // original hit target is the host (i.e. the empty area outside the card).
    internal static void DismissOnOutsideClick(FrameworkElement host, Action close)
    {
        if (host == null || close == null) return;
        host.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
        {
            if (!ReferenceEquals(e.OriginalSource, host)) return;
            e.Handled = true;
            close();
        };
    }
}
