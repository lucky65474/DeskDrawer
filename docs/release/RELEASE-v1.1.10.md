# DeskDrawer 1.1.10 发布说明（Public 版）

- 发布日期：2027-01-01
- 版本：1.1.10（文件版本 1.1.10.0）
- 安装包：`DeskDrawer-Setup-1.1.10.exe`（6,092,438 字节）
- 安装包 SHA-256：`EEE902FE75B1FD9F68722F4E95E5E84709B8B69EB96E3EA3D40D1C4D84A2EAF9`
- `latest.json`：775 字节，SHA-256 `6BA12BAECD7D4C694F66AF5099A10D8FD9A3E48F027E7299F77C3B8215FCC881`
- 安装形态：Inno Setup 6.7.4；当前用户安装，免管理员/UAC；默认目录 `%LOCALAPPDATA%\Programs\DeskDrawer`

## 本版变更

### 1. 悬停图标：只弹一次，慢上、稍快落下

- 双段「月球漫步」跳已按用户要求撤掉：悬停一次只跳一次（0 → 顶点 → 0 落地），不再有第二段小跳。
- 节奏放慢并重新分配：`HopInMs=950`，顶点在 62% 处（约 589ms 上升），回落约占 38%（约 361ms）——**慢起飞、顶点柔和、回落稍快但按缓速度落地**，不会硬砸。
- 放大倍率保持不变：网格/工作台 1.26×（轻微 1.15×），紧凑 1.20×（轻微 1.12×）+ 3/4 跳幅；缩放用 520ms 平滑跟进（`HopScaleMs=520`）。
- 单行/双行保持整行布局微涨 1.16×/1.10×，图标只随行放大、不额外上跳，缩略图不跳；工作台按网格类处理。
- 邻居完全不动：无波状共鸣、无邻项挤压/让位（`DockShiftOf/DockLiftOf/RowPushOf/CardLiftOf` 恒 0）。
- 新缓动弹道 `HopRiseEase` / `HopFallEase`（三次贝塞尔：慢起飞、顶点软停、软落地）；`LandHop` 与 `AnimateScale` 都从当前实际值接管，随时可打断、轻轻退场。

### 2. 修复「慢跳不慢」：绕过通用 350ms 红线

- 1.1.9/1.1.10 预览中 `Fx.Dur(ms)` 会把悬停跳时长夹到 350ms 通用红线，950ms 的慢跳实际仅播 350ms（165Hz 实测 59 帧/354ms）。
- 新增 `HoverDockController.HopDur(int)`：仅悬停慢跳绕过该上限，`reducedMotion`（系统「减少动态效果」/`--reduced`）下仍为 0ms 即时。
- 实测（`DESKDRAWER_HOVER_QA_FRAMES=1`，隔离数据，`drawer\_dev\v292\grid\`）：进入 164 帧 / span=953ms / maxgap=9.9ms（165Hz），退场 31 帧 / 173ms；截图差异仅命中目标图标，邻项零位移。

### 3. 保留 1.1.7 / 1.1.8 / 1.1.9 能力

- 自动检查更新、应用内下载、SHA-256 校验、静默覆盖安装并重启
- 设置中心关于页的赞助二维码、7 套内置主题、真玻璃材质
- 工作台「就近显示」悬停预览、其余交互与快捷键不变

## 验证

- 个人版自检：**1115 项全部通过（0 失败）**；架构门禁 `types=240 edges=1165 layers=6 cycles=0 upward=0 PASS`；版本 `v291c-smooth`，部署 exe 2,528,256 字节，SHA-256 `0DFC9E47B64AC54B4F3605B31E4A0C05E4B3797836C605DA7509ECA75CBDA7E3`。
- 公共版自检：**1115 项全部通过（0 失败）**；架构门禁 `types=233 edges=1149 layers=6 cycles=0 upward=0 PASS`，个人版特性零残留。
- 公共版 exe：2,504,704 字节，SHA-256 `B8F587CF001A16FAF2DC1C8149F4CAD48454E122ED911F63D28015E6C12C3907`，文件版本 1.1.10.0。
- 公共版构建：`drawer\_dev\release\payload-1.1.10\`（DeskDrawer.exe / glass.ps / pdfium.dll / DeskDrawer.ico），构建日志 `drawer\_dev\v292\build-public.log`。
- 安装包由上述经验证的公共版 payload 重新构建，`latest.json` 的 `sha256`/`size` 与安装包一致；公共版 payload 的文件版本与哈希已核对。

## 安装包行为

- 安装文件：`DeskDrawer.exe`、`glass.ps`、`pdfium.dll`、`DeskDrawer.ico`
- 创建开始菜单快捷方式（`DeskDrawer`）、可选桌面快捷方式；启动夹自启任务 `startup` 默认不勾选，可用 `/TASKS=desktopicon,startup` 启用。
- 升级安装会替换旧版可执行文件并保留单条卸载记录，不触碰用户配置。
- 用户数据保留在 `%APPDATA%\DeskDrawer`、`%LOCALAPPDATA%\DeskDrawer`；公共版与个人版共用配置与单实例互斥体，不要同时运行两份。

## 升级方式

- 1.1.7–1.1.9 用户：启动后约 5 秒自动检查，托盘气泡提示；也可「设置 → 关于 → 软件更新 → 检查更新」，点击「立即更新」即可下载、校验并静默替换、重启。
- 1.1.6 及更早：没有更新器，请下载 `DeskDrawer-Setup-1.1.10.exe` 手动安装一次，之后即可自动更新。
- 发布新版本时运行 `python drawer\_dev\release\make_latest.py --setup <安装包> --version <版本号> --repo lucky65474/DeskDrawer --out drawer\dist\latest.json` 生成 `latest.json`，与安装包一起上传到对应 tag 的 GitHub Release。

## 文件校验

| 文件 | 字节数 | SHA-256 |
|---|---:|---|
| DeskDrawer-Setup-1.1.10.exe | 6,092,438 | EEE902FE75B1FD9F68722F4E95E5E84709B8B69EB96E3EA3D40D1C4D84A2EAF9 |
| latest.json | 775 | 6BA12BAECD7D4C694F66AF5099A10D8FD9A3E48F027E7299F77C3B8215FCC881 |
| payload-1.1.10\DeskDrawer.exe | 2,504,704 | B8F587CF001A16FAF2DC1C8149F4CAD48454E122ED911F63D28015E6C12C3907 |
| payload-1.1.10\glass.ps | 4,720 | ED3ECB0C7CC2F52198500AD04BCD458591AE495D04ACF2846132FB718665FD9A |
| payload-1.1.10\pdfium.dll | 7,867,392 | C77F05E64E9F096BF2F1259CB0223510463C895232E4AA4ECA210A4F5C972341 |
| payload-1.1.10\DeskDrawer.ico | 381,038 | A1A652973A47038496AC7E8913FE614A04AC4BFE6458F0405FECEAF6B7231760 |
