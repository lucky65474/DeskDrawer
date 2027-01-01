// DeskDrawer.PlanController.cs — v162: 整理计划 UI 控制器（从 DrawerWindow 薄壳拆出）
// 模型（PlanTarget/PlanFile/PlanGroup/PlanHint/PlanMove/PlanCore）仍在 DeskDrawer.Plan.cs 上半部。
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

sealed class PlanController
{
    readonly IPlanHost _h;
    Border _planCard;
    int _planGen;
    bool _planReadDoc = true;
    bool _planAllExpanded;
    string _planNewBoxClass;
    string _planNewBoxText;
    string _planNewBoxError;
    TextBox _planNewBoxInput;
    List<string> _planFiles;
    List<PlanGroup> _planGroups;
    string _planReadLabel = "读取文件名、类型与文档正文（只在本机）";
    string _planNoGroupLabel = "桌面目前没有可整理的文件";

    internal PlanController(IPlanHost h)
    {
        _h = h;
    }

    internal void UpdatePlanEntry()
    {
        int n = 0;
        try
        {
            if (_h.PlanTab == 1 && _h.OverlayOpen == null && !_h.PlanBoxing && _h.PlanSel != null && _h.PlanSel.Count == 0 && _h.PlanSettings != null)
            {
                if (PlanCoreIsSearching()) n = 0;
                else if (_h.PlanRunning) n = 0;
                else
                {
                    List<string> fs = PlanDesktopFiles();
                    for (int i = 0; i < fs.Count; i++) if (IsPlanCandidate(fs[i])) n++;
                }
            }
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        if (_h.SuggestBar == null) return;
        if (n <= 0) { _h.SuggestBar.Visibility = Visibility.Collapsed; return; }
        try { BuildSuggestionBar(n); } catch (Exception __ex) { Log.Swallow(__ex); _h.SuggestBar.Visibility = Visibility.Collapsed; }
    }

    bool PlanCoreIsSearching()
    {
        try { return _h.PlanSearch != null && !string.IsNullOrEmpty(_h.PlanSearch.Text) && _h.PlanSearch.Text.Trim().Length > 0; }
        catch (Exception __ex) { Log.Swallow(__ex); return false; }
    }

    internal static bool IsPlanCandidate(string path)
    {
        try
        {
            if (string.IsNullOrEmpty(path)) return false;
            FileInfo fi = new FileInfo(path);
            if (!fi.Exists) return false;
            FileAttributes a = fi.Attributes;
            if ((a & (FileAttributes.Hidden | FileAttributes.System)) != 0) return false;
            if (fi.Name.StartsWith("~$", StringComparison.Ordinal)) return false;
            return true;
        }
        catch (Exception __ex) { Log.Swallow(__ex); return false; }
    }

    void BuildSuggestionBar(int n)
    {
        StackPanel sp = new StackPanel();
        sp.Orientation = Orientation.Horizontal;
        sp.VerticalAlignment = VerticalAlignment.Center;
        Border icon = new Border();
        icon.Width = 18; icon.Height = 18; icon.CornerRadius = new CornerRadius(Ui.RXs);
        icon.Background = UiTheme.AccentTint; icon.Margin = new Thickness(0, 0, 7, 0);
        icon.VerticalAlignment = VerticalAlignment.Center;
        icon.Child = Ui.Md("\uE8B7", 9, UiTheme.AccentText);
        sp.Children.Add(icon);
        TextBlock t1 = Ui.Txt("整理计划", Ui.FsCaption, UiTheme.Text2, FontWeights.Normal);
        t1.VerticalAlignment = VerticalAlignment.Center; t1.Margin = new Thickness(0, 0, 6, 0);
        sp.Children.Add(t1);
        TextBlock t2 = Ui.Txt(n + " 项可整理", Ui.FsLabel, UiTheme.Text1, FontWeights.SemiBold);
        t2.VerticalAlignment = VerticalAlignment.Center;
        sp.Children.Add(t2);
        Border open = _h.BarButton("打开", "PRIMARY", delegate { OpenPlanCard(); });
        open.Margin = new Thickness(10, 0, 0, 0);
        sp.Children.Add(open);
        _h.SuggestBar.Child = sp;
        _h.SuggestBar.Cursor = Cursors.Hand;
        _h.SuggestBar.ToolTip = null;
        _h.SuggestBar.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
        {
            if (e.OriginalSource != _h.SuggestBar) return;
            e.Handled = true;
            OpenPlanCard();
        };
        _h.SuggestBar.Visibility = Visibility.Visible;
    }

    internal List<string> PlanDesktopFiles()
    {
        List<string> list = new List<string>();
        try
        {
            string desk = PathUtil.DesktopPath;
            if (!string.IsNullOrEmpty(desk) && Directory.Exists(desk))
            {
                string[] fs = Directory.GetFiles(desk);
                for (int i = 0; i < fs.Length; i++) list.Add(fs[i]);
                list.Sort(delegate(string a, string b) { return string.Compare(Path.GetFileName(a), Path.GetFileName(b), StringComparison.OrdinalIgnoreCase); });
            }
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        return list;
    }

    internal bool PlanPanelBusy()
    {
        return _h.PlanScanning || _h.PlanRunning || _h.PlanRulesView;
    }

    internal void OpenPlanCard()
    {
        if (_h.OverlayOpen != null) return;
        if (_h.PlanRoot != null) return;
        Log.Write("plan open");
        _h.PlanRunning = false;
        _h.PlanRulesView = false;
        _planNewBoxClass = null;
        _planNewBoxText = "";
        _planNewBoxError = null;
        _planNewBoxInput = null;
        _planAllExpanded = false;
        _planGen++;
        _planGroups = null;
        _planFiles = PlanDesktopFiles();
        try { _planReadDoc = _h.PlanSettings == null || _h.PlanSettings.ReadDocContent; } catch (Exception __ex) { _planReadDoc = true; }

        Grid root = new Grid();
        root.Background = UiTheme.Scrim;
        root.Focusable = true;
        root.FocusVisualStyle = null;
        root.KeyDown += delegate(object s, KeyEventArgs e)
        {
            if (e.Key != Key.Escape) return;
            if (_h.PlanRunning) { e.Handled = true; return; }
            if (_h.PlanRulesView) { _h.PlanRulesView = false; _planNewBoxClass = null; RebuildPlanCard(); e.Handled = true; return; }
            if (_planNewBoxClass != null) { CancelPlanNewBox(); e.Handled = true; return; }
            ClosePlanCard(false);
            e.Handled = true;
        };
        root.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
        {
            if (ReferenceEquals(e.OriginalSource, root)) { ClosePlanCard(false); e.Handled = true; }
        };

        Border card = new Border();
        card.Width = Ui.OverlayWidth;
        card.MaxHeight = 760;
        card.CornerRadius = new CornerRadius(Ui.RCard);
        card.Background = UiTheme.Bg1;
        card.BorderBrush = UiTheme.Stroke;
        card.BorderThickness = new Thickness(1);
        card.HorizontalAlignment = HorizontalAlignment.Center;
        card.VerticalAlignment = VerticalAlignment.Center;
        card.Focusable = true;
        card.FocusVisualStyle = null;
        card.Margin = new Thickness(0, 0, 0, 6);
        Ui.Shadow(card, 28, 0.45, 6);
        card.Child = BuildPlanCardBody();
        root.Children.Add(card);
        _h.PlanRoot = root;
        _planCard = card;
        Grid.SetRowSpan(root, 6);
        Grid.SetRow(root, 0);
        Panel.SetZIndex(root, 200);
        _h.AddOverlay(root);
        _h.OverlayOpenFx(root);   // v110: 卡片 0.96->1 + 上移 8 DIP 淡入
        _h.Grace(8000);
        StartPlanScan();
    }

    void ClosePlanCard(bool afterRun)
    {
        if (_h.PlanRoot == null) return;
        if (_h.PlanRunning && !afterRun) return;
        _planGen++;
        UIElement __closing = _h.PlanRoot;
        _h.PlanRoot = null;
        _planCard = null;
        _planNewBoxInput = null;
        _h.PlanScanning = false;
        _h.PlanRulesView = false;
        _planNewBoxClass = null;
        _planNewBoxError = null;
        _planNewBoxText = "";
        _h.RemoveOverlayAnimated(__closing);   // v110
        Log.Write(afterRun ? "plan close" : "plan cancel");
        _h.Grace(2500);
    }

    internal void ClosePlanForReset()
    {
        if (_h.PlanRoot == null) return;
        _planGen++;
        UIElement __closing = _h.PlanRoot;
        _h.PlanRoot = null;
        _planCard = null;
        _planNewBoxInput = null;
        _h.PlanScanning = false;
        _h.PlanRulesView = false;
        _planNewBoxClass = null;
        _planNewBoxError = null;
        _planNewBoxText = "";
        _h.RemoveOverlayAnimated(__closing);   // v110
        if (_h.SuggestBar != null) _h.SuggestBar.Visibility = Visibility.Collapsed;
        Log.Write("plan close reset");
    }

    UIElement BuildPlanCardBody()
    {
        Grid g = new Grid();
        g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        UIElement head = BuildPlanHeader();
        Grid.SetRow(head, 0); g.Children.Add(head);
        ScrollViewer sv = new ScrollViewer();
        sv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        sv.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        sv.MaxHeight = 520;
        sv.Focusable = false;
        Ui.DarkScrollBars(sv);
        Border bodyWrap = new Border();
        bodyWrap.Padding = new Thickness(16, 0, 14, 0);
        bodyWrap.Child = sv;
        Grid.SetRow(bodyWrap, 1); g.Children.Add(bodyWrap);
        StackPanel body = new StackPanel();
        sv.Content = body;
        if (_h.PlanRulesView) BuildPlanRulesBody(body);
        else BuildPlanMainBody(body);
        UIElement foot = BuildPlanFooter();
        Grid.SetRow(foot, 2); g.Children.Add(foot);
        return g;
    }

    UIElement BuildPlanHeader()
    {
        Grid head = new Grid();
        head.Margin = new Thickness(20, 16, 14, 6);
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        StackPanel left = new StackPanel();
        if (_h.PlanRulesView)
        {
            TextBlock back = Ui.Txt("返回整理计划", Ui.FsLabel, UiTheme.AccentText, FontWeights.SemiBold);
            back.Cursor = Cursors.Hand;
            back.HorizontalAlignment = HorizontalAlignment.Left;
            back.Margin = new Thickness(0, 0, 0, 6);
            back.MouseLeftButtonUp += delegate { TogglePlanRules(); };
            left.Children.Add(back);
            TextBlock t = Ui.Txt("整理规则", Ui.FsSection, UiTheme.Text1, FontWeights.SemiBold);
            left.Children.Add(t);
            TextBlock sub = Ui.Txt("按组设置默认收纳盒；点盒子可随时改", Ui.FsCaption, UiTheme.Text3, FontWeights.Normal);
            sub.Margin = new Thickness(0, 3, 0, 0);
            left.Children.Add(sub);
        }
        else
        {
            TextBlock t = Ui.Txt("整理计划", Ui.FsSection, UiTheme.Text1, FontWeights.SemiBold);
            left.Children.Add(t);
            TextBlock sub = Ui.Txt("桌面散落文件一键收进收纳盒，不会覆盖同名文件", Ui.FsCaption, UiTheme.Text3, FontWeights.Normal);
            sub.Margin = new Thickness(0, 3, 0, 0);
            left.Children.Add(sub);
        }
        StackPanel right = new StackPanel();
        right.Orientation = Orientation.Horizontal;
        right.VerticalAlignment = VerticalAlignment.Top;
        if (!_h.PlanRulesView)
        {
            Border rules = new Border();
            rules.CornerRadius = new CornerRadius(Ui.RCtrl);
            rules.Padding = new Thickness(8, 4, 8, 4);
            rules.Cursor = Cursors.Hand;
            rules.Background = Brushes.Transparent;
            rules.Margin = new Thickness(0, 0, 4, 0);
            StackPanel rsp = new StackPanel();
            rsp.Orientation = Orientation.Horizontal;
            TextBlock rg = Ui.Md("\uE713", 10, UiTheme.Text2);
            rsp.Children.Add(rg);
            TextBlock rt = Ui.Txt("规则", Ui.FsCaption, UiTheme.Text2, FontWeights.Normal);
            rt.Margin = new Thickness(5, 0, 0, 0);
            rsp.Children.Add(rt);
            rules.Child = rsp;
            rules.MouseEnter += delegate { rules.Background = UiTheme.HoverBg; };
            rules.MouseLeave += delegate { rules.Background = Brushes.Transparent; };
            rules.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; TogglePlanRules(); };
            right.Children.Add(rules);
        }
        Border close = new Border();
        close.Width = 26; close.Height = 26;
        close.CornerRadius = new CornerRadius(Ui.RCtrl);
        close.Cursor = Cursors.Hand;
        close.Background = Brushes.Transparent;
        TextBlock ct = Ui.Md("\uE711", 11, UiTheme.Text3);
        ct.HorizontalAlignment = HorizontalAlignment.Center;
        ct.VerticalAlignment = VerticalAlignment.Center;
        close.Child = ct;
        close.MouseEnter += delegate { close.Background = UiTheme.HoverBg; ct.Foreground = UiTheme.Text1; };
        close.MouseLeave += delegate { close.Background = Brushes.Transparent; ct.Foreground = UiTheme.Text3; };
        close.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; if (!_h.PlanRunning) ClosePlanCard(false); };
        right.Children.Add(close);
        Grid.SetColumn(right, 1);
        head.Children.Add(left);
        head.Children.Add(right);
        return head;
    }

    void TogglePlanRules()
    {
        if (_h.PlanRunning || _h.PlanScanning) return;
        _h.PlanRulesView = !_h.PlanRulesView;
        _planNewBoxClass = null;
        _planNewBoxError = null;
        _planNewBoxText = "";
        RebuildPlanCard();
    }

    void TogglePlanAll()
    {
        if (_h.PlanScanning || _h.PlanRunning || _planGroups == null) return;
        bool anyCollapsed = false;
        for (int i = 0; i < _planGroups.Count; i++) if (!_planGroups[i].Expanded) anyCollapsed = true;
        _planAllExpanded = anyCollapsed;
        for (int i = 0; i < _planGroups.Count; i++) _planGroups[i].Expanded = anyCollapsed;
        Log.Write("plan toggle expanded=" + _planAllExpanded);
        RebuildPlanCard();
    }

    int PlanSelectedCount()
    {
        int sel = 0;
        if (_planGroups == null) return 0;
        for (int i = 0; i < _planGroups.Count; i++)
        {
            PlanGroup g = _planGroups[i];
            if (g.Checked && !g.Skip) sel += g.Items.Count;
        }
        return sel;
    }

    void BuildPlanMainBody(StackPanel body)
    {
        if (_h.PlanRunning)
        {
            Border rb = new Border();
            rb.CornerRadius = new CornerRadius(Ui.RCtrl);
            rb.Background = UiTheme.AccentTint;
            rb.Padding = new Thickness(10, 8, 10, 8);
            rb.Margin = new Thickness(0, 2, 0, 6);
            TextBlock rt = Ui.Txt("正在移动文件…", Ui.FsLabel, UiTheme.AccentText, FontWeights.SemiBold);
            rb.Child = rt;
            body.Children.Add(rb);
        }
        if (_h.PlanScanning)
        {
            Border sb = new Border();
            sb.CornerRadius = new CornerRadius(Ui.RCtrl);
            sb.Background = UiTheme.Bg2;
            sb.BorderBrush = UiTheme.Stroke;
            sb.BorderThickness = new Thickness(1);
            sb.Padding = new Thickness(12, 14, 12, 14);
            sb.Margin = new Thickness(0, 8, 0, 6);
            StackPanel ss = new StackPanel();
            ss.Children.Add(Ui.Txt("正在识别桌面文件…", Ui.FsLabel, UiTheme.Text2, FontWeights.SemiBold));
            TextBlock s2 = Ui.Txt(_planReadDoc ? "读取文件名、类型与文档正文（只在本机）" : "只读取文件名与类型", Ui.FsLabel, UiTheme.Text3, FontWeights.Normal);
            s2.Margin = new Thickness(0, 4, 0, 0);
            ss.Children.Add(s2);
            sb.Child = ss;
            body.Children.Add(sb);
            return;
        }
        if (_planGroups == null) return;

        int sel = 0;
        HashSet<string> boxes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        HashSet<string> newBoxes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < _planGroups.Count; i++)
        {
            PlanGroup g = _planGroups[i];
            if (!g.Checked || g.Skip) continue;
            sel += g.Items.Count;
            string bk = g.Box ?? "";
            boxes.Add(bk);
            if (g.WillCreate) newBoxes.Add(bk);
        }
        string line = _h.PlanRunning ? "正在整理…"
            : (sel > 0 ? string.Format("{0} 项 → {1} 个盒（新建 {2} 个）", sel, boxes.Count, newBoxes.Count) : "还没有选择要整理的项");
        Grid sum = new Grid();
        sum.Margin = new Thickness(2, 8, 2, 4);
        sum.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        sum.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        TextBlock lt = Ui.Txt(line, Ui.FsBodyS, UiTheme.Text1, FontWeights.SemiBold);
        lt.VerticalAlignment = VerticalAlignment.Center;
        sum.Children.Add(lt);
        if (!_h.PlanRunning && _planGroups.Count > 0)
        {
            Border toggle = new Border();
            toggle.Cursor = Cursors.Hand;
            toggle.Padding = new Thickness(4, 2, 4, 2);
            toggle.CornerRadius = new CornerRadius(Ui.RCtrl);
            TextBlock tt = Ui.Txt(_planAllExpanded ? "收起明细" : "查看明细", Ui.FsLabel, UiTheme.AccentText, FontWeights.Normal);
            toggle.Child = tt;
            toggle.MouseEnter += delegate { toggle.Background = UiTheme.HoverBg; };
            toggle.MouseLeave += delegate { toggle.Background = Brushes.Transparent; };
            toggle.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; TogglePlanAll(); };
            Grid.SetColumn(toggle, 1);
            sum.Children.Add(toggle);
        }
        body.Children.Add(sum);

        if (_planGroups.Count == 0)
        {
            TextBlock empty = Ui.Txt(_planNoGroupLabel, Ui.FsLabel, UiTheme.Text3, FontWeights.Normal);
            empty.Margin = new Thickness(0, 18, 0, 12);
            empty.HorizontalAlignment = HorizontalAlignment.Center;
            body.Children.Add(empty);
            return;
        }

        if (_planNewBoxClass != null) BuildPlanNewBoxRow(body);
        for (int i = 0; i < _planGroups.Count; i++) BuildPlanGroupRow(_planGroups[i], body);
    }

    void BuildPlanNewBoxRow(StackPanel body)
    {
        Border box = new Border();
        box.CornerRadius = new CornerRadius(Ui.RCtrl);
        box.Background = UiTheme.Bg2;
        box.BorderBrush = UiTheme.Stroke;
        box.BorderThickness = new Thickness(1);
        box.Padding = new Thickness(10, 8, 10, 8);
        box.Margin = new Thickness(0, 4, 0, 6);
        StackPanel sp = new StackPanel();
        TextBlock lab = Ui.Txt("新建收纳盒（用于「" + _planNewBoxClass + "」）", Ui.FsCaption, UiTheme.Text2, FontWeights.Normal);
        lab.Margin = new Thickness(0, 0, 0, 5);
        sp.Children.Add(lab);
        Grid row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        TextBox tb = new TextBox();
        tb.Text = _planNewBoxText ?? "";
        tb.FontSize = Ui.FsLabel;
        tb.Padding = new Thickness(7, 5, 7, 5);
        tb.Background = UiTheme.Bg1;
        tb.Foreground = UiTheme.Text1;
        tb.CaretBrush = UiTheme.Text1;
        tb.BorderBrush = UiTheme.Stroke;
        tb.BorderThickness = new Thickness(1);
        tb.MaxLength = 40;
        tb.TextChanged += delegate { _planNewBoxText = tb.Text; };
        tb.KeyDown += delegate(object s, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) { ConfirmPlanNewBox(); e.Handled = true; }
            else if (e.Key == Key.Escape) { CancelPlanNewBox(); e.Handled = true; }
        };
        row.Children.Add(tb);
        Border ok = new Border();
        ok.CornerRadius = new CornerRadius(Ui.RCtrl);
        ok.Background = UiTheme.Accent;
        ok.Padding = new Thickness(10, 5, 10, 5);
        ok.Margin = new Thickness(6, 0, 0, 0);
        ok.Cursor = Cursors.Hand;
        TextBlock ot = Ui.Txt("创建", Ui.FsLabel, UiTheme.OnAccent, FontWeights.SemiBold);
        ot.VerticalAlignment = VerticalAlignment.Center;
        ok.Child = ot;
        ok.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; ConfirmPlanNewBox(); };
        Grid.SetColumn(ok, 1);
        row.Children.Add(ok);
        Border no = new Border();
        no.CornerRadius = new CornerRadius(Ui.RCtrl);
        no.Padding = new Thickness(8, 5, 8, 5);
        no.Margin = new Thickness(3, 0, 0, 0);
        no.Cursor = Cursors.Hand;
        TextBlock nt = Ui.Txt("取消", Ui.FsLabel, UiTheme.Text2, FontWeights.Normal);
        nt.VerticalAlignment = VerticalAlignment.Center;
        no.Child = nt;
        no.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; CancelPlanNewBox(); };
        Grid.SetColumn(no, 2);
        row.Children.Add(no);
        sp.Children.Add(row);
        if (!string.IsNullOrEmpty(_planNewBoxError))
        {
            TextBlock er = Ui.Txt(_planNewBoxError, Ui.FsLabel, UiTheme.Danger, FontWeights.Normal);
            er.Margin = new Thickness(0, 5, 0, 0);
            sp.Children.Add(er);
        }
        box.Child = sp;
        body.Children.Add(box);
        _planNewBoxInput = tb;
    }

    void BuildPlanGroupRow(PlanGroup g, StackPanel parent)
    {
        Border rowBg = new Border();
        rowBg.CornerRadius = new CornerRadius(Ui.RCtrl);
        rowBg.Background = Brushes.Transparent;
        rowBg.Padding = new Thickness(2, 5, 4, 5);
        rowBg.Margin = new Thickness(0, 1, 0, 1);
        rowBg.Opacity = g.Skip ? 0.72 : 1.0;
        Grid head = new Grid();
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        StackPanel left = new StackPanel();
        left.Orientation = Orientation.Horizontal;
        left.VerticalAlignment = VerticalAlignment.Center;
        Border cb = PlanCheck(g.Checked && !g.Skip, delegate
        {
            if (_h.PlanRunning) return;
            if (g.Skip) return;
            g.Checked = !g.Checked;
            RebuildPlanCard();
        });
        cb.Margin = new Thickness(0, 0, 2, 0);
        left.Children.Add(cb);
        Border exp = new Border();
        exp.Width = 18; exp.Height = 18;
        exp.CornerRadius = new CornerRadius(4);
        exp.Cursor = Cursors.Hand;
        exp.Background = Brushes.Transparent;
        exp.ToolTip = null;
        TextBlock et = Ui.Md(g.Expanded ? "\uE70D" : "\uE76C", 8, UiTheme.Text3);
        et.HorizontalAlignment = HorizontalAlignment.Center;
        et.VerticalAlignment = VerticalAlignment.Center;
        exp.Child = et;
        exp.MouseEnter += delegate { exp.Background = UiTheme.HoverBg; };
        exp.MouseLeave += delegate { exp.Background = Brushes.Transparent; };
        exp.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
        {
            e.Handled = true;
            g.Expanded = !g.Expanded;
            Log.Write("plan toggle " + g.Class + " ex=" + g.Expanded);
            RebuildPlanCard();
        };
        left.Children.Add(exp);
        TextBlock nm = Ui.Txt(g.Class, Ui.FsLabel, g.Checked && !g.Skip ? UiTheme.Text1 : UiTheme.Text2, FontWeights.SemiBold);
        nm.VerticalAlignment = VerticalAlignment.Center;
        nm.Margin = new Thickness(4, 0, 0, 0);
        left.Children.Add(nm);
        TextBlock ct = Ui.Txt(g.Items.Count + " 项", Ui.FsLabel, UiTheme.Text3, FontWeights.Normal);
        ct.VerticalAlignment = VerticalAlignment.Center;
        ct.Margin = new Thickness(6, 0, 0, 0);
        left.Children.Add(ct);
        head.Children.Add(left);

        string pillText = g.Skip ? "不整理" : (g.Box + (g.WillCreate ? " · 新建" : ""));
        bool accent = !g.Skip && g.Checked;
        Border pill = PlanPill(pillText, accent, null);
        pill.VerticalAlignment = VerticalAlignment.Center;
        pill.Margin = new Thickness(8, 0, 0, 0);
        _h.SetTip(pill, "点击选择目标收纳盒");
        pill.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; if (!_h.PlanRunning) OpenPlanTargetMenu(g, pill); };
        Grid.SetColumn(pill, 2);
        head.Children.Add(pill);

        rowBg.Child = head;
        rowBg.MouseEnter += delegate { rowBg.Background = UiTheme.HoverBg; };
        rowBg.MouseLeave += delegate { rowBg.Background = Brushes.Transparent; };
        parent.Children.Add(rowBg);

        if (g.Expanded)
        {
            for (int i = 0; i < g.Items.Count; i++)
            {
                PlanFile f = g.Items[i];
                Grid r = new Grid();
                r.Height = 28;
                r.Margin = new Thickness(26, 0, 8, 0);
                r.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                r.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                r.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                Border badge = new Border();
                badge.Width = 18; badge.Height = 18;
                badge.CornerRadius = new CornerRadius(Ui.RXs);
                badge.Background = UiTheme.AccentTint;
                badge.VerticalAlignment = VerticalAlignment.Center;
                TextBlock bl = Ui.Txt(PlanBadge(g.Class), Ui.FsCaption, UiTheme.AccentText, FontWeights.SemiBold);
                bl.VerticalAlignment = VerticalAlignment.Center;
                bl.HorizontalAlignment = HorizontalAlignment.Center;
                badge.Child = bl;
                r.Children.Add(badge);
                TextBlock fn = Ui.Txt(f.Name, Ui.FsLabel, UiTheme.Text1, FontWeights.Normal);
                fn.VerticalAlignment = VerticalAlignment.Center;
                fn.Margin = new Thickness(7, 0, 8, 0);
                Grid.SetColumn(fn, 1);
                r.Children.Add(fn);
                TextBlock fr = Ui.Txt(f.Reason ?? "", Ui.FsLabel, UiTheme.Text3, FontWeights.Normal);
                fr.VerticalAlignment = VerticalAlignment.Center;
                fr.HorizontalAlignment = HorizontalAlignment.Right;
                fr.MaxWidth = 132;
                Grid.SetColumn(fr, 2);
                r.Children.Add(fr);
                r.Opacity = (g.Checked && !g.Skip) ? 1.0 : 0.5;
                parent.Children.Add(r);
            }
        }
    }

    string PlanBadge(string cls)
    {
        if (cls == "测评报告") return "报";
        if (cls == "证书") return "证";
        if (cls == "学习") return "学";
        if (cls == "课程视频") return "课";
        if (cls == "游戏模组") return "游";
        if (cls == "工具") return "工";
        if (cls == "图片") return "图";
        if (cls == "音频") return "音";
        if (cls == "未分类") return "未";
        return "·";
    }

    string PlanRuleDesc(string cls)
    {
        if (cls == "测评报告") return "文档名或正文含 测评 / 报告 / 实验 等关键词";
        if (cls == "证书") return "名称或正文含 证书 / 奖状 / 荣誉 等关键词";
        if (cls == "学习") return "课程文档、笔记、表格、演示文稿";
        if (cls == "课程视频") return "mp4 / mkv / mov 等视频文件";
        if (cls == "游戏模组") return "mod / 整合包 / 材质 / 光影等";
        if (cls == "工具") return "压缩包、安装包与可执行工具";
        if (cls == "图片") return "jpg / png / gif 等图片文件";
        if (cls == "音频") return "mp3 / wav / flac 等音频文件";
        if (cls == "未分类") return "未能判断的文件；默认不整理，可手动指定";
        return "";
    }

    void BuildPlanRulesBody(StackPanel body)
    {
        if (_h.PlanScanning)
        {
            TextBlock st = Ui.Txt("正在重新识别桌面文件…", Ui.FsLabel, UiTheme.Text3, FontWeights.Normal);
            st.Margin = new Thickness(2, 10, 0, 10);
            body.Children.Add(st);
            return;
        }
        Grid rr = new Grid();
        rr.Margin = new Thickness(2, 10, 2, 8);
        rr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        rr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Border rcb = PlanCheck(_planReadDoc, delegate
        {
            if (_h.PlanRunning || _h.PlanScanning) return;
            _planReadDoc = !_planReadDoc;
            try { if (_h.PlanSettings != null) { _h.PlanSettings.ReadDocContent = _planReadDoc; _h.PlanSettings.Save(); } } catch (Exception __ex) { Log.Swallow(__ex); }
            StartPlanScan();
        });
        rr.Children.Add(rcb);
        StackPanel rst = new StackPanel();
        rst.Margin = new Thickness(6, 0, 0, 0);
        rst.Children.Add(Ui.Txt("整理时读取文档正文", Ui.FsLabel, UiTheme.Text1, FontWeights.SemiBold));
        TextBlock rsub = Ui.Txt("识别 .docx / .xlsx / .pptx / .txt / .md，只在本机读取", Ui.FsLabel, UiTheme.Text3, FontWeights.Normal);
        rsub.Margin = new Thickness(0, 3, 0, 0);
        rst.Children.Add(rsub);
        Grid.SetColumn(rst, 1);
        rr.Children.Add(rst);
        body.Children.Add(rr);

        string[] classes = { "测评报告", "证书", "学习", "课程视频", "游戏模组", "工具", "图片", "音频", "未分类" };
        for (int i = 0; i < classes.Length; i++)
        {
            string cls = classes[i];
            PlanGroup g = null;
            int cnt = 0;
            if (_planGroups != null)
            {
                for (int k = 0; k < _planGroups.Count; k++) if (_planGroups[k].Class == cls) { g = _planGroups[k]; break; }
                if (g != null) cnt = g.Items.Count;
            }
            PlanTarget t = PlanCore.TargetOf(cls, _h.PlanSettings);
            Grid row = new Grid();
            row.Margin = new Thickness(2, 6, 2, 6);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            PlanGroup refG = g;
            if (refG == null) { refG = new PlanGroup(); refG.Class = cls; refG.Skip = t.Skip; refG.Box = t.Box; refG.WillCreate = t.WillCreate; refG.Checked = !t.Skip; }
            PlanGroup useG = refG;
            Border cb = PlanCheck(!t.Skip, delegate
            {
                if (_h.PlanRunning || _h.PlanScanning) return;
                if (!t.Skip) ApplyPlanTarget(useG, "");
                else ApplyPlanTarget(useG, cls == "未分类" ? "未分类" : cls);
            });
            cb.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(cb);
            StackPanel st = new StackPanel();
            st.Margin = new Thickness(6, 0, 8, 0);
            StackPanel line1 = new StackPanel();
            line1.Orientation = Orientation.Horizontal;
            line1.Children.Add(Ui.Txt(cls, Ui.FsLabel, UiTheme.Text1, FontWeights.SemiBold));
            TextBlock cc = Ui.Txt(" · " + cnt + " 项", Ui.FsLabel, UiTheme.Text3, FontWeights.Normal);
            cc.VerticalAlignment = VerticalAlignment.Center;
            line1.Children.Add(cc);
            if (cls != "未分类" && _h.PlanSettings != null)
            {
                bool customKw = ClassifyRules.IsCustom(_h.PlanSettings, cls);
                TextBlock kwl = Ui.Txt(customKw ? "改关键词 · 已自定义" : "改关键词", Ui.FsCaption, UiTheme.AccentText, FontWeights.Normal);
                kwl.VerticalAlignment = VerticalAlignment.Center;
                kwl.Margin = new Thickness(7, 0, 0, 0);
                kwl.Cursor = Cursors.Hand;
                kwl.ToolTip = "当前：" + ClassifyRules.EffectiveKeywords(_h.PlanSettings, cls);
                string clsRef = cls;
                kwl.MouseLeftButtonUp += delegate(object kwSender, MouseButtonEventArgs kwE) { kwE.Handled = true; EditRuleKeywords(clsRef); };
                line1.Children.Add(kwl);
            }
            st.Children.Add(line1);
            TextBlock ds = Ui.Txt(PlanRuleDesc(cls), Ui.FsLabel, UiTheme.Text3, FontWeights.Normal);
            ds.Margin = new Thickness(0, 3, 0, 0);
            st.Children.Add(ds);
            Grid.SetColumn(st, 1);
            row.Children.Add(st);
            string ptext = t.Skip ? "不整理" : (t.Box + (t.WillCreate ? " · 新建" : ""));
            Border pill = PlanPill(ptext, !t.Skip, null);
            pill.VerticalAlignment = VerticalAlignment.Center;
            pill.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; if (!_h.PlanRunning && !_h.PlanScanning) OpenPlanTargetMenu(useG, pill); };
            Grid.SetColumn(pill, 2);
            row.Children.Add(pill);
            body.Children.Add(row);
        }
    }

    // v106d: 在整理规则页点击「改关键词」→ PromptBox 编辑（留空恢复内置）→ 保存并重新扫描
    void EditRuleKeywords(string cls)
    {
        if (_h.PlanRunning || _h.PlanScanning) return;
        Settings s = _h.PlanSettings;
        if (s == null || !ClassifyRules.IsEditableClass(cls)) return;
        string cur = ClassifyRules.EffectiveKeywords(s, cls);
        string inp = PromptBox.Show(_h.OwnerWindow, "「" + cls + "」关键词（用 | 或逗号分隔，留空恢复内置）", cur);
        if (inp == null) return;
        string eff = ClassifyRules.SetKeywords(s, cls, inp);
        try { s.Save(); } catch (Exception __ex) { Log.Swallow(__ex); }
        bool customKw = ClassifyRules.IsCustom(s, cls);
        Log.Write("rulekw " + cls + " custom=" + (customKw ? "1" : "0") + " n=" + (eff.Length == 0 ? 0 : eff.Split('|').Length));
        _h.Grace(8000);
        StartPlanScan();
    }

    UIElement BuildPlanFooter()
    {
        StackPanel wrap = new StackPanel();
        wrap.Margin = new Thickness(20, 8, 20, 14);
        if (_h.PlanRulesView)
        {
            TextBlock note = Ui.Txt("规则改动会立即保存并重新识别；可在「设置 · 整理」里开启自动弹出整理计划", Ui.FsLabel, UiTheme.Text3, FontWeights.Normal);
            note.HorizontalAlignment = HorizontalAlignment.Center;
            wrap.Children.Add(note);
            return wrap;
        }
        int sel = PlanSelectedCount();
        Grid row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Border cancel = new Border();
        cancel.Padding = new Thickness(10, 6, 10, 6);
        cancel.CornerRadius = new CornerRadius(Ui.RCtrl);
        cancel.Cursor = Cursors.Hand;
        cancel.HorizontalAlignment = HorizontalAlignment.Left;
        cancel.Background = Brushes.Transparent;
        TextBlock ctext = Ui.Txt(_h.PlanRunning ? "" : "取消", Ui.FsLabel, UiTheme.Text2, FontWeights.Normal);
        ctext.VerticalAlignment = VerticalAlignment.Center;
        cancel.Child = ctext;
        if (!_h.PlanRunning)
        {
            cancel.MouseEnter += delegate { cancel.Background = UiTheme.HoverBg; };
            cancel.MouseLeave += delegate { cancel.Background = Brushes.Transparent; };
            cancel.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; ClosePlanCard(false); };
        }
        row.Children.Add(cancel);

        bool enabled = !_h.PlanRunning && !_h.PlanScanning && sel > 0;
        string label = _h.PlanRunning ? "正在整理…" : (sel > 0 ? "整理 " + sel + " 项" : "没有要整理的项");
        Border primary = new Border();
        primary.CornerRadius = new CornerRadius(Ui.RCtrl);
        primary.Padding = new Thickness(16, 8, 16, 8);
        primary.VerticalAlignment = VerticalAlignment.Center;
        primary.HorizontalAlignment = HorizontalAlignment.Right;
        primary.Background = enabled ? UiTheme.Accent : UiTheme.Bg2;
        primary.BorderBrush = enabled ? UiTheme.Accent : UiTheme.Stroke;
        primary.BorderThickness = new Thickness(1);
        TextBlock pt = Ui.Txt(label, Ui.FsLabel, enabled ? UiTheme.OnAccent : UiTheme.Text3, FontWeights.SemiBold);
        pt.VerticalAlignment = VerticalAlignment.Center;
        primary.Child = pt;
        if (enabled)
        {
            primary.Cursor = Cursors.Hand;
            primary.MouseEnter += delegate { primary.Opacity = 0.88; };
            primary.MouseLeave += delegate { primary.Opacity = 1.0; };
            primary.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; RunPlan(); };
        }
        Grid.SetColumn(primary, 1);
        row.Children.Add(primary);
        wrap.Children.Add(row);
        if (!_h.PlanScanning)
        {
            TextBlock hint = Ui.Txt("整理后可一键撤销（" + KeyMap.Display(_h.PlanSettings != null ? _h.PlanSettings.GetShortcut(KeyMap.Undo) : KeyMap.DefaultOf(KeyMap.Undo)) + "） · 不会覆盖同名文件", Ui.FsLabel, UiTheme.Text3, FontWeights.Normal);
            hint.HorizontalAlignment = HorizontalAlignment.Center;
            hint.Margin = new Thickness(0, 10, 0, 0);
            wrap.Children.Add(hint);
        }
        return wrap;
    }

    Border PlanCheck(bool on, Action click)
    {
        Border b = new Border();
        b.Width = 16; b.Height = 16;
        b.CornerRadius = new CornerRadius(4);
        b.Background = on ? UiTheme.Accent : Brushes.Transparent;
        b.BorderBrush = on ? UiTheme.Accent : UiTheme.Stroke;
        b.BorderThickness = new Thickness(1.5);
        b.VerticalAlignment = VerticalAlignment.Center;
        b.Cursor = Cursors.Hand;
        if (on)
        {
            TextBlock ck = Ui.Md("\uE73E", 9, UiTheme.OnAccent);
            ck.HorizontalAlignment = HorizontalAlignment.Center;
            ck.VerticalAlignment = VerticalAlignment.Center;
            b.Child = ck;
        }
        b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
        {
            e.Handled = true;
            if (click != null) click();
        };
        return b;
    }

    Border PlanPill(string text, bool accent, Action click)
    {
        Border b = new Border();
        b.CornerRadius = new CornerRadius(Ui.RCtrl);
        b.Background = UiTheme.Bg2;
        b.BorderBrush = UiTheme.Stroke;
        b.BorderThickness = new Thickness(1);
        b.Padding = new Thickness(8, 3, 6, 3);
        b.Cursor = Cursors.Hand;
        b.VerticalAlignment = VerticalAlignment.Center;
        StackPanel sp = new StackPanel();
        sp.Orientation = Orientation.Horizontal;
        TextBlock t = Ui.Txt(text, Ui.FsCaption, accent ? UiTheme.AccentText : UiTheme.Text3, accent ? FontWeights.SemiBold : FontWeights.Normal);
        t.VerticalAlignment = VerticalAlignment.Center;
        sp.Children.Add(t);
        TextBlock ch = Ui.Md("\uE70D", 8, accent ? UiTheme.AccentText : UiTheme.Text3);
        ch.Margin = new Thickness(4, 1, 0, 0);
        sp.Children.Add(ch);
        b.Child = sp;
        b.MouseEnter += delegate { b.Background = UiTheme.HoverBg; };
        b.MouseLeave += delegate { b.Background = UiTheme.Bg2; };
        if (click != null)
        {
            b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.OriginalSource == b || b.IsMouseOver) { e.Handled = true; click(); }
            };
        }
        return b;
    }

    internal void RebuildPlanCard()
    {
        if (_planCard == null) return;
        _planNewBoxInput = null;
        _planCard.Child = BuildPlanCardBody();
        if (_planNewBoxClass != null && _planNewBoxInput != null)
        {
            TextBox tb = _planNewBoxInput;
            _h.PostUiInput(delegate
            {
                try { if (tb != null && tb.IsVisible) { tb.Focus(); tb.SelectAll(); } }
                catch (Exception __ex) { Log.Swallow(__ex); }
            });
        }
        else
        {
            _h.PostUiInput(delegate
            {
                try { if (_planCard != null) _planCard.Focus(); }
                catch (Exception __ex) { Log.Swallow(__ex); }
            });
        }
    }

    void OpenPlanTargetMenu(PlanGroup g, FrameworkElement anchor)
    {
        if (g == null || anchor == null || _h.PlanRunning) return;
        ContextMenu cm = Ui.NewMenu();
        List<string> boxes = PlanCore.ListBoxes(_h.PlanSettings != null ? _h.PlanSettings.ShelfPath : "");
        PlanTarget cur = PlanCore.TargetOf(g.Class, _h.PlanSettings);
        string curBox = cur.Skip ? "" : (cur.Box ?? "");
        bool listed = false;
        for (int i = 0; i < boxes.Count; i++)
        {
            string bx = boxes[i];
            bool isCur = curBox.Length > 0 && string.Equals(bx, curBox, StringComparison.OrdinalIgnoreCase);
            if (isCur) listed = true;
            string nm = bx;
            _h.AddMenuCheck(cm, nm, isCur, delegate { ApplyPlanTarget(g, nm); });
        }
        if (curBox.Length > 0 && !listed)
        {
            string nm = curBox;
            _h.AddMenuCheck(cm, nm + "（新建）", true, delegate { ApplyPlanTarget(g, nm); });
        }
        _h.AddMenuItem(cm, "＋ 新建收纳盒…", delegate
        {
            _planNewBoxClass = g.Class;
            _planNewBoxText = "";
            _planNewBoxError = null;
            RebuildPlanCard();
        });
        _h.AddMenuCheck(cm, "不整理", cur.Skip, delegate { ApplyPlanTarget(g, ""); });
        cm.Closed += delegate
        {
            try { if (_h.PlanRoot != null) _h.PlanRoot.Focus(); } catch (Exception __ex) { Log.Swallow(__ex); }
            _h.Grace(3000);
        };
        try
        {
            Point p = anchor.PointToScreen(new Point(0, anchor.ActualHeight + 2));
            _h.OpenFlyout(cm, p);
            _h.Grace(8000);
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

    void ApplyPlanTarget(PlanGroup g, string boxName)
    {
        if (g == null || _h.PlanRunning) return;
        string cls = g.Class;
        if (boxName == null) boxName = "";
        if (boxName.Length > 0)
        {
            string err;
            string nm = PlanCore.NormBoxName(boxName, out err);
            if (nm.Length == 0) { Log.Write("plan bad box " + err); return; }
            boxName = nm;
        }
        try
        {
            if (_h.PlanSettings.BoxMap == null) _h.PlanSettings.BoxMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            _h.PlanSettings.BoxMap[cls] = boxName;
            _h.PlanSettings.Save();
        }
        catch (Exception ex) { Log.Write("plan map save fail " + ex.Message); }
        if (_planGroups != null)
        {
            for (int i = 0; i < _planGroups.Count; i++)
            {
                PlanGroup gg = _planGroups[i];
                if (gg.Class != cls) continue;
                PlanTarget t = PlanCore.TargetOf(cls, _h.PlanSettings);
                gg.Box = t.Box; gg.Skip = t.Skip; gg.WillCreate = t.WillCreate; gg.Checked = !t.Skip;
            }
        }
        _planNewBoxClass = null;
        _planNewBoxText = "";
        _planNewBoxError = null;
        Log.Write("plan map " + cls + " -> " + (boxName.Length == 0 ? "skip" : boxName));
        RebuildPlanCard();
        _h.UpdateBars();
    }

    void ConfirmPlanNewBox()
    {
        if (_planNewBoxClass == null || _h.PlanRunning) return;
        string err;
        string nm = PlanCore.NormBoxName(_planNewBoxText, out err);
        if (nm.Length == 0) { _planNewBoxError = err; RebuildPlanCard(); return; }
        PlanGroup g = null;
        if (_planGroups != null)
            for (int i = 0; i < _planGroups.Count; i++)
                if (_planGroups[i].Class == _planNewBoxClass) { g = _planGroups[i]; break; }
        if (g == null) { g = new PlanGroup(); g.Class = _planNewBoxClass; }
        ApplyPlanTarget(g, nm);
    }

    void CancelPlanNewBox()
    {
        _planNewBoxClass = null;
        _planNewBoxText = "";
        _planNewBoxError = null;
        _planNewBoxInput = null;
        RebuildPlanCard();
    }

    void StartPlanScan()
    {
        int gen = ++_planGen;
        _h.PlanScanning = true;
        _planGroups = null;
        try { _planReadDoc = _h.PlanSettings == null || _h.PlanSettings.ReadDocContent; } catch (Exception __ex) { _planReadDoc = true; }
        _planReadLabel = _planReadDoc ? "读取文件名、类型与文档正文（只在本机）" : "只读取文件名与类型";
        RebuildPlanCard();
        List<string> files = new List<string>();
        try { files.AddRange(PlanDesktopFiles()); } catch (Exception __ex) { Log.Swallow(__ex); }
        _planFiles = files;
        Dictionary<string, string> ov = null;
        Settings s = _h.PlanSettings;
        if (s != null && s.ClassOv != null) ov = new Dictionary<string, string>(s.ClassOv, StringComparer.OrdinalIgnoreCase);
        bool readDoc = _planReadDoc;
        ThreadPool.QueueUserWorkItem(delegate(object state)
        {
            Stopwatch sw = Stopwatch.StartNew();
            List<PlanFile> list = null;
            List<PlanGroup> groups = null;
            try
            {
                list = PlanCore.Scan(files, ov, readDoc, s);
            }
            catch (Exception ex) { Log.Write("plan scan fail " + ex.GetType().Name + " " + ex.Message); }
            sw.Stop();
            Log.Write("plan scan n=" + (list != null ? list.Count : 0) + " ms=" + sw.ElapsedMilliseconds);
            try
            {
                _h.PostUi(delegate
                {
                    if (_h.PlanRoot == null || gen != _planGen) return;
                    _h.PlanScanning = false;
                    try { groups = PlanCore.GroupPlan(list, _h.PlanSettings ?? s); }
                    catch (Exception __ex) { Log.Write("plan group fail " + __ex.GetType().Name + " " + __ex.Message); }
                    _planGroups = groups;
                    string pv = Environment.GetEnvironmentVariable("DESKDRAWER_START_PLAN");
                    if (pv == "3" && groups != null && groups.Count > 0) groups[0].Expanded = true;
                    if (pv == "4" && groups != null && groups.Count > 1) { _planNewBoxClass = groups[1].Class; _planNewBoxText = ""; _planNewBoxError = ""; }
                    Log.Write("plan shown n=" + (list != null ? list.Count : 0) + " groups=" + (groups != null ? groups.Count : 0));
                    RebuildPlanCard();
                });
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
        });
    }

    void RunPlan()
    {
        if (_h.PlanRunning || _h.PlanScanning || _planGroups == null) return;
        Settings s = _h.PlanSettings;
        if (s == null) return;
        List<PlanMove> moves = new List<PlanMove>();
        HashSet<string> newBoxes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string shelf = s.ShelfPath ?? "";
        for (int i = 0; i < _planGroups.Count; i++)
        {
            PlanGroup g = _planGroups[i];
            if (!g.Checked || g.Skip) continue;
            string box = (g.Box ?? "").Trim();
            if (box.Length == 0) continue;
            string dest = Path.Combine(shelf, box);
            bool isNew = !Directory.Exists(dest);
            for (int k = 0; k < g.Items.Count; k++)
            {
                PlanFile f = g.Items[k];
                PlanMove pm = new PlanMove();
                pm.Src = f.Path;
                pm.Name = f.Name;
                pm.DestDir = dest;
                pm.Box = box;
                pm.IsNewBox = isNew;
                moves.Add(pm);
            }
            if (isNew) newBoxes.Add(box);
        }
        if (moves.Count == 0) return;
        _h.PlanRunning = true;
        RebuildPlanCard();
        Log.Write("plan run moves=" + moves.Count + " boxes=" + newBoxes.Count);
        int movesCount = moves.Count;
        ThreadPool.QueueUserWorkItem(delegate(object state)
        {
            Stopwatch sw = Stopwatch.StartNew();
            List<PlanMove> okMoves = new List<PlanMove>();
            List<string> failed = new List<string>();
            int skipped = 0;
            try
            {
                for (int i = 0; i < moves.Count; i++)
                {
                    PlanMove pm = moves[i];
                    try
                    {
                        if (!File.Exists(pm.Src)) { skipped++; failed.Add(pm.Name + "（文件已不存在）"); continue; }
                        string final;
                        bool ok = _h.PlanMoveOne(pm.Src, pm.DestDir, out final);
                        if (!ok) { failed.Add(pm.Name); continue; }
                        pm.FinalPath = final;
                        okMoves.Add(pm);
                    }
                    catch (Exception ex) { Log.Write("plan move fail " + pm.Name + " " + ex.GetType().Name + " " + ex.Message); failed.Add(pm.Name); }
                }
            }
            catch (Exception ex) { Log.Write("plan run fail " + ex.GetType().Name + " " + ex.Message); }
            sw.Stop();
            Log.Write("plan done ok=" + okMoves.Count + " fail=" + failed.Count + " skip=" + skipped + " ms=" + sw.ElapsedMilliseconds);
            try
            {
                _h.PostUi(delegate
                {
                    try
                    {
                        for (int i = 0; i < okMoves.Count; i++)
                        {
                            PlanMove pm = okMoves[i];
                            try
                            {
                        Tags.Move(pm.Src, pm.FinalPath);
                        Classify.MoveOverride(_h.PlanSettings, pm.Src, pm.FinalPath);
                        CanvasStore.MigrateKey(pm.Src, pm.FinalPath);   // v136: 整理计划移动后画布分组跟随
                            }
                            catch (Exception __ex) { Log.Swallow(__ex); }
                        }
                        if (okMoves.Count > 0)
                        {
                            List<string> srcs = new List<string>();
                            List<string> dsts = new List<string>();
                            List<string> boxes = new List<string>();
                            for (int i = 0; i < okMoves.Count; i++) { srcs.Add(okMoves[i].Src); dsts.Add(okMoves[i].FinalPath); boxes.Add(okMoves[i].Box); }
                            _h.PlanPushUndo("整理计划 · " + srcs.Count + " 项", srcs, dsts, "move");
                            _h.PlanSettings.Save();
                        }
                        Log.Write("plan applied ok=" + okMoves.Count + " fail=" + failed.Count);
                        _h.PlanRunning = false;
                        ClosePlanCard(true);
                        _h.Refresh();
                        string msg;
                        if (failed.Count == 0) msg = "已整理 " + okMoves.Count + " 项";
                        else msg = "已整理 " + okMoves.Count + " 项，失败 " + failed.Count + " 项";
                        if (skipped > 0) msg += " · 跳过 " + skipped + " 项";
                        _h.ShowToast(msg, 4000, okMoves.Count > 0 ? ("可按 " + KeyMap.Display(_h.PlanSettings != null ? _h.PlanSettings.GetShortcut(KeyMap.Undo) : KeyMap.DefaultOf(KeyMap.Undo)) + " 撤销") : (failed.Count > 0 ? failed[0] : null));
                        UpdatePlanEntry();
                    }
                    catch (Exception ex)
                    {
                        _h.PlanRunning = false;
                        Log.Write("plan finish fail " + ex.GetType().Name + " " + ex.Message);
                        try { RebuildPlanCard(); UpdatePlanEntry(); } catch (Exception __ex) { Log.Swallow(__ex); }
                    }
                });
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
        });
    }
}
