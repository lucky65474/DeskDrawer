using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;


/// <summary>
/// v70: 真虚拟化卡片容器。
/// 只创建「视口 + 上下各一行缓冲」范围内的卡片，滚动时增删；
/// 其余项仅存在于 _items 里，不占任何 UI 元素。
/// 槽位尺寸由 SetView(mode) 决定，必须与 MakeCard 的卡片尺寸 + Margin 对得上。
/// v104: 增加「分组行表」——文件页按组显示表头时每行高度不再统一（表头 30 + 卡片行）；
///       无表头（_hasHeaders=false）时布局与 v70 完全一致。表头元素不进 OnRecycle。
/// </summary>
sealed class CardPanel : Panel
{
    public double ItemWidth = 100;
    public double RowHeight = 116;
    public double HeaderHeight = 30;
    // v131 Shell v2：网格（4 列）响应式布局——按可用宽度算卡片宽/列距并居中
    bool _gridMode;
    public double GridCardW = CardLabel.GridCardWidth;
    public double GridGap = CardLabel.GridColGap;
    public double GridContentX = 0;
    public int GridCols = 4;

    /// <summary>卡片被回收时回调（宿主用来把 _cards 等字典里的引用摘掉）</summary>
    public Action<FrameworkElement> OnRecycle;

    struct Row
    {
        public double Top;
        public double Height;
        public int First;
        public int Count;
        public bool IsHeader;
        public string Label;
    }

    readonly List<FileItem> _items = new List<FileItem>();
    readonly List<string> _labels = new List<string>();
    readonly List<Row> _rows = new List<Row>();
    readonly Dictionary<int, FrameworkElement> _live = new Dictionary<int, FrameworkElement>();
    readonly Dictionary<int, FrameworkElement> _liveHeaders = new Dictionary<int, FrameworkElement>();
    Func<FileItem, FrameworkElement> _factory;
    Func<string, int, FrameworkElement> _headerFactory;
    Func<string, string> _groupDisplay;
    ScrollViewer _sv;
    bool _hooked;
    int _cols = 1;
    int _curView = -1;
    int _lastFirst = -1;
    int _lastLast = -2;
    bool _hasHeaders;
    bool _layoutDirty = true;
    double _totalHeight;
    int[] _itemRow = new int[0];
    int[] _itemCol = new int[0];

    public int Columns { get { return _cols; } }
    public int LiveCount { get { return _live.Count + _liveHeaders.Count; } }
    public int ItemCount { get { return _items.Count; } }
    public int FirstVisibleRow { get { return _lastFirst; } }
    public int LastVisibleRow { get { return _lastLast; } }
    public bool IsVirtualized { get { return _items.Count > _live.Count; } }
    public List<FileItem> Items { get { return _items; } }
    public bool HasHeaders { get { return _hasHeaders; } }
    public int RowCountTotal { get { EnsureLayout(); return _rows.Count; } }
    public double TotalHeight { get { EnsureLayout(); return _totalHeight; } }
    public int HeaderCount { get { EnsureLayout(); int n = 0; for (int i = 0; i < _rows.Count; i++) if (_rows[i].IsHeader) n++; return n; } }

    public FileItem ItemAt(int i)
    {
        return i >= 0 && i < _items.Count ? _items[i] : null;
    }

    /// <summary>槽位尺寸：0 网格 98x116 / 1 单行 464x68 / 2 双行 464x92（v272：给 1.16× 悬停行、回弹与邻行让位留余量）/ 3 紧凑 76x92</summary>
    public void SetView(int mode)   // v84diag: 下面会写日志
    {
        int __oldView = _curView;
        double __oldIW = ItemWidth, __oldRH = RowHeight, __oldGW = GridCardW, __oldGG = GridGap;
        int __oldCols = GridCols;
        _gridMode = mode == 0;
        if (_gridMode)
        {
            CardLabel.GridMetrics gm = CardLabel.Metrics(GridCardWidthGuess());
            GridCardW = gm.CardWidth; GridGap = gm.Gap; GridCols = gm.Columns; GridContentX = 0;
            ItemWidth = gm.CardWidth + gm.Gap;
            RowHeight = CardLabel.GridRowHeight;
        }
        else
        {
            ItemWidth = mode == 3 ? CardLabel.CompactItemWidth : 464;
            RowHeight = mode == 3 ? 92 : (mode == 1 ? 68 : 92);
        }
        _curView = mode;
        // v251-perf: 同视图同几何不重建（关抽屉复位/切页回同视图时保住已建卡片，供内容签名跳过整表重建）
        if (__oldView == mode && __oldIW == ItemWidth && __oldRH == RowHeight
            && __oldGW == GridCardW && __oldGG == GridGap && __oldCols == GridCols)
            return;
        DropAll();
        _lastFirst = -1;
        _lastLast = -2;
        _layoutDirty = true;
        InvalidateMeasure();
    }

    // 网格模式下用当前面板宽度估一个初始几何（MeasureOverride 会按真实可用宽度重算）
    double GridCardWidthGuess()
    {
        double w = ActualWidth > 1 ? ActualWidth : 0;
        if (w <= 1 && _sv != null && _sv.ActualWidth > 1) w = _sv.ActualWidth;
        if (w <= 1 && _sv != null && _sv.ViewportWidth > 1) w = _sv.ViewportWidth;
        if (w <= 1) w = 480;
        return w;
    }

    public void SetItems(List<FileItem> items, Func<FileItem, FrameworkElement> factory)
    {
        SetGroupedItems(items, null, factory, null);
    }

    /// <summary>v104: 带分组标签的条目；labels[i] 与 items[i] 一一对应，同组连续。</summary>
    public void SetGroupedItems(List<FileItem> items, List<string> labels, Func<FileItem, FrameworkElement> factory, Func<string, int, FrameworkElement> headerFactory)
    {
        SetGroupedItems(items, labels, factory, headerFactory, null);
    }

    public void SetGroupedItems(List<FileItem> items, List<string> labels, Func<FileItem, FrameworkElement> factory, Func<string, int, FrameworkElement> headerFactory, Func<string, string> groupDisplay)
    {
        _items.Clear();
        if (items != null) _items.AddRange(items);
        _labels.Clear();
        if (labels != null) _labels.AddRange(labels);
        if (factory != null) _factory = factory;
        _headerFactory = headerFactory;
        _groupDisplay = groupDisplay;
        _hasHeaders = headerFactory != null && labels != null && labels.Count > 0;
        DropAll();
        _lastFirst = -1;
        _lastLast = -2;
        _layoutDirty = true;
        InvalidateMeasure();
    }

    /// <summary>清空（换页/销毁时）—— 走回收回调，让宿主同步摘字典</summary>
    public void ClearItems()
    {
        _items.Clear();
        _labels.Clear();
        _headerFactory = null;
        _groupDisplay = null;
        _hasHeaders = false;
        DropAll();
        _lastFirst = -1;
        _lastLast = -2;
        _layoutDirty = true;
        InvalidateMeasure();
    }

    void DropAll()
    {
        if (_live.Count > 0)
        {
            List<FrameworkElement> all = new List<FrameworkElement>(_live.Values);
            _live.Clear();
            for (int i = 0; i < all.Count; i++)
            {
                FrameworkElement fe = all[i];
                Children.Remove(fe);
                if (OnRecycle != null) OnRecycle(fe);
            }
        }
        if (_liveHeaders.Count > 0)
        {
            foreach (FrameworkElement fe in _liveHeaders.Values) Children.Remove(fe);
            _liveHeaders.Clear();
        }
    }

    ScrollViewer Owner()
    {
        if (_sv != null) return _sv;
        DependencyObject d = VisualTreeHelper.GetParent(this);
        while (d != null)
        {
            ScrollViewer s = d as ScrollViewer;
            if (s != null)
            {
                _sv = s;
                if (!_hooked)
                {
                    _hooked = true;
                    s.ScrollChanged += OnScrollChanged;
                }
                return s;
            }
            d = VisualTreeHelper.GetParent(d);
        }
        return null;
    }

    void OnScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        // 只关心纵向移动/视口变化；横向和尺寸微调忽略，避免无谓重排
        if (e.VerticalChange == 0 && e.ViewportHeightChange == 0 && e.ExtentHeightChange == 0) return;
        InvalidateMeasure();
    }

    void EnsureLayout()
    {
        EnsureLayout(_cols);
    }

    void EnsureLayout(int cols)
    {
        if (!_layoutDirty && cols == _cols) return;
        _cols = cols < 1 ? 1 : cols;
        _rows.Clear();
        int n = _items.Count;
        _itemRow = new int[n];
        _itemCol = new int[n];
        _totalHeight = 0;
        if (n > 0)
        {
            double y = 0;
            bool grouped = _hasHeaders && _labels.Count == n;
            int i = 0;
            while (i < n)
            {
                string lab = grouped ? (_labels[i] ?? "") : null;
                int j = n;
                if (grouped)
                {
                    j = i;
                    while (j < n && string.Equals(_labels[j] ?? "", lab, StringComparison.Ordinal)) j++;
                    if (_headerFactory != null && lab.Length > 0)
                    {
                        Row hr = new Row();
                        hr.Top = y;
                        hr.Height = HeaderHeight;
                        hr.First = -1;
                        hr.Count = j - i;
                        hr.IsHeader = true;
                        hr.Label = lab;
                        _rows.Add(hr);
                        y += HeaderHeight;
                    }
                }
                int p = i;
                while (p < j)
                {
                    int cnt = Math.Min(_cols, j - p);
                    int rowIndex = _rows.Count;
                    Row rr = new Row();
                    rr.Top = y;
                    rr.Height = RowHeight;
                    rr.First = p;
                    rr.Count = cnt;
                    rr.IsHeader = false;
                    rr.Label = lab;
                    _rows.Add(rr);
                    for (int k = 0; k < cnt; k++)
                    {
                        _itemRow[p + k] = rowIndex;
                        _itemCol[p + k] = k;
                    }
                    y += RowHeight;
                    p += cnt;
                }
                i = j;
            }
            _totalHeight = y;
        }
        _layoutDirty = false;
    }

    int RowAtOrBefore(double y)
    {
        if (_rows.Count == 0) return -1;
        int lo = 0, hi = _rows.Count - 1, ans = 0;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            if (_rows[mid].Top <= y + 0.01) { ans = mid; lo = mid + 1; }
            else hi = mid - 1;
        }
        return ans;
    }

    /// <summary>v274-scrollfx: 当前滚动偏移所在的分组名（拖动滚动条时的位置气泡数据源）；未分组/无表头返回 null。</summary>
    internal string GroupLabelAtOffset(double y)
    {
        if (!_hasHeaders || _items.Count == 0) return null;
        EnsureLayout();
        if (_rows.Count == 0) return null;
        if (y < 0) y = 0;
        int r = RowAtOrBefore(y);
        if (r < 0 || r >= _rows.Count) return null;
        string lab = _rows[r].Label;
        if (_groupDisplay != null && !string.IsNullOrEmpty(lab)) lab = _groupDisplay(lab);
        return string.IsNullOrEmpty(lab) ? null : lab;
    }

    protected override Size MeasureOverride(Size avail)
    {
        double w = avail.Width;
        if (double.IsInfinity(w) || double.IsNaN(w) || w <= 1) w = ActualWidth > 1 ? ActualWidth : Ui.DrawerWidth;
        if (ItemWidth < 8) ItemWidth = 100;
        if (RowHeight < 8) RowHeight = 116;
        int cols;
        if (_gridMode)
        {
            CardLabel.GridMetrics gm = CardLabel.Metrics(w);
            GridCardW = gm.CardWidth;
            GridGap = gm.Gap;
            cols = gm.Columns;
            GridCols = cols;
            GridContentX = Math.Max(0, (w - gm.ContentWidth) / 2);
            ItemWidth = GridCardW + GridGap;
            RowHeight = CardLabel.GridRowHeight;
        }
        else
        {
            cols = Math.Max(1, (int)Math.Floor(Math.Max(1.0, w) / ItemWidth));
        }
        EnsureLayout(cols);
        if (_items.Count == 0) { Realize(-1, -1, w); return new Size(w, 0); }
        ScrollViewer sv = Owner();
        double off = sv != null ? sv.VerticalOffset : 0;
        double vh;
        if (sv != null && sv.ViewportHeight > 1) vh = sv.ViewportHeight;
        else if (!double.IsInfinity(avail.Height) && avail.Height > 1) vh = avail.Height;
        else vh = 800;
        int first = Math.Max(0, RowAtOrBefore(off) - 1);
        int last = Math.Min(_rows.Count - 1, RowAtOrBefore(off + vh) + 1);
        Realize(first, last, w);
        // v234: 已挂载行卡片悬停时自身 InvalidateMeasure（改字号/行高/列宽），父面板必须替它重新 Measure 才会真正重排
        if (!_gridMode)
        {
            foreach (KeyValuePair<int, FrameworkElement> kv in _live)
            {
                FrameworkElement fe = kv.Value;
                if (fe == null) continue;
                try { if (!fe.IsMeasureValid) fe.Measure(new Size(ItemWidth, RowHeight)); }
                catch (Exception __ex) { Log.Swallow(__ex); }
            }
        }
        return new Size(w, _totalHeight);
    }

    void Realize(int first, int last, double w)
    {
        if (_factory == null && _headerFactory == null)
        {
            DropAll();
            LogLive(first, last);
            return;
        }
        // 回收窗口外的卡片
        List<int> gone = null;
        foreach (KeyValuePair<int, FrameworkElement> kv in _live)
        {
            int k = kv.Key;
            int r = (k >= 0 && k < _itemRow.Length) ? _itemRow[k] : -1;
            if (r < first || r > last)
            {
                if (gone == null) gone = new List<int>();
                gone.Add(k);
            }
        }
        if (gone != null)
        {
            for (int i = 0; i < gone.Count; i++)
            {
                int k = gone[i];
                FrameworkElement fe;
                if (!_live.TryGetValue(k, out fe)) continue;
                _live.Remove(k);
                Children.Remove(fe);
                if (OnRecycle != null) OnRecycle(fe);
            }
        }
        // 回收窗口外的表头（不进 OnRecycle）
        List<int> hgone = null;
        foreach (KeyValuePair<int, FrameworkElement> kv in _liveHeaders)
        {
            if (kv.Key < first || kv.Key > last)
            {
                if (hgone == null) hgone = new List<int>();
                hgone.Add(kv.Key);
            }
        }
        if (hgone != null)
        {
            for (int i = 0; i < hgone.Count; i++)
            {
                FrameworkElement fe;
                if (!_liveHeaders.TryGetValue(hgone[i], out fe)) continue;
                _liveHeaders.Remove(hgone[i]);
                Children.Remove(fe);
            }
        }
        if (first >= 0 && last >= 0 && first < _rows.Count)
        {
            for (int r = first; r <= last && r < _rows.Count; r++)
            {
                Row row = _rows[r];
                if (row.IsHeader)
                {
                    if (_headerFactory == null || _liveHeaders.ContainsKey(r)) continue;
                    FrameworkElement fe = null;
                    try { fe = _headerFactory(row.Label, row.Count); }
                    catch (Exception ex) { Log.Write("cardpanel header err " + ex.GetType().Name + ": " + ex.Message); }
                    if (fe == null) continue;
                    _liveHeaders[r] = fe;
                    Children.Add(fe);
                    fe.Measure(new Size(Math.Max(1.0, w), HeaderHeight));
                }
                else
                {
                    if (_factory == null) continue;
                    for (int i = row.First; i < row.First + row.Count && i < _items.Count; i++)
                    {
                        if (i < 0 || _live.ContainsKey(i)) continue;
                        FrameworkElement fe = null;
                        try { fe = _factory(_items[i]); }
                        catch (Exception ex) { Log.Write("cardpanel make err " + ex.GetType().Name + ": " + ex.Message); }
                        if (fe == null) continue;
                        _live[i] = fe;
                        Children.Add(fe);
                        fe.Measure(new Size(ItemWidth, RowHeight));
                    }
                }
            }
        }
        LogLive(first, last);
    }

    void LogLive(int first, int last)
    {
        if (first != _lastFirst || last != _lastLast)
        {
            _lastFirst = first;
            _lastLast = last;
            Log.Write("cardpanel rows=" + first + "-" + last + " of " + _rows.Count + " live=" + (_live.Count + _liveHeaders.Count)
                + " total=" + _items.Count + " cols=" + _cols + " hdr=" + _liveHeaders.Count);
        }
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (_layoutDirty) EnsureLayout();
        foreach (KeyValuePair<int, FrameworkElement> kv in _live)
        {
            int k = kv.Key;
            if (k < 0 || k >= _items.Count) continue;
            int rowIndex = (k < _itemRow.Length) ? _itemRow[k] : -1;
            int col = (k < _itemCol.Length) ? _itemCol[k] : 0;
            if (rowIndex < 0 || rowIndex >= _rows.Count) continue;
            Row rr = _rows[rowIndex];
            if (_gridMode)
                kv.Value.Arrange(new Rect(GridContentX + col * (GridCardW + GridGap), rr.Top, GridCardW + GridGap, RowHeight));
            else
                kv.Value.Arrange(new Rect(col * ItemWidth, rr.Top, ItemWidth, RowHeight));
        }
        foreach (KeyValuePair<int, FrameworkElement> kv in _liveHeaders)
        {
            if (kv.Key < 0 || kv.Key >= _rows.Count) continue;
            Row rr = _rows[kv.Key];
            kv.Value.Arrange(new Rect(0, rr.Top, finalSize.Width, HeaderHeight));
        }
        return finalSize;
    }

    public int IndexOfKey(string key)
    {
        if (string.IsNullOrEmpty(key)) return -1;
        for (int i = 0; i < _items.Count; i++)
        {
            if (string.Equals(_items[i].Key, key, StringComparison.Ordinal)) return i;
        }
        return -1;
    }

    /// <summary>把某一项滚进可视区（同时触发按需建卡）</summary>
    public bool ScrollToKey(string key)
    {
        int idx = IndexOfKey(key);
        if (idx < 0) return false;
        ScrollViewer sv = Owner();
        if (sv == null) return false;
        EnsureLayout();
        if (_rows.Count == 0 || idx >= _itemRow.Length) return false;
        Row rr = _rows[_itemRow[idx]];
        double vh = sv.ViewportHeight > 1 ? sv.ViewportHeight : 600;
        double target = rr.Top - vh / 2 + rr.Height / 2;
        if (target < 0) target = 0;
        sv.ScrollToVerticalOffset(target);
        return true;
    }

    /// <summary>v1.2.2: 首排对齐目标偏移——行顶贴视口顶，末尾夹到最大可滚动位置。</summary>
    public static double ScrollTopTarget(double rowTop, double maxScroll)
    {
        double target = rowTop;
        double max = maxScroll > 0 ? maxScroll : 0;
        if (target > max) target = max;
        if (target < 0) target = 0;
        return target;
    }

    /// <summary>v1.2.2: 把某一项所在整行/行贴到可视区第一排（末尾滚到最大可滚动位置，不改布局）</summary>
    public bool ScrollToKeyTop(string key)
    {
        int idx = IndexOfKey(key);
        if (idx < 0) return false;
        ScrollViewer sv = Owner();
        if (sv == null) return false;
        EnsureLayout();
        if (_rows.Count == 0 || idx >= _itemRow.Length) return false;
        Row rr = _rows[_itemRow[idx]];
        double vh = sv.ViewportHeight > 1 ? sv.ViewportHeight : 600;
        double max = Math.Max(0.0, _totalHeight - vh);
        double target = ScrollTopTarget(rr.Top, max);
        sv.ScrollToVerticalOffset(target);
        return true;
    }

    /// <summary>v231: 按分组标签找组头行的顶部偏移（找不到返回 -1）</summary>
    public double GroupTop(string label)
    {
        if (string.IsNullOrEmpty(label)) return -1;
        EnsureLayout();
        for (int i = 0; i < _rows.Count; i++)
        {
            if (_rows[i].IsHeader && string.Equals(_rows[i].Label, label, StringComparison.Ordinal)) return _rows[i].Top;
        }
        return -1;
    }

    /// <summary>v231: 当前已实例化的分组表头元素（供滚动定位后短暂点亮；未实例化返回 null）</summary>
    public FrameworkElement GroupHeaderView(string label)
    {
        if (string.IsNullOrEmpty(label)) return null;
        EnsureLayout();
        for (int i = 0; i < _rows.Count; i++)
        {
            if (!_rows[i].IsHeader || !string.Equals(_rows[i].Label, label, StringComparison.Ordinal)) continue;
            FrameworkElement fe;
            return _liveHeaders.TryGetValue(i, out fe) ? fe : null;
        }
        return null;
    }


    /// <summary>v110: 当前已建卡的实卡片，按索引升序（首屏 stagger 错峰用）</summary>
    public List<FrameworkElement> LiveInOrder()
    {
        List<int> keys = new List<int>(_live.Keys);
        keys.Sort();
        List<FrameworkElement> r = new List<FrameworkElement>(keys.Count);
        for (int i = 0; i < keys.Count; i++)
        {
            FrameworkElement fe = _live[keys[i]];
            if (fe != null) r.Add(fe);
        }
        return r;
    }

    /// <summary>v104: 把任意偏移吸到所在行的顶部（恢复/保存滚动位置用）</summary>
    public double SnapOffset(double v)
    {
        EnsureLayout();
        if (_rows.Count == 0 || v <= 0) return 0;
        int r = RowAtOrBefore(v);
        if (r < 0) r = 0;
        return _rows[r].Top;
    }

    /// <summary>v104: 滚轮一格——返回当前行上/下一行的顶部（分组时按真实行高走，跳过表头用）</summary>
    public double WheelStep(double off, int dir)
    {
        EnsureLayout();
        if (_rows.Count == 0) return 0;
        int r = RowAtOrBefore(off);
        int t = r + (dir > 0 ? 1 : (dir < 0 ? -1 : 0));
        if (t < 0) t = 0;
        if (t > _rows.Count - 1) t = _rows.Count - 1;
        return _rows[t].Top;
    }

    /// <summary>v104: 键盘方向导航的下一项索引（dCol=±1 横向按索引相邻；dRow=±1 纵向按可视行相邻，跳过表头）</summary>
    public int NavTarget(int cur, int dCol, int dRow)
    {
        EnsureLayout();
        if (cur < 0 || cur >= _items.Count) return -1;
        if (dRow == 0)
        {
            int n = cur + dCol;
            return (n >= 0 && n < _items.Count) ? n : -1;
        }
        if (cur >= _itemRow.Length) return -1;
        int r = _itemRow[cur];
        int col = _itemCol[cur];
        int step = dRow > 0 ? 1 : -1;
        int r2 = r + step;
        while (r2 >= 0 && r2 < _rows.Count && _rows[r2].IsHeader) r2 += step;
        if (r2 < 0 || r2 >= _rows.Count) return -1;
        Row tr = _rows[r2];
        int tc = Math.Min(col, Math.Max(0, tr.Count - 1));
        return tr.First + tc;
    }
}
