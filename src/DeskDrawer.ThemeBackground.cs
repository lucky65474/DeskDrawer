using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

// v105 batch 3: background materials for themes — gradient / solid (UiTheme) plus optional
// background image or the current static desktop wallpaper, drawn as one blurred image layer
// with a scrim. Soft-fails to the gradient. No live wallpaper, no per-frame blur.
static class ThemeBackground
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool SystemParametersInfo(uint uiAction, uint uiParam, StringBuilder pvParam, uint fWinIni);

    const uint SPI_GETDESKWALLPAPER = 0x0073;

    static Grid _layer;
    static Border _blur;
    static Border _scrim;
    static ImageBrush _brush;
    static string _cacheKey;
    static string _lastError;

    public static UIElement Layer { get { return _layer; } }

    public static bool EnsureLayer(Grid host)
    {
        if (host == null) return false;
        if (_layer == null) CreateLayer();
        if (_layer.Parent == null)
        {
            host.Children.Insert(0, _layer);
            return true;
        }
        return false;
    }

    public static UIElement CreateLayer()
    {
        _layer = new Grid();
        _layer.IsHitTestVisible = false;
        _layer.ClipToBounds = true;
        _blur = new Border();
        _blur.IsHitTestVisible = false;
        _scrim = new Border();
        _scrim.IsHitTestVisible = false;
        _layer.Children.Add(_blur);
        _layer.Children.Add(_scrim);
        _layer.Visibility = Visibility.Collapsed;
        return _layer;
    }

    static string CacheKey(ThemeSpec sp)
    {
        if (sp.BgKind == "wallpaper") return "wallpaper|" + sp.BgScrim + "|" + sp.BgBlur;
        string p = sp.BgImagePath ?? "";
        string stamp = "";
        try { if (File.Exists(p)) { FileInfo fi = new FileInfo(p); stamp = fi.Length + "|" + fi.LastWriteTimeUtc.Ticks; } }
        catch (Exception) { }
        return "image|" + p + "|" + stamp + "|" + sp.BgScrim + "|" + sp.BgBlur;
    }

    static string WallpaperPath()
    {
        try
        {
            int cap = 520;
            StringBuilder sb = new StringBuilder(cap);
            if (SystemParametersInfo(SPI_GETDESKWALLPAPER, (uint)cap, sb, 0))
            {
                string p = sb.ToString();
                if (!string.IsNullOrEmpty(p) && File.Exists(p)) return p;
            }
        }
        catch (Exception) { }
        return null;
    }

    static ImageSource LoadImage(ThemeSpec sp)
    {
        _lastError = null;
        string path;
        if (sp.BgKind == "wallpaper")
        {
            path = WallpaperPath();
            if (path == null) { _lastError = "no wallpaper"; return null; }
        }
        else path = sp.BgImagePath;
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) { _lastError = "missing image"; return null; }
        try
        {
            byte[] bytes = File.ReadAllBytes(path);
            using (MemoryStream ms = new MemoryStream(bytes))
            {
                BitmapDecoder dec = BitmapDecoder.Create(ms, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
                BitmapFrame frame = dec.Frames[0];
                int sw = frame.PixelWidth, sh = frame.PixelHeight;
                int maxW = 1600, maxH = 1600;
                double scale = Math.Min(1.0, Math.Min((double)maxW / Math.Max(1, sw), (double)maxH / Math.Max(1, sh)));
                if (scale < 0.999)
                {
                    TransformedBitmap tb = new TransformedBitmap(frame, new ScaleTransform(scale, scale));
                    BitmapSource bs = tb;
                    bs.Freeze();
                    return bs;
                }
                frame.Freeze();
                return frame;
            }
        }
        catch (Exception ex)
        {
            _lastError = ex.GetType().Name + " " + ex.Message;
            return null;
        }
    }

    static SolidColorBrush SolidBrushFromHex(string hex)
    {
        try
        {
            SolidColorBrush b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }
        catch (Exception)
        {
            SolidColorBrush b = new SolidColorBrush(Ui.Br(LegacyHex.X9E000000).Color);
            b.Freeze();
            return b;
        }
    }

    public static void Setup(Border host)
    {
        UiTheme.ApplyBackground(host);
        if (_layer == null) return;
        _layer.Visibility = Visibility.Collapsed;
        _blur.Background = null;
        _blur.Effect = null;
        _blur.Margin = new Thickness(0);
        _scrim.Background = null;
        _scrim.Visibility = Visibility.Collapsed;
        ThemeSpec sp = UiTheme.Spec;
        if (sp == null) return;
        if (sp.BgKind != "image" && sp.BgKind != "wallpaper") return;
        try
        {
            string key = CacheKey(sp);
            ImageSource img = null;
            if (key == _cacheKey && _brush != null) img = _brush.ImageSource;
            if (img == null)
            {
                img = LoadImage(sp);
                _cacheKey = key;
            }
            if (img == null)
            {
                Log.Write("bg fail -> gradient (" + sp.BgKind + ") " + (_lastError ?? ""));
                return;
            }
            if (_brush == null || !ReferenceEquals(_brush.ImageSource, img))
            {
                ImageBrush ib = new ImageBrush(img);
                ib.Stretch = Stretch.UniformToFill;
                ib.AlignmentX = AlignmentX.Center;
                ib.AlignmentY = AlignmentY.Center;
                ib.Freeze();
                _brush = ib;
            }
            _blur.Background = _brush;
            double dpi = 1.25;
            try
            {
                PresentationSource src = PresentationSource.FromVisual(_layer);
                if (src != null && src.CompositionTarget != null) dpi = src.CompositionTarget.TransformToDevice.M11;
            }
            catch (Exception) { }
            int blur = sp.BgBlur;
            if (blur < 0) blur = 14;
            if (blur > 64) blur = 64;
            if (blur > 0)
            {
                double radius = blur * dpi;
                BlurEffect be = new BlurEffect();
                be.Radius = radius;
                be.KernelType = KernelType.Gaussian;
                be.RenderingBias = RenderingBias.Performance;
                _blur.Effect = be;
                double edge = Math.Min(96.0, radius * 2.0);
                _blur.Margin = new Thickness(-edge);
            }
            _layer.Visibility = Visibility.Visible;
            _scrim.Background = SolidBrushFromHex(string.IsNullOrEmpty(sp.BgScrim) ? sp.Scrim : sp.BgScrim);
            _scrim.Visibility = Visibility.Visible;
            BitmapSource bs = img as BitmapSource;
            Log.Write("bg " + sp.BgKind + " blur=" + blur + " img=" + (bs == null ? 0 : bs.PixelWidth) + "x" + (bs == null ? 0 : bs.PixelHeight));
        }
        catch (Exception ex)
        {
            _layer.Visibility = Visibility.Collapsed;
            _brush = null;
            _cacheKey = null;
            Log.Write("bg fail -> gradient " + ex.GetType().Name + " " + ex.Message);
        }
    }
}
