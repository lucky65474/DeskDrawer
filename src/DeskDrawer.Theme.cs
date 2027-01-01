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


class DarkStripRenderer : WF.ToolStripProfessionalRenderer
{
    public DarkStripRenderer() : base()
    {
        RoundedEdges = false;
    }

    internal static D.Color DC(SolidColorBrush b)
    {
        Color c = b != null ? b.Color : Colors.Transparent;
        return D.Color.FromArgb(c.A, c.R, c.G, c.B);
    }

    internal static D.Color DC(SolidColorBrush b, byte alpha)
    {
        Color c = b != null ? b.Color : Colors.Transparent;
        return D.Color.FromArgb(alpha, c.R, c.G, c.B);
    }

    protected override void OnRenderToolStripBackground(WF.ToolStripRenderEventArgs e)
    {
        using (D.SolidBrush b = new D.SolidBrush(DC(UiTheme.Bg2)))
        {
            e.Graphics.FillRectangle(b, e.AffectedBounds);
        }
    }

    protected override void OnRenderToolStripBorder(WF.ToolStripRenderEventArgs e)
    {
    }

    protected override void OnRenderMenuItemBackground(WF.ToolStripItemRenderEventArgs e)
    {
        D.Color c = e.Item.Selected ? DC(UiTheme.HoverBg) : DC(UiTheme.Bg2);
        using (D.SolidBrush b = new D.SolidBrush(c))
        {
            e.Graphics.FillRectangle(b, new D.Rectangle(0, 0, e.Item.Width, e.Item.Height));
        }
    }

    protected override void OnRenderItemText(WF.ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = DC(UiTheme.Text1);
        base.OnRenderItemText(e);
    }

    protected override void OnRenderSeparator(WF.ToolStripSeparatorRenderEventArgs e)
    {
        using (D.Pen p = new D.Pen(DC(UiTheme.Line)))
        {
            e.Graphics.DrawLine(p, 10, e.Item.Height / 2, e.Item.Width - 10, e.Item.Height / 2);
        }
    }
}
