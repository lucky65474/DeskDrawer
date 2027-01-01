using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

/// <summary>
/// v248 质量工程：零第三方依赖的属性测试内核（L5；只被 SelfTest / --proptest 调用）。
/// - 确定性：每个属性种子 = baseSeed ^ StableHash64(id)，同一种子必重现；
/// - 生成器：Int / Bool / Str / List / Pair，每个生成器都能 Show 并给 Shrink 候选；
/// - 失败最小化：贪心 shrink（步数上限 400），报告 seed/iter/input/err/shrink；
/// - --selftest 内每属性 SelfIters 轮（计入报告）；--proptest [iters] [seedHex] 长跑写 proptest.txt，退出码 = 失败属性数。
/// </summary>
static partial class PropTest
{
    internal const ulong BaseSeedDefault = 0x5EEDD5EA5EED2026UL;
    internal const int SelfIters = 50;
    internal const int CliItersDefault = 1000;
    internal const int MaxShrinkSteps = 400;

    internal sealed class PropDef
    {
        internal string Id;
        internal string Title;
        internal Action<int, ulong, Action<string, bool, string>> Run;
    }

    internal sealed class Outcome
    {
        internal bool Ok;
        internal int Iter;
        internal ulong Seed;
        internal string Input;
        internal string Error;
        internal int ShrinkSteps;
    }

    static readonly List<PropDef> _defs = new List<PropDef>();
    static readonly HashSet<string> _ids = new HashSet<string>(StringComparer.Ordinal);
    static bool _registered;

    // ── 确定性随机源（SplitMix64）────────────────────────────────────
    internal sealed class Rng
    {
        ulong _s;
        internal Rng(ulong seed) { _s = seed == 0UL ? 0x9E3779B97F4A7C15UL : seed; }
        internal ulong NextU64()
        {
            ulong z = (_s += 0x9E3779B97F4A7C15UL);
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
        internal int NextInt(int maxExclusive)
        {
            if (maxExclusive <= 1) return 0;
            return (int)(NextU64() % (ulong)maxExclusive);
        }
        // 闭区间 [lo, hi]
        internal int Range(int lo, int hi)
        {
            if (hi <= lo) return lo;
            long span = (long)hi - (long)lo + 1L;
            return (int)(lo + (long)(NextU64() % (ulong)span));
        }
        internal bool Bool() { return (NextU64() & 1UL) != 0UL; }
    }

    // ── 生成器 ────────────────────────────────────────────────────────
    internal interface IGen<T>
    {
        T Next(Rng r);
        string Show(T v);
        IEnumerable<T> Shrink(T v);
    }

    internal struct PropPair<A, B>
    {
        internal A First;
        internal B Second;
    }

    internal static readonly char[] StrAlphabet = "ab cX091_-.报告测试目录文件é".ToCharArray();

    sealed class IntGen : IGen<int>
    {
        readonly int _lo, _hi;
        internal IntGen(int lo, int hi) { if (hi < lo) { int t = lo; lo = hi; hi = t; } _lo = lo; _hi = hi; }
        public int Next(Rng r) { return r.Range(_lo, _hi); }
        public string Show(int v) { return v.ToString(CultureInfo.InvariantCulture); }
        public IEnumerable<int> Shrink(int v)
        {
            if (v <= _lo) yield break;
            int x = v;
            while (x > _lo)
            {
                x = _lo + (x - _lo) / 2;
                if (x == v) break;
                yield return x;
                if (x == _lo) break;
            }
            if (v - 1 > _lo) yield return v - 1;
        }
    }

    sealed class BoolGen : IGen<bool>
    {
        public bool Next(Rng r) { return r.Bool(); }
        public string Show(bool v) { return v ? "true" : "false"; }
        public IEnumerable<bool> Shrink(bool v)
        {
            if (v) yield return false;
            else yield break;
        }
    }

    sealed class StringGen : IGen<string>
    {
        readonly int _maxLen;
        internal StringGen(int maxLen) { _maxLen = maxLen < 0 ? 0 : maxLen; }
        public string Next(Rng r)
        {
            int len = r.NextInt(_maxLen + 1);
            char[] buf = new char[len];
            for (int i = 0; i < len; i++) buf[i] = StrAlphabet[r.NextInt(StrAlphabet.Length)];
            return new string(buf);
        }
        public string Show(string v)
        {
            if (v == null) return "null";
            return "\"" + v.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        }
        public IEnumerable<string> Shrink(string v)
        {
            if (v == null || v.Length == 0) yield break;
            yield return "";
            int half = v.Length / 2;
            if (half > 0)
            {
                yield return v.Substring(0, half);
                yield return v.Substring(half);
            }
            int lim = Math.Min(v.Length, 12);
            for (int i = 0; i < lim; i++) yield return v.Remove(i, 1);
        }
    }

    sealed class ListGen<T> : IGen<List<T>>
    {
        readonly IGen<T> _elem;
        readonly int _maxCount;
        internal ListGen(IGen<T> elem, int maxCount) { _elem = elem; _maxCount = maxCount < 0 ? 0 : maxCount; }
        public List<T> Next(Rng r)
        {
            int n = r.NextInt(_maxCount + 1);
            List<T> list = new List<T>(n);
            for (int i = 0; i < n; i++) list.Add(_elem.Next(r));
            return list;
        }
        public string Show(List<T> v)
        {
            if (v == null) return "null";
            StringBuilder sb = new StringBuilder("[");
            for (int i = 0; i < v.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(_elem.Show(v[i]));
            }
            sb.Append("]");
            return sb.ToString();
        }
        public IEnumerable<List<T>> Shrink(List<T> v)
        {
            if (v == null || v.Count == 0) yield break;
            yield return new List<T>();
            int half = v.Count / 2;
            if (half > 0)
            {
                yield return new List<T>(v.GetRange(0, half));
                yield return new List<T>(v.GetRange(half, v.Count - half));
            }
            int lim = Math.Min(v.Count, 10);
            for (int i = 0; i < lim; i++)
            {
                List<T> c = new List<T>(v);
                c.RemoveAt(i);
                yield return c;
            }
            int elim = Math.Min(v.Count, 6);
            for (int i = 0; i < elim; i++)
            {
                if (v[i] == null) continue;
                foreach (T s in _elem.Shrink(v[i]))
                {
                    List<T> c = new List<T>(v);
                    c[i] = s;
                    yield return c;
                }
            }
        }
    }

    sealed class PairGen<A, B> : IGen<PropPair<A, B>>
    {
        readonly IGen<A> _a;
        readonly IGen<B> _b;
        internal PairGen(IGen<A> a, IGen<B> b) { _a = a; _b = b; }
        public PropPair<A, B> Next(Rng r)
        {
            PropPair<A, B> p = new PropPair<A, B>();
            p.First = _a.Next(r);
            p.Second = _b.Next(r);
            return p;
        }
        public string Show(PropPair<A, B> v)
        {
            return "(" + _a.Show(v.First) + ", " + _b.Show(v.Second) + ")";
        }
        public IEnumerable<PropPair<A, B>> Shrink(PropPair<A, B> v)
        {
            foreach (A a2 in _a.Shrink(v.First))
            {
                PropPair<A, B> p = new PropPair<A, B>();
                p.First = a2; p.Second = v.Second;
                yield return p;
            }
            foreach (B b2 in _b.Shrink(v.Second))
            {
                PropPair<A, B> p = new PropPair<A, B>();
                p.First = v.First; p.Second = b2;
                yield return p;
            }
        }
    }

    // ── 生成器工厂 ────────────────────────────────────────────────────
    internal static IGen<int> Int(int lo, int hi) { return new IntGen(lo, hi); }
    internal static IGen<bool> Bool() { return new BoolGen(); }
    internal static IGen<string> Str(int maxLen) { return new StringGen(maxLen); }
    internal static IGen<List<T>> List<T>(IGen<T> elem, int maxCount) { return new ListGen<T>(elem, maxCount); }
    internal static IGen<PropPair<A, B>> Pair<A, B>(IGen<A> a, IGen<B> b) { return new PairGen<A, B>(a, b); }

    // ── 注册与运行 ────────────────────────────────────────────────────
    internal static int Count { get { return _defs.Count; } }

    internal static bool Has(string id) { return id != null && _ids.Contains(id); }

    internal static void Add<T>(string id, string title, IGen<T> gen, Action<T> body)
    {
        if (string.IsNullOrEmpty(id)) throw new ArgumentException("property id required");
        if (gen == null) throw new ArgumentNullException("gen");
        if (body == null) throw new ArgumentNullException("body");
        if (!_ids.Add(id)) throw new InvalidOperationException("duplicate property id " + id);
        PropDef def = new PropDef();
        def.Id = id;
        def.Title = title;
        def.Run = delegate(int iters, ulong baseSeed, Action<string, bool, string> report)
        {
            ulong seed = baseSeed ^ StableHash64(id);
            Outcome o = Probe<T>(gen, body, iters, seed);
            string name = "prop " + id + " " + title;
            if (o.Ok)
            {
                report(name, true, "iters=" + iters + " seed=" + Hex(seed));
            }
            else
            {
                string detail = "seed=" + Hex(seed) + " iter=" + o.Iter + " input=" + o.Input + " err=" + o.Error + " shrink=" + o.ShrinkSteps;
                report(name, false, detail);
                try { Log.Write("prop fail " + id + " " + detail); } catch (Exception) { }
            }
        };
        _defs.Add(def);
    }

    /// <summary>单属性探针（供属性运行与内核自检共用）：返回第一处失败的最小化反例。</summary>
    internal static Outcome Probe<T>(IGen<T> gen, Action<T> body, int iters, ulong seed)
    {
        Outcome ok = new Outcome();
        ok.Ok = true; ok.Iter = iters; ok.Seed = seed;
        if (iters < 1) iters = 1;
        Rng r = new Rng(seed);
        for (int i = 0; i < iters; i++)
        {
            T x;
            try { x = gen.Next(r); }
            catch (Exception ex)
            {
                Outcome g = new Outcome();
                g.Ok = false; g.Iter = i; g.Seed = seed; g.Input = "<generator>"; g.Error = OneLine(ex);
                return g;
            }
            bool failed = false;
            string err = null;
            try { body(x); }
            catch (Exception ex) { failed = true; err = OneLine(ex); }
            if (!failed) continue;

            T best = x;
            string bestErr = err;
            int steps = 0;
            bool improved = true;
            while (improved && steps < MaxShrinkSteps)
            {
                improved = false;
                IEnumerable<T> cands;
                try { cands = gen.Shrink(best); }
                catch (Exception) { break; }
                if (cands == null) break;
                IEnumerator<T> en = null;
                try { en = cands.GetEnumerator(); }
                catch (Exception) { break; }
                while (en != null)
                {
                    bool moved = false;
                    try { moved = en.MoveNext(); }
                    catch (Exception) { break; }
                    if (!moved) break;
                    if (steps >= MaxShrinkSteps) break;
                    T cand = en.Current;
                    steps++;
                    bool cf = false;
                    string ce = null;
                    try { body(cand); }
                    catch (Exception ex2) { cf = true; ce = OneLine(ex2); }
                    if (cf) { best = cand; bestErr = ce; improved = true; break; }
                }
                if (en != null)
                {
                    try { en.Dispose(); } catch (Exception) { }
                }
            }
            Outcome bad = new Outcome();
            bad.Ok = false; bad.Iter = i; bad.Seed = seed;
            bad.Input = SafeShow(gen, best);
            bad.Error = bestErr;
            bad.ShrinkSteps = steps;
            return bad;
        }
        return ok;
    }

    internal static int RunAll(int iters, ulong baseSeed, Action<string, bool, string> report)
    {
        if (iters < 1) iters = 1;
        int fails = 0;
        Action<string, bool, string> sink = delegate(string name, bool ok, string detail)
        {
            if (!ok) fails++;
            if (report != null) report(name, ok, detail);
        };
        for (int i = 0; i < _defs.Count; i++)
        {
            PropDef d = _defs[i];
            try { d.Run(iters, baseSeed, sink); }
            catch (Exception ex)
            {
                sink("prop " + d.Id + " " + d.Title, false, "runner exception " + ex.GetType().Name + ": " + OneLine(ex));
            }
        }
        return fails;
    }

    internal static void RegisterAll()
    {
        if (_registered) return;
        _registered = true;
        RegisterCoreProps();
        RegisterMoreProps();
    }

    internal static ulong BaseSeedFromEnv()
    {
        string s = null;
        try { s = Environment.GetEnvironmentVariable("DD_PROP_SEED"); } catch (Exception) { }
        if (!string.IsNullOrEmpty(s))
        {
            string t = s.Trim();
            ulong v;
            try
            {
                if (t.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                {
                    if (ulong.TryParse(t.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v) && v != 0UL) return v;
                }
                else if (ulong.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) && v != 0UL) return v;
            }
            catch (Exception) { }
        }
        return BaseSeedDefault;
    }

    // ── --proptest 命令行 ─────────────────────────────────────────────
    internal static int RunCli(string[] args)
    {
        int iters = CliItersDefault;
        ulong baseSeed = BaseSeedFromEnv();
        try
        {
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (string.Equals(a, "--proptest", StringComparison.OrdinalIgnoreCase)) continue;
                if (a.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                {
                    ulong v;
                    if (ulong.TryParse(a.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v) && v != 0UL) baseSeed = v;
                    continue;
                }
                int n;
                if (int.TryParse(a, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) && n > 0) iters = n;
            }
        }
        catch (Exception) { }

        RegisterAll();
        List<string> lines = new List<string>();
        lines.Add("proptest build=" + Core.BuildTag + " iters=" + iters + " baseSeed=" + Hex(baseSeed) + " props=" + _defs.Count);
        int fails = 0;
        Action<string, bool, string> sink = delegate(string name, bool ok, string detail)
        {
            if (!ok) fails++;
            lines.Add((ok ? "[ok]   " : "[FAIL] ") + name + "  " + (detail ?? ""));
        };
        for (int i = 0; i < _defs.Count; i++)
        {
            PropDef d = _defs[i];
            try { d.Run(iters, baseSeed, sink); }
            catch (Exception ex)
            {
                sink("prop " + d.Id + " " + d.Title, false, "runner exception " + ex.GetType().Name + ": " + OneLine(ex));
            }
        }
        lines.Add((fails == 0 ? "RESULT PASS " : "RESULT FAIL ") + _defs.Count + " properties, " + fails + " failed");

        string outPath = null;
        try { outPath = Environment.GetEnvironmentVariable("DD_PROP_OUT"); } catch (Exception) { }
        if (string.IsNullOrEmpty(outPath))
        {
            string dir = null;
            try { dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DeskDrawer"); } catch (Exception) { }
            if (!string.IsNullOrEmpty(dir)) outPath = Path.Combine(dir, "proptest.txt");
        }
        try { File.WriteAllText(outPath, string.Join(Environment.NewLine, lines.ToArray()) + Environment.NewLine, new UTF8Encoding(false)); }
        catch (Exception)
        {
            try
            {
                string exeDir = Path.GetDirectoryName(typeof(PropTest).Assembly.Location);
                if (!string.IsNullOrEmpty(exeDir)) File.WriteAllText(Path.Combine(exeDir, "proptest.txt"), string.Join(Environment.NewLine, lines.ToArray()) + Environment.NewLine, new UTF8Encoding(false));
            }
            catch (Exception) { }
        }
        try { Log.Write("proptest done " + (fails == 0 ? "PASS" : "FAIL") + " props=" + _defs.Count + " fails=" + fails + " iters=" + iters); } catch (Exception) { }
        return fails;
    }

    // ── 小工具 ────────────────────────────────────────────────────────
    internal static string Hex(ulong v) { return "0x" + v.ToString("x16", CultureInfo.InvariantCulture); }

    internal static ulong StableHash64(string s)
    {
        ulong h = 1469598103934665603UL;
        if (s == null) return h;
        for (int i = 0; i < s.Length; i++)
        {
            h ^= (ulong)s[i];
            h *= 1099511628211UL;
        }
        return h;
    }

    static string SafeShow<T>(IGen<T> gen, T v)
    {
        try { return OneLine(gen.Show(v)); }
        catch (Exception) { return "<show-failed>"; }
    }

    internal static string OneLine(string s)
    {
        if (s == null) return "";
        string t = s.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ");
        if (t.Length > 240) t = t.Substring(0, 240) + "...";
        return t;
    }

    internal static string OneLine(Exception ex)
    {
        if (ex == null) return "";
        return OneLine(ex.GetType().Name + ": " + ex.Message);
    }
}
