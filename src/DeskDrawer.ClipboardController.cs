using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Threading;

/// <summary>v172-clipctl: 剪贴板剪切态 / 跨页底栏文案 / 粘贴落点提示（L4，状态读写经 IClipboardHost）。</summary>
sealed class ClipboardController
{
    readonly IClipboardHost _h;

    internal ClipboardController(IClipboardHost h) { _h = h; }

internal bool IsCutPath(string path)
    {
        if (!_h.ClipCut || string.IsNullOrEmpty(path) || _h.ClipPaths.Count == 0) return false;
        for (int i = 0; i < _h.ClipPaths.Count; i++)
            if (string.Equals(_h.ClipPaths[i], path, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

internal void RefreshCutVisual()
    {
        foreach (string k in _h.CardKeys) _h.ApplyCardVisual(k);
        _h.UpdateCountText();
    }

internal void ClearCutState(bool quiet)
    {
        if (_h.ClipPaths.Count == 0 && !_h.ClipCut) return;
        _h.ClipPaths = new List<string>();
        _h.ClipCut = false;
        RefreshCutVisual();
        if (!quiet) Log.Write("cut cleared");
    }

// v69: 拖入落盘后清剪切态，避免“拖回来了还半透明”
internal void ClearCutAfterDrop()
    {
        Log.Write("cut cleared after drop (was cut=" + _h.ClipCut + " paths=" + _h.ClipPaths.Count + ")");
        if (!_h.ClipCut && _h.ClipPaths.Count == 0) return;
        ClearCutState(true);
    }

// 外部复制/粘贴后，抽屉里的“已剪切”可能过期——对照系统剪贴板清掉
internal void SyncClipState()
    {
        try
        {
            bool cut = false;
            List<string> cur = _h.ClipFiles(out cut);
            if (cur == null || cur.Count == 0)
            {
                if (_h.ClipPaths.Count > 0) { ClearCutState(true); Log.Write("clip sync cleared"); }
                return;
            }
            bool same = cur.Count == _h.ClipPaths.Count && cut == _h.ClipCut;
            if (same)
            {
                HashSet<string> now = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < cur.Count; i++) now.Add(cur[i]);
                for (int i = 0; i < _h.ClipPaths.Count; i++)
                    if (!now.Contains(_h.ClipPaths[i])) { same = false; break; }
            }
            if (same) return;
            _h.ClipPaths = cur;
            _h.ClipCut = cut;
            RefreshCutVisual();
            Log.Write("clip sync " + (cut ? "cut" : "copy") + " n=" + cur.Count);
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

/// <summary>当前页粘贴会落到哪（底栏提示用）</summary>
internal string ClipTargetLabel()
    {
        if (_h.Tab == 2)
        {
            string dir = _h.ShelfDir == null ? _h.ShelfPath : _h.ShelfDir;
            string nm = "";
            try { nm = Path.GetFileName(dir.TrimEnd('\\')); } catch (Exception __ex) { Log.Swallow(__ex); }
            if (string.IsNullOrEmpty(nm)) nm = "收纳盒";
            return nm;
        }
        return "桌面";
    }

/// <summary>底栏剪贴板状态文案（v81：复制/剪切都显示目标）</summary>
internal static string ClipStatusText(string target, int n, bool cut)
    {
        if (n <= 0) return "";
        if (cut) return "已剪切 " + n + " 项 → " + target + " · Esc";
        return "已复制 " + n + " 项 → " + target;
    }

/// <summary>粘贴后 1.6 秒内把落点显示在底栏</summary>
internal void PasteTargetHint(string label)
    {
        _h.PasteHint = label == null ? "" : label;
        _h.PasteHintUntil = unchecked(Environment.TickCount + 1600);
        _h.UpdateCountText();
        DispatcherTimer t = new DispatcherTimer();
        t.Interval = TimeSpan.FromMilliseconds(1700);
        t.Tick += delegate
        {
            t.Stop();
            _h.PasteHint = "";
            _h.PasteHintUntil = 0;
            _h.UpdateCountText();
        };
        t.Start();
    }
}
