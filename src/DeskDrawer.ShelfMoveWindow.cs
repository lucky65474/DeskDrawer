using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

/// <summary>1.2.0 (L4): 收纳盒迁移清单窗口——旧用户可逐项勾选哪些内容迁入新的固定收纳盒。
/// 纯 UI，文件操作全部由调用方在确认后交给 ShelfMigrator。</summary>
sealed class ShelfMoveWindow : Window
{
    readonly List<ShelfMoveEntry> _entries;
    readonly HashSet<string> _checked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    readonly StackPanel _list = new StackPanel();
    TextBlock _count;
    Border _go;
    bool _dismissed;
    bool _confirmed;

    public List<string> SelectedNames
    {
        get
        {
            List<string> r = new List<string>();
            for (int i = 0; i < _entries.Count; i++)
                if (_checked.Contains(_entries[i].Name)) r.Add(_entries[i].Name);
            return r;
        }
    }
    public bool Dismissed { get { return _dismissed; } }
    public bool Confirmed { get { return _confirmed; } }

    public ShelfMoveWindow(string oldPath, string newPath, List<ShelfMoveEntry> entries, bool broad, string hint)
    {
        _entries = entries ?? new List<ShelfMoveEntry>();
        for (int i = 0; i < _entries.Count; i++) if (_entries[i].IsDefaultChecked) _checked.Add(_entries[i].Name);

        Title = "整理收纳盒位置";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        Width = 500;
        MaxHeight = 720;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ShowInTaskbar = true;
        Topmost = true;
        FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI");
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

        Border root = new Border();
        root.Background = UiTheme.Bg1;
        root.BorderBrush = UiTheme.Stroke;
        root.BorderThickness = new Thickness(1);
        root.CornerRadius = new CornerRadius(Ui.RLg);
        root.Padding = new Thickness(20, 18, 20, 16);
        Content = root;

        StackPanel sp = new StackPanel();
        root.Child = sp;
        sp.Children.Add(Ui.Txt("整理收纳盒位置", Ui.FsTitle, UiTheme.Text1, FontWeights.SemiBold));

        TextBlock sub = Ui.Txt("收纳盒现在统一放在所选文件夹下的固定文件夹「" + ShelfNaming.FixedName + "」中，不再把整个父文件夹当成收纳盒。",
            Ui.FsLabel, UiTheme.Text2, FontWeights.Normal);
        sub.TextWrapping = TextWrapping.Wrap;
        sub.Margin = new Thickness(0, 6, 0, 10);
        sp.Children.Add(sub);

        Border paths = new Border();
        paths.Background = UiTheme.Bg2;
        paths.CornerRadius = new CornerRadius(Ui.RSm);
        paths.Padding = new Thickness(12, 9, 12, 9);
        StackPanel ps = new StackPanel();
        AddPathLine(ps, "旧位置", oldPath, UiTheme.Text3);
        TextBlock arrow = Ui.Txt("↓", Ui.FsLabel, UiTheme.Accent, FontWeights.SemiBold);
        arrow.Margin = new Thickness(0, 3, 0, 3);
        ps.Children.Add(arrow);
        AddPathLine(ps, "新位置", newPath, UiTheme.Text1);
        paths.Child = ps;
        sp.Children.Add(paths);

        if (broad)
        {
            Border warn = new Border();
            warn.Background = UiTheme.Overlay;
            warn.BorderBrush = UiTheme.Danger;
            warn.BorderThickness = new Thickness(1);
            warn.CornerRadius = new CornerRadius(Ui.RSm);
            warn.Padding = new Thickness(12, 8, 12, 8);
            warn.Margin = new Thickness(0, 10, 0, 0);
            TextBlock wt = Ui.Txt("旧位置是磁盘根目录或范围很大的文件夹，为避免误搬系统文件，下面各项默认全部不勾选。请只勾选确实要迁移的内容；未勾选的内容会留在原位置。",
                Ui.FsLabel, UiTheme.Text1, FontWeights.Normal);
            wt.TextWrapping = TextWrapping.Wrap;
            warn.Child = wt;
            sp.Children.Add(warn);
        }
        else if (!string.IsNullOrEmpty(hint))
        {
            TextBlock ht = Ui.Txt(hint, Ui.FsLabel, UiTheme.Text3, FontWeights.Normal);
            ht.TextWrapping = TextWrapping.Wrap;
            ht.Margin = new Thickness(0, 10, 0, 0);
            sp.Children.Add(ht);
        }

        _count = Ui.Txt("", Ui.FsLabel, UiTheme.Text2, FontWeights.SemiBold);
        _count.Margin = new Thickness(0, 12, 0, 6);
        sp.Children.Add(_count);
        StackPanel selBar = new StackPanel();
        selBar.Orientation = Orientation.Horizontal;
        selBar.Margin = new Thickness(0, 0, 0, 6);
        selBar.Children.Add(SmallLink("全选", delegate { for (int i = 0; i < _entries.Count; i++) _checked.Add(_entries[i].Name); Rebuild(); }));
        selBar.Children.Add(SmallLink("全不选", delegate { _checked.Clear(); Rebuild(); }));
        sp.Children.Add(selBar);

        ScrollViewer sv = new ScrollViewer();
        sv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        sv.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        sv.MaxHeight = 280;
        sv.Content = _list;
        sp.Children.Add(sv);

        StackPanel btns = new StackPanel();
        btns.Orientation = Orientation.Horizontal;
        btns.HorizontalAlignment = HorizontalAlignment.Right;
        btns.Margin = new Thickness(0, 12, 0, 0);
        Border keep = MakeButton("暂不迁移", false);
        keep.Margin = new Thickness(0, 0, 8, 0);
        keep.MouseLeftButtonUp += delegate { _dismissed = true; Close(); };
        btns.Children.Add(keep);
        _go = MakeButton("", true);
        _go.MouseLeftButtonUp += delegate
        {
            if (_entries.Count > 0 && _checked.Count == 0) return; // 不想迁移请点「暂不迁移」
            // 必须显式设置 DialogResult=true：仅调用 Close() 时 ShowDialog() 返回 false，
            // 确认会被当成「取消」，迁移请求永远不会开始。
            _confirmed = true;
            try { DialogResult = true; }
            catch { Close(); }
        };
        btns.Children.Add(_go);
        sp.Children.Add(btns);

        PreviewKeyDown += delegate(object s, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) { _dismissed = true; Close(); e.Handled = true; }
        };
        Rebuild();
    }

    void Rebuild()
    {
        _list.Children.Clear();
        for (int i = 0; i < _entries.Count; i++)
        {
            ShelfMoveEntry it = _entries[i];
            bool on = _checked.Contains(it.Name);
            Border row = new Border();
            row.Background = UiTheme.Bg2;
            row.CornerRadius = new CornerRadius(Ui.RRow);
            row.Padding = new Thickness(10, 7, 10, 7);
            row.Margin = new Thickness(0, 0, 0, 5);
            row.Cursor = Cursors.Hand;
            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Border box = new Border();
            box.Width = 16; box.Height = 16; box.CornerRadius = new CornerRadius(4);
            box.Background = on ? UiTheme.Accent : Brushes.Transparent;
            box.BorderBrush = on ? UiTheme.Accent : UiTheme.Text3;
            box.BorderThickness = new Thickness(1.5);
            box.VerticalAlignment = VerticalAlignment.Center;
            TextBlock tick = Ui.Md("\uE73E", 10, UiTheme.OnAccent);
            tick.HorizontalAlignment = HorizontalAlignment.Center;
            tick.VerticalAlignment = VerticalAlignment.Center;
            tick.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            box.Child = tick;
            Grid.SetColumn(box, 0);
            g.Children.Add(box);
            TextBlock name = Ui.Txt(it.Name, Ui.FsBodyS, UiTheme.Text1, FontWeights.Normal);
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            name.VerticalAlignment = VerticalAlignment.Center;
            name.Margin = new Thickness(6, 0, 8, 0);
            Grid.SetColumn(name, 1);
            g.Children.Add(name);
            TextBlock meta = Ui.Txt(ShelfMovePlan.Summary(it), Ui.FsLabel, UiTheme.Text3, FontWeights.Normal);
            meta.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(meta, 2);
            g.Children.Add(meta);
            row.Child = g;
            row.MouseLeftButtonUp += delegate
            {
                if (_checked.Contains(it.Name)) _checked.Remove(it.Name); else _checked.Add(it.Name);
                Rebuild();
            };
            _list.Children.Add(row);
        }
        if (_entries.Count == 0)
        {
            TextBlock none = Ui.Txt("旧位置里没有可迁移的文件或文件夹，可以直接切换位置。", Ui.FsLabel, UiTheme.Text3, FontWeights.Normal);
            none.TextWrapping = TextWrapping.Wrap;
            none.Margin = new Thickness(0, 4, 0, 8);
            _list.Children.Add(none);
        }
        int n = _checked.Count;
        _count.Text = "选择要迁移的内容（已勾选 " + n + " / " + _entries.Count + " 项）";
        TextBlock gt = _go.Tag as TextBlock;
        if (gt != null) gt.Text = _entries.Count == 0 ? "直接切换位置" : ("迁移所选 " + n + " 项");
        _go.Opacity = (_entries.Count > 0 && n == 0) ? 0.45 : 1.0;
    }

    void AddPathLine(StackPanel ps, string label, string path, Brush color)
    {
        StackPanel row = new StackPanel();
        row.Orientation = Orientation.Horizontal;
        TextBlock l = Ui.Txt(label + "  ", Ui.FsLabel, UiTheme.Text3, FontWeights.Normal);
        l.VerticalAlignment = VerticalAlignment.Top;
        row.Children.Add(l);
        TextBlock p = Ui.Txt(path ?? "", Ui.FsLabel, color, FontWeights.Medium);
        p.TextWrapping = TextWrapping.Wrap;
        p.MaxWidth = 360;
        row.Children.Add(p);
        ps.Children.Add(row);
    }

    Border SmallLink(string text, Action act)
    {
        TextBlock t = Ui.Txt(text, Ui.FsLabel, UiTheme.Accent, FontWeights.Medium);
        Border b = new Border();
        b.Padding = new Thickness(8, 3, 8, 3);
        b.CornerRadius = new CornerRadius(Ui.RSm);
        b.Background = Brushes.Transparent;
        b.Cursor = Cursors.Hand;
        b.Child = t;
        b.MouseLeftButtonUp += delegate { act(); };
        return b;
    }

    Border MakeButton(string text, bool primary)
    {
        Border b = new Border();
        b.Padding = new Thickness(16, 7, 16, 7);
        b.CornerRadius = new CornerRadius(Ui.RSm);
        b.Cursor = Cursors.Hand;
        b.Background = primary ? UiTheme.Accent : UiTheme.Bg2;
        b.BorderBrush = primary ? UiTheme.Accent : UiTheme.Stroke;
        b.BorderThickness = new Thickness(1);
        TextBlock t = Ui.Txt(text, Ui.FsLabel, primary ? UiTheme.OnAccent : UiTheme.Text1, FontWeights.SemiBold);
        b.Child = t;
        b.Tag = t;
        return b;
    }
}
