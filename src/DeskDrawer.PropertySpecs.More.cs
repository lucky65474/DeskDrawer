using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// v249-proptests: bug-derived properties (ledger: drawer\docs\quality\bug-tests.json).
static partial class PropTest
{
    internal static string CanvasTestDir;

    static string FreshCanvas(string tag)
    {
        string root = CanvasTestDir;
        if (string.IsNullOrEmpty(root))
        {
            try { root = System.IO.Path.GetTempPath(); } catch (Exception) { root = ""; }
        }
        if (string.IsNullOrEmpty(root)) root = AppDomain.CurrentDomain.BaseDirectory;
        string dir = System.IO.Path.Combine(root, "v249-" + tag);
        try
        {
            if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir, true);
            System.IO.Directory.CreateDirectory(dir);
        }
        catch (Exception)
        {
            dir = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "v249-" + tag);
            if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir, true);
            System.IO.Directory.CreateDirectory(dir);
        }
        CanvasStore.UseDirForTest(dir);
        CanvasStore.EnsureBuiltins();
        return dir;
    }

    static Color RgbColor(int rgb)
    {
        return Color.FromRgb((byte)((rgb >> 16) & 255), (byte)((rgb >> 8) & 255), (byte)(rgb & 255));
    }

    static void RegisterMorePropsCore()
    {
        // ---- B-0415: leave-delay thresholds ----
        Add<PropPair<int, int>>("P-LEAVE-001", "leave delay thresholds and floor (B-0415)", Pair(Int(0, 400), Int(0, 1)), delegate(PropPair<int, int> p)
        {
            int dist = p.First;
            bool hovered = p.Second == 1;
            int d0 = AutoCollapseController.LeaveDelayMs(dist, 60, 220, 1200, 700, 260, true);
            int d1 = AutoCollapseController.LeaveDelayMs(dist, 60, 220, 1200, 700, 260, false);
            int dh = AutoCollapseController.LeaveDelayMs(dist, 60, 220, 1200, 700, 260, hovered);
            int expectH = hovered ? d0 : Math.Max(d0, 1500);
            if (dh != expectH) throw new Exception("hover flag mismatch got=" + dh + " expect=" + expectH);
            if (dist <= 60 && d0 != 1200) throw new Exception("dist<=edge expected 1200 got " + d0);
            if (dist >= 220 && d0 != 260) throw new Exception("dist>=far expected 260 got " + d0);
            if (dist > 60 && dist < 220 && d0 != 700) throw new Exception("mid expected 700 got " + d0);
            if (d1 < d0) throw new Exception("never-hovered delay below hovered: " + d1 + " < " + d0);
            if (!hovered && d1 < 1500) throw new Exception("never-hovered delay expected >=1500 got " + d1);
        });

        // ---- B-0316: per-tab view memory and clamp ----
        Add<PropPair<int, int>>("P-VIEW-001", "per-tab view memory and clamp (B-0316)", Pair(Int(0, 2), Int(-3, 5)), delegate(PropPair<int, int> p)
        {
            Settings s = new Settings();
            int tab = p.First;
            int[] before = new int[] { s.ViewForTab(0), s.ViewForTab(1), s.ViewForTab(2) };
            int mode = p.Second;
            int expect = (mode < 0 || mode > 3) ? 0 : mode;
            s.SetViewForTab(tab, mode);
            if (s.ViewForTab(tab) != expect) throw new Exception("clamp failed tab=" + tab + " mode=" + mode + " got=" + s.ViewForTab(tab));
            for (int t = 0; t < 3; t++)
            {
                if (t == tab) continue;
                if (s.ViewForTab(t) != before[t]) throw new Exception("tab " + tab + " leaked into tab " + t);
            }
        });

        // ---- workbench layout / key plan ----
        Add<PropPair<int, int>>("P-WB-001", "workbench layout metrics and tiles fit", Pair(Int(0, 2200), Int(0, 1)), delegate(PropPair<int, int> p)
        {
            int width = p.First;
            bool strip = p.Second == 1;
            WbMetrics m = WbLayout.Compute(width, strip);
            WbMetrics m2 = WbLayout.Compute(width, strip);
            if (m.Mode != m2.Mode || m.Sig != m2.Sig || m.AppTileW != m2.AppTileW || m.AppCols != m2.AppCols) throw new Exception("Compute not deterministic");
            if (width > 0 && width < WbLayout.ThreeColMin)
            {
                if (!m.TooNarrow || m.AppCols != 0 || m.FileCols != 0 || m.ShelfCols != 0) throw new Exception("TooNarrow metrics wrong width=" + width);
                if (WbLayout.TilesFit(m)) throw new Exception("TooNarrow tilesFit must be false");
                return;
            }
            if (width <= 0)
            {
                if (m.TooNarrow || m.AppCols != 0) throw new Exception("zero width must be empty narrow");
                return;
            }
            if (m.AppCols < 1 || m.FileCols < 1 || m.ShelfCols < 1) throw new Exception("cols < 1");
            if (width >= WbLayout.WideExactMin && m.Mode != "wide") throw new Exception("expected wide at " + width + " got " + m.Mode);
            if (width > WbLayout.ThreeColMin && width < WbLayout.WideExactMin && m.Mode != "compact") throw new Exception("expected compact at " + width + " got " + m.Mode);
            if (!WbLayout.TilesFit(m)) throw new Exception("tiles should fit at " + width);
            if (m.AppTileW < 24 || m.FileTileW < 24 || m.ShelfTileW < 24) throw new Exception("tile below 24");
        });

        Add<PropPair<int, PropPair<int, int>>>("P-WB-002", "workbench key plan priority table", Pair(Int(0, 21), Pair(Int(0, 15), Int(0, 1))), delegate(PropPair<int, PropPair<int, int>> p)
        {
            Key k = Keys[p.First % Keys.Length];
            ModifierKeys mods = (ModifierKeys)(p.Second.First & 15);
            bool searchFocused = p.Second.Second == 1;
            string got = WbLayout.WbKeyPlan(k, mods, searchFocused);
            bool ctrl = (mods & ModifierKeys.Control) != 0;
            bool alt = (mods & ModifierKeys.Alt) != 0;
            string expect;
            if (k == Key.Escape) expect = "close";
            else if (searchFocused)
            {
                if (ctrl && (k == Key.Z || k == Key.A || k == Key.C || k == Key.X || k == Key.V)) expect = "pass";
                else if (ctrl || k == Key.F1) expect = "swallow";
                else expect = "pass";
            }
            else
            {
                if (k == Key.Z && mods == ModifierKeys.Control) expect = "undo";
                else if (k == Key.A && mods == ModifierKeys.Control) expect = "all";
                else if (k == Key.C && mods == ModifierKeys.Control) expect = "copy";
                else if (k == Key.X && mods == ModifierKeys.Control) expect = "cut";
                else if (k == Key.V && mods == ModifierKeys.Control) expect = "paste";
                else if (k == Key.F2 && mods == ModifierKeys.None) expect = "rename";
                else if (k == Key.Delete && mods == ModifierKeys.None) expect = "delete";
                else if (alt) expect = "pass";
                else if (ctrl) expect = "swallow";
                else if (k == Key.Enter) expect = "open";
                else if (k == Key.OemQuestion || k == Key.Divide) expect = "search";
                else if (k == Key.F1 || k == Key.F2 || k == Key.F12) expect = "swallow";
                else expect = "type";
            }
            if (!string.Equals(got, expect, StringComparison.Ordinal)) throw new Exception("plan key=" + k + " mods=" + mods + " sf=" + searchFocused + " got=" + got + " expect=" + expect);
        });

        Add<PropPair<int, int>>("P-WB-003", "workbench drop allowed truth table", Pair(Int(0, 1), Int(0, 1)), delegate(PropPair<int, int> p)
        {
            bool wb = p.First == 1;
            bool shelf = p.Second == 1;
            if (WbLayout.WbDropAllowed(wb, shelf) != (!wb || shelf)) throw new Exception("WbDropAllowed wrong");
        });

        // ---- B-0169: external drop effect negotiation (pure cores) ----
        Add<PropPair<int, int>>("P-DROP-001", "PickDropEffectCore respects AllowedEffects and Ctrl (B-0169)", Pair(Int(0, 1), Int(0, 7)), delegate(PropPair<int, int> p)
        {
            bool ctrl = p.First == 1;
            DragDropEffects allowed = (DragDropEffects)p.Second;
            DragDropEffects got = DropController.PickDropEffectCore(ctrl, allowed);
            if (ctrl && (allowed & DragDropEffects.Copy) != DragDropEffects.None)
            {
                if (got != DragDropEffects.Copy) throw new Exception("ctrl copy expected");
            }
            else
            {
                DragDropEffects want = allowed & (DragDropEffects.Move | DragDropEffects.Copy);
                if (want == DragDropEffects.None) want = DragDropEffects.Copy;
                if (got != want) throw new Exception("allowed=" + allowed + " ctrl=" + ctrl + " got=" + got + " want=" + want);
            }
        });

        Add<PropPair<int, int>>("P-DROP-002", "WantMoveCore Ctrl means copy (B-0169)", Pair(Int(0, 1), Int(0, 7)), delegate(PropPair<int, int> p)
        {
            bool ctrl = p.First == 1;
            DragDropEffects allowed = (DragDropEffects)p.Second;
            bool got = DragController.WantMoveCore(ctrl, allowed);
            bool expect = !ctrl && (allowed & DragDropEffects.Move) != DragDropEffects.None;
            if (got != expect) throw new Exception("WantMoveCore wrong ctrl=" + ctrl + " allowed=" + allowed);
        });

        Add<int>("P-DROP-003", "RouteExternal decision table", Int(0, 63), delegate(int n)
        {
            int tc = n % 4;
            bool ctrl = ((n >> 2) & 1) == 1;
            bool allowMove = ((n >> 3) & 1) == 1;
            bool allowCopy = ((n >> 4) & 1) == 1;
            bool hasDir = ((n >> 5) & 1) == 1;
            WbDropTarget t = null;
            if (tc == 1) { t = new WbDropTarget(); t.Kind = "shelf"; t.Dir = hasDir ? @"C:\probe\box" : ""; t.Label = "box"; }
            else if (tc == 2) { t = new WbDropTarget(); t.Kind = "canvas"; t.Scope = CanvasStore.ScopeApp; t.CanvasId = ""; t.Dir = ""; t.Label = "canvas"; }
            else if (tc == 3) { t = new WbDropTarget(); t.Kind = "blank"; t.Dir = ""; t.Label = ""; }
            WbDropDecision d = WorkbenchDropRouter.RouteExternal(t, ctrl, allowMove, allowCopy);
            bool expectOk;
            if (t == null || t.Kind != "shelf") expectOk = false;
            else if (!hasDir) expectOk = false;
            else if (ctrl && !allowCopy) expectOk = false;
            else if (!ctrl && !allowMove && !allowCopy) expectOk = false;
            else expectOk = true;
            if (d.Accept != expectOk) throw new Exception("RouteExternal accept mismatch n=" + n);
            if (expectOk)
            {
                bool copy = ctrl || !allowMove;
                string want = copy ? WorkbenchDropRouter.ActCopy : WorkbenchDropRouter.ActMove;
                if (d.Action != want) throw new Exception("RouteExternal action mismatch n=" + n + " got=" + d.Action + " want=" + want);
                if (d.Dir != t.Dir) throw new Exception("RouteExternal dir lost");
            }
            else if (d.Action != WorkbenchDropRouter.ActReject) throw new Exception("reject action wrong n=" + n);
        });

        Add<int>("P-DROP-004", "RouteInternal reject invariants", Int(0, 15), delegate(int n)
        {
            int tc = n % 4;
            bool withItem = ((n >> 2) & 1) == 1;
            WbDropTarget t = null;
            if (tc == 1) { t = new WbDropTarget(); t.Kind = "blank"; t.Scope = ""; t.CanvasId = ""; t.Dir = ""; t.Label = ""; }
            else if (tc == 2) { t = new WbDropTarget(); t.Kind = "shelf"; t.Dir = ""; t.Label = ""; }
            else if (tc == 3) { t = new WbDropTarget(); t.Kind = "canvas"; t.Scope = "app"; t.CanvasId = ""; t.Dir = ""; t.Label = ""; }
            List<FileItem> items = new List<FileItem>();
            if (withItem) items.Add(new FileItem(@"C:\probe\f.txt", false));
            WbDropDecision d = WorkbenchDropRouter.RouteInternal(items, t, false, @"C:\probe\shelf");
            bool mustReject = (t == null || t.Kind == "blank" || items.Count == 0 || (t.Kind == "shelf" && string.IsNullOrEmpty(t.Dir)));
            if (mustReject && d.Accept) throw new Exception("RouteInternal accepted bad input tc=" + tc);
            if (mustReject && d.Action != WorkbenchDropRouter.ActReject) throw new Exception("RouteInternal action not reject tc=" + tc);
        });

        // ---- B-0112..B-0115: restore hidden kids exactly once after drag ----
        Add<int>("P-DRAG-001", "RestoreHiddenVisibility restores all and clears list (B-0112..B-0115)", Int(0, 12), delegate(int n)
        {
            List<UIElement> kids = new List<UIElement>();
            Border[] all = new Border[n];
            for (int i = 0; i < n; i++)
            {
                Border b = new Border();
                b.Visibility = Visibility.Collapsed;
                all[i] = b;
                kids.Add(b);
            }
            DragController.RestoreHiddenVisibility(kids);
            if (kids.Count != 0) throw new Exception("hidden list not cleared");
            for (int i = 0; i < n; i++)
                if (all[i].Visibility != Visibility.Visible) throw new Exception("hidden kid not restored at " + i);
            DragController.RestoreHiddenVisibility(null);
        });

        // ---- B-0166: box selection hysteresis thresholds ----
        Add<PropPair<int, int>>("P-BOX-001", "box selection enter/stay thresholds (B-0166)", Pair(Int(-20, 140), Int(0, 1)), delegate(PropPair<int, int> p)
        {
            double ratio = p.First / 100.0;
            bool wasIn = p.Second == 1;
            bool enter = BoxSelectionController.BoxEnter(ratio);
            if (enter != (ratio >= 0.30)) throw new Exception("BoxEnter threshold wrong at " + ratio);
            bool stay = BoxSelectionController.BoxStay(ratio, wasIn);
            bool expect = wasIn ? ratio >= 0.15 : ratio >= 0.30;
            if (stay != expect) throw new Exception("BoxStay hysteresis wrong at " + ratio + " wasIn=" + wasIn);
            if (wasIn && stay && !enter && ratio < 0.15) throw new Exception("hysteresis inverted");
        });

        // ---- B-0321/B-0324/B-0326/B-0330: scroll save/restore guards ----
        Add<PropPair<int, int>>("P-SCROLL-001", "scroll offset clamp is bounded and idempotent (B-0321/B-0324)", Pair(Int(-50, 500), Int(-5, 500)), delegate(PropPair<int, int> p)
        {
            double v = p.First;
            double max = p.Second;
            double got = ScrollStateController.ClampScrollOffset(v, max);
            if (got < 0) throw new Exception("clamp below 0: " + got);
            if (max > 0.5 && got > max + 1e-9) throw new Exception("clamp above max: " + got + " max=" + max);
            if (Math.Abs(ScrollStateController.ClampScrollOffset(got, max) - got) > 1e-9) throw new Exception("clamp not idempotent");
            if (v < 0 && got != 0) throw new Exception("negative not clamped to 0");
        });

        Add<PropPair<int, int>>("P-SCROLL-002", "scroll save gate with tick wraparound (B-0326/B-0330)", Pair(Int(0, 1), Int(-50, 50)), delegate(PropPair<int, int> p)
        {
            bool pending = p.First == 1;
            int delta = p.Second;
            int[] ticks = new int[] { 0, 123456, 2147483640, -2147483640, -1 };
            for (int i = 0; i < ticks.Length; i++)
            {
                int now = ticks[i];
                int block = unchecked(now + delta);
                bool got = ScrollStateController.ShouldDeferScrollSave(pending, block, now);
                if (pending && !got) throw new Exception("pending restore must defer save");
                if (!pending && got != (unchecked(block - now) > 0)) throw new Exception("tick gate mismatch delta=" + delta + " now=" + now);
            }
        });

        Add<PropPair<int, int>>("P-SCROLL-003", "Settings.SetScrollFor clamps and roundtrips (B-0330)", Pair(Int(-2, 8), Int(-100, 300)), delegate(PropPair<int, int> p)
        {
            Settings s = new Settings();
            string key = "v249-key-" + p.First;
            double v = p.Second;
            s.SetScrollFor(key, v);
            double want = v < 0 ? 0 : v;
            double got = s.ScrollFor(key);
            if (got != want) throw new Exception("scroll roundtrip failed want=" + want + " got=" + got);
            s.SetScrollFor("", 50);
        });

        // ---- B-0089: circle-check toggle semantics ----
        Add<List<PropPair<int, int>>>("P-SEL-001", "selection toggle flips membership and tab map (B-0089)", List(Pair(Int(0, 5), Int(0, 2)), 8), delegate(List<PropPair<int, int>> ops)
        {
            HashSet<string> set = new HashSet<string>(StringComparer.Ordinal);
            Dictionary<string, int> tabMap = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < ops.Count; i++)
            {
                string key = "k" + ops[i].First;
                int tab = ops[i].Second;
                bool was = set.Contains(key);
                bool now = SelectionController.ApplyToggle(set, tabMap, key, tab);
                if (now == was) throw new Exception("toggle did not flip " + key);
                if (set.Contains(key) != now) throw new Exception("set membership mismatch");
                if (now)
                {
                    int t;
                    if (!tabMap.TryGetValue(key, out t) || t != tab) throw new Exception("tab map not updated");
                }
                else if (tabMap.ContainsKey(key)) throw new Exception("tab map kept removed key");
            }
            if (set.Count != tabMap.Count) throw new Exception("set/tabMap count mismatch");
            if (SelectionController.ApplyToggle(set, tabMap, "", 0)) throw new Exception("empty key toggled");
        });

        // ---- B-0436: builtin canvases (auto classification, sentinel, toggle) ----
        Add<PropPair<int, int>>("P-CANVAS-001", "builtin canvas auto classification by extension (B-0436)", Pair(Int(0, 11), Int(0, 1)), delegate(PropPair<int, int> p)
        {
            string dir = FreshCanvas("c1");
            string[] exts = { ".jpg", ".png", ".docx", ".pdf", ".txt", ".mp4", ".mkv", ".mp3", ".wav", ".zip", ".exe", ".xyz" };
            string[] want = { "bi_photo", "bi_photo", "bi_doc", "bi_doc", "bi_doc", "bi_media", "bi_media", "bi_media", "bi_media", "bi_archive", "", "" };
            int i = p.First % exts.Length;
            string path = System.IO.Path.Combine(dir, "sample_" + i + "_" + p.Second + exts[i]);
            System.IO.File.WriteAllText(path, "x");
            FileItem it = new FileItem(path, false);
            string got = CanvasStore.CanvasOf(CanvasStore.ScopeFile, it);
            if (got != want[i]) throw new Exception("ext " + exts[i] + " expected " + want[i] + " got " + got);
            if (CanvasStore.CanvasOf(CanvasStore.ScopeApp, it) != "") throw new Exception("app scope must not auto-group files");
        });

        Add<int>("P-CANVAS-002", "manual ungroup sentinel survives auto regroup (B-0436)", Int(0, 3), delegate(int k)
        {
            string dir = FreshCanvas("c2");
            string path = System.IO.Path.Combine(dir, "sentinel_" + k + ".jpg");
            System.IO.File.WriteAllText(path, "x");
            FileItem it = new FileItem(path, false);
            string auto = CanvasStore.CanvasOf(CanvasStore.ScopeFile, it);
            if (auto != CanvasStore.BuiltinPhoto) throw new Exception("auto expected bi_photo got " + auto);
            if (!CanvasStore.AssignKey(CanvasStore.ScopeFile, it.Key, "")) throw new Exception("first ungroup assign should change");
            if (CanvasStore.CanvasOf(CanvasStore.ScopeFile, it) != "") throw new Exception("ungroup sentinel did not hold");
            if (CanvasStore.AssignKey(CanvasStore.ScopeFile, it.Key, "")) throw new Exception("second ungroup assign must be no-op");
            if (!CanvasStore.AssignKey(CanvasStore.ScopeFile, it.Key, CanvasStore.BuiltinDoc)) throw new Exception("manual reassign failed");
            if (CanvasStore.CanvasOf(CanvasStore.ScopeFile, it) != CanvasStore.BuiltinDoc) throw new Exception("manual assignment lost");
        });

        Add<int>("P-CANVAS-003", "builtin toggle keeps definition and state consistent (B-0436)", Int(0, 3), delegate(int k)
        {
            FreshCanvas("c3");
            string[] ids = { CanvasStore.BuiltinPhoto, CanvasStore.BuiltinDoc, CanvasStore.BuiltinMedia, CanvasStore.BuiltinArchive };
            string id = ids[k % ids.Length];
            if (!CanvasStore.IsBuiltinEnabled(id)) throw new Exception("default builtin should be enabled id=" + id);
            if (!CanvasStore.SetBuiltinEnabled(id, false)) throw new Exception("disable should report change");
            if (CanvasStore.IsBuiltinEnabled(id)) throw new Exception("disabled builtin still enabled");
            if (CanvasStore.Find(CanvasStore.ScopeFile, id) != null) throw new Exception("disabled builtin definition remains");
            if (!CanvasStore.SetBuiltinEnabled(id, true)) throw new Exception("enable should report change");
            if (!CanvasStore.IsBuiltinEnabled(id)) throw new Exception("enabled builtin missing");
            if (CanvasStore.Find(CanvasStore.ScopeFile, id) == null) throw new Exception("enabled builtin definition missing");
        });

        // ---- classify rules ----
        Add<PropPair<int, int>>("P-CLASS-001", "classify by extension and keyword override (B-0436 rules)", Pair(Int(0, 11), Int(0, 1)), delegate(PropPair<int, int> p)
        {
            string[] names = { "a.jpg", "a.png", "a.doc", "a.docx", "a.pdf", "a.txt", "a.md", "a.mp4", "a.mkv", "a.mp3", "a.zip", "a.exe" };
            string[] want = { "图片", "图片", "学习", "学习", "学习", "学习", "学习", "课程视频", "课程视频", "音频", "工具", "工具" };
            Settings s = new Settings();
            string reason;
            int i = p.First % names.Length;
            string got = ClassifyRules.ClassifyName(names[i], s, out reason);
            if (got != want[i]) throw new Exception("classify " + names[i] + " got " + got + " want " + want[i] + " reason=" + reason);
            ClassifyRules.SetKeywords(s, "证书", "zzcustom");
            string custom = ClassifyRules.ClassifyName("zzcustom_" + p.Second + ".txt", s, out reason);
            if (custom != "证书") throw new Exception("custom keyword 证书 not applied got=" + custom + " reason=" + reason);
            ClassifyRules.SetKeywords(s, "证书", "");
            string reset = ClassifyRules.ClassifyName("zzcustom_" + p.Second + ".txt", s, out reason);
            if (reset != "学习") throw new Exception("keyword reset failed got=" + reset + " reason=" + reason);
        });

        // ---- shortcuts ----
        Add<PropPair<int, PropPair<int, int>>>("P-KEY-002", "shortcut normalization canonical or rejected", Pair(Int(0, 8), Pair(Int(0, 21), Int(0, 15))), delegate(PropPair<int, PropPair<int, int>> p)
        {
            KeyMap.ShortcutDef d = KeyMap.All[p.First % KeyMap.All.Count];
            Key k = Keys[p.Second.First % Keys.Length];
            ModifierKeys m = (ModifierKeys)(p.Second.Second & 15);
            string binding = KeyMap.Format(k, m);
            string norm, err;
            bool ok = KeyMap.TryNormalizeBinding(d.Id, binding, out norm, out err);
            if (!ok)
            {
                if (string.IsNullOrEmpty(err)) throw new Exception("rejected without error: " + d.Id + " " + binding);
                return;
            }
            if (string.IsNullOrEmpty(norm)) throw new Exception("normalized empty");
            Key k2;
            ModifierKeys m2;
            if (!KeyMap.TryParse(norm, out k2, out m2)) throw new Exception("normalized does not parse: " + norm);
            if (KeyMap.Format(k2, m2) != norm) throw new Exception("normalized not canonical: " + norm);
            if (!KeyMap.Matches(k2, m2, binding)) throw new Exception("matches failed binding=" + binding + " norm=" + norm);
            if (k == Key.Escape || k == Key.Enter) throw new Exception("reserved key accepted: " + k);
        });

        Add<PropPair<int, PropPair<int, int>>>("P-KEY-003", "shortcut conflicts match the default table", Pair(Int(0, 8), Pair(Int(0, 21), Int(0, 15))), delegate(PropPair<int, PropPair<int, int>> p)
        {
            KeyMap.ShortcutDef d = KeyMap.All[p.First % KeyMap.All.Count];
            Key k = Keys[p.Second.First % Keys.Length];
            ModifierKeys m = (ModifierKeys)(p.Second.Second & 15);
            string binding = KeyMap.Format(k, m);
            KeyMap.ShortcutDef a;
            bool c = KeyMap.Conflicts(d.Id, binding, null, out a);
            // 期望值：binding 恰好等于某条「别的」快捷键默认值时冲突（Conflicts 不校验 id 规则）
            bool expect = false;
            KeyMap.ShortcutDef first = null;
            for (int i = 0; i < KeyMap.All.Count; i++)
            {
                KeyMap.ShortcutDef e = KeyMap.All[i];
                if (e.Id == d.Id) continue;
                Key k2;
                ModifierKeys m2;
                if (KeyMap.TryParse(e.Default, out k2, out m2) && k2 == k && m2 == m)
                {
                    if (first == null) first = e;
                    expect = true;
                }
            }
            if (c != expect) throw new Exception("conflict mismatch id=" + d.Id + " binding=" + binding + " got=" + c + " expect=" + expect);
            if (c)
            {
                if (a == null) throw new Exception("conflict without other");
                if (a.Id == d.Id) throw new Exception("conflict with self");
                Key k3;
                ModifierKeys m3;
                if (!KeyMap.TryParse(a.Default, out k3, out m3) || k3 != k || m3 != m) throw new Exception("conflict other default mismatch");
                if (first != null && a.Id != first.Id) throw new Exception("conflict picks non-first other");
            }
            if (binding == d.Default && c) throw new Exception("own default must not conflict: " + d.Id);
            // 每条别的快捷键默认值都必须被检出
            for (int i = 0; i < KeyMap.All.Count; i++)
            {
                KeyMap.ShortcutDef o = KeyMap.All[i];
                if (o.Id == d.Id) continue;
                KeyMap.ShortcutDef b;
                if (!KeyMap.Conflicts(d.Id, o.Default, null, out b) || b == null || b.Id != o.Id)
                    throw new Exception("default not detected: " + d.Id + " vs " + o.Id);
            }
        });

        Add<int>("P-KEY-004", "default shortcuts normalize and do not conflict", Int(0, 8), delegate(int n)
        {
            KeyMap.ShortcutDef d = KeyMap.All[n % KeyMap.All.Count];
            string norm, err;
            if (!KeyMap.TryNormalizeBinding(d.Id, d.Default, out norm, out err)) throw new Exception("default rejected: " + d.Id + " " + err);
            if (norm != d.Default) throw new Exception("default not canonical: " + d.Id + " " + norm);
            KeyMap.ShortcutDef other;
            if (KeyMap.Conflicts(d.Id, d.Default, null, out other)) throw new Exception("default conflicts: " + d.Id + " with " + (other == null ? "?" : other.Id));
        });

        // ---- workbench collapsed pack roundtrip ----
        Add<List<PropPair<int, int>>>("P-PACK-001", "PackCollapsed roundtrip dedupes and drops empty", List(Pair(Int(0, 6), Int(0, 5)), 6), delegate(List<PropPair<int, int>> ops)
        {
            string[] pool = { "", "a", "b", "a", "b", "中文 x" };
            List<string> keys = new List<string>();
            List<string> expect = new List<string>();
            for (int i = 0; i < ops.Count; i++)
            {
                string k = pool[ops[i].First % pool.Length];
                keys.Add(k);
                if (!string.IsNullOrEmpty(k) && !expect.Contains(k)) expect.Add(k);
            }
            string packed = WorkbenchContentController.PackCollapsed(keys);
            List<string> got = WorkbenchContentController.UnpackCollapsed(packed);
            if (got.Count != expect.Count) throw new Exception("pack roundtrip count " + got.Count + " != " + expect.Count);
            for (int i = 0; i < expect.Count; i++)
                if (got[i] != expect[i]) throw new Exception("pack roundtrip mismatch at " + i + ": " + got[i] + " != " + expect[i]);
        });

        // ---- hover row metrics ----
        Add<PropPair<int, PropPair<int, int>>>("P-HOVER-001", "row hover metrics monotonic and anchored", Pair(Int(0, 1), Pair(Int(0, 3), Int(0, 100))), delegate(PropPair<int, PropPair<int, int>> p)
        {
            bool twoLine = p.First == 1;
            int hs = p.Second.First;
            double t = p.Second.Second / 100.0;
            double w0 = HoverDockController.RowWidthOf(0);
            double w1 = HoverDockController.RowWidthOf(1);
            double w2 = HoverDockController.RowWidthOf(2);
            double w3 = HoverDockController.RowWidthOf(3);
            if (Math.Abs(w0 - 380.0) > 1e-9 || Math.Abs(w1 - 380.0) > 1e-9 || Math.Abs(w2 - 380.0) > 1e-9 || !(w3 > 380.0)) throw new Exception("RowWidthOf anchors wrong");
            double h0 = HoverDockController.RowHeightOf(twoLine, 0);
            double h2 = HoverDockController.RowHeightOf(twoLine, 2);
            double h3 = HoverDockController.RowHeightOf(twoLine, 3);
            if (Math.Abs(h0 - (twoLine ? 66.0 : 44.0)) > 1e-9 || Math.Abs(h2 - h0) > 1e-9 || Math.Abs((h3 - h0) - (twoLine ? 14.0 : 12.0)) > 1e-9) throw new Exception("RowHeightOf anchors wrong");
            double w = HoverDockController.RowWidthOf(hs);
            double mid = HoverDockController.RowWidthAt(hs, t);
            if (mid < 380.0 - 1e-9 || mid > w * 1.05 + 1e-9) throw new Exception("RowWidthAt out of bounds hs=" + hs + " t=" + t + " mid=" + mid);
            if (Math.Abs(HoverDockController.RowWidthAt(hs, 0.0) - 380.0) > 1e-9) throw new Exception("RowWidthAt start not base");
            if (Math.Abs(HoverDockController.RowWidthAt(hs, 1.0) - w) > 1e-9) throw new Exception("RowWidthAt end not target");
            if (Math.Abs(HoverDockController.RowIconSizeAt(hs, 1.0) - HoverDockController.RowIconSizeOf(hs)) > 1e-9) throw new Exception("RowIconSizeAt end not target");
            if (hs <= 2 && Math.Abs(mid - 380.0) > 1e-9) throw new Exception("hoverScale<=2 must stay 380");
            if (hs == 3 && !(mid >= 380.0 - 1e-9 && mid <= w + 1e-9)) throw new Exception("hoverScale=3 mid out of range");
            double e = HoverDockController.EaseInOut(t);
            double er = HoverDockController.EaseInOut(1.0 - t);
            if (Math.Abs(e + er - 1.0) > 1e-9) throw new Exception("EaseInOut not symmetric");
            if (e < -1e-9 || e > 1.0 + 1e-9) throw new Exception("EaseInOut out of range");
            double o = HoverDockController.EaseOut(t);
            if (o < -1e-9 || o > 1.0 + 1e-9) throw new Exception("EaseOut out of range");
        });

        // ---- responsive chips ----
        Add<PropPair<int, int>>("P-RESP-001", "chip label split and compact threshold", Pair(Int(0, 6), Int(0, 3)), delegate(PropPair<int, int> p)
        {
            string[] labels = new string[] { "", "   ", "学习", "文档与资料", "我的资料夹", "  padded  ", "x" };
            string raw = labels[p.First % labels.Length];
            string badge, rest;
            RespChip.SplitLabel(raw, out badge, out rest);
            string trim = raw.Trim();
            if (trim.Length == 0)
            {
                if (badge != "·" || rest != "") throw new Exception("empty label split wrong");
            }
            else
            {
                if (badge.Length == 0) throw new Exception("badge empty");
                if (badge + rest != trim) throw new Exception("badge+rest != trimmed");
            }
            double avail = p.Second;
            double full = 20.0;
            bool compact = RespChip.NeedsCompact(full, avail);
            if (avail <= 1 && compact) throw new Exception("available<=1 must not compact");
            if (compact && !RespChip.NeedsCompact(full + 1.0, avail)) throw new Exception("compact not monotonic in full width");
            if (!compact && RespChip.NeedsCompact(full - 1.0, avail)) throw new Exception("compact not monotonic down");
        });

        Add<PropPair<int, PropPair<int, int>>>("P-RESP-002", "horizontal wheel target clamps and steps", Pair(Int(0, 200), Pair(Int(0, 200), Int(-2, 2))), delegate(PropPair<int, PropPair<int, int>> p)
        {
            double cur = p.First;
            double max = p.Second.First;
            int delta = p.Second.Second * 120;
            double got = RespChip.WheelHorizontalTarget(cur, max, delta);
            if (max <= 0 || delta == 0)
            {
                if (got != cur) throw new Exception("wheel must be no-op when max<=0 or delta==0");
            }
            else
            {
                double want = cur - (delta / 120.0) * 60.0;
                if (want < 0) want = 0;
                if (want > max) want = max;
                if (Math.Abs(got - want) > 1e-9) throw new Exception("wheel target mismatch got=" + got + " want=" + want);
            }
        });

        // ---- contrast ----
        Add<PropPair<int, int>>("P-CONTRAST-001", "contrast ratio and luminance invariants (theme tokens)", Pair(Int(0, 0xFFFFFF), Int(0, 0xFFFFFF)), delegate(PropPair<int, int> p)
        {
            Color a = RgbColor(p.First);
            Color b = RgbColor(p.Second);
            if (RespChip.Opaque(a).A != 255) throw new Exception("opaque alpha not 255");
            double la = RespChip.Luminance(a);
            double lb = RespChip.Luminance(b);
            if (la < -1e-9 || la > 1.0 + 1e-9) throw new Exception("luminance out of range");
            double ab = RespChip.ContrastRatio(a, b);
            double ba = RespChip.ContrastRatio(b, a);
            if (Math.Abs(ab - ba) > 1e-9) throw new Exception("contrast not symmetric");
            if (ab < 1.0 - 1e-9 || ab > 21.0 + 1e-9) throw new Exception("contrast out of [1,21]: " + ab);
            if (la > lb + 1e-12 && Math.Abs(ab - (la + 0.05) / (lb + 0.05)) > 1e-9) throw new Exception("contrast order formula wrong");
            if (RespChip.ContrastRatio(Colors.Black, Colors.White) < 20.999) throw new Exception("black/white contrast not 21");
        });
    }
}
