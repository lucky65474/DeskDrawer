// v150: 操作历史记录（原嵌套在 DrawerWindow 内，拆出为顶层数据模型，供 L4 控制器与 L1 存储共用）
using System.Collections.Generic;

internal class UndoRec
{
    public string Kind = "move";   // v61: move / copy / extract / compress
    public string Label;
    public List<string> From = new List<string>();
    public List<string> To = new List<string>();
}
