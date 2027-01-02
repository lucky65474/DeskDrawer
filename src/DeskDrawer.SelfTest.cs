using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Effects;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

/// <summary>
/// v76 质量工程：离线自检。入口 `DeskDrawer.exe --selftest [all|core]`。
/// 退出码 = 失败条数（0 = 全绿）；报告写到 %APPDATA%\DeskDrawer\selftest.txt（winexe 没有 stdout）。
/// deploy.ps1 必须要求这里 0 失败才允许部署。
/// </summary>
static partial class SelfTest
{
    static readonly List<string> _lines = new List<string>();
    static int _fail;

    static void Report(string ok, string name, string detail)
    {
        string tag = ok == "ok" ? "[ok]   " : (ok == "info" ? "[info] " : ok == "warn" ? "[warn] " : "[FAIL] ");
        _lines.Add(tag + name + (string.IsNullOrEmpty(detail) ? "" : "  " + detail));
    }

    static void Check(string name, bool cond, string detail)
    {
        if (cond) { Report("ok", name, detail); }
        else { _fail++; Report("fail", name, detail); }
    }

    static void Eq(string name, string expected, string actual)
    {
        bool same = string.Equals(expected, actual, StringComparison.Ordinal);
        if (!same) _fail++;
        Report(same ? "ok" : "fail", name, same ? actual : ("expected=" + expected + " actual=" + actual));
    }

    static void Eq(string name, long expected, long actual)
    {
        bool same = expected == actual;
        if (!same) _fail++;
        Report(same ? "ok" : "fail", name, same ? actual.ToString() : ("expected=" + expected + " actual=" + actual));
    }

    static void Eq(string name, double expected, double actual)
    {
        bool same = Math.Abs(expected - actual) < 0.001;
        if (!same) _fail++;
        System.Globalization.CultureInfo ci = System.Globalization.CultureInfo.InvariantCulture;
        Report(same ? "ok" : "fail", name, same ? actual.ToString("0.##", ci) : ("expected=" + expected.ToString("0.##", ci) + " actual=" + actual.ToString("0.##", ci)));
    }

    /// <summary>探测各目录可写性（诊断用，不计数失败：结果只作信息）。</summary>
    static void Probes()
    {
        try
        {
            Report("info", "proc identity", System.Security.Principal.WindowsIdentity.GetCurrent().Name
                + " 64bit=" + Environment.Is64BitProcess);
            Report("info", "env appdata", Environment.GetEnvironmentVariable("APPDATA"));
            Report("info", "env userprofile", Environment.GetEnvironmentVariable("USERPROFILE"));
            Report("info", "env temp", Environment.GetEnvironmentVariable("TEMP"));
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        Probe("appdata", Core.AppDataDir());
        Probe("appdata-literal", @"C:\Users\XHDN\AppData\Roaming\DeskDrawer");
        Probe("localappdata", Core.AppLocalDir());
        Probe("temp", Path.GetTempPath());
        Probe("exedir", AppDomain.CurrentDomain.BaseDirectory);
    }

    static void Probe(string name, string dir)
    {
        string p = Path.Combine(dir, "probe-" + Guid.NewGuid().ToString("N") + ".txt");
        try
        {
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(p, "x");
            File.Delete(p);
            Report("ok", "probe " + name + " writable", dir);
        }
        catch (Exception ex)
        {
            Report("info", "probe " + name + " blocked", ex.GetType().Name + ": " + ex.Message);
        }
    }

    /// <summary>一组断言包在 try 里：某组抛异常只记一条 FAIL，不影响后面的组。</summary>
    static void Group(string name, Action body)
    {
        try { body(); }
        catch (Exception ex)
        {
            _fail++;
            Report("fail", name + " (exception)", ex.GetType().Name + ": " + ex.Message);
        }
    }

    static string OutPath()
    {
        string over = Environment.GetEnvironmentVariable("DD_SELFTEST_OUT");
        if (!string.IsNullOrEmpty(over)) return over;
        return Path.Combine(Core.AppDataDir(), "selftest.txt");
    }

    static void Save()
    {
        try
        {
            string p = OutPath();
            string dir = Path.GetDirectoryName(p);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            StringBuilder sb = new StringBuilder();
            sb.Append("build ").Append(Core.BuildTag).Append('\n');
            sb.Append("time ").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")).Append('\n');
            for (int i = 0; i < _lines.Count; i++) sb.Append(_lines[i]).Append('\n');
            sb.Append(_fail == 0 ? "RESULT PASS " : "RESULT FAIL ").Append(_lines.Count).Append(" checks, ").Append(_fail).Append(" failed\n");
            File.WriteAllText(p, sb.ToString(), new UTF8Encoding(false));
            try { Log.Write("selftest report " + p + " fail=" + _fail); } catch (Exception __ex) { Log.Swallow(__ex); }
        }
        catch (Exception ex)
        {
            _lines.Add("[warn] 报告未写入 " + OutPath() + "（" + ex.GetType().Name + "），改写 exe 同目录");
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.Append("build ").Append(Core.BuildTag).Append('\n');
                sb.Append("time ").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")).Append('\n');
                for (int i = 0; i < _lines.Count; i++) sb.Append(_lines[i]).Append('\n');
                sb.Append(_fail == 0 ? "RESULT PASS " : "RESULT FAIL ").Append(_lines.Count).Append(" checks, ").Append(_fail).Append(" failed\n");
                string alt = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "selftest.txt");
                File.WriteAllText(alt, sb.ToString(), new UTF8Encoding(false));
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
        }
    }

    public static int Run(string[] args)
    {
        _lines.Clear();
        _fail = 0;
        string root = Environment.GetEnvironmentVariable("DD_SELFTEST_DIR");
        if (string.IsNullOrEmpty(root)) root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "_selftest_tmp");
        string tmp = Path.Combine(root, Guid.NewGuid().ToString("N"));
        try { Directory.CreateDirectory(tmp); }
        catch (Exception __ex) { Log.Swallow(__ex); }
        string oldUndo = Environment.GetEnvironmentVariable("DD_UNDO_FILE");
        Environment.SetEnvironmentVariable("DD_UNDO_FILE", Path.Combine(tmp, "undo.json"));
        try
        {
            Group("probe", Probes);
            Group("size", SizeTests);
            Group("natural", NaturalTests);
            Group("path", delegate { PathTests(tmp); });
            Group("query", QueryTests);
            Group("v77", V77Tests);
            Group("recycle", RecycleTests);
            Group("undo", UndoTests);
    Group("v80", V80Tests);
    Group("v81", CheckClipStatus);
    Group("v82", CheckPdfThumb);
    Group("v84", V84Tests);
    Group("v96", V96Tests);
    Group("v102", delegate { V102Tests(tmp); });
    Group("v103", V103Tests);
    Group("v104", V104Tests);
    Group("theme", ThemeTests);
    Group("theme-pack", ThemePackTests);
    Group("v105", V105Tests);
    Group("material", MaterialTests);
    Group("f3f4f7", F3F4F7Tests);
    Group("convert", delegate { ConvertTests(tmp); });
    Group("canvas", delegate { CanvasTests(tmp); });
    Group("v236-canvasbuiltin", delegate { V236BuiltinTests(tmp); });
    Group("v110", V110Tests);
    Group("v111", V111Tests);
    Group("v113p0a", V113P0ATests);
    Group("v114", V114Tests);
    Group("v116", V116Tests);
    Group("v118", V118Tests);
    Group("v119", delegate { V119Tests(tmp); });
    Group("p0b1-theme", B1ThemeTests);
    Group("v122-feedback", C1FeedbackTests);
    Group("v123", V123OverlayTests);
    Group("v125", V125LiveSwitchTests);
    Group("v121b3", V121B3Tests);
    Group("v121b3-state", V121B3StateTests);
    Group("v130-label", V130LabelTests);
    Group("v130-canvas", V130CanvasBarTests);
    Group("v231-canvasjump", V231CanvasJumpTests);
    Group("v131-shell2", delegate { V131Shell2Tests(tmp); });
    Group("v132-wb", V132WbTests);
    Group("v133-ghostframe", V133GhostTests);
    Group("v134-wb-canvas", V134WbCanvasTests);
    Group("v135-wb-actions", V135WbActionsTests);
    Group("v136-wb-drop", delegate { V136WbDropTests(tmp); });
    Group("v137-hoverfix", V137HoverFixTests);
        Group("v140-handle", V140HandleTests);
        Group("v239-motion", V239MotionTests);
        Group("v240-glass-morph", V240GlassTests);
        Group("v241-wb-blank-dblclick", V241WbBlankTests);
        Group("v242-respchips", V242RespChipTests);
        Group("v139-selwobble", V139SelWobbleTests);
        Group("v141-leave", V141LeaveTests);
        Group("v143-selglow", V143SelGlowTests);
        Group("v247-tabspring", V247TabSpringTests);
        Group("v144-clickselect", V144ClickSelectTests);
        Group("v224-shortcuts", V224ShortcutTests);
        Group("v248-prop-engine", V248PropEngineTests);
        Group("v248-invariants", V248InvariantTests);
        Group("v248-props", V248PropTests);
        Group("v249-proptests", delegate { V249PropTests(tmp); });
        Group("v250-invariants", V250InvariantsTests);
        Group("v274-scrollfx", V274ScrollFxTests);
        Group("v275-renameclick", V275RenameClickTests);
        Group("v278-renamewindow", V278RenameWindowTests);
        Group("v279-autoopen", V279AutoOpenTests);
        Group("v280-glassreveal", V280GlassRevealTests);
        Group("v281-shelfmigrate", delegate { V281ShelfMigrationTests(tmp); });
        Group("v293-shelfplan", delegate { V293ShelfPlanTests(tmp); });
        Group("v302-nestedmigrate", delegate { V302NestedMigrateTests(tmp); });
        Group("v304-locate", delegate { V304LocateTests(tmp); });
        Group("v1.1-onboarding", V100OnboardingTests);
        Group("v283-stability", V283StabilityTests);
        Group("v284-handle-spring", V284HandleSpringTests);
        Group("v285-wbscroll", V285WbScrollTests);
        Group("v286-bounce-hover", V286BounceHoverTests);
        Group("v287-fixes", V287FixTests);
    Group("v288-hover-bounce", V288HoverBounceTests);
        Group("v288-update", delegate { UpdateTests(tmp); });
        Group("v310-themes", V310ThemeTests);
        }
        catch (Exception ex)
        {
            _fail++;
            Report("fail", "selftest exception", ex.GetType().Name + ": " + ex.Message);
        }
        finally
        {
            Environment.SetEnvironmentVariable("DD_UNDO_FILE", oldUndo);
            try { Directory.Delete(tmp, true); } catch (Exception __ex) { Log.Swallow(__ex); }
            Save();
        }
        return _fail;
    }

    // 1-7 大小文案
    static void SizeTests()
    {
        Eq("size 0", "0 B", Core.FormatSize(0));
        Eq("size 1023", "1023 B", Core.FormatSize(1023));
        Eq("size 1024", "1.0 KB", Core.FormatSize(1024));
        Eq("size 1536", "1.5 KB", Core.FormatSize(1536));
        Eq("size 10240", "10 KB", Core.FormatSize(10240));
        Eq("size 1MB", "1.0 MB", Core.FormatSize(1024L * 1024));
        Eq("size 5GB", "5.0 GB", Core.FormatSize(5L * 1024 * 1024 * 1024));
    }

    // 8-12 自然排序
    static void NaturalTests()
    {
        Check("natural a2<a10", Core.NaturalCompare("a2", "a10") < 0, "a2 vs a10");
        Check("natural 2<10", Core.NaturalCompare("2", "10") < 0, "2 vs 10");
        Check("natural file9<file10", Core.NaturalCompare("file9", "file10") < 0, "file9 vs file10");
        Check("natural case-insensitive", Core.NaturalCompare("abc", "ABC") == 0, "abc vs ABC");
        Check("natural prefix first", Core.NaturalCompare("a", "a2") < 0, "a vs a2");
    }

    // v84b：鼠标离开自动收起的判定参数
    static void V84Tests()
    {
        Settings s = new Settings();
        Check("leave window ordered",
            s.LeaveEdgePx > 0 && s.LeaveEdgePx < s.LeaveFarPx
            && s.LeaveFarMs <= s.LeaveMidMs && s.LeaveMidMs <= s.LeaveEdgeMs,
            "edge=" + s.LeaveEdgePx + " far=" + s.LeaveFarPx + " ms=" + s.LeaveEdgeMs + "/" + s.LeaveMidMs + "/" + s.LeaveFarMs);
        Check("leave defaults", s.LeaveEdgeMs == 1200 && s.LeaveMidMs == 700 && s.LeaveFarMs == 260, "1200/700/260");
        Check("auto collapse on", s.AutoCollapse, "autoCollapse default true");
    }

    // v141：鼠标离开抽屉自动收起——按离窗距离分档（贴边宽容、远离立刻）
    static void V141LeaveTests()
    {
        Check("leave delay edge", DrawerWindow.LeaveDelayMs(10, 75, 275, 1200, 700, 260, true) == 1200, "near edge 10px -> 1200");
        Check("leave delay mid", DrawerWindow.LeaveDelayMs(150, 75, 275, 1200, 700, 260, true) == 700, "mid 150px -> 700");
        Check("leave delay far", DrawerWindow.LeaveDelayMs(400, 75, 275, 1200, 700, 260, true) == 260, "far 400px -> 260");
        Check("leave delay never hovered", DrawerWindow.LeaveDelayMs(400, 75, 275, 1200, 700, 260, false) == 1500, "never hovered -> >=1500");
        Check("leave delay hovered edge", DrawerWindow.LeaveDelayMs(10, 75, 275, 1200, 700, 260, true) < 1500, "hovered edge keeps 1200");
        Settings s141 = new Settings();
        Check("leave settings responsive", s141.LeaveFarMs <= 400 && s141.LeaveMidMs <= 900 && s141.LeaveEdgeMs <= 1500,
            "ms=" + s141.LeaveEdgeMs + "/" + s141.LeaveMidMs + "/" + s141.LeaveFarMs);
    }

    // v96：菜单注册表（文案/键位只在这里维护）+ 位置选择面板的目标排序
    static void V96Tests()
    {
        string why = MenuSpec.Validate();
        Check("menuspec valid", why == "", why == "" ? "ok" : why);
        Check("menuspec count", MenuSpec.Count >= 17, "count=" + MenuSpec.Count);
        Check("menuspec keys", MenuSpec.Get("cut").Key == "Ctrl+X" && MenuSpec.Get("rename").Key == "F2"
            && MenuSpec.Get("open").Key == "Enter", "cut=" + MenuSpec.Get("cut").Key + " rename=" + MenuSpec.Get("rename").Key);
        Check("menuspec groups", MenuSpec.Get("paste").Group == "edit" && MenuSpec.Get("moveto").Group == "place",
            "paste=" + MenuSpec.Get("paste").Group + " moveto=" + MenuSpec.Get("moveto").Group);
        Check("menuspec fallback", MenuSpec.Get("nope_xyz").Text == "nope_xyz", "unknown id 回退成 id 本身");

        Settings s = new Settings();
        Check("move recents cap", s.MoveRecent != null && s.MoveRecent.Count <= 6, "count=" + (s.MoveRecent == null ? -1 : s.MoveRecent.Count));
        Check("pins clean", s.MovePins == null || s.MovePins.TrueForAll(delegate (string p) { return !string.IsNullOrEmpty(p) && p.Trim() == p; }),
            "pins=" + (s.MovePins == null ? 0 : s.MovePins.Count));
        Check("picker last dir", s.MoveLastDir != null, "MoveLastDir 非 null");

        string desk = DrawerWindow.DesktopPath;
        int crumbs = MovePickerWin.CrumbCount(desk);
        Check("picker crumbs", crumbs >= 1, "crumbs=" + crumbs + " root=" + desk);
        Check("picker closed", !MovePickerWin.IsOpen(), "刚启动时面板不应存在");
        Check("picker crumb root", MovePickerWin.CrumbCount(System.IO.Path.GetPathRoot(desk)) >= 1, "盘符根也要有 1 级");
    }

    // 13-16 路径与重名
    static void PathTests(string tmp)
    {
        try { Directory.CreateDirectory(tmp); } catch (Exception __ex) { Log.Swallow(__ex); }
        Eq("normpath trailing", "C:\\a\\b", Core.NormPath(" C:\\a\\b\\ "));
        Check("samepath case", Core.SamePath("C:\\A\\b", "c:\\a\\B\\"), "C:\\A\\b vs c:\\a\\B\\");
        string free = Path.Combine(tmp, "fresh.txt");
        Eq("unique free unchanged", free, Core.UniquePath(tmp, "fresh.txt"));
        File.WriteAllText(Path.Combine(tmp, "dup.txt"), "1");
        File.WriteAllText(Path.Combine(tmp, "dup (2).txt"), "2");
        Eq("unique adds (3)", Path.Combine(tmp, "dup (3).txt"), Core.UniquePath(tmp, "dup.txt"));
    }

    // 17-19 搜索
    static void QueryTests()
    {
        Check("query name hit", Core.MatchQuery("小红书后台", "XHHSHT", "小红书"), "小红书后台/小红书");
        Check("query initials hit", Core.MatchQuery("小红书后台", "XHHSHT", "xh"), "小红书后台/xh");
        Check("query miss", !Core.MatchQuery("小红书后台", "XHHSHT", "zzz"), "小红书后台/zzz");
    }

    // v77：智能分桶 + 语义搜索
    static void V77Tests()
    {
        Eq("bucket xlsx", "学习", DrawerWindow.BucketOf("成绩.xlsx"));
        Eq("bucket video", "课程视频", DrawerWindow.BucketOf("第一课.mp4"));
        Eq("bucket installer", "工具", DrawerWindow.BucketOf("setup.exe"));
        Eq("bucket none", "", DrawerWindow.BucketOf("readme.unknownext"));
        FileItem fx = new FileItem(@"C:\Users\XHDN\Desktop\学习\高数.xlsx", false);
        fx.Modified = DateTime.Today.AddMinutes(1); // 固定在今天内，避免 0-2 点测试跨日误报
        Check("semantic type 表格", DrawerWindow.HitSemantic(fx, "表格"), "xlsx/表格");
        Check("semantic time 今天", DrawerWindow.HitSemantic(fx, "今天"), "xlsx/今天");
        Check("semantic dir 学习", DrawerWindow.HitSemantic(fx, "学习"), "path\\学习\\");
        Check("semantic miss 压缩包", !DrawerWindow.HitSemantic(fx, "压缩包"), "xlsx/压缩包");
        FileItem fz = new FileItem(@"C:\Users\XHDN\Desktop\工具\a.txt", false);
        Check("semantic miss dir 学习", !DrawerWindow.HitSemantic(fz, "学习"), "path\\工具\\");
        FileItem fo = new FileItem(@"C:\Users\XHDN\Desktop\工具\old.txt", false);
        fo.Modified = new DateTime(2024, 5, 1);
        Check("semantic time 昨天", !DrawerWindow.HitSemantic(fo, "昨天"), "old/昨天");
        FileItem fb = new FileItem(@"C:\Users\XHDN\Desktop\归档\课程视频\big.mp4", false);
        fb.SizeBytes = 300L * 1024 * 1024;
        fb.Modified = DateTime.Now.AddHours(-1);
        Check("semantic 大文件", DrawerWindow.HitSemantic(fb, "大文件"), "300MB/大文件");
        Check("semantic miss 小文件", !DrawerWindow.HitSemantic(fb, "小文件"), "300MB/小文件");
        Check("semantic 最近三天", DrawerWindow.HitSemantic(fb, "最近三天"), "1h/最近三天");
        FileItem fw = new FileItem(@"C:\Users\XHDN\Desktop\工具\week.txt", false);
        fw.SizeBytes = 2048;
        fw.Modified = DateTime.Now.AddDays(-20);
        Check("semantic miss 最近一周", !DrawerWindow.HitSemantic(fw, "最近一周"), "20d/最近一周");
        Check("semantic 小文件", DrawerWindow.HitSemantic(fw, "小文件"), "2KB/小文件");
        Eq("bucket doc", "学习", DrawerWindow.BucketOf("笔记.docx"));
        Eq("bucket zip", "工具", DrawerWindow.BucketOf("素材.zip"));
        Eq("bucket cert", "证书", DrawerWindow.BucketOf("四级证书.pdf"));
        Eq("bucket report", "测评报告", DrawerWindow.BucketOf("实验报告.docx"));
        Eq("bucket mod", "游戏模组", DrawerWindow.BucketOf("整合包.zip"));
        Eq("bucket unknown ext", "", DrawerWindow.BucketOf("随手记.xyz"));
        Eq("bucket cert by ext", "证书", DrawerWindow.BucketOf("资格证.cer"));
        Eq("bucket mod by name", "游戏模组", DrawerWindow.BucketOf("光影.pak"));
        Check("suggest ignore hit", DrawerWindow.IgnoreHas("a|3,b|5", "b|5"), "b|5");
        Check("suggest ignore miss", !DrawerWindow.IgnoreHas("a|3,b|5", "c|2"), "c|2");
        Check("suggest ignore empty", !DrawerWindow.IgnoreHas("", "a|3"), "空串");
        FileItem fk1 = new FileItem(@"C:\Users\XHDN\Desktop\二课加分（征文类）(最终).xlsx", false);
        Check("semantic kw 二课", DrawerWindow.HitSemantic(fk1, "第二课堂"), "名含二课/加分");
        FileItem fk2 = new FileItem(@"C:\Users\XHDN\Desktop\毕业论文.docx", false);
        Check("semantic kw 论文", DrawerWindow.HitSemantic(fk2, "开题"), "名含论文");
        FileItem fk3 = new FileItem(@"C:\Users\XHDN\Desktop\差旅发票.pdf", false);
        Check("semantic kw 发票", DrawerWindow.HitSemantic(fk3, "报销"), "名含发票");
        FileItem fk4 = new FileItem(@"C:\Users\XHDN\Desktop\学习笔记.docx", false);
        Check("semantic kw miss", !DrawerWindow.HitSemantic(fk4, "二课"), "名不含二课");
        FileItem fk5 = new FileItem(@"C:\Users\XHDN\Desktop\晴天.mp3", false);
        Check("semantic type 音乐", DrawerWindow.HitSemantic(fk5, "音乐"), "mp3/音乐");
        List<KeyValuePair<string, int>> bo = new List<KeyValuePair<string, int>>();
        bo.Add(new KeyValuePair<string, int>("学习", 3));
        bo.Add(new KeyValuePair<string, int>("工具", 5));
        bo.Add(new KeyValuePair<string, int>("证书", 2));
        bo.Add(new KeyValuePair<string, int>("归档", 3));
        Eq("bucket order", "工具|学习|归档", string.Join("|", DrawerWindow.BucketOrder(bo).ToArray()));
        Check("build tag set", !string.IsNullOrEmpty(Core.BuildTag) && Core.BuildTag.StartsWith("v"), Core.BuildTag);

        Check("semantic type 视频", DrawerWindow.HitSemantic(fb, "视频"), "mp4/视频");
        FileItem fd = new FileItem(@"C:\Users\XHDN\Desktop\归档\学习\报告.docx", false);
        fd.SizeBytes = 20480;
        fd.Modified = DateTime.Now.AddHours(-4);
        Check("semantic type 文档", DrawerWindow.HitSemantic(fd, "文档"), "docx/文档");
        Check("semantic miss 文档 xlsx", !DrawerWindow.HitSemantic(fx, "文档"), "xlsx/文档");
        FileItem fp = new FileItem(@"C:\Users\XHDN\Desktop\归档\评测报告\shot.png", false);
        fp.SizeBytes = 4096;
        fp.Modified = DateTime.Now.AddHours(-3);
        Check("semantic type 图片", DrawerWindow.HitSemantic(fp, "图片"), "png/图片");
        Check("semantic 最近一月", DrawerWindow.HitSemantic(fw, "最近一月"), "20d/最近一月");
        Check("semantic 大", DrawerWindow.HitSemantic(fb, "大"), "300MB/大");
        Eq("drag key format", "DeskDrawer.Keys", DrawerWindow.DragKeysFormat);
        FileItem flnk = new FileItem(@"C:\Users\XHDN\Desktop\Microsoft Edge.lnk", false);
        Check("drag out lnk blocked", !DrawerWindow.CanDragOut(flnk), "lnk 不能拖出");
        // P4：诊断日志开关必须与环境变量一致——开时落盘、关时不落盘
        bool diagOn = Log.DiagEnabled;
        string dd = Log.DiagDir;
        Func<int> diagCount = delegate()
        {
            try { return Directory.Exists(dd) ? Directory.GetFiles(dd, "*-selftest.txt").Length : 0; }
            catch (Exception) { return 0; }
        };
        int before = diagCount();
        Log.Diag("selftest", "build=" + Core.BuildTag);
        int after = diagCount();
        bool diagWrote = after > before;
        Check("diag honor env", diagWrote == diagOn, "on=" + diagOn + " wrote=" + diagWrote + " dir=" + dd);
    }

    // 20 回收站 $I 解析
    static void RecycleTests()
    {
        string want = "C:\\Users\\XHDN\\Desktop\\测试.mp4";
        byte[] body = Encoding.Unicode.GetBytes(want + "\0");
        byte[] b = new byte[28 + body.Length];
        b[0] = 2;
        BitConverter.GetBytes((long)88702127).CopyTo(b, 8);
        BitConverter.GetBytes((long)0).CopyTo(b, 16);
        BitConverter.GetBytes(want.Length + 1).CopyTo(b, 24);
        body.CopyTo(b, 28);
        Eq("recycle parse path", want, Core.ParseRecycleInfo(b) ?? "<null>");
        Check("recycle parse short", Core.ParseRecycleInfo(new byte[10]) == null, "10 bytes");
        // 复原到测试预算内（上面两条已计入 20 条清单里的第 20 条，这里不再新增断言）
    }

    // 撤销记录编解码 + 落盘栈
    static void UndoTests()
    {
        string line = Core.UndoToLine("recycle", "删除「测试.mp4」", new List<string> { "C:\\a\\测试.mp4" }, new List<string> { "C:\\$Recycle.Bin\\x$R1.txt" });
        string kind, label;
        List<string> from, to;
        bool ok = Core.UndoFromLine(line, out kind, out label, out from, out to);
        Check("undo line parse", ok && kind == "recycle" && label == "删除「测试.mp4」" && from.Count == 1 && from[0] == "C:\\a\\测试.mp4" && to.Count == 1, line);
        UndoStore.Reset();
        UndoStore.Push("move", "移动 1 项", new List<string> { "C:\\a\\1.txt" }, new List<string> { "C:\\b\\1.txt" });
        UndoStore.Push("copy", "复制 2 项", new List<string> { "C:\\a\\1.txt", "C:\\a\\2.txt" }, new List<string> { "C:\\b\\1.txt", "C:\\b\\2.txt" });
        Eq("undo stack count", 2, UndoStore.Count());
        string k2, l2; List<string> f2, t2;
        bool popped = UndoStore.Pop(out k2, out l2, out f2, out t2);
        Check("undo pop last", popped && k2 == "copy" && f2.Count == 2 && UndoStore.Count() == 1, k2 + " " + l2);
    }


    // v80: 深色滚动条样式 + MDL2 字形映射
    static void V80Tests()
    {
        Eq("view glyph grid", "\uE80A", DrawerWindow.ViewGlyphCodeOf(0));
        Eq("view glyph single", "\uE71D", DrawerWindow.ViewGlyphCodeOf(1));
        Eq("view glyph double", "\uE8FD", DrawerWindow.ViewGlyphCodeOf(2));
        Eq("view glyph dense", "\uF0E2", DrawerWindow.ViewGlyphCodeOf(3));
        System.Windows.Style st = Ui.DarkScrollBarStyle();
        Check("dark scrollbar style", st != null && st.TargetType == typeof(System.Windows.Controls.Primitives.ScrollBar) && st.Setters.Count > 0,
            st == null ? "<null>" : ("setters=" + st.Setters.Count));
        System.Windows.Controls.TextBlock tb = Ui.Md("\uE8CB", 9, System.Windows.Media.Brushes.White);
        Check("fluent glyph helper", tb != null && tb.FontFamily != null && tb.FontFamily.Source == "Segoe Fluent Icons, Segoe MDL2 Assets",
            tb == null || tb.FontFamily == null ? "<null>" : tb.FontFamily.Source);
        System.Windows.Controls.Primitives.ScrollBar sb = new System.Windows.Controls.Primitives.ScrollBar();
        sb.Orientation = System.Windows.Controls.Orientation.Vertical;
        sb.Minimum = 0; sb.Maximum = 100; sb.ViewportSize = 10;
        sb.Style = st;
        sb.ApplyTemplate();
        System.Windows.Controls.Primitives.Track tk =
            sb.Template == null ? null : (sb.Template.FindName("PART_Track", sb) as System.Windows.Controls.Primitives.Track);
        Check("scrollbar track wired", tk != null && tk.Thumb != null,
            tk == null ? "<no track>" : ("thumb=" + (tk.Thumb != null)));
        sb.Value = 42;
        Check("scrollbar value -> track", tk != null && Math.Abs(tk.Value - 42) < 0.5,
            tk == null ? "<no track>" : ("track.Value=" + tk.Value.ToString("0.##")));
        Check("scrollbar hit width", Math.Abs(sb.Width - 12) < 0.5, "w=" + sb.Width.ToString("0.##"));
    }

    // v81: 剪贴板状态文案
    static void CheckClipStatus()
    {
        string copy = DrawerWindow.ClipStatusText("桌面", 3, false);
        Check("clip status copy", copy == "已复制 3 项 → 桌面", copy);
        string cut = DrawerWindow.ClipStatusText("雨滴", 2, true);
        Check("clip status cut", cut == "已剪切 2 项 → 雨滴 · Esc", cut);
        Check("clip status width", copy.Length <= 14 && cut.Length <= 18, "copy=" + copy.Length + " cut=" + cut.Length);
        string empty = DrawerWindow.ClipStatusText("桌面", 0, false);
        Check("clip status empty", empty.Length == 0, "[" + empty + "]");
    }

    // v82: PDF 卡片缩略图（128px 出图 + 大文件/页数跳过）
    static void CheckPdfThumb()
    {
        Check("pdf card px", Pdf.CardPx == 128, "px=" + Pdf.CardPx);
        Check("pdf max mb", Pdf.MaxBytes == 20L * 1024 * 1024, "mb=" + (Pdf.MaxBytes / 1024 / 1024));
        Check("pdf max pages", Pdf.MaxPages == 200, "pages=" + Pdf.MaxPages);
        Check("pdf size gate", Pdf.TooBigSize(Pdf.MaxBytes + 1) && !Pdf.TooBigSize(1024), "gate ok");
        string sample = null;
        try
        {
            string desk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            foreach (string root in new string[] { desk, Path.Combine(desk, "归档") })
            {
                if (sample != null) break;
                if (!Directory.Exists(root)) continue;
                string[] found = Directory.GetFiles(root, "*.pdf", SearchOption.AllDirectories);
                if (found != null && found.Length > 0) sample = found[0];
            }
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        if (sample == null)
        {
            Report("info", "pdf sample", "none (跳过渲染检查)");
        }
        else
        {
            System.Windows.Media.Imaging.BitmapSource bs = Pdf.FirstPage(sample, Pdf.CardPx);
            Check("pdf render",
                bs != null && bs.PixelWidth > 0 && bs.PixelWidth <= Pdf.CardPx + 2 && bs.PixelHeight <= Pdf.CardPx + 2,
                Path.GetFileName(sample) + " " + (bs == null ? "null" : bs.PixelWidth + "x" + bs.PixelHeight));

            System.Threading.ManualResetEvent ev = new System.Threading.ManualResetEvent(false);
            System.Windows.Media.Imaging.BitmapSource card = null;
            Thumbs.Load(sample, Pdf.CardPx, delegate(System.Windows.Media.Imaging.BitmapSource got) { card = got; ev.Set(); });
            bool ok = ev.WaitOne(6000);
            Check("pdf thumbs cb",
                ok && card != null && card.PixelWidth > 0 && card.PixelWidth <= Pdf.CardPx + 2,
                ok ? (card == null ? "null" : card.PixelWidth + "x" + card.PixelHeight) : "timeout");
        }

        // v83.2：「最近」排序只做逻辑层断言（界面要真人点，脚本进不到内容区）
        SortMode rm = SortSpec.Parse("recent:0");
        Check("sort recent parse", rm.Kind == "recent", "kind=" + rm.Kind + " desc=" + rm.Desc);
        Check("sort recent label", SortSpec.KindLabel("recent") == "最近", SortSpec.KindLabel("recent"));
        // 自检子进程不能写 %TEMP%（UnauthorizedAccessException），改为只读探测真实文件
        string stDetail = "skip";
        bool stok = false;
        try
        {
            string baseDir = Environment.GetEnvironmentVariable("SystemRoot");
            baseDir = Path.Combine(baseDir ?? "C:\\Windows", "System32");
            string[] files = Directory.GetFiles(baseDir, "*.dll");
            if (files.Length >= 2)
            {
                FileItem fa = new FileItem(files[0], false); fa.Name = Path.GetFileName(files[0]);
                FileItem fb = new FileItem(files[1], false); fb.Name = Path.GetFileName(files[1]);
                FileItem fd = new FileItem(baseDir, true); fd.Name = Path.GetFileName(baseDir);

                SortMode sm = new SortMode(); sm.Kind = "name";
                SortMode sr = new SortMode(); sr.Kind = "recent";
                int byName = SortSpec.Compare(fa, fd, sm);          // 名称排序：文件夹永远在前 → 负
                int byRecent = SortSpec.Compare(fa, fb, sr);
                long ta = File.GetLastWriteTimeUtc(files[0]).Ticks;
                long tb = File.GetLastWriteTimeUtc(files[1]).Ticks;
                int expect = ta == tb ? 0 : (ta < tb ? -1 : 1);
                int dtDir = File.GetLastWriteTimeUtc(files[0]).CompareTo(Directory.GetLastWriteTimeUtc(baseDir));
                int byRecentDir = SortSpec.Compare(fa, fd, sr);
                int expectDir = dtDir == 0 ? 0 : (dtDir < 0 ? -1 : 1);
                stok = byName > 0 && (byRecent == 0 ? expect == 0 : Math.Sign(byRecent) == expect)
                       && (byRecentDir == 0 ? expectDir == 0 : Math.Sign(byRecentDir) == expectDir);
                stDetail = "name=" + byName + " recent=" + byRecent + "/" + expect + " dir=" + byRecentDir + "/" + expectDir;
            }
        }
        catch (Exception ex) { stDetail = "exception " + ex.GetType().Name + " " + ex.Message; }

        if (stDetail == "skip") Report("info", "sort recent no dir-first", "skip (没有可读样本目录)");
        else Check("sort recent no dir-first", stok, stDetail);
    }

    // v102: 移动兜底——只有真跨卷才“复制+删源”；同卷失败不得留副本；强删要能处理只读项
    static void V102Tests(string tmp)
    {
        string root = Path.Combine(tmp, "v102");
        Directory.CreateDirectory(root);
        string src = Path.Combine(root, "src");
        string dstBad = Path.Combine(root, "missing", "src");
        Directory.CreateDirectory(src);
        string f = Path.Combine(src, "a.txt");
        File.WriteAllText(f, "x");
        string threw = "";
        try { DrawerWindow.MoveEntryWithVolumeFallback(src, dstBad, true); }
        catch (Exception ex) { threw = ex.GetType().Name; }
        Check("move same-volume no copy fallback",
            threw.Length > 0 && Directory.Exists(src) && File.Exists(f) && !Directory.Exists(dstBad),
            "threw=" + threw + " src=" + Directory.Exists(src) + " dst=" + Directory.Exists(dstBad));
        Check("cross-volume detect", DrawerWindow.IsCrossVolume(src, "Z:\\nope\\x"), "src vs Z:");
        string ro = Path.Combine(root, "ro");
        string roSub = Path.Combine(ro, "a");
        Directory.CreateDirectory(roSub);
        string roFile = Path.Combine(roSub, "ro.txt");
        File.WriteAllText(roFile, "x");
        File.SetAttributes(roFile, File.GetAttributes(roFile) | FileAttributes.ReadOnly);
        File.SetAttributes(roSub, File.GetAttributes(roSub) | FileAttributes.ReadOnly);
        string delErr = "";
        try { DrawerWindow.DeleteTreeForce(ro); } catch (Exception ex) { delErr = ex.GetType().Name + ": " + ex.Message; }
        Check("force delete readonly tree", delErr.Length == 0 && !Directory.Exists(ro), delErr.Length == 0 ? "deleted" : delErr);
    }

    // v103: AppBar 垫片的基础行为 + 工作区查询
    static void V103Tests()
    {
        Check("appbar idle", !AppBar.Active, "");
        System.Windows.Rect wa = AppBar.WorkAreaFor(null);
        Check("appbar workarea", wa.Width > 1 && wa.Height > 1, "w=" + wa.Width + " h=" + wa.Height);
        Check("appbar scale zero", AppBar.ScaleOfHandle(System.IntPtr.Zero) > 0.1, "");
    }

    // v104: 文件页自动归类（扩展名+文件名 → 组，手动覆盖优先；分组顺序与重排）
    static void V104Tests()
    {
        Settings s = new Settings();
        FileItem jpg = new FileItem(@"C:\Users\XHDN\Desktop\2af5095874abcdef.jpg", false);
        FileItem img = new FileItem(@"C:\Users\XHDN\Desktop\测试图片 (2).png", false);
        FileItem cert = new FileItem(@"C:\Users\XHDN\Desktop\获奖证书.jpg", false);
        FileItem report = new FileItem(@"C:\Users\XHDN\Desktop\人工智能核心实验（姓名+学号）.doc", false);
        FileItem study = new FileItem(@"C:\Users\XHDN\Desktop\策划.docx", false);
        FileItem video = new FileItem(@"C:\Users\XHDN\Desktop\第一讲.mp4", false);
        FileItem tool = new FileItem(@"C:\Users\XHDN\Desktop\04-期末大作业.rar", false);
        FileItem mod = new FileItem(@"C:\Users\XHDN\Desktop\游戏整合包.zip", false);
        FileItem audio = new FileItem(@"C:\Users\XHDN\Desktop\晴天.mp3", false);
        FileItem other = new FileItem(@"C:\Users\XHDN\Desktop\data.xyz", false);
        FileItem folder = new FileItem(@"C:\Users\XHDN\Desktop\期末大作业材料", true);

        Eq("classify image", "图片", Classify.ClassOf(jpg, s));
        Eq("classify image png", "图片", Classify.ClassOf(img, s));
        Eq("classify certificate", "证书", Classify.ClassOf(cert, s));
        Eq("classify report", "测评报告", Classify.ClassOf(report, s));
        Eq("classify study", "学习", Classify.ClassOf(study, s));
        Eq("classify video", "课程视频", Classify.ClassOf(video, s));
        Eq("classify tool", "工具", Classify.ClassOf(tool, s));
        Eq("classify game mod", "游戏模组", Classify.ClassOf(mod, s));
        Eq("classify audio", "音频", Classify.ClassOf(audio, s));
        Eq("classify unknown", "未分类", Classify.ClassOf(other, s));
        Eq("classify folder", "文件夹", Classify.ClassOf(folder, s));
        s.ClassOv[jpg.Path] = "学习";
        Eq("classify override", "学习", Classify.ClassOf(jpg, s));
        s.ClassOv[other.Path] = "不存在的组";
        Eq("classify bad override ignored", "未分类", Classify.ClassOf(other, s));
        s.ClassOv.Remove(jpg.Path);
        s.ClassOv.Remove(other.Path);

        // v232: 文件页不再自动归类分组（改为与桌面应用页一致的画布分组）；右键归类/整理计划仍走统一分类
        Check("classify group removed", typeof(Classify).GetMethod("GroupFilePage", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static) == null, "");

        // 归类覆盖随移动/改名迁移（含目录前缀）；persist=false 避免测试写真实 settings.ini
        s.ClassOv[@"C:\A\b.jpg"] = "图片";
        s.ClassOv[@"C:\Dir\x.docx"] = "学习";
        s.ClassOv[@"C:\Dir\sub\y.pdf"] = "证书";
        int n1 = Classify.MoveOverride(s, @"C:\A\b.jpg", @"C:\B\c.jpg", false);
        int n2 = Classify.MoveOverride(s, @"C:\Dir", @"C:\NewDir", false);
        Check("classov migrate file", n1 == 1 && s.ClassOv.ContainsKey(@"C:\B\c.jpg") && s.ClassOv[@"C:\B\c.jpg"] == "图片" && !s.ClassOv.ContainsKey(@"C:\A\b.jpg"), "n=" + n1);
        Check("classov migrate dir prefix", n2 == 2 && s.ClassOv.ContainsKey(@"C:\NewDir\x.docx") && s.ClassOv.ContainsKey(@"C:\NewDir\sub\y.pdf") && s.ClassOv[@"C:\NewDir\sub\y.pdf"] == "证书", "n=" + n2);
        Check("classov groups known", Classify.IsMenuClass("未分类") && !Classify.IsMenuClass("文件夹"), "");
        Check("canvas chip drop target", CanvasBarController.ChipDropTarget(CanvasStore.FilterUngrouped) == null && CanvasBarController.ChipDropTarget("c1") == "c1", "");
        Check("canvas file bar needs canvas", !CanvasBarController.CanvasBarVisible(1, 0) && CanvasBarController.CanvasBarVisible(1, 1), "");
        string ms = MenuSpec.Validate();
        Check("classify menu spec", ms.Length == 0, ms);

        // v106d: 统一分类规则 + 可编辑关键词（证书 .docx 也归证书；自定义关键词/覆盖/恢复/PlanCore 接入）
        FileItem certDoc = new FileItem(@"C:\Users\XHDN\Desktop\获奖证书.docx", false);
        Eq("classify cert docx unified", "证书", Classify.ClassOf(certDoc, s));
        Eq("rule default cert keywords", "证书|证明|奖状|荣誉|资格|合格|认证|获奖", ClassifyRules.EffectiveKeywords(s, "证书"));
        s.RuleKw["学习"] = ClassifyRules.NormalizeKw("讲义, 课件");
        string rr = "";
        Eq("rule custom name kw", "学习", ClassifyRules.ClassifyName("高数讲义.xyz", s, out rr));
        s.RuleKw["证书"] = "比赛";
        Eq("rule user kw replaces builtin", "图片", Classify.ClassOf(cert, s));
        Eq("rule user kw hit", "证书", ClassifyRules.ClassifyName("比赛作品.jpg", s, out rr));
        ClassifyRules.SetKeywords(s, "证书", "");
        Eq("rule restore default classify", "证书", Classify.ClassOf(cert, s));
        s.RuleKw.Remove("学习");
        Eq("plan rules default unknown", "未分类", PlanCore.ClassifyOne("高数讲义.xyz", @"C:\Users\XHDN\Desktop\高数讲义.xyz", null, false, false, s).Class);
        s.RuleKw["学习"] = "讲义";
        Eq("plan rules custom study", "学习", PlanCore.ClassifyOne("高数讲义.xyz", @"C:\Users\XHDN\Desktop\高数讲义.xyz", null, false, false, s).Class);
        Eq("plan rules custom reason", "名称关键词", PlanCore.ClassifyOne("高数讲义.xyz", @"C:\Users\XHDN\Desktop\高数讲义.xyz", null, false, false, s).Reason);
        s.RuleKw.Clear();
    }

    static double ThemeLum(string hex)
    {
        System.Windows.Media.Color c = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex);
        double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
        r = r <= 0.03928 ? r / 12.92 : Math.Pow((r + 0.055) / 1.055, 2.4);
        g = g <= 0.03928 ? g / 12.92 : Math.Pow((g + 0.055) / 1.055, 2.4);
        b = b <= 0.03928 ? b / 12.92 : Math.Pow((b + 0.055) / 1.055, 2.4);
        return 0.2126 * r + 0.7152 * g + 0.0722 * b;
    }
    static double ThemeContrast(string a, string b)
    {
        double la = ThemeLum(a), lb = ThemeLum(b);
        double hi = Math.Max(la, lb), lo = Math.Min(la, lb);
        return (hi + 0.05) / (lo + 0.05);
    }

    // v105: theme engine (three built-in themes, legacy hex mapping, contrast gate)
    static void ThemeTests()
    {
        Eq("theme builtin count", 11, ThemeManager.BuiltinSpecs.Count);
        Eq("theme normalize case", "graphite", ThemeManager.Normalize("GRAPHITE"));
        Eq("theme normalize unknown", "graphite", ThemeManager.Normalize("nope"));
        Eq("theme normalize paper", "paper", ThemeManager.Normalize(" Paper "));
        Check("theme specs valid", ThemeManager.BuiltinSpecs.TrueForAll(delegate(ThemeSpec t) { return !string.IsNullOrEmpty(t.Id) && !string.IsNullOrEmpty(t.Bg0) && !string.IsNullOrEmpty(t.Accent); }), "");
        for (int i = 0; i < ThemeManager.BuiltinSpecs.Count; i++)
        {
            ThemeSpec t = ThemeManager.BuiltinSpecs[i];
            Check("theme contrast " + t.Id + " text1", ThemeContrast(t.Text1, t.Bg0) >= 4.5, ThemeContrast(t.Text1, t.Bg0).ToString("0.00"));
            Check("theme contrast " + t.Id + " text2", ThemeContrast(t.Text2, t.Bg0) >= 4.5, ThemeContrast(t.Text2, t.Bg0).ToString("0.00"));
            Check("theme contrast " + t.Id + " text3", ThemeContrast(t.Text3, t.Bg0) >= 4.5, ThemeContrast(t.Text3, t.Bg0).ToString("0.00"));
            Check("theme contrast " + t.Id + " onAccent", ThemeContrast(t.OnAccent, t.Accent) >= 4.5, ThemeContrast(t.OnAccent, t.Accent).ToString("0.00"));
        }
        string saved = ThemeManager.CurrentId;
        ThemeService.Init("paper");
        Check("theme init paper", ThemeManager.CurrentId == "paper" && UiTheme.Spec.IsLight && Ui.Br("#F2F6FD").Color == UiTheme.Text1.Color, ThemeManager.CurrentId);
        Eq("theme legacy map paper", "#A8532F", ThemeManager.MapHex("#7FB4FF"));
        System.Windows.Media.Color inv = Ui.Br("#14FFFFFF").Color;
        Check("theme light alpha invert", inv.A == 0x14 && inv.R == 0 && inv.G == 0 && inv.B == 0, inv.ToString());
        ThemeService.Init("graphite");
        Eq("theme legacy map graphite", "#F4F7FC", ThemeManager.MapHex("#F2F6FD"));
        Check("theme brush follows", Ui.Br("#7FB4FF").Color == UiTheme.Accent.Color, "");
        ThemeService.Init("fluent");
        Eq("theme legacy map fluent white", "#1A1C20", ThemeManager.MapHex("#FFFFFF"));
        ThemeService.Init(saved);
        Check("theme restore", ThemeManager.CurrentId == saved, saved);
        System.Windows.Media.LinearGradientBrush bg = UiTheme.BackgroundBrush();
        Check("theme background brush", bg.GradientStops.Count == 2 && bg.GradientStops[0].Color == UiTheme.Bg1.Color && bg.GradientStops[1].Color == UiTheme.Bg0.Color, "");
    }


    // P0-B1: theme token v2 (named brushes, contrast gates, radii, shared non-frozen brushes, pack v2)
    static void B1ThemeTests()
    {
        string[] v2 = { "Surface", "Raised", "Overlay", "Sunken", "AccentTintStrong", "HoverTint", "PressTint", "Line", "LineStrong", "TextDisabled", "Success", "Warning", "DangerTint", "FocusRing", "GlassTint", "GlassRim", "GlassSheen", "BgAmbient" };
        double[] wantScrimA = { 0.45, 0.32, 0.30, 0.45, 0.45, 0.30, 0.28 };
        double[] wantSurfA = { 0.94, 0.96, 0.96, 0.94, 0.94, 0.96, 0.96 };
        string[] order = { "graphite", "fluent", "paper", "obsidian", "forest", "glacier", "sakura" };
        bool tokensOk = true;
        string tokenDetail = "";
        for (int i = 0; i < order.Length; i++)
        {
            ThemeService.Init(order[i]);
            ThemeSpec t = ThemeManager.Current;
            for (int k = 0; k < v2.Length; k++)
                if (string.IsNullOrEmpty(t.Role(v2[k]))) { tokensOk = false; tokenDetail = t.Id + "." + v2[k] + " empty"; }
            int sa = ThemeManager.AlphaOfHex(t.Scrim);
            int want = (int)Math.Round(wantScrimA[i] * 255.0);
            if (Math.Abs(sa - want) > 1) { tokensOk = false; tokenDetail = t.Id + " scrim alpha " + sa + " != " + want; }
            if (Math.Abs(t.SurfaceAlpha - wantSurfA[i]) > 1e-9) { tokensOk = false; tokenDetail = t.Id + " surfaceAlpha " + t.SurfaceAlpha; }
            if (UiTheme.Surface == null || UiTheme.Raised == null || UiTheme.Overlay == null || UiTheme.Sunken == null || UiTheme.Scrim == null || UiTheme.Line == null || UiTheme.LineStrong == null || UiTheme.HoverTint == null || UiTheme.PressTint == null || UiTheme.AccentTintStrong == null || UiTheme.FocusRing == null || UiTheme.TextDisabled == null || UiTheme.Success == null || UiTheme.Warning == null || UiTheme.DangerTint == null || UiTheme.GlassTint == null || UiTheme.GlassRim == null || UiTheme.GlassSheen == null || UiTheme.BgAmbient == null) { tokensOk = false; tokenDetail = t.Id + " brush null"; }
        }
        Check("theme v2 tokens", tokensOk, tokenDetail);

        for (int i = 0; i < order.Length; i++)
        {
            ThemeSpec t = ThemeManager.Find(order[i]);
            string bg0E = ThemeManager.BlendOver(t.Bg0, "#000000");
            string surfaceE = ThemeManager.BlendOver(ThemeManager.WithAlpha(t.Surface, t.SurfaceAlpha), bg0E);
            string raisedE = ThemeManager.BlendOver(t.Raised, bg0E);
            double c1 = ThemeManager.ContrastHex(t.Text1, surfaceE);
            double c2 = ThemeManager.ContrastHex(t.Text2, surfaceE);
            double c3 = ThemeManager.ContrastHex(t.Text3, surfaceE);
            double c4 = ThemeManager.ContrastHex(t.AccentText, surfaceE);
            double c5 = ThemeManager.ContrastHex(t.OnAccent, ThemeManager.BlendOver(t.Accent, bg0E));
            double c6 = ThemeManager.ContrastHex(t.Text2, raisedE);
            Check("theme v2 contrast " + t.Id + " text/surface", c1 >= 12.0, c1.ToString("0.00"));
            Check("theme v2 contrast " + t.Id + " text2/surface", c2 >= 7.0, c2.ToString("0.00"));
            Check("theme v2 contrast " + t.Id + " text3/surface", c3 >= 4.5, c3.ToString("0.00"));
            Check("theme v2 contrast " + t.Id + " accentText/surface", c4 >= 4.5, c4.ToString("0.00"));
            Check("theme v2 contrast " + t.Id + " onAccent/accent", c5 >= 4.5, c5.ToString("0.00"));
            Check("theme v2 contrast " + t.Id + " text2/raised", c6 >= 4.5, c6.ToString("0.00"));
        }

        ThemeService.Init("graphite");
        Check("theme radii v2", Ui.RCard == 12 && Ui.RCtrl == 8 && Ui.RRow == 8 && Ui.RPanel == 16, Ui.RCard + "/" + Ui.RCtrl + "/" + Ui.RRow + "/" + Ui.RPanel);

        System.Windows.Media.SolidColorBrush acc = UiTheme.Accent;
        System.Windows.Media.SolidColorBrush surf = UiTheme.Surface;
        bool sharedOk = acc != null && ReferenceEquals(acc, UiTheme.Accent) && !acc.IsFrozen && surf != null && !surf.IsFrozen;
        string sharedDetail = "";
        ThemeService.Init("paper");
        if (!ReferenceEquals(acc, UiTheme.Accent) || !ReferenceEquals(surf, UiTheme.Surface)) { sharedOk = false; sharedDetail = "identity changed"; }
        if (UiTheme.Accent.Color != Ui.Br("#7FB4FF").Color) { sharedOk = false; sharedDetail = "accent color not mutated"; }
        Check("theme v2 brush shared", sharedOk, sharedDetail);

        string err;
        string v2Json = "{\"schema\":1,\"id\":\"test-v2\",\"name\":\"V2\",\"extends\":\"graphite\",\"surfaceAlpha\":0.9,\"radii\":{\"panel\":20,\"row\":10}," +
            "\"colors\":{\"overlay\":\"rgba(24,33,47,0.98)\",\"hoverTint\":\"rgba(255,255,255,0.06)\",\"glassRim\":\"rgba(255,255,255,0.9)\",\"surface\":\"#121C2A\"}}";
        Check("theme pack v2 tokens", ThemePacks.ParseForTest(v2Json, out err) == "test-v2" && ThemePacks.ValidateForTest(v2Json, out err), err ?? "");
        Check("theme pack bad surfaceAlpha", !ThemePacks.ValidateForTest("{\"schema\":1,\"id\":\"test-v3\",\"name\":\"T\",\"extends\":\"graphite\",\"surfaceAlpha\":1.5}", out err), "");
        string oceanJson = "{\"schema\":1,\"id\":\"ocean-sample\",\"name\":\"Ocean\",\"extends\":\"graphite\"," +
            "\"colors\":{\"accent\":\"#5AD1D6\",\"accentText\":\"#6FDDE0\",\"onAccent\":\"#06181A\",\"accentTint\":\"#123236\",\"selectedBg\":\"#172D32\"}}";
        Check("theme pack ocean extends", ThemePacks.ValidateForTest(oceanJson, out err), err ?? "");
        string saved = ThemeManager.CurrentId;
        ThemeService.Init(saved);
    }

    static void V105Tests()
    {
        PlanHint h = PlanCore.DetectNameHint("获奖证书.jpg");
        Eq("v105 cert name", "证书", h.Class);
        h = PlanCore.DetectNameHint("2024测评报告.docx");
        Eq("v105 report name", "测评报告", h.Class);
        h = PlanCore.DetectNameHint("客户端整合包.zip");
        Eq("v105 mod name", "游戏模组", h.Class);
        string err;
        Eq("v105 box norm", "学习资料", PlanCore.NormBoxName(" 学习资料 ", out err));
        PlanCore.NormBoxName("a/b", out err);
        Check("v105 box invalid", err.Length > 0, err);
        PlanCore.NormBoxName("CON", out err);
        Check("v105 box reserved", err.Length > 0, err);
        Settings s = new Settings();
        s.ShelfPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "dd_v105_not_exist_shelf");
        s.BoxMap["证书"] = "证书夹";
        s.BoxMap["学习"] = "";
        PlanTarget t = PlanCore.TargetOf("证书", s);
        Check("v105 target new", !t.Skip && t.WillCreate && t.Box == "证书夹", t.Box);
        PlanTarget t2 = PlanCore.TargetOf("学习", s);
        Check("v105 target skip map", t2.Skip, "");
        PlanTarget t3 = PlanCore.TargetOf("音频", s);
        Check("v105 target default box", !t3.Skip && t3.WillCreate && t3.Box == "音频", t3.Box);
        PlanTarget t4 = PlanCore.TargetOf("未分类", s);
        Check("v105 target skip default", t4.Skip, "");
    }

    // v106e material P1: material ids + old glass=0/1/2 back-compat mapping
    static void MaterialTests()
    {
        Settings s = new Settings();
        Eq("material default", "glass", s.Material);
        Eq("pointer fx default", 1, s.PointerFx);
        Eq("material norm upper", "glass", Settings.NormalizeMaterial(" GLASS "));
        Eq("material norm light", "acrylic", Settings.NormalizeMaterial("light"));
        Eq("material norm bad", "opaque", Settings.NormalizeMaterial("unknown-x"));
        Eq("material norm null", "opaque", Settings.NormalizeMaterial(null));
        s.Glass = 0;
        Eq("glass 0 -> material", "opaque", s.Material);
        Eq("glass 0 <- material", 0, s.Glass);
        s.Glass = 1;
        Eq("glass 1 -> material", "acrylic", s.Material);
        Eq("glass 1 <- material", 1, s.Glass);
        s.Glass = 2;
        Eq("glass 2 -> material", "glass", s.Material);
        Eq("glass 2 <- material", 2, s.Glass);
        s.Glass = 99;
        Eq("glass clamp high", 2, s.Glass);
    }

    // v105 batch 3: theme package schema v1 (pure parse/validate, no disk access)
    static void ThemePackTests()
    {
        string err;
        string okJson = "{\"schema\":1,\"id\":\"test-pack\",\"name\":\"测试主题\",\"extends\":\"graphite\"," +
            "\"colors\":{\"accent\":\"#5AD1D6\"},\"radii\":{\"card\":14}," +
            "\"background\":{\"kind\":\"gradient\",\"from\":\"#101418\",\"to\":\"#080A0E\",\"angle\":135}," +
            "\"categories\":{\"study\":\"#5FE08E\"}}";
        Eq("pack parse id", "test-pack", ThemePacks.ParseForTest(okJson, out err));
        Check("pack valid extends", ThemePacks.ValidateForTest(okJson, out err), err ?? "");
        Check("pack bad json trailing", ThemePacks.ParseForTest("{\"schema\":1} x", out err) == null, "");
        Check("pack bad schema", !ThemePacks.ValidateForTest("{\"schema\":2,\"id\":\"test-a\",\"name\":\"T\"}", out err), "");
        Check("pack bad id upper", !ThemePacks.ValidateForTest("{\"schema\":1,\"id\":\"Test-A\",\"name\":\"T\"}", out err), "");
        Check("pack reserved id", !ThemePacks.ValidateForTest("{\"schema\":1,\"id\":\"paper\",\"name\":\"T\"}", out err), "");
        Check("pack bad rgb", !ThemePacks.ValidateForTest("{\"schema\":1,\"id\":\"test-b\",\"name\":\"T\",\"colors\":{\"bg0\":\"#ff0000\"}}", out err), "");
        Check("pack bad contrast", !ThemePacks.ValidateForTest("{\"schema\":1,\"id\":\"test-c\",\"name\":\"T\",\"extends\":\"graphite\",\"colors\":{\"text1\":\"#101010\"}}", out err), "");
        Check("pack missing extends", !ThemePacks.ValidateForTest("{\"schema\":1,\"id\":\"test-d\",\"name\":\"T\",\"extends\":\"nope-missing\"}", out err), "");
        Check("pack self extends", !ThemePacks.ValidateForTest("{\"schema\":1,\"id\":\"test-e\",\"name\":\"T\",\"extends\":\"test-e\"}", out err), "");
        Check("pack bad radius", !ThemePacks.ValidateForTest("{\"schema\":1,\"id\":\"test-f\",\"name\":\"T\",\"extends\":\"graphite\",\"radii\":{\"card\":99}}", out err), "");
        Check("pack bad category", !ThemePacks.ValidateForTest("{\"schema\":1,\"id\":\"test-g\",\"name\":\"T\",\"extends\":\"graphite\",\"categories\":{\"study\":\"a/b\"}}", out err), "");
        string plain = "{\"schema\":1,\"id\":\"test-h\",\"name\":\"T\",\"colors\":{\"bg0\":\"#101014\",\"bg1\":\"#16161C\",\"bg2\":\"#1E1E26\"," +
            "\"text1\":\"#F5F5F5\",\"text2\":\"#C8C8C8\",\"text3\":\"#A0A0A0\",\"accent\":\"#66AAFF\",\"accentText\":\"#8FBEFF\"," +
            "\"onAccent\":\"#08101C\",\"accentTint\":\"#213043\",\"selectedBg\":\"#1D2C40\",\"hoverBg\":\"#1A1E26\",\"stroke\":\"#30323A\"," +
            "\"newDot\":\"#66DD88\",\"danger\":\"#FF9090\"},\"background\":{\"kind\":\"gradient\"}}";
        Check("pack valid plain", ThemePacks.ValidateForTest(plain, out err), err ?? "");
        Check("pack rgba scrim parse", ThemePacks.ParseForTest("{\"schema\":1,\"id\":\"test-i\",\"name\":\"T\",\"colors\":{\"scrim\":\"rgba(0,0,0,0.62)\"}}", out err) == "test-i", err ?? "");
        Check("pack bad scrim", !ThemePacks.ValidateForTest("{\"schema\":1,\"id\":\"test-j\",\"name\":\"T\",\"extends\":\"graphite\",\"colors\":{\"scrim\":\"rgba(0,0,0,0.1)\"}}", out err), "");
    }

    // v106f: F3 activity timeline, F4 quick panel matching, F7 smart sets encoding
    static void F3F4F7Tests()
    {
        UndoRec rMove = new UndoRec { Kind = "move", Label = "移动 1 项", From = new List<string> { "C:\\a" }, To = new List<string> { "D:\\b" } };
        UndoRec rDel = new UndoRec { Kind = "recycle", Label = "移入回收站 2 项" };
        UndoRec rRen = new UndoRec { Kind = "rename", Label = "重命名 a -> b" };
        UndoRec rCopy = new UndoRec { Kind = "copy", Label = "复制 1 项" };
        Eq("f3 kind move", "move", DrawerWindow.ActivityKindKey(rMove));
        Eq("f3 kind delete", "delete", DrawerWindow.ActivityKindKey(rDel));
        Eq("f3 kind rename", "rename", DrawerWindow.ActivityKindKey(rRen));
        Eq("f3 kind copy", "copy", DrawerWindow.ActivityKindKey(rCopy));
        List<UndoRec> all = new List<UndoRec>();
        all.Add(rMove); all.Add(rDel); all.Add(rRen); all.Add(rCopy);
        Eq("f3 filter move", 1, DrawerWindow.FilterUndoHistory(all, "move").Count);
        Eq("f3 filter delete", 1, DrawerWindow.FilterUndoHistory(all, "delete").Count);
        Eq("f3 filter all", 4, DrawerWindow.FilterUndoHistory(all, "all").Count);
        Eq("f3 filter none", 0, DrawerWindow.FilterUndoHistory(all, "compress").Count);

        SmartSet st = new SmartSet { Name = "课程报告", Tab = 1, Filter = 2, Tag = "学习", Query = "报告" };
        string enc = st.Encode();
        SmartSet de = SmartSet.Decode(enc);
        Check("f7 smartset dec name", de != null && de.Name == "课程报告", enc);
        Check("f7 smartset dec fields", de != null && de.Tab == 1 && de.Filter == 2 && de.Tag == "学习" && de.Query == "报告", enc);
        Eq("f7 smartset describe", "文件 · 文档 · #学习 · 搜「报告」", SmartSetsHelper.Describe(de));
        List<SmartSet> ss = new List<SmartSet>();
        ss.Add(st);
        Eq("f7 smartset list roundtrip", 1, SmartSetsHelper.DecodeList(SmartSetsHelper.EncodeList(ss)).Count);
        Eq("f7 smartset unique", "课程报告 (2)", SmartSetsHelper.UniqueName(ss, "课程报告"));
        Check("f7 smartset bad decode", SmartSet.Decode("bad") == null, "bad");
    }

    // v107e: local conversion helpers (pure helpers + image roundtrip)
    // v107f: Word COM 禁用（WordConversionEnabled=false）——这里只断言守卫与图片转换，绝不调用 Word COM（真起 WinWord 会弹窗卡住自检）
    static void ConvertTests(string tmp)
    {
        string doc = Path.Combine(tmp, "conv_test.docx");
        string img = Path.Combine(tmp, "conv_test.png");
        try
        {
            File.WriteAllText(doc, "x");
            using (System.Drawing.Bitmap bmp = new System.Drawing.Bitmap(4, 4))
            {
                bmp.SetPixel(0, 0, System.Drawing.Color.Red);
                bmp.Save(img, System.Drawing.Imaging.ImageFormat.Png);
            }
            Check("conv word ext", FileConverter.IsWord(doc), "");
            Check("conv word not image", !FileConverter.Supports(doc, "jpg"), "");
            Check("conv word pdf disabled", !FileConverter.WordConversionEnabled, "");
            Check("conv word pdf support off", !FileConverter.Supports(doc, "pdf"), "");
            Check("conv word canconvert off", !FileConverter.CanConvert(doc), "");
            string pguard, perr;
            bool poked = FileConverter.WordToPdf(doc, out pguard, out perr);
            Check("conv word pdf guarded", !poked && pguard == null, perr ?? "");
            Check("conv img jpg support", FileConverter.Supports(img, "jpg"), "");
            Check("conv img canconvert", FileConverter.CanConvert(img), "");
            Check("conv img pdf none", !FileConverter.Supports(img, "pdf"), "");
            Check("conv img png same skip", !FileConverter.Supports(img, "png"), "");
            string dst = FileConverter.TargetPath(doc, "pdf");
            Check("conv target pdf", dst.EndsWith("conv_test.pdf", StringComparison.OrdinalIgnoreCase), dst);
            File.WriteAllText(dst, "x");
            string dst2 = FileConverter.TargetPath(doc, "pdf");
            Check("conv target unique", dst2.EndsWith("conv_test (2).pdf", StringComparison.OrdinalIgnoreCase), dst2);
            string jpg, err;
            bool ok = FileConverter.ImageTo(img, "jpg", out jpg, out err);
            Check("conv png->jpg", ok && jpg != null && File.Exists(jpg) && new FileInfo(jpg).Length > 100, err ?? "");
        }
        finally
        {
            try { if (File.Exists(doc)) File.Delete(doc); } catch (Exception __ex) { Log.Swallow(__ex); }
            try { if (File.Exists(img)) File.Delete(img); } catch (Exception __ex) { Log.Swallow(__ex); }
            try { if (File.Exists(Path.Combine(tmp, "conv_test.pdf"))) File.Delete(Path.Combine(tmp, "conv_test.pdf")); } catch (Exception __ex) { Log.Swallow(__ex); }
            try { if (File.Exists(Path.Combine(tmp, "conv_test (2).pdf"))) File.Delete(Path.Combine(tmp, "conv_test (2).pdf")); } catch (Exception __ex) { Log.Swallow(__ex); }
            try { if (File.Exists(Path.Combine(tmp, "conv_test.jpg"))) File.Delete(Path.Combine(tmp, "conv_test.jpg")); } catch (Exception __ex) { Log.Swallow(__ex); }
        }
    }

    static readonly System.Text.StringBuilder _ioProbe = new System.Text.StringBuilder();

    static void Chk(string name, bool cond) { Check(name, cond, ""); }

    static void CanvasTests(string tmp)
    {
        string dir = System.IO.Path.Combine(tmp, "canvas");
        CanvasStore.UseDirForTest(dir);
        Eq("canvas empty app", "(0)", "(" + CanvasStore.GetFor(CanvasStore.ScopeApp).Count + ")");
        CanvasDef a = CanvasStore.Add(CanvasStore.ScopeApp, "工作");
        CanvasDef b = CanvasStore.Add(CanvasStore.ScopeApp, "娱乐");
        CanvasDef c = CanvasStore.Add(CanvasStore.ScopeApp, "工作");     // 同名 → 工作 2
        CanvasDef f = CanvasStore.Add(CanvasStore.ScopeFile, "文档");
        CanvasDef f2 = CanvasStore.Add(CanvasStore.ScopeFile, "文档");    // 同名 → 文档 2（作用域独立）
        Chk("canvas add", a != null && b != null && c != null && f != null && f2 != null);
        Eq("canvas unique app name", "工作 2", c == null ? "" : c.Name);
        Eq("canvas unique file name", "文档 2", f2 == null ? "" : f2.Name);
        Eq("canvas app count", "(3)", "(" + CanvasStore.GetFor(CanvasStore.ScopeApp).Count + ")");
        Eq("canvas file count", "(2)", "(" + CanvasStore.GetFor(CanvasStore.ScopeFile).Count + ")");
        Eq("canvas rename", "false", CanvasStore.Rename(CanvasStore.ScopeApp, a.Id, "   ").ToString().ToLower());
        CanvasStore.Rename(CanvasStore.ScopeApp, a.Id, "办公");
        Eq("canvas rename ok", "办公", CanvasStore.Find(CanvasStore.ScopeApp, a.Id).Name);

        FileItem i1 = new FileItem("C:\\demo\\a.txt", false);
        FileItem i2 = new FileItem("C:\\demo\\b.txt", false);
        FileItem i3 = new FileItem("C:\\demo\\c.txt", false);
        FileItem i4 = new FileItem("C:\\demo\\d.txt", false);
        FileItem v = FileItem.MakeVirtual("此电脑", "::{20D04FE0-3AEA-1069-A2D8-08002B30309D}");
        // v131 Shell v2: 虚拟项也参与画布（只写 canvases.json 映射，不移动磁盘），key = "::"+Name
        Eq("canvas virtual key", "::此电脑", CanvasStore.KeyOf(v));
        Eq("canvas key app path", "C:\\demo\\a.txt", CanvasStore.KeyOf(i1));
        // 应用/文件同名画布互不影响
        CanvasStore.AssignKey(CanvasStore.ScopeApp, i1.Key, f.Id);   // f 属于 file scope → 不应生效
        Eq("canvas cross scope reject", "", CanvasStore.CanvasIdOfKey(CanvasStore.ScopeApp, i1.Key));

        CanvasStore.Assign(CanvasStore.ScopeApp, i1, b.Id);          // b=娱乐
        CanvasStore.Assign(CanvasStore.ScopeApp, i2, a.Id);          // a=办公
        CanvasStore.Assign(CanvasStore.ScopeApp, i4, a.Id);
        // i3 未分组；v 虚拟不参与
        Eq("canvas of", b.Id, CanvasStore.CanvasOf(CanvasStore.ScopeApp, i1));
        Eq("canvas virtual none", "", CanvasStore.CanvasOf(CanvasStore.ScopeApp, v));
        Eq("canvas count", "(2)", "(" + CanvasStore.CountIn(CanvasStore.ScopeApp, a.Id, new List<FileItem> { i1, i2, i3, i4 }) + ")");

        List<FileItem> ordered;
        List<string> labels;
        List<string> headers;
        CanvasStore.SortByCanvas(CanvasStore.ScopeApp, new List<FileItem> { i1, i2, i3, i4 }, out ordered, out labels, out headers);
        StringBuilder ob = new StringBuilder();
        foreach (FileItem it in ordered) ob.Append(it.Name).Append(' ');
        Eq("canvas sort order", "b.txt d.txt a.txt c.txt ", ob.ToString());
        StringBuilder hb = new StringBuilder();
        foreach (string h in headers) hb.Append(h).Append('|');
        Eq("canvas sort headers", "办公|娱乐|未分组|", hb.ToString());
        Eq("canvas sort labels", "canvas:" + a.Id + ":" + b.Id + ":" + CanvasStore.FilterUngrouped,
            "canvas:" + labels[0] + ":" + labels[2] + ":" + labels[3]);

        // 往返：重新从磁盘加载
        CanvasStore.Reload();
        Eq("canvas reload defs", "(3)", "(" + CanvasStore.GetFor(CanvasStore.ScopeApp).Count + ")");
        Eq("canvas reload map", a.Id, CanvasStore.CanvasIdOfKey(CanvasStore.ScopeApp, i2.Key));
        Eq("canvas reload order", a.Id, CanvasStore.GetFor(CanvasStore.ScopeApp)[0].Id);
        Eq("canvas reload file scope untouched", "", CanvasStore.CanvasIdOfKey(CanvasStore.ScopeFile, i2.Key));

        // 排序：把 娱乐 移到最前
        CanvasStore.Move(CanvasStore.ScopeApp, b.Id, -1);
        Eq("canvas move up first", b.Id, CanvasStore.GetFor(CanvasStore.ScopeApp)[0].Id);
        CanvasStore.Reload();
        Eq("canvas move persisted", b.Id, CanvasStore.GetFor(CanvasStore.ScopeApp)[0].Id);

        // 删除画布：只解除分组
        CanvasStore.Delete(CanvasStore.ScopeApp, a.Id);
        Eq("canvas delete def removed", "(2)", "(" + CanvasStore.GetFor(CanvasStore.ScopeApp).Count + ")");
        Eq("canvas delete unassign", "", CanvasStore.CanvasIdOfKey(CanvasStore.ScopeApp, i2.Key));
        Eq("canvas delete other kept", b.Id, CanvasStore.CanvasIdOfKey(CanvasStore.ScopeApp, i1.Key));
        Chk("canvas delete keeps item key", i2.Key == "C:\\demo\\b.txt");
        Eq("canvas delete file canvases kept", "(2)", "(" + CanvasStore.GetFor(CanvasStore.ScopeFile).Count + ")");

        // 迁移（改名/移动）
        CanvasStore.MigrateKey("C:\\demo\\a.txt", "C:\\demo\\a2.txt");
        Eq("canvas migrate key", b.Id, CanvasStore.CanvasIdOfKey(CanvasStore.ScopeApp, "C:\\demo\\a2.txt"));
        Eq("canvas migrate old gone", "", CanvasStore.CanvasIdOfKey(CanvasStore.ScopeApp, "C:\\demo\\a.txt"));

        // 筛选匹配
        Chk("canvas filter all", CanvasStore.FilterMatch("", b.Id));
        Chk("canvas filter ungrouped", CanvasStore.FilterMatch(CanvasStore.FilterUngrouped, "") && !CanvasStore.FilterMatch(CanvasStore.FilterUngrouped, b.Id));
        Chk("canvas filter one", CanvasStore.FilterMatch(b.Id, b.Id) && !CanvasStore.FilterMatch(b.Id, a.Id));

        // 三块画布独立排序验证
        CanvasStore.Reorder(CanvasStore.ScopeApp, new List<string> { c.Id, b.Id });
        Eq("canvas reorder", c.Id, CanvasStore.GetFor(CanvasStore.ScopeApp)[0].Id);
        Eq("canvas reorder 2", b.Id, CanvasStore.GetFor(CanvasStore.ScopeApp)[1].Id);

        // 直接读磁盘文件检查 UTF-8 无 BOM
        byte[] raw = File.ReadAllBytes(CanvasStore.FilePath);
        Chk("canvas json no bom", raw.Length > 2 && raw[0] == (byte)'{' && raw[1] == (byte)'\n');
        string jt = Encoding.UTF8.GetString(raw);
        Chk("canvas json has name", jt.IndexOf("\"name\": \"办公\"") >= 0 || jt.IndexOf("\"name\": \"娱乐\"") >= 0);

        // 恢复真实目录（不污染用户 canvases.json）
        CanvasStore.ResetForTest();
        CanvasStore.UseDirForTest(dir);
        CanvasStore.FilterMatch("", "");   // 占位：确保 Test 路径不读写用户设置
        CanvasStore.ResetForTest();
    }

    // v236: 内置文件画布（4 块默认自带、可启停）+ 自动归类未分组文件 + 手动移出保护
    static void V236BuiltinTests(string tmp)
    {
        string dir = System.IO.Path.Combine(tmp, "v236canvas");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        CanvasStore.UseDirForTest(dir);
        Eq("v236 fresh file no builtin", 0L, (long)CanvasStore.GetFor(CanvasStore.ScopeFile).Count);
        Eq("v236 ensure adds 4", 4L, (long)CanvasStore.EnsureBuiltins());
        Eq("v236 ensure idempotent", 0L, (long)CanvasStore.EnsureBuiltins());
        List<CanvasDef> fds = CanvasStore.GetFor(CanvasStore.ScopeFile);
        Chk("v236 builtin ids", fds.Count == 4 && fds[0].Id == CanvasStore.BuiltinPhoto && fds[1].Id == CanvasStore.BuiltinDoc && fds[2].Id == CanvasStore.BuiltinMedia && fds[3].Id == CanvasStore.BuiltinArchive);
        Chk("v236 builtin names", fds.Count == 4 && fds[0].Name == "图片与照片" && fds[1].Name == "文档" && fds[2].Name == "音视频" && fds[3].Name == "压缩包");
        FileItem pic = new FileItem("C:\\demo\\pic.JPG", false);
        FileItem pdf = new FileItem("C:\\demo\\report.pdf", false);
        FileItem vid = new FileItem("C:\\demo\\clip.mp4", false);
        FileItem zip = new FileItem("C:\\demo\\pack.7z", false);
        FileItem exe = new FileItem("C:\\demo\\setup.exe", false);
        FileItem msi = new FileItem("C:\\demo\\app.msi", false);
        FileItem lnk = new FileItem("C:\\demo\\tool.lnk", false);
        FileItem dirJpg = new FileItem("C:\\demo\\photos.jpg", true);
        Eq("v236 auto photo", CanvasStore.BuiltinPhoto, CanvasStore.CanvasOf(CanvasStore.ScopeFile, pic));
        Eq("v236 auto doc", CanvasStore.BuiltinDoc, CanvasStore.CanvasOf(CanvasStore.ScopeFile, pdf));
        Eq("v236 auto media", CanvasStore.BuiltinMedia, CanvasStore.CanvasOf(CanvasStore.ScopeFile, vid));
        Eq("v236 auto archive", CanvasStore.BuiltinArchive, CanvasStore.CanvasOf(CanvasStore.ScopeFile, zip));
        Eq("v236 auto skip exe", "", CanvasStore.CanvasOf(CanvasStore.ScopeFile, exe));
        Eq("v236 auto skip msi", "", CanvasStore.CanvasOf(CanvasStore.ScopeFile, msi));
        Eq("v236 auto skip lnk", "", CanvasStore.CanvasOf(CanvasStore.ScopeFile, lnk));
        Eq("v236 auto skip dir", "", CanvasStore.CanvasOf(CanvasStore.ScopeFile, dirJpg));
        Eq("v236 auto app scope untouched", "", CanvasStore.CanvasOf(CanvasStore.ScopeApp, pic));
        List<FileItem> pool = new List<FileItem> { pic, pdf, vid, zip, exe, msi, lnk, dirJpg };
        Eq("v236 count photo", 1L, (long)CanvasStore.CountIn(CanvasStore.ScopeFile, CanvasStore.BuiltinPhoto, pool));
        Eq("v236 count ungrouped", 4L, (long)CanvasStore.CountIn(CanvasStore.ScopeFile, "", pool));
        Chk("v236 ungrouped filter", CanvasStore.FilterMatch(CanvasStore.FilterUngrouped, CanvasStore.CanvasOf(CanvasStore.ScopeFile, exe)));
        CanvasDef my = CanvasStore.Add(CanvasStore.ScopeFile, "我的照片精选");
        CanvasStore.Assign(CanvasStore.ScopeFile, pic, my.Id);
        Eq("v236 manual assignment wins", my.Id, CanvasStore.CanvasOf(CanvasStore.ScopeFile, pic));
        Eq("v236 unassign changes", "true", CanvasStore.Assign(CanvasStore.ScopeFile, pic, "").ToString().ToLower());
        Eq("v236 unassign stays ungrouped", "", CanvasStore.CanvasOf(CanvasStore.ScopeFile, pic));
        Eq("v236 unassign idempotent", "false", CanvasStore.Assign(CanvasStore.ScopeFile, pic, "").ToString().ToLower());
        CanvasStore.Reload();
        Eq("v236 sentinel persisted", "", CanvasStore.CanvasOf(CanvasStore.ScopeFile, pic));
        Eq("v236 custom def persisted", 5L, (long)CanvasStore.GetFor(CanvasStore.ScopeFile).Count);
        Chk("v236 disable doc changed", CanvasStore.SetBuiltinEnabled(CanvasStore.BuiltinDoc, false));
        Chk("v236 disable doc def gone", CanvasStore.Find(CanvasStore.ScopeFile, CanvasStore.BuiltinDoc) == null);
        Eq("v236 disable doc ungroups", "", CanvasStore.CanvasOf(CanvasStore.ScopeFile, pdf));
        CanvasStore.Reload();
        Chk("v236 disable persisted", !CanvasStore.IsBuiltinEnabled(CanvasStore.BuiltinDoc));
        Eq("v236 disable reload defs", 4L, (long)CanvasStore.GetFor(CanvasStore.ScopeFile).Count);
        string jt = Encoding.UTF8.GetString(File.ReadAllBytes(CanvasStore.FilePath));
        Chk("v236 builtinOff saved", jt.IndexOf("\"builtinOff\": [\"bi_doc\"]") >= 0);
        Chk("v236 enable doc changed", CanvasStore.SetBuiltinEnabled(CanvasStore.BuiltinDoc, true));
        Eq("v236 enable re-auto", CanvasStore.BuiltinDoc, CanvasStore.CanvasOf(CanvasStore.ScopeFile, pdf));
        Eq("v236 manual sentinel still wins", "", CanvasStore.CanvasOf(CanvasStore.ScopeFile, pic));
        CanvasStore.Delete(CanvasStore.ScopeFile, CanvasStore.BuiltinMedia);
        Chk("v236 delete builtin = disable", CanvasStore.Find(CanvasStore.ScopeFile, CanvasStore.BuiltinMedia) == null && !CanvasStore.IsBuiltinEnabled(CanvasStore.BuiltinMedia));
        CanvasStore.Delete(CanvasStore.ScopeFile, my.Id);
        Chk("v236 custom delete keeps valid canvas", CanvasStore.CanvasOf(CanvasStore.ScopeFile, pic) == "" || CanvasStore.CanvasOf(CanvasStore.ScopeFile, pic) == CanvasStore.BuiltinPhoto);
        byte[] raw = File.ReadAllBytes(CanvasStore.FilePath);
        Chk("v236 json no bom", raw.Length > 2 && raw[0] == (byte)'{' && raw[1] == (byte)'\n');
        CanvasStore.ResetForTest();
    }

    // v110: 统一动效层 Fx 的纯逻辑与空安全
    static void V110Tests()
    {
        Chk("motion tokens bound", Fx.Instant == 0 && Fx.Micro == 90 && Fx.Fast == 140 && Fx.Base == 180 && Fx.Med == 220 && Fx.Slow == 260 && Fx.Morph == 300 && Fx.MaxDuration == 350 && Fx.DurFast == Fx.Fast && Fx.DurBase == Fx.Base && Fx.DurMed == Fx.Med && Fx.DurSlow == Fx.Slow);
        Chk("motion duration clamp", Fx.Dur(9999) <= Fx.MaxDuration && Fx.Dur(-5) >= 0);
        Chk("motion stagger step", Fx.StaggerMs >= 10 && Fx.StaggerMs <= 20 && Fx.StaggerMax <= Fx.MaxDuration && Fx.StaggerRow == 12 && Fx.StaggerGroup == 10 && Fx.StaggerShelf == 20 && Fx.StaggerView == 12);
        Chk("motion stagger delay", Fx.StaggerDelay(0, 32, 160) == 0 && Fx.StaggerDelay(2, 32, 160) == 64 && Fx.StaggerDelay(99, 32, 160) == 160);
        Chk("motion reduced env off", Fx.Reduced(true, "0") && Fx.Reduced(true, "off") && Fx.Reduced(true, "false"));
        Chk("motion reduced system", Fx.Reduced(false, null) && !Fx.Reduced(true, null) && !Fx.Reduced(true, "1"));
        global::System.Windows.Rect ar0 = Fx.AnchorRight(new global::System.Windows.Rect(845, 50, 520, 900), new global::System.Windows.Rect(0, 50, 1365, 991), 0);
        global::System.Windows.Rect ar5 = Fx.AnchorRight(new global::System.Windows.Rect(845, 50, 520, 900), new global::System.Windows.Rect(0, 50, 1365, 991), 0.5);
        global::System.Windows.Rect ar1 = Fx.AnchorRight(new global::System.Windows.Rect(845, 50, 520, 900), new global::System.Windows.Rect(0, 50, 1365, 991), 1);
        Chk("motion anchor right edge", Math.Abs(ar0.Right - 1365.0) < 0.001 && Math.Abs(ar5.Right - 1365.0) < 0.001 && Math.Abs(ar1.Right - 1365.0) < 0.001);
        Chk("motion anchor right endpoints", Math.Abs(ar0.Width - 520) < 0.001 && Math.Abs(ar1.Width - 1365) < 0.001 && Math.Abs(ar1.Left) < 0.001 && Math.Abs(ar5.Width - 942.5) < 0.001);
        Chk("motion ease bounds", Fx.EaseOutCubic(0) == 0 && Math.Abs(Fx.EaseOutCubic(1) - 1) < 0.0001 && Fx.EaseInCubic(1) == 1 && Fx.Clamp01(1.7) == 1 && Fx.Clamp01(-0.2) == 0);
        Chk("motion rect lerp", Fx.LerpRect(new global::System.Windows.Rect(0, 0, 100, 100), new global::System.Windows.Rect(10, 20, 200, 300), 0.5).Width == 150);
        Chk("motion press token", Fx.PressScaleFor(true) == 0.97 && Fx.PressScaleFor(false) == 1.0);
        Chk("motion overlay tokens", Fx.OverlayCardFrom == 0.97 && Fx.OverlaySlide == 8.0 && Fx.DurOverlayIn <= Fx.MaxDuration && Fx.CloseOverlay <= 180);
        bool safeNull = true;
        try { Fx.MenuPopIn(null); Fx.StaggerCards(null, 24, 10, 180); Fx.OverlayIn(null); Fx.OverlayOut(null, 0, null); Fx.ResetSlide(null); Fx.ResetScale(null); Fx.ResetOpacity(null, 1); }
        catch (Exception) { safeNull = false; }
        Chk("motion null safe", safeNull);
    }

    // v113 P0-A: 动效 token 对齐 + reduced-motion 真开关（6 条新增断言，只增不减）
    static void V113P0ATests()
    {
        bool chain = Fx.ReducedDetailed(true, null, null, false, false) == false
            && Fx.ReducedDetailed(true, "0", null, false, false)
            && Fx.ReducedDetailed(true, null, "1", false, false)
            && Fx.ReducedDetailed(true, null, null, true, false)
            && Fx.ReducedDetailed(false, null, null, false, false)
            && Fx.ReducedDetailed(true, null, null, false, true)
            && Fx.ReducedDetailed(true, "0", "1", true, true)
            && !Fx.ReducedDetailed(true, "1", "0", false, false)
            && Fx.Reduced(true, "0") && Fx.Reduced(false, null) && !Fx.Reduced(true, null)
            && !new Settings().ReduceMotion;
        Chk("motion reduce chain", chain);
        Chk("motion close tokens", Fx.CloseDrawer == 180 && Fx.CloseOverlay == 160 && Fx.CloseWindow == 180 && Fx.ContentOut == 80 && Fx.ContentIn == 120 && Fx.ContentDelay == 40 && Fx.ScrimIn == 160 && Fx.ScrimOut == 120 && Fx.MenuIn == 140 && Fx.MenuOut == 90 && Fx.SubIn == 120 && Fx.SubOut == 80 && Fx.Theme == 260);
        Chk("motion press rebound", Fx.PressReboundAt(0) == 0.97 && Math.Abs(Fx.PressReboundAt(85) - 1.004) < 1e-9 && Math.Abs(Fx.PressReboundAt(120) - 1.0) < 1e-9 && Fx.PressReboundAt(60) <= 1.02 && Fx.PressReboundAt(85) <= 1.02 && Fx.PressReboundAt(-5) == 0.97 && Fx.PressReboundAt(999) == 1.0);
        Chk("motion drawer geometry", Fx.DrawerSlidePx == 40.0 && Fx.DrawerCloseX == 40.0 && Fx.DrawerContentSlideY == 10.0);
        Chk("motion overlay close scale", Fx.OverlayOutCardTo == 0.98);
        Chk("motion window tokens", Fx.WindowInFrom == 0.985 && Fx.WindowInY == 8.0 && Fx.WindowOutTo == 0.985 && Fx.CloseWindow == 180);
    }

    // v111-hotfix: 截图可见性策略 / AppBar 不再预留工作区 / 工作台目标尺寸
    static void V111Tests()
    {
        Settings s0 = new Settings();
        Chk("hideInCapture default visible", !s0.HideInCapture);
        Chk("capture policy steady", CapturePolicy.SteadyAffinity(false) == CapturePolicy.WDA_NONE && CapturePolicy.SteadyAffinity(true) == CapturePolicy.WDA_EXCLUDEFROMCAPTURE);
        Chk("capture policy per-frame toggle", CapturePolicy.NeedsPerFrameToggle(false) && !CapturePolicy.NeedsPerFrameToggle(true));
        Chk("capture policy moments", CapturePolicy.CaptureMomentAffinity(false) == CapturePolicy.WDA_EXCLUDEFROMCAPTURE && CapturePolicy.AfterCaptureAffinity(false) == CapturePolicy.WDA_NONE && CapturePolicy.AfterCaptureAffinity(true) == CapturePolicy.WDA_EXCLUDEFROMCAPTURE);
        Chk("capture policy external visible", CapturePolicy.VisibleToExternalCapture(false) && !CapturePolicy.VisibleToExternalCapture(true));
        Chk("appbar disabled", !AppBar.Active && AppBar.ReservedWidthPx == 0);
        Chk("appbar reserve noop", !AppBar.Reserve(null) && !AppBar.Active);
        global::System.Windows.Rect wa = AppBar.WorkAreaFor(null);
        global::System.Windows.Rect real = global::System.Windows.SystemParameters.WorkArea;
        Chk("appbar workarea exact", Math.Abs(wa.Width - real.Width) < 0.01 && Math.Abs(wa.Right - real.Right) < 0.01);
        Chk("appbar scale positive", AppBar.ScaleOfHandle(IntPtr.Zero) > 0.1);
        global::System.Windows.Rect wbRef = DrawerWindow.WbTargetRect(new global::System.Windows.Rect(0, 0, 2048, 1152), 2047, 55);
        Chk("workbench design size 1365x991", Math.Abs(wbRef.Width - 1365) < 0.01 && Math.Abs(wbRef.Height - 991) < 0.01);
        // v114-hover-dock: 工作台右缘贴齐工作区右边界（right=wa.Right=2048），不再右侧留 48 DIP；顶/底 ≥48，左缘随宽度（123）
        Chk("workbench right flush workarea", Math.Abs(wbRef.Right - 2048.0) < 0.01 && Math.Abs(wbRef.Left - 683.0) < 0.01 && Math.Abs(wbRef.Top - 55.0) < 0.01);
        Chk("workbench top/bottom margin >=48", wbRef.Left >= 47.99 && wbRef.Top >= 47.99 && wbRef.Bottom <= 1104.01 && wbRef.Right <= 2048.01);
        global::System.Windows.Rect wbSmall = DrawerWindow.WbTargetRect(new global::System.Windows.Rect(0, 0, 1366, 768), 1366, 55);
        Chk("workbench small fits workarea", wbSmall.Left >= 47.99 && Math.Abs(wbSmall.Right - 1366.0) < 0.01 && wbSmall.Top >= 47.99 && wbSmall.Bottom <= 768 - 48 + 0.01);
        global::System.Windows.Rect wbBig = DrawerWindow.WbTargetRect(new global::System.Windows.Rect(0, 0, 2560, 1440), 2559, 55);
        Chk("workbench floor >=1365x991", wbRef.Width >= 1365 && wbRef.Height >= 991 && wbBig.Width >= 1365 && wbBig.Height >= 991);
    }

    // v114-hover-dock: 悬停 Dock（图标放大 + 同行挤压）数值探针 + 工作台右缘贴齐工作区自检
    static void V114Tests()
    {
        double sc, back, sibDx;
        DrawerWindow.HoverDockProbe(out sc, out back, out sibDx);
        Check("hoverdock icon scale 1.10", Math.Abs(sc - 1.10) < 0.001, "scale=" + sc);
        Check("hoverdock icon restore 1.0", Math.Abs(back - 1.0) < 0.001, "back=" + back);
        Check("hoverdock no neighbor shift", Math.Abs(sibDx) < 0.001, "dx=" + sibDx);
        Chk("hoverdock timing 140-180ms", DrawerWindow.HoverDockInMs >= 140 && DrawerWindow.HoverDockInMs <= 180 && DrawerWindow.HoverDockOutMs >= 140 && DrawerWindow.HoverDockOutMs <= 180);
        global::System.Windows.Rect wa = new global::System.Windows.Rect(0, 0, 2048, 1152);
        global::System.Windows.Rect wbRef = DrawerWindow.WbTargetRect(wa, 2047, 55);
        Check("workbench target right=2048 left=683 top=55", Math.Abs(wbRef.Right - wa.Right) < 0.01 && Math.Abs(wbRef.Left - 683.0) < 0.01 && Math.Abs(wbRef.Top - 55.0) < 0.01, "left=" + wbRef.Left + " top=" + wbRef.Top + " right=" + wbRef.Right);
        global::System.Windows.Rect wbFull = DrawerWindow.WbTargetRect(new global::System.Windows.Rect(0, 0, 2560, 1440), 2560, 55);
        Check("workbench 2560x1440 right=2560 1365x991", Math.Abs(wbFull.Right - 2560.0) < 0.01 && Math.Abs(wbFull.Width - 1365.0) < 0.01 && Math.Abs(wbFull.Height - 991.0) < 0.01 && Math.Abs(wbFull.Top - 55.0) < 0.01, "left=" + wbFull.Left + " top=" + wbFull.Top + " " + wbFull.Width + "x" + wbFull.Height);
        global::System.Windows.Rect waOff = new global::System.Windows.Rect(1920, 40, 1600, 900);
        global::System.Windows.Rect wbOff = DrawerWindow.WbTargetRect(waOff, 2500, 80);
        Check("workbench offset workarea flush right", Math.Abs(wbOff.Right - waOff.Right) < 0.01 && wbOff.Left >= waOff.Left - 0.01 && wbOff.Top >= waOff.Top + 47.99 && wbOff.Bottom <= waOff.Bottom - 47.99, "left=" + wbOff.Left + " right=" + wbOff.Right);
        global::System.Windows.Rect wbTiny = DrawerWindow.WbTargetRect(new global::System.Windows.Rect(0, 0, 800, 600), 800, 55);
        Check("workbench tiny not out of bounds", wbTiny.Left >= -0.01 && wbTiny.Right <= 800.01 && wbTiny.Top >= -0.01 && wbTiny.Bottom <= 600.01, wbTiny.Width + "x" + wbTiny.Height + " left=" + wbTiny.Left);
    }

    // v116-hover-clean: 悬停外观设置（悬停放大档位 / 挤压邻项开关）+ 快速面板入口撤除
    static void V116Tests()
    {
        Settings def = new Settings();
        Eq("hoverScale default 2", 2L, (long)def.HoverScale);
        global::System.Reflection.BindingFlags allF = global::System.Reflection.BindingFlags.Instance | global::System.Reflection.BindingFlags.NonPublic | global::System.Reflection.BindingFlags.Public | global::System.Reflection.BindingFlags.Static;
        Check("hoverPush removed from settings", typeof(Settings).GetField("HoverPush", allF) == null && typeof(Settings).GetMethod("NormalizeHoverPush", allF) == null, "Settings.HoverPush/NormalizeHoverPush");
        Check("hover push impl present", typeof(HoverDockController).GetMethod("DockShiftOf", allF) != null && typeof(HoverDockController).GetMethod("DockPlan", allF) != null, "HoverDockController.DockShiftOf/DockPlan");
        double sc, shift;
        DrawerWindow.HoverDockPlanProbe(2, out sc, out shift);
        Check("hoverdock mode2 lift 1.10 no shift", Math.Abs(sc - 1.10) < 0.001 && Math.Abs(shift) < 0.001, "sc=" + sc + " shift=" + shift);
        DrawerWindow.HoverDockPlanProbe(1, out sc, out shift);
        Check("hoverdock mode1 static 1.0 no shift", Math.Abs(sc - 1.0) < 0.001 && Math.Abs(shift) < 0.001, "sc=" + sc + " shift=" + shift);
        DrawerWindow.HoverDockPlanProbe(3, out sc, out shift);
        Check("hoverdock mode3 dock 1.26 shift 10", Math.Abs(sc - 1.26) < 0.001 && Math.Abs(shift - 10.0) < 0.001, "sc=" + sc + " shift=" + shift);
        DrawerWindow.HoverDockPlanProbe(0, out sc, out shift);
        Check("hoverdock legacy 0 clamps to static", Math.Abs(sc - 1.0) < 0.001 && shift == 0.0, "sc=" + sc + " shift=" + shift);
        Eq("hoverScale clamp low", 1L, (long)Settings.NormalizeHoverScale(-5));
        Eq("hoverScale clamp high", 3L, (long)Settings.NormalizeHoverScale(9));
        Check("hoverdock scale map", Math.Abs(DrawerWindow.HoverDockScaleOf(1) - 1.0) < 0.001 && Math.Abs(DrawerWindow.HoverDockScaleOf(2) - 1.10) < 0.001 && Math.Abs(DrawerWindow.HoverDockScaleOf(3) - 1.26) < 0.001, "1.0/1.10/1.26");
        Check("hoverdock mode3 lift and neighbors", Math.Abs(HoverDockController.LiftOf(3) - 9.0) < 0.001 && Math.Abs(HoverDockController.LiftOf(2) - 4.0) < 0.001 && HoverDockController.LiftOf(1) == 0.0 && Math.Abs(HoverDockController.DockShiftOf(3, 2) - 4.0) < 0.001 && Math.Abs(HoverDockController.DockShiftOf(3, 3) - 1.5) < 0.001, "lift/shift");
        Check("hoverdock dwell gating", !HoverDockController.DwellReady(100, 100) && HoverDockController.DwellReady(120, 120), "dwell");
    }

    // v118-hover-all-views / v235-hoverrow-smooth: 单行/双行悬停放大（全部视图启用 + v235 平滑布局插值、统一 44→46→48 图标中心栏、悬停抑制指针光晕、无变换/Effect、不挤压、受设置开关、可取消）
    static void V118Tests()
    {
        bool thumbIsCell, iconIsImg, allModes;
        double tsc, tback;
        DrawerWindow.HoverDockRowTargetProbe(out thumbIsCell, out iconIsImg, out tsc, out tback, out allModes);
        Check("hover all views enabled 0-3", allModes, "grid/row1/row2/compact");
        Check("hover row target thumb uses cell", thumbIsCell, "rowThumb -> 34px Border cell");
        Check("hover row target icon uses image", iconIsImg, "icon row -> Image");
        Check("hover row thumb scale 1.10", Math.Abs(tsc - 1.10) < 0.001, "scale=" + tsc);
        Check("hover row thumb restore 1.0", Math.Abs(tback - 1.0) < 0.001, "back=" + tback);
        Check("hover row thumb column fits 1.26x", DrawerWindow.HoverDockRowThumbColumn >= 34.0 * DrawerWindow.HoverDockScale && DrawerWindow.HoverDockRowThumbColumn < 46.0, "col=" + DrawerWindow.HoverDockRowThumbColumn);

        double sc, shift;
        DrawerWindow.HoverDockViewPlanProbe(DrawerWindow.HoverDockViewRow, 2, out sc, out shift);
        Check("hover row mode2 icon lift 1.10 no shift", Math.Abs(sc - 1.10) < 0.001 && Math.Abs(shift) < 0.001, "sc=" + sc + " shift=" + shift);
        DrawerWindow.HoverDockViewPlanProbe(DrawerWindow.HoverDockViewRow, 1, out sc, out shift);
        Check("hover row mode1 static 1.0 no shift", Math.Abs(sc - 1.0) < 0.001 && Math.Abs(shift) < 0.001, "sc=" + sc + " shift=" + shift);
        DrawerWindow.HoverDockViewPlanProbe(DrawerWindow.HoverDockViewRow, 3, out sc, out shift);
        Check("hover row mode3 dock row 1.16 push 6", Math.Abs(sc - 1.16) < 0.001 && Math.Abs(shift - 6.0) < 0.001, "sc=" + sc + " shift=" + shift);
        bool rowTransformUnset, rowEffectUnset, rowSkinApplied;
        int rowResetLevel;
        double rowWStd, rowWLight, rowFontStd, rowFontLight, rowIconStd, rowIconLight;
        DrawerWindow.HoverDockRowLayoutProbe(out rowTransformUnset, out rowEffectUnset, out rowSkinApplied, out rowResetLevel, out rowWStd, out rowWLight, out rowFontStd, out rowFontLight, out rowIconStd, out rowIconLight);
        Check("hover row layout no render transform/effect", rowTransformUnset && rowEffectUnset, "transformUnset=" + rowTransformUnset + " effectUnset=" + rowEffectUnset);
        Check("hover row layout skin applies and resets", rowSkinApplied && rowResetLevel == 0, "applied=" + rowSkinApplied + " reset=" + rowResetLevel);
        Check("hover row layout width 440.8/380", Math.Abs(rowWStd - 440.8) < 0.01 && Math.Abs(rowWLight - 380.0) < 0.01 && Math.Abs(DrawerWindow.HoverDockRowWidthOf(2) - 380.0) < 0.01, "std=" + rowWStd + " mode2=" + rowWLight);
        Check("hover row layout font 14.5/12", Math.Abs(rowFontStd - 14.5) < 0.001 && Math.Abs(rowFontLight - 12.0) < 0.001 && Math.Abs(DrawerWindow.HoverDockRowFontNameOf(2) - 12.0) < 0.001 && Math.Abs(DrawerWindow.HoverDockRowFontMetaOf(3) - 12.5) < 0.001 && Math.Abs(DrawerWindow.HoverDockRowFontSubOf(3) - 13.5) < 0.001, "name=" + rowFontStd + "/" + rowFontLight);
        Check("hover row layout icon 28/22 + height 56/80 + thumb 42", Math.Abs(rowIconStd - 28.0) < 0.001 && Math.Abs(rowIconLight - 22.0) < 0.001 && Math.Abs(DrawerWindow.HoverDockRowHeightOf(false, 3) - 56.0) < 0.001 && Math.Abs(DrawerWindow.HoverDockRowHeightOf(true, 3) - 80.0) < 0.001 && Math.Abs(DrawerWindow.HoverDockRowThumbSizeOf(3) - 42.0) < 0.001, "icon=" + rowIconStd + "/" + rowIconLight);
        Check("hover row layout icon column 44/56", Math.Abs(DrawerWindow.HoverDockRowIconColAt(3, 1.0) - 56.0) < 0.001 && Math.Abs(DrawerWindow.HoverDockRowIconColAt(2, 1.0) - 44.0) < 0.001 && Math.Abs(DrawerWindow.HoverDockRowIconColOf(3) - 56.0) < 0.001, "col");
        double rowMidW, rowMidFont, rowMidIcon, rowMidCol, rowMidH, rowMidEase;
        DrawerWindow.HoverDockRowSmoothProbe(out rowMidW, out rowMidFont, out rowMidIcon, out rowMidCol, out rowMidH, out rowMidEase);
        Check("hover row smooth half 410.4/13.25/25/50/50", Math.Abs(rowMidW - 410.4) < 0.01 && Math.Abs(rowMidFont - 13.25) < 0.001 && Math.Abs(rowMidIcon - 25.0) < 0.001 && Math.Abs(rowMidCol - 50.0) < 0.001 && Math.Abs(rowMidH - 50.0) < 0.001, "w=" + rowMidW + " font=" + rowMidFont + " icon=" + rowMidIcon + " col=" + rowMidCol + " h=" + rowMidH);
        Check("hover row smooth ease-out half 0.875", Math.Abs(rowMidEase - 0.875) < 0.0001, "ease=" + rowMidEase);
        Check("hover row smooth ease-in-out symmetric", Math.Abs(DrawerWindow.HoverDockEaseInOut(0.5) - 0.5) < 0.0001 && Math.Abs(DrawerWindow.HoverDockEaseInOut(0.25) - 0.0625) < 0.0001 && Math.Abs(DrawerWindow.HoverDockEaseInOut(0.75) - 0.9375) < 0.0001, "ease-in-out");
        Check("hover row halo suppress/restore", Math.Abs(GlassLive.HaloTarget(true, 2, true, true)) < 0.0001 && Math.Abs(GlassLive.HaloTarget(true, 1, true, true)) < 0.0001 && Math.Abs(GlassLive.HaloTarget(true, 2, true, false) - 1.0) < 0.0001 && Math.Abs(GlassLive.HaloTarget(true, 1, true, false) - 0.62) < 0.0001 && Math.Abs(GlassLive.HaloTarget(false, 2, true, false)) < 0.0001, "suppress/restore");
        Check("hover row scale map 1.0/1.0/1.16", Math.Abs(DrawerWindow.HoverDockRowScaleOf(1) - 1.0) < 0.001 && Math.Abs(DrawerWindow.HoverDockRowScaleOf(2) - 1.0) < 0.001 && Math.Abs(DrawerWindow.HoverDockRowScaleOf(3) - 1.16) < 0.001, "1.0/1.0/1.16");
        double rowBack = HoverDockController.EaseOutBack(0.5, HoverDockController.RowBackOf(3));
        double rowOverW = HoverDockController.RowWidthAt(3, rowBack);
        double rowOverH = HoverDockController.RowHeightAt(true, 3, rowBack);
        Check("hover row spring overshoot fits slot", rowBack > 1.02 && rowBack < 1.10 && rowOverW + 4.0 <= 464.0 && rowOverH <= 92.0, "back=" + rowBack + " w=" + rowOverW + " h=" + rowOverH);
        Check("hover row timing 300/220", DrawerWindow.HoverDockRowInMs == 300 && DrawerWindow.HoverDockRowOutMs == 220, "in=" + DrawerWindow.HoverDockRowInMs + " out=" + DrawerWindow.HoverDockRowOutMs);
        DrawerWindow.HoverDockViewPlanProbe(DrawerWindow.HoverDockViewCard, 3, out sc, out shift);
        Check("hover card mode3 dock 1.26 shift 10", Math.Abs(sc - 1.26) < 0.001 && Math.Abs(shift - 10.0) < 0.001, "sc=" + sc + " shift=" + shift);
        DrawerWindow.HoverDockViewPlanProbe(DrawerWindow.HoverDockViewWb, 3, out sc, out shift);
        Check("hover wb mode3 dock 1.26 shift 10", Math.Abs(sc - 1.26) < 0.001 && Math.Abs(shift - 10.0) < 0.001, "sc=" + sc + " shift=" + shift);

        double iconAfter;
        DrawerWindow.HoverDockCancelProbe(out iconAfter);
        Check("hover cancel resets icon", Math.Abs(iconAfter - 1.0) < 0.001, "icon=" + iconAfter);
    }

    // v119-iconpreview: 图标缓存线程安全 / 失败不缓存 / 旧格式 .doc 走注册表关联的真实 Word 图标
    static void V119Tests(string tmp)
    {
        string dir = Path.Combine(tmp, "v119-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(dir);
            string txt = Path.Combine(dir, "v119-note.txt");
            string doc = Path.Combine(dir, "v119-old.doc");
            string docx = Path.Combine(dir, "v119-new.docx");
            File.WriteAllText(txt, "hello v119");
            File.WriteAllText(doc, "x");
            File.WriteAllText(docx, "x");

            global::System.Windows.Media.Imaging.BitmapSource a = Icons.Get(txt);
            global::System.Windows.Media.Imaging.BitmapSource b = Icons.Get(txt);
            Check("icons get txt non-null", a != null, a == null ? "null" : (a.PixelWidth + "x" + a.PixelHeight));
            Check("icons get idempotent", a != null && object.ReferenceEquals(a, b), "same=" + object.ReferenceEquals(a, b));
            Check("icons get frozen", a != null && a.IsFrozen, a == null ? "null" : ("frozen=" + a.IsFrozen));

            // 并发命中缓存：4 线程 × 12 次，全部拿到同一冻结实例、不抛异常（旧 _cache 无锁）
            global::System.Windows.Media.Imaging.BitmapSource[] got = new global::System.Windows.Media.Imaging.BitmapSource[4];
            Exception[] errs = new Exception[4];
            object gate = new object();
            System.Threading.Thread[] ts = new System.Threading.Thread[4];
            for (int i = 0; i < 4; i++)
            {
                int slot = i;
                ts[i] = new System.Threading.Thread(delegate()
                {
                    try
                    {
                        for (int k = 0; k < 12; k++)
                        {
                            global::System.Windows.Media.Imaging.BitmapSource x = Icons.Get(txt);
                            lock (gate) { got[slot] = x; }
                        }
                    }
                    catch (Exception ex) { lock (gate) { errs[slot] = ex; } }
                });
                ts[i].IsBackground = true;
                ts[i].Start();
            }
            for (int i = 0; i < 4; i++) ts[i].Join();
            bool noErr = true;
            for (int i = 0; i < errs.Length; i++) if (errs[i] != null) noErr = false;
            Check("icons concurrent get no exception", noErr, noErr ? "4x12" : "exception");
            bool allSame = true;
            bool allNonNull = true;
            for (int i = 0; i < got.Length; i++)
            {
                if (got[i] == null) allNonNull = false;
                else if (!object.ReferenceEquals(got[i], a)) allSame = false;
            }
            Check("icons concurrent get stable", allNonNull && allSame, "nonNull=" + allNonNull + " same=" + allSame);

            // 并发 Forget + Get（另一扩展名 key）：旧实现无锁 Remove 可能抛/损坏字典
            Exception forgetErr = null;
            System.Threading.Thread[] fs = new System.Threading.Thread[2];
            for (int i = 0; i < 2; i++)
            {
                int slot = i;
                fs[i] = new System.Threading.Thread(delegate()
                {
                    try
                    {
                        for (int k = 0; k < 20; k++)
                        {
                            if (slot == 0) Icons.Forget(docx);
                            else
                            {
                                global::System.Windows.Media.Imaging.BitmapSource x = Icons.Get(docx);
                                if (x == null) throw new InvalidOperationException("null icon");
                            }
                        }
                    }
                    catch (Exception ex) { lock (gate) { if (forgetErr == null) forgetErr = ex; } }
                });
                fs[i].IsBackground = true;
                fs[i].Start();
            }
            for (int i = 0; i < 2; i++) fs[i].Join();
            Check("icons concurrent forget/get safe", forgetErr == null, forgetErr == null ? "2x20" : (forgetErr.GetType().Name + ": " + forgetErr.Message));

            Icons.Forget(txt);
            global::System.Windows.Media.Imaging.BitmapSource c = Icons.Get(txt);
            Check("icons forget then reget non-null", c != null, c == null ? "null" : (c.PixelWidth + "x" + c.PixelHeight));

            // 旧版 .doc：本机 Shell 只回通用空白页（iIcon=0），必须走注册表 DefaultIcon 取到真 Word 图标
            global::System.Windows.Media.Imaging.BitmapSource oldDoc = Icons.Get(doc);
            int docMin = MinOpaqueLum(oldDoc);
            Check("icons doc non-null", oldDoc != null, oldDoc == null ? "null" : (oldDoc.PixelWidth + "x" + oldDoc.PixelHeight));
            Check("icons doc real not generic page", oldDoc != null && docMin < 80, "minLum=" + docMin + " generic>=100");
            Check("icons assoc fallback doc available", Icons.AssocIconAvailable(".doc"), "HKCR .doc DefaultIcon ExtractIcon");
            global::System.Windows.Media.Imaging.BitmapSource newDoc = Icons.Get(docx);
            Check("icons docx non-null", newDoc != null, newDoc == null ? "null" : (newDoc.PixelWidth + "x" + newDoc.PixelHeight));
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (Exception __ex) { Log.Swallow(__ex); }
        }
    }

    static int MinOpaqueLum(global::System.Windows.Media.Imaging.BitmapSource src)
    {
        if (src == null) return 999;
        global::System.Windows.Media.Imaging.FormatConvertedBitmap bgra = new global::System.Windows.Media.Imaging.FormatConvertedBitmap(src, global::System.Windows.Media.PixelFormats.Bgra32, null, 0);
        int w = bgra.PixelWidth;
        int h = bgra.PixelHeight;
        byte[] px = new byte[w * h * 4];
        bgra.CopyPixels(px, w * 4, 0);
        int min = 255;
        for (int i = 0; i + 3 < px.Length; i += 4)
        {
            if (px[i + 3] < 200) continue;
            int lum = (int)(0.114 * px[i] + 0.587 * px[i + 1] + 0.299 * px[i + 2]);
            if (lum < min) min = lum;
        }
        return min;
    }

    // v121 B3: 标准抽屉 520x900 + 宽度三档 460/520/600 + 归一化
    static void V121B3Tests()
    {
        Chk("drawer size tokens", Ui.DrawerWidth == 520 && Ui.DrawerHeight == 900 && Ui.DrawerWidthCompact == 460 && Ui.DrawerWidthWide == 600);
        Settings dwDefault = new Settings();
        Eq("drawer width default 520", 520, dwDefault.DrawerWidth);
        Eq("drawer width normalize 460", 460, Settings.NormalizeDrawerWidth(460));
        Eq("drawer width normalize 600", 600, Settings.NormalizeDrawerWidth(600));
        Eq("drawer width invalid 480 -> 520", 520, Settings.NormalizeDrawerWidth(480));
        Eq("drawer width zero -> 520", 520, Settings.NormalizeDrawerWidth(0));
        Eq("drawer width negative -> 520", 520, Settings.NormalizeDrawerWidth(-7));
        Eq("drawer width physical 520@1.25", 650, (int)Math.Round(Settings.NormalizeDrawerWidth(520) * 1.25));
        Eq("drawer width physical 460@1.25", 575, (int)Math.Round(Settings.NormalizeDrawerWidth(460) * 1.25));
        Eq("drawer width physical 600@1.25", 750, (int)Math.Round(Settings.NormalizeDrawerWidth(600) * 1.25));
        Eq("drawer height fits workarea 1152", 900, (int)Math.Min(Ui.DrawerHeight, 1152 - 110));
    }

    // v121 B3 状态语言：焦点环样式 / hover tint / 选中 token / 动效时长
    static void V121B3StateTests()
    {
        global::System.Windows.Style fr = Ui.FocusRingStyle();
        Chk("state focus ring style", fr != null && fr.Setters.Count > 0);
        global::System.Windows.Media.SolidColorBrush ht = UiTheme.HoverTint as global::System.Windows.Media.SolidColorBrush;
        Chk("state hover tint alpha", ht != null && ht.Color.A >= 8 && ht.Color.A <= 40);
        global::System.Windows.Media.SolidColorBrush sb = UiTheme.SelectedBg as global::System.Windows.Media.SolidColorBrush;
        global::System.Windows.Media.SolidColorBrush ac = UiTheme.Accent as global::System.Windows.Media.SolidColorBrush;
        Chk("state selected tokens", sb != null && ac != null && sb.Color != ac.Color);
        Chk("state hover durations", 110 <= Fx.Fast && 90 <= Fx.Fast && Fx.Fast <= 160);
    }

    // v123 C2 覆盖层统一：488 宽 / Scrim token / 动效 token
    static void V123OverlayTests()
    {
        Eq("overlay width 488", 488, (int)Ui.OverlayWidth);
        ThemeSpec gs = ThemeManager.FindBuiltin("graphite");
        int sa = gs == null ? 0 : ThemeManager.AlphaOfHex(gs.Scrim);
        Chk("overlay scrim alpha 110..220", sa >= 110 && sa <= 220);
        Chk("overlay fx durations", Fx.DurOverlayIn == Fx.Med && Fx.DurOverlayOut == Fx.CloseOverlay && Fx.CloseOverlay <= Fx.MaxDuration);
        Chk("overlay close fade tokens", Fx.ScrimOut >= 90 && Fx.ScrimOut <= Fx.CloseOverlay);
    }

    // v125 S4：主题/材质进程内切换（crossfade 260ms / 降级开关 / 面层 API）
    static void V125LiveSwitchTests()
    {
        System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        Chk("live theme method", typeof(DrawerWindow).GetMethod("TryLiveTheme", flags) != null);
        Chk("live material method", typeof(DrawerWindow).GetMethod("TryLiveMaterial", flags) != null);
        Chk("live surface apis", typeof(GlassLive).GetMethod("ApplySurfaceTheme") != null && typeof(ThemeBackground).GetMethod("EnsureLayer") != null);
        string orig = Environment.GetEnvironmentVariable("DESKDRAWER_NO_LIVE_SWITCH");
        try
        {
            Environment.SetEnvironmentVariable("DESKDRAWER_NO_LIVE_SWITCH", "1");
            Chk("live switch kill switch", DrawerWindow.LiveSwitchBlocked());
        }
        finally { Environment.SetEnvironmentVariable("DESKDRAWER_NO_LIVE_SWITCH", orig); }
        Chk("live crossfade tokens", Fx.Theme == 260 && Fx.Theme <= Fx.MaxDuration && Fx.Dur(Fx.Theme) <= Fx.Theme);
    }

    // v130 hotfix A #1：卡片名称排版（网格/紧凑）常量与断行规则（纯逻辑，不启动 UI）
    static double FakeMeasure(string s)
    {
        double w = 0;
        if (s == null) return 0;
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c == ' ') w += 3;
            else if (c == '\n') w += 0;
            else if (c >= 0x4E00 && c <= 0x9FFF) w += 11;
            else w += 6;
        }
        return w;
    }

    static void V130LabelTests()
    {
        // —— 常量与保留回退的布局预算 ——
        // v131 Shell v2：卡片 108×116、列距 16、内容边距 20（460 档 96/12）；标签 12/16 Semibold
        Eq("card grid width 108", 108, (int)CardLabel.GridCardWidth);
        Eq("card grid slot 124", 124, (int)CardLabel.GridItemWidth);
        Eq("card grid margin h 8", 8, (int)CardLabel.GridCardMarginH);
        Eq("card grid label width 100", 100, (int)CardLabel.GridLabelWidth);
        Eq("card compact slot 76", 76, (int)CardLabel.CompactItemWidth);
        Chk("card label font 12", CardLabel.GridLabelSize == Ui.FsLabel && CardLabel.CompactLabelSize == Ui.FsCaption && CardLabel.GridLabelSize >= 12);
        // v131：尺寸档位由 CardLabel.Metrics 纯函数给出（520 档 480 满宽 4 列；460 档 420 4 列；600 档 480 居中 4 列）
        CardLabel.GridMetrics gm520 = CardLabel.Metrics(520 - 40);
        CardLabel.GridMetrics gm460 = CardLabel.Metrics(460 - 40);
        CardLabel.GridMetrics gm600 = CardLabel.Metrics(600 - 40);
        Chk("card grid 520 dip 4 cols", gm520.Columns == 4 && gm520.CardWidth == 108 && gm520.Gap == 16 && gm520.ContentWidth == 480);
        Chk("card grid 460 dip 4 cols", gm460.Columns == 4 && gm460.CardWidth == 96 && gm460.Gap == 12 && gm460.ContentWidth == 420);
        Chk("card grid 600 dip 4 cols centered", gm600.Columns == 4 && gm600.ContentWidth == 480 && gm600.ContentWidth < (600 - 40));
        Chk("card grid label fits card", CardLabel.GridLabelWidth <= CardLabel.GridCardWidth - CardLabel.GridCardBorder * 2 + 0.01);
        Chk("card compact label fits card", CardLabel.CompactLabelWidth <= CardLabel.CompactCardWidth - CardLabel.CompactCardBorder * 2 + 0.01);

        // —— token 切分：英文整词、中文逐字、后缀 .url 贴前字 ——
        System.Collections.Generic.List<string> tk = CardLabel.DebugTokens("Phasmophobia 恐鬼症.url");
        Eq("card token count phasmophobia", 4, tk.Count);
        Eq("card token word intact", "Phasmophobia", tk[0]);
        Eq("card token suffix attached", "症.url", tk[3]);
        System.Collections.Generic.List<string> pr = CardLabel.DebugTokens("edclub 打字练习");
        Eq("card token edclub", "edclub", pr[0]);

        // —— 固定测宽（不依赖机器字体）：三例用户截图中的退化名称 ——
        // v131：中英混排整行占宽 >80% 时沿中英边界分成两行（edclub / 打字练习）
        CardLabel.LabelLayout a = CardLabel.Layout("edclub 打字练习", CardLabel.GridLabelWidth, CardLabel.GridLabelSize, FakeMeasure);
        Eq("card edclub mixed line1", "edclub", a.Line1);
        Eq("card edclub mixed line2", "打字练习", a.Line2);
        Chk("card edclub no orphan", !a.SingleLine && !a.Truncated && a.Line2.Length > 1);
        // 合成测宽下取 80 宽：72+3+11=86 > 80 → 整词换行（真实字体 87 宽也得到同样断点，见下方 real 断言）
        CardLabel.LabelLayout b = CardLabel.Layout("Phasmophobia 恐鬼症.url", 80, 11, FakeMeasure);
        Eq("card phasmophobia whole word line", "Phasmophobia", b.Line1);
        Eq("card phasmophobia suffix line", "恐鬼症.url", b.Line2);
        Chk("card phasmophobia not truncated", !b.Truncated && b.Line2.Length >= 2);
        Chk("card no mid-word break", b.Line1.IndexOf("Phasmophob") == 0 && b.Line1.Length == "Phasmophobia".Length);
        // MCHOSE HUB(60) / Ready or Not.url(88) 在 87 宽下：前者一行、后者在空格处折行
        CardLabel.LabelLayout c = CardLabel.Layout("MCHOSE HUB", 87, 11, FakeMeasure);
        Eq("card mchose one line", "MCHOSE HUB", c.Line1);
        CardLabel.LabelLayout d = CardLabel.Layout("Ready or Not.url", 87, 11, FakeMeasure);
        Eq("card ready line1", "Ready or", d.Line1);
        Eq("card ready line2", "Not.url", d.Line2);

        // —— 第二行不留 1 个孤字：能配平则把上一行末 token 挪下来 ——
        // 宽 87：abcdefgh(48)+klmno(30)=81 ≤87，+中(space+11)→95 >87 → 初排 line2="中"，配平后 line1=abcdefgh / line2="klmno 中"
        CardLabel.LabelLayout e = CardLabel.Layout("abcdefgh klmno 中", 87, 11, FakeMeasure);
        Eq("card orphan rebalance line1", "abcdefgh", e.Line1);
        Eq("card orphan rebalance line2", "klmno 中", e.Line2);
        Chk("card orphan none", !e.Truncated && e.DisplayText != "abcdefgh klmno\n中");

        // —— 配不平（第一行只有一个 token）→ 退回单行省略号，绝不出现孤字行 ——
        // 13 个 W = 78 宽（单个 token 已占满第一行），+空格+中 = 92 > 87 → 第二行只剩「中」，无法配平
        CardLabel.LabelLayout f = CardLabel.Layout("WWWWWWWWWWWWW 中", 87, 11, FakeMeasure);
        Chk("card lone char fallback single", f.SingleLine);
        Chk("card lone char ellipsis", f.Truncated && f.Line1.EndsWith(CardLabel.Ellipsis));
        Chk("card lone char no orphan", f.DisplayText.IndexOf("\n中") < 0);

        // —— 超长单词不硬拆：整行省略，第四行/第二行不得是单词中段 ——
        CardLabel.LabelLayout g = CardLabel.Layout("Supercalifragilisticexpialidocious", 87, 11, FakeMeasure);
        Chk("card huge token single ellipsis", g.SingleLine && g.Truncated && g.Line1.EndsWith(CardLabel.Ellipsis));
        // 两行里第二行放不下剩余 → 第二行整词 + 省略号，不回退硬切单词
        CardLabel.LabelLayout h = CardLabel.Layout("International Business Machines Corporation", 87, 11, FakeMeasure);
        Chk("card long multi truncates", h.Truncated && h.Line2.EndsWith(CardLabel.Ellipsis));
        Chk("card long multi whole word", h.Line1.Length > 0 && "International Business Machines Corporation".StartsWith(h.Line1));
        Chk("card long multi line2 word boundary", h.Line2.EndsWith("…") && h.Line2.Length >= 2);
        // 第二行长度永不出现孤立单字（无省略号时）
        Chk("card never orphan second line", h.Truncated || h.Line2.Length != 1);

        // —— 真实字体量宽（保守 ppd=1.5）：三例用户点名名称 ——
        CardLabel.LabelLayout r1 = CardLabel.Layout("edclub 打字练习", CardLabel.GridLabelWidth, CardLabel.GridLabelSize, null);
        Chk("real edclub mixed two lines", !r1.SingleLine && r1.Line1 == "edclub" && r1.Line2 == "打字练习" && !r1.Truncated);
        CardLabel.LabelLayout r2 = CardLabel.Layout("Phasmophobia 恐鬼症.url", CardLabel.GridLabelWidth, CardLabel.GridLabelSize, null);
        Chk("real phasmophobia whole word", r2.SingleLine ? r2.Line1.StartsWith("Phasmophobia") : r2.Line1 == "Phasmophobia");
        Chk("real phasmophobia suffix not split", r2.SingleLine || r2.Line2 == "恐鬼症.url");
        CardLabel.LabelLayout r3 = CardLabel.Layout("DeepSeek Harness", CardLabel.GridLabelWidth, CardLabel.GridLabelSize, null);
        Chk("real deepseek two words", r3.SingleLine ? r3.Line1 == "DeepSeek Harness" : (r3.Line1 == "DeepSeek" && r3.Line2 == "Harness"));
    }

    // v130 hotfix A #3：画布条显隐 + 当前页签作用域的「全部」计数
    static void V130CanvasBarTests()
    {
        Chk("canvas bar hidden when no canvas apps", !DrawerWindow.CanvasBarVisible(0, 0));
        Chk("canvas bar hidden when no canvas files", !DrawerWindow.CanvasBarVisible(1, 0));
        Chk("canvas bar hidden on shelf tab", !DrawerWindow.CanvasBarVisible(2, 3));
        Chk("canvas bar shown with canvas apps", DrawerWindow.CanvasBarVisible(0, 1));
        Chk("canvas bar shown with canvas files", DrawerWindow.CanvasBarVisible(1, 2));

        System.Collections.Generic.List<FileItem> pool = new System.Collections.Generic.List<FileItem>();
        pool.Add(new FileItem("C:\\demo\\a.lnk", false));
        pool.Add(new FileItem("C:\\demo\\b.url", false));
        pool.Add(new FileItem("C:\\demo\\c.exe", false));
        pool.Add(FileItem.MakeVirtual("此电脑", "::{20D04FE0-3AEA-1069-A2D8-08002B30309D}"));
        pool.Add(new FileItem("C:\\demo\\d.txt", false));
        pool.Add(new FileItem("C:\\demo\\e.docx", false));
        pool.Add(new FileItem("C:\\demo\\dir", true));
        System.Collections.Generic.Dictionary<string, string> ov = new System.Collections.Generic.Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        Eq("canvas count apps scoped", 4, DrawerWindow.CanvasScopeCount(0, pool, ov));   // 3 真实应用 + 1 虚拟项，与页签「应用 4」一致
        Eq("canvas count files scoped", 3, DrawerWindow.CanvasScopeCount(1, pool, ov));  // 2 文件 + 1 文件夹
        Eq("canvas count shelf zero", 0, DrawerWindow.CanvasScopeCount(2, pool, ov));
        Eq("canvas count null pool", 0, DrawerWindow.CanvasScopeCount(0, null, ov));
        ov["C:\\demo\\d.txt"] = "app";
        Eq("canvas count override apps", 5, DrawerWindow.CanvasScopeCount(0, pool, ov));
        Eq("canvas count override files", 2, DrawerWindow.CanvasScopeCount(1, pool, ov));
    }

    // v231：标准抽屉画布 chips 只定位不筛选；工作台与搜索态不触发跳转
    static void V231CanvasJumpTests()
    {
        Chk("canvas jump allowed in standard", CanvasBarController.ShouldJumpCanvas(false, false));
        Chk("canvas jump blocked in workbench", !CanvasBarController.ShouldJumpCanvas(true, false));
        Chk("canvas jump blocked while searching", !CanvasBarController.ShouldJumpCanvas(false, true));
        Chk("canvas jump blocked workbench+search", !CanvasBarController.ShouldJumpCanvas(true, true));
    }

    // v131 Shell v2：网格几何 / 标签字号回退 / 快捷方式隐藏扩展名 / 页脚范围文案 / 标签断行实测
    static void V131Shell2Tests(string tmp)
    {
        // —— 页脚范围文案：无画布 全部应用/全部文件；有筛选 常用 · 20 项；收纳 共 N 项 ——
        Eq("footer scope all apps", "全部应用 · 51 项", DrawerWindow.FooterScopeText(0, "", 51));
        Eq("footer scope all files", "全部文件 · 17 项", DrawerWindow.FooterScopeText(1, "", 17));
        Eq("footer scope canvas", "常用 · 20 项", DrawerWindow.FooterScopeText(0, "常用", 20));
        Eq("footer scope files canvas", "工作 · 18 项", DrawerWindow.FooterScopeText(1, "工作", 18));
        Eq("footer scope shelf", "共 10 项", DrawerWindow.FooterScopeText(2, "", 10));

        // —— 网格几何：内容宽=列数×卡片+列距；标签宽=卡片宽−8；行高 126 ——
        CardLabel.GridMetrics m520 = CardLabel.Metrics(480);
        CardLabel.GridMetrics m460 = CardLabel.Metrics(420);
        CardLabel.GridMetrics m600 = CardLabel.Metrics(560);
        Chk("grid 520 fills 480", m520.Columns * m520.CardWidth + (m520.Columns - 1) * m520.Gap == 480);
        Chk("grid 460 fills 420", m460.Columns * m460.CardWidth + (m460.Columns - 1) * m460.Gap == 420);
        Chk("grid 600 centered 480", m600.ContentWidth == 480 && (560 - m600.ContentWidth) / 2 == 40);
        Chk("grid row height 126", CardLabel.GridRowHeight == 116 + CardLabel.GridRowGap && CardLabel.GridRowGap == 10);
        Chk("grid label width 100 at 108", CardLabel.GridLabelWidthFor(108) == 100);
        Chk("grid label width 88 at 96", CardLabel.GridLabelWidthFor(96) == 88);
        Chk("grid stage 52 icon 40", CardLabel.GridStageSize == 52 && CardLabel.GridIconSize == 40 && CardLabel.GridStageRadius == 14);

        // —— 快捷方式（.url/.lnk）显示名隐藏扩展名；普通文件保留 ——
        Eq("shortcut hide url", "Phasmophobia 恐鬼症", CardLabel.ShortcutDisplayName("Phasmophobia 恐鬼症.url"));
        Eq("shortcut hide lnk", "edclub 打字练习", CardLabel.ShortcutDisplayName("edclub 打字练习.lnk"));
        Eq("shortcut keep docx", "实验报告.docx", CardLabel.ShortcutDisplayName("实验报告.docx"));
        Eq("shortcut keep dot name", ".url", CardLabel.ShortcutDisplayName(".url"));

        // —— 真实字体：12px 下两行实测（IntelliJ IDEA / 2025.3.4、Epic Games / Launcher、DeepSeek / Harness、edclub / 打字练习）——
        double fs = 0;
        CardLabel.LabelLayout i1 = CardLabel.LayoutFit("IntelliJ IDEA 2025.3.4", CardLabel.GridLabelWidth, out fs);
        Chk("real intellij two lines", i1.Line1 == "IntelliJ IDEA" && i1.Line2 == "2025.3.4" && !i1.Truncated && fs == 12);
        CardLabel.LabelLayout i2 = CardLabel.LayoutFit("Epic Games Launcher", CardLabel.GridLabelWidth, out fs);
        Chk("real epic two lines", i2.Line1 == "Epic Games" && i2.Line2 == "Launcher" && !i2.Truncated);
        CardLabel.LabelLayout i3 = CardLabel.LayoutFit("DeepSeek Harness", CardLabel.GridLabelWidth, out fs);
        Chk("real deepseek two lines fit", i3.Line1 == "DeepSeek" && i3.Line2 == "Harness" && !i3.Truncated);
        CardLabel.LabelLayout i4 = CardLabel.LayoutFit("MCHOSE HUB", CardLabel.GridLabelWidth, out fs);
        Chk("real mchose single line", i4.SingleLine && i4.Line1 == "MCHOSE HUB");
        CardLabel.LabelLayout i5 = CardLabel.LayoutFit("International Business Machines Corporation", CardLabel.GridLabelWidth, out fs);
        Chk("layoutfit font fallback", i5.Truncated && fs < CardLabel.GridLabelSize && fs >= CardLabel.GridLabelMinSize);
        Chk("grid label fixed height 32", CardLabel.GridLabelMaxHeight == 32);

        // —— v131 计数守恒：虚拟项（此电脑/回收站/控制面板）也可归画布；未分组计数含虚拟项 ——
        FileItem vpc = FileItem.MakeVirtual("此电脑", "shell:::{20D04FE0-3AEA-1069-A2D8-08002B30309D}");
        Eq("virtual canvas key", "::此电脑", CanvasStore.KeyOf(vpc));
        // 隔离自检用的画布目录：不读取用户真实 canvases.json（那里已有内置文件画布，会让 d.txt 自动归类）
        string cdir = Path.Combine(tmp, "v131canvas");
        if (Directory.Exists(cdir)) Directory.Delete(cdir, true);
        CanvasStore.UseDirForTest(cdir);
        List<FileItem> upool = new List<FileItem>();
        upool.Add(vpc);
        upool.Add(new FileItem("C:\\demo\\app.lnk", false));
        upool.Add(new FileItem("C:\\demo\\d.txt", false));
        Eq("ungrouped apps include virtual", 2, DrawerWindow.CanvasUngroupedCount(0, "file", upool, null));
        Eq("ungrouped files exclude virtual", 1, DrawerWindow.CanvasUngroupedCount(1, "file", upool, null));
        Eq("ungrouped shelf zero", 0, DrawerWindow.CanvasUngroupedCount(2, "file", upool, null));
        CanvasStore.ResetForTest();
    }

    // ================= v132-wb-foundation: 工作台壳（布局/护栏/键位） =================
    static void V132WbTests()
    {
        WbMetrics wide = WbLayout.Compute(1365, true);
        Eq("wb wide app width", 452.0, wide.AppW);
        Eq("wb wide file width", 420.0, wide.FileW);
        Eq("wb wide shelf width", 449.0, wide.ShelfW);
        Eq("wb wide mode", "wide", wide.Mode);
        Eq("wb wide app cols", 5, wide.AppCols);
        Eq("wb wide file cols", 4, wide.FileCols);
        Eq("wb wide shelf cols", 2, wide.ShelfCols);
        Eq("wb wide strip height", 38.0, wide.StripH);
        Chk("wb wide tiles fit", WbLayout.TilesFit(wide));
        Chk("wb dock inline at 1150", WbLayout.DockInline(1150));
        Chk("wb dock folded at 1149", !WbLayout.DockInline(1149));
        WbMetrics noStrip = WbLayout.Compute(1365, false);
        Eq("wb no strip height 0", 0.0, noStrip.StripH);
        WbMetrics mid = WbLayout.Compute(1200, true);
        System.Windows.Rect tr = DrawerWindow.WbTargetRect(new System.Windows.Rect(0, 0, 2048, 1152), 2048, 69);
        Eq("wb target w 1365", 1365.0, tr.Width);
        Eq("wb target h 991", 991.0, tr.Height);
        System.Windows.Rect tr2 = DrawerWindow.WbTargetRect(new System.Windows.Rect(0, 0, 1280, 720), 1280, 40);
        Eq("wb target small w", 1184.0, tr2.Width);
        Eq("wb target small h", 624.0, tr2.Height);
        Eq("wb mid app cols", 4, mid.AppCols);
        Eq("wb mid file cols", 3, mid.FileCols);
        Chk("wb mid not narrow", !mid.TooNarrow);
        WbMetrics narrow = WbLayout.Compute(1000, false);
        Chk("wb narrow 1000", narrow.TooNarrow);
        Chk("wb 1024 not narrow", !WbLayout.Compute(1024, false).TooNarrow);
        WbMetrics comp = WbLayout.Compute(1180, true);
        Eq("wb compact mode", "compact", comp.Mode);
        Eq("wb compact sum", 1180.0 - 44.0, comp.AppW + comp.FileW + comp.ShelfW);
        Chk("wb compact tiles fit", WbLayout.TilesFit(comp));
        Eq("wb compact app cols", 4, comp.AppCols);
        Eq("wb compact file cols", 3, comp.FileCols);

        Chk("wb drop allowed deny canvas", !WbLayout.WbDropAllowed(true, false));
        Chk("wb drop allowed shelf box", WbLayout.WbDropAllowed(true, true));
        Chk("wb drop allowed std drawer", WbLayout.WbDropAllowed(false, false));

        Eq("wb key esc close", "close", WbLayout.WbKeyPlan(Key.Escape, ModifierKeys.None, true));
        Eq("wb key ctrl-c copy", "copy", WbLayout.WbKeyPlan(Key.C, ModifierKeys.Control, false));
        Eq("wb key ctrl-x cut", "cut", WbLayout.WbKeyPlan(Key.X, ModifierKeys.Control, false));
        Eq("wb key ctrl-v paste", "paste", WbLayout.WbKeyPlan(Key.V, ModifierKeys.Control, false));
        Eq("wb key ctrl-a all", "all", WbLayout.WbKeyPlan(Key.A, ModifierKeys.Control, false));
        Eq("wb key ctrl-z undo", "undo", WbLayout.WbKeyPlan(Key.Z, ModifierKeys.Control, false));
        Eq("wb key ctrl-f search", "search", WbLayout.WbKeyPlan(Key.F, ModifierKeys.Control, true));
        Eq("wb key enter open", "open", WbLayout.WbKeyPlan(Key.Enter, ModifierKeys.None, false));
        Eq("wb key enter in search passes", "pass", WbLayout.WbKeyPlan(Key.Enter, ModifierKeys.None, true));
        Eq("wb key f1 swallowed", "swallow", WbLayout.WbKeyPlan(Key.F1, ModifierKeys.None, false));
        Eq("wb key f2 rename", "rename", WbLayout.WbKeyPlan(Key.F2, ModifierKeys.None, false));
        Eq("wb key ctrl-a in search passes", "pass", WbLayout.WbKeyPlan(Key.A, ModifierKeys.Control, true));
        Eq("wb key ctrl-q in search swallows", "swallow", WbLayout.WbKeyPlan(Key.Q, ModifierKeys.Control, true));
        Eq("wb key space in search passes", "pass", WbLayout.WbKeyPlan(Key.Space, ModifierKeys.None, true));
        Eq("wb key delete", "delete", WbLayout.WbKeyPlan(Key.Delete, ModifierKeys.None, false));
        Eq("wb key down swallowed", "swallow", WbLayout.WbKeyPlan(Key.Down, ModifierKeys.None, false));
        Eq("wb key unknown types", "type", WbLayout.WbKeyPlan(Key.B, ModifierKeys.None, false));
        Chk("wb key plan never null", WbLayout.WbKeyPlan(Key.None, ModifierKeys.None, false) != null);
    }

    // ================= v133-ghostframe: 隐藏窗口不得带 DWMWA ROUND =================
    static void V133GhostTests()
    {
        Eq("corner pref hidden", 1L, (long)Glass.CornerPreference(false));
        Eq("corner pref shown", 2L, (long)Glass.CornerPreference(true));
        // Real hidden HWND probe: hidden state => DONOTROUND(1), round => 2, back hidden => 1
        try
        {
            System.Windows.Interop.HwndSourceParameters hp = new System.Windows.Interop.HwndSourceParameters("DeskDrawerCornerProbe");
            hp.Width = 16; hp.Height = 16; hp.WindowStyle = 0; hp.PositionX = -4000; hp.PositionY = -4000;
            using (System.Windows.Interop.HwndSource hs = new System.Windows.Interop.HwndSource(hp))
            {
                IntPtr h = hs.Handle;
                Glass.FlatCorners(h, false);
                Eq("corner hidden hwnd pref", 1L, (long)Glass.GetCornerPreference(h));
                Glass.FlatCorners(h, true);
                Eq("corner round hwnd pref", 2L, (long)Glass.GetCornerPreference(h));
                Glass.FlatCorners(h, false);
                Eq("corner hide resets pref", 1L, (long)Glass.GetCornerPreference(h));
            }
        }
        catch (Exception ex) { Report("info", "corner hwnd probe skipped", ex.GetType().Name + ": " + ex.Message); }
    }


    // ================= v134-wb-canvas: workbench canvas wall leftovers =================
    static void V134WbCanvasTests()
    {
        Eq("wb134 debounce ms", 120, DrawerWindow.WbSearchDebounceMs);
        Eq("wb134 collapse pack empty", "", DrawerWindow.WbPackCollapsed(null));
        string pk = DrawerWindow.WbPackCollapsed(new string[] { "app:c1", "file:c2", "", null });
        List<string> back = DrawerWindow.WbUnpackCollapsed(pk);
        Eq("wb134 collapse roundtrip count", 2, back.Count);
        Eq("wb134 collapse roundtrip app", "app:c1", back[0]);
        Eq("wb134 collapse roundtrip file", "file:c2", back[1]);
        Chk("wb134 collapse pipe delimiter", pk.IndexOf('|') >= 0);
        Eq("wb134 collapse unpack empty", 0, DrawerWindow.WbUnpackCollapsed("").Count);
        Eq("wb134 meta null", "", DrawerWindow.WbMetaText((FileItem)null));
    }

    // ================= v135-wb-actions: workbench actions / rename / keyboard =================
    static void V135WbActionsTests()
    {
        Eq("wb135 F2 rename", "rename", WbLayout.WbKeyPlan(System.Windows.Input.Key.F2, System.Windows.Input.ModifierKeys.None, false));
        Eq("wb135 F2 search stays in box", "pass", WbLayout.WbKeyPlan(System.Windows.Input.Key.F2, System.Windows.Input.ModifierKeys.None, true));
        Eq("wb135 esc clear search", "clear-search", DrawerWindow.WbEscAction(true, true));
        Eq("wb135 esc clear selection", "clear-selection", DrawerWindow.WbEscAction(false, true));
        Eq("wb135 esc close", "close", DrawerWindow.WbEscAction(false, false));
        Eq("wb135 ctrl v paste", "paste", WbLayout.WbKeyPlan(System.Windows.Input.Key.V, System.Windows.Input.ModifierKeys.Control, false));
        Eq("wb135 shift left swallowed", "swallow", WbLayout.WbKeyPlan(System.Windows.Input.Key.Left, System.Windows.Input.ModifierKeys.Shift, false));
        Chk("wb135 F2 not swallowed in workbench search", WbLayout.WbKeyPlan(System.Windows.Input.Key.F2, System.Windows.Input.ModifierKeys.None, true) != "rename");
    }


    // ================= v136-wb-drop: 工作台拖放统一路由器 =================
    // ================= v224-shortcuts: 快捷键自定义 / 方向键删除 =================
    static void V224ShortcutTests()
    {
        Key k; ModifierKeys m;
        Chk("v224 default toggle parse", KeyMap.TryParse(KeyMap.DefaultOf(KeyMap.ToggleDrawer), out k, out m) && k == Key.D && (m & ModifierKeys.Control) != 0 && (m & ModifierKeys.Shift) != 0);
        Chk("v224 default rename F2", KeyMap.TryParse(KeyMap.DefaultOf(KeyMap.Rename), out k, out m) && k == Key.F2 && m == ModifierKeys.None);
        Chk("v224 default delete", KeyMap.TryParse(KeyMap.DefaultOf(KeyMap.Delete), out k, out m) && k == Key.Delete);
        string norm, err;
        Chk("v224 reject plain G", !KeyMap.TryNormalizeBinding(KeyMap.Delete, "G", out norm, out err) && !string.IsNullOrEmpty(err));
        Chk("v224 reject plain F2 toggle", !KeyMap.TryNormalizeBinding(KeyMap.ToggleDrawer, "F2", out norm, out err));
        Chk("v224 accept ctrl+d", KeyMap.TryNormalizeBinding(KeyMap.Delete, "Ctrl+D", out norm, out err) && norm == "Ctrl+D");
        Chk("v224 accept ctrl+shift+r", KeyMap.TryNormalizeBinding(KeyMap.Rename, "Ctrl+Shift+R", out norm, out err) && norm == "Ctrl+Shift+R");
        Chk("v224 reject ctrl+alt+del", !KeyMap.TryNormalizeBinding(KeyMap.ToggleDrawer, "Ctrl+Alt+Delete", out norm, out err));
        Chk("v224 reject alt+f4", !KeyMap.TryNormalizeBinding(KeyMap.ToggleDrawer, "Alt+F4", out norm, out err));
        Chk("v224 matches ctrl+d", KeyMap.Matches(Key.D, ModifierKeys.Control, "Ctrl+D"));
        Chk("v224 matches false wrong mods", !KeyMap.Matches(Key.D, ModifierKeys.None, "Ctrl+D"));
        KeyMap.ShortcutDef other;
        Func<string, string> keyOf = delegate(string id) { return id == KeyMap.Delete ? "Ctrl+D" : KeyMap.DefaultOf(id); };
        Chk("v224 conflict detected", KeyMap.Conflicts(KeyMap.Rename, "Ctrl+D", keyOf, out other) && other != null && other.Id == KeyMap.Delete);
        keyOf = delegate(string id) { return KeyMap.DefaultOf(id); };
        Chk("v224 no conflict defaults", !KeyMap.Conflicts(KeyMap.Copy, "Ctrl+D", keyOf, out other));
        Func<string, string> custom = delegate(string id)
        {
            if (id == KeyMap.Delete) return "Ctrl+D";
            if (id == KeyMap.Search) return "F3";
            if (id == KeyMap.Rename) return "Ctrl+Shift+R";
            if (id == KeyMap.SelectAll) return "Ctrl+Shift+A";
            return KeyMap.DefaultOf(id);
        };
        Eq("v224 wb custom delete", "delete", WbLayout.WbKeyPlan(Key.D, ModifierKeys.Control, false, custom));
        Eq("v224 wb custom search", "search", WbLayout.WbKeyPlan(Key.F3, ModifierKeys.None, true, custom));
        Eq("v224 wb custom rename", "rename", WbLayout.WbKeyPlan(Key.R, ModifierKeys.Control | ModifierKeys.Shift, false, custom));
        Eq("v224 wb custom all", "all", WbLayout.WbKeyPlan(Key.A, ModifierKeys.Control | ModifierKeys.Shift, false, custom));
        Eq("v224 wb old delete types", "type", WbLayout.WbKeyPlan(Key.Delete, ModifierKeys.None, false, custom));
        Eq("v224 wb old ctrl+f swallowed", "swallow", WbLayout.WbKeyPlan(Key.F, ModifierKeys.Control, false, custom));
        Eq("v224 wb down swallowed", "swallow", WbLayout.WbKeyPlan(Key.Down, ModifierKeys.None, false, custom));
        Eq("v224 wb search in box keeps ctrl", "swallow", WbLayout.WbKeyPlan(Key.F, ModifierKeys.Control, true, custom));
        Eq("v224 wb plain F3 in search focuses search", "search", WbLayout.WbKeyPlan(Key.F3, ModifierKeys.None, true, custom));
        Eq("v224 wb ctrl+A in search passes", "pass", WbLayout.WbKeyPlan(Key.A, ModifierKeys.Control, true, custom));
        Eq("v224 wb enter in search passes", "pass", WbLayout.WbKeyPlan(Key.Enter, ModifierKeys.None, true, custom));
    }

    static void V136WbDropTests(string tmp)
    {
        string shelfRoot = "C:\\ds\\shelf";
        string boxA = "C:\\ds\\shelf\\工作";
        string boxWork = "C:\\ds\\shelf\\work";
        string boxB = "C:\\ds\\shelf\\学习";
        string dir = System.IO.Path.Combine(tmp, "wb136");
        try { if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir, true); } catch (Exception __ex) { Log.Swallow(__ex); }
        CanvasStore.UseDirForTest(dir);
        try
        {
            CanvasDef appC = CanvasStore.Add(CanvasStore.ScopeApp, "工作");
            CanvasDef fileC = CanvasStore.Add(CanvasStore.ScopeFile, "文档");

            FileItem appItem = new FileItem("C:\\ds\\desk\\app.lnk", false);
            FileItem fileItem = new FileItem("C:\\ds\\desk\\a.txt", false);
            FileItem boxItem = new FileItem("C:\\ds\\shelf\\work\\b.txt", false);
            FileItem virt = FileItem.MakeVirtual("此电脑", "::{20D04FE0-3AEA-1069-A2D8-08002B30309D}");

            // ---- 基础判定 ----
            Chk("wb136 under dir", WorkbenchDropRouter.UnderDir("C:\\ds\\shelf\\工作\\a.txt", boxA));
            Chk("wb136 under dir ci", WorkbenchDropRouter.UnderDir("c:\\DS\\SHELF\\工作\\a.txt", "C:\\ds\\shelf\\工作"));
            Chk("wb136 under dir self no", !WorkbenchDropRouter.UnderDir(boxA, boxA));
            Chk("wb136 under dir sibling no", !WorkbenchDropRouter.UnderDir("C:\\ds\\shelf2\\a.txt", shelfRoot));
            Chk("wb136 same dir self", WorkbenchDropRouter.SameDirAs(boxA, boxA));
            Chk("wb136 same dir parent", WorkbenchDropRouter.SameDirAs(boxA + "\\x.txt", boxA));
            Chk("wb136 same dir nested no", !WorkbenchDropRouter.SameDirAs(boxA + "\\sub\\x.txt", boxA));
            Eq("wb136 leaf label", "工作", WorkbenchDropRouter.LeafLabel(boxA + "\\"));
            Eq("wb136 leaf label root", "shelf", WorkbenchDropRouter.LeafLabel(shelfRoot));

            // ---- 内部 → 收纳盒 ----
            List<FileItem> selFile = new List<FileItem> { fileItem };
            WbDropTarget shelf = new WbDropTarget(); shelf.Kind = "shelf"; shelf.Dir = boxB; shelf.Label = "学习";
            WbDropDecision d1 = WorkbenchDropRouter.RouteInternal(selFile, shelf, false, shelfRoot);
            Chk("wb136 int shelf accept", d1.Accept && d1.Action == WorkbenchDropRouter.ActMove && d1.Items.Count == 1 && d1.Dir == boxB);
            WbDropDecision d2 = WorkbenchDropRouter.RouteInternal(selFile, shelf, true, shelfRoot);
            Chk("wb136 int shelf ctrl copy", d2.Accept && d2.Action == WorkbenchDropRouter.ActCopy && d2.Items.Count == 1);
            WbDropTarget inBox = new WbDropTarget(); inBox.Kind = "shelf"; inBox.Dir = boxWork;
            WbDropDecision d4 = WorkbenchDropRouter.RouteInternal(new List<FileItem> { boxItem }, inBox, false, shelfRoot);
            Chk("wb136 int shelf same dir reject", !d4.Accept);
            WbDropDecision d5 = WorkbenchDropRouter.RouteInternal(new List<FileItem> { virt }, shelf, false, shelfRoot);
            Chk("wb136 int shelf virtual reject", !d5.Accept);
            WbDropDecision d6 = WorkbenchDropRouter.RouteInternal(selFile, null, false, shelfRoot);
            Chk("wb136 int null reject", !d6.Accept);

            // ---- 内部 → 画布 ----
            WbDropTarget appTarget = new WbDropTarget(); appTarget.Kind = "canvas"; appTarget.Scope = CanvasStore.ScopeApp; appTarget.CanvasId = appC.Id;
            WbDropDecision g1 = WorkbenchDropRouter.RouteInternal(new List<FileItem> { appItem, fileItem }, appTarget, false, shelfRoot);
            Chk("wb136 int canvas app filter", g1.Accept && g1.Action == WorkbenchDropRouter.ActGroup && g1.Items.Count == 1 && object.ReferenceEquals(g1.Items[0], appItem));
            WbDropTarget fileTarget = new WbDropTarget(); fileTarget.Kind = "canvas"; fileTarget.Scope = CanvasStore.ScopeFile; fileTarget.CanvasId = fileC.Id;
            WbDropDecision g2 = WorkbenchDropRouter.RouteInternal(new List<FileItem> { appItem, fileItem }, fileTarget, false, shelfRoot);
            Chk("wb136 int canvas file filter", g2.Accept && g2.Action == WorkbenchDropRouter.ActGroup && g2.Items.Count == 1 && object.ReferenceEquals(g2.Items[0], fileItem));
            WbDropDecision g3 = WorkbenchDropRouter.RouteInternal(new List<FileItem> { appItem }, fileTarget, false, shelfRoot);
            Chk("wb136 int canvas wrong scope reject", !g3.Accept);
            WbDropTarget clearT = new WbDropTarget(); clearT.Kind = "canvas"; clearT.Scope = CanvasStore.ScopeFile; clearT.CanvasId = CanvasStore.FilterUngrouped;
            WbDropDecision g4 = WorkbenchDropRouter.RouteInternal(new List<FileItem> { fileItem }, clearT, false, shelfRoot);
            Chk("wb136 int canvas ungroup", g4.Accept && g4.Action == WorkbenchDropRouter.ActGroupClear && g4.CanvasId == null);
            WbDropTarget badT = new WbDropTarget(); badT.Kind = "canvas"; badT.Scope = CanvasStore.ScopeFile; badT.CanvasId = "nope";
            WbDropDecision g5 = WorkbenchDropRouter.RouteInternal(new List<FileItem> { fileItem }, badT, false, shelfRoot);
            Chk("wb136 int canvas missing reject", !g5.Accept);
            WbDropDecision g6 = WorkbenchDropRouter.RouteInternal(new List<FileItem> { boxItem }, fileTarget, false, shelfRoot);
            Chk("wb136 int canvas box move-group", g6.Accept && g6.Action == WorkbenchDropRouter.ActMoveGroup && g6.MoveOut.Count == 1 && g6.Items.Count == 0);
            WbDropDecision g7 = WorkbenchDropRouter.RouteInternal(new List<FileItem> { boxItem, fileItem }, fileTarget, false, shelfRoot);
            Chk("wb136 int canvas box mixed", g7.Accept && g7.Action == WorkbenchDropRouter.ActMoveGroup && g7.MoveOut.Count == 1 && g7.Items.Count == 1);
            WbDropDecision g8 = WorkbenchDropRouter.RouteInternal(new List<FileItem> { virt }, appTarget, false, shelfRoot);
            Chk("wb136 int canvas virtual app", g8.Accept && g8.Action == WorkbenchDropRouter.ActGroup && g8.Items.Count == 1 && object.ReferenceEquals(g8.Items[0], virt));
            WbDropDecision g9 = WorkbenchDropRouter.RouteInternal(new List<FileItem> { virt }, fileTarget, false, shelfRoot);
            Chk("wb136 int canvas virtual file reject", !g9.Accept);
            Eq("wb136 virtual scope app", CanvasStore.ScopeApp, PathUtil.ItemScope(virt));

            // v217: 虚拟项归入画布后不得再出现在「未分组」
            CanvasStore.Assign(CanvasStore.ScopeApp, virt, appC.Id);
            Eq("wb217 virtual canvas assign", appC.Id, CanvasStore.CanvasOf(CanvasStore.ScopeApp, virt));
            Chk("wb217 assigned virtual not ungrouped", !WorkbenchContentController.WbUngroupedEligible(virt, CanvasStore.ScopeApp));
            FileItem virt2 = FileItem.MakeVirtual("回收站", "::{645FF040-5081-101B-9F08-00AA002F954E}");
            Chk("wb217 unassigned virtual ungrouped", WorkbenchContentController.WbUngroupedEligible(virt2, CanvasStore.ScopeApp));

            // v218: 工作台多选/框选判定（虚拟项可选中、30%/15% 阈值）
            Chk("wb218 selectable virtual", WorkbenchNavController.WbSelectable(virt));
            Chk("wb218 selectable null", !WorkbenchNavController.WbSelectable(null));
            Chk("wb218 box enter 30", WorkbenchPointerController.WbBoxInside(0.30, false));
            Chk("wb218 box enter below", !WorkbenchPointerController.WbBoxInside(0.29, false));
            Chk("wb218 box stay 15", WorkbenchPointerController.WbBoxInside(0.15, true));
            Chk("wb218 box stay below", !WorkbenchPointerController.WbBoxInside(0.14, true));
            Chk("wb218 virtual scope app still", PathUtil.ItemScope(virt) != null);

            // v219: Shift 起框/加选退休——IBoxSelectionHost 不再有 BoxShift、壳里 _boxShift 字段移除
            System.Type boxHost = typeof(DrawerWindow).Assembly.GetType("IBoxSelectionHost", false);
            Chk("wb219 box host found", boxHost != null);
            Chk("wb219 box shift prop removed", boxHost != null && boxHost.GetProperty("BoxShift") == null);
            Chk("wb219 box shift field removed", typeof(DrawerWindow).GetField("_boxShift", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic) == null);

            // v220: 工作台空白点击清选 / 框选与拖动滚动
            Chk("wb220 edge up", WorkbenchPointerController.WbEdgeStep(2, 500, 24) < 0);
            Chk("wb220 edge zero", Math.Abs(WorkbenchPointerController.WbEdgeStep(250, 500, 24)) < 0.001);
            Chk("wb220 edge down", WorkbenchPointerController.WbEdgeStep(498, 500, 24) > 0);
            Eq("wb220 edge clamp", "-26", WorkbenchPointerController.WbEdgeStep(0, 500, 24).ToString("0"));
            Grid wb220Root = new Grid();
            Border wb220Card = new Border();
            wb220Card.Tag = "wbCard";
            wb220Root.Children.Add(wb220Card);
            Chk("wb220 blank card allowed", !WorkbenchPointerController.WbIgnoreForBox(wb220Card, wb220Root));
            Border wb220Tile = new Border();
            wb220Tile.Tag = "wbTile";
            wb220Root.Children.Add(wb220Tile);
            Chk("wb220 tile ignored", WorkbenchPointerController.WbIgnoreForBox(wb220Tile, wb220Root));

            // 归类落盘 API 冒烟
            int ch = CanvasStore.AssignMany(CanvasStore.ScopeFile, g2.Items, fileC.Id);
            Eq("wb136 assign many", "(1)", "(" + ch + ")");
            Eq("wb136 assigned id", fileC.Id, CanvasStore.CanvasIdOfKey(CanvasStore.ScopeFile, fileItem.Key));
            Chk("wb136 assign key migrate", CanvasStore.AssignKey(CanvasStore.ScopeFile, "C:\\ds\\desk\\moved.txt", fileC.Id));
            Eq("wb136 assigned key", fileC.Id, CanvasStore.CanvasIdOfKey(CanvasStore.ScopeFile, "C:\\ds\\desk\\moved.txt"));
            CanvasStore.MigrateKey("C:\\ds\\desk\\moved.txt", "C:\\ds\\desk\\moved2.txt");
            Eq("wb136 migrate moved", fileC.Id, CanvasStore.CanvasIdOfKey(CanvasStore.ScopeFile, "C:\\ds\\desk\\moved2.txt"));

            // ---- 外部拖入 ----
            WbDropDecision x1 = WorkbenchDropRouter.RouteExternal(shelf, false, true, true);
            Chk("wb136 ext move", x1.Accept && x1.Action == WorkbenchDropRouter.ActMove);
            WbDropDecision x2 = WorkbenchDropRouter.RouteExternal(shelf, true, true, true);
            Chk("wb136 ext ctrl copy", x2.Accept && x2.Action == WorkbenchDropRouter.ActCopy);
            WbDropDecision x3 = WorkbenchDropRouter.RouteExternal(shelf, false, false, true);
            Chk("wb136 ext copy-only", x3.Accept && x3.Action == WorkbenchDropRouter.ActCopy);
            WbDropDecision x4 = WorkbenchDropRouter.RouteExternal(shelf, false, true, false);
            Chk("wb136 ext move-only", x4.Accept && x4.Action == WorkbenchDropRouter.ActMove);
            WbDropDecision x5 = WorkbenchDropRouter.RouteExternal(shelf, true, true, false);
            Chk("wb136 ext ctrl move-only reject", !x5.Accept);
            WbDropDecision x6 = WorkbenchDropRouter.RouteExternal(shelf, false, false, false);
            Chk("wb136 ext none reject", !x6.Accept);
            WbDropDecision x7 = WorkbenchDropRouter.RouteExternal(fileTarget, false, true, true);
            Chk("wb136 ext canvas reject", !x7.Accept);
            WbDropTarget blank = new WbDropTarget(); blank.Kind = "blank";
            WbDropDecision x8 = WorkbenchDropRouter.RouteExternal(blank, false, true, true);
            Chk("wb136 ext blank reject", !x8.Accept);
            Eq("wb136 ext label", "学习", x1.Label);
        }
        finally
        {
            try { if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir, true); } catch (Exception __ex) { Log.Swallow(__ex); }
            CanvasStore.ResetForTest();
        }
    }

    static void V137HoverFixTests()
    {
        string exe = @"C:\Windows\System32\notepad.exe";
        System.Windows.Media.Imaging.BitmapSource hi = Icons.GetLarge(exe, 96);
        Chk("v137 hi icon not null", hi != null);
        Chk("v137 hi icon size", hi != null && hi.PixelWidth >= 64 && hi.PixelHeight >= 64);
        System.Windows.Media.Imaging.BitmapSource hi2 = Icons.GetLarge(exe, 96);
        Chk("v137 hi icon cached", ReferenceEquals(hi, hi2));
        System.Windows.Media.Imaging.BitmapSource hi48 = Icons.GetLarge(exe, 48);
        Chk("v137 hi icon 48", hi48 != null);
        Chk("v137 hi icon 48 differs", !ReferenceEquals(hi, hi48));
        System.Windows.Media.Imaging.BitmapSource txt = Icons.GetLarge(@"C:\Windows\win.ini", 96);
        Chk("v137 hi ext icon", txt != null);
        System.Windows.Media.Imaging.BitmapSource bin = Icons.GetLarge("shell:::{645FF040-5081-101B-9F08-00AA002F954E}", 96);
        Chk("v137 hi shell icon", bin != null);
        Chk("v137 std still works", Icons.Get(exe) != null);
        // 工作台瓦片：顶部内边距 + 边框要容得下 30px 图标 1.26× 放大向上的 7.8px
        double grow = 30.0 * (DrawerWindow.HoverDockScale - 1.0);
        Chk("v137 wb tile hover room", grow <= 8.0 + 1.0);
        // 网格舞台：52px 舞台整块放大 1.26× 时向上多占 13.5px，卡片高 116 内容居中后仍留在卡内
        double cardTopRoom = (CardLabel.GridCardHeight - (CardLabel.GridStageSize + CardLabel.GridLabelMaxHeight + CardLabel.GridLabelTop)) / 2.0 + 2.0;
        Chk("v137 grid stage hover room", CardLabel.GridStageSize * (DrawerWindow.HoverDockScale - 1.0) <= cardTopRoom + 0.01);
    }

    // ================= v140-noshelf-thinline: 置物架已移除；右缘拉手=细线 ↔ 悬停胶囊 =================
    // ================= v143-selglow: 选中图标右下角呼吸光点 =================
    static void V143SelGlowTests()
    {
        System.Windows.Controls.Grid dot = SelGlow.Create(0);
        Chk("selglow built", dot != null && dot.Children.Count >= 2 && dot.Visibility == System.Windows.Visibility.Collapsed
            && !dot.IsHitTestVisible && Math.Abs(dot.Width - SelGlow.RootSize) < 0.01 && Math.Abs(dot.Height - SelGlow.RootSize) < 0.01);
        Chk("selglow core small", SelGlow.DotSize >= 5.0 && SelGlow.DotSize <= 8.0 && SelGlow.HaloSize > SelGlow.DotSize);
        System.Windows.UIElement halo = dot.Children[0] as System.Windows.UIElement;
        System.Windows.UIElement core = dot.Children[1] as System.Windows.UIElement;
        SelGlow.Apply(dot, true, false);
        Chk("selglow on visible", dot.Visibility == System.Windows.Visibility.Visible);
        Chk("selglow on animates", SelGlow.IsAnimating(dot) && core != null && core.HasAnimatedProperties);
        SelGlow.Apply(dot, true, false);
        Chk("selglow on idempotent", SelGlow.IsAnimating(dot) && core != null && core.HasAnimatedProperties);
        SelGlow.Apply(dot, false, false);
        Chk("selglow off hides", dot.Visibility == System.Windows.Visibility.Collapsed && !SelGlow.IsAnimating(dot) && core != null && !core.HasAnimatedProperties);
        SelGlow.Apply(dot, true, true);
        Chk("selglow reduced static", dot.Visibility == System.Windows.Visibility.Visible && !SelGlow.IsAnimating(dot)
            && core != null && !core.HasAnimatedProperties && halo != null && Math.Abs(halo.Opacity - 0.62) < 0.001);
        SelGlow.Reset(dot);
        Chk("selglow reset", dot.Visibility == System.Windows.Visibility.Collapsed && !SelGlow.IsAnimating(dot));
        SelGlow.Apply(null, true, false);
        SelGlow.Reset(null);
        Chk("selglow null safe", !SelGlow.IsAnimating(null));
    }

    // ================= v144-clickselect: 恢复「单击选中、双击/回车打开」 =================
    static void V144ClickSelectTests()
    {
        Chk("clickselect buildtag", !string.IsNullOrEmpty(Core.BuildTag) && Core.BuildTag.StartsWith("v"));
        Chk("clickselect no single-click launch", typeof(DrawerWindow).GetMethod("IsClickLaunch", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public) == null);
        Chk("clickselect no clickOpenApps setting", typeof(Settings).GetField("ClickOpenApps") == null);
        Chk("clickselect no wb click fields", typeof(DrawerWindow).GetField("_wbClickKey", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance) == null
            && typeof(DrawerWindow).GetField("_wbClickApp", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance) == null);
    }

    // v239: 开合柔性节奏 + 标准抽屉→工作台 morph 放松（用户 1A 2B）
    static void V239MotionTests()
    {
        Chk("v239 drawer open tokens", Fx.DrawerOpen == 260 && Fx.DrawerOpenFade == 180 && Fx.DrawerOpenFadeDelay > 0 && Fx.DrawerOpenCard == 220 && Fx.DrawerOpenStagger == 20 && Fx.DrawerOpenStagger > Fx.StaggerMs);
        Chk("v239 drawer geometry", Fx.DrawerSlidePx == 40.0 && Fx.DrawerCloseX == Fx.DrawerSlidePx && Fx.DrawerCloseSlideY == 6.0);
        Chk("v239 drawer close tokens", Fx.CloseDrawer == 180 && Fx.DrawerCloseFade == 120 && Fx.DrawerCloseSlide == 140);
        Chk("v239 stagger slower", Fx.StaggerDelay(4, Fx.DrawerOpenStagger, Fx.StaggerMax) == 80 && Fx.StaggerDelay(4, Fx.DrawerOpenStagger, Fx.StaggerMax) > Fx.StaggerDelay(4, Fx.StaggerMs, Fx.StaggerMax));
        Chk("v239 ease in out cubic", Fx.EaseInOutCubic(0) == 0 && Math.Abs(Fx.EaseInOutCubic(0.5) - 0.5) < 0.0001 && Math.Abs(Fx.EaseInOutCubic(0.25) - 0.0625) < 0.0001 && Math.Abs(Fx.EaseInOutCubic(1) - 1) < 0.0001);
        Chk("v239 workbench morph tokens", Fx.WindowTweenMs == 300 && Fx.WbContentSlideX == 16.0);
        Chk("v239 bounds under 350", Fx.DrawerOpen <= Fx.MaxDuration && Fx.DrawerOpenFade + Fx.DrawerOpenFadeDelay <= Fx.MaxDuration && Fx.CloseDrawer <= Fx.MaxDuration && Fx.WindowTweenMs <= Fx.MaxDuration);
        Chk("v239 stagger api", typeof(Fx).GetMethod("StaggerCards", new Type[] { typeof(CardPanel), typeof(int), typeof(double), typeof(int), typeof(int) }) != null);
    }

    // v240: 真玻璃过渡期不再露黑底；玻璃层按打开/工作台 morph 淡入淡出
    static void V240GlassTests()
    {
        Chk("v240 glass fade tokens", Fx.DrawerGlassIn == 160 && Fx.DrawerGlassOut == 110);
        Chk("v240 glass morph api", typeof(GlassLive).GetMethod("SuspendForMorph", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public) != null
            && typeof(GlassLive).GetMethod("ResumeAfterMorph", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public) != null);
        Chk("v240 workbench glass hooks", typeof(IWorkbenchWindowHost).GetMethod("SuspendGlassForMorph") != null && typeof(IWorkbenchWindowHost).GetMethod("ResumeGlassAfterMorph") != null);
        System.Windows.Media.SolidColorBrush baseBrush = SurfaceInitController.GlassBaseBrush();
        Chk("v240 glass base brush opaque", baseBrush != null && baseBrush.Color.A == 255);
    }

    // v241: 工作台空白双击退出——整张画布卡片不再被整体忽略，只忽略真正可交互的控件
    static void V241WbBlankTests()
    {
        System.Windows.Controls.Grid root = new System.Windows.Controls.Grid();
        System.Windows.Controls.Border card = new System.Windows.Controls.Border();
        card.Tag = "wbCard";
        System.Windows.Controls.StackPanel body = new System.Windows.Controls.StackPanel();
        System.Windows.Controls.TextBlock empty = new System.Windows.Controls.TextBlock();
        System.Windows.Controls.Border tile = new System.Windows.Controls.Border();
        tile.Tag = "wbTile";
        System.Windows.Controls.Border head = new System.Windows.Controls.Border();
        head.Tag = "wbHead";
        System.Windows.Controls.Button btn = new System.Windows.Controls.Button();
        System.Windows.Controls.TextBox tb = new System.Windows.Controls.TextBox();
        body.Children.Add(empty);
        body.Children.Add(tile);
        body.Children.Add(head);
        body.Children.Add(btn);
        body.Children.Add(tb);
        card.Child = body;
        root.Children.Add(card);
        root.Measure(new System.Windows.Size(400, 400));
        root.Arrange(new System.Windows.Rect(0, 0, 400, 400));
        Chk("v241 blank body exits", WorkbenchPointerController.WbBlankExitSource(empty, root));
        Chk("v241 blank card exits", WorkbenchPointerController.WbBlankExitSource(card, root));
        Chk("v241 tile ignored", !WorkbenchPointerController.WbBlankExitSource(tile, root));
        Chk("v241 header ignored", !WorkbenchPointerController.WbBlankExitSource(head, root));
        Chk("v241 control ignored", !WorkbenchPointerController.WbBlankExitSource(btn, root) && !WorkbenchPointerController.WbBlankExitSource(tb, root));
        Chk("v241 root exits", WorkbenchPointerController.WbBlankExitSource(root, root));
    }

    // v242: 响应式标签（1A+2B）纯逻辑 + 对比度 + 真实宽度测量
    static void V242RespChipTests()
    {
        string badge, rest;
        RespChip.SplitLabel("系统", out badge, out rest);
        Chk("v242 badge first char", badge == "系" && rest == "统");
        RespChip.SplitLabel("未分组", out badge, out rest);
        Chk("v242 badge rest", badge == "未" && rest == "分组");
        RespChip.SplitLabel("＋ 新建收纳盒", out badge, out rest);
        Chk("v242 plus badge", badge == "＋" && rest.Trim() == "新建收纳盒");
        RespChip.SplitLabel("  ", out badge, out rest);
        Chk("v242 empty label", badge.Length > 0 && rest == "");
        Chk("v242 compact threshold", RespChip.NeedsCompact(500, 400) && !RespChip.NeedsCompact(400, 400) && !RespChip.NeedsCompact(500, 0));
        Chk("v242 scroll threshold", RespChip.NeedsScroll(true, 500, 400) && !RespChip.NeedsScroll(false, 500, 400) && !RespChip.NeedsScroll(true, 400, 400) && !RespChip.NeedsScroll(true, 500, 0));

        System.Windows.Media.Color white = System.Windows.Media.Color.FromRgb(255, 255, 255);
        System.Windows.Media.Color black = System.Windows.Media.Color.FromRgb(0, 0, 0);
        double cr = RespChip.ContrastRatio(black, white);
        Chk("v242 contrast formula", cr >= 20.9 && cr <= 21.1);
        System.Windows.Media.Color inkLight = RespChip.PickInk(white);
        System.Windows.Media.Color inkDark = RespChip.PickInk(black);
        Chk("v242 badge ink legible", RespChip.ContrastRatio(inkLight, white) >= 4.5 && RespChip.ContrastRatio(inkDark, black) >= 4.5);
        Chk("v242 badge ink switches", RespChip.Luminance(inkLight) < 0.2 && RespChip.Luminance(inkDark) > 0.5);

        RespChip chip = new RespChip();
        chip.Height = 28;
        chip.CornerRadius = new System.Windows.CornerRadius(Ui.RCtrl);
        chip.Padding = new System.Windows.Thickness(8, 0, 8, 0);
        chip.Margin = new System.Windows.Thickness(0, 0, 6, 0);
        System.Windows.Controls.StackPanel full = new System.Windows.Controls.StackPanel();
        full.Orientation = System.Windows.Controls.Orientation.Horizontal;
        full.Children.Add(Ui.Txt("系统", Ui.FsLabel, UiTheme.Text1, System.Windows.FontWeights.SemiBold));
        TextBlock cntF = Ui.Txt("4", Ui.FsCaption, UiTheme.Text3, System.Windows.FontWeights.Normal);
        cntF.Margin = new System.Windows.Thickness(5, 0, 0, 0);
        full.Children.Add(cntF);
        System.Windows.Controls.StackPanel comp = new System.Windows.Controls.StackPanel();
        comp.Orientation = System.Windows.Controls.Orientation.Horizontal;
        comp.Children.Add(RespChip.MakeBadge("系", System.Windows.Media.Color.FromRgb(0x7F, 0xB4, 0xFF), false));
        TextBlock restTb = Ui.Txt("统", Ui.FsLabel, UiTheme.Text1, System.Windows.FontWeights.SemiBold);
        restTb.Margin = new System.Windows.Thickness(4, 0, 0, 0);
        System.Windows.Controls.Border slot = new System.Windows.Controls.Border();
        slot.ClipToBounds = true;
        slot.Width = 0;
        slot.Child = restTb;
        comp.Children.Add(slot);
        TextBlock cntC = Ui.Txt("4", Ui.FsCaption, UiTheme.Text3, System.Windows.FontWeights.Normal);
        cntC.Margin = new System.Windows.Thickness(4, 0, 0, 0);
        comp.Children.Add(cntC);
        chip.Init(full, comp, slot, "系统");
        Chk("v242 full wider than compact", chip.FullWidth > chip.CompactWidth && chip.CompactWidth > 0 && chip.SlotNaturalWidth > 0);
        chip.SetCompact(true);
        Chk("v242 compact mode set", chip.IsCompactMode && !chip.IsExpanded);

        // v242b: 紧凑专用 Padding/Margin（首次用 chip2 独立元素，避免复用已挂父级的 full/comp/slot）
        RespChip chip2 = new RespChip();
        chip2.Height = 28;
        chip2.Padding = new System.Windows.Thickness(11, 5, 11, 5);
        chip2.Margin = new System.Windows.Thickness(0, 0, 4, 0);
        System.Windows.Controls.StackPanel full2 = new System.Windows.Controls.StackPanel();
        full2.Orientation = System.Windows.Controls.Orientation.Horizontal;
        full2.Children.Add(Ui.Txt("系", Ui.FsLabel, UiTheme.Text1, System.Windows.FontWeights.SemiBold));
        System.Windows.Controls.StackPanel comp2 = new System.Windows.Controls.StackPanel();
        comp2.Orientation = System.Windows.Controls.Orientation.Horizontal;
        comp2.Children.Add(RespChip.MakeBadge("系", System.Windows.Media.Color.FromRgb(0x7F, 0xB4, 0xFF), false));
        System.Windows.Controls.Border slot2 = new System.Windows.Controls.Border();
        slot2.ClipToBounds = true;
        slot2.Width = 0;
        chip2.Init(full2, comp2, slot2, "系统", new System.Windows.Thickness(5, 5, 5, 5), new System.Windows.Thickness(0, 0, 3, 0));
        Chk("v242 compact chrome", chip2.FullWidth > chip2.CompactWidth && chip2.CompactWidth > 0 && chip2.Padding.Left == 11 && chip2.Margin.Right == 4);
        chip2.SetCompact(true);
        Chk("v242 compact chrome applied", chip2.Padding.Left == 5 && chip2.Padding.Top == 5 && chip2.Margin.Right == 3);
        chip2.SetCompact(false);
        Chk("v242 compact chrome restored", chip2.Padding.Left == 11 && chip2.Padding.Top == 5 && chip2.Margin.Right == 4);

        // v244: 统一胶囊（色点 + 首字 + 计数）+ 霜白玻璃表面
        RespChip chip3 = new RespChip();
        chip3.Height = 28;
        chip3.CornerRadius = new System.Windows.CornerRadius(RespChip.PillRadius);
        chip3.Padding = new System.Windows.Thickness(8, 0, 8, 0);
        System.Windows.Controls.StackPanel full3 = new System.Windows.Controls.StackPanel();
        full3.Orientation = System.Windows.Controls.Orientation.Horizontal;
        full3.Children.Add(RespChip.MakeDot(UiTheme.Accent, 5));
        full3.Children.Add(Ui.Txt("系统", Ui.FsLabel, UiTheme.Text1, System.Windows.FontWeights.Normal));
        System.Windows.Controls.StackPanel comp3 = new System.Windows.Controls.StackPanel();
        comp3.Orientation = System.Windows.Controls.Orientation.Horizontal;
        comp3.Children.Add(RespChip.MakeDot(UiTheme.Accent, 3));
        comp3.Children.Add(Ui.Txt("系", Ui.FsLabel, UiTheme.Text1, System.Windows.FontWeights.SemiBold));
        System.Windows.Controls.Border slot3 = new System.Windows.Controls.Border();
        slot3.ClipToBounds = true;
        slot3.Width = 0;
        slot3.Child = Ui.Txt("统", Ui.FsLabel, UiTheme.Text1, System.Windows.FontWeights.SemiBold);
        comp3.Children.Add(slot3);
        chip3.Init(full3, comp3, slot3, "系统");
        chip3.SetGlassActive(false);
        System.Windows.Media.Brush glassIdle = chip3.Background;
        chip3.SetGlassActive(true);
        System.Windows.Media.Brush glassActive = chip3.Background;
        Chk("v244 glass pill", RespChip.PillRadius == 14.0 && chip3.CornerRadius.TopLeft == 14.0 && glassIdle is System.Windows.Media.LinearGradientBrush && glassActive is System.Windows.Media.LinearGradientBrush && !ReferenceEquals(glassIdle, glassActive));
        Chk("v244 glass dot", chip3.Child is System.Windows.Controls.Grid && ((System.Windows.Controls.Grid)chip3.Child).Children.Count >= 3);
        chip3.SetGlassDrop(true);
        Chk("v244 glass drop ring", chip3.BorderThickness.Left == 1.5 && ReferenceEquals(chip3.BorderBrush, UiTheme.Accent));
        chip3.SetGlassDrop(false);
        Chk("v244 category dot", RespChip.CategoryDot("学习", null) is System.Windows.Media.SolidColorBrush && RespChip.CategoryDot("学习", "folder") is System.Windows.Media.SolidColorBrush);
        Chk("v245 wheel target down", Math.Abs(RespChip.WheelHorizontalTarget(0, 200, -120) - 60.0) < 0.01);
        Chk("v245 wheel target clamp", Math.Abs(RespChip.WheelHorizontalTarget(0, 200, 120)) < 0.01 && Math.Abs(RespChip.WheelHorizontalTarget(200, 200, -240) - 200.0) < 0.01);
        Chk("v245 wheel target fine", Math.Abs(RespChip.WheelHorizontalTarget(30, 200, 15) - 22.5) < 0.01 && Math.Abs(RespChip.WheelHorizontalTarget(10, 0, -120) - 10.0) < 0.01);
        chip3.ToolTip = "系统";
        chip3.SetCompact(true);
        Chk("v247c compact hover expands", RespChip.HoverShouldExpand(true) && !RespChip.HoverShouldExpand(false));
        Chk("v247c compact tooltip hidden", chip3.ToolTip == null);
        chip3.ToolTip = "后设提示";
        Chk("v247c compact tooltip suppressed", chip3.ToolTip == null);
        chip3.SetExpanded(true);
        Chk("v247c compact expanded state", chip3.IsExpanded);
        chip3.SetExpanded(false);
        Chk("v247c compact collapse state", !chip3.IsExpanded);
        chip3.SetCompact(false);
        Chk("v247c full tooltip restored", (chip3.ToolTip as string) == "后设提示");
        Chk("v246 footer dock priority", FooterChromeController.DockModeOf(true, true, true) == 2 && FooterChromeController.DockModeOf(false, true, true) == 1 && FooterChromeController.DockModeOf(false, false, true) == 0 && FooterChromeController.DockModeOf(false, true, false) == 0);
    }

    static void V247TabSpringTests()
    {
        Chk("v247 tab hover policy", HeaderTabsController.TabHoverScales(false, true) && !HeaderTabsController.TabHoverScales(true, true) && !HeaderTabsController.TabHoverScales(false, false));
        Chk("v247 tab hover scale", Math.Abs(HeaderTabsController.TabHoverScaleFor(false, true) - 1.05) < 0.0001 && Math.Abs(HeaderTabsController.TabHoverScaleFor(true, true) - 1.0) < 0.0001 && Math.Abs(HeaderTabsController.TabHoverScale - 1.05) < 0.0001);
        double leadX = 0, leadV = 0, trailX = 0, trailV = 0, peakStretch = 0, peakOver = 0;
        for (int i = 0; i < 360; i++)
        {
            HeaderTabsController.AdvanceSpring(ref leadX, ref leadV, 100.0, 26.0, 0.80, 1.0 / 240.0);
            HeaderTabsController.AdvanceSpring(ref trailX, ref trailV, 100.0, 20.5, 0.79, 1.0 / 240.0);
            double stretch = leadX - trailX;
            if (stretch > peakStretch) peakStretch = stretch;
            if (leadX - 100.0 > peakOver) peakOver = leadX - 100.0;
        }
        Chk("v247 tab underline stretch", peakStretch > 8.0 && peakStretch < 20.0);
        Chk("v247 tab underline settle", peakOver > 0.3 && peakOver < 3.0 && Math.Abs(leadX - 100.0) < 0.2 && Math.Abs(trailX - 100.0) < 0.2 && Math.Abs(leadV) < 1.0 && Math.Abs(trailV) < 1.0);
    }

    static void V140HandleTests()
    {
        Chk("handle buildtag", !string.IsNullOrEmpty(Core.BuildTag) && Core.BuildTag.StartsWith("v"));
        Chk("handle thin line size", HandleWindow.ThinW >= 4.5 && HandleWindow.ThinW <= 5.5 && Math.Abs(HandleWindow.ThinH - 56.0) < 0.01);
        Chk("handle open size", HandleWindow.OpenW >= 13.0 && HandleWindow.OpenW <= 15.0 && Math.Abs(HandleWindow.OpenH - 104.0) < 0.01);
        System.Windows.CornerRadius handleCap = HandleWindow.LeftCapRadius;
        Chk("handle left cap corners", handleCap.TopLeft > 0 && handleCap.BottomLeft == handleCap.TopLeft && handleCap.TopRight == 0 && handleCap.BottomRight == 0);
        Chk("handle window hot zone", HandleWindow.WinW >= HandleWindow.OpenW && HandleWindow.WinW <= 44.0 && HandleWindow.WinH >= HandleWindow.OpenH);
        Chk("handle expand api", typeof(HandleWindow).GetMethod("SetExpanded", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance) != null);
        Chk("handle poll cursor", typeof(HandleWindow).GetMethod("PollCursor", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance) != null);
        Chk("handle hot zone generous", HandleWindow.HotW >= 40.0 && HandleWindow.HotHalfH >= 90.0 && HandleWindow.LeaveW > HandleWindow.HotW && HandleWindow.LeaveHalfH > HandleWindow.HotHalfH);
        Chk("handle open spring timing", HandleWindow.ExpandMs >= 150 && HandleWindow.ExpandMs <= 220 && HandleWindow.CollapseMs <= 180 && HandleWindow.SpringOvershoot >= 0.06 && HandleWindow.SpringOvershoot <= 0.10);
        Chk("handle edge magnet removed", typeof(HandleWindow).GetMethod("IsRightEdgeMagnet", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static) == null
            && typeof(HandleWindow).GetMethod("EdgeMagnetPx", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static) == null
            && typeof(HandleWindow).GetField("EdgeMagnetDpi", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static) == null);
        Chk("handle hot zone vertical only", HandleWindow.InsideHandleZone(2040.0, 600.0, 576.0, 2048.0, false)
            && !HandleWindow.InsideHandleZone(2040.0, 700.0, 576.0, 2048.0, false)
            && HandleWindow.InsideHandleZone(2000.0, 700.0, 576.0, 2048.0, true)
            && !HandleWindow.InsideHandleZone(1970.0, 700.0, 576.0, 2048.0, true));
        Chk("handle tap zone pre-magnet", HandleWindow.InsideTapZone(2040.0, 600.0, 576.0, 2048.0)
            && !HandleWindow.InsideTapZone(2040.0, 700.0, 576.0, 2048.0)
            && !HandleWindow.InsideTapZone(1990.0, 600.0, 576.0, 2048.0));
        System.Windows.Media.Color baseTone = System.Windows.Media.Color.FromRgb(0x14, 0x1C, 0x28);
        System.Windows.Media.Color thinTone = HandleWindow.SurfaceTone(false, false, baseTone);
        System.Windows.Media.Color openTone = HandleWindow.SurfaceTone(false, true, baseTone);
        Chk("handle neutral translucent", thinTone.A >= 190 && thinTone.A < 255 && openTone.A >= 190 && openTone.A < 255 && openTone.A > thinTone.A && openTone.R == baseTone.R && openTone.G == baseTone.G && openTone.B == baseTone.B);
        System.Windows.Media.Color rimLight = HandleWindow.RimTone(true, true);
        System.Windows.Media.Color rimDark = HandleWindow.RimTone(false, true);
        Chk("handle rim subtle neutral", rimLight.A >= 0x30 && rimLight.A <= 0x50 && rimDark.A >= 0x30 && rimDark.A <= 0x50 && rimLight.R == 0x2A && rimLight.G == 0x27 && rimLight.B == 0x22 && rimDark.R == 255 && rimDark.G == 255 && rimDark.B == 255);
        Chk("handle press feedback", typeof(HandleWindow).GetField("_pressed", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance) != null && typeof(HandleWindow).GetMethod("ApplyPressVisual", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance) != null);
        Chk("handle no accent gradient", typeof(HandleWindow).GetMethod("MakeCapsuleBrush", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static) == null && typeof(HandleWindow).GetField("_surfaceOpen", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance) != null);
        Chk("handle no shelf drop", typeof(HandleWindow).GetMethod("HandleDragOver") == null && typeof(HandleWindow).GetMethod("HandleDrop") == null);
        Chk("no shelf tray type", Type.GetType("ShelfTray") == null && Type.GetType("ShelfPanelWindow") == null);
        Chk("no shelf store type", Type.GetType("ShelfStore") == null && Type.GetType("ShelfOrigins") == null);
        Chk("no app shelf field", typeof(DeskApp).GetField("Shelf") == null);
        Chk("no drawer shelf busy", typeof(DrawerWindow).GetMethod("ShelfDragBusy", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance) == null);
        Chk("no wb strip field", typeof(DrawerWindow).GetField("_wbStrip", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance) == null
            && typeof(DrawerWindow).GetField("_wbStripChips", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance) == null);
        bool wd = false, ar = false;
        Chk("handle click inside fires", HandleWindow.PollClickEdge(true, ref wd, ref ar, true) == true
            && HandleWindow.PollClickEdge(false, ref wd, ref ar, true) == false);
        wd = false; ar = false;
        Chk("handle click outside no fire", HandleWindow.PollClickEdge(true, ref wd, ref ar, false) == false
            && HandleWindow.PollClickEdge(false, ref wd, ref ar, true) == false);
        wd = false; ar = false;
        Chk("handle click leave no fire", HandleWindow.PollClickEdge(true, ref wd, ref ar, true) == true
            && HandleWindow.PollClickEdge(false, ref wd, ref ar, false) == false
            && HandleWindow.PollClickEdge(false, ref wd, ref ar, true) == false);
        wd = false; ar = false;
        Chk("handle click hold waits", HandleWindow.PollClickEdge(true, ref wd, ref ar, true) == true
            && HandleWindow.PollClickEdge(true, ref wd, ref ar, true) == false
            && HandleWindow.PollClickEdge(true, ref wd, ref ar, false) == false
            && HandleWindow.PollClickEdge(false, ref wd, ref ar, true) == false);
    }

    // ================= v1.1-onboarding: 首次启动向导 =================
    static void V100OnboardingTests()
    {
        Chk("onboarding steps six", OnboardingController.StepCount == 6 && OnboardingController.StepTitles.Length == 6);
        Chk("onboarding setting default off", new Settings().OnboardingDone == false);
        Chk("onboarding host contract", typeof(IOnboardingHost).IsAssignableFrom(typeof(DrawerWindow))
            && typeof(DrawerWindow).GetMethod("TryAutoOnboarding", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance) != null
            && typeof(DrawerWindow).GetMethod("OpenOnboarding", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance) != null);
        Chk("onboarding settings entry", typeof(ISettingsCenterHost).GetMethod("OpenOnboardingFromSettings") != null
            && typeof(IOpenDrawerHost).GetMethod("TryAutoOnboarding") != null
            && typeof(IWindowLifecycleHost).GetMethod("CloseOnboarding") != null);
        Chk("handle poll fast", typeof(HandleWindow).GetField("_poll", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance) != null);
    }

    static void V275RenameClickTests()
    {
        FileItem it = new FileItem(@"C:\dsh-test\a.txt", false);
        Chk("renameclick slow second click schedules", CardMouseController.ShouldScheduleRename(it.Key, it, true, false, false, 1, true));
        Chk("renameclick first click does not", !CardMouseController.ShouldScheduleRename(it.Key, it, false, false, false, 1, true));
        Chk("renameclick different key blocks", !CardMouseController.ShouldScheduleRename("other", it, true, false, false, 1, true));
        Chk("renameclick noRename blocks", !CardMouseController.ShouldScheduleRename(it.Key, it, true, true, false, 1, true));
        Chk("renameclick renaming blocks", !CardMouseController.ShouldScheduleRename(it.Key, it, true, false, true, 1, true));
        Chk("renameclick multi selection blocks", !CardMouseController.ShouldScheduleRename(it.Key, it, true, false, false, 2, true));
        Chk("renameclick unselected blocks", !CardMouseController.ShouldScheduleRename(it.Key, it, true, false, false, 1, false));
        Chk("renameclick null blocks", !CardMouseController.ShouldScheduleRename(null, it, true, false, false, 1, true));
        Chk("wbrename slow second click schedules", WorkbenchTileController.ShouldDeferWbRename(true, it.Key, it, 1, true, true));
        Chk("wbrename first click does not", !WorkbenchTileController.ShouldDeferWbRename(false, it.Key, it, 1, true, true));
        Chk("wbrename multi selection blocks", !WorkbenchTileController.ShouldDeferWbRename(true, it.Key, it, 2, true, true));
        Chk("wbrename hidden blocks", !WorkbenchTileController.ShouldDeferWbRename(true, it.Key, it, 1, true, false));
        Chk("wbrename null/key mismatch blocks", !WorkbenchTileController.ShouldDeferWbRename(true, it.Key, null, 1, true, true)
            && !WorkbenchTileController.ShouldDeferWbRename(true, "other", it, 1, true, true));
    }

    // ================= v283: 开关/工作台反复切换稳定性 =================
    static void V283StabilityTests()
    {
        Chk("v283 buildtag", Core.BuildTag.StartsWith("v283") || Core.BuildTag.StartsWith("v284") || Core.BuildTag.StartsWith("v285") || Core.BuildTag.StartsWith("v286") || Core.BuildTag.StartsWith("v1.1.3") || Core.BuildTag.StartsWith("v1.1.4") || Core.BuildTag.StartsWith("v1.1.5") || Core.BuildTag.StartsWith("v1.1.6") || Core.BuildTag.StartsWith("v287") || Core.BuildTag.StartsWith("v288") || Core.BuildTag.StartsWith("v1.1.7") || Core.BuildTag.StartsWith("v1.1.8") || Core.BuildTag.StartsWith("v289") || Core.BuildTag.StartsWith("v290") || Core.BuildTag.StartsWith("v291") || Core.BuildTag.StartsWith("v1.1.9") || Core.BuildTag.StartsWith("v1.1.10") || Core.BuildTag.StartsWith("v1.1.11") || Core.BuildTag.StartsWith("v293") || Core.BuildTag.StartsWith("v1.2.0") || Core.BuildTag.StartsWith("v1.2.1") || Core.BuildTag.StartsWith("v1.2.2") || Core.BuildTag.StartsWith("v1.2.3"));
        Chk("v283 layout transition api", typeof(DrawerWindow).GetMethod("IsLayoutTransitioning",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance) != null);
        Chk("v283 wb tween contract", typeof(IWorkbenchWindowHost).GetProperty("WbTweening") != null
            && typeof(IOpenDrawerHost).GetProperty("WbTweening") != null);
        Chk("v283 handle latch fields", typeof(HandleWindow).GetField("_lDown", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance) != null
            && typeof(HandleWindow).GetField("_lDownArmed", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance) != null
            && typeof(HandleWindow).GetField("_pressed", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance) != null);
        bool wd = false, ar = false;
        Chk("v283 handle click unchanged", HandleWindow.PollClickEdge(true, ref wd, ref ar, true) == true
            && HandleWindow.PollClickEdge(false, ref wd, ref ar, true) == false);
    }

    // ================= v284: 拉手回退 1.1.2 前 + 加宽弹性展开 =================
    static void V284HandleSpringTests()
    {
        Chk("v284 buildtag", Core.BuildTag.StartsWith("v284") || Core.BuildTag.StartsWith("v285") || Core.BuildTag.StartsWith("v286") || Core.BuildTag.StartsWith("v1.1.4") || Core.BuildTag.StartsWith("v1.1.5") || Core.BuildTag.StartsWith("v1.1.6") || Core.BuildTag.StartsWith("v287") || Core.BuildTag.StartsWith("v288") || Core.BuildTag.StartsWith("v1.1.7") || Core.BuildTag.StartsWith("v1.1.8") || Core.BuildTag.StartsWith("v289") || Core.BuildTag.StartsWith("v290") || Core.BuildTag.StartsWith("v291") || Core.BuildTag.StartsWith("v1.1.9") || Core.BuildTag.StartsWith("v1.1.10") || Core.BuildTag.StartsWith("v1.1.11") || Core.BuildTag.StartsWith("v293") || Core.BuildTag.StartsWith("v1.2.0") || Core.BuildTag.StartsWith("v1.2.1") || Core.BuildTag.StartsWith("v1.2.2") || Core.BuildTag.StartsWith("v1.2.3"));
        Chk("v284 handle idle size", Math.Abs(HandleWindow.ThinW - 5.0) < 0.001 && Math.Abs(HandleWindow.ThinH - 56.0) < 0.001);
        Chk("v284 handle open size", Math.Abs(HandleWindow.OpenW - 14.0) < 0.001 && Math.Abs(HandleWindow.OpenH - 104.0) < 0.001);
        Chk("v284 handle spring endpoints", HandleWindow.SpringPosition(0.0) == 0.0 && HandleWindow.SpringPosition(1.0) == 1.0);
        double peak = 0.0;
        for (int i = 0; i <= 1000; i++)
        {
            double v = HandleWindow.SpringPosition(i / 1000.0);
            if (v > peak) peak = v;
        }
        Chk("v284 handle spring overshoot", peak > 1.07 && peak < 1.09 && Math.Abs(HandleWindow.SpringPosition(1.0) - 1.0) < 0.0001);
        Chk("v284 handle spring duration", HandleWindow.ExpandMs >= 150 && HandleWindow.ExpandMs <= 220 && HandleWindow.CollapseMs <= 180);
        Chk("v284 handle no edge magnet", typeof(HandleWindow).GetMethod("IsRightEdgeMagnet", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static) == null
            && typeof(HandleWindow).GetMethod("EdgeMagnetPx", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static) == null);
        Chk("v284 handle latch fix kept", typeof(HandleWindow).GetField("_lDown", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance) != null
            && typeof(HandleWindow).GetField("_lDownArmed", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance) != null
            && typeof(HandleWindow).GetField("_pressed", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance) != null);
    }

    // ================= v285: 工作台切换滚动条不提前闪现 =================
    static void V285WbScrollTests()
    {
        Chk("v285 buildtag", Core.BuildTag.StartsWith("v285") || Core.BuildTag.StartsWith("v286") || Core.BuildTag.StartsWith("v1.1.5") || Core.BuildTag.StartsWith("v1.1.6") || Core.BuildTag.StartsWith("v287") || Core.BuildTag.StartsWith("v288") || Core.BuildTag.StartsWith("v1.1.7") || Core.BuildTag.StartsWith("v1.1.8") || Core.BuildTag.StartsWith("v289") || Core.BuildTag.StartsWith("v290") || Core.BuildTag.StartsWith("v291") || Core.BuildTag.StartsWith("v1.1.9") || Core.BuildTag.StartsWith("v1.1.10") || Core.BuildTag.StartsWith("v1.1.11") || Core.BuildTag.StartsWith("v293") || Core.BuildTag.StartsWith("v1.2.0") || Core.BuildTag.StartsWith("v1.2.1") || Core.BuildTag.StartsWith("v1.2.2") || Core.BuildTag.StartsWith("v1.2.3"));
        Chk("v285 workbench scrollbars hidden", WorkbenchLayoutController.WbVerticalBarVisibility == System.Windows.Controls.ScrollBarVisibility.Hidden);
        int t1 = ScrollFx.BeginTransition("test1");
        Chk("v285 suppress on", ScrollFx.TransitionSuppressed);
        ScrollFx.EndTransition(t1 + 1, "stale");
        Chk("v285 stale token ignored", ScrollFx.TransitionSuppressed);
        ScrollFx.EndTransition(t1, "test1");
        Chk("v285 suppress off", !ScrollFx.TransitionSuppressed);
        int t2 = ScrollFx.BeginTransition("test2");
        ScrollFx.CancelTransition("reset");
        Chk("v285 cancel releases", !ScrollFx.TransitionSuppressed && t2 > 0);
        int t3 = ScrollFx.BeginTransition("test3");
        Chk("v285 begin increments token", t3 > t2);
        ScrollFx.EndTransition(t3, "test3");
    }

    // ================= v286: 滚轮边界弹簧回弹 + 胶囊悬停联动 =================
    static void V287FixTests()
    {
        Chk("v287 handle timing snappy", HandleWindow.ExpandMs >= 150 && HandleWindow.ExpandMs <= 220 && HandleWindow.CollapseMs <= 150);
        Chk("v287 handle scale pill fields",
            typeof(HandleWindow).GetField("_pillScale", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic) != null &&
            typeof(HandleWindow).GetField("_openQueued", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic) != null);
        Chk("v287 hover lift all zero (v288)", HoverDockController.CardLiftOf(2) == 0.0 && HoverDockController.DockLiftOf(2) == 0.0);
        double hs, hx;
        RespChip.HoverSpecOf(0, out hs, out hx);
        Chk("v287 compact hover center", Math.Abs(hs - 1.07) < 0.0001 && Math.Abs(hx) < 0.0001);
        RespChip.HoverSpecOf(1, out hs, out hx);
        Chk("v287 compact hover neighbor", Math.Abs(hs - 1.012) < 0.0001 && Math.Abs(hx - 1.5) < 0.0001);
        RespChip.HoverSpecOf(-2, out hs, out hx);
        Chk("v287 compact hover far", Math.Abs(hs - 1.0) < 0.0001 && Math.Abs(hx + 0.5) < 0.0001);
        DoubleAnimation sweep = GlassRevealController.MakeSweepAnim();
        Chk("v287 glass sweep single pass",
            sweep != null && sweep.From.HasValue && Math.Abs(sweep.From.Value + 300.0) < 0.01 &&
            sweep.To.HasValue && Math.Abs(sweep.To.Value - 1600.0) < 0.01 &&
            sweep.Duration.HasTimeSpan && sweep.Duration.TimeSpan.TotalMilliseconds == GlassRevealController.SheenMs &&
            !RepeatBehavior.Forever.Equals(sweep.RepeatBehavior));
        Chk("v287 glass sweep on transform",
            typeof(GlassRevealController).GetField("_sheenMove", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic) != null);
    }

    // ================= v288/v289: 悬停原地纵向跳起 + 去挤压 + 工作台就近预览 =================
    static void V288HoverBounceTests()
    {
        Chk("v293 buildtag", Core.BuildTag.StartsWith("v293") || Core.BuildTag.StartsWith("v1.2.0") || Core.BuildTag.StartsWith("v1.2.1") || Core.BuildTag.StartsWith("v1.2.2") || Core.BuildTag.StartsWith("v1.2.3") || Core.BuildTag.StartsWith("v1.2"));
        Chk("v292 dwell 120ms quiet 60ms", HoverDockController.DwellMs == 120 && HoverDockController.SettleQuietMs == 60);
        Chk("v292 dwell gate fast sweep skip", !HoverDockController.DwellReady(80, 80) && !HoverDockController.DwellReady(119, 80)
            && !HoverDockController.DwellReady(150, 20) && HoverDockController.DwellReady(120, 60) && HoverDockController.DwellReady(200, 61));
        Chk("hover lift static/4/dock9 DIP", HoverDockController.LiftOf(1) == 0.0 && HoverDockController.LiftOf(2) == 4.0 && Math.Abs(HoverDockController.LiftOf(3) - 9.0) < 0.001);
        Chk("v292 timing 170 in / 140 out no rebound", HoverDockController.InMs == 170 && HoverDockController.OutMs == 140
            && HoverDockController.LiftInMs == 170 && HoverDockController.LiftOutMs == 140 && HoverDockController.OutMs < HoverDockController.InMs);
        Chk("hover mode2 no push; mode3 dock push", HoverDockController.DockShiftOf(2, 1) == 0.0 && HoverDockController.DockShiftOf(1, 1) == 0.0
            && HoverDockController.RowPushOf(false, 2) == 0.0 && Math.Abs(HoverDockController.DockShiftOf(3, 1) - 10.0) < 0.001
            && Math.Abs(HoverDockController.RowPushOf(false, 3) - 6.0) < 0.001 && HoverDockController.CardLiftOf(3) == 0.0);

        double sc, shift;
        int[] views = new int[] { HoverDockController.ViewCard, HoverDockController.ViewWb, HoverDockController.ViewRow, HoverDockController.ViewCompact };
        for (int i = 0; i < views.Length; i++)
        {
            bool isRow = views[i] == HoverDockController.ViewRow;
            DrawerWindow.HoverDockViewPlanProbe(views[i], 2, out sc, out shift);
            Chk("hover view " + views[i] + " mode2 1.10 no shift", Math.Abs(sc - 1.10) < 0.001 && Math.Abs(shift) < 0.001);
            DrawerWindow.HoverDockViewPlanProbe(views[i], 1, out sc, out shift);
            Chk("hover view " + views[i] + " mode1 1.0 no shift", Math.Abs(sc - 1.0) < 0.001 && Math.Abs(shift) < 0.001);
            DrawerWindow.HoverDockViewPlanProbe(views[i], 3, out sc, out shift);
            Chk("hover view " + views[i] + " mode3 dock", Math.Abs(sc - (isRow ? 1.16 : 1.26)) < 0.001 && Math.Abs(shift - (isRow ? 6.0 : 10.0)) < 0.001);
        }

        // 停稳轻抬：真实 IconEnter 挂缩放+TranslateTransform；零时长（reduced/测试）直接到目标并停住
        Border host = new Border();
        Image icon = new Image();
        icon.Width = 38.0; icon.Height = 38.0;
        host.Child = icon;
        HoverDockController.IconEnter(icon, 1.10, 4.0, 0);
        ScaleTransform st = HoverDockController.FindScale(icon);
        TranslateTransform tt = HoverDockController.FindTranslate(icon);
        Chk("v292 icon lift scale 1.10", st != null && Math.Abs(st.ScaleX - 1.10) < 0.001 && Math.Abs(st.ScaleY - 1.10) < 0.001);
        Chk("v292 icon lift holds -4 DIP", tt != null && Math.Abs(tt.Y + 4.0) < 0.001);
        System.Windows.Point org = icon.RenderTransformOrigin;
        Chk("v292 icon lift center origin", Math.Abs(org.X - 0.5) < 0.001 && Math.Abs(org.Y - 0.5) < 0.001);
        HoverDockController.IconExit(icon, 0);
        Chk("v292 icon exit restores scale+y", st != null && Math.Abs(st.ScaleX - 1.0) < 0.001 && Math.Abs(st.ScaleY - 1.0) < 0.001 && tt != null && Math.Abs(tt.Y) < 0.001);

        // 单行/双行只动图标，行布局宽度不变
        Border rowCard = new Border();
        rowCard.Width = 380.0;
        Border rowIcon = new Border();
        rowIcon.Width = 22.0; rowIcon.Height = 22.0;
        rowCard.Child = rowIcon;
        HoverDockController.IconEnter(rowIcon, 1.10, 4.0, 0);
        Chk("v292 row card width unchanged", Math.Abs(rowCard.Width - 380.0) < 0.001 && rowIcon.RenderTransform != null);

        // v292: 开机自启计划任务（高优先级登录任务 + HKCU Run 兜底）
        string taskXml = Autostart.BuildTaskXml(@"C:\Apps\My & Drawer\DeskDrawer.exe", @"DOMAIN\user");
        Chk("v292 autostart task name", Autostart.TaskName == "DeskDrawer" && Autostart.TaskArg == "--autostart");
        Chk("v292 autostart task logon+priority",
            taskXml.Contains("<LogonTrigger>") && taskXml.Contains(@"<UserId>DOMAIN\user</UserId>")
            && taskXml.Contains("<RunLevel>LeastPrivilege</RunLevel>") && taskXml.Contains("<Priority>4</Priority>")
            && taskXml.Contains("<Arguments>--autostart</Arguments>"));
        Chk("v292 autostart task xml escape",
            taskXml.Contains("My &amp; Drawer") && taskXml.Contains(@"<UserId>DOMAIN\user</UserId>"));
        Chk("v292 autostart task interactive", taskXml.Contains("<LogonType>InteractiveToken</LogonType>")
            && taskXml.Contains("<MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>"));

        // 工作台就近预览定位：右侧优先、右放不下翻左、上下夹紧
        double px, py; string side;
        PreviewController.WbPreviewPlacement(100, 200, 100, 110, 1365, 991, 160, out px, out py, out side);
        Chk("v288 preview near wb right", side == "wb-right" && Math.Abs(px - 212) < 0.01 && Math.Abs(py - 175) < 0.01);
        PreviewController.WbPreviewPlacement(1200, 300, 100, 110, 1365, 991, 160, out px, out py, out side);
        Chk("v288 preview near wb flip left", side == "wb-left" && Math.Abs(px - (1200 - 12 - 196)) < 0.01);
        PreviewController.WbPreviewPlacement(500, 900, 100, 110, 1365, 991, 160, out px, out py, out side);
        Chk("v288 preview near wb clamp bottom", py <= 991 - 8 - 160 + 0.01 && py >= 8);
        PreviewController.WbPreviewPlacement(600, 300, 100, 110, 400, 300, 160, out px, out py, out side);
        Chk("v288 preview near wb tiny window in bounds", px >= 8 - 0.01 && px + 196 <= 400 - 8 + 0.01 && py >= 8 - 0.01 && py + 160 <= 300 - 8 + 0.01);
    }

    static void V286BounceHoverTests()
    {
        Chk("v286 buildtag", Core.BuildTag.StartsWith("v286") || Core.BuildTag.StartsWith("v1.1.6") || Core.BuildTag.StartsWith("v287") || Core.BuildTag.StartsWith("v288") || Core.BuildTag.StartsWith("v1.1.7") || Core.BuildTag.StartsWith("v1.1.8") || Core.BuildTag.StartsWith("v289") || Core.BuildTag.StartsWith("v290") || Core.BuildTag.StartsWith("v291") || Core.BuildTag.StartsWith("v1.1.9") || Core.BuildTag.StartsWith("v1.1.10") || Core.BuildTag.StartsWith("v1.1.11") || Core.BuildTag.StartsWith("v293") || Core.BuildTag.StartsWith("v1.2.0") || Core.BuildTag.StartsWith("v1.2.1") || Core.BuildTag.StartsWith("v1.2.2") || Core.BuildTag.StartsWith("v1.2.3"));
        Chk("v286 edge at top", ScrollFx.AtEdge(0.0, 600.0, 120));
        Chk("v286 edge at bottom", ScrollFx.AtEdge(600.0, 600.0, -120));
        Chk("v286 not at edge", !ScrollFx.AtEdge(300.0, 600.0, -120) && !ScrollFx.AtEdge(300.0, 600.0, 120));
        Chk("v286 horizontal edge", ScrollFx.AtEdge(0.0, 400.0, 120) && ScrollFx.AtEdge(400.0, 400.0, -120));

        ScrollViewer sv = new ScrollViewer();
        Border inner = new Border();
        sv.Content = inner;
        Chk("v286 hide horizontal default", !ScrollFx.GetHideHorizontalBar(sv));
        ScrollFx.SetHideHorizontalBar(sv, true);
        Chk("v286 hide horizontal set", ScrollFx.GetHideHorizontalBar(sv));
        ScrollFx.SetHideHorizontalBar(sv, false);
        ScrollFx.Bounce(sv, false, -120);
        Chk("v286 bounce attaches transform", inner.RenderTransform is TranslateTransform);
        ScrollFx.StopBounce(sv);
        Chk("v286 bounce restores transform", inner.RenderTransform == null);

        // preserve an existing RenderTransform through Bounce/StopBounce
        RotateTransform rot = new RotateTransform(0.0);
        inner.RenderTransform = rot;
        ScrollFx.Bounce(sv, true, 120);
        TransformGroup grp = inner.RenderTransform as TransformGroup;
        Chk("v286 bounce keeps original transform", grp != null && grp.Children.Count == 2 && ReferenceEquals(grp.Children[0], rot));
        ScrollFx.StopBounce(sv);
        RotateTransform restored = inner.RenderTransform as RotateTransform;
        Chk("v286 bounce restore original", restored != null && Math.Abs(restored.Angle) < 0.001);

        RespChip chip = new RespChip();
        chip.SetHoverMotion(1.07, 0.0, true);
        TransformGroup g = chip.RenderTransform as TransformGroup;
        Chk("v286 hover transform created", g != null && g.Children.Count == 2 && g.Children[0] is ScaleTransform);
        Chk("v286 hover scale applied", g != null && Math.Abs(((ScaleTransform)g.Children[0]).ScaleX - 1.07) < 0.001);
        chip.SetHoverMotion(1.0, 0.0, true);
        g = chip.RenderTransform as TransformGroup;
        Chk("v286 hover reset", g != null && Math.Abs(((ScaleTransform)g.Children[0]).ScaleX - 1.0) < 0.001);
        Chk("v286 compact hover expands", RespChip.HoverShouldExpand(true) && !RespChip.HoverShouldExpand(false));
        Chk("v286 bounce displacement limits", ScrollFx.BounceMaxX == 48.0 && ScrollFx.BounceMaxY == 64.0
            && ScrollFx.BounceMaxSpeed == 1800.0 && ScrollFx.BounceImpulse == 650.0);
    }

    static void V278RenameWindowTests()
    {
        Chk("renamewindow uses double-click time", CardMouseController.SlowRenameWindowMs(500) == 1000);
        Chk("renamewindow clamps min/max", CardMouseController.SlowRenameWindowMs(100) == 800
            && CardMouseController.SlowRenameWindowMs(250) == 800
            && CardMouseController.SlowRenameWindowMs(1000) == 1600);
        Chk("renamewindow fallback default", CardMouseController.SlowRenameWindowMs(0) == 1000);
        Chk("renamewindow recent same click accepted", CardMouseController.IsRecentClick("a", 1000, "a", 1600, 1000));
        Chk("renamewindow long pause rejected", !CardMouseController.IsRecentClick("a", 1000, "a", 2501, 1000));
        Chk("renamewindow different key rejected", !CardMouseController.IsRecentClick("a", 1000, "b", 1200, 1000)
            && !CardMouseController.IsRecentClick(null, 0, "a", 1200, 1000));
        Chk("renamewindow selected long after rejected", !CardMouseController.SlowRenameClickEligible(true, "a", 1000, "a", 4000, 1000));
        Chk("renamewindow selected recent accepted", CardMouseController.SlowRenameClickEligible(true, "a", 1000, "a", 1400, 1000)
            && !CardMouseController.SlowRenameClickEligible(false, "a", 1000, "a", 1400, 1000));
    }

    static void V279AutoOpenTests()
    {
        Chk("autoopen temp extensions ignored", WatchController.IsTransientDesktopPath(@"C:\x\a.crdownload")
            && WatchController.IsTransientDesktopPath(@"C:\x\a.part")
            && WatchController.IsTransientDesktopPath(@"C:\x\a.tmp")
            && WatchController.IsTransientDesktopPath(@"C:\x\~$doc.docx")
            && WatchController.IsTransientDesktopPath(@"C:\x\.hidden"));
        Chk("autoopen final files accepted", !WatchController.IsTransientDesktopPath(@"C:\x\report.pdf")
            && !WatchController.IsTransientDesktopPath(@"C:\x\photo.JPG")
            && !WatchController.IsTransientDesktopPath(@"C:\x\archive.zip"));
        Chk("autoopen final names with temp word accepted", !WatchController.IsTransientDesktopPath(@"C:\x\template.docx")
            && !WatchController.IsTransientDesktopPath(@"C:\x\party.txt"));
        Settings st = new Settings();
        Chk("autoopen setting default on", st.AutoOpenNewFile);
    }


    static void V304LocateTests(string tmp)
    {
        Chk("locate newfolder names zh/en", WatchController.IsLikelyNewFolderName("新建文件夹")
            && WatchController.IsLikelyNewFolderName("New folder")
            && WatchController.IsLikelyNewFolderName("新建文件夹 (2)")
            && WatchController.IsLikelyNewFolderName("New folder (3)")
            && WatchController.IsLikelyNewFolderName("新建文件夹(4)"));
        Chk("locate newfolder names rejects other", !WatchController.IsLikelyNewFolderName("新建文件夹备份")
            && !WatchController.IsLikelyNewFolderName("New folder old")
            && !WatchController.IsLikelyNewFolderName("归档")
            && !WatchController.IsLikelyNewFolderName(""));
        Chk("locate app items skipped", WatchController.IsAppItemPath(@"C:\x\a.lnk")
            && WatchController.IsAppItemPath(@"C:\x\a.url")
            && WatchController.IsAppItemPath(@"C:\x\a.exe")
            && WatchController.IsAppItemPath(@"C:\x\a.bat")
            && WatchController.IsAppItemPath(@"C:\x\a.cmd")
            && !WatchController.IsAppItemPath(@"C:\x\a.txt")
            && !WatchController.IsAppItemPath(@"C:\x\a.docx"));
        Chk("locate download temp skipped", WatchController.IsTransientDesktopPath(@"C:\x\a.crdownload")
            && WatchController.IsTransientDesktopPath(@"C:\x\a.part")
            && WatchController.IsTransientDesktopPath(@"C:\x\a.tmp")
            && WatchController.IsTransientDesktopPath(@"C:\x\~$doc.docx")
            && !WatchController.IsTransientDesktopPath(@"C:\x\a.txt"));

        string root = Path.Combine(tmp, "v304loc");
        Directory.CreateDirectory(root);
        string nf = Path.Combine(root, "新建文件夹");
        Directory.CreateDirectory(nf);
        Chk("locate newfolder recognized fresh empty", WatchController.IsLikelyNewFolder(nf));
        Directory.CreateDirectory(Path.Combine(nf, "child"));
        Chk("locate newfolder nonempty rejected", !WatchController.IsLikelyNewFolder(nf));
        string nf2 = Path.Combine(root, "新建文件夹 (2)");
        Directory.CreateDirectory(nf2);
        Directory.SetCreationTimeUtc(nf2, DateTime.UtcNow.AddSeconds(-120));
        Chk("locate newfolder stale rejected", !WatchController.IsLikelyNewFolder(nf2));
        string other = Path.Combine(root, "归档");
        Directory.CreateDirectory(other);
        Chk("locate moved folder named other not new", !WatchController.IsLikelyNewFolder(other));

        Chk("locate conflict copy names", DrawerWindow.LooksLikeConflictCopyName("a (2).txt", "a.txt")
            && DrawerWindow.LooksLikeConflictCopyName("docs (3)", "docs")
            && DrawerWindow.LooksLikeConflictCopyName("a.txt", "a.txt")
            && !DrawerWindow.LooksLikeConflictCopyName("a (1).txt", "a.txt")
            && !DrawerWindow.LooksLikeConflictCopyName("b.txt", "a.txt"));
        Chk("locate label texts", DrawerWindow.LocateLabelText(false) == "已定位 · 新文件"
            && DrawerWindow.LocateLabelText(true) == "已定位 · 新文件夹");
        Chk("locate scroll top align", CardPanel.ScrollTopTarget(200, 1000) == 200
            && CardPanel.ScrollTopTarget(1200, 1000) == 1000
            && CardPanel.ScrollTopTarget(-5, 100) == 0
            && CardPanel.ScrollTopTarget(50, 0) == 0);
        int now = Environment.TickCount;
        Chk("locate scroll program window", DrawerWindow.LocateScrollIsProgram(unchecked(now + 500), now)
            && !DrawerWindow.LocateScrollIsProgram(now, now)
            && !DrawerWindow.LocateScrollIsProgram(unchecked(now - 10), now));
        Chk("locate scroll user move clear", DrawerWindow.LocateScrollMovedFar(120.0, 100.0)
            && !DrawerWindow.LocateScrollMovedFar(101.0, 100.0)
            && !DrawerWindow.LocateScrollMovedFar(120.0, -1.0));
        Chk("locate auto rename only new folder", DrawerWindow.LocateAutoRenameFor(true, true)
            && !DrawerWindow.LocateAutoRenameFor(true, false)
            && !DrawerWindow.LocateAutoRenameFor(false, true)
            && !DrawerWindow.LocateAutoRenameFor(false, false));
        Settings lset = new Settings();
        lset.AutoOpenNewFile = false;
        Chk("locate setting off disables chain", !DrawerWindow.LocateShouldOpen(lset) && !DrawerWindow.LocateShouldOpen(null));
        lset.AutoOpenNewFile = true;
        Chk("locate setting on enables chain", DrawerWindow.LocateShouldOpen(lset));
        WatchController.PendingNewFile pa = new WatchController.PendingNewFile { Path = @"C:\d\b.txt", Sequence = 3 };
        WatchController.PendingNewFile pb = new WatchController.PendingNewFile { Path = @"C:\d\a.txt", Sequence = 1 };
        WatchController.PendingNewFile pc = new WatchController.PendingNewFile { Path = @"C:\d\c.txt", Sequence = 2 };
        List<WatchController.PendingNewFile> pl = new List<WatchController.PendingNewFile>();
        pl.Add(pa); pl.Add(pb); pl.Add(pc);
        pl.Sort(WatchController.ComparePending);
        Chk("locate multi first by sequence", pl[0].Sequence == 1 && pl[0].Path.EndsWith("a.txt") && pl[2].Sequence == 3);
        WatchController.PendingNewFile tie1 = new WatchController.PendingNewFile { Path = @"C:\d\x.txt", Sequence = 7 };
        WatchController.PendingNewFile tie2 = new WatchController.PendingNewFile { Path = @"C:\d\w.txt", Sequence = 7 };
        List<WatchController.PendingNewFile> pt = new List<WatchController.PendingNewFile>();
        pt.Add(tie1); pt.Add(tie2);
        pt.Sort(WatchController.ComparePending);
        Chk("locate multi tie path order", pt[0].Path.EndsWith("w.txt"));
        Chk("locate clear on user scroll only", !DrawerWindow.LocateShouldClearOnScroll(unchecked(now + 500), now, 500.0, 0.0)
            && DrawerWindow.LocateShouldClearOnScroll(now, now, 500.0, 0.0)
            && !DrawerWindow.LocateShouldClearOnScroll(now, now, 1.0, 0.0));
    }

    static void V280GlassRevealTests()
    {
        Chk("reveal eligible glass normal", GlassRevealController.Eligible(true, false));
        Chk("reveal skipped non-glass or reduced", !GlassRevealController.Eligible(false, false)
            && !GlassRevealController.Eligible(true, true));
        Chk("reveal waits stable and first frame", !GlassRevealController.ShouldGo(false, true)
            && !GlassRevealController.ShouldGo(true, false)
            && GlassRevealController.ShouldGo(true, true));
        Chk("reveal timeout at 800ms", !GlassRevealController.ShouldTimeout(799, false)
            && GlassRevealController.ShouldTimeout(800, false)
            && GlassRevealController.ShouldTimeout(0, true));
        Chk("reveal timings", GlassRevealController.TimeoutMs == 800
            && GlassRevealController.SheenMs == 1200
            && GlassRevealController.GlassFadeMs == 240
            && GlassRevealController.ContentFadeMs == 180
            && GlassRevealController.ContentDelayMs == 20
            && GlassRevealController.SheenFadeMs == 160
            && GlassRevealController.OutMs == 160);
        Chk("reveal reduced fade zero", GlassRevealController.FadeMsFor(true, 240) == 0
            && GlassRevealController.FadeMsFor(false, 240) == 240);
    }

    static void V281ShelfMigrationTests(string tmp)
    {
        string root = Path.Combine(tmp, "v281mig");
        string oldDir = Path.Combine(root, "old");
        string newDir = Path.Combine(root, "new");
        Directory.CreateDirectory(Path.Combine(oldDir, "sub"));
        Directory.CreateDirectory(newDir);
        File.WriteAllText(Path.Combine(oldDir, "a.txt"), "A");
        File.WriteAllText(Path.Combine(oldDir, "sub", "b.txt"), "B");
        File.WriteAllText(Path.Combine(oldDir, "dup.txt"), "old");
        File.WriteAllText(Path.Combine(newDir, "dup.txt"), "new");
        File.WriteAllText(Path.Combine(newDir, "keep.txt"), "keep");

        int moved, renamed; string error; bool rolledBack;
        bool ok = ShelfMigrator.Migrate(oldDir, newDir, null, null, out moved, out renamed, out error, out rolledBack);
        Chk("shelf migrate merge ok", ok && error == null && moved == 3 && renamed == 1);
        Chk("shelf migrate files moved", File.Exists(Path.Combine(newDir, "a.txt"))
            && File.Exists(Path.Combine(newDir, "sub", "b.txt"))
            && File.Exists(Path.Combine(newDir, "dup (2).txt"))
            && File.ReadAllText(Path.Combine(newDir, "dup.txt")) == "new"
            && File.ReadAllText(Path.Combine(newDir, "dup (2).txt")) == "old"
            && File.Exists(Path.Combine(newDir, "keep.txt")));
        Chk("shelf migrate old removed", !Directory.Exists(oldDir) || Directory.GetFileSystemEntries(oldDir).Length == 0);

        string nestedOld = Path.Combine(root, "nested");
        Directory.CreateDirectory(nestedOld);
        File.WriteAllText(Path.Combine(nestedOld, "x.txt"), "x");
        bool nestedOk = ShelfMigrator.Migrate(nestedOld, Path.Combine(nestedOld, "child"), null, null,
            out moved, out renamed, out error, out rolledBack);
        Chk("shelf migrate allows new inside old", nestedOk && error == null
            && File.Exists(Path.Combine(nestedOld, "child", "x.txt"))
            && Directory.Exists(nestedOld));

        string missingOld = Path.Combine(root, "gone");
        string freshNew = Path.Combine(root, "fresh");
        bool fresh = ShelfMigrator.Migrate(missingOld, freshNew, null, null,
            out moved, out renamed, out error, out rolledBack);
        Chk("shelf migrate missing old switches", fresh && Directory.Exists(freshNew) && moved == 0);
    }

    static void V293ShelfPlanTests(string tmp)
    {
        string root = Path.Combine(tmp, "v293plan");
        string oldDir = Path.Combine(root, "old");
        string newDir = Path.Combine(root, "DeskDrawer收纳盒");
        Directory.CreateDirectory(Path.Combine(oldDir, "inner"));
        Directory.CreateDirectory(newDir);
        File.WriteAllText(Path.Combine(oldDir, "keep.txt"), "K");
        File.WriteAllText(Path.Combine(oldDir, "inner", "x.txt"), "X");

        bool broad;
        List<ShelfMoveEntry> plan = ShelfMovePlan.Scan(oldDir, newDir, out broad);
        Chk("v293 plan non-broad all checked", !broad && plan.Count == 2
            && plan.TrueForAll(delegate(ShelfMoveEntry e) { return e.IsDefaultChecked; }));
        ShelfMoveEntry dirEntry = plan.Find(delegate(ShelfMoveEntry e) { return e.Name == "inner"; });
        Chk("v293 plan dir meta", dirEntry != null && dirEntry.IsDirectory && dirEntry.ChildCount == 1
            && ShelfMovePlan.Summary(dirEntry) == "文件夹 · 1 项");
        ShelfMoveEntry fileEntry = plan.Find(delegate(ShelfMoveEntry e) { return e.Name == "keep.txt"; });
        Chk("v293 plan file meta", fileEntry != null && !fileEntry.IsDirectory && ShelfMovePlan.Summary(fileEntry) == "文件");
        Chk("v293 plan fixed name", ShelfMovePlan.IsFixedShelfPath(newDir) && !ShelfMovePlan.IsFixedShelfPath(oldDir));
        string driveRoot = Path.GetPathRoot(Path.GetFullPath(tmp));
        Chk("v293 plan broad location", ShelfMovePlan.IsBroadLocation(driveRoot)
            && ShelfMovePlan.IsBroadLocation(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile))
            && !ShelfMovePlan.IsBroadLocation(oldDir));

        // new shelf nested inside old parent's child: scan must skip target path itself
        string parentOld = Path.Combine(root, "planparent");
        string parentNew = Path.Combine(parentOld, "DeskDrawer收纳盒");
        Directory.CreateDirectory(Path.Combine(parentOld, "sub"));
        Directory.CreateDirectory(parentNew);
        File.WriteAllText(Path.Combine(parentOld, "p.txt"), "P");
        List<ShelfMoveEntry> plan2 = ShelfMovePlan.Scan(parentOld, parentNew, out broad);
        Chk("v293 plan skips target path", !broad && plan2.Count == 2
            && plan2.Find(delegate(ShelfMoveEntry e) { return e.Name == "DeskDrawer收纳盒"; }) == null);

        int moved, renamed; string error; bool rolledBack;
        HashSet<string> only = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        only.Add("keep.txt");
        bool ok = ShelfMigrator.Migrate(oldDir, newDir, null, null, out moved, out renamed, out error, out rolledBack, only);
        Chk("v293 whitelist moves only selected", ok && error == null && moved == 1 && renamed == 0
            && File.Exists(Path.Combine(newDir, "keep.txt")) && !File.Exists(Path.Combine(newDir, "inner", "x.txt"))
            && !Directory.Exists(Path.Combine(newDir, "inner")));

        // failure rollback: lock z.txt so MoveFile throws after a.txt has already moved
        string old2 = Path.Combine(root, "old2");
        string new2 = Path.Combine(root, "new2");
        Directory.CreateDirectory(old2);
        File.WriteAllText(Path.Combine(old2, "a.txt"), "A2");
        File.WriteAllText(Path.Combine(old2, "z.txt"), "Z2");
        using (FileStream hold = new FileStream(Path.Combine(old2, "z.txt"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            ok = ShelfMigrator.Migrate(old2, new2, null, null, out moved, out renamed, out error, out rolledBack);
        }
        Chk("v293 failed migrate rolls back", !ok && rolledBack && !string.IsNullOrEmpty(error) && moved == 1
            && File.Exists(Path.Combine(old2, "a.txt")) && File.Exists(Path.Combine(old2, "z.txt"))
            && !File.Exists(Path.Combine(new2, "a.txt")));
        Chk("v293 rollback removes created root", !Directory.Exists(new2) || Directory.GetFileSystemEntries(new2).Length == 0);
        Chk("v293 pointer ease alpha", GlassLive.PointerAlpha(0.033) >= 0.45 && GlassLive.PointerAlpha(0.033) <= 0.60
            && Math.Abs(GlassLive.PointerAlpha(0.5) - 0.70) < 0.0001
            && GlassLive.PointerAlpha(0.001) >= 0.25
            && Math.Abs(GlassLive.PointerAlpha(0.1) - 0.70) < 0.0001
            && GlassLive.PointerAlpha(0.06) > GlassLive.PointerAlpha(0.033));
    }

    // v302: 迁移到旧收纳夹内部的新收纳盒（如 D:\收纳盒 → D:\收纳盒\DeskDrawer收纳盒）必须可用且不误删。
    static void V302NestedMigrateTests(string tmp)
    {
        string root = Path.Combine(tmp, "v302nested");
        if (Directory.Exists(root)) Directory.Delete(root, true);
        Directory.CreateDirectory(root);

        string old1 = Path.Combine(root, "收纳盒");
        string new1 = Path.Combine(old1, "DeskDrawer收纳盒");
        Directory.CreateDirectory(Path.Combine(old1, "学习"));
        Directory.CreateDirectory(Path.Combine(old1, "工具", "sub"));
        Directory.CreateDirectory(Path.Combine(old1, "空盒"));
        File.WriteAllText(Path.Combine(old1, "学习", "a.txt"), "A");
        File.WriteAllText(Path.Combine(old1, "学习", "b.txt"), "B");
        File.WriteAllText(Path.Combine(old1, "工具", "sub", "c.txt"), "C");
        File.WriteAllText(Path.Combine(old1, "桌面文件.txt"), "D");

        bool broad;
        List<ShelfMoveEntry> plan = ShelfMovePlan.Scan(old1, new1, out broad);
        Chk("v302 nested plan lists old boxes", !broad && plan.Count == 4
            && plan.Find(delegate(ShelfMoveEntry e) { return e.Name == "学习"; }) != null
            && plan.Find(delegate(ShelfMoveEntry e) { return e.Name == "DeskDrawer收纳盒"; }) == null);

        int moved, renamed; string error; bool rolledBack;
        bool ok = ShelfMigrator.Migrate(old1, new1, null, null, out moved, out renamed, out error, out rolledBack);
        Chk("v302 nested migrate ok", ok && error == null && moved == 4 && renamed == 0 && !rolledBack);
        Chk("v302 nested files inside new shelf", File.Exists(Path.Combine(new1, "学习", "a.txt"))
            && File.Exists(Path.Combine(new1, "学习", "b.txt"))
            && File.Exists(Path.Combine(new1, "工具", "sub", "c.txt"))
            && File.Exists(Path.Combine(new1, "桌面文件.txt"))
            && Directory.Exists(Path.Combine(new1, "空盒")));
        Chk("v302 nested keeps new shelf and cleans old", Directory.Exists(old1) && Directory.Exists(new1)
            && !Directory.Exists(Path.Combine(old1, "学习"))
            && !Directory.Exists(Path.Combine(old1, "工具"))
            && !Directory.Exists(Path.Combine(old1, "空盒"))
            && !File.Exists(Path.Combine(old1, "桌面文件.txt")));

        // 只勾选部分旧条目：未勾选的留在原位置，旧的已迁空条目清理，新收纳盒保留。
        string old2 = Path.Combine(root, "pickold");
        string new2 = Path.Combine(old2, "DeskDrawer收纳盒");
        Directory.CreateDirectory(Path.Combine(old2, "搬走"));
        Directory.CreateDirectory(Path.Combine(old2, "留下"));
        File.WriteAllText(Path.Combine(old2, "搬走", "a.txt"), "A2");
        File.WriteAllText(Path.Combine(old2, "留下", "b.txt"), "B2");
        HashSet<string> only = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        only.Add("搬走");
        ok = ShelfMigrator.Migrate(old2, new2, null, null, out moved, out renamed, out error, out rolledBack, only);
        Chk("v302 nested whitelist keeps unselected", ok && moved == 1
            && File.Exists(Path.Combine(new2, "搬走", "a.txt"))
            && !Directory.Exists(Path.Combine(old2, "搬走"))
            && File.Exists(Path.Combine(old2, "留下", "b.txt"))
            && Directory.Exists(old2));

        // 新收纳盒已存在且同名文件冲突：自动改名保留双方，旧目录清理不能误删新收纳盒。
        string old3 = Path.Combine(root, "confold");
        string new3 = Path.Combine(old3, "DeskDrawer收纳盒");
        Directory.CreateDirectory(Path.Combine(old3, "学习"));
        Directory.CreateDirectory(Path.Combine(new3, "学习"));
        File.WriteAllText(Path.Combine(old3, "学习", "x.txt"), "NEW");
        File.WriteAllText(Path.Combine(new3, "学习", "x.txt"), "OLD");
        ok = ShelfMigrator.Migrate(old3, new3, null, null, out moved, out renamed, out error, out rolledBack);
        Chk("v302 nested conflict renames", ok && moved == 1 && renamed == 1
            && File.ReadAllText(Path.Combine(new3, "学习", "x.txt")) == "OLD"
            && File.ReadAllText(Path.Combine(new3, "学习", "x (2).txt")) == "NEW"
            && !Directory.Exists(Path.Combine(old3, "学习")));

        // 反向嵌套（新位置包含旧收纳夹）仍然拒绝。
        string wrap = Path.Combine(root, "wrap");
        string old4 = Path.Combine(wrap, "inner");
        Directory.CreateDirectory(old4);
        File.WriteAllText(Path.Combine(old4, "keep.txt"), "K");
        ok = ShelfMigrator.Migrate(old4, wrap, null, null, out moved, out renamed, out error, out rolledBack);
        Chk("v302 new containing old rejected", !ok && error != null
            && File.Exists(Path.Combine(old4, "keep.txt")) && Directory.Exists(old4));

        // 嵌套迁移失败时回滚：旧文件回原位，本次新建的新收纳盒不残留内容。
        string old5 = Path.Combine(root, "failold");
        string new5 = Path.Combine(old5, "DeskDrawer收纳盒");
        Directory.CreateDirectory(old5);
        File.WriteAllText(Path.Combine(old5, "a.txt"), "A5");
        File.WriteAllText(Path.Combine(old5, "z.txt"), "Z5");
        using (FileStream hold = new FileStream(Path.Combine(old5, "z.txt"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            ok = ShelfMigrator.Migrate(old5, new5, null, null, out moved, out renamed, out error, out rolledBack);
        }
        Chk("v302 nested rollback keeps files", !ok && rolledBack
            && File.Exists(Path.Combine(old5, "a.txt")) && File.Exists(Path.Combine(old5, "z.txt"))
            && (!Directory.Exists(new5) || Directory.GetFileSystemEntries(new5).Length == 0));
    }

    // ================= v139-selwobble: 选中反馈改为图标晃动（无选中框） =================
    static void V139SelWobbleTests()
    {
        Chk("selwobble params", SelectionFx.WobbleDeg >= 4.0 && SelectionFx.WobbleDeg <= 10.0
            && SelectionFx.CycleMs >= 800 && SelectionFx.CycleMs <= 4000
            && SelectionFx.SwayMs > 0 && SelectionFx.SwayMs < SelectionFx.CycleMs);
        Chk("selwobble keys", SelectionFx.SwayTimes.Length == SelectionFx.SwayFactors.Length
            && SelectionFx.SwayTimes.Length >= 6 && SelectionFx.SwayTimes[0] == 0
            && SelectionFx.SwayTimes[SelectionFx.SwayTimes.Length - 1] == SelectionFx.SwayMs
            && SelectionFx.SwayFactors[SelectionFx.SwayFactors.Length - 1] == 0.0);
        bool mono = true; bool alt = true;
        for (int i = 1; i < SelectionFx.SwayTimes.Length; i++)
        {
            if (SelectionFx.SwayTimes[i] <= SelectionFx.SwayTimes[i - 1]) mono = false;
            if (i > 1 && SelectionFx.SwayFactors[i] * SelectionFx.SwayFactors[i - 1] > 0) alt = false;
        }
        Chk("selwobble waves descending", mono && alt);
        System.Windows.Controls.Border host = new System.Windows.Controls.Border();
        System.Windows.Controls.Image img = new System.Windows.Controls.Image();
        host.Child = img;
        SelectionFx.Apply(img, true, true);
        Chk("selwobble reduced off", !SelectionFx.IsAnimating(img) && FindRotForTest(img) == null);
        SelectionFx.Apply(img, false, false);
        Chk("selwobble off idle", !SelectionFx.IsAnimating(img) && FindRotForTest(img) == null);
        SelectionFx.Apply(img, true, false);
        System.Windows.Media.RotateTransform rt1 = FindRotForTest(img);
        Chk("selwobble on animates", SelectionFx.IsAnimating(img) && rt1 != null && rt1.HasAnimatedProperties);
        Chk("selwobble origin base", Math.Abs(img.RenderTransformOrigin.X - 0.5) < 0.001 && Math.Abs(img.RenderTransformOrigin.Y - 1.0) < 0.001);
        SelectionFx.Apply(img, true, false);
        Chk("selwobble repeat stable", ReferenceEquals(rt1, FindRotForTest(img)));
        System.Windows.Controls.Image img2 = new System.Windows.Controls.Image();
        System.Windows.Media.TransformGroup tg = new System.Windows.Media.TransformGroup();
        tg.Children.Add(new System.Windows.Media.ScaleTransform(1.1, 1.1));
        img2.RenderTransform = tg;
        SelectionFx.Apply(img2, true, false);
        System.Windows.Media.TransformGroup tg2 = img2.RenderTransform as System.Windows.Media.TransformGroup;
        int scCount = 0, rtCount = 0;
        if (tg2 != null)
        {
            foreach (System.Windows.Media.Transform tt in tg2.Children)
            {
                if (tt is System.Windows.Media.ScaleTransform) scCount++;
                if (tt is System.Windows.Media.RotateTransform) rtCount++;
            }
        }
        Chk("selwobble keeps scale group", tg2 != null && scCount == 1 && rtCount == 1);
        SelectionFx.Reset(img);
        Chk("selwobble reset", !SelectionFx.IsAnimating(img) && rt1 != null && !rt1.HasAnimatedProperties && Math.Abs(rt1.Angle) < 0.001);
        SelectionFx.Apply(null, true, false);
        SelectionFx.Reset(null);
        Chk("selwobble null safe", true);
        // 静态兜底：reduced-motion 下不再创建新变换
        System.Windows.Controls.Image img3 = new System.Windows.Controls.Image();
        SelectionFx.Apply(img3, true, true);
        Chk("selwobble reduced no transform", (img3.RenderTransform == null || ReferenceEquals(img3.RenderTransform, System.Windows.Media.Transform.Identity))
            && FindRotForTest(img3) == null && !SelectionFx.IsAnimating(img3));
    }

    static System.Windows.Media.RotateTransform FindRotForTest(System.Windows.FrameworkElement el)
    {
        System.Windows.Media.Transform t = el == null ? null : el.RenderTransform;
        System.Windows.Media.RotateTransform r = t as System.Windows.Media.RotateTransform;
        if (r != null) return r;
        System.Windows.Media.TransformGroup g = t as System.Windows.Media.TransformGroup;
        if (g != null)
        {
            foreach (System.Windows.Media.Transform tt in g.Children)
            {
                r = tt as System.Windows.Media.RotateTransform;
                if (r != null) return r;
            }
        }
        return null;
    }

    // ===== v248 质量基座：属性测试内核 / 不变量注册表 =====
    static void V248PropEngineTests()
    {
        PropTest.Rng a = new PropTest.Rng(12345UL);
        PropTest.Rng b = new PropTest.Rng(12345UL);
        bool same = true;
        for (int i = 0; i < 8; i++) if (a.NextU64() != b.NextU64()) same = false;
        Check("prop engine rng deterministic", same, "8 draws seed=12345");

        PropTest.Rng c = new PropTest.Rng(999UL);
        PropTest.Rng d = new PropTest.Rng(12345UL);
        Check("prop engine rng seed differs", d.NextU64() != c.NextU64(), "seed 12345 vs 999");

        PropTest.IGen<string> sg = PropTest.Str(6);
        PropTest.Rng g = new PropTest.Rng(7UL);
        System.Collections.Generic.HashSet<string> seen = new System.Collections.Generic.HashSet<string>();
        bool lenOk = true;
        for (int i = 0; i < 300; i++)
        {
            string s = sg.Next(g);
            if (s == null || s.Length > 6) lenOk = false;
            else seen.Add(s);
        }
        Check("prop engine str gen length", lenOk, "maxLen=6");
        Check("prop engine str gen variety", seen.Count >= 8, "distinct=" + seen.Count);

        PropTest.Outcome o = PropTest.Probe<int>(PropTest.Int(0, 100), delegate(int x) { if (x >= 10) throw new Exception("ge10"); }, 200, 42UL);
        Check("prop engine finds failure", !o.Ok, "expect failure");
        Check("prop engine shrinks to 10", !o.Ok && o.Input == "10", "input=" + (o.Input ?? "") + " steps=" + o.ShrinkSteps + " seed=" + PropTest.Hex(o.Seed));

        PropTest.Outcome p = PropTest.Probe<int>(PropTest.Int(0, 100), delegate(int x) { if (x < 0) throw new Exception("neg"); }, 200, 42UL);
        Check("prop engine passes true property", p.Ok, "iters=200");

        PropTest.Outcome q = PropTest.Probe<string>(PropTest.Str(5), delegate(string s) { if (s != null && s.Length > 2) throw new Exception("long"); }, 100, 99UL);
        string qIn = (q.Input != null && q.Input.Length >= 2) ? q.Input.Substring(1, q.Input.Length - 2) : "";
        Check("prop engine string shrink minimal", !q.Ok && q.Input != null && q.Input.StartsWith("\"") && qIn.Length == 3, "input=" + (q.Input ?? "") + " steps=" + q.ShrinkSteps);

        PropTest.IGen<PropTest.PropPair<int, bool>> pgen = PropTest.Pair(PropTest.Int(0, 9), PropTest.Bool());
        PropTest.Rng pr = new PropTest.Rng(3UL);
        bool pairOk = true;
        for (int i = 0; i < 50; i++)
        {
            PropTest.PropPair<int, bool> v = pgen.Next(pr);
            if (v.First < 0 || v.First > 9) pairOk = false;
        }
        Check("prop engine pair gen", pairOk, "50 draws");
    }

    static void V248InvariantTests()
    {
        string err;
        bool ok = Invariants.Validate(out err);
        Check("invariants registry valid", ok, ok ? ("ids=" + Invariants.All.Count) : err);
        Check("invariants candidate count", Invariants.All.Count >= 11, "count=" + Invariants.All.Count);
        Check("invariants has I-CANVAS", Invariants.Get("I-CANVAS") != null, "lookup");
        Check("invariants has I-SHELL", Invariants.Get("I-SHELL") != null, "lookup");
        Check("invariants natural order check", Invariants.NaturalCompareWeakOrder("a2", "a10", "a11"), "a2<a10<a11");
        Check("invariants normpath check", Invariants.NormPathIdempotent(" C:\\a\\b\\ "), "idempotent");
    }

    static void V248PropTests()
    {
        PropTest.RegisterAll();
        int n = PropTest.Count;
        Check("v248 properties registered", n >= 5, "count=" + n);
        ulong seed = PropTest.BaseSeedFromEnv();
        int fails = PropTest.RunAll(PropTest.SelfIters, seed, delegate(string name, bool ok, string detail) { Check(name, ok, detail); });
        Check("v248 properties all pass", fails == 0, "fails=" + fails + " iters=" + PropTest.SelfIters + " seed=" + PropTest.Hex(seed));
    }

    // v249-proptests: 历史 bug 派生属性（注册 Id 见 drawer\docs\quality\bug-tests.json）
    static void V249PropTests(string tmp)
    {
        PropTest.CanvasTestDir = tmp;
        PropTest.RegisterAll();
        int n = PropTest.Count;
        Check("v249 properties registered", n >= 32, "count=" + n);
        Check("v249 bug property ids present", PropTest.Has("P-LEAVE-001") && PropTest.Has("P-SCROLL-002") && PropTest.Has("P-CANVAS-003") && PropTest.Has("P-DROP-004"), "has");
        ulong seed = PropTest.BaseSeedFromEnv();
        int fails = PropTest.RunAll(PropTest.SelfIters, seed, delegate(string name, bool ok, string detail) { Check(name, ok, detail); });
        Check("v249 properties all pass", fails == 0, "fails=" + fails + " iters=" + PropTest.SelfIters + " seed=" + PropTest.Hex(seed));
        try { CanvasStore.ResetForTest(); } catch (Exception __ex) { Log.Swallow(__ex); }
        PropTest.CanvasTestDir = null;
    }

    // v250-invariants: 隐式不变量形式化结论（模型在 drawer\_dev\quality\formal，报告见 drawer\docs\quality\formal\report.json）
    internal static void V250InvariantsTests()
    {
        string err;
        bool ok = Invariants.Validate(out err);
        Check("v250 invariants valid", ok, ok ? ("count=" + Invariants.All.Count) : err);
        Check("v250 invariants count 15", Invariants.All.Count == 15, "count=" + Invariants.All.Count);
        int proven = 0, cex = 0, unproven = 0, cand = 0;
        foreach (Invariants.Def d in Invariants.All)
        {
            if (d.Status == "proven") proven++;
            else if (d.Status == "counterexample") cex++;
            else if (d.Status == "unproven") unproven++;
            else cand++;
            Check("v250 evidence " + d.Id, d.Status == "candidate" || !string.IsNullOrEmpty(d.Evidence), d.Status);
        }
        Check("v250 status distribution", proven == 10 && cex == 4 && unproven == 1 && cand == 0, "proven=" + proven + " cex=" + cex + " unproven=" + unproven + " candidate=" + cand);
        Check("v250 I-KEYMAP proven", Invariants.Get("I-KEYMAP") != null && Invariants.Get("I-KEYMAP").Status == "proven", "I-KEYMAP");
        Check("v250 I-TAG proven", Invariants.Get("I-TAG") != null && Invariants.Get("I-TAG").Status == "proven", "I-TAG");
        Check("v250 I-SORT counterexample", Invariants.Get("I-SORT") != null && Invariants.Get("I-SORT").Status == "counterexample", "I-SORT");
        Check("v250 I-SHELL unproven", Invariants.Get("I-SHELL") != null && Invariants.Get("I-SHELL").Status == "unproven", "I-SHELL");
        Key oemPipe, oemBack;
        ModifierKeys m0;
        bool p1 = KeyMap.TryParse("OemPipe", out oemPipe, out m0) && oemPipe == Key.OemPipe;
        bool p2 = KeyMap.TryParse("\\", out oemBack, out m0) && oemBack == Key.OemBackslash;
        string lbl = KeyMap.KeyLabel(Key.OemPipe);
        string backLbl = KeyMap.KeyLabel(Key.OemBackslash);
        Check("v250 keymap oempipe token", p1 && p2 && lbl == "OemPipe" && backLbl == "\\", "lbl=" + lbl + " back=" + backLbl);
        string b = KeyMap.Format(Key.OemPipe, ModifierKeys.Control);
        Key k2; ModifierKeys m2;
        Check("v250 keymap oempipe roundtrip", KeyMap.TryParse(b, out k2, out m2) && k2 == Key.OemPipe && m2 == ModifierKeys.Control, b);
        string cleaned = Tags.CleanName("a\tb\r\nc");
        string shown = cleaned.Replace("\t", "<TAB>").Replace("\r", "<CR>").Replace("\n", "<LF>");
        Check("v250 tag clean name", cleaned == "a b  c" && Tags.CleanName(cleaned) == cleaned && Tags.CleanName(null) == "", shown);
    }

    // v274-scrollfx: 滚动条纯几何 + 工作台拖拽换位落点索引
    internal static void V274ScrollFxTests()
    {
        Check("v274 thumb normal 4", Math.Abs(ScrollFx.ThumbThickness(false, false) - 4.0) < 0.001, ScrollFx.ThumbThickness(false, false).ToString());
        Check("v274 thumb hover 8", Math.Abs(ScrollFx.ThumbThickness(true, false) - 8.0) < 0.001, ScrollFx.ThumbThickness(true, false).ToString());
        Check("v274 thumb drag 8", Math.Abs(ScrollFx.ThumbThickness(false, true) - 8.0) < 0.001, ScrollFx.ThumbThickness(false, true).ToString());
        Check("v274 inset normal 2", Math.Abs(ScrollFx.TrackInset(false) - 2.0) < 0.001, ScrollFx.TrackInset(false).ToString());
        Check("v274 inset menu 6", Math.Abs(ScrollFx.TrackInset(true) - 6.0) < 0.001, ScrollFx.TrackInset(true).ToString());
        Check("v274 thumb min 32", Math.Abs(ScrollFx.ThumbLength(1000, 100, 10000) - 32.0) < 0.001, ScrollFx.ThumbLength(1000, 100, 10000).ToString());
        Check("v274 thumb proportional", Math.Abs(ScrollFx.ThumbLength(1000, 1000, 10000) - 100.0) < 0.001, ScrollFx.ThumbLength(1000, 1000, 10000).ToString());
        Check("v274 thumb max 40pct", Math.Abs(ScrollFx.ThumbLength(1000, 5000, 10000) - 400.0) < 0.001, ScrollFx.ThumbLength(1000, 5000, 10000).ToString());
        Check("v274 thumb short track", Math.Abs(ScrollFx.ThumbLength(20, 1, 100) - 20.0) < 0.001, ScrollFx.ThumbLength(20, 1, 100).ToString());
        Check("v274 thumb zero track", Math.Abs(ScrollFx.ThumbLength(0, 100, 1000)) < 0.001, ScrollFx.ThumbLength(0, 100, 1000).ToString());
        Check("v274 offset start", Math.Abs(ScrollFx.ThumbOffset(200, 50, 0, 300)) < 0.001, "start");
        Check("v274 offset mid", Math.Abs(ScrollFx.ThumbOffset(200, 50, 150, 300) - 75.0) < 0.001, ScrollFx.ThumbOffset(200, 50, 150, 300).ToString());
        Check("v274 offset clamp", Math.Abs(ScrollFx.ThumbOffset(200, 50, 999, 300) - 150.0) < 0.001, ScrollFx.ThumbOffset(200, 50, 999, 300).ToString());
        Check("v274 fade 0.8s", Math.Abs(ScrollFx.FadeDelayMs - 800.0) < 0.001, ScrollFx.FadeDelayMs.ToString());
        double[] tops = new double[] { 0, 100, 200 };
        double[] hs = new double[] { 80, 80, 80 };
        Check("v274 reorder stay top", WorkbenchPointerController.WbReorderIndex(10, 0, tops, hs, 0) == 0, "0");
        Check("v274 reorder pass one", WorkbenchPointerController.WbReorderIndex(150, 0, tops, hs, 0) == 1, "1");
        Check("v274 reorder to end", WorkbenchPointerController.WbReorderIndex(300, 0, tops, hs, 0) == 2, "2");
        Check("v274 reorder odd stays", WorkbenchPointerController.WbReorderIndex(150, 1, tops, hs, 0) == 1, "1");
        Check("v274 reorder up", WorkbenchPointerController.WbReorderIndex(10, 2, tops, hs, 0) == 0, "0");
        Check("v274 reorder up one", WorkbenchPointerController.WbReorderIndex(90, 2, tops, hs, 0) == 1, "1");
        Check("v274 reorder scroll delta", WorkbenchPointerController.WbReorderIndex(100, 0, tops, hs, 50) == 1, "1");
        Check("v274 reorder invalid src", WorkbenchPointerController.WbReorderIndex(10, 9, tops, hs, 0) == -1, "bad");
        Check("v274 reorder invalid args", WorkbenchPointerController.WbReorderIndex(10, 0, null, hs, 0) == -1, "bad");
    }

    // v310-signature: five signature themes, effect kinds, ambient layer, card skin, icon fx, pill skin
    static void V310ThemeTests()
    {
        string saved = ThemeManager.CurrentId;
        bool savedEnabled = ThemeFxRuntime.Enabled;
        try
        {
            string[] sigs = { "aurora", "blueprint", "film", "forest", "ocean" };
            string[] kinds = { "aurora", "blueprint", "film", "forest", "ocean" };
            string[] classics = { "fluent", "graphite", "paper", "obsidian", "glacier", "sakura" };
            int sigCount = 0, classicCount = 0;
            for (int i = 0; i < ThemeManager.BuiltinSpecs.Count; i++)
            {
                if (ThemeManager.BuiltinSpecs[i].IsSignature) sigCount++; else classicCount++;
            }
            Eq("v310 signature count", 5, sigCount);
            Eq("v310 classic count", 6, classicCount);
            for (int i = 0; i < sigs.Length; i++)
            {
                ThemeSpec t = ThemeManager.Find(sigs[i]);
                Check("v310 signature kind " + sigs[i], t != null && t.IsSignature && t.FxKind == kinds[i], t == null ? "null" : t.FxKind);
                string err = "";
                Check("v310 theme validates " + sigs[i], t != null && ThemeManager.ValidateTheme(t, out err), t == null ? "null" : err);
            }
            for (int i = 0; i < classics.Length; i++)
            {
                ThemeSpec t = ThemeManager.Find(classics[i]);
                Check("v310 classic has no fx " + classics[i], t != null && !t.IsSignature && string.IsNullOrEmpty(t.FxKind), t == null ? "null" : t.FxKind);
            }
            ThemeSpec aur = ThemeManager.Find("aurora");
            Check("v310 aurora radii", aur != null && aur.CardRadius == 16 && aur.FieldRadius == 10 && aur.RowRadius == 10 && aur.PanelRadius == 20, aur == null ? "null" : (aur.CardRadius + "/" + aur.FieldRadius + "/" + aur.RowRadius + "/" + aur.PanelRadius));
            Check("v310 aurora palette", aur != null && aur.Accent == "#5CE1E6" && aur.AccentText == "#8FF4F4" && aur.BgFrom == "#0A1D3E" && aur.BgTo == "#040A16", aur == null ? "null" : (aur.Accent + "/" + aur.AccentText + "/" + aur.BgFrom + "/" + aur.BgTo));
            ThemeSpec bp = ThemeManager.Find("blueprint");
            Check("v310 blueprint radii", bp != null && bp.CardRadius == 6 && bp.FieldRadius == 4 && bp.RowRadius == 4 && bp.PanelRadius == 10, bp == null ? "null" : (bp.CardRadius + "/" + bp.FieldRadius + "/" + bp.RowRadius + "/" + bp.PanelRadius));
            Check("v310 blueprint palette", bp != null && bp.Accent == "#6FDFFF" && bp.AccentText == "#A6EEFF" && bp.BgFrom == "#0A263C" && bp.BgTo == "#04101D", bp == null ? "null" : (bp.Accent + "/" + bp.AccentText + "/" + bp.BgFrom + "/" + bp.BgTo));
            ThemeSpec film = ThemeManager.Find("film");
            Check("v310 film radii", film != null && film.CardRadius == 8 && film.FieldRadius == 6 && film.RowRadius == 6 && film.PanelRadius == 14, film == null ? "null" : (film.CardRadius + "/" + film.FieldRadius + "/" + film.RowRadius + "/" + film.PanelRadius));
            Check("v310 film palette", film != null && film.Accent == "#E6B26B" && film.AccentText == "#F5CC8E" && film.BgFrom == "#2A1D13" && film.BgTo == "#120C08", film == null ? "null" : (film.Accent + "/" + film.AccentText + "/" + film.BgFrom + "/" + film.BgTo));
            ThemeSpec forest = ThemeManager.Find("forest");
            Check("v310 forest radii", forest != null && forest.CardRadius == 14 && forest.FieldRadius == 8 && forest.RowRadius == 8 && forest.PanelRadius == 18, forest == null ? "null" : (forest.CardRadius + "/" + forest.FieldRadius + "/" + forest.RowRadius + "/" + forest.PanelRadius));
            Check("v310 forest palette", forest != null && forest.Accent == "#6FD49A" && forest.AccentText == "#A7E9C5" && forest.BgFrom == "#0F2A1C" && forest.BgTo == "#081811", forest == null ? "null" : (forest.Accent + "/" + forest.AccentText + "/" + forest.BgFrom + "/" + forest.BgTo));
            ThemeSpec ocean = ThemeManager.Find("ocean");
            Check("v310 ocean radii", ocean != null && ocean.CardRadius == 16 && ocean.FieldRadius == 8 && ocean.RowRadius == 8 && ocean.PanelRadius == 18, ocean == null ? "null" : (ocean.CardRadius + "/" + ocean.FieldRadius + "/" + ocean.RowRadius + "/" + ocean.PanelRadius));
            Check("v310 ocean background", ocean != null && ocean.Accent == "#5AD1D6" && ocean.AccentText == "#7FEAF0" && ocean.BgFrom == "#0A2735" && ocean.BgTo == "#04141F", ocean == null ? "null" : (ocean.BgFrom + "/" + ocean.BgTo));

            Check("v310 settings default themeFx", (new Settings()).ThemeFx == 1, (new Settings()).ThemeFx.ToString());

            ThemeService.Init("aurora");
            Check("v310 fx kind aurora", ThemeFxRuntime.Kind == "aurora" && ThemeFxRuntime.IsSignature, ThemeFxRuntime.Kind);
            ThemeFxRuntime.Enabled = false;
            Check("v310 fx off inactive", !ThemeFxRuntime.Active, "off");
            ThemeFxRuntime.Enabled = true;
            Check("v310 fx active respects reduced", ThemeFxRuntime.Active == !Fx.ReducedMotion, "rm=" + Fx.ReducedMotion);

            // ambient layer: non-hit-test layer, visible for signature, collapsed for classic
            Grid layers = new Grid();
            ThemeAmbientLayer.Install(layers);
            Check("v310 ambient install", layers.Children.Count == 1 && layers.Children[0] is FrameworkElement && !((UIElement)layers.Children[0]).IsHitTestVisible, layers.Children.Count.ToString());
            Check("v310 ambient aurora visible", layers.Children.Count == 1 && ((UIElement)layers.Children[0]).Visibility == Visibility.Visible, "");
            ThemeService.Init("graphite");
            ThemeAmbientLayer.Refresh();
            Check("v310 ambient classic hidden", layers.Children.Count == 1 && ((UIElement)layers.Children[0]).Visibility == Visibility.Collapsed, "");

            // card skin: v311 选中/定位都不再给卡片加外框、底板、外光晕或装饰层；效果只留在图标本体
            Border cb = new Border(); Grid cg = new Grid(); cb.Child = cg;
            ThemeSkin.ApplyCard(cb, true, false);
            Check("v311 skin classic no decor", cg.Children.Count == 0 && cb.BorderBrush == null, cg.Children.Count.ToString());
            string[] skinKinds = { "aurora", "blueprint", "film", "forest", "ocean" };
            for (int si = 0; si < skinKinds.Length; si++)
            {
                ThemeService.Init(skinKinds[si]);
                Border sb = new Border(); Grid sg = new Grid(); sb.Child = sg;
                SolidColorBrush sentinel = new SolidColorBrush(Color.FromRgb(1, 2, 3));
                sb.BorderBrush = sentinel;
                sb.Background = Brushes.Transparent;
                ThemeSkin.ApplyCard(sb, true, false);
                Check("v311 skin " + skinKinds[si] + " no outer frame", sg.Children.Count == 0 && ReferenceEquals(sb.BorderBrush, sentinel) && sb.Effect == null, "children=" + sg.Children.Count);
                ThemeSkin.ApplyCard(sb, true, true);
                ThemeSkin.ApplyCard(sb, false, false);
                Check("v311 skin " + skinKinds[si] + " locate/unselect neutral", sg.Children.Count == 0 && ReferenceEquals(sb.BorderBrush, sentinel) && sb.Effect == null, "");
            }

            // pill skin
            Border pill = new Border(); TextBlock ptxt = new TextBlock();
            ThemeService.Init("aurora");
            ThemeSkin.ApplyPill(pill, ptxt);
            Check("v310 pill aurora", pill.Background is LinearGradientBrush && pill.CornerRadius.TopLeft == 10 && pill.BorderThickness.Left == 0 && ptxt.Foreground is SolidColorBrush, "");
            ThemeService.Init("blueprint");
            ThemeSkin.ApplyPill(pill, ptxt);
            SolidColorBrush pbg = pill.Background as SolidColorBrush;
            SolidColorBrush pfg = ptxt.Foreground as SolidColorBrush;
            Check("v310 pill blueprint", pbg != null && pbg.Color == Color.FromRgb(0x0B, 0x21, 0x38) && pill.CornerRadius.TopLeft == 1 && pill.BorderThickness.Left == 1 && pfg != null && pfg.Color == Color.FromRgb(0x63, 0xD6, 0xF7), "");
            ThemeService.Init("film");
            ThemeSkin.ApplyPill(pill, ptxt);
            pbg = pill.Background as SolidColorBrush; pfg = ptxt.Foreground as SolidColorBrush;
            Check("v310 pill film", pbg != null && pbg.Color == Color.FromRgb(0xE0, 0xA4, 0x58) && pill.CornerRadius.TopLeft == 3 && pfg != null && pfg.Color == Color.FromRgb(0x12, 0x0C, 0x08), "");
            ThemeService.Init("graphite");
            ThemeSkin.ApplyPill(pill, ptxt);
            Check("v310 pill classic", ReferenceEquals(pill.Background, UiTheme.Accent) && pill.CornerRadius.TopLeft == Ui.RSm && pill.BorderThickness.Left == 0, "");

            // icon micro fx: adds/removes non-hit-test layer on the icon container Grid
            Grid host = new Grid(); Grid glow = new Grid(); host.Children.Add(glow);
            ThemeService.Init("aurora");
            ThemeIconFx.Apply(glow, true);
            Check("v310 iconfx adds overlay", host.Children.Count == 2 && !((UIElement)host.Children[1]).IsHitTestVisible && ((UIElement)host.Children[1]).Visibility == Visibility.Visible, "children=" + host.Children.Count);
            ThemeIconFx.Apply(glow, false);
            Check("v310 iconfx hides on deselect", host.Children.Count == 2 && ((UIElement)host.Children[1]).Visibility == Visibility.Collapsed, "");
            ThemeService.Init("graphite");
            Grid host2 = new Grid(); Grid glow2 = new Grid(); host2.Children.Add(glow2);
            ThemeIconFx.Apply(glow2, true);
            Check("v310 iconfx classic none", host2.Children.Count == 1, host2.Children.Count.ToString());

            // v313: theme micro-fx rework (icon-aligned blueprint, looping film/aurora/forest loops, ocean rock)
            Grid oh = new Grid { Width = 52, Height = 52 };
            Image oi = new Image { Width = 40, Height = 40, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            oh.Children.Add(oi);
            Grid og = new Grid(); oh.Children.Add(og);
            ThemeService.Init("ocean");
            ThemeIconFx.Apply(og, true);
            Rect orc = ThemeIconFx.IconRectForTest(oh, oi);
            Check("v313 icon rect centered", Math.Abs(orc.X - 6) < 0.01 && Math.Abs(orc.Y - 6) < 0.01 && Math.Abs(orc.Width - 40) < 0.01 && Math.Abs(orc.Height - 40) < 0.01, orc.ToString());
            Check("v313 ocean rock attached active", ThemeIconFx.OceanRockAttached(oi) && ThemeIconFx.OceanRockActive(oi), "");
            Check("v313 ocean layer below glow", oh.Children.Count == 3 && !((UIElement)oh.Children[2]).IsHitTestVisible && ((UIElement)oh.Children[2]).Visibility == Visibility.Visible && Panel.GetZIndex(og) > Panel.GetZIndex((UIElement)oh.Children[2]), "z=" + Panel.GetZIndex(og) + "/" + Panel.GetZIndex((UIElement)oh.Children[2]));
            ThemeIconFx.Apply(og, true);
            Check("v313 ocean repeat apply stays attached", oh.Children.Count == 3 && ThemeIconFx.OceanRockActive(oi), "");
            ThemeIconFx.Apply(og, false);
            Check("v313 ocean deselect upright detach", oh.Children.Count == 3 && ((UIElement)oh.Children[2]).Visibility == Visibility.Collapsed && !ThemeIconFx.OceanRockAttached(oi) && ThemeIconFx.OceanRockUpright(oi), "att=" + ThemeIconFx.OceanRockAttached(oi) + " up=" + ThemeIconFx.OceanRockUpright(oi));
            string[] sigKinds = new string[] { "aurora", "blueprint", "film", "forest", "ocean" };
            foreach (string sk in sigKinds)
            {
                ThemeService.Init(sk);
                Grid kh = new Grid { Width = 52, Height = 52 };
                Image ki = new Image { Width = 40, Height = 40, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                kh.Children.Add(ki);
                Grid kg = new Grid(); kh.Children.Add(kg);
                ThemeIconFx.Apply(kg, true);
                bool vis = kh.Children.Count == 3 && !((UIElement)kh.Children[2]).IsHitTestVisible && ((UIElement)kh.Children[2]).Visibility == Visibility.Visible;
                ThemeIconFx.Apply(kg, true);
                vis = vis && kh.Children.Count == 3 && ((UIElement)kh.Children[2]).Visibility == Visibility.Visible;
                ThemeIconFx.Apply(kg, false);
                bool hid = kh.Children.Count == 3 && ((UIElement)kh.Children[2]).Visibility == Visibility.Collapsed;
                Check("v313 kind apply cycle " + sk, vis && hid, "vis=" + vis + " hid=" + hid);
                if (sk == "ocean") Check("v313 ocean released after cycle", !ThemeIconFx.OceanRockAttached(ki) && ThemeIconFx.OceanRockUpright(ki), "");
            }
            // switching kind while selected must release the old ocean transform
            ThemeService.Init("aurora");
            Grid swHost = new Grid { Width = 52, Height = 52 };
            Image swIcon = new Image { Width = 40, Height = 40, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            swHost.Children.Add(swIcon); Grid swGlow = new Grid(); swHost.Children.Add(swGlow);
            ThemeIconFx.Apply(swGlow, true);
            ThemeService.Init("ocean"); ThemeIconFx.Apply(swGlow, true);
            bool sw1 = ThemeIconFx.OceanRockAttached(swIcon);
            ThemeService.Init("blueprint"); ThemeIconFx.Apply(swGlow, true);
            bool sw2 = ThemeIconFx.OceanRockAttached(swIcon);
            Check("v313 kind switch releases ocean", sw1 && !sw2 && swHost.Children.Count == 3 && ((UIElement)swHost.Children[2]).Visibility == Visibility.Visible, "sw1=" + sw1 + " sw2=" + sw2);
            ThemeIconFx.Apply(swGlow, false);

            // v314: 第二轮用户反馈修复断言（极光横向光幕 / 海雾幅度 / 蓝图真实布局居中+无缝扫描 / live 切换清理）
            ThemeService.Init("aurora");
            Grid ah = new Grid { Width = 52, Height = 52 };
            Image ai = new Image { Width = 40, Height = 40, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            ah.Children.Add(ai);
            Grid ag = new Grid();
            ah.Children.Add(ag);
            ThemeIconFx.Apply(ag, true);
            int ael;
            bool ahor;
            double aop;
            bool aoki = ThemeIconFx.AuroraInfoForTest(ah, out ael, out ahor, out aop);
            Check("v314 aurora horizontal curtains", aoki && ael >= 6 && ahor && aop >= 0.5 && aop <= 0.88, "el=" + ael + " hor=" + ahor + " op=" + aop.ToString("0.00"));
            Check("v314 aurora moved off vertical bars", ael >= 6 && aop < 0.9, "el=" + ael + " op=" + aop.ToString("0.00"));

            ThemeService.Init("ocean");
            Grid oh2 = new Grid { Width = 52, Height = 52 };
            Image oi2 = new Image { Width = 40, Height = 40, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            oh2.Children.Add(oi2);
            Grid og2 = new Grid();
            oh2.Children.Add(og2);
            ThemeIconFx.Apply(og2, true);
            double swing;
            bool oceanDisc;
            int oceanCycle;
            bool oSpec = ThemeIconFx.OceanAnimSpecForTest(out swing, out oceanDisc, out oceanCycle);
            Check("v314 ocean swing amplitude", oSpec && swing >= 4.0 && swing <= 5.2 && !oceanDisc && oceanCycle >= 2800 && ThemeIconFx.OceanRockAttached(oi2) && ThemeIconFx.OceanRockActive(oi2), "swing=" + swing + " cycle=" + oceanCycle + " disc=" + oceanDisc);
            ThemeService.Init("aurora");
            ThemeIconFx.Apply(og2, true);
            Check("v314 ocean kind switch releases swing", !ThemeIconFx.OceanRockAttached(oi2) && ThemeIconFx.OceanRockUpright(oi2) && oh2.Children.Count == 3, "children=" + oh2.Children.Count);

            ThemeService.Init("blueprint");
            Grid bh = new Grid { Width = 52, Height = 52 };
            Image bi = new Image { Width = 40, Height = 40, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            bh.Children.Add(bi);
            Grid bg2 = new Grid();
            bh.Children.Add(bg2);
            bh.Measure(new Size(52, 52));
            bh.Arrange(new Rect(0, 0, 52, 52));
            ThemeIconFx.Apply(bg2, true);
            string bdet;
            bool bcent = ThemeIconFx.BlueprintCenterAlignedForTest(bh, out bdet);
            bool bscan = ThemeIconFx.BlueprintScanSeamlessForTest(bh);
            Check("v314 blueprint frame centered arranged", bcent, bdet);
            Check("v314 blueprint scan seamless loop", bscan, "seamless=" + bscan);
            int[] hostSizes = new int[] { 26, 22, 38 };
            foreach (int hs in hostSizes)
            {
                Grid ch = new Grid { Width = hs, Height = hs };
                Image ci = new Image { Width = hs, Height = hs, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                ch.Children.Add(ci);
                Grid cg2 = new Grid();
                ch.Children.Add(cg2);
                ch.Measure(new Size(hs, hs));
                ch.Arrange(new Rect(0, 0, hs, hs));
                ThemeIconFx.Apply(cg2, true);
                string cdet;
                bool ccent = ThemeIconFx.BlueprintCenterAlignedForTest(ch, out cdet);
                Check("v314 blueprint centered host=" + hs, ccent && ch.Children.Count == 3, cdet);
            }
            bh.Width = 60;
            bh.Height = 60;
            bh.Measure(new Size(60, 60));
            bh.Arrange(new Rect(0, 0, 60, 60));
            string bdet2;
            bool reflowed = ThemeIconFx.ReflowForTest(bh);
            bool bcent2 = ThemeIconFx.BlueprintCenterAlignedForTest(bh, out bdet2);
            Check("v314 blueprint reflow on resize", reflowed && bcent2 && bdet2 != bdet && bdet2.Contains("30.00"), bdet2);

            ThemeService.Init("aurora");
            Grid lh = new Grid { Width = 52, Height = 52 };
            Image li2 = new Image { Width = 40, Height = 40, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            lh.Children.Add(li2);
            Grid lg2 = new Grid();
            lh.Children.Add(lg2);
            ThemeIconFx.Apply(lg2, true);
            string k1 = ThemeIconFx.LayerKindForTest(lh);
            int released = ThemeIconFx.ReleaseAll();
            bool cleared = lh.Children.Count == 2 && ThemeIconFx.LayerKindForTest(lh) == "";
            ThemeService.Init("ocean");
            ThemeIconFx.Apply(lg2, true);
            string k2 = ThemeIconFx.LayerKindForTest(lh);
            bool noStack = lh.Children.Count == 3 && ThemeIconFx.OceanRockAttached(li2) && ThemeIconFx.OceanRockActive(li2);
            ThemeService.Init("blueprint");
            ThemeIconFx.Apply(lg2, true);
            string k3 = ThemeIconFx.LayerKindForTest(lh);
            bool noStack2 = lh.Children.Count == 3 && !ThemeIconFx.OceanRockAttached(li2) && k3 == "blueprint";
            ThemeService.Init("graphite");
            ThemeIconFx.Apply(lg2, true);
            bool classicGone = lh.Children.Count == 2 && ThemeIconFx.LayerKindForTest(lh) == "";
            Check("v314 live release clears layers", released >= 1 && k1 == "aurora" && cleared, "rel=" + released + " k1=" + k1 + " ch=" + lh.Children.Count);
            Check("v314 live reapply no stacking", k2 == "ocean" && noStack && noStack2, "k2=" + k2 + " k3=" + k3 + " ch=" + lh.Children.Count);
            Check("v314 classic clears icon fx layer", classicGone, "ch=" + lh.Children.Count + " kind=" + ThemeIconFx.LayerKindForTest(lh));
            ThemeIconFx.ReleaseAll();
        }
        finally
        {
            ThemeFxRuntime.Enabled = savedEnabled;
            ThemeService.Init(saved);
            ThemeAmbientLayer.Refresh();
        }
    }

}
