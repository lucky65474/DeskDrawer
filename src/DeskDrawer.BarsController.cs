using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

// v163：动作条 / 智能建议条控制器（L4）；壳保留 _actionBar/_suggestBar/_semHits 等共享字段，经 IBarHost 进出
sealed class BarsController
{
    readonly IBarHost _h;
    string _suggestIgnore = "";
    // v77.9：多桶建议的候选位置与当前页
    int _suggestIdx;
    string _suggestSig = "";
    int _suggestTotal;
    int _suggestPos;

    internal BarsController(IBarHost h)
    {
        _h = h;
    }

    // ---------------- 选中项 ----------------

    internal List<FileItem> SelItems()
    {
        List<FileItem> r = new List<FileItem>();
        foreach (string k in _h.BarSel)
        {
            if (k == null) continue;
            FileItem it = _h.FindItemByKey(k);
            if (it != null) r.Add(it);
        }
        r.Sort(delegate (FileItem a, FileItem b)
        {
            return string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
        });
        return r;
    }

    // ---------------- 浮动条 ----------------

    void EnsureBars()
    {
        if (_h.BarGrid == null) return;
        Border ab = _h.ActionBar;
        if (ab == null)
        {
            ab = new Border();
            ab.CornerRadius = new CornerRadius(Ui.RCtrl);
            ab.Background = UiTheme.Bg2;
            ab.BorderBrush = UiTheme.Stroke;
            ab.BorderThickness = new Thickness(1);
            ab.Padding = new Thickness(6, 0, 6, 0);
            ab.Height = 40;
            ab.HorizontalAlignment = HorizontalAlignment.Stretch;
            ab.VerticalAlignment = VerticalAlignment.Center;
            ab.Margin = new Thickness(0, 6, 0, 0);
            ab.Visibility = Visibility.Collapsed;
            _h.ActionBar = ab;
        }
        Border sb = _h.SuggestBar;
        if (sb == null)
        {
            sb = new Border();
            sb.CornerRadius = new CornerRadius(Ui.RCard);
            sb.Background = UiTheme.Bg2;
            sb.BorderBrush = UiTheme.Stroke;
            sb.BorderThickness = new Thickness(1);
            sb.Padding = new Thickness(10, 5, 6, 5);
            sb.HorizontalAlignment = HorizontalAlignment.Left;
            sb.VerticalAlignment = VerticalAlignment.Top;
            sb.Margin = new Thickness(0, 8, 0, 8);
            sb.Visibility = Visibility.Collapsed;
            Panel.SetZIndex(sb, 149);
            Grid.SetRow(sb, 4);
            _h.SuggestBar = sb;
            _h.BarGrid.Children.Add(sb);
        }
    }

    internal Border BarButton(string text, string color, Action onClick)
    {
        bool primary = string.Equals(color, "#PRIMARY", StringComparison.Ordinal);
        bool danger = string.Equals(color, "#DANGER", StringComparison.Ordinal);
        bool muted = string.Equals(color, "#MUTED", StringComparison.Ordinal);
        Border b = new Border();
        b.CornerRadius = new CornerRadius(Ui.RCtrl);
        b.Background = primary ? UiTheme.Accent : UiTheme.HoverBg;
        b.Padding = new Thickness(5, 3, 5, 3);
        b.Margin = new Thickness(1, 0, 1, 0);
        b.Cursor = Cursors.Hand;
        TextBlock t = Ui.Txt(text, Ui.FsCaption, primary ? UiTheme.OnAccent : (danger ? UiTheme.Danger : (muted ? UiTheme.Text2 : UiTheme.Text1)), FontWeights.SemiBold);
        b.Child = t;
        b.MouseEnter += delegate { b.Opacity = 0.88; };
        b.MouseLeave += delegate { b.Opacity = 1.0; };
        b.MouseLeftButtonUp += delegate
        {
            _h.Grace(2500);
            try { onClick(); }
            catch (Exception __ex) { Log.Swallow(__ex); }
        };
        Ui.PressFx(b);
        return b;
    }

    void OpenBarMenu(ContextMenu m)
    {
        Border ab = _h.ActionBar;
        if (m == null || ab == null) return;
        try
        {
            Point p = ab.PointToScreen(new Point(ab.ActualWidth / 2.0, 0));
            _h.FlyCheckBottom = true;
            _h.OpenFlyoutBar(m, new Point(p.X, p.Y - 8));
            _h.Grace(8000);
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

    internal void UpdateBars()
    {
        if (_h.BarGrid == null) return;
        EnsureBars();
        Border ab = _h.ActionBar;
        if (ab == null) return;
        List<FileItem> items = SelItems();
        bool show = items.Count > 0 && !_h.BarOverlayOpen && !_h.BarBoxing;
        if (show) BuildActionBar(items);
        _h.SyncActionDock(show, ab);
        _h.UpdatePlanEntryFromBar();
    }

    void BuildActionBar(List<FileItem> items)
    {
        Border ab = _h.ActionBar;
        StackPanel sp = new StackPanel();
        sp.Orientation = Orientation.Horizontal;
        sp.HorizontalAlignment = HorizontalAlignment.Center;
        sp.VerticalAlignment = VerticalAlignment.Center;
        TextBlock cnt = Ui.Txt(items.Count + " 项", Ui.FsCaption, UiTheme.AccentText, FontWeights.SemiBold);
        cnt.VerticalAlignment = VerticalAlignment.Center;
        cnt.Margin = new Thickness(2, 0, 6, 0);
        sp.Children.Add(cnt);
        // v77.4：按住「N 项」就能把选中项拖到收纳盒/文件夹卡上
        cnt.Cursor = Cursors.SizeAll;
        cnt.ToolTip = "按住这里可以把选中项拖到左侧收纳盒或文件夹卡上";
        Point barStart = new Point();
        bool barArmed = false;
        cnt.MouseLeftButtonDown += delegate(object s1, MouseButtonEventArgs e1)
        {
            barArmed = true;
            barStart = e1.GetPosition(ab);
        };
        cnt.MouseMove += delegate(object s2, MouseEventArgs e2)
        {
            if (!barArmed || e2.LeftButton != MouseButtonState.Pressed) return;
            Point cur = e2.GetPosition(ab);
            if (Math.Abs(cur.X - barStart.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(cur.Y - barStart.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            barArmed = false;
            Log.Write("bar drag n=" + items.Count);
            _h.DragOutGroupBar(cnt, items);
        };
        cnt.MouseLeftButtonUp += delegate { barArmed = false; };
        // v77.8：动作条空白处同样可以起拖（点在按钮上仍交给按钮）
        sp.Background = Brushes.Transparent;
        sp.ToolTip = "按住空白处或「N 项」，可把选中项拖到收纳盒 / 文件夹卡";
        sp.MouseLeftButtonDown += delegate(object s3, MouseButtonEventArgs e3)
        {
            if (e3.OriginalSource == cnt) return;
            if (BarHitButton(e3.OriginalSource, sp)) return;
            barArmed = true;
            barStart = e3.GetPosition(ab);
        };
        sp.MouseMove += delegate(object s4, MouseEventArgs e4)
        {
            if (!barArmed || e4.LeftButton != MouseButtonState.Pressed) return;
            Point cur2 = e4.GetPosition(ab);
            if (Math.Abs(cur2.X - barStart.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(cur2.Y - barStart.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            barArmed = false;
            Log.Write("bar drag bg n=" + items.Count);
            _h.DragOutGroupBar(sp, items);
        };
        sp.MouseLeftButtonUp += delegate { barArmed = false; };
        sp.Children.Add(BarButton("打开", LegacyHex.XF2F6FD, delegate { OpenSelNow(items); }));
        sp.Children.Add(BarButton("复制", LegacyHex.XF2F6FD, delegate { _h.ClipboardSelectionItemsBar(items, false); }));
        sp.Children.Add(BarButton("剪切", LegacyHex.XF2F6FD, delegate { _h.ClipboardSelectionItemsBar(items, true); }));
        sp.Children.Add(BarButton("移动到…", LegacyHex.XF2F6FD, delegate { _h.BrowseMoveToBar(items); }));
        if (_h.BarTab <= 1) sp.Children.Add(BarButton("加入画布…", LegacyHex.XF2F6FD, delegate { OpenBarMenu(_h.MakeCanvasBarMenuBar(items)); }));
        bool hasFile = false;
        for (int i = 0; i < items.Count; i++)
            if (items[i].Virtual == null && !items[i].IsDir) { hasFile = true; break; }
        if (hasFile)
            sp.Children.Add(BarButton("压缩…", LegacyHex.XF2F6FD, delegate { OpenBarMenu(_h.MakeZipMenuBar(items)); }));
        sp.Children.Add(BarButton("复制路径", LegacyHex.XF2F6FD, delegate { CopySelPaths(items); }));
        sp.Children.Add(BarButton("重命名", LegacyHex.XDCE9FF, delegate
        {
            if (items.Count == 1) _h.BeginInlineRenameBar(items[0]);
            else _h.BatchRenameBar();
        }));
        sp.Children.Add(BarButton("删除", "#DANGER", delegate { _h.DeleteSelectionBar(); }));
        ab.Child = sp;
    }

    // v77.8：判断指针是否落在动作条的按钮上（是则不起拖，交给按钮自己）
    bool BarHitButton(object src, DependencyObject stop)
    {
        DependencyObject d = src as DependencyObject;
        while (d != null && d != stop)
        {
            if (d is System.Windows.Controls.Primitives.ButtonBase) return true;
            Visual v = d as Visual;
            d = v != null ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
        }
        return false;
    }

    internal void OpenSelNow(List<FileItem> items)
    {
        int n = 0;
        for (int i = 0; i < items.Count && n < 8; i++)
        {
            try { ShellOpen.OpenItem(items[i]); n++; }
            catch (Exception __ex) { Log.Swallow(__ex); }
        }
        Log.Write("action bar open n=" + n);
    }

    internal void CopySelPaths(List<FileItem> items)
    {
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].Virtual != null || string.IsNullOrEmpty(items[i].Path)) continue;
            if (sb.Length > 0) sb.Append("\r\n");
            sb.Append(items[i].Path);
        }
        if (sb.Length == 0) return;
        try { System.Windows.Clipboard.SetText(sb.ToString()); }
        catch (Exception __ex) { Log.Swallow(__ex); return; }
        Log.Write("action bar copy path n=" + items.Count);
        _h.ShowToastBar("已复制 " + items.Count + " 条路径", 1600, null);
    }

    // ---------------- 智能收纳建议 ----------------

    // 建议条的忽略键集合（逗号串，元素形如「桶|数量」）是否已包含某键
    internal static bool IgnoreHas(string list, string key)
    {
        if (string.IsNullOrEmpty(key)) return false;
        if (string.IsNullOrEmpty(list)) return false;
        if (list == key) return true;
        return ("," + list + ",").IndexOf("," + key + ",", StringComparison.Ordinal) >= 0;
    }

    internal static string BucketOf(string name)
    {
        // v106d: 分类规则统一入口（ClassifyRules）；保留旧方法名与未知扩展返回 "" 的语义
        string why;
        try { return ClassifyRules.ClassifyName(name, null, out why); }
        catch (Exception __ex) { Log.Swallow(__ex); return ""; }
    }

    internal void UpdateSuggestion()
    {
        Border sb = _h.SuggestBar;
        if (sb == null) return;
        List<FileItem> pick = null;
        string label = null;
        string dir = null;
        try
        {
            Settings s = _h.BarSettings;
            TextBox search = _h.BarSearch;
            List<FileItem> items = _h.BarItems;
            bool searching = search != null && search.Text != null && search.Text.Trim().Length > 0;
            if (_h.BarTab == 1 && _h.BarSel.Count == 0 && !searching && items != null && s != null)
            {
                Dictionary<string, List<FileItem>> g = new Dictionary<string, List<FileItem>>(StringComparer.Ordinal);
                for (int i = 0; i < items.Count; i++)
                {
                    FileItem it = items[i];
                    if (it == null || it.Virtual != null || it.IsDir) continue;
                    string __sr = "";
                    string bk = ClassifyRules.ClassifyName(it.Name, s, out __sr);
                    if (string.IsNullOrEmpty(bk)) continue;
                    List<FileItem> l;
                    if (!g.TryGetValue(bk, out l)) { l = new List<FileItem>(); g[bk] = l; }
                    l.Add(it);
                }
                if (_suggestIgnore.Length == 0)
                {
                    try { if (s != null) _suggestIgnore = s.SuggestIgnore ?? ""; }
                    catch (Exception __ex) { Log.Swallow(__ex); }
                }
                List<KeyValuePair<string, int>> counts = new List<KeyValuePair<string, int>>();
                foreach (KeyValuePair<string, List<FileItem>> kv in g)
                    counts.Add(new KeyValuePair<string, int>(kv.Key, kv.Value.Count));
                List<string> order = BucketOrder(counts);
                List<string> ok = new List<string>();
                List<string> okDir = new List<string>();
                for (int oi = 0; oi < order.Count; oi++)
                {
                    string bk = order[oi];
                    if (IgnoreHas(_suggestIgnore, bk + "|" + g[bk].Count)) continue;
                    string target = Path.Combine(s.ShelfPath, bk);
                    if (!Directory.Exists(target))
                        target = Path.Combine(Path.Combine(PathUtil.DesktopPath, "归档"), bk);
                    if (!Directory.Exists(target)) continue;
                    ok.Add(bk);
                    okDir.Add(target);
                }
                string sig = string.Join("|", ok.ToArray());
                if (sig != _suggestSig) { _suggestSig = sig; _suggestIdx = 0; }
                _suggestTotal = ok.Count;
                _suggestPos = 0;
                if (ok.Count > 0)
                {
                    int idx = _suggestIdx % ok.Count;
                    if (idx < 0) idx = 0;
                    _suggestIdx = idx;
                    _suggestPos = idx + 1;
                    label = ok[idx];
                    dir = okDir[idx];
                    pick = g[label];
                }
            }
        }
        catch (Exception __ex) { Log.Swallow(__ex); }

        if (pick == null)
        {
            sb.Visibility = Visibility.Collapsed;
            _h.SuggestFxSig = null;
            return;
        }

        StackPanel sp = new StackPanel();
        sp.Orientation = Orientation.Horizontal;
        string head = "智能建议：" + pick.Count + " 项 → 「" + label + "」";
        if (_suggestTotal > 1) head = head + "（" + _suggestPos + "/" + _suggestTotal + "）";
        TextBlock t = Ui.Txt(head, Ui.FsCaption, UiTheme.Text2, FontWeights.SemiBold);
        t.VerticalAlignment = VerticalAlignment.Center;
        t.Margin = new Thickness(2, 0, 8, 0);
        sp.Children.Add(t);
        List<FileItem> pickCopy = new List<FileItem>(pick);
        string dirCopy = dir;
        string labelCopy = label;
        sp.Children.Add(BarButton("收纳", "#PRIMARY", delegate
        {
            int n = _h.MoveItemsToBar(pickCopy, dirCopy, labelCopy, false);
            Log.Write("suggest move n=" + n + " -> " + labelCopy);
            _h.ShowToastBar("已收进「" + labelCopy + "」" + n + " 项（可撤销）", 2600, null);
        }));
        if (_suggestTotal > 1) sp.Children.Add(BarButton("换一个", LegacyHex.X9CC0FF, delegate
        {
            _suggestIdx = _suggestIdx + 1;
            UpdateSuggestion();
        }));
        sp.Children.Add(BarButton("忽略", "#MUTED", delegate
        {
            _suggestIgnore = labelCopy + "|" + pickCopy.Count;
            try
            {
                Settings s2 = _h.BarSettings;
                if (s2 != null)
                {
                    string all = s2.SuggestIgnore ?? "";
                    if (!IgnoreHas(all, _suggestIgnore))
                    {
                        s2.SuggestIgnore = all.Length == 0 ? _suggestIgnore : all + "," + _suggestIgnore;
                        s2.Save();
                    }
                }
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
            Border sb2 = _h.SuggestBar;
            if (sb2 != null) sb2.Visibility = Visibility.Collapsed;
        }));
        sb.Child = sp;
        sb.Visibility = Visibility.Visible;
        if (head != _h.SuggestFxSig)
        {
            _h.SuggestFxSig = head;
            Fx.SuggestIn(sp);
        }
    }

    // v77.9：候选桶排序（数量降序，同数量按名称序号；只收 >=3 项的桶）
    internal static List<string> BucketOrder(List<KeyValuePair<string, int>> counts)
    {
        List<KeyValuePair<string, int>> l = new List<KeyValuePair<string, int>>();
        if (counts != null)
        {
            for (int i = 0; i < counts.Count; i++)
            {
                if (counts[i].Value >= 3) l.Add(counts[i]);
            }
        }
        l.Sort(delegate (KeyValuePair<string, int> a, KeyValuePair<string, int> b)
        {
            if (a.Value != b.Value) return b.Value.CompareTo(a.Value);
            return string.Compare(a.Key, b.Key, StringComparison.Ordinal);
        });
        List<string> r = new List<string>();
        for (int i = 0; i < l.Count; i++) r.Add(l[i].Key);
        return r;
    }

    // ---------------- 语义搜索 ----------------

    static bool ExtIn(string ext, string[] set)
    {
        for (int i = 0; i < set.Length; i++) if (set[i] == ext) return true;
        return false;
    }

    internal static bool HitSemantic(FileItem it, string q)
    {
        if (it == null || string.IsNullOrEmpty(q)) return false;
        string s = q.Trim().ToLowerInvariant();
        if (s.Length == 0) return false;

        // 时间词
        DateTime d = it.IsDir ? it.Created : it.Modified;
        if (d != DateTime.MinValue)
        {
            DateTime today = DateTime.Today;
            if (s == "今天" || s == "今日") { if (d >= today) return true; }
            else if (s == "昨天") { if (d >= today.AddDays(-1) && d < today) return true; }
            else if (s == "本周" || s == "这周")
            {
                DateTime mon = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
                if (d >= mon) return true;
            }
            else if (s == "上周")
            {
                DateTime mon = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
                if (d >= mon.AddDays(-7) && d < mon) return true;
            }
            else if (s == "本月" || s == "这个月") { if (d >= new DateTime(today.Year, today.Month, 1)) return true; }
            else if (s == "上个月")
            {
                DateTime first = new DateTime(today.Year, today.Month, 1);
                if (d >= first.AddMonths(-1) && d < first) return true;
            }
            else if (s == "今年") { if (d.Year == today.Year) return true; }
            else if (s == "最近三天" || s == "近三天") { if (d >= today.AddDays(-3)) return true; }
            else if (s == "最近一周" || s == "近一周") { if (d >= today.AddDays(-7)) return true; }
            else if (s == "最近一月" || s == "近一月") { if (d >= today.AddMonths(-1)) return true; }
        }

        // 组合筛选：大文件 / 小文件
        if (s == "大文件" || s == "大")
        {
            if (!it.IsDir && it.SizeBytes >= 100L * 1024 * 1024) return true;
        }
        else if (s == "小文件" || s == "小")
        {
            if (!it.IsDir && it.SizeBytes > 0 && it.SizeBytes < 1024L * 1024) return true;
        }

        // 关键词组（v77.9）：查询词属于某组时，用该组关键词在文件名里找
        string fname = it.Name ?? "";
        string[][] kwGroups = {
            new string[] { "二课", "第二课堂", "学分", "加分", "申报" },
            new string[] { "论文", "开题", "查重", "答辩", "文献", "综述" },
            new string[] { "发票", "报销", "凭证" },
            new string[] { "证书", "奖状", "荣誉", "证明", "资格" },
            new string[] { "简历", "求职", "resume", "cv" },
            new string[] { "作业", "试卷", "考题", "习题", "练习" },
            new string[] { "会议", "纪要", "记录" },
            new string[] { "音乐", "音频", "歌" }
        };
        for (int gi = 0; gi < kwGroups.Length; gi++)
        {
            bool qHit = false;
            for (int wi = 0; wi < kwGroups[gi].Length; wi++)
                if (s.IndexOf(kwGroups[gi][wi], StringComparison.Ordinal) >= 0) { qHit = true; break; }
            if (!qHit) continue;
            for (int wi = 0; wi < kwGroups[gi].Length; wi++)
                if (fname.IndexOf(kwGroups[gi][wi], StringComparison.OrdinalIgnoreCase) >= 0) return true;
        }

        // 类型词
        string ext = "";
        try { ext = (Path.GetExtension(it.Name) ?? "").TrimStart('.').ToLowerInvariant(); }
        catch (Exception __ex) { Log.Swallow(__ex); }
        if (ext.Length > 0)
        {
            if (s == "表格" || s == "excel" || s == "表")
            { if (ExtIn(ext, new string[] { "xlsx", "xls", "csv", "et" })) return true; }
            else if (s == "文档" || s == "word" || s == "报告")
            { if (ExtIn(ext, new string[] { "doc", "docx", "pdf", "txt", "md", "wps", "rtf" })) return true; }
            else if (s == "课件" || s == "讲义" || s == "ppt" || s == "演示")
            { if (ExtIn(ext, new string[] { "ppt", "pptx", "pdf", "key" })) return true; }
            else if (s == "图片" || s == "照片" || s == "截图")
            { if (ExtIn(ext, new string[] { "jpg", "jpeg", "png", "gif", "bmp", "webp", "tif", "tiff" })) return true; }
            else if (s == "视频" || s == "录像")
            { if (ExtIn(ext, new string[] { "mp4", "mkv", "mov", "avi", "webm", "wmv", "m4v" })) return true; }
            else if (s == "音乐" || s == "音频" || s == "歌")
            { if (ExtIn(ext, new string[] { "mp3", "wav", "flac", "m4a", "aac", "ogg", "ape" })) return true; }
            else if (s == "代码" || s == "源码")
            { if (ExtIn(ext, new string[] { "cs", "py", "js", "ts", "java", "c", "cpp", "h", "hpp", "go", "rs", "json", "xml", "html", "css", "sql", "ps1", "bat" })) return true; }
            else if (s == "压缩包" || s == "压缩" || s == "安装包")
            { if (ExtIn(ext, new string[] { "zip", "rar", "7z", "tar", "gz", "exe", "msi" })) return true; }
        }

        // 目录词（路径里含同名文件夹）
        string path = it.Path ?? "";
        string[] dirs = { "学习", "证书", "测评报告", "课程视频", "游戏模组", "工具", "归档" };
        for (int i = 0; i < dirs.Length; i++)
        {
            if (s.IndexOf(dirs[i], StringComparison.Ordinal) < 0) continue;
            if (path.IndexOf("\\" + dirs[i] + "\\", StringComparison.OrdinalIgnoreCase) >= 0) return true;
        }
        return false;
    }
}
