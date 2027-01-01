// v169: 从 Part.Jobs.cs 提取的冲突处理数据类（L1）；JobsController 与 IPlanHost 显式实现共用。
class ConflictResult
{
    public string Policy = "cancel";
    public bool Remember;
}

class ConflictCtx
{
    public string Policy;   // null=每次问；replace / skip / rename
    public bool Cancelled;
    public string LastError;
}
