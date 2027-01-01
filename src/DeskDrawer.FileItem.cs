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


class FileItem
{
    public string Path;
    public string Name;
    public bool IsDir;
    public string Virtual;
    public string Key;              // 唯一标识：真实项=Path，虚拟项="::"+Name（虚拟项 Path 都是空串，不能当键）

    // v67: 枚举时顺手带回的元数据，避免每次重建都为每张卡片重新 stat
    public bool MetaLoaded;
    public string PyCache;   // v251-perf: 拼音首字母缓存（HitQuery 用）
    public long SizeBytes = -1;     // 文件字节数；目录/未知 = -1
    public DateTime Created = DateTime.MinValue;
    public DateTime Modified = DateTime.MinValue;

    public FileItem(string path, bool isDir)
    {
        Path = path;
        IsDir = isDir;
        Key = path;
        Name = System.IO.Path.GetFileName(path);
        if (!isDir && Name.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
        {
            Name = Name.Substring(0, Name.Length - 4);
        }
    }

    public static FileItem MakeVirtual(string name, string target)
    {
        FileItem f = new FileItem("", true);
        f.Name = name;
        f.Virtual = target;
        f.Key = "::" + name;
        return f;
    }

    public string DisplayName
    {
        // v131 Shell v2：快捷方式 .url/.lnk 不显示扩展名（完整名称仍在 ToolTip / 预览 / 重命名里）
        get { return CardLabel.ShortcutDisplayName(Name); }
    }
}
