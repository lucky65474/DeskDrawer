using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;

partial class DrawerWindow
{

    ConvertController _convertCtl;
    ConvertController ConvertCtl { get { if (_convertCtl == null) _convertCtl = new ConvertController(this); return _convertCtl; } }
    ContextMenu MakeConvertMenu(List<FileItem> items) { return ConvertCtl.MakeConvertMenu(items); }
}
