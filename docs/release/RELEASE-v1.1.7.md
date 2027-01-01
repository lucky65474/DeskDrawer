# DeskDrawer 1.1.7 发布说明（Public 版）

- 发布日期：2027-01-01
- 版本：1.1.7（文件版本 1.1.7.0）
- 安装包：`DeskDrawer-Setup-1.1.7.exe`（6,090,892 字节）
- 安装包 SHA-256：`239B18EB81A3699B81673FA1DAE4951B91EBA476BF46BFEC81ECCD42377B103B`
- `latest.json` SHA-256：`0680B9010E1B17DBA7477B600F38F13597016251A580367669119014CEADC5FA`
- 安装形态：Inno Setup 6.7.4；当前用户安装，`PrivilegesRequired=lowest`，无需管理员/UAC；默认目录 `%LOCALAPPDATA%\Programs\DeskDrawer`

## 本版变更

1. **自动检查更新 + 应用内下载 + 自动替换更新**
   - 启动自检：应用启动约 5 秒后在后台检查更新（设置中心「关于 › 软件更新 › 启动时自动检查更新」可关闭，ini 键 `updateAutoCheck`，默认开）；同一版本只弹一次托盘气泡，24 小时内不重复自动检查（记录在 `%LOCALAPPDATA%\DeskDrawer\update\state.ini`）。
   - 设置中心「关于」新增「软件更新」区：显示当前版本、检查状态、失败原因；发现新版本时显示版本号、安装包大小与更新说明，可手动「检查更新」或点击「立即更新」。
   - 下载：按 `latest.json` 中 `setup` 列表逐个尝试（GitHub 直连、ghfast.top 镜像、gh-proxy.com 镜像），写入 `%LOCALAPPDATA%\DeskDrawer\update\DeskDrawer-Setup-<版本>.exe.part`，流式校验 SHA-256 与大小，失败自动换下一个源；校验通过后改名为正式文件并显示下载进度。
   - 安装：将当前可执行文件复制为 `%LOCALAPPDATA%\DeskDrawer\update\DeskDrawer-updater.exe`，由它等待主程序退出，备份旧版到 `update\backup\DeskDrawer.exe.prev`，以 `/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /NOCLOSEAPPLICATIONS /NORESTARTAPPLICATIONS /DIR="<安装目录>" /TASKS="<桌面/启动快捷方式原样保留>" /LOG="<update>\apply-setup.log"` 静默覆盖安装；成功后删除下载的安装包并重启新版，失败时尝试从备份恢复旧版，结果写入 `%LOCALAPPDATA%\DeskDrawer\update\last-result.txt`（`OK` / `FAIL`）。
   - 更新源：默认读取 `lucky65474/DeskDrawer` 仓库 release 的 `latest.json`；环境变量 `DESKDRAWER_UPDATE_FEED` 可覆盖（支持分号分隔多个 URL，存在时跳过 24h 节流，供本地/镜像 QA）。
   - **Bootstrap 限制**：1.1.6 及更早版本没有更新器，需要手动下载并安装一次 1.1.7；从 1.1.7 起，只要在 GitHub Release 上传新的 `latest.json` 与对应安装包，应用即可自动推送更新，无需再发新逻辑。
   - **更新仓库**：默认仓库 `https://github.com/lucky65474/DeskDrawer` 已创建；发布 `v1.1.7` Release 并上传 `DeskDrawer-Setup-1.1.7.exe` 与 `latest.json` 两个资产后，默认更新源即生效。发版脚本 `make_latest.py` 可重新生成 `latest.json`，发布新版本时只需上传新的 `latest.json` 与安装包，无需再改应用内逻辑。端到端下载/校验/静默安装/重启流程已使用本地 `python http.server` 模拟更新源验证。

2. **启动自检（v288-update）**
   - `UpdateUtil`（版本解析/比较、SHA-256 计算、文件版本读取、字节大小格式化）、`UpdateManifest`、`UpdateService`（状态机 Idle/Checking/UpToDate/Available/Downloading/Applying/Failed，线程安全）、`UpdateApplier`（独立 `--apply-update` 更新辅助模式）新增；`UpdateSelfTest.cs` 增加 28 条纯逻辑断言（版本比较、清单校验、参数加引号/转义、同版本覆盖安装许可等）。
   - 主程序启动时先检查 `--apply-update`，再进入正常启动或 `--selftest`。

3. **支持 DeskDrawer：设置 › 关于新增支付宝 / 微信赞助二维码**
   - 设置中心「关于」新增「支持 DeskDrawer」分组，内嵌两张 520×520 收款码（资源名 `DeskDrawer.sponsor.alipay.png`、`DeskDrawer.sponsor.wechat.png`，白底圆角卡片 + 轻边框，深/浅主题均可读），说明文字为「DeskDrawer 官方版本永久免费、无广告，数据全部保存在本地。如果它帮到了你，可以扫码自愿赞助；赞助完全自愿，不影响任何功能与更新。」
   - 个人版与公共版均显示（`strip_public` 不裁剪该分组与资源）；不弹窗、不加菜单入口、不出现「购买/付费/解锁」字样。
   - 打包脚本 `build.ps1` 以 `/resource:` 嵌入两张 PNG，公共版打包会自动携带；自检新增 2 条资源断言。

4. **悬停：卡片不再随图标抬起，命中区保持静止**
   - `HoverDockController` 的 `DockPlan` 不再平移卡片（`CardLiftOf` 恒为 0），悬停抬升只作用于图标/缩略图视觉层（`IconLift` 通过 `TranslateTransform` 上移），下拉关闭/切卡时归零。
   - 修复鼠标停在卡片下沿或图标与文字间隙附近时，悬停卡片上移导致指针离开热区、反复进出造成的"一抽一抽"。
   - 列表行（单行/双行）与网格、紧凑、工作台共用同一套修复；邻项避让（`DockShiftOf`）不变。

5. **右缘拉手：点击更跟手、展开更顺滑**
   - 拉手胶囊保持固定尺寸 `OpenW×OpenH`，静止态通过 `ScaleTransform` 从 `ThinW/OpenW × ThinH/OpenH` 缩放呈现，展开/收回不再触发布局动画；展开 190ms、收回 120ms。
   - 鼠标轮询改为 Input 优先级、8ms 间隔；点击在 `PollCursor` 中识别后通过 `RequestOpen()` 以 `Dispatcher.BeginInvoke(Input)` 异步打开抽屉，不再阻塞轮询循环。
   - 开发/QA 钩子：`DESKDRAWER_QA_HANDLE_CLICK=1` 可在隔离环境中模拟一次点击（正常使用无影响）。

6. **玻璃显现：柔光扫光改为一次性的平移变换、色彩更克制**
   - `GlassReveal` 的遮罩扫光从 Canvas.Left + 永久重复动画改为 `TransformGroup(Rotate -18°) + TranslateTransform`，单次 1200ms 从 -300 到 1600 平移；到点结束，不再常驻重复动画。
   - 遮罩渐变色改为中性低对比灰白，去掉饱和蓝色斜带；显现计时器改用 Input 优先级 12ms。
   - 等待首帧/几何稳定的 800ms 上限、240ms 玻璃淡入、180ms 内容淡入（延迟 20ms）、160ms 扫光淡出与 160ms 退出淡出均保持不变。

7. **紧凑胶囊悬停：邻项放大与平移进一步收敛**
   - 中心胶囊仍为 1.07×；相邻胶囊缩放 1.03× → **1.012×**，平移 ±4 → **±1.5 DIP**；次邻平移 ±1.5 → **±0.5 DIP**、缩放保持 1.0×；其余项不动。
   - 展开、淡出、Tooltip 抑制与 `reducedMotion` 行为沿用 1.1.6。

## 验证

- 个人版自检 **1081 项全部通过（0 失败）**；1.1.6 为 1043 项，1.1.7 周期新增 8 条 v287 断言、28 条 updater 断言（版本比较、清单校验、参数加引号/转义、同版本覆盖安装许可等）与 2 条赞助码资源断言（`sponsor qr streams`、`sponsor qr names`）。
- 公共版自检 **1081 项全部通过（0 失败）**；由 `build_public.py` 在独立暂存目录 `public-src` 中裁剪构建，`strip_public` 后无个人版特性残留（Folia、Stage、SearchWin、Pet 四文件已移除）。
- 架构门禁：个人版 types=240 edges=1164 layers=6 cycles=0 upward=0 PASS；公共版 types=233 edges=1147 layers=6 cycles=0 upward=0 PASS。
- 对比度门禁与质量门禁通过（7 套内置主题、449 条 bug 目录、属性/回归测试 61 条、不变量 15 条、性能基线 10 项）。
- 公共版 exe `public-src\bin\DeskDrawer.exe`：2,492,416 字节，文件版本 1.1.7.0、产品版本 1.1.7，SHA-256 `E79B7FFAB42196E3DC6AFD5DF5AB87519124B1EC57FCAB2737B45B0814B06E8C`。
- 安装验证：最终 1.1.7 安装包复制到 `%LOCALAPPDATA%\Temp\dd-upd-qa\` 后静默安装成功（exit 0），安装目录内 `DeskDrawer.exe` 为 2,492,416 字节、文件版本 1.1.7.0、SHA-256 与公共版一致；启动后日志 `sponsor qr ok DeskDrawer.sponsor.alipay.png 520x520`、`sponsor qr ok DeskDrawer.sponsor.wechat.png 520x520`，关于页实际截图为 `drawer\_dev\qa_v288\evidence\final-1.1.7-sponsor-about.png`（支付宝/微信两枚二维码与说明文字完整可见）。
- 自动更新完整端到端（本地 `python http.server` 更新源；基线为公共版 1.1.7 安装在 `%LOCALAPPDATA%\Temp\dd-upd-qa\fullflow\app`）：
  - 自动检查：`update check ok http://127.0.0.1:8765/latest.json version=1.1.8`、`update available version=1.1.8 current=1.1.7`、`update balloon 发现新版本 1.1.8`。
  - 关于页更新卡：`update ui phase=Available cur=1.1.7 ver=1.1.8`，按钮「检查更新」「立即更新」与说明、大小（5.6 MB）正常显示。
  - 点击「立即更新」：`update download start` → `update download ok size=5842796`（SHA-256 校验通过）→ `update apply spawn` → `update apply -> quit`；helper 日志 `update apply start`、`update apply run setup=...`、`update apply setup exit=0`、`update apply ok version=1.1.8.0`。
  - 结果：`last-result.txt` 为 `OK\n1.1.8\n`；安装目录 `DeskDrawer.exe` 更新为 1.1.8.0（2,238,976 字节，SHA-256 与测试用 1.1.8 安装包 payload 一致）；`apply-setup.log` 结束于 `Installation process succeeded.`；下载的安装包被清理、旧版备份保留；helper 自动拉起 1.1.8 并写日志 `build v1.1.8-qa`。
  - 另单独验证 helper（同版本 1.1.7 覆盖安装）：`last-result.txt` 为 `OK\n1.1.7\n`，备份与 `apply-setup.log` 正常，应用重启成功。
  - 说明：为不改动最终 1.1.7 版本，端到端测试中的 1.1.8 安装包是复制公共版 1.1.7 构建配置仅临时改版本号与 BuildTag 生成的 QA 包（`drawer\_dev\qa_v288\v118\`），未纳入发布产物。

## 安装包行为

- 安装文件：`DeskDrawer.exe`、`glass.ps`、`pdfium.dll`、`DeskDrawer.ico`
- 创建开始菜单快捷方式（`DeskDrawer`）、可选桌面快捷方式；启动夹自启任务 `startup` 默认不勾选，可用 `/TASKS=desktopicon,startup` 启用。
- 升级安装会替换旧版可执行文件并保留单条卸载记录，不触碰用户配置。
- 用户配置与缓存位于 `%APPDATA%\DeskDrawer`、`%LOCALAPPDATA%\DeskDrawer`（更新缓存与日志在 `%LOCALAPPDATA%\DeskDrawer\update`）。用户的画布分组、标签、撤销历史、主题等数据保存在 `%APPDATA%\DeskDrawer`，安装/升级不会修改；公共版与个人版共用同一配置与单实例互斥体，不要同时运行两份。

## 卸载

- 设置 → 应用 → 已安装的应用 → DeskDrawer，或运行安装目录下 `unins000.exe`；卸载会移除安装目录、快捷方式与卸载注册表项，但不会删除用户数据目录。

## 文件校验

| 文件 | 字节数 | SHA-256 |
|---|---:|---|
| DeskDrawer-Setup-1.1.7.exe | 6,090,892 | 239B18EB81A3699B81673FA1DAE4951B91EBA476BF46BFEC81ECCD42377B103B |
| latest.json | 767 | 0680B9010E1B17DBA7477B600F38F13597016251A580367669119014CEADC5FA |
| payload-1.1.7\DeskDrawer.exe | 2,492,416 | E79B7FFAB42196E3DC6AFD5DF5AB87519124B1EC57FCAB2737B45B0814B06E8C |
| payload-1.1.7\glass.ps | 4,720 | ED3ECB0C7CC2F52198500AD04BCD458591AE495D04ACF2846132FB718665FD9A |
| payload-1.1.7\pdfium.dll | 7,867,392 | C77F05E64E9F096BF2F1259CB0223510463C895232E4AA4ECA210A4F5C972341 |
| payload-1.1.7\DeskDrawer.ico | 381,038 | A1A652973A47038496AC7E8913FE614A04AC4BFE6458F0405FECEAF6B7231760 |

## latest.json

```json
{
  "version": "1.1.7",
  "publishedAt": "2027-01-01T06:35:49Z",
  "setup": [
    "https://github.com/lucky65474/DeskDrawer/releases/download/v1.1.7/DeskDrawer-Setup-1.1.7.exe",
    "https://ghfast.top/https://github.com/lucky65474/DeskDrawer/releases/download/v1.1.7/DeskDrawer-Setup-1.1.7.exe",
    "https://gh-proxy.com/https://github.com/lucky65474/DeskDrawer/releases/download/v1.1.7/DeskDrawer-Setup-1.1.7.exe"
  ],
  "sha256": "239b18eb81a3699b81673fa1dae4951b91eba476bf46bfec81eccd42377b103b",
  "size": 6090892,
  "notes": "DeskDrawer 1.1.7 自动更新：启动自检、应用内自动下载与 SHA-256 校验安装；设置中心「关于 › 软件更新」可手动检查更新。",
  "page": "https://github.com/lucky65474/DeskDrawer/releases/latest"
}
```

发布新版本时运行 `python drawer\_dev\release\make_latest.py --setup <安装包> --version <版本号> --repo lucky65474/DeskDrawer --out drawer\dist\latest.json` 重新生成 `latest.json`，与安装包一起上传到对应 tag 的 GitHub Release 即可。

## 个人版说明

- 作者自用的个人版已同步升级：BuildTag `v288b-sponsor`，`%LOCALAPPDATA%\DeskDrawer\DeskDrawer.exe` 2,516,480 字节，SHA-256 `9E3AFBEC449BEBBFCA693D0B16301FD9582AA6DA82BD5462BF4872FBA816D5BF`，文件版本 1.1.7.0，自检 1081 项通过，快照 `drawer\_versions\20270101-143359-v288b-sponsor`，部署 pid 22472。保留 Folia 搜歌、小黑桌宠、Nexus 看门狗；个人版不显示更新 UI（`#if DESKDRAWER_PUBLIC`），但关于页同样包含赞助二维码。
- 公共版由 `drawer\_dev\release\build_public.py` 在独立暂存目录 `public-src` 中裁剪构建，不修改个人版源码与已部署文件。
- 项目 README 与赞助说明由 lead 统一补写；本发布说明、`SHA256SUMS.txt`、安装包与 `latest.json` 已同步为最终含赞助二维码的构建。
