// v154: 设置中心薄壳——覆盖层 UI/行工厂/缓存与撤销历史在 SettingsCenterController（L4）；本文件保留整理计划胶水、静态转发与宿主契约实现。
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class DrawerWindow
{
    SettingsCenterController _scCtl;
    SettingsCenterController ScCtl { get { if (_scCtl == null) _scCtl = new SettingsCenterController(this); return _scCtl; } }

    internal void OpenSettingsCenter() { ScCtl.Open(); }

    internal void OpenSettingsCenterFromTheme() { ScCtl.OpenFromThemeCenter(); }

    internal void OpenSettingsCenterAbout() { ScCtl.OpenAbout(); }

    internal void CloseSettingsCenter() { ScCtl.Close(); }

    void OpenSettingsRulesFromSettings()
    {
        if (_planRoot != null) return;
        OpenPlanCard();
        if (_planRoot != null)
        {
            _planRulesView = true;
            RebuildPlanCard();
        }
        Log.Write("settings -> plan rules");
    }

    // v105d: when enabled, the plan card pops up by itself on drawer open if enough desktop files can be organized
    // (still requires the user to confirm "整理 N 项" - never moves anything silently).
    void TryAutoPlanPrompt()
    {
        try
        {
            if (_app == null || _app.S == null || !_app.S.AutoPlanPrompt) return;
            if (OpenPromptsSuppressed()) return;
            if (_overlay != null || _planRunning || _planScanning || !IsVisible) return;
            List<string> all = PlanDesktopFiles();
            List<string> files = new List<string>();
            for (int i = 0; i < all.Count; i++) if (IsPlanCandidate(all[i])) files.Add(all[i]);
            if (files.Count < 6) return;
            Settings s = _app.S;
            Dictionary<string, string> ov = null;
            if (s.ClassOv != null) ov = new Dictionary<string, string>(s.ClassOv, StringComparer.OrdinalIgnoreCase);
            List<PlanFile> pf = PlanCore.Scan(files, ov, s.ReadDocContent, s);
            List<PlanGroup> gs = PlanCore.GroupPlan(pf, s);
            int n = 0;
            for (int i = 0; i < gs.Count; i++)
            {
                PlanGroup g = gs[i];
                if (!g.Skip && g.Checked) n += g.Items.Count;
            }
            if (n < 6) { Log.Write("autoplan skip n=" + n); return; }
            Log.Write("autoplan prompt n=" + n);
            if (_tab != 1) SetTab(1);
            OpenPlanCard();
        }
        catch (Exception ex) { Log.Swallow(ex); }
    }

    static Border ScUndoRow(UndoRec rec) { return SettingsCenterController.UndoRow(rec); }

    static Border ScUndoRow(UndoRec rec, string prefix) { return SettingsCenterController.UndoRow(rec, prefix); }

    static List<UndoRec> LoadUndoHistory(int max) { return SettingsCenterController.LoadHistory(max); }

    bool ISettingsCenterHost.IsUiThread { get { return Dispatcher.CheckAccess(); } }
    void ISettingsCenterHost.PostToUi(Action act) { Dispatcher.BeginInvoke(act); }
    bool ISettingsCenterHost.OverlayOpen { get { return _overlay != null; } }
    Settings ISettingsCenterHost.Settings { get { return _app != null ? _app.S : null; } }
    bool ISettingsCenterHost.IsWorkbenchOpen() { return IsWorkbenchOpen(); }
    void ISettingsCenterHost.CloseWorkbenchForReset() { CloseWorkbenchForReset(); }
    void ISettingsCenterHost.AddOverlay(UIElement overlay) { AddOverlay(overlay); }
    void ISettingsCenterHost.RemoveOverlayAnimated(UIElement overlay) { RemoveOverlayAnimated(overlay); }
    void ISettingsCenterHost.OverlayOpenFx(UIElement overlay) { OverlayOpenFx(overlay); }
    Border ISettingsCenterHost.TcIconButton(string glyph, string tip, Action act) { return TcIconButton(glyph, tip, act); }
    Border ISettingsCenterHost.TcButton(string text, bool primary, Action act) { return TcButton(text, primary, act); }
    void ISettingsCenterHost.OpenThemeCenter() { OpenThemeCenterFromSettings(); }
    void ISettingsCenterHost.OpenOnboardingFromSettings() { OpenOnboarding(); }
    void ISettingsCenterHost.ChangeShelfLocationInteractive() { ChangeShelfLocationInteractive(); }
    void ISettingsCenterHost.OpenSettingsRulesFromSettings() { OpenSettingsRulesFromSettings(); }
    void ISettingsCenterHost.OpenSmartSetCenter() { OpenSmartSetCenter(); }
    void ISettingsCenterHost.OpenActivityCenter() { OpenActivityCenter(); }
    void ISettingsCenterHost.UndoLast() { UndoLast(); }
    int ISettingsCenterHost.UndoCount { get { return _undo.Count; } }
    UndoRec ISettingsCenterHost.UndoAt(int index) { return _undo[index]; }
    int ISettingsCenterHost.DiskUndoCount() { try { return UndoStore.Count(); } catch (Exception ex) { Log.Swallow(ex); return 0; } }
    List<UndoRec> ISettingsCenterHost.LoadUndoHistory(int max) { return LoadUndoHistory(max); }
    void ISettingsCenterHost.RefreshAfterThumbToggle() { _lastSig = null; Refresh(); }
    void ISettingsCenterHost.SwitchGlass(int mode) { if (_app != null) _app.SwitchGlass(mode); }
    void ISettingsCenterHost.OnHideInCaptureChanged() { OnHideInCaptureChanged(); }
    void ISettingsCenterHost.ApplyPointerSettings() { ApplyPointerSettings(); }
    void ISettingsCenterHost.HoverDockOnSettingChanged() { HoverDockOnSettingChanged(); }
    void ISettingsCenterHost.ApplyDrawerWidth(int w) { ApplyDrawerWidth(w); }
    void ISettingsCenterHost.GraceAfterMenu() { GraceAfterMenu(); }
    void ISettingsCenterHost.ApplyGameMode() { if (_app != null) _app.ApplyGameMode(); }
    void ISettingsCenterHost.RefreshBadges() { OnGameModeChanged(); }
    bool ISettingsCenterHost.ApplyToggleHotkey(string binding, out string error)
    {
        error = null;
        if (_app == null) { error = "设置尚未就绪"; return false; }
        return _app.ApplyToggleHotkey(binding, out error);
    }
}
