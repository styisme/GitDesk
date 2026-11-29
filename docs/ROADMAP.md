# 路线图 / Roadmap

**简体中文** | [English](#english)

> 这是方向性清单，不是交付承诺；版本号和时间会随真实使用反馈调整。

## 当前状态

- **0.4.0** 已发布：变更/历史/分支/远程、多仓库管理、Git 自动安装、中英双语、后台托盘、单实例、品牌化安装包。
- 开发中（未发布）：储藏、标签管理、amend/revert、冲突继续、远程分支管理、历史“加载更多”、DPAPI 凭据加密、逐块/逐行暂存、软重置/reflog、blame、rebase、拉取策略、深色/高对比主题、命令面板与快捷键、新窗口打开仓库、资源管理器右键、更新检查。
- 质量门禁：Debug/Release 编译、`--selftest`、`--snapshot`、Windows CI 和 Release 工作流。

## 下一阶段候选

按优先级排列，先解决真实使用中阻断流程的问题：

1. **冲突处理闭环的深水区**：内置三方合并编辑器与逐块选择；当前已能标记解决并继续，但复杂冲突仍需外部工具。
2. **暂存区细化**：hunk 与逐行暂存已支持；下一步支持取消暂存单个 hunk/行，并覆盖未跟踪文件的分块。
3. **历史后端搜索**：当前搜索只过滤已加载的提交；下一步做全库搜索。
4. **代码签名**：减少 SmartScreen “未知发布者”提示；需要证书和持续签名流程。
5. **便携模式**：配置与仓库列表可选放在程序目录，方便 U 盘/多环境使用。

## 非目标

- 完整对齐 `git` 命令行的所有子命令和参数。
- Linux / macOS 客户端。
- 内置三方合并编辑器（优先把冲突状态和“继续”流程做顺）。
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
- In development (unreleased): stash, tag management, amend/revert, conflict continue, remote branch management, history Load more, DPAPI credential encryption, hunk/line staging, soft reset/reflog, blame, rebase, pull strategy, dark/high-contrast themes, command palette and shortcuts, per-repository new windows, Explorer context menu, and update checks.
- Quality gates: Debug/Release builds, `--selftest`, `--snapshot`, Windows CI, and the release workflow.

### Next candidates

Ordered by priority; blocking workflow issues come first:

1. **Deeper conflict workflow**: a built-in three-way merge editor and per-hunk selection. Today conflicts can be marked resolved and continued, but complex ones still need external tools.
2. **Finer staging control**: hunk and line staging are in place; next is unstaging a single hunk/line and covering untracked files.
3. **Backend history search**: search currently filters only loaded commits; next is repository-wide search.
4. **Code signing**: reduce the SmartScreen “unknown publisher” warning; requires a certificate and a signing pipeline.
5. **Portable mode**: optionally keep settings and the repository list beside the executable for USB/multi-environment use.

### Non-goals

- Full parity with every `git` subcommand and flag.
- Linux / macOS clients.
- A built-in three-way merge editor (make conflict state and “continue” flow good first).
- A plugin system or script marketplace.

### Prioritization

1. Data safety and risk of losing changes;
2. Blocking daily commit/sync flows;
3. High-frequency but avoidable friction;
4. Visual polish and edge features.
