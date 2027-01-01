using System;
using System.Windows;
using System.Windows.Media;

/// <summary>v214: WPF 视觉/逻辑树纯工具（L1），不依赖任何业务类型。</summary>
static class WpfTree
{
    /// <summary>child 是否在 parent 的视觉树或逻辑树下（上溯最多 64 层，异常吞掉返回 false）。</summary>
    internal static bool IsAncestorOf(DependencyObject parent, DependencyObject child)
    {
        try
        {
            DependencyObject d = child;
            int guard = 0;
            while (d != null && guard++ < 64)
            {
                if (ReferenceEquals(d, parent)) return true;
                DependencyObject p = null;
                try { p = VisualTreeHelper.GetParent(d); } catch (Exception __ex) { Log.Swallow(__ex); }
                if (p == null) { try { p = LogicalTreeHelper.GetParent(d); } catch (Exception __ex) { Log.Swallow(__ex); } }
                d = p;
            }
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        return false;
    }
}
