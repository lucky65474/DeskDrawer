using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

// v163：动作条 / 智能建议条 → BarsController（薄壳）；共享字段 _actionBar/_suggestBar/_semHits 留在此处
partial class DrawerWindow
{
    Border _actionBar;
    Border _suggestBar;
    int _semHits;

    BarsController _barsCtl;
    BarsController BarsCtl { get { if (_barsCtl == null) _barsCtl = new BarsController(this); return _barsCtl; } }

    Border BarButton(string text, string color, Action onClick) { return BarsCtl.BarButton(text, color, onClick); }
    void UpdateBars() { BarsCtl.UpdateBars(); }
    void OpenSelNow(List<FileItem> items) { BarsCtl.OpenSelNow(items); }
    void CopySelPaths(List<FileItem> items) { BarsCtl.CopySelPaths(items); }
    void UpdateSuggestion() { BarsCtl.UpdateSuggestion(); }

    internal static bool IgnoreHas(string list, string key) { return BarsController.IgnoreHas(list, key); }
    internal static string BucketOf(string name) { return BarsController.BucketOf(name); }
    internal static List<string> BucketOrder(List<KeyValuePair<string, int>> counts) { return BarsController.BucketOrder(counts); }
    internal static bool HitSemantic(FileItem it, string q) { return BarsController.HitSemantic(it, q); }
}
