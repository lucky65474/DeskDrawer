// v288-update: pure helpers for version comparison, SHA-256 and file version checks.
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

static class UpdateUtil
{
    public static int[] ParseVersionParts(string s)
    {
        if (s == null) return null;
        s = s.Trim();
        if (s.Length == 0) return null;
        if (s[0] == 'v' || s[0] == 'V') s = s.Substring(1);
        int cut = s.IndexOfAny(new char[] { '-', '+' });
        if (cut >= 0) s = s.Substring(0, cut);
        if (s.Length == 0) return null;
        string[] segs = s.Split('.');
        if (segs.Length < 1 || segs.Length > 4) return null;
        int[] parts = new int[segs.Length];
        for (int i = 0; i < segs.Length; i++)
        {
            string seg = segs[i];
            if (seg.Length == 0) return null;
            for (int j = 0; j < seg.Length; j++)
            {
                if (seg[j] < '0' || seg[j] > '9') return null;
            }
            int v;
            if (!int.TryParse(seg, NumberStyles.None, CultureInfo.InvariantCulture, out v) || v < 0) return null;
            parts[i] = v;
        }
        return parts;
    }

    public static int CompareVersions(string a, string b)
    {
        int[] pa = ParseVersionParts(a);
        int[] pb = ParseVersionParts(b);
        if (pa == null && pb == null) return 0;
        if (pa == null) return -1;
        if (pb == null) return 1;
        for (int i = 0; i < 4; i++)
        {
            int va = i < pa.Length ? pa[i] : 0;
            int vb = i < pb.Length ? pb[i] : 0;
            if (va < vb) return -1;
            if (va > vb) return 1;
        }
        return 0;
    }

    public static bool IsNewer(string remote, string current)
    {
        return CompareVersions(remote, current) > 0;
    }

    public static string Sha256Hex(string path)
    {
        using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536))
        using (SHA256 sha = SHA256.Create())
        {
            byte[] hash = sha.ComputeHash(fs);
            StringBuilder sb = new StringBuilder(hash.Length * 2);
            for (int i = 0; i < hash.Length; i++)
                sb.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
            return sb.ToString();
        }
    }

    public static string FileVersionOf(string exePath)
    {
        try
        {
            if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath)) return null;
            FileVersionInfo info = FileVersionInfo.GetVersionInfo(exePath);
            if (info == null) return null;
            string v = info.FileVersion;
            if (string.IsNullOrEmpty(v)) v = info.ProductVersion;
            if (v == null) return null;
            v = v.Trim();
            return v.Length == 0 ? null : v;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public static string FormatBytes(long bytes)
    {
        if (bytes < 0) return "—";
        if (bytes < 1024) return bytes.ToString(CultureInfo.InvariantCulture) + " B";
        double kb = bytes / 1024.0;
        if (kb < 1024) return kb.ToString("0.#", CultureInfo.InvariantCulture) + " KB";
        double mb = kb / 1024.0;
        if (mb < 1024) return mb.ToString("0.#", CultureInfo.InvariantCulture) + " MB";
        double gb = mb / 1024.0;
        return gb.ToString("0.##", CultureInfo.InvariantCulture) + " GB";
    }
}
