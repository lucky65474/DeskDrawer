using System;
using System.Windows.Input;

static partial class PropTest
{
    // Phase 0 起始属性集：Core 纯函数 + KeyMap 往返，跑通「生成 → 断言 → 最小化 → 报告」流水线。
    // Phase 1 起按 bugs.json 逐条扩充（每个修过的 bug 一条性质断言）。
    static void RegisterCoreProps()
    {
        IGen<PropPair<string, string>> two = Pair(Str(8), Str(8));

        Add<PropPair<string, string>>("P-NAT-001", "natural compare antisymmetry", two, delegate(PropPair<string, string> p)
        {
            int ab = Math.Sign(Core.NaturalCompare(p.First, p.Second));
            int ba = Math.Sign(Core.NaturalCompare(p.Second, p.First));
            if (ab != -ba) throw new Exception("cmp(a,b)=" + ab + " cmp(b,a)=" + ba);
        });

        Add<string>("P-NAT-002", "natural compare reflexive 0", Str(8), delegate(string s)
        {
            int r = Core.NaturalCompare(s, s);
            if (r != 0) throw new Exception("cmp(s,s)=" + r);
        });

        IGen<PropPair<PropPair<string, string>, string>> three = Pair(two, Str(6));
        Add<PropPair<PropPair<string, string>, string>>("P-NAT-003", "natural compare transitive", three, delegate(PropPair<PropPair<string, string>, string> t)
        {
            string a = t.First.First, b = t.First.Second, c = t.Second;
            if (Core.NaturalCompare(a, b) <= 0 && Core.NaturalCompare(b, c) <= 0 && Core.NaturalCompare(a, c) > 0)
                throw new Exception("a<=b and b<=c but a>c");
        });

        Add<string>("P-PATH-001", "NormPath idempotent", Str(12), delegate(string s)
        {
            string a = Core.NormPath(s);
            string b = Core.NormPath(a);
            if (!string.Equals(a, b, StringComparison.Ordinal)) throw new Exception("NormPath(NormPath(s)) != NormPath(s)");
        });

        // KeyMap.Format / TryParse 往返：随机 (key, 修饰键) 覆盖 16 种修饰键组合
        Add<PropPair<int, int>>("P-KEY-001", "KeyMap Format->TryParse roundtrip", Pair(Int(0, Keys.Length - 1), Int(0, 15)), delegate(PropPair<int, int> p)
        {
            Key k = Keys[p.First];
            ModifierKeys m = ModifierKeys.None;
            if ((p.Second & 1) != 0) m |= ModifierKeys.Control;
            if ((p.Second & 2) != 0) m |= ModifierKeys.Alt;
            if ((p.Second & 4) != 0) m |= ModifierKeys.Shift;
            if ((p.Second & 8) != 0) m |= ModifierKeys.Windows;
            string text = KeyMap.Format(k, m);
            Key k2;
            ModifierKeys m2;
            if (!KeyMap.TryParse(text, out k2, out m2)) throw new Exception("parse failed: " + text);
            if (k2 != k || m2 != m) throw new Exception(text + " -> " + KeyMap.Format(k2, m2));
        });
    }

    // 可往返的按键样例（OemPipe 在 KeyLabel 里显示成 "\" 会解析回 OemBackslash，不列入）
    static readonly Key[] Keys = new Key[]
    {
        Key.A, Key.B, Key.Z, Key.D0, Key.D9, Key.F1, Key.F2, Key.F12, Key.F24,
        Key.Delete, Key.Enter, Key.Space, Key.Escape,
        Key.OemQuestion, Key.OemMinus, Key.OemPeriod, Key.OemComma,
        Key.OemOpenBrackets, Key.OemCloseBrackets, Key.OemSemicolon, Key.OemTilde, Key.OemBackslash
    };

    // Phase 1 起在这里追加按 bug 目录划分的属性（每阶段一个 partial 方法）
    static void RegisterMoreProps()
    {
        RegisterMorePropsCore();
    }
}
