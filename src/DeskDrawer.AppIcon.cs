// DeskDrawer.AppIcon.cs — 应用图标从嵌入资源读取（exe / 托盘 / 窗口共用）
using System;
using System.Drawing;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using D = System.Drawing;

static class AppIcon
{
    public const string ResourceName = "DeskDrawer.ico";

    internal static D.Icon LoadAppIcon(int size)
    {
        try
        {
            using (Stream s = typeof(AppIcon).Assembly.GetManifestResourceStream(ResourceName))
            {
                if (s == null) return null;
                if (size > 0) return new D.Icon(s, size, size);
                return new D.Icon(s);
            }
        }
        catch (Exception ex)
        {
            Log.Write("app icon load fail " + ex.Message);
            return null;
        }
    }

    internal static ImageSource LoadAppWindowIcon()
    {
        try
        {
            using (D.Icon ico = LoadAppIcon(64))
            {
                if (ico == null) return null;
                BitmapSource src = Imaging.CreateBitmapSourceFromHIcon(ico.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                src.Freeze();
                return src;
            }
        }
        catch (Exception ex)
        {
            Log.Write("app window icon fail " + ex.Message);
            return null;
        }
    }
}
