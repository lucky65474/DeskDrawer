using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

// ============================================================================
// DeskDrawer 2.0 · Shell 2 / 批次 C1「列表与排序反馈」 （BuildTag v122-feedback）
// 与 p0 方案 C1 对齐（drawer\_dev\p0\p0-implementation-plan.md :212-228）：
//   * Rebuild(RebuildFx fx)：Rebuild 时记录过渡类型，PostRebuild 尾部统一播放
//   * 搜索 / 筛选 / 排序：容器 .55→1 150ms + 上移 8→0 180ms + 可见前 8 项错峰 12ms（累计 ≤96ms）
//   * 切页：内容 0→1 120ms 延迟 40ms + 上移 8→0 180ms 延迟 40ms + 前 8 项错峰
//   * 视图切换：容器 .7→1 140ms + 前 8 项错峰（卡 104ms + 延迟 ≤96ms = 总 ≤200ms）
//   * 排序按钮：Opacity .55→1 200ms + Scale 1→1.02→1 260ms
//   * 计数文本变化：Text3 → Text1 → Text3 200ms（AutoReverse，Completed 还原）
//   * 只动 Opacity / RenderTransform，不触发布局；reduced-motion 下全部瞬时到位
// 约定：所有时长经 Fx.Dur() 走 token（≤350ms）；既有调用方不传 fx 时行为与 v118 一致
// ============================================================================


static partial class Fx
{
    // ---- 反馈动效常量（自检与动画共用）----
    internal const int FilterPulseMs = 120;
    internal const double FilterPulseFrom = 0.96;
    internal const int SortOpacityMs = 200;
    internal const double SortOpacityFrom = 0.55;
    internal const int SortPulseMs = 260;
    internal const double SortPulseScale = 1.02;
    internal const int ListFadeMs = 150;
    internal const double ListFadeFrom = 0.55;
    internal const int ListSlideMs = 180;
    internal const int ListSlideDy = 8;
    internal const int ListStaggerMs = 12;
    internal const int ListStaggerMaxMs = 96;
    internal const int ListCardMs = 140;
    internal const int ListCardCount = 8;
    internal const int TabFadeMs = 120;
    internal const int TabDelayMs = 40;
    internal const int ViewFadeMs = 140;
    internal const double ViewFadeFrom = 0.7;
    internal const int ViewStaggerMs = 12;
    internal const int ViewStaggerMaxMs = 96;
    internal const int ViewCardMs = 104;      // 96 延迟 + 104 时长 = 200ms 上限
    internal const int CountPulseMs = 200;
    internal const int SuggestFxMs = 120;
    internal const int NoResultFadeMs = 140;
    internal const int NoResultSlideDy = 6;

    internal static int ListStaggerFor(int index) { return StaggerDelay(index, ListStaggerMs, ListStaggerMaxMs); }
    internal static int ViewStaggerFor(int index) { return StaggerDelay(index, ViewStaggerMs, ViewStaggerMaxMs); }

    /// <summary>纯逻辑：pulse 在 t∈[0,1] 处的倍率（0→1→peak→1，峰值在 at；t=0 与 t=1 恒为 1）。</summary>
    internal static double PulseAt(double t, double peak, double at)
    {
        if (t <= 0.0 || t >= 1.0) return 1.0;
        if (at <= 0.0 || at >= 1.0) at = 0.4;
        if (t <= at) return 1.0 + (peak - 1.0) * (t / at);
        return peak - (peak - 1.0) * ((t - at) / (1.0 - at));
    }

    /// <summary>文本颜色 pulse：from → to → from（ms，AutoReverse），Completed 还原原始画刷。</summary>
    internal static void TextPulse(TextBlock tb, Brush from, Brush to, int ms)
    {
        if (tb == null) return;
        SolidColorBrush a = from as SolidColorBrush;
        SolidColorBrush b = to as SolidColorBrush;
        if (ReducedMotion || a == null || b == null)
        {
            if (from != null) tb.Foreground = from;
            return;
        }
        int d = Dur(ms);
        if (d <= 0) { tb.Foreground = from; return; }
        SolidColorBrush clone = a.Clone();
        clone.Color = a.Color;
        tb.Foreground = clone;
        ColorAnimation ca = new ColorAnimation(a.Color, b.Color, TimeSpan.FromMilliseconds(d));
        ca.AutoReverse = true;
        ca.FillBehavior = FillBehavior.Stop;
        ca.EasingFunction = EaseStandard();
        ca.Completed += delegate
        {
            try { if (ReferenceEquals(tb.Foreground, clone)) tb.Foreground = from; }
            catch (Exception __ex) { Log.Swallow(__ex); }
        };
        clone.BeginAnimation(SolidColorBrush.ColorProperty, ca);
    }

    /// <summary>排序按钮反馈：Opacity .55→1（200ms）+ Scale 1→1.02→1（260ms）。</summary>
    internal static void SortPulse(FrameworkElement btn)
    {
        if (btn == null) return;
        if (ReducedMotion) { btn.Opacity = 1.0; ResetScale(btn); return; }
        Fade(btn, SortOpacityFrom, 1.0, SortOpacityMs, 0, null);
        ScalePulse(btn, SortPulseScale, SortPulseMs, 0.4);
    }

    /// <summary>缩放脉冲：1 → peak（at 处）→ 1，总时长 ms；终态写回 1 并移除动画。</summary>
    internal static void ScalePulse(FrameworkElement el, double peak, int ms, double at)
    {
        if (el == null) return;
        ScaleTransform st = EnsureScale(el);
        if (st == null) return;
        st.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        st.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        st.ScaleX = 1.0; st.ScaleY = 1.0;
        if (ReducedMotion) return;
        int d = Dur(ms);
        if (d <= 0) return;
        if (at <= 0.05) at = 0.05;
        if (at > 0.95) at = 0.95;
        int tPeak = (int)Math.Round(d * at);
        if (tPeak < 1) tPeak = 1;
        if (tPeak >= d) tPeak = d - 1;
        DoubleAnimationUsingKeyFrames ax = BuildPulseFrames(peak, d, tPeak, null);
        DoubleAnimationUsingKeyFrames ay = BuildPulseFrames(peak, d, tPeak, delegate { st.ScaleX = 1.0; st.ScaleY = 1.0; });
        st.BeginAnimation(ScaleTransform.ScaleXProperty, ax);
        st.BeginAnimation(ScaleTransform.ScaleYProperty, ay);
    }

    static DoubleAnimationUsingKeyFrames BuildPulseFrames(double peak, int ms, int tPeak, Action done)
    {
        DoubleAnimationUsingKeyFrames a = new DoubleAnimationUsingKeyFrames();
        a.Duration = TimeSpan.FromMilliseconds(ms);
        a.FillBehavior = FillBehavior.Stop;
        a.KeyFrames.Add(new LinearDoubleKeyFrame(peak, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(tPeak))));
        a.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms)), EaseDecel()));
        if (done != null) a.Completed += delegate { try { done(); } catch (Exception __ex) { Log.Swallow(__ex); } };
        return a;
    }

    /// <summary>筛选按钮/chip 反馈：Scale .96→1，120ms decel。</summary>
    internal static void FilterPulse(FrameworkElement el)
    {
        if (el == null) return;
        if (ReducedMotion) { ResetScale(el); return; }
        Scale(el, FilterPulseFrom, 1.0, FilterPulseMs, 0, false, null);
    }

    /// <summary>建议条：淡入 0→1 + 上移 −4→0，120ms。</summary>
    internal static void SuggestIn(FrameworkElement el)
    {
        if (el == null) return;
        if (ReducedMotion) { ResetOpacity(el, 1.0); ResetSlide(el); return; }
        Fade(el, 0.0, 1.0, SuggestFxMs, 0, null);
        Slide(el, 0, -4, 0, 0, SuggestFxMs, 0, false, null);
    }
}

partial class DrawerWindow
{
    RebuildFx _rebuildFx = RebuildFx.None;
    Border _sortBtn;
    string _suggestFxSig;

    /// <summary>C1: 列表重排过渡（搜索/筛选）：容器淡入 + 上移 + 可见前 8 项错峰。</summary>
    void ListRefreshFx(bool stagger)
    {
        if (_scroll == null || Fx.ReducedMotion) return;
        Fx.Fade(_scroll, Fx.ListFadeFrom, 1.0, Fx.ListFadeMs, 0, null);
        Fx.Slide(_scroll, 0, Fx.ListSlideDy, 0, 0, Fx.ListSlideMs, 0, false, null);
        if (stagger) StaggerVisibleCards(Fx.ListCardCount, Fx.ListCardMs, Fx.ListStaggerMs, Fx.ListStaggerMaxMs);
    }

    /// <summary>C1: 切页过渡：新内容 0→1 120ms（延迟 40ms）+ 上移 8→0（延迟 40ms）+ 前 8 项错峰。</summary>
    void TabContentFx()
    {
        if (_scroll == null || Fx.ReducedMotion) return;
        Fx.Fade(_scroll, 0.0, 1.0, Fx.TabFadeMs, Fx.TabDelayMs, null);
        Fx.Slide(_scroll, 0, Fx.ListSlideDy, 0, 0, Fx.ListSlideMs, Fx.TabDelayMs, false, null);
        StaggerVisibleCards(Fx.ListCardCount, Fx.ListCardMs, Fx.ListStaggerMs, Fx.ListStaggerMaxMs);
    }

    /// <summary>C1: 视图切换过渡：容器 .7→1 140ms + 可见前 8 项错峰（卡 104ms，总 ≤200ms）。</summary>
    void ViewModeFx()
    {
        if (_scroll == null || Fx.ReducedMotion) return;
        Fx.Fade(_scroll, Fx.ViewFadeFrom, 1.0, Fx.ViewFadeMs, 0, null);
        StaggerVisibleCards(Fx.ListCardCount, Fx.ViewCardMs, Fx.ViewStaggerMs, Fx.ViewStaggerMaxMs);
    }

    /// <summary>错峰入场：只动 Opacity（保留 cut 项的目标透明度），不改变滚动与命中。</summary>
    void StaggerVisibleCards(int maxCards, int cardMs, int stepMs, int maxMs)
    {
        if (_wrap == null || Fx.ReducedMotion) return;
        List<FrameworkElement> cards = _wrap.LiveInOrder();
        if (cards == null) return;
        int n = Math.Min(maxCards, cards.Count);
        for (int i = 0; i < n; i++)
        {
            FrameworkElement el = cards[i];
            if (el == null) continue;
            double target = el.Opacity;
            if (target < 0.05) continue;
            int dd = Fx.StaggerDelay(i, stepMs, maxMs);
            Fx.Fade(el, 0.0, target, cardMs, dd, null);
        }
    }

    /// <summary>C1: PostRebuild 尾部统一播放过渡并清空标记；reduced-motion 直接跳过。</summary>
    void PlayRebuildFx(RebuildFx fx)
    {
        RebuildFx f = fx;
        if (f == RebuildFx.None) f = _rebuildFx;
        _rebuildFx = RebuildFx.None;
        if (f == RebuildFx.None) return;
        if (Fx.ReducedMotion)
        {
            // 保证任何残留动画不留在半途
            if (_scroll != null) { try { Fx.ResetOpacity(_scroll, 1.0); Fx.ResetSlide(_scroll); } catch (Exception __ex) { Log.Swallow(__ex); } }
            return;
        }
        try
        {
            if (f == RebuildFx.Tab) TabContentFx();
            else if (f == RebuildFx.View) ViewModeFx();
            else ListRefreshFx(true);   // Search / Filter / Tag / Sort
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

    void PulseSortButton()
    {
        if (_sortBtn != null) Fx.SortPulse(_sortBtn);
    }

    void PulseFilterButton()
    {
        if (_filterBtn != null) Fx.FilterPulse(_filterBtn);
    }
}

static partial class SelfTest
{
    /// <summary>v122-feedback（批次 C1）：纯逻辑时序/预算断言，不依赖窗口与桌面。</summary>
    static void C1FeedbackTests()
    {
        int d7 = Fx.StaggerDelay(7, Fx.ListStaggerMs, Fx.ListStaggerMaxMs);
        Check("fx stagger rows", d7 == 84, "delay(7)=" + d7);
        double p0 = Fx.PulseAt(0.0, Fx.SortPulseScale, 0.4);
        double pPeak = Fx.PulseAt(0.4, Fx.SortPulseScale, 0.4);
        double pMid = Fx.PulseAt(0.7, Fx.SortPulseScale, 0.4);
        double pEnd = Fx.PulseAt(1.0, Fx.SortPulseScale, 0.4);
        Check("fx pulse helper", p0 == 1.0 && pEnd == 1.0 && Math.Abs(pPeak - 1.02) < 1e-9 && Math.Abs(pMid - 1.01) < 1e-9,
              "p0=" + p0 + " peak=" + pPeak + " mid=" + pMid + " end=" + pEnd);
        int c8 = Fx.ListStaggerFor(8);
        int v10 = Fx.ViewStaggerFor(10);
        Check("fx list delay cap", c8 == 96 && c8 <= Fx.ListStaggerMaxMs && v10 == 96 && v10 <= Fx.ViewStaggerMaxMs, "list8=" + c8 + " view10=" + v10);
        Check("fx sort pulse tokens", Fx.SortPulseMs == 260 && Fx.SortPulseScale == 1.02 && Fx.SortOpacityMs == 200 && Fx.FilterPulseMs == 120,
              "sort=" + Fx.SortPulseMs + " scale=" + Fx.SortPulseScale + " op=" + Fx.SortOpacityMs + " filter=" + Fx.FilterPulseMs);
        int listTotal = Fx.ListStaggerMaxMs + Fx.ListCardMs;
        int viewTotal = Fx.ViewStaggerMaxMs + Fx.ViewCardMs;
        int tabTotal = Fx.TabDelayMs + Fx.ListSlideMs;
        Check("fx budget <=350", listTotal <= 350 && viewTotal <= 200 && tabTotal <= 350 && Fx.SortPulseMs <= 350 && Fx.CountPulseMs <= 350,
              "list=" + listTotal + " view=" + viewTotal + " tab=" + tabTotal + " sort=" + Fx.SortPulseMs);
    }
}
