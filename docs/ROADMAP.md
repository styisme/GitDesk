# 路线图 / Roadmap

**简体中文** | [English](#english)

> 这是方向性清单，不是交付承诺；版本号和时间会随真实使用反馈调整。

## 当前状态

- **0.4.0** 已发布：变更/历史/分支/远程、多仓库管理、Git 自动安装、中英双语、后台托盘、单实例、品牌化安装包。
- 开发中（未发布）：储藏、标签管理、amend/revert、冲突继续与中止、远程分支管理、历史“加载更多”、DPAPI 凭据加密、逐块/逐行暂存、软重置/reflog、blame、rebase、拉取策略、深色/高对比主题、命令面板与快捷键、新窗口打开仓库、资源管理器右键、更新检查、并排 diff 与词级高亮、图片预览、冲突双栏整文件解决、单文件历史、分支重命名与远程清理、打开仓库自动 fetch、按 GitHub 用户批量克隆仓库。
- 质量门禁：Debug/Release 编译、`--selftest`、`--snapshot`、Windows CI 和 Release 工作流。

## 下一阶段候选

按优先级排列，先解决真实使用中阻断流程的问题：

1. **冲突处理闭环的深水区**：当前已有冲突列表、双栏整文件选用、继续与中止；下一步做逐行/逐块合并编辑器。
2. **暂存区细化**：hunk 与逐行暂存已支持；下一步支持取消暂存单个 hunk/行，并覆盖未跟踪文件的分块。
3. **历史后端搜索**：当前搜索只过滤已加载的提交；下一步做全库搜索。
4. **代码签名**：减少 SmartScreen “未知发布者”提示；需要证书和持续签名流程。
5. **便携模式**：配置与仓库列表可选放在程序目录，方便 U 盘/多环境使用。

## 非目标

- 完整对齐 `git` 命令行的所有子命令和参数。
- Linux / macOS 客户端。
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

- **0.4.0** is released: changes/history/branches/remotes, multi-repository management, automatic Git installation, Chinese/English UI, tray mode, single instance, and a branded installer.
- In development (unreleased): stash, tag management, amend/revert, conflict continue/abort, remote branch management, history Load more, DPAPI credential encryption, hunk/line staging, soft reset/reflog, blame, rebase, pull strategy, dark/high-contrast themes, command palette and shortcuts, per-repository new windows, Explorer context menu, update checks, side-by-side diff with word highlights, image previews, whole-file conflict resolution, single-file history, branch rename and remote pruning, auto fetch on open, and bulk cloning a GitHub user's repositories.
- Quality gates: Debug/Release builds, `--selftest`, `--snapshot`, Windows CI, and the release workflow.

### Next candidates

Ordered by priority; blocking workflow issues come first:

1. **Deeper conflict workflow**: conflict listing, whole-file side-by-side choice, continue, and abort exist; next is a line/hunk merge editor.
2. **Finer staging control**: hunk and line staging are in place; next is unstaging a single hunk/line and covering untracked files.
3. **Backend history search**: search currently filters only loaded commits; next is repository-wide search.
4. **Code signing**: reduce the SmartScreen “unknown publisher” warning; requires a certificate and a signing pipeline.
5. **Portable mode**: optionally keep settings and the repository list beside the executable for USB/multi-environment use.

### Non-goals

- Full parity with every `git` subcommand and flag.
- Linux / macOS clients.
- A full IDE-style three-way merge editor (make conflict state, whole-file choice, and the “continue” flow good first).
- A plugin system or script marketplace.

### Prioritization

1. Data safety and risk of losing changes;
2. Blocking daily commit/sync flows;
3. High-frequency but avoidable friction;
4. Visual polish and edge features.
