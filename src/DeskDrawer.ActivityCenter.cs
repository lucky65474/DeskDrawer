// v106f F3 / v150: 活动时间线（逻辑已拆到独立控制器 ActivityCenterController，本文件只留装配壳转发）
using System.Collections.Generic;

partial class DrawerWindow
{
    ActivityCenterController _actCtl;

    ActivityCenterController ActivityCtl
    {
        get
        {
            if (_actCtl == null) _actCtl = new ActivityCenterController(this);
            return _actCtl;
        }
    }

    internal void OpenActivityCenter()
    {
        ActivityCtl.Open();
    }

    internal void CloseActivityCenter()
    {
        if (_actCtl != null) _actCtl.Close();
    }

    internal static string ActivityKindKey(UndoRec rec)
    {
        return ActivityCenterController.KindKey(rec);
    }

    internal static List<UndoRec> FilterUndoHistory(List<UndoRec> src, string kindKey)
    {
        return ActivityCenterController.Filter(src, kindKey);
    }
}
