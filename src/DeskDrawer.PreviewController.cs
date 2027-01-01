using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

/// <summary>v159: 悬停预览 / 缩略图队列控制器（L4）。纯视图逻辑；控件字段留在装配壳，经 IPreviewHost 窄契约访问。</summary>
sealed class PreviewController
{
    internal const double PreviewW = 196;          // 卡片视觉宽度（184–208 内）
    internal const double PreviewPadIn = 9;        // 卡片内边距（8–10）
    internal const double PreviewRadius = 12;      // 外圆角（12–14）
    internal const double PreviewShadowPad = 14;   // Popup 透明外框（给柔影留边，不计入视觉宽度）
    internal const double PreviewImgW = PreviewW - 2 - 2 * PreviewPadIn;   // 176：图片/文本内容宽
    internal const double PreviewGap = 12;         // 与抽屉窗口边缘的距离
    const int ThumbCacheMax = 400;

    readonly IPreviewHost _h;
    DispatcherTimer _hoverDemoTimer;

    internal PreviewController(IPreviewHost h) { _h = h; }

    internal static bool IsTextPreview(string path, HashSet<string> exts)
    {
        try { return exts.Contains(Path.GetExtension(path)); } catch { return false; }
    }

    internal static bool CanPreview(string path, HashSet<string> exts)
    {
        return Thumbs.Candidate(path) || IsTextPreview(path, exts) || IsZipPreview(path);
    }

    internal static string ReadTextSnippet(string path)
    {
        StringBuilder sb = new StringBuilder();
        try
        {
            using (StreamReader sr = new StreamReader(path, Encoding.UTF8, true))
            {
                for (int i = 0; i < 120; i++)
                {
                    string line = sr.ReadLine();
                    if (line == null) break;
                    if (line.Length > 100) line = line.Substring(0, 100) + "…";
                    sb.AppendLine(line);
                }
            }
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        return sb.ToString().TrimEnd();
    }

    internal static bool IsZipPreview(string path)
    {
        return !string.IsNullOrEmpty(path) && path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);
    }

    internal static string ReadZipSnippet(string path)
    {
        StringBuilder sb = new StringBuilder();
        try
        {
            using (ZipArchive za = ZipFile.OpenRead(path))
            {
                int total = za.Entries.Count;
                sb.AppendLine("ZIP · " + total + " 项");
                int i = 0;
                foreach (ZipArchiveEntry e in za.Entries)
                {
                    if (i >= 12) { sb.AppendLine("… 共 " + total + " 项"); break; }
                    string nm = e.FullName;
                    if (nm.Length > 34) nm = nm.Substring(0, 34) + "…";
                    sb.AppendLine(nm + (nm.EndsWith("/") ? "" : "  " + (e.Length / 1024) + " KB"));
                    i++;
                }
            }
        }
        catch (Exception __ex) { Log.Swallow(__ex); return ""; }
        return sb.ToString().TrimEnd();
    }

    // —— v112: 悬停预览几何/主题画刷（Part.UI.cs 与 PlacePreview 共用） ——
    internal static SolidColorBrush WithAlpha(SolidColorBrush src, byte a)
    {
        if (src == null) return new SolidColorBrush(Color.FromArgb(a, 0, 0, 0));
        Color c = src.Color;
        SolidColorBrush b = new SolidColorBrush(Color.FromArgb(a, c.R, c.G, c.B));
        b.Freeze();
        return b;
    }

    internal static Brush PreviewCardBrush()
    {
        // 主题渐变底（Bg2→Bg1）：深色主题微透（约 0.95/0.92），paper 浅底（约 0.97/0.96）；不含任何硬编码深色
        bool light = UiTheme.Spec != null && UiTheme.Spec.IsLight;
        LinearGradientBrush g = new LinearGradientBrush();
        g.StartPoint = new Point(0, 0);
        g.EndPoint = new Point(0.35, 1);
        g.GradientStops.Add(new GradientStop(WithAlpha(UiTheme.Bg2, (byte)(light ? 248 : 242)).Color, 0));
        g.GradientStops.Add(new GradientStop(WithAlpha(UiTheme.Bg1, (byte)(light ? 244 : 234)).Color, 1));
        g.Freeze();
        return g;
    }

    internal void HoverBegin(FileItem it)
    {
        DispatcherTimer timer = _h.PreviewTimer;
        if (timer == null || _h.PreviewBox == null) return;
        timer.Stop();
        _h.PreviewItem = it;
        if (it == null || it.Virtual != null || !CanPreview(it.Path, _h.TextPreviewExts)) { HidePreview(); return; }
        timer.Start();
    }

    internal void HoverEnd()
    {
        DispatcherTimer t = _h.PreviewTimer;
        if (t != null) t.Stop();
        HidePreview();
    }

    internal void HidePreview()
    {
        _h.PreviewItem = null;
        Popup pop = _h.PreviewPop;
        if (pop != null) pop.IsOpen = false;
        Border box = _h.PreviewBox;
        if (box != null)
        {
            box.BeginAnimation(UIElement.OpacityProperty, null);
            box.Opacity = 1;
            box.Visibility = Visibility.Collapsed;
        }
    }

    internal void ShowPreview(FileItem it)
    {
        if (_h.PreviewBox == null || _h.PreviewPop == null || it == null || it.Virtual != null) return;
        if (IsTextPreview(it.Path, _h.TextPreviewExts)) Log.Write("preview text " + it.Name);
        else if (string.Equals(Path.GetExtension(it.Path), ".pdf", StringComparison.OrdinalIgnoreCase)) Log.Write("preview pdf " + it.Name);
        _h.PreviewName.Text = it.DisplayName;
        _h.PreviewMeta.Text = _h.ItemSizeText(it) + " · " + _h.ItemWhenText(it);
        if (IsTextPreview(it.Path, _h.TextPreviewExts))
        {
            string snip = ReadTextSnippet(it.Path);
            if (string.IsNullOrEmpty(snip)) { HidePreview(); Log.Write("preview skip empty " + it.Name); return; }
            _h.PreviewImgBox.Visibility = Visibility.Collapsed;
            _h.PreviewText.Text = snip;
            _h.PreviewText.Visibility = Visibility.Visible;
            OpenPreviewPop();
            return;
        }
        if (IsZipPreview(it.Path))
        {
            string zs = ReadZipSnippet(it.Path);
            if (string.IsNullOrEmpty(zs)) { HidePreview(); Log.Write("preview skip zip " + it.Name); return; }
            _h.PreviewImgBox.Visibility = Visibility.Collapsed;
            _h.PreviewText.Text = zs;
            _h.PreviewText.Visibility = Visibility.Visible;
            Log.Write("preview zip " + it.Name);
            OpenPreviewPop();
            return;
        }
        BitmapSource bs = null;
        if (_h.PreviewCache.TryGetValue(it.Path, out bs) && bs != null)
        {
            ShowPreviewImage(bs, it);
            return;
        }
        string path = it.Path;
        string nm = it.Name;
        Thumbs.Load(path, 200, delegate(BitmapSource b)
        {
            _h.PostUi(new Action(delegate
            {
                if (b != null) _h.PreviewCache[path] = b;
                FileItem cur = _h.PreviewItem;
                if (cur == null || cur.Path != path) return;
                // v112: 无缩略图（含 PDF 拿不到缩略图）不再弹「PDF 文档」空黑框——直接放弃预览
                if (b == null) { HidePreview(); Log.Write("preview skip no thumb " + nm); return; }
                ShowPreviewImage(b, cur);
            }));
        });
    }

    internal void ShowPreviewImage(BitmapSource b, FileItem it)
    {
        if (_h.PreviewBox == null || _h.PreviewPop == null) return;
        if (b == null) { HidePreview(); Log.Write("preview skip no thumb " + (it == null ? "" : it.Name)); return; }
        _h.PreviewText.Visibility = Visibility.Collapsed;
        _h.PreviewImgBox.Visibility = Visibility.Visible;
        // 按真实像素比等比展示：宽铺满卡片内宽，高按比例夹在 48..224；Uniform 不裁切，空白处透出卡片主题底
        double h = 224;
        try
        {
            double wpx = Math.Max(1, b.PixelWidth), hpx = Math.Max(1, b.PixelHeight);
            h = PreviewImgW * hpx / wpx;
            if (h > 224) h = 224;
            if (h < 48) h = 48;
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        _h.PreviewImgBox.Height = h;
        ImageBrush ib = new ImageBrush(b);
        ib.Stretch = Stretch.Uniform;
        ib.AlignmentX = AlignmentX.Center;
        ib.AlignmentY = AlignmentY.Center;
        _h.PreviewImgBox.Background = ib;
        OpenPreviewPop();
    }

    void OpenPreviewPop()
    {
        Popup pop = _h.PreviewPop;
        Border box = _h.PreviewBox;
        if (pop == null || box == null) return;
        box.Visibility = Visibility.Visible;
        PlacePreview();
        if (box.Visibility != Visibility.Visible) return;   // PlacePreview 可能因放不下而 HidePreview
        pop.IsOpen = true;
        box.BeginAnimation(UIElement.OpacityProperty, null);
        box.Opacity = 1;
        if (!Fx.ReducedMotion) Ui.FadeIn(box, 110);          // v112: 110ms 淡入，DESKDRAWER_MOTION=0 时不动画
    }

    // v288: 工作台「就近预览」定位（输入瓦片在窗口内矩形/窗口尺寸/预览高度，输出视觉卡片左上角与落点方向）
    internal static void WbPreviewPlacement(double cardLeft, double cardTop, double cardW, double cardH,
        double winW, double winH, double bh, out double x, out double y, out string side)
    {
        const double pad = 8.0;
        double gap = PreviewGap;
        double rightLeft = cardLeft + cardW + gap;
        double leftLeft = cardLeft - gap - PreviewW;
        bool rightFits = rightLeft + PreviewW <= winW - pad;
        bool leftFits = leftLeft >= pad;
        if (rightFits) { x = rightLeft; side = "wb-right"; }
        else if (leftFits) { x = leftLeft; side = "wb-left"; }
        else
        {
            double rightRoom = winW - pad - rightLeft;
            double leftRoom = leftLeft - pad;
            if (rightRoom >= leftRoom)
            {
                x = rightLeft; side = "wb-right-clip";
                if (rightRoom < PreviewW) x = winW - pad - PreviewW;
            }
            else
            {
                x = leftLeft; side = "wb-left-clip";
                if (leftRoom < PreviewW) x = pad;
            }
        }
        if (x < pad) x = pad;
        double maxX = winW - pad - PreviewW;
        if (maxX < pad) maxX = pad;
        if (x > maxX) x = maxX;
        y = cardTop + (cardH - bh) * 0.5;
        if (y > winH - pad - bh) y = winH - pad - bh;
        if (y < pad) y = pad;
    }

    void PlacePreview()
    {
        Popup pop = _h.PreviewPop;
        Border box = _h.PreviewBox;
        if (box == null || pop == null) return;
        Window w = _h.Window;
        try { box.Measure(new Size(PreviewW, double.PositiveInfinity)); } catch (Exception __ex) { Log.Swallow(__ex); }
        double bh = box.DesiredSize.Height;
        if (double.IsNaN(bh) || bh < 40) bh = 120;
        FileItem item = _h.PreviewItem;
        Border card = null;
        bool wbCard = false;
        if (item != null && _h.WbOpen && _h.WbTiles.TryGetValue(item.Key, out card) && card != null) wbCard = true;
        if (!wbCard && item != null) _h.Cards.TryGetValue(item.Key, out card);

        // v288: 工作台预览贴着悬停的瓦片显示（右侧优先、放不下翻左侧），纵向与瓦片居中对齐并夹紧窗口
        if (wbCard && card != null)
        {
            try
            {
                Point p = card.TransformToAncestor(w).Transform(new Point(0, 0));
                double vx, vy;
                string wside;
                WbPreviewPlacement(p.X, p.Y, card.ActualWidth, card.ActualHeight, w.ActualWidth, w.ActualHeight, bh, out vx, out vy, out wside);
                pop.HorizontalOffset = vx - PreviewShadowPad;
                pop.VerticalOffset = vy - PreviewShadowPad;
                Log.Write("preview place side=" + wside + " y=" + (int)vy + " h=" + (int)bh + " x=" + (int)vx + " near=wb");
                return;
            }
            catch (Exception __ex) { Log.Swallow(__ex); wbCard = false; }
        }
        double y = 10;
        if (card != null)
        {
            try
            {
                Point p = card.TransformToAncestor(w).Transform(new Point(0, 0));
                y = p.Y - 24;
                if (y + bh > w.ActualHeight - 8) y = Math.Max(8, w.ActualHeight - 8 - bh);
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
        }
        // v112: 偏移按「视觉卡片 + 透明外框 PreviewShadowPad」换算；与抽屉边缘留 PreviewGap
        double need = PreviewW + PreviewGap;
        double x = -(PreviewW + PreviewShadowPad + PreviewGap);
        string side = "left";
        try
        {
            Rect wa = SystemParameters.WorkArea;
            Point win = w.PointToScreen(new Point(0, 0));
            double roomLeft = win.X - wa.Left;
            double winW = w.ActualWidth;
            double roomRight = wa.Right - (win.X + winW);
            if (roomLeft < need && roomRight >= need) { x = winW + PreviewGap - PreviewShadowPad; side = "right"; }
            else if (roomLeft < need)
            {
                side = "inside";
                x = 8 - PreviewShadowPad;
                double cardTop = 0, cardBottom = 0;
                if (card != null)
                {
                    try
                    {
                        Point a = card.TransformToAncestor(w).Transform(new Point(0, 0));
                        cardTop = a.Y; cardBottom = a.Y + card.ActualHeight;
                    }
                    catch (Exception __e2) { Log.Swallow(__e2); }
                }
                if (cardBottom + 8 + bh <= w.ActualHeight) y = cardBottom + 8;
                else if (cardTop - 8 - bh >= 0) y = cardTop - 8 - bh;
                else { HidePreview(); Log.Write("preview skip (no room)"); return; }
            }
        }
        catch (Exception __e1) { Log.Swallow(__e1); }
        pop.HorizontalOffset = x;
        pop.VerticalOffset = y - PreviewShadowPad;
        Log.Write("preview place side=" + side + " y=" + (int)y + " h=" + (int)bh + " x=" + (int)x);
    }

    // —— v112: 仅用于视觉验收的开发钩子（环境变量不设时完全不运行） ——
    // DESKDRAWER_HOVER_DEMO=<文件路径>：抽屉显示后用真实的 HoverBegin（500ms 定时器）打开该文件的预览并保持抽屉/预览
    // DESKDRAWER_HOVER_TIP=<名称子串|1>：顺带打开该卡片（非可预览项）的 ToolTip，用于验证紧凑提示
    // DESKDRAWER_HOVER_DEMO_EDGE=right：先把抽屉窗临时挪到屏幕左缘，验证 PlacePreview 的右侧回退分支
    internal void StartHoverDemo(string path)
    {
        FileItem demo = null;
        try { if (File.Exists(path)) demo = new FileItem(path, false); else if (Directory.Exists(path)) demo = new FileItem(path, true); } catch (Exception __ex) { Log.Swallow(__ex); }
        if (demo == null) { Log.Write("hover demo skip (missing file)"); return; }
        string tipFilter = Environment.GetEnvironmentVariable("DESKDRAWER_HOVER_TIP");
        string edge = Environment.GetEnvironmentVariable("DESKDRAWER_HOVER_DEMO_EDGE");
        int tries = 0;
        bool tipShown = false;
        bool edgeMoved = false;
        bool scrolled = false;
        Log.Write("hover demo armed " + path);
        _hoverDemoTimer = new DispatcherTimer();
        _hoverDemoTimer.Interval = TimeSpan.FromMilliseconds(1400);
        _hoverDemoTimer.Tick += delegate
        {
            if (!_h.IsWindowVisible || _h.PreviewBox == null || _h.Items == null) return;
            _h.Grace(600000);
            if (!scrolled)
            {
                scrolled = true;
                try
                {
                    ScrollViewer sc = _h.Scroll;
                    if (sc != null)
                    {
                        if (!string.IsNullOrEmpty(tipFilter)) sc.ScrollToTop(); else sc.ScrollToEnd();
                        _h.Window.UpdateLayout();
                    }
                }
                catch (Exception __ex) { Log.Swallow(__ex); }
            }
            if (!string.IsNullOrEmpty(tipFilter) && !tipShown)
            {
                FileItem tit = null;
                try
                {
                    foreach (FileItem x in _h.Items)
                    {
                        if (x == null || x.Virtual != null || x.IsDir || CanPreview(x.Path, _h.TextPreviewExts)) continue;
                        if (tipFilter == "1" || (x.Name != null && x.Name.IndexOf(tipFilter, StringComparison.OrdinalIgnoreCase) >= 0)) { tit = x; break; }
                    }
                }
                catch (Exception __ex) { Log.Swallow(__ex); }
                Border tcard = null;
                System.Windows.Controls.ToolTip tip = null;
                if (tit != null)
                {
                    if (_h.Cards.TryGetValue(tit.Key, out tcard)) tip = tcard.ToolTip as System.Windows.Controls.ToolTip;
                    if (tip == null)
                    {
                        foreach (KeyValuePair<string, Border> kv in _h.Cards)
                        {
                            Border b0 = kv.Value;
                            if (b0 == null) continue;
                            System.Windows.Controls.ToolTip t0 = b0.ToolTip as System.Windows.Controls.ToolTip;
                            if (t0 == null) continue;
                            string tt = "";
                            TextBlock tb0 = t0.Content as TextBlock;
                            if (tb0 != null) tt = tb0.Text ?? ""; else if (t0.Content != null) tt = t0.Content.ToString();
                            if (tipFilter == "1" || tt.IndexOf(tipFilter, StringComparison.OrdinalIgnoreCase) >= 0) { tcard = b0; tip = t0; break; }
                        }
                    }
                }
                if (tip != null)
                {
                    tip.PlacementTarget = tcard;
                    tip.Placement = PlacementMode.Bottom;
                    tip.HorizontalOffset = 0;
                    tip.VerticalOffset = 6;
                    tip.StaysOpen = true;
                    tip.IsOpen = true;
                    tipShown = true;
                    string tname = "";
                    TextBlock ttb = tip.Content as TextBlock;
                    if (ttb != null) tname = ttb.Text ?? ""; else if (tip.Content != null) tname = tip.Content.ToString();
                    Log.Write("hover demo tip ok " + tname);
                }
                else Log.Write("hover demo tip miss tries=" + tries + " tit=" + (tit != null ? tit.Name : "(null)") + " cards=" + _h.Cards.Count);
            }
            bool shown = _h.PreviewPop != null && _h.PreviewPop.IsOpen;
            bool pending = _h.PreviewTimer != null && _h.PreviewTimer.IsEnabled;
            if (shown || pending) return;
            if (tries >= 4)
            {
                if (tipShown || string.IsNullOrEmpty(tipFilter)) { _hoverDemoTimer.Stop(); Log.Write("hover demo done"); }
                return;
            }
            tries++;
            FileItem it = null;
            try
            {
                foreach (FileItem x in _h.Items)
                {
                    if (x != null && string.Equals(x.Path, demo.Path, StringComparison.OrdinalIgnoreCase)) { it = x; break; }
                }
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
            if (it == null) it = demo;
            if (string.Equals(edge, "right", StringComparison.OrdinalIgnoreCase) && !edgeMoved)
            {
                edgeMoved = true;
                _h.Window.Left = SystemParameters.WorkArea.Left + 6;
                _h.Window.Top = 90;
                _h.Window.UpdateLayout();
                Log.Write("hover demo edge right left=" + (int)_h.Window.Left);
            }
            _h.PreviewItem = null;
            HoverBegin(it);
            Log.Write("hover demo try " + tries + " " + it.Name);
        };
        _hoverDemoTimer.Start();
    }

    internal void ClearThumbCache()
    {
        _h.ThumbCache.Clear();
        _h.Refresh();
    }

    internal void EnqueueThumb(string key, string path, object img)
    {
        if (_h.ThumbQueued.Contains(path)) return;
        _h.ThumbQueued.Add(path);
        _h.ThumbQueue.Enqueue(new object[] { key, path, img });
        PumpThumbs();
    }

    void PumpThumbs()
    {
        while (_h.ThumbActive < 3 && _h.ThumbQueue.Count > 0)
        {
            object[] job = _h.ThumbQueue.Dequeue();
            string key = (string)job[0];
            string path = (string)job[1];
            _h.ThumbActive++;
            // v82: PDF 首帧按 128 出图（卡片上显示得清），其余类型仍 64
            int cardPx = path.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) ? Pdf.CardPx : 64;
            Thumbs.Load(path, cardPx, delegate(BitmapSource bs)
            {
                _h.PostUiBackground(new Action(delegate
                {
                    _h.ThumbActive--;
                    _h.ThumbQueued.Remove(path);
                    if (bs != null)
                    {
                        if (!_h.ThumbCache.ContainsKey(path)) _h.ThumbOrder.Enqueue(path);
                        _h.ThumbCache[path] = bs;
                        while (_h.ThumbCache.Count > ThumbCacheMax && _h.ThumbOrder.Count > 0)
                        {
                            string old = _h.ThumbOrder.Dequeue();
                            if (!string.Equals(old, path, StringComparison.OrdinalIgnoreCase)) _h.ThumbCache.Remove(old);
                        }
                        Image im2;
                        if (_h.CardImages.TryGetValue(key, out im2) && im2 != null) im2.Source = bs;
                        // v94: 列表行缩略图的目标图不在 _cardImg 里，按 job 自己的目标回填
                        Border rowCell = job.Length > 2 ? (job[2] as Border) : null;
                        if (rowCell != null && bs != null)
                        {
                            rowCell.Background = new ImageBrush(bs) { Stretch = Stretch.UniformToFill };
                            Grid rg = rowCell.Child as Grid;
                            if (rg != null)
                                foreach (UIElement ch in rg.Children) ch.Visibility = Visibility.Collapsed;
                        }
                    }
                    PumpThumbs();
                }));
            });
        }
    }
}
