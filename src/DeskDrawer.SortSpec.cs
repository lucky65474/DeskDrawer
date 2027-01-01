using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using Sh = System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using D = System.Drawing;
using D2 = System.Drawing.Drawing2D;
using DI = System.Drawing.Imaging;
using WF = System.Windows.Forms;


static class SortSpec
{
    public static SortMode Parse(string s)
    {
        return SortCodec.Parse(s);
    }

    public static string Normalize(string s)
    {
        return SortCodec.Normalize(s);
    }

    public static string KindLabel(string kind)
    {
        if (kind == "type") return "类型";
        if (kind == "size") return "大小";
        if (kind == "time") return "修改时间";
        if (kind == "recent") return "最近";
        return "名称";
    }

    public static string Label(SortMode m)
    {
        return "排序：" + KindLabel(m.Kind) + (m.Desc ? " ↓" : " ↑");
    }

    public static string ShortLabel(SortMode m)
    {
        return KindLabel(m.Kind) + (m.Desc ? " ↓" : " ↑");
    }

    public static int Compare(FileItem a, FileItem b, SortMode m)
    {
        if (a == null || b == null) return 0;
        // v83: 「最近」是时间轴视角，不按文件夹分组，否则永远只有文件夹排前面
        if (m.Kind != "recent" && a.IsDir != b.IsDir) return a.IsDir ? -1 : 1;   // 文件夹永远在前
        int r;
        switch (m.Kind)
        {
            case "type":
                {
                    string ea = a.IsDir ? "" : System.IO.Path.GetExtension(a.Path).ToLowerInvariant();
                    string eb = b.IsDir ? "" : System.IO.Path.GetExtension(b.Path).ToLowerInvariant();
                    r = string.CompareOrdinal(ea, eb);
                    if (r == 0) r = Core.NaturalCompare(a.DisplayName ?? "", b.DisplayName ?? "");
                    break;
                }
            case "size":
                r = SizeOf(a).CompareTo(SizeOf(b));
                if (r == 0) r = Core.NaturalCompare(a.DisplayName ?? "", b.DisplayName ?? "");
                break;
            case "time":
            case "recent":
                r = TimeOf(a).CompareTo(TimeOf(b));
                if (r == 0) r = Core.NaturalCompare(a.DisplayName ?? "", b.DisplayName ?? "");
                break;
            default:
                r = Core.NaturalCompare(a.DisplayName ?? "", b.DisplayName ?? "");
                break;
        }
        if (m.Desc) r = -r;
        return r;
    }

    static long SizeOf(FileItem it)
    {
        try { return it.IsDir ? 0 : new FileInfo(it.Path).Length; } catch { return 0; }
    }

    static DateTime TimeOf(FileItem it)
    {
        try { return it.IsDir ? Directory.GetLastWriteTimeUtc(it.Path) : File.GetLastWriteTimeUtc(it.Path); } catch { return DateTime.MinValue; }
    }
}
