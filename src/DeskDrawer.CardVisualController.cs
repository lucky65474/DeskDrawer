// v201-cardvisualctl: Rebuild 收尾/聚焦滚动/卡片提示/查找/选中判定/单卡视觉同步——从 Part.Cards.cs 拆出的 L4 控制器
using System;
using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Sh = System.Windows.Shapes;

sealed class CardVisualController
{
    ICardVisualHost _h;
    internal CardVisualController(ICardVisualHost h) { _h = h; }

    /// <summary>v70: Rebuild 收尾——先恢复滚动，再落到指定项 / 进入改名</summary>
    internal void PostRebuild(int gen)
    {
        if (gen != _h.RebuildGen) return;
        _h.ApplyScrollRestore();
        _h.UpdateOverlayScroll();   // v131b: 布局完成后再同步一次覆盖式滚动条（打开时首帧在窗口显示前）
        if (_h.PendingSelectPath != null)
        {
            string pk = _h.PendingSelectPath;
            _h.PendingSelectPath = null;
            if (_h.Known.ContainsKey(pk) || _h.WrapIndexOfKey(pk) >= 0)
            {
                _h.ClearSelection();
                _h.SelAdd(pk);
                _h.Multi = _h.Sel.Count > 0;
                _h.ApplySelectionVisual();
                _h.UpdateCountText();
                FocusKey(pk);
                _h.UpdateLocatePill();
                Log.Write("pending select applied " + Path.GetFileName(pk));
            }
        }
        if (_h.PendingRenamePath != null)
        {
            string rk = _h.PendingRenamePath;
            _h.PendingRenamePath = null;
            FocusKey(rk);
            _h.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate
            {
                if (gen != _h.RebuildGen) return;
                FileItem ri;
                if (_h.Known.TryGetValue(rk, out ri)) _h.BeginInlineRename(ri);
                else _h.BeginInlineFocus(rk);
            }));
        }
        _h.UpdateLocatePill();
        _h.PlayPendingRebuildFx();
    }

    /// <summary>v70: 把某一项滚到视口中部；布局完成后再把它真正带进视野</summary>
    internal void FocusKey(string key)
    {
        if (string.IsNullOrEmpty(key) || !_h.CardWrapReady) return;
        int idx = _h.WrapIndexOfKey(key);
        if (idx < 0) return;
        // v1.2.2: 定位目标滚到可视区第一排/最上行（末尾滚到最大可滚动位置），不居中
        if (_h.IsLocateKey(key)) { _h.LocateScrollTop(); return; }
        _h.WrapScrollToKey(key);   // v104: 分组行表下也按真实行位置居中
        string captured = key;
        _h.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate
        {
            Border nb;
            if (_h.Cards.TryGetValue(captured, out nb) && nb != null) { try { nb.BringIntoView(); } catch (Exception __ex) { Log.Swallow(__ex); } }
        }));
    }

    internal void SetTip(FrameworkElement el, object content)
    {
        if (el == null) return;
        System.Windows.Controls.ToolTip tip = el.ToolTip as System.Windows.Controls.ToolTip;
        if (tip == null)
        {
            tip = new System.Windows.Controls.ToolTip();
            tip.Style = Ui.ToolTipStyle();
            tip.Background = UiTheme.Bg2;
            tip.Foreground = UiTheme.Text1;
            tip.BorderBrush = UiTheme.Stroke;
            tip.BorderThickness = new Thickness(1);
            tip.Padding = new Thickness(9, 5, 9, 5);   // v112: 收紧内边距
            tip.MaxWidth = 360;                       // v112: 长路径/长提示最多 360 DIP，避免宽大黑条
            tip.FontSize = Ui.FsLabel;
            tip.FontFamily = new FontFamily("Segoe UI Variable Text, Microsoft YaHei UI, Segoe UI");
            tip.HasDropShadow = false;
            el.ToolTip = tip;
        }
        // v112: 长文本包一层可换行的 TextBlock（短提示保持纯字符串），ToolTip 不再被长名字/长路径撑宽
        string s = content as string;
        if (s != null && s.Length > 28)
        {
            TextBlock tb = new TextBlock();
            tb.Text = s;
            tb.TextWrapping = TextWrapping.Wrap;
            tb.TextTrimming = TextTrimming.CharacterEllipsis;
            tb.MaxWidth = 338;
            tb.FontSize = Ui.FsLabel;
            tb.Foreground = UiTheme.Text1;
            tb.FontFamily = new FontFamily("Segoe UI Variable Text, Microsoft YaHei UI, Segoe UI");
            System.Windows.Media.TextOptions.SetTextFormattingMode(tb, System.Windows.Media.TextFormattingMode.Display);
            tip.Content = tb;
        }
        else tip.Content = content;
    }

    /// <summary>按键解析出真实项：先查跨页注册表，再退回当前页</summary>
    internal FileItem FindItem(string key)
    {
        FileItem x;
        if (key != null && _h.Known.TryGetValue(key, out x) && x != null) return x;
        if (key != null && _h.ByKey.TryGetValue(key, out x) && x != null) return x;
        return null;
    }

    internal bool IsSelected(FileItem it)
    {
        return it != null && it.Key != null && _h.Sel.Contains(it.Key);
    }

    internal void ApplyOneCardVisual(string key)
    {
        Border b;
        Border badge;
        if (!_h.Cards.TryGetValue(key, out b)) return;
        _h.Badges.TryGetValue(key, out badge);
        FileItem it;
        _h.ByKey.TryGetValue(key, out it);
        bool sel = _h.Sel.Contains(key);
        // v139-selwobble: 选中不再画框/底色——图标自己晃；reduced-motion 时退回显示静态勾
        b.Background = Brushes.Transparent;
        b.BorderBrush = Brushes.Transparent;
        b.BorderThickness = new Thickness(1.5);
        FrameworkElement fx = null;
        if (_h.CardFx.TryGetValue(key, out fx))
        {
            // v311: 特色主题以图标专属动效为唯一入场/选中动效；旧钟摆摇晃只保留给经典主题
            if (ThemeFxRuntime.IsSignature) SelectionFx.Reset(fx);
            else SelectionFx.Apply(fx, sel, Fx.ReducedMotion);
        }
        FrameworkElement glow = null;
        if (_h.SelGlows.TryGetValue(key, out glow)) SelGlow.Apply(glow, sel, Fx.ReducedMotion);
        if (badge != null)
        {
            if (sel && Fx.ReducedMotion)
            {
                badge.Visibility = Visibility.Visible;
                badge.Background = UiTheme.Accent;
                badge.BorderBrush = UiTheme.OnAccent;
                TextBlock t = badge.Child as TextBlock;
                if (t != null) t.Visibility = Visibility.Visible;
            }
            else badge.Visibility = Visibility.Collapsed;
        }
        // v68: 绿点与标签点也走这里——数据是唯一权威，卡片只照着画
        FrameworkElement nd;
        if (_h.NewDots.TryGetValue(key, out nd) && nd != null)
            nd.Visibility = (it != null && it.Virtual == null && _h.IsNewItem(it)) ? Visibility.Visible : Visibility.Collapsed;
        Sh.Ellipse td;
        if (_h.TagDots.TryGetValue(key, out td) && td != null)
        {
            TagInfo tgi = (it == null || string.IsNullOrEmpty(it.Path)) ? null : Tags.Get(it.Path);
            if (tgi != null && !string.IsNullOrEmpty(tgi.Color))
            {
                td.Fill = Ui.Br(tgi.Color);
                td.ToolTip = string.IsNullOrEmpty(tgi.Name) ? "标签" : tgi.Name;
                td.Visibility = Visibility.Visible;
            }
            else td.Visibility = Visibility.Collapsed;
        }
        b.Opacity = 1.0;   // v103: 清晰优先，不再用半透明/投影表现选中与剪切态
        if (b.Effect != null) b.Effect = null;
        // v1.2.2: 定位强调（按 key 重放，虚拟化回收/选中/悬停刷新都不丢）
        _h.StyleLocateCard(key, b);
        // v310: 特色主题选中形态（A 网格/紧凑/工作台=B 行）与图标微动效
        bool loc = _h.IsLocateKey(key);
        try { ThemeSkin.ApplyCard(b, sel, loc); }
        catch (Exception __ex) { Log.Swallow(__ex); }
        if (glow != null)
        {
            try { ThemeIconFx.Apply(glow, sel || loc); }
            catch (Exception __ex2) { Log.Swallow(__ex2); }
        }
    }
}
