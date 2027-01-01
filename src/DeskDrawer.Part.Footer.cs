using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// v74c 底栏收尾：确认条里的小按钮 + 「···」低频菜单（v191 迁入 FooterChromeController，本文件仅剩壳字段与转发）
partial class DrawerWindow
{
    List<FileItem> _moveAllPending;

    void OpenTopMoreMenu(Border anchor) { FooterChromeCtl.OpenTopMoreMenu(anchor); }
}
