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




/// <summary>批量重命名：抽屉窗口内的覆盖层，不再单独开子窗口（子窗口会被抽屉的鼠标捕获/激活抢掉）</summary>
class BatchRenameBox : Grid
{
    readonly IOverlayHost _owner;
    readonly List<FileItem> _items;
    RadioButton _r0, _r1, _r2;
    TextBox _prefix, _find, _repl, _start, _digits, _sep;
    TextBlock _preview;
    List<KeyValuePair<string, string>> _plan;
    Action<List<KeyValuePair<string, string>>> _done;
    StackPanel _g1, _g2, _g3;

    BatchRenameBox(IOverlayHost owner, List<FileItem> items)
    {
        _owner = owner;
        _items = items;
        Background = Ui.Br(LegacyHex.XB8070B12);
        Focusable = true;

        Border root = new Border();
        root.Background = UiTheme.Bg1;
        root.BorderBrush = Ui.Br(LegacyHex.X33FFFFFF);
        root.BorderThickness = new Thickness(1);
        root.CornerRadius = new CornerRadius(Ui.RLg);
        root.Padding = new Thickness(16);
        root.Width = Ui.OverlayWidth;
        root.Margin = new Thickness(12);
        root.HorizontalAlignment = HorizontalAlignment.Center;
        root.VerticalAlignment = VerticalAlignment.Center;
        root.MouseLeftButtonDown += delegate(object s0, MouseButtonEventArgs e0) { e0.Handled = true; };
        VerticalAlignment = VerticalAlignment.Stretch;
        HorizontalAlignment = HorizontalAlignment.Stretch;

        StackPanel sp = new StackPanel();
        sp.Children.Add(Ui.Txt("批量重命名 · " + items.Count + " 项", Ui.FsBody, UiTheme.Text1, FontWeights.SemiBold));
        sp.Children.Add(Ui.Txt("选一种改名规则，下面能直接看到前几项的效果。", Ui.FsCaption, Ui.Br(LegacyHex.XA9B8CE), FontWeights.Normal));

        _r0 = MkRadio("原名 + 序号（保留原文件名）");
        _r1 = MkRadio("统一前缀 + 序号");
        _r2 = MkRadio("查找替换");
        _r0.IsChecked = true;
        sp.Children.Add(_r0);
        sp.Children.Add(_r1);
        sp.Children.Add(_r2);

        _g1 = new StackPanel(); _g1.Orientation = Orientation.Horizontal; _g1.Margin = new Thickness(22, 4, 0, 0);
        _g1.Children.Add(Ui.Txt("分隔符", Ui.FsCaption, Ui.Br(LegacyHex.XA9B8CE), FontWeights.Normal));
        _sep = MkBox("-", 40); _sep.Margin = new Thickness(8, 0, 12, 0); _g1.Children.Add(_sep);
        _g1.Children.Add(Ui.Txt("起始", Ui.FsCaption, Ui.Br(LegacyHex.XA9B8CE), FontWeights.Normal));
        _start = MkBox("1", 40); _start.Margin = new Thickness(8, 0, 12, 0); _g1.Children.Add(_start);
        _g1.Children.Add(Ui.Txt("位数", Ui.FsCaption, Ui.Br(LegacyHex.XA9B8CE), FontWeights.Normal));
        _digits = MkBox("2", 40); _digits.Margin = new Thickness(8, 0, 0, 0); _g1.Children.Add(_digits);
        sp.Children.Add(_g1);

        _g2 = new StackPanel(); _g2.Orientation = Orientation.Horizontal; _g2.Margin = new Thickness(22, 8, 0, 0);
        _g2.Children.Add(Ui.Txt("前缀", Ui.FsCaption, Ui.Br(LegacyHex.XA9B8CE), FontWeights.Normal));
        _prefix = MkBox("新名字", 150); _prefix.Margin = new Thickness(8, 0, 0, 0); _g2.Children.Add(_prefix);
        sp.Children.Add(_g2);

        _g3 = new StackPanel(); _g3.Orientation = Orientation.Horizontal; _g3.Margin = new Thickness(22, 8, 0, 0);
        _g3.Children.Add(Ui.Txt("查找", Ui.FsCaption, Ui.Br(LegacyHex.XA9B8CE), FontWeights.Normal));
        _find = MkBox("", 96); _find.Margin = new Thickness(8, 0, 10, 0); _g3.Children.Add(_find);
        _g3.Children.Add(Ui.Txt("替换为", Ui.FsCaption, Ui.Br(LegacyHex.XA9B8CE), FontWeights.Normal));
        _repl = MkBox("", 96); _repl.Margin = new Thickness(8, 0, 0, 0); _g3.Children.Add(_repl);
        sp.Children.Add(_g3);

        Border pv = new Border();
        pv.Background = UiTheme.Bg0;
        pv.CornerRadius = new CornerRadius(8);
        pv.Padding = new Thickness(10, 8, 10, 8);
        pv.Margin = new Thickness(0, 12, 0, 12);
        _preview = Ui.Txt("", Ui.FsLabel, Ui.Br(LegacyHex.XC9D6E8), FontWeights.Normal);
        _preview.TextWrapping = TextWrapping.NoWrap;
        _preview.FontFamily = new FontFamily("Consolas");
        pv.Child = _preview;
        sp.Children.Add(pv);

        _r0.Checked += delegate { RefreshPreview(); };
        _r1.Checked += delegate { RefreshPreview(); };
        _r2.Checked += delegate { RefreshPreview(); };
        _sep.TextChanged += delegate { RefreshPreview(); };
        _start.TextChanged += delegate { RefreshPreview(); };
        _digits.TextChanged += delegate { RefreshPreview(); };
        _prefix.TextChanged += delegate { RefreshPreview(); };
        _find.TextChanged += delegate { RefreshPreview(); };
        _repl.TextChanged += delegate { RefreshPreview(); };

        StackPanel btns = new StackPanel();
        btns.Orientation = Orientation.Horizontal;
        btns.HorizontalAlignment = HorizontalAlignment.Right;

        TextBlock c = Ui.Txt("取消", Ui.FsLabel, UiTheme.Text2, FontWeights.Normal);
        Border bc = new Border();
        bc.Background = Brushes.Transparent; bc.CornerRadius = new CornerRadius(8);
        bc.Padding = new Thickness(14, 7, 14, 7); bc.Cursor = Cursors.Hand; bc.Child = c;
        bc.MouseLeftButtonUp += delegate(object s0, MouseButtonEventArgs e0) { e0.Handled = true; _plan = null; CloseMe(); };
        btns.Children.Add(bc);

        TextBlock ok = Ui.Txt("开始重命名", Ui.FsLabel, UiTheme.OnAccent, FontWeights.SemiBold);
        Border bo = new Border();
        bo.Background = Ui.Br(LegacyHex.X8FB4FF); bo.CornerRadius = new CornerRadius(8);
        bo.Padding = new Thickness(16, 7, 16, 7); bo.Margin = new Thickness(10, 0, 0, 0);
        bo.Cursor = Cursors.Hand; bo.Child = ok;
        bo.MouseLeftButtonUp += delegate(object s0, MouseButtonEventArgs e0)
        {
            e0.Handled = true;
            _plan = BuildPlan();
            CloseMe();
            if (_done != null) { Action<List<KeyValuePair<string, string>>> d = _done; _done = null; d(_plan); }
        };
        btns.Children.Add(bo);
        sp.Children.Add(btns);

        root.Child = sp;
        Children.Add(root);

        // 点在黑色遮罩上（root 之外）＝取消
        MouseLeftButtonDown += delegate(object s0, MouseButtonEventArgs e0) { _plan = null; CloseMe(); };
        KeyDown += delegate(object s2, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) { _plan = null; CloseMe(); }
        };
        RefreshPreview();
    }

    void CloseMe()
    {
        try { _owner.RemoveOverlay(this); } catch (Exception __ex) { Log.Swallow(__ex); }
    }

    RadioButton MkRadio(string text)
    {
        RadioButton r = new RadioButton();
        r.GroupName = "brename-mode";
        r.Content = Ui.Txt(text, Ui.FsLabel, Ui.Br(LegacyHex.XD7E1F2), FontWeights.Normal);
        r.Foreground = Ui.Br(LegacyHex.XD7E1F2);
        r.Margin = new Thickness(6, 6, 0, 0);
        r.Cursor = Cursors.Hand;
        r.Checked += delegate { RefreshPreview(); };
        return r;
    }

    TextBox MkBox(string val, double w)
    {
        TextBox t = new TextBox();
        t.Text = val;
        t.Width = w;
        t.FontSize = Ui.FsLabel;
        t.Foreground = UiTheme.Text1;
        t.Background = Ui.Br(LegacyHex.X1AFFFFFF);
        t.BorderBrush = Ui.Br(LegacyHex.X33FFFFFF);
        t.CaretBrush = Ui.Br(LegacyHex.X8FB4FF);
        t.Padding = new Thickness(6, 4, 6, 4);
        return t;
    }

    string Num(int i)
    {
        int st = 1, dg = 2;
        int.TryParse(_start.Text.Trim(), out st);
        int.TryParse(_digits.Text.Trim(), out dg);
        if (st < 0) st = 0;
        if (dg < 1) dg = 1;
        if (dg > 4) dg = 4;
        string n = (st + i).ToString();
        while (n.Length < dg) n = "0" + n;
        return n;
    }

    List<KeyValuePair<string, string>> BuildPlan()
    {
        List<KeyValuePair<string, string>> list = new List<KeyValuePair<string, string>>();
        string sep = _sep.Text;
        int mode = _r2.IsChecked == true ? 2 : (_r1.IsChecked == true ? 1 : 0);
        HashSet<string> used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < _items.Count; i++)
        {
            FileItem it = _items[i];
            string dir = "";
            try { dir = System.IO.Path.GetDirectoryName(it.Path); } catch (Exception __ex) { Log.Swallow(__ex); }
            string ext = it.IsDir ? "" : System.IO.Path.GetExtension(it.Path);
            string baseName = it.IsDir ? it.Name : System.IO.Path.GetFileNameWithoutExtension(it.Path);
            string nn;
            if (mode == 0) nn = baseName + sep + Num(i) + ext;
            else if (mode == 1) nn = _prefix.Text + sep + Num(i) + ext;
            else
            {
                string f = _find.Text, r = _repl.Text;
                nn = (string.IsNullOrEmpty(f) ? baseName : baseName.Replace(f, r)) + ext;
            }
            string dst = System.IO.Path.Combine(dir, nn);
            if (!string.Equals(dst, it.Path, StringComparison.OrdinalIgnoreCase))
            {
                if (used.Contains(dst) || File.Exists(dst) || Directory.Exists(dst))
                    dst = PathUtil.UniquePath(dir, nn);
            }
            used.Add(dst);
            list.Add(new KeyValuePair<string, string>(it.Path, dst));
        }
        return list;
    }

    void ApplyModeVisibility()
    {
        if (_g1 == null || _g2 == null || _g3 == null) return;
        int m = _r2 != null && _r2.IsChecked == true ? 2 : (_r1 != null && _r1.IsChecked == true ? 1 : 0);
        _g1.Visibility = m == 2 ? Visibility.Collapsed : Visibility.Visible;
        _g2.Visibility = m == 1 ? Visibility.Visible : Visibility.Collapsed;
        _g3.Visibility = m == 2 ? Visibility.Visible : Visibility.Collapsed;
    }

    void RefreshPreview()
    {
        if (_preview == null) return;
        ApplyModeVisibility();
        try
        {
            List<KeyValuePair<string, string>> plan = BuildPlan();
            StringBuilder sb = new StringBuilder();
            int n = Math.Min(4, plan.Count);
            for (int i = 0; i < n; i++)
            {
                if (i > 0) sb.Append("\n");
                sb.Append(System.IO.Path.GetFileName(plan[i].Key)).Append("  →  ").Append(System.IO.Path.GetFileName(plan[i].Value));
            }
            if (plan.Count > n) sb.Append("\n…");
            _preview.Text = sb.ToString();
        }
        catch (Exception ex) { _preview.Text = "预览失败：" + ex.Message; }
    }

    public static void Show(IOverlayHost owner, List<FileItem> items, Action<List<KeyValuePair<string, string>>> done)
    {
        BatchRenameBox w = new BatchRenameBox(owner, items);
        w._done = done;
        Grid.SetRowSpan(w, 6);
        owner.AddOverlay(w);
        try { w.Focus(); } catch (Exception __ex) { Log.Swallow(__ex); }
    }
}


class PromptBox : Window
{
    TextBox _box;
    string _result;

    PromptBox(string title, string initial)
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.Height;
        Width = 360;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI");
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

        Border root = new Border();
        root.Background = UiTheme.Bg1;
        root.BorderBrush = UiTheme.Stroke;
        root.BorderThickness = new Thickness(1);
        root.CornerRadius = new CornerRadius(Ui.RLg);
        root.Padding = new Thickness(18);

        StackPanel sp = new StackPanel();
        TextBlock t = Ui.Txt(title, Ui.FsBody, UiTheme.Text1, FontWeights.SemiBold);
        sp.Children.Add(t);

        _box = new TextBox();
        _box.Text = initial;
        _box.FontSize = Ui.FsBodyS;
        _box.Foreground = UiTheme.Text1;
        _box.Background = Brushes.Transparent;
        _box.BorderThickness = new Thickness(0);
        _box.CaretBrush = UiTheme.Accent;
        _box.Padding = new Thickness(10, 0, 10, 0);
        _box.VerticalContentAlignment = VerticalAlignment.Center;
        _box.SelectAll();
        Border boxWrap = new Border();
        boxWrap.Height = 36;
        boxWrap.CornerRadius = new CornerRadius(Ui.RSm);
        boxWrap.Background = UiTheme.Bg2;
        boxWrap.BorderBrush = UiTheme.Stroke;
        boxWrap.BorderThickness = new Thickness(1.5);
        boxWrap.Margin = new Thickness(0, 12, 0, 14);
        boxWrap.Child = _box;
        _box.GotKeyboardFocus += delegate { boxWrap.BorderBrush = UiTheme.Accent; };
        _box.LostKeyboardFocus += delegate { boxWrap.BorderBrush = UiTheme.Stroke; };
        sp.Children.Add(boxWrap);

        StackPanel btns = new StackPanel();
        btns.Orientation = Orientation.Horizontal;
        btns.HorizontalAlignment = HorizontalAlignment.Right;

        TextBlock c = Ui.Txt("取消", Ui.FsLabel, UiTheme.Text2, FontWeights.Normal);
        Border bc = new Border();
        bc.Background = Brushes.Transparent;
        bc.CornerRadius = new CornerRadius(8);
        bc.Padding = new Thickness(14, 7, 14, 7);
        bc.Cursor = Cursors.Hand;
        bc.Child = c;
        bc.MouseLeftButtonUp += delegate { _result = null; Close(); };
        bc.MouseEnter += delegate { bc.Background = UiTheme.HoverBg; };
        bc.MouseLeave += delegate { bc.Background = Brushes.Transparent; };
        Ui.PressFx(bc);
        btns.Children.Add(bc);

        TextBlock ok = Ui.Txt("确定", Ui.FsLabel, UiTheme.OnAccent, FontWeights.SemiBold);
        Border bo = new Border();
        bo.Background = UiTheme.Accent;
        bo.CornerRadius = new CornerRadius(8);
        bo.Padding = new Thickness(16, 7, 16, 7);
        bo.Margin = new Thickness(10, 0, 0, 0);
        bo.Cursor = Cursors.Hand;
        bo.Child = ok;
        bo.MouseLeftButtonUp += delegate { Accept(); };
        bo.MouseEnter += delegate { Ui.HoverFade(bo, 0.90, 110); };
        bo.MouseLeave += delegate { Ui.HoverFade(bo, 1.0, 150); };
        Ui.PressFx(bo);
        btns.Children.Add(bo);
        sp.Children.Add(btns);

        root.MouseLeftButtonDown += delegate
        {
            if (_box.IsMouseOver || boxWrap.IsMouseOver || bc.IsMouseOver || bo.IsMouseOver) return;
            try { DragMove(); } catch (Exception __ex) { Log.Swallow(__ex); }
        };
        root.Child = sp;
        Content = root;
        PreviewKeyDown += delegate(object s, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) { Accept(); e.Handled = true; }
            else if (e.Key == Key.Escape) { _result = null; Close(); e.Handled = true; }
        };
        Loaded += delegate { _box.Focus(); _box.SelectAll(); Fx.WindowPopIn(root, 0.96, 170, 8); };
    }

    void Accept()
    {
        _result = _box.Text;
        Close();
    }

    public static string Show(Window owner, string title, string initial)
    {
        PromptBox w = new PromptBox(title, initial);
        w.Owner = owner;
        w.ShowDialog();
        return w._result;
    }
}
