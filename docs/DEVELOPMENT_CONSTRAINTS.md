# 开发环境与测试约束

本文记录 GitDesk 的构建环境、验证方式和已知技术边界，方便贡献者复现问题和判断改动范围。

## 构建环境

| 项目 | 约束 |
| --- | --- |
| 操作系统 | Windows 10 / 11 |
| SDK | .NET 10 SDK（`net10.0-windows`） |
| UI | WPF，浅色 Fluent 主题 |
| Git 库 | LibGit2Sharp 0.32.0 |
| 解决方案 | `GitDesk.slnx` |
| 安装包 | Inno Setup 6（仅打包时需要） |
| SSH | 依赖系统 Git for Windows |
| Linux 移植版 | 任意 x64 发行版，`net10.0` + `IceTeaGroup.WPF-NT` 运行时，SDL3 |

本机开发时如果 `dotnet` 不在 PATH，可使用固定 SDK 路径（本项目开发机为 `C:\dotnet\dotnet.exe`）。

## 常用命令

```powershell
dotnet build GitDesk.slnx
dotnet run --project src\GitDesk.Windows
```

服务层自测：

```powershell
.\src\GitDesk.Windows\bin\Debug\net10.0-windows\GitDesk.Windows.exe --selftest "C:\path\to\repo" selftest.txt
```

截图自检：

```powershell
$out = "$env:TEMP\gitdesk-snapshots"
Remove-Item $out -Recurse -Force -ErrorAction SilentlyContinue
.\src\GitDesk.Windows\bin\Debug\net10.0-windows\GitDesk.Windows.exe --snapshot $out .
```

安装包：

```powershell
pwsh -ExecutionPolicy Bypass -File installer\build.ps1
```

Linux 移植版：

```bash
dotnet publish -c Release -r linux-x64 --self-contained false -o out
cp run.sh out/ && chmod +x out/run.sh
./out/run.sh --selftest /tmp/some-repo /tmp/selftest.txt
```

## 测试覆盖

| 层级 | 方式 | 覆盖内容 |
| --- | --- | --- |
| 编译 | `dotnet build` | XAML、资源字典、C# 编译 |
| 服务层 | `--selftest` | 初始化、状态、暂存、提交、diff、历史、详情、分支、快照、外部仓库读取 |
| 视觉 | `--snapshot` | 欢迎、变更、历史、分支、远程、设置、仓库管理、无 Git 引导 |
| 安装包 | 静默安装 / 卸载 | 安装目录、开始菜单、卸载注册表、已安装程序启动 |
| 云编译 | GitHub Actions | windows-latest 构建、自测、发布、Inno 编译 |

截图和自测都必须在无界面模式下完成，不依赖桌面登录状态。

## 平台与 Git 能力边界

- **SSH**：LibGit2Sharp 0.32 没有 SSH 私钥凭据，`git@` / `ssh://` 交给系统 `git` 子进程，通过 `GIT_SSH_COMMAND` 注入私钥，`GIT_TERMINAL_PROMPT=0` 防止挂起
- **HTTPS**：走 libgit2 原生传输；凭据由应用从设置读取
- **rebase**：libgit2 没有对应 API，分支页「变基到选中」走系统 `git rebase`
- **标签管理**：独立对话框，可创建轻量 / 附注标签、删除本地标签、推送到远程
- **冲突**：pull / merge / cherry-pick 冲突只提示，需要在变更页或外部工具解决
- **大仓库**：历史页一次读取 300 条，没有分页
- **WPF**：`Window` 不能设置 `RenderTransform`，窗口动画使用透明度与缩放变换组合

## Linux 移植版约束

- 工程在 `src/GitDesk.Linux`，SDK 为 `IceTeaGroup.WPF-NT`（`net10.0`），`AssemblyName` / `RootNamespace` 仍为 `GitDesk.Windows`，以共用命名空间和资源
- 自包含 publish 不可用：WPF-NT 的 win32compat 钩子报找不到 dotnet host，必须 `--self-contained false`，目标机需要 .NET 10 运行时
- 需要 `libSDL3.so.0`；`run.sh` 负责建 `libSDL3.so` 软链并注入 `DOTNET_ROOT`、`GITDESK_GIT_EXE`、`XAUTHORITY`
- 没有 DPAPI：`AppSettings` 在非 Windows 下把凭据存成带标记的 Base64，配置目录按 600 权限落盘
- GCM 查找覆盖 `git-credential-manager` / `-core` / `gcm`，目录含 `~/.local/bin`、`~/.local/share/gcm-core`、`/usr/local/bin` 等，不能只按 Windows 的 `.exe` 命名判断
- 设置对话框用「滚动区 + 固定页脚」两行布局，按 `SystemParameters.WorkArea` 限高并在增高后重新居中，避免小屏 / 缩放把按钮挤出屏幕
- 无界面自测 `--selftest` 可直接跑；视觉核对用 `Xvfb` + `--snapshot`
- 已在 i3-3110M（x86-64-v2，有 AVX 无 AVX2）上实测通过，libgit2 与 WPF-NT 的依赖走运行时 CPUID 分支

## UI 约束

- 背景 `#F3F3F3`、卡片 `#FFFFFF`、边框 `#E5E5E5`、强调蓝 `#0F6CBD`、危险红 `#C42B1C`
- 顶栏 64 高，侧栏 216 宽，页面标题 26px semibold，卡片圆角 8
- 导航指示条由 MainWindow 的 `NavIndicator` 覆盖层绘制，`Canvas.Top` + `Height` 做 220ms 动画
- 列表行错峰淡入：24ms 步进、180ms 淡入、7px 上浮，最多前 10 行
- 所有动画遵循系统「显示动画」开关；`--snapshot` 时抑制动画，避免透明帧
- 英文文案比中文长，固定宽度列要留余量；仓库列表状态列已使用短文案
- 托盘消息挂在主窗口 HWND 上；隐藏用 `Hide()`，不要在可见窗口上改 `ShowInTaskbar`，否则 WPF 会重建句柄，托盘回调和单实例广播都会失效
- 单实例使用命名 Mutex + `WM_APP+1` 托盘消息 + 自定义广播消息；第二个进程只唤醒已有窗口，不创建第二套托盘图标
- 关闭策略只存 `ask` / `background` / `exit` 三个值；首次询问框被右上角 X 关闭时视为取消本次关闭，不能误退出

## 本地化约束

- 资源字典：`src/GitDesk.Windows/Localization/Strings.zh-CN.xaml`、`Strings.en-US.xaml`
- 代码取文案用 `Loc.T` / `Loc.F`；XAML 用 `DynamicResource`
- 新增 key 必须同时补两份字典，否则界面会直接显示 key
- 当前支持 `auto` / `zh-CN` / `en-US`；`auto` 按系统 UI 语言选择，系统为 `zh*` 用简体中文，其余用英文

## CI 约束

- 工作流运行在 `windows-latest`，需要 `actions/setup-dotnet` 安装 .NET 10
- Inno Setup 通过 Chocolatey 安装，`installer/build.ps1` 会自动查找 ISCC
- 安装包使用自包含 `win-x64` 发布；`SatelliteResourceLanguages` 仅保留 `en;zh-Hans`，避免携带无关的 WPF 语言资源
- 安装向导图由 `installer/assets/generate_wizard_images.py` 生成，固定 164×314 / 55×55；修改品牌素材后重跑脚本
- Windows 11 不允许安装程序静默固定任务栏，ISS 只写入 `User Pinned\TaskBar` 并在完成页提示从开始菜单右键固定；不要改 `Taskband` 二进制
- 版本号从 `CHANGELOG.md` 顶部读取，通过 `-Version` 传给发布和安装包脚本，不直接改多个文件
- 发布工作流只在 CHANGELOG 变更或手动触发时运行；tag 已存在则跳过，避免重复 Release
- Linux 两套工作流都跑在 `ubuntu-latest`：`linux-build.yml` 负责 push / PR 回归，`windows-release.yml` 里的 `linux-package` 作业负责把 `GitDesk-<版本>-linux-x64.tar.gz` 挂到同一个 Release
- Linux 包必须包含 `run.sh` 与 `Assets/app-icon.png`，`run.sh`、`GitDesk.Windows` 保持可执行位；自测在 `xvfb-run` 下跑，不能用真实显示环境假设
- `IceTeaGroup.WPF-NT` / `IceTeaGroup.SystemDrawing-NT` 来自 nuget.org 公开源，Linux runner 不需要额外私有源
