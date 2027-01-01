// v150: 活动时间线覆盖层（原 DeskDrawer.ActivityCenter.cs 的 DrawerWindow partial 成员）
// 独立控制器：只通过 IActivityCenterHost 访问装配壳，自身位于 L4。
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

sealed class ActivityCenterController
{
    readonly IActivityCenterHost _h;
    UIElement _root;
    StackPanel _list;
    TextBlock _info;
    string _kind = "all";

    internal ActivityCenterController(IActivityCenterHost host)
    {
        _h = host;
    }

    internal void Open()
    {
        try
        {
            if (!_h.IsUiThread) { _h.PostToUi(new Action(Open)); return; }
            if (_h.OverlayOpen) return;
            _kind = "all";
            Close();
            Build();
            Log.Write("activity center open");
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
        Log.Write("activity center close");
    }

    void Build()
    {
        Grid root = new Grid();
        Grid.SetRowSpan(root, 6);
        Panel.SetZIndex(root, 260);

        Border dim = new Border();
        dim.Background = UiTheme.Scrim;
        dim.MouseLeftButtonDown += delegate { Close(); };
        root.Children.Add(dim);

        Grid host = new Grid();
        host.Background = Brushes.Transparent;
        root.Children.Add(host);

        Border card = new Border();
        card.Width = Ui.OverlayWidth;
        card.MaxHeight = 660;
        card.VerticalAlignment = VerticalAlignment.Center;
        card.HorizontalAlignment = HorizontalAlignment.Center;
        card.Background = UiTheme.Bg1;
        card.BorderBrush = UiTheme.Stroke;
        card.BorderThickness = new Thickness(1);
        card.CornerRadius = new CornerRadius(Ui.RCard);
        card.Focusable = true;
        Ui.Shadow(card, 28, 0.45, 6);
        card.PreviewKeyDown += delegate(object s, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) { e.Handled = true; Close(); }
        };
        host.Children.Add(card);
        Ui.DismissOnOutsideClick(host, Close);   // v223: click outside the card closes this overlay

        Grid cg = new Grid();
        cg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        cg.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        cg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        card.Child = cg;

        DockPanel hd = new DockPanel();
        hd.Margin = new Thickness(18, 16, 12, 6);
        Border close = _h.TcIconButton("\uE711", "关闭", Close);
        DockPanel.SetDock(close, Dock.Right);
        hd.Children.Add(close);
        StackPanel ht = new StackPanel();
        ht.Children.Add(Ui.Txt("操作时间线", Ui.FsSection, UiTheme.Text1, FontWeights.SemiBold));
        TextBlock hs = Ui.Txt("文件改动按时间倒序记录 · 撤销只能从最新一步开始", Ui.FsCaption, UiTheme.Text3, FontWeights.Normal);
        hs.Margin = new Thickness(0, 3, 0, 0);
        ht.Children.Add(hs);
        hd.Children.Add(ht);
        Grid.SetRow(hd, 0);
        cg.Children.Add(hd);

        _list = new StackPanel();
        _list.Margin = new Thickness(14, 4, 14, 6);
        ScrollViewer sv = new ScrollViewer();
        sv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        sv.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        sv.MaxHeight = 480;
        sv.Content = _list;
        Ui.DarkScrollBars(sv);
        Grid.SetRow(sv, 1);
        cg.Children.Add(sv);

        StackPanel ft = new StackPanel();
        ft.Margin = new Thickness(16, 6, 14, 14);
        _info = Ui.Txt("", Ui.FsCaption, UiTheme.Text3, FontWeights.Normal);
        _info.Margin = new Thickness(0, 0, 0, 7);
        ft.Children.Add(_info);
        StackPanel btns = new StackPanel();
        btns.Orientation = Orientation.Horizontal;
        btns.HorizontalAlignment = HorizontalAlignment.Right;
        Border undo = _h.TcButton("撤销最新一步", true, delegate
        {
            try { Close(); _h.UndoLast(); } catch (Exception ex) { Log.Swallow(ex); }
        });
        undo.Margin = new Thickness(0, 0, 6, 0);
        btns.Children.Add(undo);
        btns.Children.Add(_h.TcButton("关闭", false, Close));
        ft.Children.Add(btns);
        Grid.SetRow(ft, 2);
        cg.Children.Add(ft);

        _root = root;
        _h.AddOverlay(root);
        _h.OverlayOpenFx(root);   // v110
        RebuildList();
        card.Focus();
    }

    internal static string KindKey(UndoRec rec)
    {
        if (rec == null || rec.Kind == null) return "move";
        if (rec.Kind == "recycle") return "delete";
        if (rec.Kind == "copy") return "copy";
        if (rec.Kind == "rename") return "rename";
        if (rec.Kind == "extract") return "extract";
        if (rec.Kind == "compress") return "compress";
        if (rec.Kind == "move") return "move";
        return "other";
    }

    internal static List<UndoRec> Filter(List<UndoRec> src, string kindKey)
    {
        List<UndoRec> res = new List<UndoRec>();
        if (src == null) return res;
        string k = string.IsNullOrEmpty(kindKey) ? "all" : kindKey;
        for (int i = 0; i < src.Count; i++)
            if (k == "all" || KindKey(src[i]) == k) res.Add(src[i]);
        return res;
    }

    void RebuildList()
    {
        if (_list == null) return;
        _list.Children.Clear();
        List<UndoRec> all = _h.LoadUndoHistory(100);
        string[] keys = new string[] { "all", "move", "copy", "rename", "delete", "extract", "compress" };
        string[] names = new string[] { "全部", "移动", "复制", "重命名", "删除", "解压", "压缩" };

        WrapPanel chips = new WrapPanel();
        chips.Margin = new Thickness(0, 0, 0, 6);
        for (int i = 0; i < keys.Length; i++)
        {
            string key = keys[i];
            int cnt = Filter(all, key).Count;
            string label = names[i] + (key == "all" ? " " + all.Count : (cnt > 0 ? " " + cnt : ""));
            Border btn = _h.TcButton(label, key == _kind, delegate
            {
                _kind = key;
                Close();
                Build();
            });
            btn.Margin = new Thickness(0, 0, 5, 5);
            chips.Children.Add(btn);
        }
        _list.Children.Add(chips);

        List<UndoRec> shown = Filter(all, _kind);
        if (shown.Count == 0)
        {
            string msg = all.Count == 0
                ? "还没有操作记录。移动、复制、重命名、删除、解压、压缩都会记录在这里。"
                : "该类型下没有记录，换一个筛选试试。";
            TextBlock empty = Ui.Txt(msg, Ui.FsCaption, UiTheme.Text3, FontWeights.Normal);
            empty.TextWrapping = TextWrapping.Wrap;
            empty.Margin = new Thickness(10, 16, 10, 10);
            _list.Children.Add(empty);
        }
        else
        {
            for (int i = 0; i < shown.Count; i++)
            {
                string prefix = i == 0 ? "最新" : "#" + (i + 1);
                Border row = _h.ScUndoRow(shown[i], prefix);
                _list.Children.Add(row);
            }
        }
        int total = all.Count;
        string tail = total == 0 ? "暂无记录" : ("共 " + total + " 条 · 显示 " + shown.Count + " 条 · 可撤销最新一步");
        _info.Text = tail;
    }
}
