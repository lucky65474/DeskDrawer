// v1.1: 新手向导薄壳——4 步首次启动向导 UI 在 OnboardingController（L4）；本文件保留自动弹出、设置中心重开与宿主契约实现。
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;

partial class DrawerWindow
{
    OnboardingController _onboardingCtl;
    OnboardingController OnboardingCtl { get { if (_onboardingCtl == null) _onboardingCtl = new OnboardingController(this); return _onboardingCtl; } }

    internal void OpenOnboarding() { OnboardingCtl.Open(); }

    internal void CloseOnboarding() { if (_onboardingCtl != null) _onboardingCtl.Close(); }

    // Auto-show on first run (or when DESKDRAWER_START_ONBOARDING=1 forces a replay).
    void TryAutoOnboarding()
    {
        try
        {
            if (_app == null || _app.S == null) return;
            if (OpenPromptsSuppressed()) return;
            if (Environment.GetEnvironmentVariable("DESKDRAWER_NO_ONBOARDING") == "1") return;
            bool force = Environment.GetEnvironmentVariable("DESKDRAWER_START_ONBOARDING") == "1";
            if (!force && _app.S.OnboardingDone) return;
            if (_overlay != null || _wbOpen) return;
            if (!IsVisible) return;
            OpenOnboarding();
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

    bool OnboardingTryTheme(string id)
    {
        if (_app == null || _app.S == null) return false;
        _app.S.ThemeId = ThemeManager.Normalize(id);
        _app.S.Save();
        return TryLiveTheme(_app.S.ThemeId);
    }

    bool OnboardingTryMaterial(string mat)
    {
        if (_app == null || _app.S == null) return false;
        string oldMat = _app.S.Material;
        string norm = Settings.NormalizeMaterial(mat);
        _app.S.Material = norm;
        _app.S.Save();
        return TryLiveMaterial(oldMat, norm);
    }

    void OnboardingApplyPointer(int level)
    {
        if (_app == null || _app.S == null) return;
        _app.S.PointerFx = level < 0 ? 0 : (level > 2 ? 2 : level);
        _app.S.Save();
        ApplyPointerSettings();
    }

    bool OnboardingPickShelf(out string chosen)
    {
        chosen = null;
        if (_app == null || _app.S == null) return false;
        string p = W.PickFolder(new WindowInteropHelper(this).Handle, "选择放置收纳盒的父文件夹", ShelfNaming.ParentOf(_app.S.ShelfPath));
        if (string.IsNullOrEmpty(p)) return false;
        chosen = ShelfNaming.Combine(p);
        if (string.IsNullOrEmpty(chosen)) return false;
        Log.Write("onboarding shelf chosen " + p + " -> " + chosen);
        return true;
    }

    void OnboardingFinish(bool applyAutostart, string shelfPath)
    {
        if (_app == null || _app.S == null) return;
        if (!string.IsNullOrWhiteSpace(shelfPath) && !ShelfPathEqual(_app.S.ShelfPath, shelfPath))
        {
            StartShelfMigration(shelfPath, true, true, applyAutostart);
            return;
        }
        OnboardingFinalize(applyAutostart);
    }

    void OnboardingFinalize(bool applyAutostart)
    {
        if (_app == null || _app.S == null) return;
        _app.S.OnboardingDone = true;
        if (!ShelfMovePlan.IsFixedShelfPath(_app.S.ShelfPath ?? ""))
            _app.S.ShelfOfferFor = ShelfPathNorm(_app.S.ShelfPath ?? "");
        _app.S.Save();
        if (applyAutostart)
        {
            try { Autostart.Set(_app.S.AutoStart); } catch (Exception __ex) { Log.Swallow(__ex); }
        }
        Log.Write("onboarding done");
        CloseOnboarding();
        try { Refresh(); } catch (Exception __ex) { Log.Swallow(__ex); }
        try { Grace(1200); } catch (Exception __ex) { Log.Swallow(__ex); }
    }

    // ---- IOnboardingHost ----
    Settings IOnboardingHost.Settings { get { return _app == null ? null : _app.S; } }
    Window IOnboardingHost.ShellWindow { get { return this; } }
    bool IOnboardingHost.TryLiveTheme(string id) { return OnboardingTryTheme(id); }
    bool IOnboardingHost.TryLiveMaterial(string mat) { return OnboardingTryMaterial(mat); }
    void IOnboardingHost.ApplyPointerFx(int level) { OnboardingApplyPointer(level); }
    bool IOnboardingHost.PickShelfPath(out string chosen) { return OnboardingPickShelf(out chosen); }
    void IOnboardingHost.FinishOnboarding(bool applyAutostart, string shelfPath) { OnboardingFinish(applyAutostart, shelfPath); }
    void IOnboardingHost.CloseOnboarding() { CloseOnboarding(); }
    void IOnboardingHost.AddOverlay(UIElement overlay) { AddOverlay(overlay); }
    void IOnboardingHost.RemoveOverlayAnimated(UIElement overlay) { RemoveOverlayAnimated(overlay); }
    void IOnboardingHost.OverlayOpenFx(UIElement overlay) { OverlayOpenFx(overlay); }
    Border IOnboardingHost.TcIconButton(string glyph, string tip, Action act) { return TcIconButton(glyph, tip, act); }
    Border IOnboardingHost.TcButton(string text, bool primary, Action act) { return TcButton(text, primary, act); }
}
