/// <summary>v224-shortcuts: F1 快捷键总览已移除（快捷键改为设置中心里自定义）；本文件只保留撤销自检钩子薄壳转发。</summary>
partial class DrawerWindow
{
    // v212: 撤销自检钩子迁入 SelfTestHooksController(L4)，壳留薄转发
    public static void UndoSelfTest() { SelfTestHooksController.UndoSelfTest(); }
    public void UndoCycleTest() { SelfTestHooksCtl.UndoCycleTest(); }
}
