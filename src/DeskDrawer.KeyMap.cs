// v224-shortcuts: 快捷键解析/格式化/校验（L0 纯原语；Settings、控制器与 DeskApp 共用）
using System;
using System.Collections.Generic;
using System.Windows.Input;

static class KeyMap
{
    internal const string ToggleDrawer = "toggleDrawer";
    internal const string Search = "search";
    internal const string Rename = "rename";
    internal const string Delete = "delete";
    internal const string SelectAll = "selectAll";
    internal const string Copy = "copy";
    internal const string Cut = "cut";
    internal const string Paste = "paste";
    internal const string Undo = "undo";

    internal const string DefaultToggleDrawer = "Ctrl+Shift+D";
    internal const string DefaultSearch = "Ctrl+F";
    internal const string DefaultRename = "F2";
    internal const string DefaultDelete = "Delete";
    internal const string DefaultSelectAll = "Ctrl+A";
    internal const string DefaultCopy = "Ctrl+C";
    internal const string DefaultCut = "Ctrl+X";
    internal const string DefaultPaste = "Ctrl+V";
    internal const string DefaultUndo = "Ctrl+Z";

    internal sealed class ShortcutDef
    {
        internal string Id;
        internal string Title;
        internal string Desc;
        internal string Default;
        internal bool Global;
    }

    static readonly ShortcutDef[] _defs = new ShortcutDef[]
    {
        new ShortcutDef { Id = ToggleDrawer, Title = "打开 / 关闭抽屉", Desc = "系统全局生效；至少需要 Ctrl、Alt、Shift 或 Win 之一", Default = DefaultToggleDrawer, Global = true },
        new ShortcutDef { Id = Search, Title = "搜索", Desc = "聚焦搜索框；也可以直接输入文字开始搜索", Default = DefaultSearch, Global = false },
        new ShortcutDef { Id = Rename, Title = "重命名", Desc = "重命名选中的一项（选中多时可批量）", Default = DefaultRename, Global = false },
        new ShortcutDef { Id = Delete, Title = "删除到回收站", Desc = "删除选中项，可在撤销栈里恢复", Default = DefaultDelete, Global = false },
        new ShortcutDef { Id = SelectAll, Title = "全选", Desc = "选中当前页面的全部项目", Default = DefaultSelectAll, Global = false },
        new ShortcutDef { Id = Copy, Title = "复制", Desc = "把选中项放入剪贴板", Default = DefaultCopy, Global = false },
        new ShortcutDef { Id = Cut, Title = "剪切", Desc = "剪切选中项，粘贴时移动", Default = DefaultCut, Global = false },
        new ShortcutDef { Id = Paste, Title = "粘贴", Desc = "粘贴到当前文件夹", Default = DefaultPaste, Global = false },
        new ShortcutDef { Id = Undo, Title = "撤销", Desc = "撤销最近一次移动、复制、重命名、删除等操作", Default = DefaultUndo, Global = false }
    };

    internal static IList<ShortcutDef> All { get { return _defs; } }

    internal static ShortcutDef Def(string id)
    {
        for (int i = 0; i < _defs.Length; i++)
            if (string.Equals(_defs[i].Id, id, StringComparison.Ordinal)) return _defs[i];
        return null;
    }

    internal static string DefaultOf(string id)
    {
        ShortcutDef d = Def(id);
        return d != null ? d.Default : "";
    }

    internal static bool IsModifierKey(Key k)
    {
        return k == Key.LeftCtrl || k == Key.RightCtrl || k == Key.LeftAlt || k == Key.RightAlt
            || k == Key.LeftShift || k == Key.RightShift || k == Key.LWin || k == Key.RWin
            || k == Key.System || k == Key.None || k == Key.ImeProcessed || k == Key.DeadCharProcessed;
    }

    internal static Key EventKey(KeyEventArgs e)
    {
        return e.Key == Key.System ? e.SystemKey : e.Key;
    }

    internal static string KeyLabel(Key k)
    {
        if (k >= Key.D0 && k <= Key.D9) return ((char)('0' + ((int)k - (int)Key.D0))).ToString();
        switch (k)
        {
            case Key.OemQuestion: return "/";
            case Key.OemMinus: return "-";
            case Key.OemPeriod: return ".";
            case Key.OemComma: return ",";
            case Key.OemOpenBrackets: return "[";
            case Key.OemCloseBrackets: return "]";
            case Key.OemSemicolon: return ";";
            case Key.OemTilde: return "`";
            case Key.OemBackslash: return "\\";
            case Key.OemPipe: return "OemPipe";
            case Key.Escape: return "Esc";
        }
        return k.ToString();
    }

    static bool TryParseKeyToken(string t, out Key key)
    {
        key = Key.None;
        if (string.IsNullOrEmpty(t)) return false;
        if (t.Length == 1)
        {
            char c = t[0];
            if (c >= '0' && c <= '9') { key = (Key)((int)Key.D0 + (c - '0')); return true; }
            if (c >= 'A' && c <= 'Z') { key = (Key)((int)Key.A + (c - 'A')); return true; }
            if (c >= 'a' && c <= 'z') { key = (Key)((int)Key.A + (c - 'a')); return true; }
            switch (c)
            {
                case '/': key = Key.OemQuestion; return true;
                case '-': key = Key.OemMinus; return true;
                case '.': key = Key.OemPeriod; return true;
                case ',': key = Key.OemComma; return true;
                case '[': key = Key.OemOpenBrackets; return true;
                case ']': key = Key.OemCloseBrackets; return true;
                case ';': key = Key.OemSemicolon; return true;
                case '`': key = Key.OemTilde; return true;
                case '\\': key = Key.OemBackslash; return true;
            }
        }
        string low = t.ToLowerInvariant();
        if (low == "esc" || low == "escape") { key = Key.Escape; return true; }
        if (low == "del" || low == "delete") { key = Key.Delete; return true; }
        if (low == "return" || low == "enter") { key = Key.Enter; return true; }
        try
        {
            key = (Key)Enum.Parse(typeof(Key), t, true);
            return key != Key.None;
        }
        catch (Exception) { return false; }
    }

    internal static bool TryParse(string text, out Key key, out ModifierKeys mods)
    {
        key = Key.None;
        mods = ModifierKeys.None;
        if (string.IsNullOrEmpty(text)) return false;
        string[] parts = text.Split(new char[] { '+' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return false;
        bool haveKey = false;
        for (int i = 0; i < parts.Length; i++)
        {
            string p = parts[i].Trim();
            if (p.Length == 0) return false;
            string low = p.ToLowerInvariant();
            ModifierKeys m = ModifierKeys.None;
            if (low == "ctrl" || low == "control") m = ModifierKeys.Control;
            else if (low == "alt") m = ModifierKeys.Alt;
            else if (low == "shift") m = ModifierKeys.Shift;
            else if (low == "win" || low == "windows") m = ModifierKeys.Windows;
            if (m != ModifierKeys.None)
            {
                if ((mods & m) != 0) return false;
                mods |= m;
                continue;
            }
            if (haveKey) return false;
            Key k;
            if (!TryParseKeyToken(p, out k)) return false;
            key = k;
            haveKey = true;
        }
        return haveKey && !IsModifierKey(key);
    }

    internal static string Format(Key key, ModifierKeys mods)
    {
        List<string> parts = new List<string>();
        if ((mods & ModifierKeys.Control) != 0) parts.Add("Ctrl");
        if ((mods & ModifierKeys.Alt) != 0) parts.Add("Alt");
        if ((mods & ModifierKeys.Shift) != 0) parts.Add("Shift");
        if ((mods & ModifierKeys.Windows) != 0) parts.Add("Win");
        parts.Add(KeyLabel(key));
        return string.Join("+", parts.ToArray());
    }

    internal static bool TryNormalizeBinding(string id, string binding, out string normalized, out string error)
    {
        normalized = null;
        error = null;
        ShortcutDef def = Def(id);
        if (def == null) { error = "未知的快捷键项目"; return false; }
        Key k;
        ModifierKeys m;
        if (!TryParse(binding, out k, out m)) { error = "无法识别的按键组合"; return false; }
        if (k == Key.Escape || k == Key.Enter) { error = "Esc / Enter 是固定按键，不能绑定"; return false; }
        if (IsModifierKey(k)) { error = "需要按下一个具体按键"; return false; }
        if (def.Global)
        {
            if ((m & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Shift | ModifierKeys.Windows)) == ModifierKeys.None)
            { error = "全局热键至少需要 Ctrl、Alt、Shift 或 Win 之一"; return false; }
            if ((m & ModifierKeys.Alt) != 0 && k == Key.F4) { error = "Alt+F4 是系统关闭窗口的快捷键"; return false; }
            if (k == Key.Delete && (m & (ModifierKeys.Control | ModifierKeys.Alt)) == (ModifierKeys.Control | ModifierKeys.Alt))
            { error = "Ctrl+Alt+Delete 是系统保留组合"; return false; }
        }
        else
        {
            bool fn = k >= Key.F1 && k <= Key.F24;
            bool del = k == Key.Delete;
            bool ctrlAlt = (m & (ModifierKeys.Control | ModifierKeys.Alt)) != 0;
            if (!(fn || del || ctrlAlt))
            { error = "动作快捷键只支持 F1–F24、Delete，或带 Ctrl / Alt 的组合键"; return false; }
        }
        normalized = Format(k, m);
        return true;
    }

    internal static string NormalizeFor(string id, string binding)
    {
        string norm, err;
        if (TryNormalizeBinding(id, binding, out norm, out err)) return norm;
        return DefaultOf(id);
    }

    internal static bool Matches(Key key, ModifierKeys mods, string binding)
    {
        Key k;
        ModifierKeys m;
        if (!TryParse(binding, out k, out m)) return false;
        return k == key && m == mods;
    }

    internal static bool Matches(KeyEventArgs e, string binding)
    {
        return Matches(EventKey(e), Keyboard.Modifiers, binding);
    }

    internal static bool Conflicts(string id, string binding, Func<string, string> keyOf, out ShortcutDef other)
    {
        other = null;
        Key k;
        ModifierKeys m;
        if (!TryParse(binding, out k, out m)) return false;
        for (int i = 0; i < _defs.Length; i++)
        {
            ShortcutDef d = _defs[i];
            if (string.Equals(d.Id, id, StringComparison.Ordinal)) continue;
            string b = keyOf != null ? keyOf(d.Id) : d.Default;
            if (string.IsNullOrEmpty(b)) b = d.Default;
            Key k2;
            ModifierKeys m2;
            if (!TryParse(b, out k2, out m2)) continue;
            if (k2 == k && m2 == m) { other = d; return true; }
        }
        return false;
    }

    internal static string Display(string binding)
    {
        Key k;
        ModifierKeys m;
        if (TryParse(binding, out k, out m)) return Format(k, m);
        return binding ?? "";
    }
}
