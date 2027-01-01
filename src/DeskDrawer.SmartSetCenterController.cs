// v152: 智能集合中心覆盖层控制器（L4，只经 ISmartSetCenterHost 访问装配壳）。
// UI 与增删改逻辑从 DrawerWindow.SmartSets.cs 整体搬入；DrawerWindow 侧只留薄转发壳。
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

sealed class SmartSetCenterController
{
    readonly ISmartSetCenterHost _h;
    UIElement _root;
    StackPanel _list;
    TextBlock _info;

    internal SmartSetCenterController(ISmartSetCenterHost h)
    {
        _h = h;
    }

    internal void Open()
    {
        try
        {
            if (!_h.IsUiThread) { _h.PostToUi(Open); return; }
            if (_h.OverlayOpen) return;
            Close();
            Build();
            Log.Write("smart set center open");
        }
        catch (Exception ex) { Log.Swallow(ex); }
    }

    internal void Close()
    {
        if (_root == null) return;
        UIElement closing = _root;
        _root = null;
        _list = null;
        _info = null;
        _h.RemoveOverlayAnimated(closing);   // v110
        Log.Write("smart set center close");
    }

    void Build()
    {
        Grid root = new Grid();
        Panel.SetZIndex(root, 270);

        Border dim = new Border();
        dim.Background = UiTheme.Scrim;
        dim.MouseLeftButtonDown += delegate { Close(); };
        root.Children.Add(dim);

        Grid host = new Grid();
        host.Background = Brushes.Transparent;
        root.Children.Add(host);

        Border card = new Border();
        card.Width = Ui.OverlayWidth;
        card.MaxHeight = 640;
        card.VerticalAlignment = VerticalAlignment.Top;
        card.HorizontalAlignment = HorizontalAlignment.Center;
        card.Margin = new Thickness(0, 56, 0, 0);
        card.Background = UiTheme.Bg1;
        card.BorderBrush = UiTheme.Stroke;
        card.BorderThickness = new Thickness(1);
        card.CornerRadius = new CornerRadius(Ui.RCard);
        card.Focusable = true;
        Ui.Shadow(card, 28, 0.45, 6);
        card.PreviewKeyDown += delegate(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) { e.Handled = true; Close(); }
        };
        host.Children.Add(card);
        Ui.DismissOnOutsideClick(host, Close);   // v223: click outside the card closes this overlay

        Grid g = new Grid();
        g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        card.Child = g;

        Grid hd = new Grid();
        hd.Margin = new Thickness(18, 16, 14, 8);
        StackPanel ht = new StackPanel();
        ht.HorizontalAlignment = HorizontalAlignment.Left;
        ht.Margin = new Thickness(0, 0, 30, 0);
        ht.Children.Add(Ui.Txt("智能集合", Ui.FsSection, UiTheme.Text1, FontWeights.Bold));
        TextBlock sub = Ui.Txt("把当前筛选、标签和搜索词存成一键入口，点击即可回到这组文件", Ui.FsLabel, UiTheme.Text3, FontWeights.Normal);
        sub.Margin = new Thickness(0, 3, 0, 0);
        sub.TextWrapping = TextWrapping.Wrap;
        sub.HorizontalAlignment = HorizontalAlignment.Left;
        sub.MaxWidth = 330;
        ht.Children.Add(sub);
        hd.Children.Add(ht);
        Border xb = _h.TcIconButton("\uE711", "关闭", delegate { Close(); });
        xb.HorizontalAlignment = HorizontalAlignment.Right;
        xb.VerticalAlignment = VerticalAlignment.Top;
        hd.Children.Add(xb);
        Grid.SetRow(hd, 0);
        g.Children.Add(hd);

        _list = new StackPanel();
        _list.Margin = new Thickness(10, 2, 10, 6);
        ScrollViewer sv = new ScrollViewer();
        sv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        sv.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        sv.MaxHeight = 420;
        sv.Content = _list;
        Ui.DarkScrollBars(sv);
        Grid.SetRow(sv, 1);
        g.Children.Add(sv);

        Grid ft = new Grid();
        ft.Margin = new Thickness(16, 4, 12, 12);
        ft.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        ft.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        ft.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _info = Ui.Txt("", Ui.FsCaption, UiTheme.Text3, FontWeights.Normal);
        _info.VerticalAlignment = VerticalAlignment.Center;
        _info.TextTrimming = TextTrimming.CharacterEllipsis;
        ft.Children.Add(_info);
        Border save = _h.TcButton("保存当前…", true, delegate { SaveCurrent(); });
        Grid.SetColumn(save, 1);
        ft.Children.Add(save);
        Border close = _h.TcButton("关闭", false, delegate { Close(); });
        Grid.SetColumn(close, 2);
        ft.Children.Add(close);
        Grid.SetRow(ft, 2);
        g.Children.Add(ft);

        _root = root;
        _h.AddOverlay(root);
        _h.OverlayOpenFx(root);   // v110
        RebuildList();
        card.Focus();
    }

    void RebuildList()
    {
        if (_list == null) return;
        Settings s = _h.Settings;
        List<SmartSet> list = SmartSetsHelper.DecodeList(s != null ? s.SmartSets : "");
        _list.Children.Clear();
        if (list.Count == 0)
        {
            TextBlock empty = Ui.Txt("还没有智能集合。\n先选好筛选、标签或搜索词，再点下面的「保存当前…」。", Ui.FsLabel, UiTheme.Text3, FontWeights.Normal);
            empty.TextWrapping = TextWrapping.Wrap;
            empty.Margin = new Thickness(12, 22, 12, 22);
            empty.LineHeight = 20;
            _list.Children.Add(empty);
        }
        else
        {
            for (int i = 0; i < list.Count; i++)
            {
                SmartSet item = list[i];
                Border row = new Border();
                row.CornerRadius = new CornerRadius(Ui.RRow);
                row.Background = UiTheme.Bg2;
                row.BorderBrush = UiTheme.Stroke;
                row.BorderThickness = new Thickness(1);
                row.Margin = new Thickness(2, 3, 2, 3);
                row.Padding = new Thickness(10, 8, 6, 8);
                Grid rg = new Grid();
                rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                rg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                StackPanel tx = new StackPanel();
                tx.Children.Add(Ui.Txt(item.Name, Ui.FsLabel, UiTheme.Text1, FontWeights.Medium));
                TextBlock ds = Ui.Txt(SmartSetsHelper.Describe(item), Ui.FsCaption, UiTheme.Text3, FontWeights.Normal);
                ds.Margin = new Thickness(0, 2, 0, 0);
                ds.TextTrimming = TextTrimming.CharacterEllipsis;
                tx.Children.Add(ds);
                rg.Children.Add(tx);
                StackPanel btns = new StackPanel();
                btns.Orientation = Orientation.Horizontal;
                btns.VerticalAlignment = VerticalAlignment.Center;
                Border apply = SmallBtn("应用", UiTheme.AccentText, delegate { Apply(item); });
                btns.Children.Add(apply);
                Border ren = SmallBtn("改名", UiTheme.Text2, delegate { Rename(item); });
                btns.Children.Add(ren);
                Border del = SmallBtn("删除", UiTheme.Danger, delegate { Delete(item); });
                btns.Children.Add(del);
                Grid.SetColumn(btns, 1);
                rg.Children.Add(btns);
                row.Child = rg;
                _list.Children.Add(row);
            }
        }
        if (_info != null) _info.Text = "已保存 " + list.Count + " 个 · 也可在筛选菜单里找到";
    }

    static Border SmallBtn(string text, Brush fg, Action act)
    {
        Border b = new Border();
        b.CornerRadius = new CornerRadius(Ui.RRow);
        b.Padding = new Thickness(7, 3, 7, 3);
        b.Margin = new Thickness(4, 0, 0, 0);
        b.Cursor = Cursors.Hand;
        b.Background = Brushes.Transparent;
        b.BorderBrush = UiTheme.Stroke;
        b.BorderThickness = new Thickness(1);
        b.Child = Ui.Txt(text, Ui.FsLabel, fg, FontWeights.Normal);
        b.MouseEnter += delegate { b.Background = UiTheme.HoverBg; };
        b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
        b.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            try { act(); }
            catch (Exception ex) { Log.Swallow(ex); }
        };
        return b;
    }

    internal void SaveCurrent()
    {
        try
        {
            Settings s = _h.Settings;
            if (s == null) return;
            List<SmartSet> list = SmartSetsHelper.DecodeList(s.SmartSets);
            string def = SmartSetsHelper.DefaultName(list.Count + 1);
            string name = PromptBox.Show(_h.OwnerWindow, "保存为智能集合", def);
            if (name == null) return;
            name = SmartSetsHelper.UniqueName(list, name);
            SmartSet item = new SmartSet();
            item.Name = name;
            item.Tab = _h.CurrentTab;
            item.Filter = _h.CurrentFilter;
            item.Tag = _h.CurrentTag ?? "";
            item.Query = _h.CurrentQuery ?? "";
            list.Add(item);
            s.SmartSets = SmartSetsHelper.EncodeList(list);
            s.Save();
            if (_root != null) RebuildList();
            Log.Write("smart set save " + name + " tab=" + item.Tab + " filter=" + item.Filter + " tag=" + item.Tag + " q=" + item.Query);
            _h.ShowToast("已保存智能集合「" + name + "」");
        }
        catch (Exception ex) { Log.Swallow(ex); }
    }

    void Rename(SmartSet item)
    {
        try
        {
            Settings s = _h.Settings;
            if (item == null || s == null) return;
            List<SmartSet> list = SmartSetsHelper.DecodeList(s.SmartSets);
            int idx = -1;
            for (int i = 0; i < list.Count; i++)
                if (string.Equals(list[i].Name, item.Name, StringComparison.OrdinalIgnoreCase)) { idx = i; break; }
            if (idx < 0) return;
            string name = PromptBox.Show(_h.OwnerWindow, "重命名智能集合", list[idx].Name);
            if (name == null) return;
            name = SmartSetsHelper.UniqueName(list, name);
            if (string.Equals(name, list[idx].Name, StringComparison.OrdinalIgnoreCase)) return;
            string oldName = list[idx].Name;
            list[idx].Name = name;
            s.SmartSets = SmartSetsHelper.EncodeList(list);
            s.Save();
            RebuildList();
            Log.Write("smart set rename " + oldName + " -> " + name);
        }
        catch (Exception ex) { Log.Swallow(ex); }
    }

    void Delete(SmartSet item)
    {
        try
        {
            Settings s = _h.Settings;
            if (item == null || s == null) return;
            List<SmartSet> list = SmartSetsHelper.DecodeList(s.SmartSets);
            int idx = -1;
            for (int i = 0; i < list.Count; i++)
                if (string.Equals(list[i].Name, item.Name, StringComparison.OrdinalIgnoreCase)) { idx = i; break; }
            if (idx < 0) return;
            string name = list[idx].Name;
            list.RemoveAt(idx);
            s.SmartSets = SmartSetsHelper.EncodeList(list);
            s.Save();
            RebuildList();
            Log.Write("smart set delete " + name);
            _h.ShowToast("已删除智能集合「" + name + "」");
        }
        catch (Exception ex) { Log.Swallow(ex); }
    }

    internal void Apply(SmartSet set)
    {
        try
        {
            if (set == null) return;
            _h.CloseSettingsCenter();
            _h.CloseThemeCenter();
            Close();
            _h.ApplySmartSetState(set.Tab, set.Filter, set.Tag, set.Query);
            Log.Write("smart set apply " + set.Name + " tab=" + set.Tab + " filter=" + set.Filter + " tag=" + (set.Tag ?? "") + " q=" + (set.Query ?? ""));
        }
        catch (Exception ex) { Log.Swallow(ex); }
    }
}
