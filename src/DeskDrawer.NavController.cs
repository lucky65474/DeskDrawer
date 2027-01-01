// v157: 键盘导航控制器（L4，只经 INavHost 访问装配壳）。
// v224: 方向键移动/焦点卡片已删除；负责回车打开、删除；卡片鼠标按下/抬起/拖动仍留在壳的 Part.Nav.cs。
using System;
using System.Collections.Generic;
using System.Windows.Controls;
using System.Windows.Input;

sealed class NavController
{
    readonly INavHost _h;

    internal NavController(INavHost h)
    {
        _h = h;
    }

    internal int NavIndex()
    {
        string navKey = _h.NavKey;
        if (navKey != null)
        {
            for (int i = 0; i < _h.ItemCount; i++)
            {
                if (string.Equals(_h.ItemAt(i).Key, navKey, StringComparison.Ordinal)) return i;
            }
        }
        foreach (string k in _h.SelectedKeys)
        {
            for (int i = 0; i < _h.ItemCount; i++)
            {
                if (string.Equals(_h.ItemAt(i).Key, k, StringComparison.Ordinal)) return i;
            }
        }
        return -1;
    }

    internal FileItem NavItem()
    {
        int i = NavIndex();
        if (i < 0 || i >= _h.ItemCount) return null;
        return _h.ItemAt(i);
    }

    internal void NavOpen()
    {
        FileItem it = NavItem();
        if (it == null) { Log.Write("nav open none"); return; }
        string shelf = _h.ShelfPath;
        if (it.IsDir && _h.Tab == 2 && it.Path != null && shelf != null
            && it.Path.StartsWith(shelf, StringComparison.OrdinalIgnoreCase))
        {
            _h.OpenShelfDir(it.Path);
            Log.Write("nav open dir " + it.Name);
            return;
        }
        Log.Write("nav open " + it.DisplayName);
        ShellOpen.OpenItem(it);
    }

    internal void NavDelete()
    {
        if (_h.SelectedCount > 1) { _h.DeleteSelection(); return; }
        FileItem it = NavItem();
        if (it == null) { Log.Write("nav del none"); return; }
        if (it.Virtual != null) return;
        _h.DeleteItem(it);
    }

}
