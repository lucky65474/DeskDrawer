// v204-rebuildctl: 内容重建（搜索范围/排序/分组/画布/空态/滚动恢复/PostRebuild 调度）——从 Part.Cards.cs Rebuild 拆出的 L4 控制器
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

sealed class ContentRebuildController
{
    ICardRebuildHost _h;
    internal ContentRebuildController(ICardRebuildHost h) { _h = h; }
    string _fastKey;
    int _fastDataVer = -1, _fastCanvasVer = -1, _fastTagVer = -1;

    string FastKeyOf()
    {
        SortMode sm = _h.CurrentSort();
        StringBuilder sb = new StringBuilder(192);
        sb.Append(_h.Tab).Append('|').Append(sm.Kind).Append(':').Append(sm.Desc ? 1 : 0)
          .Append('|').Append((int)_h.Filter).Append('|').Append(_h.ViewMode)
          .Append('|').Append(_h.SearchBox == null || _h.SearchBox.Text == null ? "" : _h.SearchBox.Text.Trim())
          .Append('|').Append(_h.SearchScope ?? "all")
          .Append('|').Append(_h.ActiveCanvasFilter() ?? "")
          .Append('|').Append(_h.ScopeNow() ?? "")
          .Append('|').Append(_h.DesktopPath ?? "")
          .Append('|').Append(_h.App.S.ShelfPath ?? "");
        return sb.ToString();
    }

internal void Rebuild()
    {
        Rebuild(RebuildFx.None);
    }

internal void Rebuild(RebuildFx fx)
    {
        CardPanel wrap = _h.WrapArea as CardPanel;
        _h.RebuildFx = fx;
        if (wrap == null) return;
        if (_h.RenamingKey != null || _h.RenameItem != null) { _h.RefreshPending = true; return; }
        _h.HoverDockCancel(true);   // v114-hover-dock: 重建前清悬停位移/缩放
        _h.RebuildCanvasBar();
        _h.HidePreview();
        Stopwatch rbw = Stopwatch.StartNew();
        string fk = FastKeyOf();
        int fdv = TabDataController.DataVersion;
        int fcv = CanvasStore.Version;
        int ftv = Tags.Version;
        if (_fastKey != null && fk == _fastKey && fdv == _fastDataVer && fcv == _fastCanvasVer && ftv == _fastTagVer
            && wrap.Children.Count > 0 && _h.PendingCards == null && _h.LastSig != null)
        {
            _h.UpdateCountText();
            _h.PlayRebuildFx(fx);
            Log.Write("rebuild skip (fast) n=" + _h.ShownCount + " ms=" + rbw.ElapsedMilliseconds);
            return;
        }
        string q = _h.SearchBox == null || _h.SearchBox.Text == null ? "" : _h.SearchBox.Text.Trim();
        bool searching = q.Length > 0;
        int shown = 0;
        int tabTotal = 0;
        List<FileItem> pool = _h.Items;
        if (searching)
        {
            // v126 #4: 搜索范围（全部/应用/文件/收纳）；默认跨应用+文件+收纳
            string sc = _h.SearchScope ?? "all";
            List<FileItem> desk = _h.Items;
            if (_h.Tab == 2)
            {
                try { desk = TabDataController.LoadAllCached(_h.DesktopPath); }
                catch (Exception __ex) { Log.Swallow(__ex); desk = new List<FileItem>(); }
            }
            List<FileItem> shelf = new List<FileItem>();
            try { shelf = TabDataController.LoadShelfDeepCached(_h.App.S.ShelfPath); } catch (Exception __ex) { Log.Swallow(__ex); }
            if (sc == "shelf") pool = shelf;
            else if (sc == "apps" || sc == "files") pool = desk;
            else
            {
                pool = new List<FileItem>(desk);
                pool.AddRange(shelf);
            }
        }
        if (!searching)
        {
            List<FileItem> sorted = new List<FileItem>(pool);
            SortMode sm = _h.CurrentSort();
            sorted.Sort(delegate(FileItem x, FileItem y) { return SortSpec.Compare(x, y, sm); });
            pool = sorted;
        }
        List<FileItem> showed = new List<FileItem>();
        foreach (FileItem it in pool)
        {
            string ov;
            _h.App.S.Overrides.TryGetValue(it.Path, out ov);
            if (searching)
            {
                string sc = _h.SearchScope ?? "all";
                if (sc == "apps")
                {
                    if (ov == "file") continue;
                    if (ov != "app" && !PathUtil.IsAppItem(it)) continue;
                }
                else if (sc == "files")
                {
                    if (ov == "app") continue;
                    if (ov != "file" && PathUtil.IsAppItem(it)) continue;
                }
            }
            if (!searching)
            {
                // v104: 应用页只放应用；文件页只放非应用（手动覆盖优先）
                if (_h.Tab == 0)
                {
                    if (ov == "file") continue;
                    if (ov != "app" && !PathUtil.IsAppItem(it)) continue;
                }
                else if (_h.Tab == 1)
                {
                    if (ov == "app") continue;
                    if (ov != "file" && PathUtil.IsAppItem(it)) continue;
                }
            }
            tabTotal++;
            if (searching && !TabDataController.HitQuery(it, q) && !BarsController.HitSemantic(it, q)) continue;
            if (!_h.PassFilter(it)) continue;
            string __canvasF = searching ? "" : _h.ActiveCanvasFilter();
            if (__canvasF.Length > 0 && !CanvasStore.FilterMatch(__canvasF, CanvasStore.CanvasOf(_h.ScopeNow(), it))) continue;
            showed.Add(it);
        }
        shown = showed.Count;
        _h.ShownCount = shown;
        _h.SemHits = 0;
        if (searching)
        {
            for (int si = 0; si < showed.Count; si++)
                if (!TabDataController.HitQuery(showed[si], q)) _h.SemHits++;
        }
        // v66: 内容签名没变就跳过整表重建（文件监视抖动 / 重复 Refresh 时省下清空+建卡）
        string sig = _h.BuildContentSig(showed);
        if (sig != null && sig == _h.LastSig && wrap.Children.Count > 0 && _h.PendingCards == null)
        {
            _h.UpdateCountText();
            _h.PlayRebuildFx(fx);
            Log.Write("rebuild skip (same content) n=" + showed.Count + " ms=" + rbw.ElapsedMilliseconds);
        Log.Diag("rebuild-skip", "n=" + showed.Count + " ms=" + rbw.ElapsedMilliseconds + " tab=" + _h.Tab + " sig=" + _h.LastSig);
            _fastKey = fk; _fastDataVer = fdv; _fastCanvasVer = fcv; _fastTagVer = ftv;
            return;
        }
        wrap.ClearItems();
        _h.Cards.Clear();
        _h.Badges.Clear();
        _h.ByKey.Clear();
        _h.NameBlocks.Clear();
        _h.InlineEdits.Clear();
        _h.CardImg.Clear();
        foreach (KeyValuePair<string, FrameworkElement> __fxkv in _h.CardFx) SelectionFx.Reset(__fxkv.Value);
        _h.CardFx.Clear();
        foreach (KeyValuePair<string, FrameworkElement> __glkv in _h.SelGlows) SelGlow.Reset(__glkv.Value);
        _h.SelGlows.Clear();
        _h.TagDots.Clear();
        _h.NewDots.Clear();
        _h.LastSig = sig;
        _fastKey = fk; _fastDataVer = fdv; _fastCanvasVer = fcv; _fastTagVer = ftv;
        _h.RebuildGen++;
        int rgen = _h.RebuildGen;
        _h.PendingCards = null;
        // v70: 真虚拟化——只建视口窗口内的卡片，其余滚动时按需生成
        // v232: 文件页与桌面应用页统一按画布分组；没有画布/搜索/画布内筛选时平铺（旧自动归类分组已删除）
        bool canvasMode = (_h.Tab <= 1 && !searching && _h.ActiveCanvasFilter().Length == 0 && CanvasStore.GetFor(_h.ScopeNow()).Count > 0 && showed.Count > 0);
        if (canvasMode)
        {
            List<FileItem> cOrdered;
            List<string> cLabels;
            List<string> cHeaders;
            CanvasStore.SortByCanvas(_h.ScopeNow(), showed, out cOrdered, out cLabels, out cHeaders);
            string scopeNow = _h.ScopeNow();
            wrap.SetGroupedItems(cOrdered, cLabels, _h.MakeCard, _h.MakeCanvasGroupHeader,
                delegate(string id) { return CanvasStore.NameFor(scopeNow, id); });
            StringBuilder cb = new StringBuilder();
            for (int gi = 0; gi < cHeaders.Count; gi++) { if (cb.Length > 0) cb.Append(','); cb.Append(cHeaders[gi]); }
            Log.Write("canvas groups scope=" + _h.ScopeNow() + " n=" + cOrdered.Count + " hdr=" + cHeaders.Count + " list=" + cb);
        }
        else
        {
            wrap.SetItems(showed, _h.MakeCard);
        }
        Log.Write("rebuild n=" + shown + " tab=" + _h.Tab + " view=" + _h.ViewMode);
        // 选中跨页保留：只丢掉「路径已经不存在」的项，不因为换页/换目录/搜索而清空
        if (_h.Sel.Count > 0)
        {
            List<string> gone = new List<string>();
            foreach (string p in _h.Sel)
            {
                if (p.StartsWith("::", StringComparison.Ordinal)) continue;
                bool alive = false;
                try { alive = File.Exists(p) || Directory.Exists(p); }
                catch { alive = false; }
                if (!alive) gone.Add(p);
            }
            if (gone.Count > 0)
            {
                foreach (string p in gone) { _h.SelRemove(p); _h.Known.Remove(p); }
                Log.Write("sel prune gone=" + gone.Count + " left=" + _h.Sel.Count);
            }
            _h.Multi = _h.Sel.Count > 0;
        }
        if (rbw.ElapsedMilliseconds >= 150)
            Log.Write("rebuild n=" + shown + " ms=" + rbw.ElapsedMilliseconds + " tab=" + _h.Tab);
        Log.Diag("rebuild", "n=" + shown + " ms=" + rbw.ElapsedMilliseconds + " tab=" + _h.Tab + " view=" + _h.ViewMode);
        if (!searching) _h.UpdateTabCounts();
        string txt;
        if (q.Length > 0)
            txt = "搜索「" + q + "」· " + SearchChromeController.SearchScopeLabel(_h.SearchScope) + " · " + shown + " 项";
        else
            txt = CanvasBarController.FooterScopeText(_h.Tab, _h.CurrentCanvasName(), shown);   // v131 Shell v2: 页脚 = 当前范围计数（无画布 全部应用/全部文件）
        _h.BaseCount = txt;
        _h.UpdateCountText();
        _h.UpdateFooterScopeDot();
        if (_h.ViewLink != null)
        {
            _h.ViewLink.ToolTip = "视图与排序（当前：" + _h.ViewLabel() + " · " + SortSpec.Label(_h.CurrentSort()) + "）";
            if (_h.ViewBtnTxt != null) _h.ViewBtnTxt.Text = _h.ViewBtnLabel();
        if (_h.ViewGlyph != null) _h.ViewGlyph.Text = _h.ViewGlyphCode();
        }
        if (_h.SortBtnTxt != null) _h.SortBtnTxt.Text = SortSpec.ShortLabel(_h.CurrentSort());
        _h.EmptySlot.Visibility = shown == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (q.Length > 0) _h.EmptySlot.Text = "没有匹配的结果";
        else if (_h.Filter != FilterKind.All) _h.EmptySlot.Text = "当前筛选没有结果";
        else if (_h.Tab == 0) _h.EmptySlot.Text = "桌面上没有图标";
        else if (_h.Tab == 1) _h.EmptySlot.Text = "文件都收进收纳夹了，桌面很干净";
        else _h.EmptySlot.Text = "把文件拖到这里；或到「文件」页点「全部收纳」";
        if (shown == 0 && !Fx.ReducedMotion)
        {
            Fx.Fade(_h.EmptySlot, 0.0, 1.0, Fx.NoResultFadeMs, 0, null);
            Fx.Slide(_h.EmptySlot, 0, Fx.NoResultSlideDy, 0, 0, Fx.NoResultFadeMs, 0, false, null);
        }
        if (_h.MoveAll != null) _h.MoveAll.Visibility = (_h.Tab == 1 && _h.Sel.Count == 0) ? Visibility.Visible : Visibility.Collapsed;   // v74c 底栏已不再常驻
        _h.UpdateHint();
        _h.RebuildShelfBar();
        _h.UpdateShelfTitle();
        _h.UpdateMultiVisual();
        _h.ApplyGameVisual();
        if (_h.FilterBar != null) _h.FilterBar.Visibility = _h.Tab == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (_h.ShelfRow != null) _h.ShelfRow.Visibility = _h.Tab == 0 ? Visibility.Collapsed : Visibility.Visible;
        // v84c: 先在首帧前把滚动落到记忆位置（否则会先画顶部、下一帧再跳）
        _h.RestoreScrollNow();
        _h.UpdateOverlayScroll();   // v131: 覆盖式滚动条滑块按新内容同步
        // v70: 虚拟化后「滚到某项 / 进入改名」要等本帧布局结束（卡片那时才生成）
        _h.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate { _h.PostRebuild(rgen); }));
    }
}
