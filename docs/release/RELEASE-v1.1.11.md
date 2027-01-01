# DeskDrawer 1.1.11 发布说明（Public 版）

- 发布日期：2027-01-01
- 版本：1.1.11（文件版本 1.1.11.0）
- 安装包：`DeskDrawer-Setup-1.1.11.exe`（6,096,988 字节）
- 安装包 SHA-256：`AE43C7746D0353CE4947FB510888EB5C126F1CA0086C788586ECACB9CB69E19C`
- `latest.json`：1,017 字节，SHA-256 `958946DF0C1BC8CF7F7EE76F388027693A46429CA74F9D6C9F6603E77BC60381`
- 安装形态：Inno Setup 6.7.4；当前用户安装，免管理员/UAC；默认目录 `%LOCALAPPDATA%\Programs\DeskDrawer`

## 本版变更

### 1. 悬停反馈：只动图标本身，不再整卡变底板

按用户 2027-01-01 定案调整悬停反馈：不再用整卡底板变色，不再有跳起或出场彩蛋，由图标自身给出可操作预期。

- 触发：指针在同一图标上停稳后才触发（停留 ≥120ms，且已静下来）；快速扫过整排图标不触发任何动画，行与行、项与项都保持不动。
- 反馈：图标轻轻上浮 4 DIP（外观「轻微」档 2 DIP），同时放大到 1.10×（轻微档 1.06×）；170ms ease-out 入场并停住，移开（或指针继续快速移动）时 140ms 柔和回落。
- 适用范围：网格、紧凑、单行、双行、工作台全部统一走同一套图标停稳轻抬；列表行不再改变行高或字号，不再有行布局微涨。
- 不改变：卡片底板/边框/背景没有悬停变色，无邻项位移、无波状共鸣；点击仍缩小到 0.97× 后轻弹，选中反馈（Angular 勾、底栏计数）与双击/回车打开语义不变。
- 动效硬标准：可随时打断并从当前实际值接管、退场短于入场且幅度小、统一缓动与时长 token、入场 ease-out 无过冲；`reducedMotion` 下即时切换。

### 2. 开机自启动提升优先级

- 改为「高优先级登录计划任务 + 启动项兜底」：登录时优先于常规启动项拉起 DeskDrawer（计划任务 `DeskDrawer`，登录触发器，优先级 4=高于正常），目标为 `%LOCALAPPDATA%\DeskDrawer\DeskDrawer.exe --autostart`；计划任务创建失败时保留 HKCU Run 启动项兜底。
- 开启/关闭自启动会同步维护计划任务与启动项；旧版只写 HKCU Run 的配置会自动迁移。`--autostart` 支持与常规启动一致的静默拉起，不重复弹窗。
- 实测：计划任务注册为当前用户登录触发、优先级 4、命令带 `--autostart`；登录脚本 3 秒采样为 AboveNormal，15 秒后恢复 Normal。

### 3. 保留 1.1.7–1.1.10 能力

- 自动检查更新、应用内下载、SHA-256 校验、静默覆盖安装并重启
- 设置中心关于页的赞助二维码
- 7 套内置主题、真玻璃材质
- 工作台、「最近使用」悬停预览及交互快捷键不变

## 验证

- 个人版自检：**1112 项全部通过，0 失败**；架构门禁 `types=240 edges=1169 layers=6 cycles=0 upward=0 PASS`；版本 `v291e-autostart`，部署 exe 2,534,400 字节。
- 公共版自检：**1112 项全部通过，0 失败**；架构门禁 `types=233 edges=1148 layers=6 cycles=0 upward=0 PASS`，个人版特性零残留。
- 公共版 exe：2,510,848 字节，SHA-256 `FBB4576B5F99FDBE3D0329A7EA7027DD76381633E0A0639B0C2EFF988B5EBE5F`，文件版本 1.1.11.0。
- 公共版构建：`drawer\_dev\release\payload-1.1.11\`（DeskDrawer.exe / glass.ps / pdfium.dll / DeskDrawer.ico），构建日志 `drawer\_dev\v293\build-public.log`。
- 悬停验证：`drawer\_dev\v292\` 下网格、紧凑、单行、双行干净演示日志与截图；日志显示停稳后 `phase=in scale=1.1 lift=-4`、`stay`、`out scale=1 lift=0`，邻项零位移；自检覆盖停稳判定、缓动端点与统一倍率。
- 安装包由上述公共版 payload 重新构建，`latest.json` 的 `sha256`/`size` 与安装包一致；公共版 payload 的文件版本与哈希已核对。
- 静默安装/卸载验证：临时目录安装 exit 0，安装出的 `DeskDrawer.exe` 2,510,848 字节、版本 1.1.11.0、SHA-256 与公共版一致；静默卸载 exit 0，目录已清空。

## 安装包内容

- 安装文件：`DeskDrawer.exe`、`glass.ps`、`pdfium.dll`、`DeskDrawer.ico`
- 创建开始菜单快捷方式（`DeskDrawer`）、可选桌面快捷方式；启动夹自启任务 `startup` 默认不勾选，可用 `/TASKS=desktopicon,startup` 启用。
- 升级安装会替换旧版可执行文件并保留单条卸载记录，不触碰用户配置。
- 用户数据保留在 `%APPDATA%\DeskDrawer`、`%LOCALAPPDATA%\DeskDrawer`；公共版与个人版共用配置与单实例互斥体，不要同时运行两份。

## 升级方式

- 1.1.7–1.1.10 用户：启动后约 5 秒自动检查，托盘气泡提示；也可「设置 → 关于 → 软件更新 → 检查更新」，点击「立即更新」即可下载、校验并静默替换、重启。
- 1.1.6 及更早：没有更新器，请下载 `DeskDrawer-Setup-1.1.11.exe` 手动安装一次，之后即可自动更新。
- 发布新版本时运行 `python drawer\_dev\release\make_latest.py --setup <安装包> --version <版本号> --repo lucky65474/DeskDrawer --out drawer\dist\latest.json` 生成 `latest.json`，与安装包一起上传到对应 tag 的 GitHub Release。
