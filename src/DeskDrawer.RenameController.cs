// v158: 重命名控制器（L4，只经 IRenameHost 访问装配壳）。
// 原 DrawerWindow.Part.Rename.cs 的双重命名层（底部覆盖层 / 卡片内联编辑）、批量重命名逻辑整体搬入；
// DrawerWindow 侧只保留字段声明、同签名转发壳与 IRenameHost 宿主实现。
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

sealed class RenameController
{
    readonly IRenameHost _h;

    internal RenameController(IRenameHost h)
    {
        _h = h;
    }

    internal void BeginRename(FileItem it)
    {
        if (it == null || _h.RenameEdit == null || _h.RenameOverlay == null) return;
        _h.RenameItem = it;
        _h.RenameEdit.Text = it.Name;
        _h.RenameOverlay.Visibility = Visibility.Visible;
        _h.PostToUiInput(delegate
        {
            try { _h.ActivateWindow(); _h.RenameEdit.Focus(); _h.RenameEdit.SelectAll(); } catch (Exception __ex) { Log.Swallow(__ex); }
        });
    }

    internal void HideRename()
    {
        _h.RenameOverlay.Visibility = Visibility.Collapsed;
        _h.RenameItem = null;
    }

    internal void CommitRename()
    {
        if (_h.RenameItem == null) { HideRename(); return; }
        FileItem it = _h.RenameItem;
        string n = (_h.RenameEdit.Text ?? "").Trim();
        HideRename();
        if (n.Length == 0 || n == it.Name) { _h.RefreshPending = false; return; }
        try
        {
            string dst = TryRename(it, n);
            if (dst != null) Log.Write("rename ok " + it.Path + " -> " + dst);
            _h.Refresh();
        }
        catch (Exception ex)
        {
            Log.Write("rename " + it.Path + " " + ex.Message);
            _h.ShowWarn("重命名失败", ex.Message);
        }
    }

    internal void CancelPendingRename()
    {
        try { if (_h.RenameDelay != null) _h.RenameDelay.Stop(); } catch (Exception __ex) { Log.Swallow(__ex); }
        _h.RenameDelay = null;
        _h.RenamePending = null;
    }

    static bool HasInvalidName(string n)
    {
        if (string.IsNullOrEmpty(n)) return true;
        if (n.IndexOfAny(new char[] { '\\', '/', ':', '*', '?', '"', '<', '>', '|' }) >= 0) return true;
        if (n == "." || n == "..") return true;
        if (n.EndsWith(" ") || n.EndsWith(".")) return true;
        return false;
    }

    internal string CommitInlineRename()
    {
        string renamingKey = _h.RenamingKey;
        if (renamingKey == null || _h.RenameBusy) return null;
        string n = (RenameBoxText() ?? "").Trim();
        string key = renamingKey;
        FileItem it = _h.FindItem(key);
        if (it == null) { _h.RenamingKey = null; _h.RefreshPending = false; EndInlineVisual(key, null); return null; }
        if (n.Length == 0) { InlineError("名字不能为空"); return null; }
        if (HasInvalidName(n)) { InlineError("名字里有不能用的字符"); return null; }
        if (n == it.Name) { _h.RenamingKey = null; _h.RefreshPending = false; EndInlineVisual(key, null); return null; }
        _h.RenameBusy = true;
        string result = null;
        try
        {
            _h.RenamingKey = null;
            try
            {
                TextBox eb;
                if (_h.InlineEdits.TryGetValue(key, out eb) && eb != null) eb.Visibility = Visibility.Collapsed;
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
            if (_h.RenameBox != null) _h.RenameBox.Visibility = Visibility.Collapsed;
            TextBlock nb;
            if (_h.NameBlocks.TryGetValue(key, out nb) && nb != null) nb.Visibility = Visibility.Visible;
            if (_h.WbNameBlocks.TryGetValue(key, out nb) && nb != null) nb.Visibility = Visibility.Visible;
            TextBox ebHost;
            if (_h.InlineEdits.TryGetValue(key, out ebHost) && ebHost != null && ebHost.Tag is FrameworkElement)
                ((FrameworkElement)ebHost.Tag).Visibility = Visibility.Visible;
            result = TryRename(it, n);
        }
        catch (Exception ex)
        {
            Log.Write("rename fail " + it.Path + " " + ex.Message);
            _h.ShowWarn("重命名失败", ex.Message);
            result = null;
        }
        finally { _h.RenameBusy = false; }
        _h.RefreshPending = false;
        if (result != null)
        {
            Log.Write("rename ok " + it.Path + " -> " + result);
            _h.PendingSelectPath = result;
        }
        _h.Refresh();
        TextBlock count = _h.CountText;
        if (result != null && count != null) count.Text = "已重命名为 " + Path.GetFileName(result);
        return result;
    }

    void InlineError(string msg)
    {
        TextBox prompt = _h.RenamePrompt;
        if (_h.RenameBox != null && _h.RenameBox.Visibility == Visibility.Visible && prompt != null)
        {
            prompt.BorderBrush = Ui.Br(LegacyHex.XFF6B6B);
            try
            {
                prompt.Focus();
                string ss = Path.GetFileNameWithoutExtension(prompt.Text ?? "");
                prompt.Select(0, ss.Length);
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
        }
        TextBox box;
        string rk = _h.RenamingKey;
        if (rk != null && _h.InlineEdits.TryGetValue(rk, out box) && box != null)
        {
            box.BorderBrush = Ui.Br(LegacyHex.XFF6B6B);
            try { box.Focus(); box.SelectAll(); } catch (Exception __ex) { Log.Swallow(__ex); }
        }
        TextBlock count = _h.CountText;
        if (count != null) count.Text = msg;
    }

    internal void BeginInlineRename(FileItem it)
    {
        if (it == null) return;
        _h.HoverDockCancel();   // v114-hover-dock: 进入内联重命名取消悬停位移
        if (_h.RenameItem != null) HideRename();
        if (it.Virtual != null || string.IsNullOrEmpty(it.Path)) { BeginRename(it); return; }
        _h.RenamingKey = it.Key;
        _h.RefreshPending = false;
        _h.PendingRenamePath = null;
        TextBlock nm;
        if (_h.NameBlocks.TryGetValue(it.Key, out nm) && nm != null) nm.Visibility = Visibility.Collapsed;
        if (_h.WbNameBlocks.TryGetValue(it.Key, out nm) && nm != null) nm.Visibility = Visibility.Collapsed;
        TextBox edit;
        if (_h.InlineEdits.TryGetValue(it.Key, out edit) && edit != null && edit.Tag is FrameworkElement)
            ((FrameworkElement)edit.Tag).Visibility = Visibility.Collapsed;
        if (_h.RenameBox != null) _h.RenameBox.Visibility = Visibility.Collapsed;
        // v312: 卡片内原地编辑——不再弹出卡片外的悬浮 RenameBox
        Log.Write("rename inline " + it.Name);
        BeginInlineFocus(it.Key);
    }

    internal void RenameSelectedInline()
    {
        if (_h.RenamingKey != null || _h.RenameItem != null) return;
        TextBlock count = _h.CountText;
        int selCount = _h.Sel.Count;
        if (selCount == 0) { if (count != null) count.Text = "先点选一个文件或文件夹再按 " + KeyMap.Display(_h.Settings != null ? _h.Settings.GetShortcut(KeyMap.Rename) : KeyMap.DefaultOf(KeyMap.Rename)); return; }
        if (selCount > 1) { if (count != null) count.Text = "一次只能改一个名字，先只选一个"; return; }
        string k = null;
        foreach (string x in _h.Sel) { k = x; break; }
        if (k == null) return;
        FileItem it = _h.FindItem(k);
        if (it == null) return;
        BeginInlineRename(it);
    }

    void ShowRenameBox(FileItem it)
    {
        if (it == null) return;
        if (_h.RenameBox == null || _h.RenamePrompt == null) { BeginInlineFocus(it.Key); return; }
        Grid grid = _h.Grid;
        if (grid == null) return;
        _h.RenamingKey = it.Key;
        _h.RefreshPending = false;
        _h.PendingRenamePath = null;
        _h.RenamePrompt.BorderBrush = Ui.Br(LegacyHex.X7FB4FF);
        _h.RenamePrompt.Text = it.DisplayName;
        _h.RenameBox.Width = Math.Max(260, Math.Min(400, grid.ActualWidth - 8));
        Panel.SetZIndex(_h.RenameBox, _h.WbOpen ? 210 : 120);
        _h.RenameBox.Visibility = Visibility.Visible;
        _h.RenameBox.Measure(new Size(_h.RenameBox.Width, double.PositiveInfinity));
        PositionRenameBox(it);
        UpdateRenameCounter();
        _h.PostToUiIdle(delegate
        {
            try
            {
                _h.ActivateWindow();
                TextBox prompt = _h.RenamePrompt;
                Border box = _h.RenameBox;
                if (prompt == null || box == null) return;
                prompt.Focus();
                Keyboard.Focus(prompt);
                if (!it.IsDir)
                {
                    string stem = Path.GetFileNameWithoutExtension(prompt.Text ?? "");
                    prompt.Select(0, stem.Length);
                    prompt.ScrollToHome();
                }
                else { prompt.SelectAll(); prompt.ScrollToHome(); }
                Log.Write("rename box " + it.Name + " vis=" + box.Visibility + " sel=" + prompt.SelectionLength + " w=" + box.ActualWidth);
            }
            catch (Exception ex) { Log.Write("rename box " + ex.Message); }
        });
    }

    void PositionRenameBox(FileItem it)
    {
        Border box = _h.RenameBox;
        Grid grid = _h.Grid;
        if (box == null || grid == null) return;
        double gw = grid.ActualWidth > 0 ? grid.ActualWidth : 420;
        double rw = box.Width > 0 ? box.Width : 400;
        double rh = box.ActualHeight > 0 ? box.ActualHeight : 92;
        double left = (gw - rw) / 2;
        double top = 12;
        Border card = null;
        if (it != null) _h.Cards.TryGetValue(it.Key, out card);
        if (card == null && it != null && _h.WbOpen) _h.WbTiles.TryGetValue(it.Key, out card);
        if (card != null)
        {
            try
            {
                Point pt = card.TranslatePoint(new Point(0, 0), grid);
                double cw = card.ActualWidth > 0 ? card.ActualWidth : 84;
                double ch = card.ActualHeight > 0 ? card.ActualHeight : 96;
                left = pt.X + cw / 2 - rw / 2;
                top = pt.Y - rh - 8;
                if (top < 4) top = pt.Y + ch + 8;
            }
            catch (Exception __ex) { Log.Swallow(__ex); }
        }
        if (left < 4) left = 4;
        if (left + rw > gw - 4) left = Math.Max(4, gw - rw - 4);
        if (top < 4) top = 4;
        box.Margin = new Thickness(left, top, 0, 0);
    }

    internal void UpdateRenameCounter()
    {
        TextBlock counter = _h.RenameCounter;
        TextBox prompt = _h.RenamePrompt;
        if (counter == null || prompt == null) return;
        int n = (prompt.Text ?? "").Length;
        counter.Text = n + "/255";
        counter.Foreground = Ui.Br(n > 200 ? LegacyHex.XFF8A8A : LegacyHex.X9AABC4);
    }

    string RenameBoxText()
    {
        Border box = _h.RenameBox;
        TextBox prompt = _h.RenamePrompt;
        if (box != null && box.Visibility == Visibility.Visible && prompt != null) return prompt.Text;
        TextBox inline;
        string rk = _h.RenamingKey;
        if (rk != null && _h.InlineEdits.TryGetValue(rk, out inline) && inline != null) return inline.Text;
        return null;
    }

    internal void BeginInlineFocus(string key)
    {
        _h.PostToUiIdle(delegate
        {
            try
            {
                TextBox b;
                if (!_h.InlineEdits.TryGetValue(key, out b) || b == null)
                {
                    Log.Write("rename focus missing edit " + key);
                    if (_h.RenamingKey == key) { _h.RenamingKey = null; EndInlineVisual(key, null); }
                    return;
                }
                _h.ActivateWindow();
                b.Visibility = Visibility.Visible;
                b.BorderBrush = Ui.Br(LegacyHex.X7FB4FF);
                FileItem fi = _h.FindItem(key);
                if (fi != null) b.Text = fi.DisplayName;
                b.Focus();
                Keyboard.Focus(b);
                // Windows 桌面语义：重命名文件只选中主名、保留扩展名；文件夹全选
                if (fi != null && !fi.IsDir && !string.IsNullOrEmpty(b.Text))
                {
                    string stem = Path.GetFileNameWithoutExtension(b.Text);
                    if (!string.IsNullOrEmpty(stem)) b.Select(0, stem.Length);
                    else b.SelectAll();
                }
                else b.SelectAll();
                b.ScrollToHome();
            }
            catch (Exception ex) { Log.Write("rename focus " + ex.Message); }
        });
    }

    internal void EndInlineVisual(string key, string restoreKey)
    {
        if (_h.RenameBox != null) _h.RenameBox.Visibility = Visibility.Collapsed;
        if (key != null)
        {
            TextBox box;
            if (_h.InlineEdits.TryGetValue(key, out box) && box != null)
            {
                box.Visibility = Visibility.Collapsed;
                if (box.Tag is FrameworkElement) ((FrameworkElement)box.Tag).Visibility = Visibility.Visible;
            }
            TextBlock nm;
            if (_h.NameBlocks.TryGetValue(key, out nm) && nm != null) nm.Visibility = Visibility.Visible;
            if (_h.WbNameBlocks.TryGetValue(key, out nm) && nm != null) nm.Visibility = Visibility.Visible;
        }
        if (restoreKey != null)
        {
            TextBlock nm;
            if (_h.NameBlocks.TryGetValue(restoreKey, out nm) && nm != null) nm.Visibility = Visibility.Visible;
            if (_h.WbNameBlocks.TryGetValue(restoreKey, out nm) && nm != null) nm.Visibility = Visibility.Visible;
            TextBox box;
            if (_h.InlineEdits.TryGetValue(restoreKey, out box) && box != null)
            {
                box.Visibility = Visibility.Visible;
                box.BorderBrush = Ui.Br(LegacyHex.X7FB4FF);
                if (box.Tag is FrameworkElement) ((FrameworkElement)box.Tag).Visibility = Visibility.Collapsed;
            }
        }
    }

    internal void CancelInlineRename(bool refreshIfPending)
    {
        string k = _h.RenamingKey;
        _h.RenamingKey = null;
        if (k != null) EndInlineVisual(k, null);
        else EndInlineVisual(null, null);
        bool doRefresh = refreshIfPending && _h.RefreshPending;
        _h.RefreshPending = false;
        if (doRefresh) _h.Refresh();
    }

    string TryRename(FileItem it, string n)
    {
        if (it == null || it.Virtual != null) return null;
        if (HasInvalidName(n)) return null;
        string dir = Path.GetDirectoryName(it.Path);
        if (string.IsNullOrEmpty(dir)) return null;
        string ext = it.IsDir ? "" : Path.GetExtension(it.Path);
        string finalName = n;
        if (!it.IsDir && ext.Length > 0 && Path.GetExtension(finalName).Length == 0) finalName += ext;
        string dst = Path.Combine(dir, finalName);
        if (string.Equals(dst, it.Path, StringComparison.OrdinalIgnoreCase)) return null;
        if (it.IsDir)
        {
            if (Directory.Exists(dst))
            {
                string alt = Path.GetFileName(PathUtil.UniquePath(dir, finalName));
                if (MessageBox.Show(_h.OwnerWindow, "「" + finalName + "」已经存在。\n\n自动改名为「" + alt + "」？", "重命名", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return null;
                dst = PathUtil.UniquePath(dir, finalName);
            }
            Directory.Move(it.Path, dst);
        }
        else
        {
            if (File.Exists(dst))
            {
                if (MessageBox.Show(_h.OwnerWindow, "「" + finalName + "」已经存在。\n\n用新的替换它吗？", "重命名", MessageBoxButton.OKCancel, MessageBoxImage.Warning) != MessageBoxResult.OK) return null;
                File.Delete(dst);
            }
            File.Move(it.Path, dst);
        }
        Tags.Move(it.Path, dst);
        Classify.MoveOverride(_h.Settings, it.Path, dst);
        CanvasStore.MigrateKey(it.Path, dst);   // v136: 改名后画布分组跟随
        UndoRec rec = new UndoRec();
        rec.Label = "重命名「" + Path.GetFileName(it.Path) + "」";
        rec.From.Add(it.Path);
        rec.To.Add(dst);
        List<UndoRec> undo = _h.Undo;
        undo.Add(rec);
        while (undo.Count > 20) undo.RemoveAt(0);
        return dst;
    }

    internal void BatchRename()
    {
        List<FileItem> items = _h.SelectedItems();
        if (items.Count < 2) { _h.ShowWarn("批量重命名", "先选中至少两项再批量改名。"); return; }
        List<FileItem> copy = new List<FileItem>(items);
        // 直接在抽屉窗口内开覆盖层：不做子窗口，避免鼠标捕获/激活被抽屉抢走
        _h.ShowBatchRename(copy, ApplyBatchRenamePlan);
    }

    void ApplyBatchRenamePlan(List<KeyValuePair<string, string>> plan)
    {
        if (plan == null || plan.Count == 0) return;
        int ok = 0, fail = 0;
        string first = "";
        foreach (KeyValuePair<string, string> pair in plan)
        {
            try
            {
                string src = pair.Key, dst = pair.Value;
                if (string.Equals(src, dst, StringComparison.OrdinalIgnoreCase)) continue;
                if (Directory.Exists(src)) Directory.Move(src, dst);
                else File.Move(src, dst);
                ok++;
                if (first.Length == 0) first = Path.GetFileName(src) + " -> " + Path.GetFileName(dst);
            }
            catch { fail++; }
        }
        Log.Write("brename n=" + plan.Count + " ok=" + ok + " fail=" + fail + " first=" + first);
        _h.ClearSelection();
        _h.Refresh();
        if (fail > 0)
            MessageBox.Show(_h.OwnerWindow, "完成：" + ok + " 项改名成功，" + fail + " 项失败（可能被占用或权限不足）。", "批量重命名", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    internal void RenameItem(FileItem it)
    {
        BeginInlineRename(it);
    }
}
