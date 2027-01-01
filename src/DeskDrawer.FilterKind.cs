// v168: 从 DrawerWindow 嵌套枚举提取到 L0（IMenusHost 接口在 L2 需要引用 FilterKind）
enum FilterKind { All, Folder, Doc, Image, Video, Archive }
