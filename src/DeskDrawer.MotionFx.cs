/*
 * DeskDrawer v110 —— 抽屉 / 覆盖层 / 工作台的动效接线（partial DrawerWindow，全部新代码在此）
 * 统一的时长/缓动/位移 token 在 DeskDrawer.Motion.cs（static class Fx）。
 * 这里只做「调用 Fx + 生命周期收尾」，不改任何业务语义。
 */
using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

partial class DrawerWindow
{
    // ── 状态 ────────────────────────────────────────────────────────────
    bool _closingFx;          // CloseDrawer 正在播放收合动画（窗口仍可见 180ms，v239）
    int _closeFxGen;          // 关闭代次：重新打开/再次关闭都会作废旧回调
    bool _openCardsFxPending; // 首屏卡片 stagger 已排队未执行
    int _overlayCloseGen;     // v123: 覆盖层关闭代次（关闭动画期间 _overlay 保持非空；重开/再关作废旧回调）
    bool _wbTweening;         // 工作台 morph 进行中
    int _wbTweenGen;
    DispatcherTimer _wbTweenTimer;
    // v111-hotfix: 标准抽屉滑入动画（HoldEnd 必须显式落回本地值，否则 Left 永久被动画压住）
    bool _openSlideActive;
    double _openSlideTarget;
    int _openSlideGen;

    // ── 标准抽屉开/合 ─────────────────────────────────────────────────

    /// <summary>OpenDrawer 入口：若上一次关闭动画还在跑，先取消，避免迟到的 Hide() 把新打开的窗口藏掉。</summary>
    void CancelCloseFx()
    {
        _closeFxGen++;
        _closingFx = false;
        _openCardsFxPending = false;
        // v113 P0-A: 关闭收合会补间窗 Left；取消时先清动画并落回当前值，避免 HoldEnd 压住重开时的 Left
        try
        {
            double curLeft = Left;
            BeginAnimation(LeftProperty, null);
            Left = curLeft;
        }
        catch (Exception) { }
        if (_grid != null)
        {
            try
            {
                Fx.ResetOpacity(_grid, 1.0);
                Fx.ResetSlide(_grid);
            }
            catch (Exception) { }
        }
    }

    /// <summary>标准抽屉打开：内容自右轻滑 + 淡入，布局完成后首屏卡片错峰入场。</summary>
    void DrawerOpenFx()
    {
        if (_grid == null) return;
        _openCardsFxPending = false;
        if (Fx.ReducedMotion)
        {
            Fx.ResetOpacity(_grid, 1.0);
            Fx.ResetSlide(_grid);
            return;
        }
        // v239（用户 1A）：内容壳淡入 180ms（延迟 30ms）+ 自下上移 10→0 与窗口同步 260ms
        Fx.Fade(_grid, 0, 1, Fx.DrawerOpenFade, Fx.DrawerOpenFadeDelay, null);
        Fx.Slide(_grid, 0, Fx.DrawerContentSlideY, 0, 0, Fx.DrawerOpen, 0, false, null);
        _openCardsFxPending = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate
        {
            if (!_openCardsFxPending || !IsVisible) return;
            _openCardsFxPending = false;
            try
            {
                Fx.StaggerCards(_wrap, 5, 10, Fx.DrawerOpenCard, Fx.DrawerOpenStagger);
                Log.Write("motion open stagger live=" + (_wrap != null ? _wrap.LiveCount : 0));
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
        }));
    }

    /// <summary>标准抽屉关闭（v239，用户 2B）：内容淡出 120ms + 下移 0→6 140ms accel；窗 Left target→target+40 180ms ease-in-out，完成后 Reset + Hide。</summary>
    void StartDrawerCloseFx()
    {
        _openCardsFxPending = false;
        int gen = ++_closeFxGen;
        if (_grid == null || Fx.ReducedMotion)
        {
            _closingFx = false;
            if (_grid != null)
            {
                try { Fx.ResetOpacity(_grid, 1.0); Fx.ResetSlide(_grid); } catch (Exception) { }
            }
            Hide();
            SetRoundCorner(false);
            return;
        }
        _closingFx = true;
        double l0 = Left;                        // 目标位（右缘贴齐时的 Left）
        double l1 = l0 + Fx.DrawerCloseX;        // v239: 与打开对称，向右收合 40 DIP
        bool fired = false;
        Action fin = delegate
        {
            if (fired || gen != _closeFxGen) return;
            fired = true;
            _closingFx = false;
            BeginAnimation(LeftProperty, null);
            Left = l1;
            try
            {
                Fx.ResetOpacity(_grid, 1.0);
                Fx.ResetSlide(_grid);
            }
            catch (Exception) { }
            Log.Write("close fx done left=" + Left);
            Hide();
            SetRoundCorner(false);
        };
        Fx.Fade(_grid, 1, 0, Fx.DrawerCloseFade, 0, null);
        Fx.Slide(_grid, 0, 0, 0, Fx.DrawerCloseSlideY, Fx.DrawerCloseSlide, 0, true, null);
        DoubleAnimation slide = new DoubleAnimation(l0, l1, TimeSpan.FromMilliseconds(Fx.CloseDrawer));
        slide.EasingFunction = Fx.EaseInOut();
        slide.FillBehavior = FillBehavior.HoldEnd;
        slide.Completed += delegate { fin(); };
        BeginAnimation(LeftProperty, slide);
    }

    // ── 页签 / 画布条切换 ─────────────────────────────────────────────
    /// <summary>内容轻交叉淡入 + 上移 6–10 DIP（只动 _scroll 的 Opacity/RenderTransform）。</summary>
    void ContentSwitchFx()
    {
        if (_scroll == null || Fx.ReducedMotion) return;
        // v122 (C1): 容器淡入+上移+错峰统一走 ListRefreshFx；切页改由 Rebuild(RebuildFx.Tab) 播放 TabContentFx
        ListRefreshFx(true);
    }

    // ── 覆盖层 ────────────────────────────────────────────────────────
    /// <summary>Build* 末尾调用：遮罩淡入 + 卡片 0.96→1 + 上移 8 DIP。</summary>
    void OverlayOpenFx(UIElement root)
    {
        if (root == null) return;
        try { Fx.OverlayIn(root); }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

    /// <summary>关闭覆盖层：关闭动画期间 _overlay 保持非空（空白点击被 Host_PreviewDown 忽略），</summary>
    /// <summary>动画完成或代次失效后才清 _overlay 并移除元素（v123 C2）。</summary>
    void RemoveOverlayAnimated(UIElement root)
    {
        if (root == null) return;
        int gen = ++_overlayCloseGen;
        try { root.IsHitTestVisible = false; } catch (Exception) { }
        if (_grid == null || Fx.ReducedMotion)
        {
            try { _grid.Children.Remove(root); } catch (Exception) { }
            if (gen == _overlayCloseGen && _overlay == root) _overlay = null;
            return;
        }
        Fx.OverlayOut(root, Fx.CloseOverlay, delegate
        {
            try { _grid.Children.Remove(root); } catch (Exception) { }
            if (gen == _overlayCloseGen && _overlay == root) _overlay = null;
        });
    }

    // ── 工作台 morph（右缘锚定 + 内容交叉淡入） ─────────────────────
    /// <summary>窗口矩形补间：右缘不动，宽/高/顶从当前值补到目标值；结束后落到精确目标并回调 arrive。</summary>
    void WbMorphTo(double toW, double toH, double toLeft, double toTop, Action arrive)
    {
        if (_wbTweenTimer != null)
        {
            try { _wbTweenTimer.Stop(); } catch (Exception) { }
            _wbTweenTimer = null;
        }
        int gen = ++_wbTweenGen;
        Rect from = new Rect(Left, Top, Width, Height);
        Rect to = new Rect(toLeft, toTop, toW, toH);
        if (Fx.ReducedMotion)
        {
            _wbTweening = false;
            Left = to.X; Top = to.Y; Width = to.Width; Height = to.Height;
            if (arrive != null) arrive();
            return;
        }
        _wbTweening = true;
        Stopwatch sw = Stopwatch.StartNew();
        int dur = Fx.WindowTweenMs;
        DispatcherTimer tm = new DispatcherTimer(DispatcherPriority.Render);
        tm.Interval = TimeSpan.FromMilliseconds(15);
        _wbTweenTimer = tm;
        tm.Tick += delegate
        {
            if (gen != _wbTweenGen)
            {
                tm.Stop();
                return;
            }
            double t = sw.ElapsedMilliseconds / (double)dur;
            if (t >= 1.0)
            {
                tm.Stop();
                if (_wbTweenTimer == tm) _wbTweenTimer = null;
                _wbTweening = false;
                Left = to.X; Top = to.Y; Width = to.Width; Height = to.Height;
                if (arrive != null) arrive();
                return;
            }
            double e = Fx.EaseInOutCubic(t);
            Rect r = Fx.AnchorRight(from, to, e);
            Left = r.X; Top = r.Y; Width = r.Width; Height = r.Height;
        };
        tm.Start();
    }

    /// <summary>立即终止 morph（关闭抽屉 / 重置），还原工作台层到静态终态。</summary>
    void StopWbMorph()
    {
        _wbTweenGen++;
        _wbTweening = false;
        if (_wbTweenTimer != null)
        {
            try { _wbTweenTimer.Stop(); } catch (Exception) { }
            _wbTweenTimer = null;
        }
        if (_wbRoot != null)
        {
            try
            {
                Fx.ResetOpacity(_wbRoot, 1.0);
                Fx.ResetSlide(_wbRoot);
                Fx.ResetScale(_wbRoot);
            }
            catch (Exception) { }
        }
    }

    // ── v111-hotfix: 开抽屉滑入动画的显式收尾 + 窗口矩形刷新 ────────────
    /// <summary>OpenDrawer：窗口 Left 从 from 滑到 target；完成后落回本地值并解除动画保持。</summary>
    void StartOpenSlide(double from, double target)
    {
        _openSlideActive = true;
        _openSlideTarget = target;
        int gen = ++_openSlideGen;
        global::System.Windows.Media.Animation.CubicEase ease = new global::System.Windows.Media.Animation.CubicEase();
        ease.EasingMode = global::System.Windows.Media.Animation.EasingMode.EaseInOut;
        // v239：开·外壳 Window Left target+40→target 260ms 缓入缓出（用户选 1A）
        global::System.Windows.Media.Animation.DoubleAnimation slide = new global::System.Windows.Media.Animation.DoubleAnimation(from, target, TimeSpan.FromMilliseconds(Fx.DrawerOpen));
        slide.EasingFunction = ease;
        slide.Completed += delegate
        {
            if (gen != _openSlideGen) return;
            _openSlideActive = false;
            BeginAnimation(LeftProperty, null);
            Left = target;
            Log.Write("open slide done left=" + Left);
        };
        BeginAnimation(LeftProperty, slide);
    }

    /// <summary>把滑入动画的 Left 立刻落到终态并解除动画保持（进入工作台/关闭时调用）。</summary>
    void SettleOpenSlide()
    {
        if (!_openSlideActive) return;
        _openSlideActive = false;
        _openSlideGen++;
        BeginAnimation(LeftProperty, null);
        Left = _openSlideTarget;
        Log.Write("open slide settled left=" + Left);
    }

    /// <summary>v283: 布局看门狗过渡态守卫——动画期间窗口矩形/可见性本来就不是稳定终态，不能据此判越界重启。</summary>
    internal bool IsLayoutTransitioning()
    {
        return _wbTweening || _openSlideActive || _closingFx;
    }

    /// <summary>读取当前窗口矩形，同时清掉 Left/Top/Width/Height 上的动画保持并写回本地值。</summary>
}
