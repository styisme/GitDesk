# MGit for Windows

把 Android 上的 Git 客户端 [MGit](https://github.com/maks/MGit) 的交互与功能结构，用 **.NET + WPF + LibGit2Sharp** 重新实现到 Windows 桌面。

原版 MGit 是 Java + JGit + Android UI；这里是独立编写的 .NET 实现：不移植 Android 代码，只沿用它"仓库 → 变更 / 历史 / 分支 / 远程"的信息架构和操作习惯，底层 Git 能力由 libgit2（LibGit2Sharp 0.32）提供。

## 当前状态

- 解决方案可编译（.NET 10 / net10.0-windows），WPF 主窗口可正常渲染
- 服务层用 `--selftest` 跑过完整链路：init → 未跟踪 → 暂存 → 提交 → 工作区 diff → 历史 → 提交详情 → 建分支 → 切换 → 状态快照；并对真实仓库（MGit 自身）只读验证了日志/分支/远程/提交详情
- 界面功能为 MVP：能用、能提交、能推拉，但还没有冲突的图形化解决、tag 管理和文件浏览

## 功能对照（相对 MGit）

| MGit 功能 | 本移植状态 |
|---|---|
| 创建本地仓库 / 导入已有仓库 | ✅ 新建仓库、打开任意含 `.git` 的目录 |
| 克隆远程仓库（含进度） | ✅ 进度条 + 对象计数；取消克隆未实现 |
| 删除本地仓库 | ✅ 仓库管理页勾选后删除整个目录（含未提交改动，二次确认）；单个仓库也可在主窗口「关闭仓库」后删除 |
| `git status`、暂存区与工作区两栏 | ✅ 两栏列表 + 双击暂存/取消暂存 |
| 暂存 / 取消暂存 / 丢弃改动（checkout 文件） | ✅ |
| 提交、提交并推送、提交者信息 | ✅ 提交身份在"设置"里配置 |
| 浏览提交历史、提交详情 | ✅ 列表 + 文件清单 + 单文件补丁 |
| 提交间 diff | ✅ 选中提交即显示与父提交的补丁 |
| 分支检出 / 新建 / 删除 | ✅ |
| 远程分支检出为本地分支 | ✅ 自动建立上游跟踪 |
| 合并分支 | ✅ 快进 / 合并提交 / 冲突提示（冲突需在外部解决） |
| `cherry-pick` | ✅ 历史页"拣选此提交" |
| `rebase` | ⬜ libgit2 无 rebase API，未实现 |
| HTTP/HTTPS + 用户名密码 / token | ✅ LibGit2Sharp 原生；设置里可「用 GitHub 登录…」借系统 GCM 走浏览器 OAuth，token 自动读回填入 |
| SSH + 私钥 / 口令 | ⚠️ libgit2 托管层没有 SSH 私钥凭据，`git@`、`ssh://` 地址改由系统 `git` 完成（需本机装有 git） |
| 首次启动环境检查 | ✅ 检测系统 Git；缺失时询问是否自动安装（winget → 官方安装包），暂不安装则隐藏 SSH 私钥、GitHub 登录等依赖 Git 的入口 |
| 远程管理、fetch / pull / push | ✅ |
| 浏览文件、调用外部编辑器 | ⬜ 未实现 |
| 搜索 / 管理多个本地仓库 | ✅ 仓库管理页：添加、扫描目录、批量 fetch+pull、移出列表、批量删除；“最近打开”仍最多 12 个 |
| 私有密钥管理 | 部分：设置里可指定私钥路径（仅系统 git 路径使用） |

## 技术栈与结构

```
MGit-Windows.slnx
src/MGit.Windows/
├── App.xaml(.cs)              # 启动、--selftest 入口
├── MainWindow.xaml(.cs)       # 顶栏（仓库/分支/领先落后）+ 左侧导航 + 状态条
├── Services/
│   ├── GitService.cs          # 全部 Git 操作（打开/状态/提交/历史/分支/远程/推送）
│   ├── GitCli.cs              # SSH 地址的退化路径：调用系统 git
│   ├── GitEnvironment.cs      # 探测系统 Git（PATH + 常见安装位置），供能力开关使用
│   ├── GitInstaller.cs        # 自动安装：winget 优先，失败后下载官方安装包静默安装
│   ├── AppSettings.cs         # 提交身份、HTTPS 凭据、SSH 密钥、最近仓库
│   └── SelfTest.cs            # 无界面链路自测
├── Views/
│   ├── StatusView             # 变更页：暂存/未暂存 + diff + 提交框
│   ├── LogView                # 历史页：提交列表 + 详情 + 补丁 + 拣选
│   ├── BranchView             # 分支页：本地/远程，检出、新建、删除、合并
│   ├── RemoteView             # 远程页：添加/删除、fetch/pull/push
│   ├── CloneWindow            # 克隆对话框（进度）
│   ├── SettingsWindow         # 设置
│   ├── GitSetupWindow         # 首次启动/设置里的 Git 安装向导
│   ├── PromptWindow           # 通用单行输入
│   ├── DiffRenderer.cs        # 行级 diff 上色（RichTextBox）
│   └── Ui.cs                  # 统一错误提示
├── Assets/                    # app.ico / app-icon.png（exe 与窗口图标）
├── Services/SnapshotMode.cs   # --snapshot 离屏截图，用于视觉自检
├── Services/Anim.cs           # 轻量动效（窗口/页面/状态栏），遵循系统动画开关
└── Themes/Theme.xaml          # 浅色 Fluent 主题（对齐 Win11 计算器观感）
```

设计要点：

- **单仓库单例**：`GitService.Current` 持有当前 `Repository`，与 MGit "当前打开一个仓库"的模型一致；切换仓库即 `Dispose` 旧实例
- **服务层与界面解耦**：页面只调用 `GitService`，所有可预期的失败统一抛 `GitException`，界面只展示消息
- **耗时操作**：克隆、fetch、pull、push、合并、拣选都放到线程池，主窗口进入忙碌态

## 构建与运行

需要 .NET 10 SDK（Windows）。

```powershell
dotnet build MGit-Windows.slnx
dotnet run --project src\MGit.Windows
```

或直接跑自测（无界面）：

```powershell
dotnet run --project src\MGit.Windows -- --selftest "C:\path\to\some\repo" selftest.txt
```

配置保存在 `%APPDATA%\MGit-Windows\settings.json`（提交身份、HTTPS 凭据、SSH 私钥路径、最近仓库）。

## 怎么用

1. **首次启动**：自动检查系统里的 Git。若没有，会弹窗说明影响并询问是否安装；点「自动安装 Git」会先走 winget，失败再从 git-for-windows 官方 Release 下载安装包静默安装（可能弹一次 UAC）。点「暂不安装」后，设置里的 SSH 私钥与 GitHub 登录入口会隐藏，本地与 HTTPS 功能照常可用；之后自己装好 Git，下次启动会自动恢复这些入口。
2. **打开仓库**：欢迎页点「打开本地仓库」，选一个含 `.git` 的目录（或子目录）；也可以从「最近打开」双击。
3. **克隆**：点「克隆远程仓库」，填 HTTPS/SSH 地址与目标目录。私有库在「设置」里点「用 GitHub 登录…」，会打开浏览器完成 GitHub 授权，用户名和 token 自动填好；也可以手工填 Personal Access Token。没有 Git 时 SSH 地址会被拦下并提示改用 HTTPS。
4. **看改动**：左栏「变更」分为已暂存 / 未暂存两栏，双击文件即可暂存或取消暂存；选中文件右侧显示行级 diff。
5. **提交**：在底部「提交信息」写提交说明，点「提交」；「提交并推送」会一并推送当前分支及其上游。
6. **历史 / 分支 / 远程**：历史页选中提交看详情与补丁，可「拣选此提交」；分支页可新建、切换、合并、删除、检出远程分支；远程页做 fetch / pull / push。
7. **图标**：exe 图标由 `ApplicationIcon` 嵌入 `Assets/app.ico`，窗口和顶栏用 `app-icon.png`；重新编译后如果资源管理器还显示旧图标，是 Windows 图标缓存，重启资源管理器或换个目录即可看到。
8. **多仓库管理**：顶栏「仓库管理」打开独立页面，可以添加仓库、扫描某个目录下的所有 Git 仓库；勾选多个后「批量更新」会逐个 fetch + pull（有未提交改动时只 fetch，SSH 远程走系统 git），「移出列表」只清列表，「删除本地仓库」会连目录和未提交改动一起删除，需二次确认；双击行可在主窗口打开该仓库。

界面截图（`--snapshot` 离屏渲染，非桌面截屏）：

![欢迎页](docs/screenshots/01-welcome.png)
![变更页](docs/screenshots/02-status.png)
![历史页](docs/screenshots/03-log.png)
![设置页（含 GitHub 登录）](docs/screenshots/06-settings.png)
![仓库管理页](docs/screenshots/07-repos.png)
![无 Git 时的安装引导](docs/screenshots/08-git-setup.png)

## 视觉自检

不需要桌面授权也能检查界面：`--snapshot <输出目录> [仓库路径]` 会把欢迎/变更/历史/分支/远程/设置/仓库管理页面依次离屏渲染成 PNG，并写 `snapshot.log`。如果系统里没有 Git（或设置 `MGIT_NO_GIT=1` 模拟），还会额外生成 `08-git-setup.png` 的安装引导页。

```powershell
.\src\MGit.Windows\bin\Debug\net10.0-windows\MGit.Windows.exe --snapshot .\docs\screenshots .
```

界面动效（`Services/Anim.cs`）：主窗口与各对话框淡入并轻微上移、切换页面时内容上浮淡入、状态栏文字与忙碌条淡入淡出。全部读取 Windows 的「显示动画」开关，系统关闭动画时自动跳过。

## 已知限制

1. **SSH**：LibGit2Sharp 0.32 只暴露用户名/密码凭据，没有 SSH 私钥凭据，所以 SSH 地址走系统 `git` 子进程（`GIT_SSH_COMMAND` 注入私钥路径，`GIT_TERMINAL_PROMPT=0` 防止挂死），HTTPS 走原生 libgit2。
2. **冲突**：pull / merge / cherry-pick 产生冲突时只给出提示，需要在外部工具解决后回来提交。
3. **rebase**：libgit2 没有对应 API，未实现。
4. **大仓库**：历史页一次读取 300 条提交，没有分页。
5. **标签**：tag 只出现在历史的引用标签里，没有独立的 tag 管理页。

## 许可

原项目 MGit 采用 GPLv3，本移植沿用它参照的功能与交互，同样以 **GPLv3** 发布，见 `COPYING`。
