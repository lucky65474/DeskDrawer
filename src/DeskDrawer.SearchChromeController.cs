using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

/// <summary>v181-searchctl: 搜索框构建（Ctrl F 键帽、提示、范围药丸、筛选/排序图标按钮）、范围切换与搜索防抖；L4，壳字段经 ISearchChromeHost 读写。</summary>
sealed class SearchChromeController
{
    readonly ISearchChromeHost _h;

    internal SearchChromeController(ISearchChromeHost h) { _h = h; }
    string Shortcut(string id)
    {
        try
        {
            IDrawerHost a = _h.App;
            return a != null && a.S != null ? a.S.GetShortcut(id) : KeyMap.DefaultOf(id);
        }
        catch (Exception __ex) { Log.Swallow(__ex); return KeyMap.DefaultOf(id); }
    }


    /// <summary>v66: 从 BuildUi 抽出的界面块（纯搬运，逻辑不变）</summary>
    internal void BuildSearchBar(Grid grid)
    {
        // v105 batch1: single search row; filter / sort become icon flyouts
        _h.SortBtnTxt = null;
        _h.SortBtn = null;
        _h.FilterBar = null;
        Grid row = new Grid();
        row.Margin = new Thickness(0, 8, 0, 0);   // v131 Shell v2: 搜索行 42 高，与页签行距 8
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        Border searchBox = new Border
        {
            Height = 42, CornerRadius = new CornerRadius(Ui.RCard), Background = UiTheme.Bg1,
            BorderBrush = UiTheme.Stroke, BorderThickness = new Thickness(1)
        };
        Grid searchGrid = new Grid();
        searchBox.Child = searchGrid;
        searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        TextBlock glass = Ui.Md("\uE721", 16, UiTheme.Text3);
        glass.Margin = new Thickness(12, 0, 8, 0);
        glass.VerticalAlignment = VerticalAlignment.Center;
        searchGrid.Children.Add(glass);
        Grid.SetColumn(glass, 0);

        _h.Search = new TextBox();
        _h.Search.Background = Brushes.Transparent;
        _h.Search.BorderThickness = new Thickness(0);
        _h.Search.Foreground = UiTheme.Text1;
        _h.Search.CaretBrush = UiTheme.Text1;
        _h.Search.SelectionBrush = UiTheme.Accent;
        _h.Search.FontSize = Ui.FsBodyS;   // v131: 13/20
        _h.Search.Padding = new Thickness(0, 0, 8, 0);
        _h.Search.VerticalContentAlignment = VerticalAlignment.Center;
        _h.Search.FocusVisualStyle = Ui.FocusRingStyle();
        _h.Search.TextChanged += delegate { _h.SearchChanged(); };
        _h.Search.GotKeyboardFocus += delegate { _h.UpdateHint(); };
        _h.Search.LostKeyboardFocus += delegate { _h.UpdateHint(); };
        searchGrid.Children.Add(_h.Search);
        Grid.SetColumn(_h.Search, 1);

        _h.Hint = Ui.Txt("搜索应用、文件或收纳盒", Ui.FsBodyS, UiTheme.Text3, FontWeights.Normal);
        _h.Hint.VerticalAlignment = VerticalAlignment.Center;
        _h.Hint.IsHitTestVisible = false;
        searchGrid.Children.Add(_h.Hint);
        Grid.SetColumn(_h.Hint, 1);

        Border scope = new Border
        {
            Height = 20, CornerRadius = new CornerRadius(Ui.RXs), BorderBrush = UiTheme.Stroke, BorderThickness = new Thickness(1),
            Background = Brushes.Transparent, Padding = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 4, 0), Cursor = Cursors.Hand, Visibility = Visibility.Collapsed,
            ToolTip = "搜索范围（点击切换：全部 → 应用 → 文件 → 收纳）"
        };
        _h.ScopeTxt = Ui.Txt("全部", Ui.FsCaption, UiTheme.Text2, FontWeights.Medium);
        _h.ScopeTxt.VerticalAlignment = VerticalAlignment.Center;
        _h.ScopeTxt.IsHitTestVisible = false;
        scope.Child = _h.ScopeTxt;
        _h.ScopeBtn = scope;
        scope.MouseLeftButtonDown += delegate { _h.CycleSearchScope(); };
        searchGrid.Children.Add(scope);
        Grid.SetColumn(scope, 2);

        Border keycap = new Border
        {
            Height = 20, CornerRadius = new CornerRadius(Ui.RXs), BorderBrush = UiTheme.Stroke, BorderThickness = new Thickness(1),
            Background = Brushes.Transparent, Padding = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0), IsHitTestVisible = false
        };
        keycap.Child = Ui.Txt(KeyMap.Display(Shortcut(KeyMap.Search)), Ui.FsCaption, UiTheme.Text3, FontWeights.Medium);
        searchGrid.Children.Add(keycap);
        Grid.SetColumn(keycap, 3);

        Grid.SetColumn(searchBox, 0);
        row.Children.Add(searchBox);

        _h.FilterBtn = _h.TopIconButton("筛选：全部", "\uE71C", delegate { _h.OpenFilterMenuFrom(_h.FilterBtn); }, 36, 16, new Thickness(8, 0, 0, 0));
        _h.FilterGlyph = _h.FilterBtn.Tag as TextBlock;
        Grid.SetColumn(_h.FilterBtn, 1);
        row.Children.Add(_h.FilterBtn);

        _h.SortBtn = _h.TopIconButton("排序：名称 / 类型 / 大小 / 修改时间", "\uE8CB", delegate { _h.OpenSortMenuFrom(_h.SortBtn); }, 36, 16, new Thickness(4, 0, 0, 0));
        Grid.SetColumn(_h.SortBtn, 2);
        row.Children.Add(_h.SortBtn);

        Grid.SetRow(row, 2);
        grid.Children.Add(row);
        _h.UpdateFilterVisual();
    }

    // v126 #4: 搜索范围（全部/应用/文件/收纳）
    internal static string SearchScopeLabel(string sc)
    {
        if (sc == "apps") return "应用";
        if (sc == "files") return "文件";
        if (sc == "shelf") return "收纳";
        return "全部";
    }

    internal void UpdateSearchScopeVisual()
    {
        if (_h.ScopeBtn == null || _h.ScopeTxt == null) return;
        string q = _h.Search == null ? "" : (_h.Search.Text ?? "").Trim();
        _h.ScopeBtn.Visibility = q.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        _h.ScopeTxt.Text = SearchScopeLabel(_h.SearchScope);
        _h.ScopeBtn.BorderBrush = _h.SearchScope != "all" ? UiTheme.Accent : UiTheme.Stroke;
        _h.ScopeBtn.ToolTip = "搜索范围：" + SearchScopeLabel(_h.SearchScope) + "（点击切换）";
    }

    internal void CycleSearchScope()
    {
        if (_h.SearchScope == "apps") _h.SearchScope = "files";
        else if (_h.SearchScope == "files") _h.SearchScope = "shelf";
        else if (_h.SearchScope == "shelf") _h.SearchScope = "all";
        else _h.SearchScope = "apps";
        _h.UpdateSearchScopeVisual();
        Log.Write("search scope " + _h.SearchScope);
        _h.SearchNow();
        if (_h.Search != null) _h.Search.Focus();
    }

/// <summary>v66: 搜索框输入防抖 180ms；清空立即刷新，避免每敲一个字就重建整个栅格</summary>
internal void SearchChanged()
{
    try
    {
        if (_h.SearchTimer == null)
        {
            _h.SearchTimer = new DispatcherTimer();
            _h.SearchTimer.Interval = TimeSpan.FromMilliseconds(180);
            _h.SearchTimer.Tick += delegate
            {
                _h.SearchTimer.Stop();
                _h.Rebuild(RebuildFx.Search);
            };
        }
        _h.SearchTimer.Stop();
        _h.UpdateSearchScopeVisual();
        string q = _h.Search == null ? "" : (_h.Search.Text ?? "");
        if (q.Length == 0) { _h.SearchScope = "all"; _h.UpdateSearchScopeVisual(); _h.Rebuild(RebuildFx.Search); return; }
        _h.SearchTimer.Start();
    }
    catch (Exception ex) { Log.Write("search debounce fail " + ex.Message); _h.Rebuild(RebuildFx.Search); }
}

/// <summary>v66: Esc / 清空按钮直接生效时绕开防抖</summary>
internal void SearchNow()
{
    try { if (_h.SearchTimer != null) _h.SearchTimer.Stop(); } catch (Exception __ex) { Log.Swallow(__ex); }
    _h.UpdateSearchScopeVisual();
    _h.Rebuild(RebuildFx.Search);
}
}
