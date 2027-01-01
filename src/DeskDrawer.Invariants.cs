using System;
using System.Collections.Generic;

/// <summary>
/// v248 质量工程：隐式不变量注册表（L5；v248 登记候选，v250 结案：报告见 drawer\docs\quality\formal\report.json）。
/// 结论字段：candidate（仅登记）/ proven（形式化模型成立）/ counterexample（找到反例）/ unproven（写明原因）。
/// </summary>
static class Invariants
{
    internal sealed class Def
    {
        internal string Id;
        internal string Title;
        internal string Statement;
        internal string Method;
        internal string Status;
        internal string Evidence;
    }

    static readonly Def[] _defs = new Def[]
    {
        new Def { Id = "I-CANVAS", Title = "画布归属唯一",
            Statement = "每个 key 至多属于一个画布；__ungrouped__ 哨兵恒映射到「全部」且永不被自动归类覆盖；手动归入优先于自动归类；内置停用清手动归属；启用内置只归类未分组（无画布归属）且无哨兵项；EnsureBuiltins 幂等补全。",
            Method = "形式化模型（Python 状态机 BFS 穷举，models.py::model_canvas）", Status = "proven",
            Evidence = "report.json I-CANVAS proven（9 checks）：3 key × 4 内置 × 2^4 停用掩码的可达状态 BFS 全量验证归属唯一/哨兵稳定/手动优先/停用清归属/启用归类/EnsureBuiltins 幂等；「全部」DFS 与删画布上提子画布属视图层，由 Phase 1 自检与真鼠标 QA 覆盖。" },
        new Def { Id = "I-SORT", Title = "排序是弱序",
            Statement = "自然序是弱序（自反/反对称/传递）；排序结果是输入的排列（无丢项/无重复）；非 recent 排序文件夹恒在前；recent 排序按时间不设文件夹优先（v83 有意）；同键项不保证稳定（Compare 返回 0，List.Sort 不稳定且无 Path 兜底）。",
            Method = "属性测试（P-NAT-*）+ 形式化模型（比较器公理/排列/文件夹先后，models.py::model_sort）", Status = "counterexample",
            Evidence = "report.json I-SORT counterexample：①kind=recent 时 file(t=10) 对 dir(t=20) 返回 -1，文件排在文件夹前（陈述已限定非 recent）；②两个不同项 name/time/size 相同则 Compare==0，SortSpec.List 用 List<T>.Sort（introspective sort，非稳定）无 Path 兜底，同键稳定不成立。" },
        new Def { Id = "I-UNDO", Title = "撤销栈 LIFO 与往返",
            Statement = "撤销栈 LIFO；撤销后路径集合与初始一致（按记录类型）；undo.json 编解码恒等（kind 非空）；上限 100 行；内存 20 条（代码检查）。",
            Method = "形式化模型（编解码/栈/路径集，models.py::model_undo）", Status = "proven",
            Evidence = "report.json I-UNDO proven（6 checks）；内存 20 条栈上限由 reader 检查（撤销弹栈与 UndoStore 100 行分离）。" },
        new Def { Id = "I-CONFLICT", Title = "冲突策略不越权覆盖",
            Statement = "rename/replace/skip/cancel 策略不覆盖非目标文件；自包含守卫（dst 在 src 内）恒拒绝；失败/取消的复制不留下半成品；replace 遇目录拒绝。",
            Method = "形式化模型（路径/策略/守卫/复制失败，models.py::model_conflict）", Status = "proven",
            Evidence = "report.json I-CONFLICT proven（4 checks：skip/cancel/replace/rename × 文件与目录 × 组内/原地/组外目标）；复制失败清理按 C# 代码检查 CopyFileJob/CopyDirJob 判定。" },
        new Def { Id = "I-SETTING", Title = "设置编解码往返",
            Statement = "settings.ini 单行去空白值的 Save→Load 往返相等；含换行或首尾空白的脏值会被 Trim/截断（不保证往返）；非法枚举/越界数值回退默认或夹紧（ViewForTab 0..3、HoverScale 0..2、DrawerWidth 460/520/600）；B64/UnB64 往返。",
            Method = "形式化模型（ini 编解码 + B64 + 规范化，models.py::model_setting）", Status = "counterexample",
            Evidence = "report.json I-SETTING counterexample：shelf 值取 ' a' 读回 'a'、含换行值会拆行（该文件键值在设计上均为单行无首尾空白，陈述已限定）；B64、SortCodec 往返、ViewForTab 0..3 等检查通过。" },
        new Def { Id = "I-KEYMAP", Title = "快捷键往返与冲突",
            Statement = "对 9 个绑定 id：Parse→Format 与 Format→Parse 往返一致（OemPipe 以「OemPipe」令牌往返，OemBackslash 以反斜杠令牌往返）；Conflicts 按 keyOf 规范化后的默认/覆盖值比较、对有效绑定对称；默认绑定互不冲突；Global 禁 Alt+F4 与 Ctrl+Alt+Delete。",
            Method = "属性测试（P-KEY-*）+ 形式化模型（往返/对称/默认互异，models.py::model_keymap）", Status = "proven",
            Evidence = "report.json I-KEYMAP proven（9 checks）；v250 修 KeyMap.KeyLabel(OemPipe)：修前返回反斜杠令牌与 OemBackslash 碰撞，Format(OemPipe,None) 解析回 OemBackslash；改返「OemPipe」后往返成立。" },
        new Def { Id = "I-SELECT", Title = "选择状态机",
            Statement = "切 tab 不清选择（v23 跨页保留为设计行为）；剪切态在提交/清除后归零；框选阈值 ≥30% 入、已在选区时 ≥15% 留（滞回单调）。",
            Method = "形式化模型（滞回/归零/SetTab 源码扫描，models.py::model_select）", Status = "counterexample",
            Evidence = "report.json I-SELECT counterexample：TabDataController.SetTab 不调用 ClearSelection（v23 _known 注册表 + sel prune 跨页保留）；滞回阈值与剪切归零检查通过。" },
        new Def { Id = "I-FILTER", Title = "筛选与搜索",
            Statement = "「全部」是全集（含 null/Virtual）；四类型（文档/图片/视频/压缩包）按扩展名互斥；文件夹=目录；null/Virtual 仅通过「全部」；未知扩展只通过「全部」；标签筛选与类型筛选为 AND（忽略大小写）；搜索含大小写不敏感与拼音首字母匹配。",
            Method = "形式化模型（谓词真值表/排列，models.py::model_filter）", Status = "proven",
            Evidence = "report.json I-FILTER proven（10 checks）；语义扩展为原名匹配子集由 C# 代码检查（HitSemantic 仅命中组内词再比 it.Name）。" },
        new Def { Id = "I-TAG", Title = "标签持久化与迁移",
            Statement = "tags.txt 行往返一致（Name 经 CleanName 把制表/回车/换行替换为空格）；改名/移动迁移后无孤儿项；base64url 编码单射可逆；CleanName 幂等且不含控制符。",
            Method = "形式化模型（行编解码/迁移穷举/base64url，models.py::model_tag）", Status = "proven",
            Evidence = "report.json I-TAG proven（5 checks）；v250 修 Tags.Set：Name 经 CleanName 清洗（修前含制表/换行的 Name 写入 tags.txt 会截断名字或拆行）。" },
        new Def { Id = "I-THEME", Title = "主题包约束",
            Statement = "主题对比度门禁：15 组前景×背景、选中/悬停/强调/淡底、正文≥12/次文≥7/弱文≥4.5/强调淡底≥4.5；深色 scrim α≥0.45、浅色 scrim α≥0.28；extends 继承无环且深度≤12。",
            Method = "形式化模型（WCAG 对比度公式/阈值/继承图，models.py::model_theme）", Status = "counterexample",
            Evidence = "report.json I-THEME counterexample：浅色主题 minScrim=0.28，scrim=#50xxxxxx（α=80/255≈0.314）能过 ValidateTheme 却 <0.45；深色下界 0.45 成立；对比度公式与 extends 无环检查通过，陈述按实测下界修正。" },
        new Def { Id = "I-SHELL", Title = "壳层交互不变量",
            Statement = "Interacting 为真期间不自动收起；拉手 PollClickEdge：在右缘感应带内按下沿即触发一次、按住不重复、松开复位；几何常量满足薄↔悬停阈值（Thin<Open<Hot<Leave）。全屏隐藏/恢复与 WPF 消息循环不可纯模型化（OS 层）。",
            Method = "穷举/状态机（布尔门控 + 按压轨迹全枚举，models.py::model_shell）；OS 层 unproven", Status = "unproven",
            Evidence = "report.json I-SHELL unproven（5 checks 通过）：Interacting 门控真值表、PollClickEdge 按压轨迹全枚举、几何常量；全屏隐藏/恢复依赖 GetForegroundWindow/SHQueryUserNotificationState 未证明，见 notes。" },
        new Def { Id = "I-PACK", Title = "折叠键集合往返",
            Statement = "WorkbenchContentController.PackCollapsed/UnpackCollapsed：Unpack(Pack(xs)) 等于去空键、保序、OrdinalIgnoreCase 去重后的 xs；Pack(Unpack(Pack(xs))) 稳定。",
            Method = "形式化模型（键池 8 串长度≤3 全排列 585 例穷举，models.py::model_pack）", Status = "proven",
            Evidence = "report.json I-PACK proven（1 check，585 cases）；PropertySpecs P-PACK-001 随机覆盖。" },
        new Def { Id = "I-HOVER", Title = "列表行悬停度量与缓动",
            Statement = "RowWidthOf/RowHeightOf/RowFont*/RowIcon*/RowThumb*/RowIconCol/RowSizeCol/RowTimeCol 在 0/1/2 三档等于约定常量；Row*At 对进度线性插值、p 越界夹紧到 [0,1]；EaseOut/EaseInOut 把 [0,1] 映入 [0,1]、单调、端点 0/1。",
            Method = "形式化模型（端点/线性/夹紧/单调，models.py::model_hover）", Status = "proven",
            Evidence = "report.json I-HOVER proven（v1.0.1：3 档 × 2 行型 × 26 个夹紧进度点 + 201 点 EaseOutBack 槽位有界性；PropertySpecs P-HOVER-001 随机采样）。" },
        new Def { Id = "I-DROP", Title = "拖放效果协商",
            Statement = "PickDropEffectCore：Ctrl 且允许 Copy→Copy；否则 Move 可用→Move，否则 Copy 可用→Copy，都不可用→Copy；返回值恒为 Copy 或 Move；WantMoveCore：Ctrl→false，否则 Move 可用才 true（与 Ctrl 互斥）。",
            Method = "形式化模型（真值表，models.py::model_drop）", Status = "proven",
            Evidence = "report.json I-DROP proven（1 check：ctrl×8 种 AllowedEffects 全枚举）；PropertySpecs P-DROP-001/002。" },
        new Def { Id = "I-CLASS", Title = "分类规则闭包",
            Statement = "TryNameClass/FallbackClassOf/ClassifyName 返回类名恒为空或 ClassModel.EditableClasses 成员；名称关键词顺序=EditableClasses 顺序；证书/测评报告/游戏模组受扩展名门控；未知扩展返回空。",
            Method = "形式化模型（名称样例×关键词覆盖枚举，models.py::model_class）", Status = "proven",
            Evidence = "report.json I-CLASS proven（3 checks）；PropertySpecs P-CLASS-001。" }
    };

    internal static IList<Def> All { get { return _defs; } }

    internal static Def Get(string id)
    {
        for (int i = 0; i < _defs.Length; i++)
            if (string.Equals(_defs[i].Id, id, StringComparison.Ordinal)) return _defs[i];
        return null;
    }

    internal static bool Validate(out string error)
    {
        error = null;
        HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < _defs.Length; i++)
        {
            Def d = _defs[i];
            if (d == null || string.IsNullOrEmpty(d.Id)) { error = "def[" + i + "] missing id"; return false; }
            if (!seen.Add(d.Id)) { error = "duplicate id " + d.Id; return false; }
            if (string.IsNullOrEmpty(d.Title) || string.IsNullOrEmpty(d.Statement) || string.IsNullOrEmpty(d.Method)) { error = d.Id + " missing fields"; return false; }
            if (d.Status != "candidate" && d.Status != "proven" && d.Status != "counterexample" && d.Status != "unproven") { error = d.Id + " bad status " + d.Status; return false; }
        }
        return true;
    }

    // ── 可执行检查（属性测试 / 自检复用）──────────────────────────────
    /// <summary>I-SORT 的基础检查：自然序在给定三点上满足反对称与传递。</summary>
    internal static bool NaturalCompareWeakOrder(string a, string b, string c)
    {
        int ab = Math.Sign(Core.NaturalCompare(a, b));
        int ba = Math.Sign(Core.NaturalCompare(b, a));
        if (ab != -ba) return false;
        if (Math.Sign(Core.NaturalCompare(a, a)) != 0) return false;
        if (ab <= 0 && Core.NaturalCompare(b, c) <= 0 && Core.NaturalCompare(a, c) > 0) return false;
        return true;
    }

    internal static bool NormPathIdempotent(string s)
    {
        string a = Core.NormPath(s);
        string b = Core.NormPath(a);
        return string.Equals(a, b, StringComparison.Ordinal);
    }
}
