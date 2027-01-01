# DeskDrawer 1.1.8 发布说明（Public 版）

- 发布日期：2027-01-01
- 版本：1.1.8（文件版本 1.1.8.0）
- 安装包：`DeskDrawer-Setup-1.1.8.exe`（6,092,945 字节）
- 安装包 SHA-256：`8E5B99C658731ADA0F34EB0F98702791FAE99B66ECB113CE6327D8E839CB6ACC`
- `latest.json`：1,017 字节，SHA-256 `A8196D05644A9CAA957783688C9D09BD6C313C8FD7E641D124CB3B10348755D4`
- 安装形态：Inno Setup 6.7.4；当前用户安装，免管理员/UAC；默认目录 `%LOCALAPPDATA%\Programs\DeskDrawer`

## 本版变更

1. **悬停放大改为弹性「跳动」效果**
   - 悬停图标/缩略图改用关键帧弹跳缩放：从 1.0 弹到目标值的 1.26 倍过冲、回落、再轻微回弹，约 300ms 收敛到放大档（标准 1.26× / 轻微 1.15×，设置中心「外观 › 悬停放大」三档不变）；缓动为 SplineDoubleKeyFrame `0.22, 0.72, 0.36, 1.0`，以图标底边中点为变换原点（0.5, 1.0）。
   - 标准抽屉的网格、紧凑视图、单行/双行列表行，以及工作台的瓦片图标，统一使用同一套弹跳动画（`IconBounce`）。`reducedMotion`（减少动态效果）开启时保持原有的即时切换行为。

2. **彻底去掉悬停时对相邻项的挤压和位移**
   - 网格 / 紧凑 / 工作台：`DockShiftOf`、`DockLiftOf`、`RowPushOf` 均恒为 0。悬停只放大鼠标下的那一个图标，不再推动同行或相邻图标，也不再把图标整体上抬。
   - 列表行（单行 / 双行）不再做行宽、行高、字号、列宽的布局级放大，改为只放大左侧图标/缩略图并保持行布局不动；图片/视频缩略图同样弹跳放大。
   - `ViewPlanProbe` 自检更新为任意视图 `shift=0`，新增「图标弹跳落点 1.26 / 原点居中 / 恢复」等断言。

3. **修复工作台悬停放大时图标顶部被裁切**
   - 原问题：工作台瓦片顶部只有 8 DIP 余量，悬停时既放大 1.26× 又上抬 9 DIP，图标顶部被瓦片边界裁掉约 10px（KOOK 绿色图标实测被水平切平）。
   - 修复：取消上抬（`DockLiftOf=0`），放大弹跳在 8 DIP 余量内完成。实机复测工作台 KOOK：静止 25×25 → 悬停 31×32（约 1.26×），中心不变、顶部完整、相邻瓦片无位移。

4. **工作台悬停预览就近显示**
   - 之前工作台预览固定放在抽屉左侧外，离鼠标文件太远；现在新增 `WbPreviewPlacement`：预览框紧贴悬停文件瓦片的右侧（间距 12 DIP），右侧放不下时自动翻到瓦片左侧，并纵向居中于瓦片后夹紧在窗口内；空间不足的小窗口也会夹紧在窗口范围内。
   - 标准抽屉行为不变（仍优先窗口左侧外，必要时翻右或内嵌）。
   - 仅真实文件可预览（文本/图片/视频/zip 等）；`.lnk` 快捷方式和虚拟项按原设计不弹预览。

5. **关于「标准页左侧白色线框小图标」的核查说明**
   - 用户截图里的白色显示器线框图标经实机桌面对照确认：它位于抽屉左缘之外，是抽屉后方的 DeepSeek Harness 窗口界面内容（只有桌面捕获能看到）；抽屉自身的窗口截图和隔离实例中都没有该元素，也不属于 DeskDrawer 的任何绘制或裁切。本版未对 DeskDrawer 做相关改动。

6. **沿用 1.1.7 能力**
   - 自动检查更新 / 应用内下载 / SHA-256 校验 / 静默覆盖安装与重启、设置中心关于页赞助二维码、7 套内置主题、真玻璃材质等。

## 验证

- 个人版自检：**1104 项全部通过（0 失败）**（比 1.1.7 的 1081 项新增 23 条 v288 断言：弹跳缩放的落点/原点/恢复、各视图无邻项位移、预览就近放置的右侧/翻左/底部夹紧/小窗口夹紧、运行环境等）。
- 公共版自检：**1104 项全部通过（0 失败）**；`build_public.py` 在独立暂存目录 `public-src` 中裁剪构建，无个人版特性残留；架构门禁 `types=233 edges=1148 layers=6 cycles=0 upward=0 PASS`。
- 公共版 exe：2,497,024 字节，SHA-256 `A76617A33DD1A273C5F52D967E089C63F2832B662145BEF6A607B364FAF22288`，文件版本 1.1.8.0。
- 安装包实测：复制到 `%LOCALAPPDATA%\Temp\dd-118-install\` 后静默安装成功（exit 0，Inno 日志 `Installation process succeeded.`）；安装目录内 `DeskDrawer.exe` 为 2,497,024 字节 / 1.1.8.0 / 上述 SHA-256；安装版运行 `--selftest` 得到 `RESULT PASS 1104 checks, 0 failed`；静默卸载 exit 0，安装目录已清理。
- 实机交互验证（隔离实例，使用真实桌面光标移动）：
  - 工作台悬停：日志出现 `wb tile hover` 相关路径，截图量测 KOOK 图标从 25×25 变为 31×32，顶部完整且无邻项移动。
  - 工作台预览：光标悬停 `predict_draw.txt` 后日志 `preview text predict_draw.txt`、`preview place side=wb-right y=13 h=327 x=688 near=wb`；截图可见预览框紧贴文件瓦片右侧（窗口左缘 683 DIP，预览 x=688 DIP，即瓦片右侧 12 DIP 间距；纵向因预览高 327 DIP 被夹到 y=13）。
  - 证据：`drawer\_dev\v118qa\`、`%APPDATA%\DeskDrawer\log.txt`。
- 说明：当前实例为个人版部署（BuildTag `v288-hover-bounce`，`%LOCALAPPDATA%\DeskDrawer\DeskDrawer.exe` 2,520,576 字节，pid 46312），公共版按同一份源码在 `public-src` 裁剪构建。

## 安装包行为

- 安装文件：`DeskDrawer.exe`、`glass.ps`、`pdfium.dll`、`DeskDrawer.ico`
- 创建开始菜单快捷方式（`DeskDrawer`）、可选桌面快捷方式；启动夹自启任务 `startup` 默认不勾选，可用 `/TASKS=desktopicon,startup` 启用。
- 升级安装会替换旧版可执行文件并保留单条卸载记录，不触碰用户配置。
- 用户数据保留在 `%APPDATA%\DeskDrawer`、`%LOCALAPPDATA%\DeskDrawer`；公共版与个人版共用配置与单实例互斥体，不要同时运行两份。

## 卸载

- 设置 → 应用 → 已安装的应用 → DeskDrawer，或运行安装目录下 `unins000.exe`；卸载不会删除用户数据目录。

## 文件校验

| 文件 | 字节数 | SHA-256 |
|---|---:|---|
| DeskDrawer-Setup-1.1.8.exe | 6,092,945 | 8E5B99C658731ADA0F34EB0F98702791FAE99B66ECB113CE6327D8E839CB6ACC |
| latest.json | 1,017 | A8196D05644A9CAA957783688C9D09BD6C313C8FD7E641D124CB3B10348755D4 |
| payload-1.1.8\DeskDrawer.exe | 2,497,024 | A76617A33DD1A273C5F52D967E089C63F2832B662145BEF6A607B364FAF22288 |
| payload-1.1.8\glass.ps | 4,720 | ED3ECB0C7CC2F52198500AD04BCD458591AE495D04ACF2846132FB718665FD9A |
| payload-1.1.8\pdfium.dll | 7,867,392 | C77F05E64E9F096BF2F1259CB0223510463C895232E4AA4ECA210A4F5C972341 |
| payload-1.1.8\DeskDrawer.ico | 381,038 | A1A652973A47038496AC7E8913FE614A04AC4BFE6458F0405FECEAF6B7231760 |

## 升级方式

- 1.1.7 用户：启动后会自动检查到 1.1.8（或手动「设置 → 关于 → 软件更新 → 检查更新」），点击「立即更新」即可下载并静默替换、重启。
- 1.1.6 及更早：没有更新器，请下载 `DeskDrawer-Setup-1.1.8.exe` 手动安装一次。
- 发布新版本时运行 `python drawer\_dev\release\make_latest.py --setup <安装包> --version <版本号> --repo lucky65474/DeskDrawer --out drawer\dist\latest.json` 生成 `latest.json`，与安装包一起上传到对应 tag 的 GitHub Release。
