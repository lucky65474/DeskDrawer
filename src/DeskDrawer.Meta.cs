using System;
using System.Collections.Generic;
using System.IO;

/// <summary>v67: 目录项数缓存（按目录自身的 LastWriteTime 校验），避免每次重建都重新枚举。</summary>
static class Meta
{
    struct C
    {
        public long Tick;
        public int Count;
    }

    static readonly Dictionary<string, C> _dir = new Dictionary<string, C>(StringComparer.OrdinalIgnoreCase);
    static readonly object _lock = new object();
    static readonly bool _noCache = string.Equals(Environment.GetEnvironmentVariable("DESKDRAWER_NOCACHE"), "1", StringComparison.Ordinal);

    public static int DirCount(string path, DateTime knownMtime)
    {
        if (string.IsNullOrEmpty(path)) return 0;
        if (_noCache)
        {
            try { return Directory.GetFileSystemEntries(path).Length; }
            catch { return 0; }
        }
        long tick = 0;
        try { if (knownMtime != DateTime.MinValue) tick = knownMtime.ToUniversalTime().Ticks; } catch { tick = 0; }
        if (tick != 0)
        {
            lock (_lock)
            {
                C c;
                if (_dir.TryGetValue(path, out c) && c.Tick == tick) return c.Count;
            }
        }
        int n;
        try { n = Directory.GetFileSystemEntries(path).Length; }
        catch { return 0; }
        if (tick == 0)
        {
            try { tick = Directory.GetLastWriteTimeUtc(path).Ticks; } catch { tick = 0; }
        }
        lock (_lock)
        {
            if (_dir.Count > 4000) _dir.Clear();
            C c2;
            c2.Tick = tick;
            c2.Count = n;
            _dir[path] = c2;
        }
        return n;
    }

    public static void Forget(string path)
    {
        if (string.IsNullOrEmpty(path)) return;
        lock (_lock) { _dir.Remove(path); }
    }
}
