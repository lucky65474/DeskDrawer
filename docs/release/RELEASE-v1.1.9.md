# DeskDrawer 1.1.9 发布说明（Public 版）

- 发布日期：2027-01-01
- 版本：1.1.9（文件版本 1.1.9.0）
- 安装包：`DeskDrawer-Setup-1.1.9.exe`（6,093,467 字节）
- 安装包 SHA-256：`5973958B7A25A2428B0EEFF429FA9F52D957FBB7C2F60CED64966FA8FB0BC700`
- `latest.json`：844 字节，SHA-256 `F0CF815D87AA075E14298C4F10F8C751A716E1F15A1D434D0285B3191702B694`
- 安装形态：Inno Setup 6.7.4；当前用户安装，免管理员/UAC；默认目录 `%LOCALAPPDATA%\Programs\DeskDrawer`

## 本版变更

### 1. 悬停动画按视图分档（取代 1.1.8 的缩放弹跳）

所有悬停都不再挤压、推挤相邻图标或卡片。

| 视图 | 悬停手感 | 放大倍率 | 图标上跳 |
|---|---|---|---|
| 网格 / 工作台 | 图标原地向上跳起再落回，同时放大 | 1.26×（轻微 1.15×） | 静止图标高度的 30%，最多 14 DIP，节拍放慢到 600ms |
| 紧凑 | 同样的跳动节奏，幅度更克制 | 1.20×（轻微 1.12×） | 网格跳幅的 3/4 |
| 单行 / 双行 | 整行平滑微涨、内容重新排版（不是拉伸变形） | 行 1.16×（轻微 1.10×） | 图标只随行布局放大，不额外上跳；缩略图只放大、不跳 |

- 工作台归入网格类；双行与单行的图标响应保持一致。
- 入口仍按 Windows 的「悬停放大」三档设置（关 / 轻微 / 标准）联动，开启「减少动态效果」时全部即时切换、无动画。

### 2. 全部动画统一遵守四条标准

1. **随时打断**：悬停移到新项、移出、取消或重建时，新动画从当前实际缩放/位移接管，不排队、不跳回起点，也不会残留位移；列表行从中断时的当前进度回落。
2. **轻轻退场**：退场比入场更快、幅度更小——图标 170ms 从当前值平滑回落，列表行 220ms 从当前进度回落，不再瞬间清零。
3. **柔和切换**：入场/退场共用同一组缓动与时长 token，无堆叠冲突动画；`reducedMotion` 时为 0ms。
4. **入场缓出**：放大用 320ms ease-out（从当前值接手），图标跳动 600ms（44% 到顶、86% 落地、余下 14% 静止落定）；列表行 300ms ease-out，取消了之前回弹过冲的入场曲线，落定柔和、不硬停。

### 3. 保留 1.1.7 / 1.1.8 能力

- 自动检查更新、应用内下载、SHA-256 校验、静默覆盖安装并重启
- 设置中心关于页的赞助二维码、7 套内置主题、真玻璃材质
- 工作台「就近显示」悬停预览：预览框贴近悬停文件右侧 12 DIP，放不下自动翻左并纵向夹紧
- 仅真实文件可预览；`.lnk` 快捷方式与虚拟项不弹预览

## 验证

- 个人版自检：**1111 项全部通过（0 失败）**；架构门禁 `types=240 edges=1165 layers=6 cycles=0 upward=0 PASS`；版本 `v290a-viewscale`，部署 exe 2,523,136 字节。
- 公共版自检：**1111 项全部通过（0 失败）**；架构门禁 `types=233 edges=1148 layers=6 cycles=0 upward=0 PASS`，个人版特性零残留。
- 公共版 exe：2,499,072 字节，SHA-256 `D03CF80401DE9E755523A7396D11D27E1E1EB13395EFCAB4D5D97409CC561581`，文件版本 1.1.9.0。
- 公共版构建：`drawer\_dev\release\payload-1.1.9\`（DeskDrawer.exe / glass.ps / pdfium.dll / DeskDrawer.ico），构建日志 `drawer\_dev\release\build-public-v290.log`。
- 隔离实例动画验收（`DESKDRAWER_HOVER_DOCK_DEMO` 钩子，峰值抓帧；日志与截图见 `drawer\_dev\v290\`）：
  - 网格 `view=0` / 工作台 `view=1`：`scale=1.26/1.26`，`msIn=600`，出 `1/1`；KOOK 图标明显上移并放大，顶部完整、邻项无位移。
  - 紧凑 `view=3`：`scale=1.2/1.2`，`msIn=600`，出 `1/1`；KOOK 小幅上跳并放大，无裁切。
  - 单行 `layout=1` / 双行 `layout=2`：`scale=1.16/1.16`，`msIn=300 msOut=220`，出 `1/1`；DeepSeek Harness 整行平滑变宽变高、图标只随行放大，无额外上跳。
  - 所有视图退出后截图与悬停前一致，无残留缩放/位移。
- 安装与升级验证：安装包复制到 `%LOCALAPPDATA%\Temp\dd-119-install\` 后静默安装成功（exit 0，Inno 日志 `Installation process succeeded.`）；安装目录内 `DeskDrawer.exe` 为 2,499,072 字节 / 1.1.9.0 / 上述 SHA-256；安装版运行 `--selftest` 得到 `RESULT PASS 1111 checks, 0 failed`；静默卸载 exit 0，测试安装目录已清理。

## 安装包行为

- 安装文件：`DeskDrawer.exe`、`glass.ps`、`pdfium.dll`、`DeskDrawer.ico`
- 创建开始菜单快捷方式（`DeskDrawer`）、可选桌面快捷方式；启动夹自启任务 `startup` 默认不勾选，可用 `/TASKS=desktopicon,startup` 启用。
- 升级安装会替换旧版可执行文件并保留单条卸载记录，不触碰用户配置。
- 用户数据保留在 `%APPDATA%\DeskDrawer`、`%LOCALAPPDATA%\DeskDrawer`；公共版与个人版共用配置与单实例互斥体，不要同时运行两份。

## 升级方式

- 1.1.7 / 1.1.8 用户：启动后约 5 秒自动检查，托盘气泡提示；也可「设置 → 关于 → 软件更新 → 检查更新」，点击「立即更新」即可下载、校验并静默替换、重启。
- 1.1.6 及更早：没有更新器，请下载 `DeskDrawer-Setup-1.1.9.exe` 手动安装一次，之后即可自动更新。
- 发布新版本时运行 `python drawer\_dev\release\make_latest.py --setup <安装包> --version <版本号> --repo lucky65474/DeskDrawer --out drawer\dist\latest.json` 生成 `latest.json`，与安装包一起上传到对应 tag 的 GitHub Release。

## 文件校验

| 文件 | 字节数 | SHA-256 |
|---|---:|---|
| DeskDrawer-Setup-1.1.9.exe | 6,093,467 | 5973958B7A25A2428B0EEFF429FA9F52D957FBB7C2F60CED64966FA8FB0BC700 |
| latest.json | 844 | F0CF815D87AA075E14298C4F10F8C751A716E1F15A1D434D0285B3191702B694 |
| payload-1.1.9\DeskDrawer.exe | 2,499,072 | D03CF80401DE9E755523A7396D11D27E1E1EB13395EFCAB4D5D97409CC561581 |
| payload-1.1.9\glass.ps | 4,720 | ED3ECB0C7CC2F52198500AD04BCD458591AE495D04ACF2846132FB718665FD9A |
| payload-1.1.9\pdfium.dll | 7,867,392 | C77F05E64E9F096BF2F1259CB0223510463C895232E4AA4ECA210A4F5C972341 |
| payload-1.1.9\DeskDrawer.ico | 381,038 | A1A652973A47038496AC7E8913FE614A04AC4BFE6458F0405FECEAF6B7231760 |
