using System;
using System.IO;

// L0: fixed shelf container naming shared by Settings / migration / onboarding.
internal static class ShelfNaming
{
    public const string FixedName = "DeskDrawer收纳盒";

    public static string Combine(string parent)
    {
        if (string.IsNullOrWhiteSpace(parent)) return "";
        try { return Path.Combine(parent.Trim(), FixedName); }
        catch { return ""; }
    }

    public static string ParentOf(string shelfPath)
    {
        if (string.IsNullOrWhiteSpace(shelfPath)) return "";
        try
        {
            string full = Path.GetFullPath(shelfPath.Trim());
            string trimmed = full.TrimEnd('\\', '/');
            string leaf = Path.GetFileName(trimmed);
            if (string.Equals(leaf, FixedName, StringComparison.OrdinalIgnoreCase))
            {
                string parent = Path.GetDirectoryName(trimmed);
                if (!string.IsNullOrEmpty(parent)) return parent;
            }
            return Path.GetDirectoryName(trimmed) ?? trimmed;
        }
        catch { return shelfPath; }
    }
}
