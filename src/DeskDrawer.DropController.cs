using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

/// <summary>v165: 外部/内部拖放辅助控制器（L4）：落点预告、落点解析、拖拽标签悬停与文件夹悬停张开、窗口 Drop 落盘、虚拟文件（FileGroupDescriptor/FileContents）解析。事件入口、鼠标钩子与共享字段留在装配壳，经 IDropHost 进出。</summary>
sealed class DropController
{
    readonly IDropHost _h;
    string _lastDragFormats = "";

    internal DropController(IDropHost h) { _h = h; }

    /// <summary>外部拖入时的落点预告：落点变了才提示，且 350ms 内不重复弹（拖拽时不再闪烁）</summary>
    internal void DropHint(string label)
    {
        try
        {
            if (string.IsNullOrEmpty(label)) return;
            if (string.Equals(_h.DropHintLast, label, StringComparison.Ordinal)) return;
            _h.DropHintLast = label;
            double gap = (DateTime.Now - _h.HintAt).TotalMilliseconds;
            if (gap >= 350)
            {
                _h.HintAt = DateTime.Now;
                _h.HintPending = null;
                bool recycle = label.IndexOf("回收站", StringComparison.Ordinal) >= 0;
                string sub = recycle
                    ? ("松手即移入回收站，" + UndoLabel() + " 可还原")
                    : "按住 Ctrl 才是复制";
                _h.ShowDropDock("松开即放入 → " + label, sub, recycle);
                return;
            }
            _h.HintPending = label;   // 太急：先记下，等节流窗口过去再补弹最新落点
            if (_h.HintTimer == null)
            {
                _h.HintTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(360) };
                _h.HintTimer.Tick += delegate
                {
                    DispatcherTimer t = _h.HintTimer;
                    if (t != null) t.Stop();
                    if (_h.HintPending == null) return;
                    string latest = _h.HintPending;
                    _h.HintPending = null;
                    if (!string.Equals(latest, _h.DropHintLast, StringComparison.Ordinal)) return;
                    _h.HintAt = DateTime.Now;
                    bool recycle = latest.IndexOf("回收站", StringComparison.Ordinal) >= 0;
                    string sub = recycle
                        ? ("松手即移入回收站，" + UndoLabel() + " 可还原")
                        : "按住 Ctrl 才是复制";
                    _h.ShowDropDock("松开即放入 → " + latest, sub, recycle);
                };
            }
            _h.HintTimer.Stop();
            _h.HintTimer.Start();
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

    internal void Window_DragOver(object s, DragEventArgs e)
    {
        try { DragOverCore(e); }
        catch (Exception ex)
        {
            Log.Write("dragover err " + ex.GetType().Name + ": " + ex.Message + " @ " + Log.Flat(ex.StackTrace));
            try { e.Effects = DragDropEffects.Copy; } catch (Exception __ex) { Log.Swallow(__ex); }
        }
    }

    void DragOverCore(DragEventArgs e)
    {
        if (_h.WbOpen) { _h.WbDragOver(e); return; }   // v132: 工作台只接受拖入收纳盒
        string fmts = "";
        try { fmts = string.Join("|", e.Data.GetFormats()); } catch (Exception __ex) { Log.Swallow(__ex); }
        if (fmts.Length > 0 && fmts != _lastDragFormats)
        {
            _lastDragFormats = fmts;
            Log.Write("drag formats [" + fmts + "] allowed=" + e.AllowedEffects);
        }
        bool files = e.Data.GetDataPresent(DataFormats.FileDrop);
        bool virt = HasVirtualFiles(e.Data);
        if (!files && !virt)
        {
            e.Effects = DragDropEffects.None;
            e.Handled = true;
            return;
        }
        e.Effects = PickDropEffect(e);
        if (!_h.SelfDrag) _h.Grace(60000);   // v101b: 自己拖自己时别挂 60s 宽限
        _h.LastDragOverAt = Environment.TickCount;
        _h.HandleDragAutoScroll(e);
        _h.UpdateTabHover(e);
        MaybeSpringCard(e.OriginalSource as DependencyObject);
        if (!_h.OverBin) DropHint(_h.ShortDirOf(DropTargetDir()));
        e.Handled = true;
    }

    internal static bool HasVirtualFiles(IDataObject data)
    {
        return data.GetDataPresent("FileGroupDescriptorW") || data.GetDataPresent("FileGroupDescriptor");
    }

    internal static DragDropEffects PickDropEffect(System.Windows.DragEventArgs e)
    {
        return PickDropEffectCore((e.KeyStates & DragDropKeyStates.ControlKey) != 0, e.AllowedEffects);
    }

    internal static DragDropEffects PickDropEffectCore(bool ctrl, DragDropEffects allowed)
    {
        DragDropEffects want;
        if (ctrl && (allowed & DragDropEffects.Copy) != DragDropEffects.None) want = DragDropEffects.Copy;
        else want = allowed & (DragDropEffects.Move | DragDropEffects.Copy);
        if (want == DragDropEffects.None) want = DragDropEffects.Copy;
        return want;
    }

    internal void StopDragAids()
    {
        try
        {
            _h.LastDragOverAt = 0;
            DispatcherTimer t = _h.DragScrollTimer;
            if (t != null) t.Stop();
            _h.DragScrollDy = 0;
            _h.CancelTabHover();
            DispatcherTimer ht = _h.HintTimer;
            if (ht != null) ht.Stop();
            _h.HintPending = null;
            _h.DropHintLast = null;
            _h.HideDropDock();
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
    }

    internal void TabHoverTick()
    {
        try
        {
            Border bh = _h.TabHoverBorder;
            int idx = _h.TabHoverIdx;
            if (bh == null || idx < 0) { _h.CancelTabHover(); return; }
            double ms = (DateTime.Now - _h.TabHoverStart).TotalMilliseconds;
            if (ms >= 400)
            {
                _h.CancelTabHover();
                _h.SetTab(idx);
                Log.Write("drag tab switch -> " + idx);
                return;
            }
            byte a = (byte)(14 + (0x33 - 14) * Math.Min(1.0, ms / 400.0));
            bh.Background = Ui.Br("#" + a.ToString("X2") + "FFFFFF");
        }
        catch { _h.CancelTabHover(); }
    }

    internal void Window_Drop(object s, DragEventArgs e)
    {
        try { DropCore(e); }
        catch (Exception ex) { Log.Write("drop err " + ex.GetType().Name + ": " + ex.Message + " @ " + Log.Flat(ex.StackTrace)); }
    }

    void DropCore(DragEventArgs e)
    {
        if (_h.WbOpen) { _h.WbDropHandle(e); return; }   // v132: 工作台只接受拖入收纳盒
        if (_h.SelfDrag && e.Data.GetDataPresent(_h.DragKeysFormatKey)) return;   // 只挡自己拖出来的；外部拖入照收
        _h.DropHintLast = null;
        _h.HintPending = null;
        StopDragAids();
        string target = DropTargetDir();
        int n = 0;
        bool move = _h.WantMove(e);
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files != null)
            {
                foreach (string f in files)
                {
                    if (string.IsNullOrEmpty(f)) continue;
                    if (!File.Exists(f) && !Directory.Exists(f)) continue;
                    if (IsSameFolder(f, target)) continue;
                    if (Directory.Exists(f) && target.StartsWith(f.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) continue;
                    if (move ? _h.MoveOne(f, target) : _h.CopyOne(f, target)) n++;
                }
            }
        }
        else if (HasVirtualFiles(e.Data))
        {
            n = DropVirtualFiles(e.Data, target);
        }
        Log.Write("window drop n=" + n + " -> " + target + " move=" + move + " formats=[" + FormatsOf(e.Data) + "]");
        if (n > 0) _h.ShowToast((move ? "已移到 " : "已复制到 ") + "「" + _h.ShortDirOf(target) + "」", 5200, (move ? "移动" : "复制") + " " + n + " 项，已放好");
        _h.GraceSoon();
        if (n > 0)
        {
            _h.ClearCutAfterDrop();
            _h.Refresh();
            TextBlock count = _h.CountText;
            if (count != null) count.Text = "已放入 " + n + " 项 → " + _h.ShortDirNameOf(target);
        }
        e.Handled = true;
    }

    internal void StartSpring(string key)
    {
        StopSpring();
        _h.SpringKey = key;
        DispatcherTimer t = new DispatcherTimer();
        t.Interval = TimeSpan.FromMilliseconds(420);
        t.Tick += delegate
        {
            DispatcherTimer cur = _h.SpringTimer;
            if (cur != null) cur.Stop();
            _h.SpringTimer = null;
            string k = _h.SpringKey;
            _h.SpringKey = null;
            if (string.IsNullOrEmpty(k) || !Directory.Exists(k)) return;
            _h.Tab = 2;
            _h.SetTab(2);
            _h.ShelfDir = k;
            Log.Write("spring into " + k);
            _h.Refresh();
        };
        _h.SpringTimer = t;
        t.Start();
    }

    internal void StopSpring()
    {
        DispatcherTimer t = _h.SpringTimer;
        if (t != null) { t.Stop(); _h.SpringTimer = null; }
        _h.SpringKey = null;
    }

    void MaybeSpringCard(DependencyObject src)
    {
        Border card = BoxSelectionController.UpToCard(src) as Border;
        string key = card == null ? null : card.Tag as string;
        if (key == null || _h.Tab != 2 || !Directory.Exists(key)) { StopSpring(); return; }
        if (string.Equals(key, _h.ShelfDir, StringComparison.OrdinalIgnoreCase)) { StopSpring(); return; }
        if (!string.Equals(_h.SpringKey, key, StringComparison.OrdinalIgnoreCase)) StartSpring(key);
    }

    // 落点：应用/文件页 → 桌面；收纳页 → 当前盒子（停在根页就是收纳根目录）
    string DropTargetDir()
    {
        string d = _h.CurrentDir();
        if (string.IsNullOrEmpty(d) || !Directory.Exists(d))
        {
            Settings s = _h.DropSettings;
            d = _h.Tab == 2 && s != null ? s.ShelfPath : PathUtil.DesktopPath;
        }
        return d;
    }

    internal static bool IsSameFolder(string path, string dir)
    {
        try
        {
            string parent = System.IO.Path.GetDirectoryName(path);
            return parent != null && string.Equals(parent.TrimEnd('\\'), dir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    static string FormatsOf(IDataObject data)
    {
        try { return string.Join("|", data.GetFormats()); }
        catch { return "?"; }
    }

    // 微信（以及 Chromium 系应用）拖文件常常只给「虚拟文件」格式：名字在 FileGroupDescriptorW，
    // 内容在 FileContents（按 lindex 逐项取）。这里把它们真正落盘。
    internal static int DropVirtualFiles(IDataObject data, string targetDir)
    {
        List<string> names;
        List<long> sizes;
        bool wide;
        if (!ReadVirtualDescriptor(data, out names, out sizes, out wide) || names.Count == 0)
        {
            Log.Write("virtual drop: no descriptor formats=[" + FormatsOf(data) + "]");
            return 0;
        }
        int n = 0;
        try { Directory.CreateDirectory(targetDir); } catch (Exception __ex) { Log.Swallow(__ex); }
        for (int i = 0; i < names.Count; i++)
        {
            string name = System.IO.Path.GetFileName(names[i].Trim());
            if (string.IsNullOrEmpty(name)) continue;
            long size = i < sizes.Count ? sizes[i] : -1;
            string dst = PathUtil.UniquePath(targetDir, name);
            if (SaveVirtualFile(data, i, dst, size)) n++;
            else Log.Write("virtual drop: fail #" + i + " " + name);
        }
        Log.Write("virtual drop n=" + n + "/" + names.Count + " -> " + targetDir);
        return n;
    }

    static bool ReadVirtualDescriptor(IDataObject data, out List<string> names, out List<long> sizes, out bool wide)
    {
        names = new List<string>();
        sizes = new List<long>();
        wide = true;
        string fmt = null;
        if (data.GetDataPresent("FileGroupDescriptorW")) fmt = "FileGroupDescriptorW";
        else if (data.GetDataPresent("FileGroupDescriptor")) { fmt = "FileGroupDescriptor"; wide = false; }
        if (fmt == null) return false;
        byte[] desc = null;
        try { desc = ToBytes(data.GetData(fmt, false)); }
        catch (Exception ex) { Log.Write("virtual descriptor " + ex.Message); }
        if (desc == null || desc.Length < 4) return false;
        int count = BitConverter.ToInt32(desc, 0);
        int entry = wide ? 592 : 332;
        for (int i = 0; i < count; i++)
        {
            int off = 4 + i * entry;
            if (off + entry > desc.Length) break;
            string nm = wide ? ReadWide(desc, off + 72, 260) : ReadAnsi(desc, off + 72, 260);
            if (string.IsNullOrEmpty(nm)) continue;
            int flags = BitConverter.ToInt32(desc, off);
            long size = -1;
            if ((flags & 0x40) != 0)   // FD_FILESIZE
                size = ((long)BitConverter.ToInt32(desc, off + 64) << 32) | (uint)BitConverter.ToInt32(desc, off + 68);
            names.Add(nm);
            sizes.Add(size);
        }
        Log.Write("virtual descriptor " + fmt + " count=" + count + " names=" + names.Count);
        return names.Count > 0;
    }

    static byte[] ToBytes(object o)
    {
        if (o == null) return null;
        byte[] b = o as byte[];
        if (b != null) return b;
        Stream s = o as Stream;
        if (s != null)
        {
            using (s)
            {
                MemoryStream ms = new MemoryStream();
                s.CopyTo(ms);
                return ms.ToArray();
            }
        }
        return null;
    }

    static string ReadWide(byte[] buf, int off, int maxChars)
    {
        int n = 0;
        while (n < maxChars)
        {
            int p = off + n * 2;
            if (p + 1 >= buf.Length) break;
            char c = (char)(buf[p] | (buf[p + 1] << 8));
            if (c == '\0') break;
            n++;
        }
        return System.Text.Encoding.Unicode.GetString(buf, off, n * 2);
    }

    static string ReadAnsi(byte[] buf, int off, int maxChars)
    {
        int n = 0;
        while (n < maxChars && off + n < buf.Length && buf[off + n] != 0) n++;
        return System.Text.Encoding.Default.GetString(buf, off, n);
    }

    static bool SaveVirtualFile(IDataObject data, int index, string dst, long expected)
    {
        // 优先用 COM 的索引接口（多文件时每一项一个 lindex）
        if (SaveViaCom(data, index, dst, expected)) return true;
        // 退化：WPF 解出的 FileContents（通常只有第一项）
        if (index == 0)
        {
            try
            {
                object o = data.GetData("FileContents", false);
                if (o != null)
                {
                    Stream s = o as Stream;
                    if (s != null)
                    {
                        using (s)
                        {
                            using (FileStream fs = new FileStream(dst, FileMode.Create, FileAccess.Write))
                                s.CopyTo(fs);
                        }
                        return CheckVirtualSize(dst, expected);
                    }
                    byte[] b = o as byte[];
                    if (b != null)
                    {
                        File.WriteAllBytes(dst, b);
                        return CheckVirtualSize(dst, expected);
                    }
                    Log.Write("virtual contents type " + o.GetType().Name);
                }
            }
            catch (Exception ex) { Log.Write("virtual wpf contents " + ex.Message); }
        }
        return false;
    }

    static bool CheckVirtualSize(string dst, long expected)
    {
        try
        {
            if (expected < 0) return true;
            long len = new FileInfo(dst).Length;
            if (len == expected) return true;
            Log.Write("virtual size mismatch got=" + len + " want=" + expected);
            try { File.Delete(dst); } catch (Exception __ex) { Log.Swallow(__ex); }
            return false;
        }
        catch { return false; }
    }

    // WPF 的 DataObject 私有字段 _innerData 才是接到 OLE 拖放源上的对象，用它才能按 lindex 取多文件内容。
    static System.Runtime.InteropServices.ComTypes.IDataObject GetComData(IDataObject data)
    {
        try
        {
            System.Windows.DataObject d = data as System.Windows.DataObject;
            if (d == null) return null;
            System.Reflection.FieldInfo fi = typeof(System.Windows.DataObject).GetField("_innerData",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (fi == null) return null;
            object inner = fi.GetValue(d);
            System.Runtime.InteropServices.ComTypes.IDataObject com = inner as System.Runtime.InteropServices.ComTypes.IDataObject;
            if (com == null && inner != null) Log.Write("virtual com: inner " + inner.GetType().FullName);
            if (com == null) com = data as System.Runtime.InteropServices.ComTypes.IDataObject;
            return com;
        }
        catch { return null; }
    }

    static bool SaveViaCom(IDataObject data, int index, string dst, long expected)
    {
        System.Runtime.InteropServices.ComTypes.IDataObject com = GetComData(data);
        if (com == null) return false;
        System.Runtime.InteropServices.ComTypes.STGMEDIUM stg = new System.Runtime.InteropServices.ComTypes.STGMEDIUM();
        bool got = false;
        try
        {
            System.Runtime.InteropServices.ComTypes.FORMATETC fmt = new System.Runtime.InteropServices.ComTypes.FORMATETC();
            fmt.cfFormat = (short)DataFormats.GetDataFormat("FileContents").Id;
            fmt.dwAspect = System.Runtime.InteropServices.ComTypes.DVASPECT.DVASPECT_CONTENT;
            fmt.lindex = index;
            fmt.tymed = System.Runtime.InteropServices.ComTypes.TYMED.TYMED_ISTREAM;
            com.GetData(ref fmt, out stg);
            got = true;
            if ((stg.tymed & System.Runtime.InteropServices.ComTypes.TYMED.TYMED_ISTREAM) == System.Runtime.InteropServices.ComTypes.TYMED.TYMED_ISTREAM && stg.unionmember != IntPtr.Zero)
            {
                object o = Marshal.GetObjectForIUnknown(stg.unionmember);
                System.Runtime.InteropServices.ComTypes.IStream st = o as System.Runtime.InteropServices.ComTypes.IStream;
                if (st == null) { Log.Write("virtual com: not IStream"); return false; }
                using (FileStream fs = new FileStream(dst, FileMode.Create, FileAccess.Write))
                {
                    byte[] buf = new byte[81920];
                    IntPtr read = Marshal.AllocHGlobal(4);
                    try
                    {
                        while (true)
                        {
                            st.Read(buf, buf.Length, read);
                            int r = Marshal.ReadInt32(read);
                            if (r <= 0) break;
                            fs.Write(buf, 0, r);
                        }
                    }
                    finally { Marshal.FreeHGlobal(read); }
                }
                return CheckVirtualSize(dst, expected);
            }
            Log.Write("virtual com: tymed=" + stg.tymed);
            return false;
        }
        catch (Exception ex)
        {
            Log.Write("virtual com " + index + " " + ex.Message);
            try { File.Delete(dst); } catch (Exception __ex) { Log.Swallow(__ex); }
            return false;
        }
        finally
        {
            if (got) ReleaseStgMedium(ref stg);
        }
    }

    /// <summary>v213: WH_MOUSE_LL 滚轮钩子（拖拽悬停 500ms 内把滚轮转成抽屉列表滚动）；壳静态 MouseHookProc 只做薄转发。</summary>
    internal IntPtr MouseHookProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            if (nCode >= 0 && wParam == (IntPtr)0x020A)
            {
                int last = _h.LastDragOverAt;
                if (last != 0 && Environment.TickCount - last < 500)
                {
                    int data = Marshal.ReadInt32(lParam, 8);
                    short delta = (short)((data >> 16) & 0xFFFF);
                    double d2 = delta / 120.0 * 60.0;
                    ScrollViewer sv = _h.ScrollArea;
                    if (sv != null)
                    {
                        sv.Dispatcher.BeginInvoke(new Action(delegate
                        {
                            try { sv.ScrollToVerticalOffset(sv.VerticalOffset - d2); }
                            catch (Exception __ex) { Log.Swallow(__ex); }
                        }));
                    }
                    return (IntPtr)1;
                }
            }
        }
        catch (Exception __ex) { Log.Swallow(__ex); }
        return W.CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
    }

    [DllImport("ole32.dll")]
    static extern void ReleaseStgMedium(ref System.Runtime.InteropServices.ComTypes.STGMEDIUM medium);

    string UndoLabel()
    {
        Settings s = _h.DropSettings;
        return KeyMap.Display(s != null ? s.GetShortcut(KeyMap.Undo) : KeyMap.DefaultOf(KeyMap.Undo));
    }
}
