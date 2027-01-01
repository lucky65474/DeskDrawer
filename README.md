# DeskDrawer（抽屉）

> 常驻屏幕右缘的轻量 Windows 桌面收纳抽屉。单个原生 WPF 应用，无广告，数据全部保存在本地。

[下载最新版](https://github.com/lucky65474/DeskDrawer/releases/latest) · [发布说明](docs/release/RELEASE-v1.2.0.md) · [许可证 AGPL-3.0](LICENSE)

![DeskDrawer 设置 › 关于（含软件更新与赞助码）](docs/screenshots/about-sponsor.png)

## 功能

- **标准抽屉 / 工作台**：平时收在屏幕右缘的拉手（也可用热键 `Ctrl+Shift+D` 打开）；标准抽屉负责快速取放，工作台把桌面应用、文件和收纳盒摊开成画布墙，适合集中整理。
- **拖拽与整理**：把桌面文件拖进抽屉、收纳盒或页签即可归类；支持框选、多选、Ctrl 拖拽复制、跨盘移动、冲突时替换/跳过/自动改名，以及撤销（`Ctrl+Z`，含跨重启的操作记录）。
- **收纳盒与画布**：收纳盒是真实文件夹，可新建、置顶、排序、重命名和查看容量；画布用来给应用和桌面文件做视图分组（不改动磁盘上文件的位置），支持内置自动分类画布和自定义画布。
- **文件操作**：打开、打开方式、重命名（含批量重命名）、复制/剪切/粘贴、移动到…/复制到…、新建文件夹、删除/回收站、压缩为 ZIP/RAR/7Z、解压到当前/新建文件夹、图片与部分文档转换。
- **搜索**：跨应用/文件/收纳搜索，支持拼音首字母与语义词扩展（如 `erke`、`今天`、`表格`）；可按文件类型、标签和画布筛选。
- **外观**：8 套内置主题（Fluent / Graphite / Paper / Ocean 海雾等风格），支持自定义主题包、背景图/静态壁纸、真玻璃/亚克力/不透明材质与鼠标光晕（平滑跟随）、动效可关闭。
- **图标悬停三档**：设置 › 外观 › 图标悬停效果 可切换 静态 / 停稳轻抬（默认）/ 经典 Dock 1.1.7 三档手感。
- **收纳盒固定位置与迁移**：收纳盒固定使用所选父文件夹下的 `DeskDrawer收纳盒`；旧收纳位置首次打开会弹出可勾选迁移清单（默认全选；宽目录默认不勾选；同名自动改名 ` (2)`；失败回滚，支持暂不迁移）。
- **六步新手引导**：欢迎 / 主题 / 材质与鼠标 / 收纳盒位置 / 文件操作 / 效率与启动，一步一页、可跳过，短标签在窄抽屉下完整显示。
- **自动更新（1.1.7 起）**：启动自检更新，在「设置 → 关于 → 软件更新」中可手动检查、下载、校验 SHA-256 并静默安装后重启。

## 安装

1. 在 [Releases](https://github.com/lucky65474/DeskDrawer/releases/latest) 下载最新 `DeskDrawer-Setup-<版本>.exe`。
2. 双击安装。当前用户安装，默认目录 `%LOCALAPPDATA%\Programs\DeskDrawer`，无需管理员权限。
3. 安装后启动，屏幕右缘出现拉手；点击拉手或按 `Ctrl+Shift+D` 打开抽屉。

系统要求：Windows 10 / 11 x64（使用系统自带的 .NET Framework 4.x / WPF）。安装包目前没有代码签名，首次运行可能触发 SmartScreen 提示；请核对 [SHA256SUMS.txt](docs/release/SHA256SUMS.txt) 与 [发布说明](docs/release/RELEASE-v1.2.0.md)。

## 自动更新说明

- 更新源：本仓库 Release 的 `latest.json`（默认 `https://github.com/lucky65474/DeskDrawer/releases/latest/download/latest.json`，失败时回退 `ghfast.top` / `gh-proxy.com` 镜像）。
- 检查到新版本后：托盘气泡提示，并在「设置 → 关于 → 软件更新」显示版本、大小与更新说明；点击「立即更新」后下载到 `%LOCALAPPDATA%\DeskDrawer\update\`，校验 SHA-256 与大小，然后由独立更新辅助进程静默安装并重启。
- 1.1.6 及更早版本没有更新器，需要手动安装一次（当前为 1.2.0）；从 1.1.7 起可自动升级到后续版本。
- 设置中心可关闭「启动时自动检查更新」；开发/测试可用环境变量 `DESKDRAWER_UPDATE_FEED` 指定更新源（支持分号分隔多个 URL）。
- 发布新版本：用 `latest.json` 指向新安装包并上传到新 Release 即可，详情见发布说明与 `drawer/_dev/release/make_latest.py`（开发仓库）。

## 赞助

DeskDrawer 官方版本永久免费、无广告，数据全部保存在本地。如果它帮到了你，可以在应用内「设置 → 关于」扫码自愿赞助；赞助完全自愿，不影响任何功能与更新。

| 支付宝 | 微信 |
| --- | --- |
| ![支付宝收款码](docs/sponsor/alipay.png) | ![微信收款码](docs/sponsor/wechat.png) |

## 从源码构建

公共版源码位于 `src/`（与发布安装包对应的公开源码；个人版不公开）。构建只需要 Windows 自带的 .NET Framework 4.x（`csc.exe` 与 WPF 程序集），`glass.ps` 已随源码提供，无需额外 SDK：

```powershell
$env:DESKDRAWER_PUBLIC = '1'
powershell.exe -ExecutionPolicy Bypass -NoProfile -File .\src\build.ps1
```

产物为 `src\bin\DeskDrawer.exe`（`glass.ps` 同目录）。`build.ps1` 中路径是 Windows 形式；如需在其它目录或环境构建，可按实际路径调整。

## 许可证

本项目以 [GNU Affero General Public License v3.0](LICENSE)（AGPL-3.0）开源。你可以自由使用、修改和分发，但分发修改版或通过网络提供修改版时须按 AGPL-3.0 提供对应源码。公共版源码不包含个人版功能（如桌宠、Folia 联动等）。
