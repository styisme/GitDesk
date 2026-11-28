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
| 删除本地仓库 | ⬜ 未实现（直接在资源管理器删除即可） |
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
| HTTP/HTTPS + 用户名密码 / token | ✅ LibGit2Sharp 原生 |
| SSH + 私钥 / 口令 | ⚠️ libgit2 托管层没有 SSH 私钥凭据，`git@`、`ssh://` 地址改由系统 `git` 完成（需本机装有 git） |
| 远程管理、fetch / pull / push | ✅ |
| 浏览文件、调用外部编辑器 | ⬜ 未实现 |
| 搜索 / 管理多个本地仓库 | 部分：最近打开列表（最多 12 个） |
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
│   ├── AppSettings.cs         # 提交身份、HTTPS 凭据、SSH 密钥、最近仓库
│   └── SelfTest.cs            # 无界面链路自测
├── Views/
│   ├── StatusView             # 变更页：暂存/未暂存 + diff + 提交框
│   ├── LogView                # 历史页：提交列表 + 详情 + 补丁 + 拣选
│   ├── BranchView             # 分支页：本地/远程，检出、新建、删除、合并
│   ├── RemoteView             # 远程页：添加/删除、fetch/pull/push
│   ├── CloneWindow            # 克隆对话框（进度）
│   ├── SettingsWindow         # 设置
│   ├── PromptWindow           # 通用单行输入
│   └── Ui.cs                  # 统一错误提示
└── Themes/Theme.xaml          # 深色主题（Material Dark 方向的 MGit 风格）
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

## 已知限制

1. **SSH**：LibGit2Sharp 0.32 只暴露用户名/密码凭据，没有 SSH 私钥凭据，所以 SSH 地址走系统 `git` 子进程（`GIT_SSH_COMMAND` 注入私钥路径，`GIT_TERMINAL_PROMPT=0` 防止挂死），HTTPS 走原生 libgit2。
2. **冲突**：pull / merge / cherry-pick 产生冲突时只给出提示，需要在外部工具解决后回来提交。
3. **rebase**：libgit2 没有对应 API，未实现。
4. **大仓库**：历史页一次读取 300 条提交，没有分页。
5. **标签**：tag 只出现在历史的引用标签里，没有独立的 tag 管理页。

## 许可

原项目 MGit 采用 GPLv3，本移植沿用它参照的功能与交互，同样以 **GPLv3** 发布，见 `COPYING`。
