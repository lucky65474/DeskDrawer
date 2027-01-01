// v147 (decouple P2): theme orchestration lives above the theme data layer; ThemeManager keeps
// only registry/colour queries so it no longer calls back into ThemePacks / UiTheme / Ui.
static class ThemeService
{
    public static string Init(string requested)
    {
        ThemePacks.LoadInstalled();
        ThemeManager.Current = ThemeManager.Find(ThemeManager.Normalize(requested));
        Apply(ThemeManager.Current);
        Log.Write("theme=" + ThemeManager.Current.Id + (ThemeManager.Current.Builtin ? "" : " (pack)"));
        return ThemeManager.Current.Id;
    }

    // v2 uplift (P0-B1): single apply path — keeps UiTheme brush instances shared and mutates .Color in place
    // (D-batch crossfade relies on brush identity being stable across Init/Set).
    public static void Apply(ThemeSpec s)
    {
        ThemeManager.Current = s;
        UiTheme.Set(s);
        Ui.ResetThemeCaches();
    }

    public static void Set(ThemeSpec s)
    {
        Apply(s);
    }
}
