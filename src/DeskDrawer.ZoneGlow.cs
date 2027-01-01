using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

// v132-wb-foundation: four-zone ambient glow tokens, painted as large low-alpha radial gradients on a
// dedicated non-hit-testable Canvas UNDER the content (no strokes, no animation, no layout effect).
//   standard drawer : top-right nav (indigo) + current-page glow (app indigo / file amber / shelf teal) + footer action (lavender)
//   workbench       : top bar (indigo) + app column (indigo) + file column (amber) + shelf column (teal) + action bar (lavender)
// Peak alpha comes from the token itself (dark 0.10-0.18, light 0.06-0.10); gradient stops only reduce towards the rim.
sealed class ZoneGlowLayer
{
    public const double DarkPeakMin = 0.10, DarkPeakMax = 0.18, DarkPeakCap = 0.22;
    public const double LightPeakMin = 0.06, LightPeakMax = 0.10, LightPeakCap = 0.14;

    public readonly Canvas Layer = new Canvas();
    readonly Ellipse _nav = new Ellipse();
    readonly Ellipse _app = new Ellipse();
    readonly Ellipse _file = new Ellipse();
    readonly Ellipse _shelf = new Ellipse();
    readonly Ellipse _action = new Ellipse();
    public readonly bool WorkbenchMode;
    int _page;

    public ZoneGlowLayer(bool workbench)
    {
        WorkbenchMode = workbench;
        Layer.Name = workbench ? "wbZoneGlow" : "zoneGlow";
        Layer.IsHitTestVisible = false;
        Layer.ClipToBounds = true;
        Ellipse[] all = { _nav, _app, _file, _shelf, _action };
        for (int i = 0; i < all.Length; i++)
        {
            all[i].IsHitTestVisible = false;
            all[i].Stretch = Stretch.Fill;
            Layer.Children.Add(all[i]);
        }
        ApplyTheme();
        Layer.SizeChanged += delegate { Relayout(Layer.ActualWidth, Layer.ActualHeight); };
    }

    public static Color TokenColor(SolidColorBrush b)
    {
        return b == null ? Colors.Transparent : b.Color;
    }

    public static RadialGradientBrush Radial(Color c)
    {
        RadialGradientBrush br = new RadialGradientBrush();
        br.Center = new Point(0.5, 0.5);
        br.GradientOrigin = new Point(0.5, 0.5);
        br.RadiusX = 0.5;
        br.RadiusY = 0.5;
        br.GradientStops.Add(new GradientStop(Color.FromArgb(c.A, c.R, c.G, c.B), 0.0));
        br.GradientStops.Add(new GradientStop(Color.FromArgb((byte)Math.Round(c.A * 0.52), c.R, c.G, c.B), 0.5));
        br.GradientStops.Add(new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 1.0));
        br.Freeze();
        return br;
    }

    // Page glow in the standard drawer follows the current tab: 0 应用=靛蓝, 1 文件=琥珀, 2 收纳=青绿.
    public static string PageZoneRole(int tab)
    {
        if (tab == 1) return "ZoneFile";
        if (tab == 2) return "ZoneShelf";
        return "ZoneNav";
    }


    // Selftest policy: soft tokens stay inside the agreed peak windows (with the hard cap).

    public void SetPage(int tab)
    {
        if (_page == tab) { ApplyTheme(); return; }
        _page = tab;
        ApplyTheme();
    }

    public void ApplyTheme()
    {
        _nav.Fill = Radial(TokenColor(UiTheme.ZoneNav));
        _app.Fill = Radial(TokenColor(UiTheme.ZoneNav));
        _action.Fill = Radial(TokenColor(UiTheme.ZoneAction));
        if (WorkbenchMode)
        {
            _file.Fill = Radial(TokenColor(UiTheme.ZoneFile));
            _shelf.Fill = Radial(TokenColor(UiTheme.ZoneShelf));
            _app.Visibility = Visibility.Visible;
            _shelf.Visibility = Visibility.Visible;
        }
        else
        {
            string role = PageZoneRole(_page);
            SolidColorBrush pageBrush = role == "ZoneFile" ? UiTheme.ZoneFile : (role == "ZoneShelf" ? UiTheme.ZoneShelf : UiTheme.ZoneNav);
            _file.Fill = Radial(TokenColor(pageBrush));
            _app.Visibility = Visibility.Collapsed;
            _shelf.Visibility = Visibility.Collapsed;
        }
        _nav.Visibility = Visibility.Visible;
        _file.Visibility = Visibility.Visible;
        _action.Visibility = Visibility.Visible;
    }

    public void Relayout(double w, double h)
    {
        if (w < 10 || h < 10) return;
        if (WorkbenchMode)
        {
            // top bar band (indigo) behind brand / search
            Place(_nav, w * 0.66, h * 0.36, -w * 0.10, -h * 0.12);
            // left column 应用（靛蓝）
            Place(_app, w * 0.46, h * 0.98, -w * 0.04, h * 0.04);
            // middle column 文件（琥珀）
            Place(_file, w * 0.42, h * 0.98, w * 0.33, h * 0.04);
            // right column 收纳盒（青绿）
            Place(_shelf, w * 0.38, h * 0.98, w * 0.64, h * 0.04);
            // action bar band (lavender)
            Place(_action, w * 0.74, h * 0.36, w * 0.13, h * 0.74);
        }
        else
        {
            // top-right nav (indigo)
            Place(_nav, w * 0.95, h * 0.42, w * 0.50, -h * 0.08);
            // current page glow (large, from upper-left behind the cards)
            Place(_file, w * 1.18, h * 0.62, -w * 0.22, h * 0.16);
            // footer / action band (lavender)
            Place(_action, w * 1.00, h * 0.36, w * 0.22, h * 0.72);
        }
    }

    static void Place(Ellipse e, double w, double h, double left, double top)
    {
        e.Width = w;
        e.Height = h;
        Canvas.SetLeft(e, left);
        Canvas.SetTop(e, top);
    }
}
