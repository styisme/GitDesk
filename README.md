**简体中文** | [English](README_EN.md)

# GitDesk

[![Windows build](https://github.com/styisme/GitDesk/actions/workflows/windows-build.yml/badge.svg)](https://github.com/styisme/GitDesk/actions/workflows/windows-build.yml)
[![Linux build](https://github.com/styisme/GitDesk/actions/workflows/linux-build.yml/badge.svg)](https://github.com/styisme/GitDesk/actions/workflows/linux-build.yml)
[![Release](https://github.com/styisme/GitDesk/actions/workflows/windows-release.yml/badge.svg)](https://github.com/styisme/GitDesk/actions/workflows/windows-release.yml)
[![Version](https://img.shields.io/badge/version-0.9.2-512BD4)](CHANGELOG.md)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%2B%20%7C%20Linux%20x64-brightgreen)]()
[![Made with AI](https://img.shields.io/badge/made%20with-AI-FF6B6B)](docs/AI_DISCLOSURE.md)

一个原生 Git 客户端：**.NET 10 + WPF + LibGit2Sharp**，浅色 Fluent 界面，覆盖日常的仓库浏览、暂存提交、历史、分支与远程协作。主体是 Windows 安装包版，另提供 Linux 移植版（同一套界面，见下方「Linux（移植版）」）。

底层 Git 能力由 libgit2（LibGit2Sharp 0.32）提供；HTTPS 走原生实现，SSH 地址交给系统 Git 完成。

**下载最新版**：[GitDesk Releases](https://github.com/styisme/GitDesk/releases/latest) · Windows 10/11 x64 安装包约 45 MB、自带 .NET 运行时 · Linux x64 提供移植版源码与分发包

## AI 生成声明

本项目由 AI 辅助开发。AI 参与代码、界面与文档的起草和迭代；需求定义、Windows 与 Linux 真机验证、安装包验收与发布决策由维护者负责。详细范围见 [docs/AI_DISCLOSURE.md](docs/AI_DISCLOSURE.md)，开发规则见 [docs/AI-DEVELOPMENT-GUIDELINES.md](docs/AI-DEVELOPMENT-GUIDELINES.md)。

## 为什么是 GitDesk

- **原生轻量**：.NET 10 + WPF，没有 Electron / WebView 外壳；安装包自带运行时，目标机器不用装 .NET。
- **常用操作集中**：打开、克隆、暂存、提交、历史、分支、远程都在一个窗口完成，不用来回切终端。
- **多仓库省事**：添加、扫描、批量 fetch + pull，适合同时维护多个项目。
- **后台常驻**：关闭可留在托盘，再次启动会唤醒原窗口，不会出现第二个托盘图标。
- **中英双语**：首次启动跟随系统语言，设置里切换后立即生效。

## 版本与状态

当前版本 **0.9.2**：Windows 安装包已发布，Linux 移植版源码同时进入主仓库。完整历史见 [CHANGELOG.md](CHANGELOG.md)；下一阶段方向见 [docs/ROADMAP.md](docs/ROADMAP.md)。这是方向性清单，不是版本承诺。

## 功能

- 打开任意含 `.git` 的目录、初始化新仓库、克隆远程仓库（带进度）
- 批量克隆：输入 GitHub 用户名，读取其仓库列表，勾选后依次克隆到同一个根目录；可过滤 fork / 归档仓库，已存在的仓库自动跳过
- 变更页：已暂存 / 未暂存两栏，双击暂存或取消暂存，行级 diff 上色，丢弃改动；可按块或按行暂存
- Diff 增强：并排 / 统一视图、忽略空白、左右同步滚动、词级高亮；图片显示新旧两版预览
- 冲突处理：变更页横幅列出冲突，可打开双栏视图整文件选用「我的 / 对方」并自动暂存，也可暂存全部冲突、继续或中止 merge / cherry-pick / revert / rebase
- 提交、提交并推送；支持 amend、软重置、revert、reflog；提交身份可在设置里配置
- 提交历史、提交详情、与父提交的单文件补丁，支持 cherry-pick；默认加载 300 条并可继续加载，可按消息 / 作者搜索，支持单文件历史与 blame
- 分支：新建、切换、重命名、删除、合并、变基；检出远程分支并自动建立上游跟踪；可删除远程分支、设置上游、`fetch --all --prune` 清理失效远程分支
- 储藏与标签：创建 / 应用 / 弹出 / 删除 stash，创建 / 删除 / 推送标签
- 远程：添加 / 删除远程，fetch、pull、push，显示领先 / 落后
- 多仓库管理：添加、扫描目录、批量 fetch + pull、移出列表、批量删除本地仓库；每个仓库显示当前分支 / 领先落后 / 改动数，可把单个仓库在新窗口打开
- 自动 fetch：设置页可开启「打开仓库时自动 fetch」，在后台更新远程跟踪分支，不改动工作区
- 主题：浅色 / 深色 / 高对比 / 跟随系统，设置里切换即时生效
- 命令面板与快捷键：`Ctrl+K` 搜索并执行常用命令，`Ctrl+O` 打开仓库、`Ctrl+R`/F5 刷新、`Alt+1..4` 切页
- 触控板与滚轮：像素级平滑滚动，列表到边界后继续滚外层页面；支持 Shift+滚轮与触控板横向手势，长列表按像素滚动
- 更新检查：命令面板「检查更新」读取 GitHub Releases，有新版本可下载并启动安装包
- 资源管理器右键：安装包注册「Open in GitDesk」，在文件夹或文件夹空白处直接打开当前目录
- HTTPS 用户名 / Token；「用 GitHub 登录…」借系统 GCM 走浏览器 OAuth，token 自动读回
- 软件内代理：设置页可选跟随系统 / 不使用代理 / 手动 HTTP(S) 代理，统一作用于 GitHub API、HTTPS 克隆与拉取推送、更新检查、Git 下载、系统 Git 和 GCM 登录；支持代理认证与连接测试
- GitHub 协作：当前仓库的 GitHub 远程可创建 Pull Request、远程 Tag、Release，并在软件内下载 Actions 构建产物；沿用设置中的 Token 与代理
- GitHub 仓库管理：在当前账号或组织下新建公开 / 私有仓库，可选本地父目录并在创建后自动克隆打开；可修改描述、主页、Topics、默认分支、可见性与归档状态，管理协作者与分支保护
- Pull Request 与 Issues：独立管理窗口支持状态筛选、详情、合并（merge / squash / rebase）、关闭重开、评论、标签、reviewer 与审查；Issue 可创建、评论、指派、加标签和设置里程碑
- Release、Tag 与 Actions：编辑 / 发布 / 删除 Release，上传与删除附件、查看下载次数，删除远程 Tag；查看 Actions 运行、重跑、取消、下载日志、手动触发 workflow 与删除产物
- 账号与仓库：查看当前账号及 Token 可见的仓库，按名称 / 描述搜索，支持 Fork、Star / Watch 与打开仓库
- 首次启动检查系统 Git，缺失时询问并自动安装（winget → 官方安装包）；拒绝后隐藏依赖 Git 的入口
- 设置页式 Fluent 外观：灰底白卡、细分隔线、导航胶囊；支持浅色 / 深色 / 高对比，导航蓝色指示条滑动、列表行错峰淡入、diff 切换淡入
- 中英双语界面：首次启动跟随系统语言，也可在「设置 → 语言」手动切换，保存后立即生效
- 后台常驻：点 X 可留在系统托盘，首次关闭会询问「后台运行 / 退出」并支持记住选择；设置页可改无需询问
- 单实例：已在后台时再次启动会唤醒原窗口，不会开第二个托盘图标
- 窗口入场、页面切换、状态栏与忙碌条淡入淡出，统一遵循系统「显示动画」开关
- Linux 移植版：同一套 WPF 界面（WPF-NT 运行时 + SDL3），本地操作走 libgit2、SSH / 变基 / 逐行暂存交给系统 Git；设置、主题、GitHub 协作与 Windows 版一致

## 截图

`--snapshot` 离屏渲染（非桌面截屏）。先看界面巡览，再看各页面静态图；图片走 jsDelivr CDN，避免 GitHub raw 域名在部分网络不可达。

<p align="center">
  <img src="https://gcore.jsdelivr.net/gh/styisme/GitDesk@20367f6/docs/screenshots/gitdesk-overview-0.9.0.gif" width="860" alt="GitDesk 界面巡览">
</p>

<table>
  <tr>
    <td align="center" width="50%"><img src="https://gcore.jsdelivr.net/gh/styisme/GitDesk@20367f6/docs/screenshots/01-welcome.png" width="420" alt="欢迎页"><br><b>欢迎页</b><br>打开、克隆或初始化仓库</td>
    <td align="center" width="50%"><img src="https://gcore.jsdelivr.net/gh/styisme/GitDesk@20367f6/docs/screenshots/02-status.png" width="420" alt="变更页"><br><b>变更页</b><br>暂存 / 未暂存与行级 diff</td>
  </tr>
  <tr>
    <td align="center"><img src="https://gcore.jsdelivr.net/gh/styisme/GitDesk@20367f6/docs/screenshots/03-log.png" width="420" alt="历史页"><br><b>历史页</b><br>提交详情、补丁与 cherry-pick</td>
    <td align="center"><img src="https://gcore.jsdelivr.net/gh/styisme/GitDesk@20367f6/docs/screenshots/04-branch.png" width="420" alt="分支页"><br><b>分支页</b><br>新建、切换、合并、删除</td>
  </tr>
  <tr>
    <td align="center"><img src="https://gcore.jsdelivr.net/gh/styisme/GitDesk@20367f6/docs/screenshots/05-remote.png" width="420" alt="远程页"><br><b>远程页</b><br>fetch / pull / push 与领先落后</td>
    <td align="center"><img src="https://gcore.jsdelivr.net/gh/styisme/GitDesk@20367f6/docs/screenshots/06-settings.png" width="420" alt="设置页"><br><b>设置页</b><br>身份、凭据、语言与关闭行为</td>
  </tr>
  <tr>
    <td align="center"><img src="https://gcore.jsdelivr.net/gh/styisme/GitDesk@20367f6/docs/screenshots/20-github.png" width="420" alt="GitHub 工具"><br><b>GitHub 工具</b><br>PR / Tag / Release / Actions 产物 / 仓库设置</td>
    <td align="center"><img src="https://gcore.jsdelivr.net/gh/styisme/GitDesk@20367f6/docs/screenshots/21-create-github.png" width="420" alt="新建 GitHub 仓库"><br><b>新建 GitHub 仓库</b><br>在当前账号或组织下创建公开 / 私有仓库</td>
  </tr>
  <tr>
    <td align="center"><img src="https://gcore.jsdelivr.net/gh/styisme/GitDesk@20367f6/docs/screenshots/22-github-settings.png" width="420" alt="仓库高级设置"><br><b>仓库高级设置</b><br>Topics、默认分支、协作者与分支保护</td>
    <td align="center"><img src="https://gcore.jsdelivr.net/gh/styisme/GitDesk@20367f6/docs/screenshots/25-github-actions.png" width="420" alt="Actions 运行"><br><b>Actions 运行</b><br>运行记录、重跑、日志与手动触发</td>
  </tr>
  <tr>
    <td align="center"><img src="https://gcore.jsdelivr.net/gh/styisme/GitDesk@20367f6/docs/screenshots/07-repos.png" width="420" alt="仓库管理页"><br><b>仓库管理页</b><br>添加、扫描与批量更新</td>
    <td align="center"><img src="https://gcore.jsdelivr.net/gh/styisme/GitDesk@20367f6/docs/screenshots/08-git-setup.png" width="420" alt="无 Git 时的安装引导"><br><b>Git 安装引导</b><br>首次启动检测与自动安装</td>
  </tr>
  <tr>
    <td align="center"><img src="https://gcore.jsdelivr.net/gh/styisme/GitDesk@20367f6/docs/screenshots/09-close-choice.png" width="420" alt="关闭询问"><br><b>关闭询问</b><br>后台运行 / 退出，支持记住选择</td>
    <td></td>
  </tr>
</table>

如果图片仍显示为破图，按 `Ctrl+F5` 刷新；直接打开 `blob/.../xxx.png` 的文件页仍走 GitHub raw 主机，可能继续破图，用上面的 CDN 地址即可。

## 技术栈与结构

```
GitDesk.slnx
.github/workflows/
├── windows-build.yml         # push / PR：编译、自测、出安装包 artifact
├── linux-build.yml           # push / PR：publish linux-x64、自测、出 tar.gz artifact
└── windows-release.yml       # CHANGELOG 变更：打 tag、发 GitHub Release（含 Linux tar.gz）
installer/
├── GitDesk.iss                # Inno Setup 6 安装脚本（中英双语、开始菜单/桌面/任务栏快捷方式）
├── build.ps1                  # 一键发布 + 编译安装包
└── Languages/                 # 简体中文安装界面语言包
src/GitDesk.Windows/
├── App.xaml(.cs)              # 启动、--selftest / --snapshot 入口
├── MainWindow.xaml(.cs)       # 顶栏（仓库/分支/领先落后）+ 左侧导航 + 状态条
├── Services/
│   ├── GitService.cs          # 全部 Git 操作（打开/状态/提交/历史/分支/远程/推送）
│   ├── GitCli.cs              # SSH 地址：调用系统 git 子进程
│   ├── GitEnvironment.cs      # 探测系统 Git（PATH + 常见安装位置）
│   ├── GitInstaller.cs        # 自动安装：winget 优先，失败后下载官方安装包静默安装
│   ├── AppSettings.cs         # 提交身份、HTTPS 凭据、SSH 密钥、语言、关闭行为、仓库列表
│   ├── ProxyService.cs        # 软件内代理：HTTP 客户端、libgit2 与 Git 子进程统一接入
│   ├── Loc.cs                 # 中英资源切换（auto / zh-CN / en-US）
│   ├── TrayIcon.cs            # 托盘图标、菜单与后台隐藏提示
│   ├── GitHubLogin.cs         # 调起 GCM 浏览器授权并读回 token
│   ├── GitHubService.cs       # GitHub REST：仓库、PR、Issues、Release、Actions 与账号
│   ├── ScrollAssist.cs        # 触控板/滚轮平滑滚动、边界接力与横向手势
│   ├── SelfTest.cs            # 无界面链路自测
│   ├── SnapshotMode.cs        # 离屏截图，用于视觉自检
│   └── Anim.cs                # 轻量动效
├── Views/
│   ├── StatusView             # 变更页：暂存/未暂存 + diff + 提交框
│   ├── LogView                # 历史页：提交列表 + 详情 + 补丁 + 拣选
│   ├── BranchView             # 分支页：检出、新建、删除、合并
│   ├── RemoteView             # 远程页：fetch / pull / push
│   ├── GitHubWindow           # GitHub 协作：PR / Release / Actions / 仓库设置
│   ├── CreateGitHubRepoWindow # 在当前账号或组织下新建 GitHub 仓库
│   ├── GitHubManageWindow     # 仓库高级设置：Topics、分支、协作者、分支保护
│   ├── GitHubPullsWindow      # Pull Request 管理
│   ├── GitHubIssuesWindow     # Issues 管理
│   ├── GitHubReleasesWindow   # Release 与远程 Tag 管理
│   ├── GitHubActionsWindow    # Actions 运行与手动触发
│   ├── GitHubAccountWindow    # 账号仓库列表、Fork、Star、Watch
│   ├── ReposWindow            # 多仓库管理
│   ├── CloneWindow            # 克隆对话框
│   ├── CloneUserWindow        # 按 GitHub 用户批量克隆
│   ├── CloseChoiceWindow      # 首次关闭的「后台 / 退出」询问
│   ├── SettingsWindow         # 设置
│   ├── GitSetupWindow         # Git 安装向导
│   ├── PromptWindow           # 通用单行输入
│   ├── DiffRenderer.cs        # 行级 diff 上色
│   └── Ui.cs                  # 统一提示
├── Assets/                    # app.ico / app-icon.png
├── Localization/              # Strings.zh-CN.xaml / Strings.en-US.xaml
└── Themes/Theme.xaml          # 浅色 Fluent 主题
```

设计要点：

- **单仓库单例**：`GitService.Current` 持有当前 `Repository`，切换仓库即释放旧实例
- **服务层与界面解耦**：页面只调用 `GitService`，可预期的失败统一抛 `GitException`
- **耗时操作**：克隆、fetch、pull、push、合并、拣选都放到线程池，主窗口进入忙碌态

## 安装

系统要求：Windows 10（建议 1809 及以上）或 Windows 11，x64。安装包自带 .NET 运行时；SSH 地址仍需要系统 Git。Linux 见下一小节。

1. 从 [Releases](https://github.com/styisme/GitDesk/releases/latest) 下载 `GitDesk-<版本>-x64-setup.exe`（当前为 `0.9.2`）。
2. 双击安装。默认按当前用户装到 `%LOCALAPPDATA%\Programs\GitDesk`，不弹 UAC；向导里也可以选“为所有用户安装”。
3. 首次启动会检查系统 Git。没装时可以点“自动安装 Git”（先走 winget，失败后下载官方安装包）；也可以自己装 Git for Windows 后重启 GitDesk。
4. 开始菜单快捷方式始终创建；桌面和任务栏快捷方式在安装时可选。Windows 11 不允许安装程序静默固定任务栏，若任务栏没有 GitDesk，打开开始菜单右键 GitDesk，选择“固定到任务栏”。

> 安装包当前没有代码签名，SmartScreen 可能提示“未知发布者”。请只从本仓库的 Releases 下载，确认来源后点“更多信息 → 仍要运行”。

配置保存在 `%APPDATA%\GitDesk\settings.json`；卸载不会删除它，重装后提交身份和仓库列表还在。要彻底清理，手动删除该目录。安装、SmartScreen、任务栏、Git 检测和认证问题见 [docs/FAQ.md](docs/FAQ.md)。

### Linux（移植版）

Linux 版是同一套 WPF 界面的移植（WPF-NT 运行时 + SDL3）：本地仓库操作走 libgit2，SSH 传输、变基与逐行暂存仍调用系统 Git。

1. 需要 .NET 10 运行时和系统 `git`（`apt install git`）；GitHub 浏览器登录还需要 `libsecret` 与 Git Credential Manager。
2. GCM 是可选的：把 `git-credential-manager` 放到 `~/.local/bin`、`~/.local/share/gcm-core` 或 PATH 里就能被识别；没装就直接填用户名 + Personal Access Token。
3. 用「构建与运行」里的 publish 命令出包，`run.sh` 与可执行文件放在同一目录后启动；它负责补 `DOTNET_ROOT`、`GITDESK_GIT_EXE`、`XAUTHORITY` 和 `libSDL3.so` 软链，日志写到 `~/.cache/gitdesk/last-run.log`。
4. 已在 Debian 13 / i3-3110M（x86-64-v2，有 AVX 无 AVX2）上实测：界面、设置页、克隆/提交与 `--selftest` 均正常。

配置保存在 `~/.config/GitDesk/settings.json`，仓库列表与提交身份在同处。Linux 没有 DPAPI，凭据以 Base64 保存、文件按 600 权限落盘（见「安全与隐私」）。

## 构建与运行

需要 .NET 10 SDK（Windows；Linux 见下）。

```powershell
dotnet build GitDesk.slnx
dotnet run --project src\GitDesk.Windows
```

无界面自测：

```powershell
dotnet run --project src\GitDesk.Windows -- --selftest "C:\path\to\some\repo" selftest.txt
```

Linux 移植版（任意 Linux 发行版，x64）：

```bash
cd src/GitDesk.Linux
dotnet publish -c Release -r linux-x64 --self-contained false -o out
cp run.sh out/ && chmod +x out/run.sh
./out/run.sh
```

工程里的 `run.sh` 需要放在可执行文件同一目录；它会补 `DOTNET_ROOT`、`GITDESK_GIT_EXE` 与 `libSDL3.so` 软链，日志写到 `~/.cache/gitdesk/last-run.log`。

无界面自测（Linux）：

```bash
./run.sh --selftest /tmp/some-repo /tmp/selftest.txt
```

配置路径按平台区分：Windows 为 `%APPDATA%\GitDesk\settings.json`，Linux 为 `~/.config/GitDesk/settings.json`，内容是提交身份、HTTPS 凭据、SSH 私钥路径、界面语言与仓库列表。

## 制作安装包

安装包使用 Inno Setup 6。先装编译器：

```powershell
winget install --id JRSoftware.InnoSetup -e
```

然后一条命令完成「Release 自包含发布 + 编译安装包」：

```powershell
pwsh -ExecutionPolicy Bypass -File installer\build.ps1
```

产物在 `dist\GitDesk-<版本>-x64-setup.exe`，大小约 45 MB，自带 .NET 运行时，目标机器不用预装 .NET。已经发布过时可加 `-SkipPublish` 只重编安装包；也可以用 `-Version 0.9.2` 显式覆盖版本号（CI 会从 CHANGELOG 读取后传入）。

安装向导采用深色 GitDesk 品牌图与动态深浅色样式；默认按当前用户安装到 `%LOCALAPPDATA%\Programs\GitDesk`，不弹 UAC；安装向导里也可以选择「为所有用户安装」。始终创建开始菜单快捷方式，可选桌面和任务栏快捷方式。Windows 11 不允许安装程序静默固定任务栏，若任务栏没有出现 GitDesk，可在开始菜单右键 GitDesk 选择「固定到任务栏」，完成页也会提示。卸载不会删除 `%APPDATA%\GitDesk\settings.json`，重装后身份和仓库列表还在。当前未做代码签名，首次运行安装包时 SmartScreen 可能提示「未知发布者」。

### GitHub Actions 云编译

- `windows-build.yml`：普通 push / PR 触发，windows-latest 上编译 Release、跑服务层自测、生成自包含安装包并上传 artifact，用来日常防回归
- `linux-build.yml`：普通 push / PR 触发，ubuntu-latest 上 `dotnet publish -r linux-x64`，在 Xvfb 里跑同一套 `run.sh --selftest`，打成 `GitDesk-<版本>-linux-x64.tar.gz` 并上传 artifact
- `windows-release.yml`：只在 `CHANGELOG.md` 变更或手动触发时运行；从 CHANGELOG 顶部提取版本号，若同名 tag 不存在，就编译安装包、打 tag 并创建 GitHub Release；随后的 `linux-package` 作业在 Ubuntu 上出 Linux tar.gz 并挂到同一个 Release
- 版本号不需要手改多个文件：工作流把版本号通过 `-Version` 传给发布和 Inno Setup 脚本

## 怎么用

1. **首次启动**：自动检查系统 Git。若没有会询问是否安装；「自动安装 Git」先走 winget，失败再从官方 Release 下载安装包静默安装（可能一次 UAC）。选「暂不安装」会隐藏 SSH 私钥与 GitHub 登录入口，本地与 HTTPS 功能照常可用；之后补装 Git，下次启动自动恢复。
2. **打开仓库**：欢迎页点「打开本地仓库」，选含 `.git` 的目录；也可以从「最近打开」双击。
3. **克隆**：填 HTTPS/SSH 地址与目标目录。私有库可在「设置」里点「用 GitHub 登录…」，浏览器授权后用户名和 token 自动填好，也可手工填 Personal Access Token。
4. **看改动**：左栏「变更」分已暂存 / 未暂存两栏，双击文件暂存或取消暂存，右侧显示行级 diff。
5. **提交**：底部写提交说明，点「提交」；「提交并推送」会一并推送当前分支及其上游。
6. **历史 / 分支 / 远程**：历史页看详情与补丁、拣选提交；分支页新建/切换/合并/删除；远程页 fetch / pull / push。
7. **多仓库管理**：顶栏「仓库管理」可添加仓库、扫描目录；勾选多个后批量更新（逐个 fetch + pull，SSH 远程走系统 git），「移出列表」只清记录，「删除本地仓库」会删除整个目录并二次确认。
8. **图标**：exe 图标由 `ApplicationIcon` 嵌入 `Assets/app.ico`，窗口与顶栏用 `app-icon.png`；替换后如果资源管理器还显示旧图标，是 Windows 图标缓存，重启资源管理器即可。

## 视觉自检

不需要桌面授权也能检查界面：`--snapshot <输出目录> [仓库路径]` 会把欢迎/变更/历史/分支/远程/设置/仓库管理页面依次离屏渲染成 PNG，并写 `snapshot.log`。没有 Git 时（或用 `GITDESK_NO_GIT=1` 模拟）还会额外生成 `08-git-setup.png`。

```powershell
$out = "$env:TEMP\gitdesk-snapshots"
Remove-Item $out -Recurse -Force -ErrorAction SilentlyContinue
.\src\GitDesk.Windows\bin\Debug\net10.0-windows\GitDesk.Windows.exe --snapshot $out .
Copy-Item "$out\*.png" .\docs\screenshots -Force
```

输出目录不要放在仓库内：截图程序会先清空目录，若正好瞄准 `docs/screenshots`，打开仓库时这些图片会先被当成「已删除」。

## 安全与隐私

- **无遥测**：没有使用统计或崩溃上报；只有手动点「检查更新」时请求 GitHub Releases API，不上传本地仓库信息。
- **凭据加密**：Windows 下 HTTPS Token 与 SSH 口令在 `%APPDATA%\GitDesk\settings.json` 中通过 DPAPI 加密，只有当前 Windows 用户能解密。Linux 没有 DPAPI，凭据以 Base64 保存、文件按 600 权限落盘，等同明文；共用电脑建议用低权限 Token。SSH 私钥路径、仓库列表等元数据在两个平台都是明文。不要把该文件提交到仓库或发给他人。
- **联网范围**：只发生在 Git 远程操作、GitHub 登录（GCM）、GitHub 协作与仓库管理、自动安装 Git 和手动检查更新时。
- **安装包未签名**：SmartScreen 可能提示“未知发布者”；请从 GitHub Releases 下载。
- **私密报告漏洞**：不要开公开 Issue，走 [SECURITY.md](SECURITY.md) 里的 GitHub Security Advisories。

## 已知限制

1. **SSH**：LibGit2Sharp 0.32 没有 SSH 私钥凭据，`git@` / `ssh://` 地址走系统 `git` 子进程（`GIT_SSH_COMMAND` 注入私钥，`GIT_TERMINAL_PROMPT=0` 防止挂死）；HTTPS 走原生 libgit2。
2. **冲突**：变更页可看到冲突文件、打开双栏视图整文件选用「我的 / 对方」并自动暂存，也可暂存全部冲突、继续或中止 merge / cherry-pick / revert / rebase；双栏视图不提供逐行合并，复杂冲突仍需外部工具。
3. **rebase**：libgit2 没有对应 API，分支页的“变基到选中”走系统 `git rebase`；冲突时停在变更页，解决后点“继续”。
4. **大仓库**：历史页默认读取 300 条，可点“加载更多”；搜索只过滤已加载的提交，不是后端全库搜索。
5. **标签**：已有独立标签管理对话框，可创建轻量/附注标签、删除本地标签并推送到远程。
6. **逐块 / 逐行暂存**：变更页选中未暂存文件 →「逐行暂存」，可勾选行或整块写入索引，工作区不变；依赖系统 Git，暂不支持取消暂存单个块/行。
7. **拉取策略**：设置页可选 merge / rebase / ff-only；rebase 和 SSH 远程走系统 Git。
8. **更新检查**：只检查 GitHub Releases 最新版本；安装包未签名，下载后仍会出现 SmartScreen 提示。
9. **右键菜单**：由安装包写入当前用户注册表；绿色版或未重新安装的旧版没有「Open in GitDesk」。
10. **Linux 没有安装包**：Release 附件仍是 Windows `setup.exe`，Linux 用 `run.sh` + 分发包启动，也没有开始菜单、右键菜单和自动安装 Git（`apt install git` 即可）。
11. **Linux 凭据只靠文件权限**：没有 DPAPI / keyring 集成，凭据以 Base64 存在 600 权限的 `~/.config/GitDesk/settings.json` 里。
12. **Linux 更新检查**：读取的 Release 附件目前是 Windows 安装包，Linux 版请手动替换分发包。

## 常见问题

- **安装提示未知发布者**：安装包未签名；确认来自 Releases 后点“更多信息 → 仍要运行”。
- **任务栏没有图标**：Windows 11 不允许安装程序静默固定；开始菜单右键 GitDesk → 固定到任务栏。
- **截图显示不出来**：README 已走 jsDelivr CDN；按 `Ctrl+F5` 刷新，文件页仍可能受 raw 域名影响。
- **pull / merge 冲突**：在“变更”页看到冲突文件，解决并暂存后点“继续”；复杂冲突建议用外部合并工具。
- **Linux 怎么跑**：源码在 `src/GitDesk.Linux`，publish 后把 `run.sh` 放同目录启动，详见上方「Linux（移植版）」。

完整回答见 [docs/FAQ.md](docs/FAQ.md)。

## 关联文档

- [CHANGELOG.md](CHANGELOG.md) —— 版本记录，也是云编译读取版本号的唯一来源
- [CONTRIBUTING.md](CONTRIBUTING.md) / [CONTRIBUTING_EN.md](CONTRIBUTING_EN.md) —— 贡献指南与提交规范
- [docs/USER_GUIDE_zh.md](docs/USER_GUIDE_zh.md) / [docs/USER_GUIDE_en.md](docs/USER_GUIDE_en.md) —— 完整使用手册
- [docs/FAQ.md](docs/FAQ.md) —— 安装、认证、冲突与常见故障
- [docs/ROADMAP.md](docs/ROADMAP.md) —— 当前状态与下一阶段候选
- [docs/AI_DISCLOSURE.md](docs/AI_DISCLOSURE.md) —— AI 参与范围与人工验收说明
- [docs/AI-DEVELOPMENT-GUIDELINES.md](docs/AI-DEVELOPMENT-GUIDELINES.md) —— AI 生成、审阅、验证与披露规则
- [docs/DEVELOPMENT_CONSTRAINTS.md](docs/DEVELOPMENT_CONSTRAINTS.md) —— 开发环境、测试与已知技术约束
- [SECURITY.md](SECURITY.md) —— 安全边界与私密报告渠道
- [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) —— 第三方组件与许可证

## 许可

GitDesk 自身采用 MIT 协议，见 [LICENSE](LICENSE)。安装包包含的 libgit2、llhttp、Inno Setup 等第三方组件按各自许可证分发，详见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)。
