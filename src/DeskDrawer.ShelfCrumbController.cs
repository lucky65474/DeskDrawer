// v182-crumbctl: 收纳页面包屑 / 标题 / 搜索提示文本（从 Part.Cards.cs 拆出的 L4 控制器，纯壳控制器化）
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

sealed class ShelfCrumbController
{
    IShelfCrumbHost _h;
    internal ShelfCrumbController(IShelfCrumbHost h) { _h = h; }

    internal void UpdateMultiVisual()
        {
            // v76.5: multi-select button was removed in v22 (gesture + check badge instead),
            // so there is no control left to refresh here.
        }

    internal void UpdateShelfTitle()
        {
            if (_h.ShelfTitle == null) return;
            if (_h.Tab != 2)
            {
                if (_h.ShelfHead != null) _h.ShelfHead.Visibility = Visibility.Collapsed;
                _h.ShelfTitle.Visibility = Visibility.Collapsed;
                return;
            }
            string root = _h.ShelfPath;
            string name = "全部收纳";
            string full = root;
            if (_h.ShelfDir != null && !string.Equals(_h.ShelfDir, root, StringComparison.OrdinalIgnoreCase))
            {
                name = System.IO.Path.GetFileName(_h.ShelfDir);
                if (string.IsNullOrEmpty(name)) name = "收纳盒";
                full = _h.ShelfDir;
            }
            bool open = false;
            foreach (FileItem it in _h.Items)
                if (it.IsDir && it.Path != null && string.Equals(it.Path, full, StringComparison.OrdinalIgnoreCase)) { open = true; break; }
            _h.ShelfTitle.Text = open ? "" : "（双击文件夹可进入下一层）";
            _h.ShelfTitle.ToolTip = full;
            if (_h.ShelfHead != null) _h.ShelfHead.Visibility = Visibility.Visible;
            if (_h.ShelfUp != null)
                _h.ShelfUp.Visibility = (_h.ShelfDir != null && !string.Equals(_h.ShelfDir, root, StringComparison.OrdinalIgnoreCase))
                    ? Visibility.Visible : Visibility.Collapsed;
            _h.ShelfTitle.Visibility = Visibility.Visible;
            BuildCrumb(root, full);
        }

    /// <summary>面包屑：全部收纳 › 学习 › 第5章；可点跳级，也可把卡片拖到某一级存进去。</summary>
    internal void BuildCrumb(string root, string full)
        {
            if (_h.Crumb == null) return;
            _h.Crumb.Children.Clear();
            List<string> chain = new List<string>();
            string cur = full;
            int guard = 0;
            while (cur != null && cur.Length > 0 && guard++ < 32)
            {
                chain.Insert(0, cur);
                if (string.Equals(cur, root, StringComparison.OrdinalIgnoreCase)) break;
                if (!cur.StartsWith(root, StringComparison.OrdinalIgnoreCase)) break;
                cur = System.IO.Path.GetDirectoryName(cur.TrimEnd('\\'));
                if (string.IsNullOrEmpty(cur)) cur = root;
            }
            if (chain.Count == 0) chain.Add(root);
            for (int i = 0; i < chain.Count; i++)
            {
                string dir2 = chain[i];
                bool last = i == chain.Count - 1;
                string label2 = string.Equals(dir2, root, StringComparison.OrdinalIgnoreCase)
                    ? "全部收纳" : System.IO.Path.GetFileName(dir2);
                if (string.IsNullOrEmpty(label2)) label2 = "收纳盒";
                if (i > 0) _h.Crumb.Children.Add(Ui.Icon("\uE76C", 14, Ui.Br(LegacyHex.X5E6E86)));
                TextBlock tb = Ui.Txt(label2, Ui.FsLabel,
                    Ui.Br(last ? LegacyHex.XE9F0FF : LegacyHex.XABBDD6),
                    last ? FontWeights.SemiBold : FontWeights.Normal);
                tb.Margin = new Thickness(5, 0, 5, 0);
                tb.Cursor = last ? Cursors.Arrow : Cursors.Hand;
                tb.ToolTip = dir2 + (last ? "" : "\n点一下进入这一层；把卡片拖到名字上 = 存进这一层");
                if (!last)
                {
                    string target = dir2;
                    TextBlock t2 = tb;
                    tb.MouseLeftButtonUp += delegate { _h.ShelfDir = target; _h.Refresh(); };
                    tb.AllowDrop = true;
                    tb.DragOver += delegate(object s1, System.Windows.DragEventArgs e)
                    {
                        if (e.Data.GetDataPresent(_h.DragKeysFormat) || e.Data.GetDataPresent(DataFormats.FileDrop))
                        {
                            e.Effects = DragDropEffects.Move;
                            t2.Foreground = Ui.Br(LegacyHex.X7FB4FF);
                        }
                        else e.Effects = DragDropEffects.None;
                        e.Handled = true;
                    };
                    tb.DragLeave += delegate { t2.Foreground = Ui.Br(LegacyHex.XABBDD6); };
                    tb.Drop += delegate(object s1, System.Windows.DragEventArgs e)
                    {
                        string[] keys = null;
                        if (e.Data.GetDataPresent(_h.DragKeysFormat)) keys = e.Data.GetData(_h.DragKeysFormat) as string[];
                        else if (e.Data.GetDataPresent(DataFormats.FileDrop)) keys = e.Data.GetData(DataFormats.FileDrop) as string[];
                        int nn = 0;
                        if (keys != null)
                            foreach (string k in keys)
                            {
                                try
                                {
                                    if (target.StartsWith(k + "\\", StringComparison.OrdinalIgnoreCase)) continue;
                                }
                                catch (Exception __ex) { Log.Swallow(__ex); }
                                if (_h.MoveTo(k, target)) nn++;
                            }
                        Log.Write("drop to crumb " + nn + " -> " + target);
                        _h.ShelfDir = target;
                        _h.Refresh();
                        e.Handled = true;
                    };
                }
                _h.Crumb.Children.Add(tb);
            }
        }

    /// <summary>收纳页的上一层目录；已经在根就返回 null</summary>
    internal string ParentDir(string dir)
        {
            string root = _h.ShelfPath;
            if (dir == null) return null;
            if (string.Equals(dir, root, StringComparison.OrdinalIgnoreCase)) return null;
            string par = null;
            try { par = System.IO.Path.GetDirectoryName(dir.TrimEnd('\\')); }
            catch { return null; }
            if (string.IsNullOrEmpty(par)) return root;
            if (!par.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return root;
            return par;
        }

    internal void UpdateHint()
        {
            if (_h.Hint == null || _h.Search == null) return;
            string q = _h.Search.Text == null ? "" : _h.Search.Text.Trim();
            _h.Hint.Visibility = (q.Length == 0) ? Visibility.Visible : Visibility.Collapsed;
        }
}
