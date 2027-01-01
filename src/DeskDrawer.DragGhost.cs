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


/// <summary>拖动时跟着鼠标的小虚影（无边框、不抢焦点、点击穿透）</summary>
class DragGhost : Window
{
    public DragGhost(FrameworkElement content)
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        Topmost = true;
        IsHitTestVisible = false;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        Left = -4000;
        Top = -4000;
        Content = content;
    }

    /// <summary>v217: 统一构建拖动虚影（抽屉 OLE 拖拽与工作台内部拖拽共用同一视觉）</summary>
    public static DragGhost Build(FileItem it, int count, out TextBlock sub)
    {
        Border card = new Border();
        card.CornerRadius = new CornerRadius(Ui.RLg);
        card.Background = Ui.Br(LegacyHex.XF00B1220);
        card.BorderBrush = Ui.Br(LegacyHex.X40FFFFFF);
        card.BorderThickness = new Thickness(1);
        card.Padding = new Thickness(9, 7, 14, 7);
        DropShadowEffect dse = new DropShadowEffect();
        dse.BlurRadius = 22; dse.ShadowDepth = 2; dse.Opacity = 0.55; dse.Color = Colors.Black;
        card.Effect = dse;

        StackPanel sp = new StackPanel();
        sp.Orientation = Orientation.Horizontal;

        Border thumb = new Border();
        thumb.Width = 32; thumb.Height = 32;
        thumb.CornerRadius = new CornerRadius(8);
        thumb.Background = Ui.Br(LegacyHex.X14FFFFFF);
        thumb.BorderBrush = Ui.Br(LegacyHex.X1FFFFFFF);
        thumb.BorderThickness = new Thickness(1);
        thumb.Margin = new Thickness(0, 0, 9, 0);
        Image img = new Image();
        img.Width = 20; img.Height = 20;
        img.Stretch = Stretch.Uniform;
        try { img.Source = Icons.Get(it.Virtual != null ? it.Virtual : it.Path); }
        catch (Exception __ex) { Log.Swallow(__ex); }
        thumb.Child = img;
        sp.Children.Add(thumb);

        StackPanel col = new StackPanel();
        col.VerticalAlignment = VerticalAlignment.Center;
        TextBlock tx = Ui.Txt(it.DisplayName, Ui.FsLabel, Ui.Br(LegacyHex.XF2F6FD), FontWeights.Normal);
        tx.MaxWidth = 210;
        tx.TextTrimming = TextTrimming.CharacterEllipsis;
        col.Children.Add(tx);
        sub = Ui.Txt(count > 1 ? ("共 " + count + " 项") : "", Ui.FsLabel, Ui.Br(LegacyHex.X9AABC4), FontWeights.Normal);
        sub.Margin = new Thickness(0, 1, 0, 0);
        if (string.IsNullOrEmpty(sub.Text)) sub.Visibility = Visibility.Collapsed;
        col.Children.Add(sub);
        sp.Children.Add(col);

        card.Child = sp;
        return new DragGhost(card);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        try
        {
            IntPtr h = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            int ex = W.GetWindowLong(h, -20);
            W.SetWindowLong(h, -20, ex | 0x08000000 | 0x00000080);   // NOACTIVATE | TOOLWINDOW
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

    public void Follow()
    {
        try
        {
            System.Drawing.Point p = System.Windows.Forms.Cursor.Position;
            double scale = 1.0;
            PresentationSource src = PresentationSource.FromVisual(this);
            if (src != null) scale = src.CompositionTarget.TransformToDevice.M11;
            Left = p.X / scale + 14;
            Top = p.Y / scale + 10;
            if (Environment.GetEnvironmentVariable("DESKDRAWER_QA_GHOST") == "1")
                Log.Write("ghost follow x=" + (int)Math.Round(Left) + " y=" + (int)Math.Round(Top));
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }
}
