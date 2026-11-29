# 路线图 / Roadmap

**简体中文** | [English](#english)

> 这是方向性清单，不是交付承诺；版本号和时间会随真实使用反馈调整。

## 当前状态

- **0.4.0** 已发布：变更/历史/分支/远程、多仓库管理、Git 自动安装、中英双语、后台托盘、单实例、品牌化安装包。
- 质量门禁：Debug/Release 编译、`--selftest`、`--snapshot`、Windows CI 和 Release 工作流。

## 下一阶段候选

按优先级排列，先解决真实使用中阻断流程的问题：

1. **冲突处理闭环**：冲突文件识别、标记已解决、继续 merge / cherry-pick，减少“去命令行再回来”的割裂。
2. **标签管理**：独立标签页，支持查看、创建、删除、推送标签。
3. **历史分页 / 搜索**：大仓库不再一次只读 300 条；按作者、消息、路径过滤。
4. **rebase**：libgit2 没有直接 API，需要评估“调用系统 Git”还是等待上游能力；在方案确定前不承诺。
5. **代码签名**：减少 SmartScreen “未知发布者”提示；需要证书和持续签名流程。
6. **便携模式**：配置与仓库列表可选放在程序目录，方便 U 盘/多环境使用。
7. **更细的凭据存储**：评估 Windows Credential Manager / DPAPI，替代明文 `settings.json`。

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
- Quality gates: Debug/Release builds, `--selftest`, `--snapshot`, Windows CI, and the release workflow.

### Next candidates

Ordered by priority; blocking workflow issues come first:

1. **Conflict resolution loop**: identify conflicted files, mark resolved, continue merge/cherry-pick, and reduce the “go to the terminal and come back” split.
2. **Tag management**: a dedicated tab to view, create, delete, and push tags.
3. **History pagination/search**: stop reading only 300 commits at a time; filter by author, message, and path.
4. **Rebase**: libgit2 has no direct API. Evaluate calling system Git versus waiting for upstream support; no promise until the approach is settled.
5. **Code signing**: reduce the SmartScreen “unknown publisher” warning; requires a certificate and a signing pipeline.
6. **Portable mode**: optionally keep settings and the repository list beside the executable for USB/multi-environment use.
7. **Stronger credential storage**: evaluate Windows Credential Manager / DPAPI instead of plaintext `settings.json`.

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
