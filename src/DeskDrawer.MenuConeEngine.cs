// DeskDrawer v107 predictive-cone menu guard - pure geometry + state machine (no WPF, no input hooks).
// Coordinates are DIP in an arbitrary virtual screen space; the WPF adapter converts physical screen
// pixels (PointToScreen / Cursor.Position) to DIP by dividing by VisualTreeHelper.GetDpi(root).DpiScaleX.
// .NET 4.0 / C# 5 compatible (no tuples, no ?. , no pattern matching).
using System;
using System.Collections.Generic;

public struct ConePoint
{
    public double X, Y;
    public ConePoint(double x, double y) { X = x; Y = y; }
    public static double Dist(ConePoint a, ConePoint b) { double dx = a.X - b.X, dy = a.Y - b.Y; return Math.Sqrt(dx * dx + dy * dy); }
    public override string ToString() { return "(" + X.ToString("0.0") + "," + Y.ToString("0.0") + ")"; }
}

public struct ConeRect
{
    public double Left, Top, Right, Bottom;
    public ConeRect(double left, double top, double right, double bottom) { Left = left; Top = top; Right = right; Bottom = bottom; }
    public double Width { get { return Right - Left; } }
    public double Height { get { return Bottom - Top; } }
    public ConePoint Center { get { return new ConePoint((Left + Right) * 0.5, (Top + Bottom) * 0.5); } }
    public ConeRect Inflate(double d) { return new ConeRect(Left - d, Top - d, Right + d, Bottom + d); }
    public bool Contains(ConePoint p) { return p.X >= Left && p.X <= Right && p.Y >= Top && p.Y <= Bottom; }
    public ConePoint Clamp(ConePoint p)
    {
        return new ConePoint(Math.Max(Left, Math.Min(Right, p.X)), Math.Max(Top, Math.Min(Bottom, p.Y)));
    }
    public override string ToString() { return "[" + Left.ToString("0.0") + "," + Top.ToString("0.0") + " - " + Right.ToString("0.0") + "," + Bottom.ToString("0.0") + "]"; }
}

/// <summary>Tunable thresholds. All speeds are DIP/ms (1 DIP/ms = 1000 DIP/s).</summary>
public sealed class ConeConfig
{
    public double HistoryMs = 130.0;          // velocity window (5-8 samples at 60-120 Hz)
    public double MinSpeed = 0.08;            // below this, heading is treated as "slow/ambiguous" (80 DIP/s)
    public double IdleSpeed = 0.03;           // below this a sample does not count as motion (30 DIP/s)
    public double IdleMs = 40.0;              // must be that long without motion to call it stationary
    public double HalfAngleDeg = 30.0;        // angular cone half angle
    public double Pad = 10.0;                 // inflate popup rect: covers the 6 DIP visual gap + slop
    public double DwellMs = 260.0;            // stationary on a sibling inside the cone -> allow switch
    public double CooldownOpenMs = 120.0;     // ignore hover-switch requests right after a submenu opens
    public double CooldownSwitchMs = 140.0;   // ... right after a switch (anti ping-pong)
    public double RetryMs = 50.0;             // re-check a deferred candidate at most this often
    public double KeyboardCooldownMs = 400.0; // hover-ignore window after any arrow/enter key
    public double KeyboardMoveMin = 3.0;      // moving the mouse this far since key nav gives control back to mouse
}

public struct ConeMotion
{
    public double Vx, Vy, Speed;
    public bool IsZero { get { return Speed < 1e-9; } }
}

public enum ConeDecision
{
    Allow,   // normal hover switch may proceed
    Defer,   // pointer is heading for the open submenu (or just opened): try again later
    Deny     // no switch at all (already open, or keyboard mode owns the menu)
}

public static class ConeGeometry
{
    const double Eps = 1e-7;


    /// <summary>Point p -> nearest point of the inflated popup rect. Zero vector if p is inside.</summary>
    public static ConePoint TowardRect(ConeRect popup, ConePoint p, double pad)
    {
        ConeRect r = popup.Inflate(pad);
        ConePoint n = r.Clamp(p);
        return new ConePoint(n.X - p.X, n.Y - p.Y);
    }

    public static double DotTowardRect(ConePoint p, ConeMotion m, ConeRect popup, double pad)
    {
        ConePoint t = TowardRect(popup, p, pad);
        return t.X * m.Vx + t.Y * m.Vy;
    }

    /// <summary>Velocity vector lies within halfDeg of the direction from p to the inflated popup rect and closes the distance.</summary>
    public static bool InAngleCone(ConePoint p, ConeMotion m, ConeRect popup, double halfAngleDeg, double pad)
    {
        if (m.Speed < 1e-9) return false;
        ConePoint t = TowardRect(popup, p, pad);
        double d = Math.Sqrt(t.X * t.X + t.Y * t.Y);
        if (d < 0.5) return true; // already inside the (padded) popup
        double dot = t.X * m.Vx + t.Y * m.Vy;
        if (dot <= 0) return false; // moving away / perpendicular
        double cos = dot / (d * m.Speed);
        if (cos < -1.0) cos = -1.0; if (cos > 1.0) cos = 1.0;
        return cos >= Math.Cos(halfAngleDeg * Math.PI / 180.0) - 1e-9;
    }

    /// <summary>Two corners of the inflated popup rect closest to the anchor (near edge, handles right/left/above/below placement).</summary>
    public static void NearCorners(ConeRect popup, ConePoint anchor, double pad, out ConePoint c1, out ConePoint c2)
    {
        ConeRect r = popup.Inflate(pad);
        ConePoint[] cs = new ConePoint[]
        {
            new ConePoint(r.Left, r.Top), new ConePoint(r.Right, r.Top),
            new ConePoint(r.Left, r.Bottom), new ConePoint(r.Right, r.Bottom)
        };
        int a = 0, b = 1;
        double da = double.MaxValue, db = double.MaxValue;
        for (int i = 0; i < 4; i++)
        {
            double d = ConePoint.Dist(cs[i], anchor);
            if (d < da) { db = da; b = a; da = d; a = i; }
            else if (d < db) { db = d; b = i; }
        }
        c1 = cs[a]; c2 = cs[b];
    }

    public static double TriArea(ConePoint a, ConePoint b, ConePoint c)
    {
        return Math.Abs((b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y)) * 0.5;
    }

    public static bool PointInTriangle(ConePoint p, ConePoint a, ConePoint b, ConePoint c)
    {
        if (TriArea(a, b, c) < 1e-4) return false;
        double d1 = Sign(p, a, b);
        double d2 = Sign(p, b, c);
        double d3 = Sign(p, c, a);
        bool neg = (d1 < -Eps) || (d2 < -Eps) || (d3 < -Eps);
        bool pos = (d1 > Eps) || (d2 > Eps) || (d3 > Eps);
        return !(neg && pos);
    }

    static double Sign(ConePoint p, ConePoint a, ConePoint b)
    {
        return (p.X - b.X) * (a.Y - b.Y) - (a.X - b.X) * (p.Y - b.Y);
    }

    /// <summary>Safe triangle: anchor (start point on the active item) to the two near corners of the padded popup.
    /// Also true while the pointer is inside the padded popup rect itself.</summary>
    public static bool InSafeTriangle(ConePoint p, ConePoint anchor, ConeRect popup, double pad)
    {
        ConeRect r = popup.Inflate(pad);
        if (r.Contains(p)) return true;
        ConePoint c1, c2;
        NearCorners(popup, anchor, pad, out c1, out c2);
        return PointInTriangle(p, anchor, c1, c2);
    }

    /// <summary>Compatibility helper: physical screen px -> DIP given the monitor DPI scale.</summary>

}

public sealed class ConeLevel
{
    public string ActiveItem;     // currently open submenu item id in this level (null = none)
    public ConePoint Anchor;      // pointer position (or item edge center) when that submenu opened
    public ConeRect Popup;        // its popup rect (DIP)
    public double OpenedAtMs;
    public double CooldownUntilMs;
}

public sealed class ConeSample
{
    public double X, Y, T;
}

/// <summary>
/// One instance per open root ContextMenu. Levels are keyed by the menu container
/// ("root" / parent MenuItem id) so nested popups each get their own active submenu state.
/// The pointer history and "last motion" clock are shared, since there is one pointer.
/// </summary>
public sealed class ConeController
{
    readonly ConeConfig _cfg;
    readonly List<ConeSample> _hist = new List<ConeSample>();
    readonly Dictionary<string, ConeLevel> _levels = new Dictionary<string, ConeLevel>();
    double _lastMoveMs;          // last sample time whose instantaneous speed >= IdleSpeed
    double _nowMs;
    double _keyboardUntilMs;
    double _kbMoved;
    bool _hasPointer;
    ConePoint _lastPointer;
    double _lastSampleT;

    public ConeConfig Config { get { return _cfg; } }
    public double NowMs { get { return _nowMs; } }
    public IList<ConeSample> History { get { return _hist; } }
    public bool InKeyboardMode { get { return _nowMs < _keyboardUntilMs; } }
    public ConePoint LastPointer { get { return _lastPointer; } }
    public bool HasPointer { get { return _hasPointer; } }

    public ConeController(ConeConfig cfg)
    {
        _cfg = cfg != null ? cfg : new ConeConfig();
        _nowMs = 0;
        _lastMoveMs = 0;
        _keyboardUntilMs = double.NegativeInfinity;
    }

    // ---- lifecycle -------------------------------------------------------
    public void MenuOpened(double nowMs) { ResetAll(nowMs); }

    public void MenuClosed(double nowMs) { ResetAll(nowMs); }

    public void ResetAll(double nowMs)
    {
        _hist.Clear();
        _levels.Clear();
        _hasPointer = false;
        _lastMoveMs = nowMs;
        _lastSampleT = nowMs;
        _nowMs = nowMs;
        _keyboardUntilMs = double.NegativeInfinity;
        _kbMoved = 0;
    }

    /// <summary>A submenu opened in a level (by hover, click or keyboard). Always accepted - the guard never blocks keyboard/click.</summary>
    public void LevelOpened(string level, string itemId, ConePoint anchor, ConeRect popup, double nowMs)
    {
        _nowMs = nowMs;
        ConeLevel lv;
        bool existed = _levels.TryGetValue(level, out lv) && lv != null;
        if (!existed) { lv = new ConeLevel(); _levels[level] = lv; }
        bool switched = existed && !string.IsNullOrEmpty(lv.ActiveItem) && lv.ActiveItem != itemId;
        lv.ActiveItem = itemId;
        lv.Anchor = anchor;
        lv.Popup = popup;
        lv.OpenedAtMs = nowMs;
        lv.CooldownUntilMs = nowMs + (switched ? _cfg.CooldownSwitchMs : _cfg.CooldownOpenMs);
    }

    public void LevelClosed(string level, string itemId, double nowMs)
    {
        _nowMs = nowMs;
        ConeLevel lv;
        if (_levels.TryGetValue(level, out lv) && lv != null && lv.ActiveItem == itemId) lv.ActiveItem = null;
    }


    public ConeLevel GetLevel(string level)
    {
        ConeLevel lv;
        return _levels.TryGetValue(level, out lv) ? lv : null;
    }

    // ---- pointer ---------------------------------------------------------
    /// <summary>Feed one pointer sample (DIP, monotonic ms). Adapter calls this on PreviewMouseMove / item MouseMove.</summary>
    public void Sample(double x, double y, double nowMs)
    {
        _nowMs = nowMs;
        ConePoint p = new ConePoint(x, y);
        if (!_hasPointer)
        {
            _hasPointer = true;
            _lastMoveMs = nowMs;
        }
        else
        {
            double d = ConePoint.Dist(p, _lastPointer);
            double dt = nowMs - _lastSampleT;
            if (nowMs < _keyboardUntilMs)
            {
                _kbMoved += d;
                if (_kbMoved >= _cfg.KeyboardMoveMin) _keyboardUntilMs = double.NegativeInfinity; // mouse is back in charge
            }
            if (dt > 0 && d / dt >= _cfg.IdleSpeed) _lastMoveMs = nowMs;
        }
        ConeSample s = new ConeSample(); s.X = x; s.Y = y; s.T = nowMs;
        _hist.Add(s);
        _lastPointer = p;
        _lastSampleT = nowMs;
        double keep = _cfg.HistoryMs * 2.0 + 120.0;
        while (_hist.Count > 2 && nowMs - _hist[0].T > keep) _hist.RemoveAt(0);
        while (_hist.Count > 96) _hist.RemoveAt(0);
    }

    /// <summary>Keyboard navigation (arrows / Enter / Space): hover timers are ignored until the mouse really moves again.</summary>
    public void NotifyKeyNav(double nowMs)
    {
        _nowMs = nowMs;
        _keyboardUntilMs = nowMs + _cfg.KeyboardCooldownMs;
        _kbMoved = 0;
    }

    public ConeMotion Motion(double nowMs)
    {
        ConeMotion m = new ConeMotion();
        int n = _hist.Count;
        if (n < 2) return m;
        ConeSample last = _hist[n - 1];
        if (nowMs - last.T > _cfg.HistoryMs) return m; // no samples lately -> stationary
        int i = n - 1;
        while (i > 0 && last.T - _hist[i - 1].T <= _cfg.HistoryMs) i--;
        ConeSample first = _hist[i];
        if (first == last)
        {
            if (i == 0) return m;
            first = _hist[i - 1];
        }
        double dt = last.T - first.T;
        if (dt < 8.0) return m;
        m.Vx = (last.X - first.X) / dt;
        m.Vy = (last.Y - first.Y) / dt;
        m.Speed = Math.Sqrt(m.Vx * m.Vx + m.Vy * m.Vy);
        return m;
    }

    public double StillMs(double nowMs)
    {
        return Math.Max(0.0, nowMs - _lastMoveMs);
    }

    // ---- the decision ----------------------------------------------------
    /// <summary>Called when the candidate's base hover timer (200 ms) fires, and on deferred retries.</summary>
    public ConeDecision EvaluateOpen(string level, string itemId, ConeRect itemRect, double nowMs)
    {
        _nowMs = nowMs;
        ConeLevel lv;
        if (!_levels.TryGetValue(level, out lv) || lv == null || string.IsNullOrEmpty(lv.ActiveItem))
            return ConeDecision.Allow;                 // nothing open in this level: plain hover behaviour
        if (lv.ActiveItem == itemId)
            return ConeDecision.Deny;                  // already open, do not restart the timer loop
        if (nowMs < _keyboardUntilMs)
            return ConeDecision.Deny;                  // keyboard owns the menu until the mouse moves
        if (nowMs < lv.CooldownUntilMs)
            return ConeDecision.Defer;                 // just opened/switched: debounce
        if (!_hasPointer)
            return ConeDecision.Allow;

        ConePoint p = _lastPointer;
        ConeMotion m = Motion(nowMs);
        bool moving = m.Speed >= _cfg.MinSpeed;
        bool still = StillMs(nowMs) >= _cfg.IdleMs && m.Speed < _cfg.IdleSpeed;

        bool angular = moving && ConeGeometry.InAngleCone(p, m, lv.Popup, _cfg.HalfAngleDeg, _cfg.Pad);
        bool away = moving && ConeGeometry.DotTowardRect(p, m, lv.Popup, _cfg.Pad) <= 0.0;
        bool triangle = ConeGeometry.InSafeTriangle(p, lv.Anchor, lv.Popup, _cfg.Pad);
        bool guarded = angular || (triangle && !away);

        if (!guarded) return ConeDecision.Allow;
        if (still && StillMs(nowMs) >= _cfg.DwellMs) return ConeDecision.Allow; // clearly stopped on this sibling
        return ConeDecision.Defer;
    }

    /// <summary>Delay before the next deferred re-check (ms).</summary>
    public double SuggestRetryMs(string level, string itemId, double nowMs)
    {
        double r = _cfg.RetryMs;
        ConeLevel lv;
        if (_levels.TryGetValue(level, out lv) && lv != null)
        {
            if (nowMs < lv.CooldownUntilMs) r = Math.Min(r, lv.CooldownUntilMs - nowMs);
            if (StillMs(nowMs) < _cfg.DwellMs) r = Math.Min(r, _cfg.DwellMs - StillMs(nowMs));
        }
        if (r < 16.0) r = 16.0;
        return r;
    }

    /// <summary>Debug/visualisation: the safe triangle of the deepest currently-open submenu (prefers non-root levels).</summary>
    public bool TryGetAnyTriangle(double pad, out string level, out ConePoint anchor, out ConePoint c1, out ConePoint c2)
    {
        level = null; anchor = new ConePoint(); c1 = new ConePoint(); c2 = new ConePoint();
        string fallback = null; ConePoint fa = new ConePoint(), fb = new ConePoint(), fc = new ConePoint();
        foreach (KeyValuePair<string, ConeLevel> kv in _levels)
        {
            if (kv.Value == null || string.IsNullOrEmpty(kv.Value.ActiveItem)) continue;
            ConePoint a, b, c;
            if (!TryGetTriangle(kv.Key, pad, out a, out b, out c)) continue;
            if (kv.Key != "root") { level = kv.Key; anchor = a; c1 = b; c2 = c; return true; }
            fallback = kv.Key; fa = a; fb = b; fc = c;
        }
        if (fallback != null) { level = fallback; anchor = fa; c1 = fb; c2 = fc; return true; }
        return false;
    }

    /// <summary>Debug/visualisation: the safe triangle currently in effect for a level (anchor, c1, c2).</summary>
    public bool TryGetTriangle(string level, double pad, out ConePoint anchor, out ConePoint c1, out ConePoint c2)
    {
        anchor = new ConePoint(); c1 = new ConePoint(); c2 = new ConePoint();
        ConeLevel lv;
        if (!_levels.TryGetValue(level, out lv) || lv == null || string.IsNullOrEmpty(lv.ActiveItem)) return false;
        anchor = lv.Anchor;
        ConeGeometry.NearCorners(lv.Popup, anchor, pad, out c1, out c2);
        return true;
    }
}
