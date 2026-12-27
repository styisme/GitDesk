# 路线图 / Roadmap

**简体中文** | [English](#english)

> 这是方向性清单，不是交付承诺；版本号和时间会随真实使用反馈调整。

## 当前状态

- **0.9.2** 已发布：新增 Linux 移植版（同一套 WPF 界面；libgit2 负责本地操作，SSH / 变基 / 逐行暂存走系统 Git，GCM 登录可选），并修复设置对话框在小屏幕上被挤出屏幕、欢迎页按钮被裁切的问题。
- **0.9.1** 已发布（补丁）：触控板与滚轮改为像素级平滑滚动，列表到边界后接力外层页面，并支持横向手势。
- **0.9.0** 已发布：把 GitHub 协作扩展为完整工作台，新增仓库创建后克隆打开、PR / Issues / Release / Tag / Actions 管理、仓库高级设置、协作者与分支保护、账号仓库列表与 Fork / Star / Watch。
- **0.8.0** 已发布：新增在当前账号下新建 GitHub 仓库，以及描述、主页、Issues / Projects 开关等仓库设置。
- **0.7.0** 已发布：新增应用内 GitHub 协作窗口，支持 PR、Tag、Release 与 Actions 产物下载。
- **0.6.0** 已发布：新增软件内代理，设置页可选跟随系统 / 不使用代理 / 手动 HTTP(S) 代理，并统一覆盖 GitHub API、HTTPS Git 操作、更新检查、Git 下载、系统 Git 与 GCM 登录。
- **0.5.1** 已发布（补丁）：修复自定义 TextBox 模板重复计算 Padding 导致输入框文字不可见；功能范围同 0.5.0。
- **0.5.0** 已发布：在 0.4.0 基础上新增批量克隆 GitHub 用户仓库，并包含储藏、标签、逐块/逐行暂存、reflog、blame、变基、主题、命令面板、Diff 增强、冲突双栏、单文件历史、分支维护等功能。
- 质量门禁：Debug/Release 编译、`--selftest`、`--snapshot`、Windows CI 和 Release 工作流。

## 下一阶段候选

按优先级排列，先解决真实使用中阻断流程的问题：

1. **冲突处理闭环的深水区**：当前已有冲突列表、双栏整文件选用、继续与中止；下一步做逐行/逐块合并编辑器。
2. **暂存区细化**：hunk 与逐行暂存已支持；下一步支持取消暂存单个 hunk/行，并覆盖未跟踪文件的分块。
3. **历史后端搜索**：当前搜索只过滤已加载的提交；下一步做全库搜索。
4. **代码签名**：减少 SmartScreen “未知发布者”提示；需要证书和持续签名流程。
5. **便携模式**：配置与仓库列表可选放在程序目录，方便 U 盘/多环境使用。
6. **Linux 分发链路**：把 tar.gz 分发包挂到 Release，补桌面项与图标，更新检查识别 Linux 包。

## 非目标

- 完整对齐 `git` 命令行的所有子命令和参数。
- macOS 客户端（Linux 已有移植版，见 0.9.2）。
- IDE 级别的完整三方合并编辑器（先把冲突状态、整文件选用与“继续”流程做顺）。
- 插件系统或脚本市场。

## 优先级原则

1. 先修数据安全和丢改动风险；
2. 再修阻断日常提交/同步的流程；
3. 然后是高频但可绕过的效率项；
4. 最后才是外观和边缘功能。

## English

This is a directional list, not a delivery promise. Versions and timing will change with real usage and feedback.

### Current state

- **0.9.2** is released: adds a Linux port of the same WPF UI (libgit2 for local work, system Git for SSH / rebase / hunk staging, optional GCM sign-in) and fixes the settings dialog running off small screens and the cropped welcome buttons.
- **0.9.1** is released (patch): pixel-level touchpad and wheel scrolling, list-to-page scroll chaining, and horizontal gestures.
- **0.9.0** is released: expands GitHub collaboration into a full workbench with clone-after-create, PR / issues / release / tag / Actions management, advanced repository settings, collaborators and branch protection, account repositories, Fork, Star and Watch.
- **0.8.0** is released: create GitHub repositories under the signed-in account and edit description, homepage, and Issues / Projects toggles.
- **0.7.0** is released: in-app GitHub collaboration for pull requests, tags, releases and Actions artifact downloads.
- **0.6.0** is released: adds an in-app proxy with system / no proxy / manual HTTP(S) modes, covering GitHub API, HTTPS Git operations, update checks, Git downloads, system Git and GCM sign-in.
- **0.5.1** is released (patch): fixes the custom TextBox template double-applying Padding, which hid input text; feature scope is the same as 0.5.0.
- **0.5.0** is released: bulk cloning a GitHub user's repositories, plus stash, tags, hunk/line staging, reflog, blame, rebase, themes, command palette, enhanced diff, conflict side-by-side view, single-file history, and branch maintenance on top of 0.4.0.
- Quality gates: Debug/Release builds, `--selftest`, `--snapshot`, Windows CI, and the release workflow.

### Next candidates

Ordered by priority; blocking workflow issues come first:

1. **Deeper conflict workflow**: conflict listing, whole-file side-by-side choice, continue, and abort exist; next is a line/hunk merge editor.
2. **Finer staging control**: hunk and line staging are in place; next is unstaging a single hunk/line and covering untracked files.
3. **Backend history search**: search currently filters only loaded commits; next is repository-wide search.
4. **Code signing**: reduce the SmartScreen “unknown publisher” warning; requires a certificate and a signing pipeline.
5. **Portable mode**: optionally keep settings and the repository list beside the executable for USB/multi-environment use.
6. **Linux distribution**: attach a tar.gz to releases, add a desktop entry and icon, and teach the update check about the Linux package.

### Non-goals

- Full parity with every `git` subcommand and flag.
- macOS client (Linux already has a port, see 0.9.2).
- A full IDE-style three-way merge editor (make conflict state, whole-file choice, and the “continue” flow good first).
- A plugin system or script marketplace.

### Prioritization

1. Data safety and risk of losing changes;
2. Blocking daily commit/sync flows;
3. High-frequency but avoidable friction;
4. Visual polish and edge features.
