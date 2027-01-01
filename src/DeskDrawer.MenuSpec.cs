// DeskDrawer v96：菜单命令注册表（数据化第一步）
// 目的：菜单的「文案 / 快捷键 / 分组」只在这里声明一次，Menus.cs 通过 id 取用，
// 避免以后加功能时同一句话在三四处手抄、键位互相打架。
using System.Collections.Generic;

sealed class MenuCmd
{
    public string Id = "";
    public string Text = "";
    public string Key = "";
    public string Group = "";
}

static class MenuSpec
{
    static readonly List<MenuCmd> _all = new List<MenuCmd>();

    static MenuSpec()
    {
        Add("open", "打开", "Enter", "view");
        Add("showinfolder", "打开所在文件夹", "", "view");
        Add("copypath", "复制路径", "", "view");
        Add("openas", "打开方式…", "", "view");
        Add("cut", "剪切", "Ctrl+X", "edit");
        Add("copy", "复制", "Ctrl+C", "edit");
        Add("paste", "粘贴到此文件夹", "Ctrl+V", "edit");
        Add("moveto", "移动到…", "", "place");
        Add("copyto", "复制到…", "", "place");
        Add("pin", "钉到移动面板", "", "place");
        Add("unpin", "取消钉住（移动面板）", "", "place");
        Add("compress", "压缩为", "", "place");
        Add("extract", "解压到当前文件夹", "", "place");
        Add("rename", "重命名", "F2", "modify");
        Add("delete", "删除", "Del", "modify");
        Add("props", "属性", "", "modify");
        Add("tag", "标签颜色", "", "more");
    }

    static void Add(string id, string text, string key, string group)
    {
        MenuCmd c = new MenuCmd();
        c.Id = id;
        c.Text = text;
        c.Key = key;
        c.Group = group;
        _all.Add(c);
    }

    public static int Count { get { return _all.Count; } }

    public static MenuCmd Get(string id)
    {
        for (int i = 0; i < _all.Count; i++)
            if (_all[i].Id == id) return _all[i];
        // 注册表里没有的 id 不静默失败：写日志并用 id 当文案，界面上立刻能看出来
        Log.Write("menuspec miss " + id);
        MenuCmd f = new MenuCmd();
        f.Id = id;
        f.Text = id;
        f.Group = "misc";
        return f;
    }

    // 自检用：返回空串表示通过，否则是具体问题（重复 id / 空文案 / 同组键位冲突）
    public static string Validate()
    {
        Dictionary<string, bool> ids = new Dictionary<string, bool>();
        Dictionary<string, bool> keys = new Dictionary<string, bool>();
        for (int i = 0; i < _all.Count; i++)
        {
            MenuCmd c = _all[i];
            if (c.Id.Length == 0) return "empty id";
            if (c.Text.Length == 0) return "empty text " + c.Id;
            if (ids.ContainsKey(c.Id)) return "dup id " + c.Id;
            ids[c.Id] = true;
            if (c.Key.Length > 0)
            {
                string k = c.Group + "|" + c.Key;
                if (keys.ContainsKey(k)) return "dup key " + k;
                keys[k] = true;
            }
        }
        return "";
    }

}
