using System;
using System.Globalization;

// v147 (decouple P2): state-free colour helper shared by ThemeManager and UiTheme.
static class ThemeColors
{
    public static string WithAlpha(string hex, double alpha)
    {
        int r, g, b;
        if (!ParseRgb(hex, out r, out g, out b)) return hex;
        int na = (int)Math.Round(alpha * 255.0);
        if (na < 0) na = 0;
        if (na > 255) na = 255;
        if (na >= 255) return "#" + r.ToString("X2") + g.ToString("X2") + b.ToString("X2");
        return "#" + na.ToString("X2") + r.ToString("X2") + g.ToString("X2") + b.ToString("X2");
    }

    static bool ParseRgb(string hex, out int r, out int g, out int b)
    {
        r = g = b = 0;
        if (string.IsNullOrEmpty(hex)) return false;
        string t = hex.Trim();
        if (t.Length > 0 && t[0] == '#') t = t.Substring(1);
        if (t.Length != 6 && t.Length != 8) return false;
        if (t.Length == 8)
        {
            int ai;
            if (!int.TryParse(t.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ai)) return false;
            t = t.Substring(2);
        }
        return int.TryParse(t.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out r)
            && int.TryParse(t.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out g)
            && int.TryParse(t.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out b);
    }
}
