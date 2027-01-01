// v171: RebuildFx 是纯枚举，自 Feedback.cs（L3）下沉到 L0，供 L2 接口引用。
/// <summary>重建原因：决定 PostRebuild 时播放哪一种轻量过渡（None = 不播任何动画）。</summary>
public enum RebuildFx
{
    None = 0,
    Search = 1,
    Filter = 2,
    Tag = 3,
    Sort = 4,
    View = 5,
    Tab = 6
}
