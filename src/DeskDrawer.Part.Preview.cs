using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

// v159: 悬停预览/缩略图队列逻辑已迁入 PreviewController（L4）；本文件只留薄壳转发、常量与 IPreviewHost 宿主实现。
partial class DrawerWindow
{
    const double PreviewW = PreviewController.PreviewW;                 // 卡片视觉宽度
    const double PreviewPadIn = PreviewController.PreviewPadIn;         // 卡片内边距
    const double PreviewRadius = PreviewController.PreviewRadius;       // 外圆角
    const double PreviewShadowPad = PreviewController.PreviewShadowPad; // Popup 透明外框
    const double PreviewImgW = PreviewController.PreviewImgW;           // 图片/文本内容宽
    const double PreviewGap = PreviewController.PreviewGap;             // 与抽屉窗口边缘的距离

    PreviewController _previewCtl;
    PreviewController PreviewCtl { get { if (_previewCtl == null) _previewCtl = new PreviewController(this); return _previewCtl; } }

    static bool IsTextPreview(string path) { return PreviewController.IsTextPreview(path, _textPreviewExts); }
    static bool CanPreview(string path) { return PreviewController.CanPreview(path, _textPreviewExts); }
    static string ReadTextSnippet(string path) { return PreviewController.ReadTextSnippet(path); }
    static bool IsZipPreview(string path) { return PreviewController.IsZipPreview(path); }
    static string ReadZipSnippet(string path) { return PreviewController.ReadZipSnippet(path); }
    static SolidColorBrush WithAlpha(SolidColorBrush src, byte a) { return PreviewController.WithAlpha(src, a); }
    static Brush PreviewCardBrush() { return PreviewController.PreviewCardBrush(); }

    void HoverBegin(FileItem it) { PreviewCtl.HoverBegin(it); }
    void HoverEnd() { PreviewCtl.HoverEnd(); }
    void HidePreview() { PreviewCtl.HidePreview(); }
    void ShowPreview(FileItem it) { PreviewCtl.ShowPreview(it); }
    void StartHoverDemo(string path) { PreviewCtl.StartHoverDemo(path); }
    public void ClearThumbCache() { PreviewCtl.ClearThumbCache(); }
    void EnqueueThumb(string key, string path, object img) { PreviewCtl.EnqueueThumb(key, path, img); }
}
