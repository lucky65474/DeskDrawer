// v106f F7: smart sets — saved query + filter + tag combinations, one click back to that group.
using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

sealed class SmartSet
{
    public string Name = "";
    public int Tab = 1;
    public int Filter = 0;
    public string Tag = "";
    public string Query = "";

    public string Encode()
    {
        return Settings.B64(Name) + "|" + Tab + "|" + Filter + "|" + Settings.B64(Tag ?? "") + "|" + Settings.B64(Query ?? "");
    }

    public static SmartSet Decode(string enc)
    {
        try
        {
            if (string.IsNullOrEmpty(enc)) return null;
            string[] p = enc.Split('|');
            if (p.Length < 5) return null;
            SmartSet x = new SmartSet();
            x.Name = Settings.UnB64(p[0]).Trim();
            int.TryParse(p[1], out x.Tab);
            int.TryParse(p[2], out x.Filter);
            x.Tag = Settings.UnB64(p[3]);
            x.Query = Settings.UnB64(p[4]);
            if (x.Name.Length == 0) return null;
            if (x.Tab < 0 || x.Tab > 2) x.Tab = 1;
            if (x.Filter < 0 || x.Filter > 5) x.Filter = 0;
            if (x.Name.Length > 24) x.Name = x.Name.Substring(0, 24);
            return x;
        }
        catch { return null; }
    }
}

static class SmartSetsHelper
{
    public static List<SmartSet> DecodeList(string raw)
    {
        List<SmartSet> list = new List<SmartSet>();
        if (string.IsNullOrEmpty(raw)) return list;
        string[] parts = raw.Split(';');
        for (int i = 0; i < parts.Length && list.Count < 40; i++)
        {
            SmartSet s = SmartSet.Decode(parts[i]);
            if (s != null) list.Add(s);
        }
        return list;
    }

    public static string EncodeList(List<SmartSet> list)
    {
        StringBuilder sb = new StringBuilder();
        if (list == null) return "";
        for (int i = 0; i < list.Count && i < 40; i++)
        {
            if (list[i] == null) continue;
            if (sb.Length > 0) sb.Append(';');
            sb.Append(list[i].Encode());
        }
        return sb.ToString();
    }

    public static string FilterName(int f)
    {
        switch (f)
        {
            case 1: return "文件夹";
            case 2: return "文档";
            case 3: return "图片";
            case 4: return "视频";
            case 5: return "压缩包";
            default: return "全部";
        }
    }

    public static string Describe(SmartSet s)
    {
        if (s == null) return "";
        List<string> parts = new List<string>();
        parts.Add(s.Tab == 0 ? "应用" : (s.Tab == 2 ? "收纳" : "文件"));
        if (s.Filter > 0) parts.Add(FilterName(s.Filter));
        if (!string.IsNullOrEmpty(s.Tag)) parts.Add("#" + s.Tag);
        if (!string.IsNullOrEmpty(s.Query)) parts.Add("搜「" + s.Query + "」");
        return string.Join(" · ", parts.ToArray());
    }

    public static string DefaultName(int n)
    {
        return "智能集合 " + n;
    }

    public static string UniqueName(List<SmartSet> list, string name)
    {
        string nm = (name ?? "").Trim();
        if (nm.Length == 0) nm = "未命名";
        bool clash = true;
        int k = 1;
        while (clash && k < 100)
        {
            clash = false;
            for (int i = 0; i < list.Count; i++)
                if (string.Equals(list[i].Name, nm, StringComparison.OrdinalIgnoreCase)) { clash = true; break; }
            if (clash) { k++; nm = name + " (" + k + ")"; }
        }
        return nm.Length > 24 ? nm.Substring(0, 24) : nm;
    }

}

partial class DrawerWindow
{
    // v152: 智能集合中心已迁至独立控制器 SmartSetCenterController（L4）；本部分只留薄转发壳与宿主契约实现。
    SmartSetCenterController _ssCtl;

    SmartSetCenterController SmartSetCtl
    {
        get
        {
            if (_ssCtl == null) _ssCtl = new SmartSetCenterController(this);
            return _ssCtl;
        }
    }

    internal void OpenSmartSetCenter() { SmartSetCtl.Open(); }
    internal void CloseSmartSetCenter() { SmartSetCtl.Close(); }
    void SaveCurrentAsSmartSet() { SmartSetCtl.SaveCurrent(); }
    void ApplySmartSet(SmartSet set) { SmartSetCtl.Apply(set); }

    bool ISmartSetCenterHost.IsUiThread { get { return Dispatcher.CheckAccess(); } }
    void ISmartSetCenterHost.PostToUi(Action act) { Dispatcher.BeginInvoke(act); }
    bool ISmartSetCenterHost.OverlayOpen { get { return _overlay != null; } }
    Settings ISmartSetCenterHost.Settings { get { return _app != null ? _app.S : null; } }
    Window ISmartSetCenterHost.OwnerWindow { get { return this; } }
    void ISmartSetCenterHost.AddOverlay(UIElement overlay) { AddOverlay(overlay); }
    void ISmartSetCenterHost.RemoveOverlayAnimated(UIElement overlay) { RemoveOverlayAnimated(overlay); }
    void ISmartSetCenterHost.OverlayOpenFx(UIElement overlay) { OverlayOpenFx(overlay); }
    Border ISmartSetCenterHost.TcIconButton(string glyph, string tip, Action act) { return TcIconButton(glyph, tip, act); }
    Border ISmartSetCenterHost.TcButton(string text, bool primary, Action act) { return TcButton(text, primary, act); }
    void ISmartSetCenterHost.ShowToast(string msg) { ShowToast(msg); }
    void ISmartSetCenterHost.CloseSettingsCenter() { CloseSettingsCenter(); }
    void ISmartSetCenterHost.CloseThemeCenter() { CloseThemeCenter(); }
    int ISmartSetCenterHost.CurrentTab { get { return _tab; } }
    int ISmartSetCenterHost.CurrentFilter { get { return (int)_filter; } }
    string ISmartSetCenterHost.CurrentTag { get { return _tagFilter ?? ""; } }
    string ISmartSetCenterHost.CurrentQuery { get { return _search == null ? "" : (_search.Text ?? "").Trim(); } }

    void ISmartSetCenterHost.ApplySmartSetState(int tab, int filter, string tag, string query)
    {
        if (tab < 0 || tab > 2) tab = 1;
        if (_searchTimer != null) _searchTimer.Stop();
        if (_tab != tab) SetTab(tab);
        int f = filter;
        if (f < 0 || f > 5) f = 0;
        _filter = (FilterKind)f;
        _tagFilter = string.IsNullOrEmpty(tag) ? null : tag;
        if (_search != null) _search.Text = query ?? "";
        UpdateFilterVisual();
        SearchNow();
        Grace(3000);
    }
}
