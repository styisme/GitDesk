# Changelog

本文件是 GitDesk 的版本记录，也是 GitHub Actions 发布流水线读取版本号的唯一来源。
发布新版本时，把新的 `## [x.y.z]` 标题加在最上面；`windows-release.yml` 会读取第一个版本号，打同名 tag 并创建 Release。

格式参考 [Keep a Changelog](https://keepachangelog.com/zh-CN/1.1.0/)，版本号遵循语义化版本。

## [Unreleased]

### Added

- 储藏：变更页可打开储藏对话框，创建 / 应用 / 弹出 / 删除 stash，支持包含未跟踪文件
- 标签管理：在历史页为选中提交创建轻量或附注标签，并删除本地标签
- 提交改写：变更页新增“修改上次提交”（amend）
- 还原提交：历史页可为选中提交生成反向提交（revert），历史不改写
- 冲突闭环：变更页显示 merge / cherry-pick / revert 横幅，支持暂存全部冲突文件并继续操作
- 远程分支管理：分支页可删除远程分支、把本地分支设为远程分支的上游
- 历史分页：默认加载 300 条，新增“加载更多”
- 凭据加密：HTTPS Token 与 SSH 口令使用 Windows DPAPI（CurrentUser）保存，旧版明文配置下次保存时自动迁移
- 逐块暂存：未暂存文件可打开分块对话框，只把选中的 hunk 写入索引，工作区不变（依赖系统 Git）
- 软重置与 reflog：历史页可把 HEAD 软重置到选中提交，并查看 HEAD 移动记录
- 逐行作者：变更页选中文件可查看 blame，显示每行的提交、作者与日期
- 变基与拉取策略：分支页可把当前分支变基到选中分支；设置页可选 merge / rebase / ff-only
- 标签推送：标签对话框可把选中标签推到远程
- 自测扩展：`--selftest` 覆盖 stash、tag、amend、revert、冲突标记与继续、hunk 暂存、rebase、软重置、reflog、blame；`--snapshot` 增加储藏/标签/逐块暂存/reflog/blame 截图

## [0.4.0] - 2026-11-29

后台常驻与安装体验更新。

### Added

- 后台常驻：关闭窗口后可留在系统托盘继续运行，托盘菜单支持显示窗口和退出
- 首次关闭询问：点右上角 X 时选择「后台运行」或「退出 GitDesk」，可勾选「记住我的选择，下次不再询问」
- 设置页新增「关闭窗口时」：每次询问 / 最小化到后台 / 直接退出，随时可改
- 单实例激活：GitDesk 已在托盘时再次从开始菜单启动，会唤醒已有窗口而不是开第二个进程
- 安装程序品牌化：Inno Setup 深色向导图、GitDesk 图标、动态深浅色 Wizard 风格、完成页任务栏提示
- 安装程序新增可选任务栏快捷方式（写入 `User Pinned\TaskBar`）；开始菜单快捷方式始终创建，Windows 11 若未显示任务栏图标，可从开始菜单右键固定

### Changed

- 版本号升到 0.4.0；安装包向导图由 `installer/assets/generate_wizard_images.py` 生成，便于后续替换品牌素材
- 应用 exe 增加 `styisme` 公司信息，便于文件属性识别

[0.4.0]: https://github.com/styisme/GitDesk/releases/tag/v0.4.0

## [0.3.0] - 2026-11-29

首个公开版本。

### Added

- 原生 Windows Git 客户端：`.NET 10 + WPF + LibGit2Sharp 0.32`，浅色 Win11 设置页式 Fluent 界面
- 仓库：打开本地仓库、初始化、克隆（带进度），最近仓库列表
- 变更页：已暂存 / 未暂存两栏、双击暂存或取消、丢弃改动、行级 diff 上色
- 提交：提交说明、提交、提交并推送；提交身份可配置
- 历史页：提交列表、详情、与父提交的单文件补丁、cherry-pick
- 分支页：新建、切换、删除、合并，检出远程分支并自动建立上游
- 远程页：添加 / 删除远程，fetch / pull / push，领先 / 落后统计
- 多仓库管理：添加、扫描目录、批量 fetch + pull、移出列表、删除本地仓库
- HTTPS 用户名 / Token；GitHub 浏览器 OAuth 登录，借系统 Git Credential Manager 读回 token
- SSH 地址走系统 Git，支持私钥路径与口令；首次启动检测并自动安装 Git for Windows
- 中英双语界面：首次启动跟随系统语言，设置页可切换，保存后立即生效，无需重启
- 界面动效：窗口入场、导航指示条滑动、列表错峰淡入、diff 切换淡入，遵循系统动画开关
- Inno Setup 安装包：中英双语安装界面、单用户/所有用户安装、开始菜单与可选桌面快捷方式、标准卸载
- 一键安装包脚本 `installer/build.ps1`：自包含 `win-x64` 发布 + ISCC 编译
- 开发辅助：`--selftest` 服务层自测、`--snapshot` 离屏截图视觉自检
- GitHub Actions：日常构建、CHANGELOG 驱动的自动打 tag 与 Release

### Changed

- 项目从 MGit 更名为 GitDesk，许可证切换为 MIT
- 设置页、历史页、分支页、远程页、仓库管理页布局按 Win11 设置页规范重做
- 历史页右侧差异区保留最小高度，改动文件多时不再被挤成零高度

### Fixed

- 修复仓库列表状态列在英文界面下被截断的问题（`Working tree clean` 等长文案改为短文案，并裁剪多余语言资源）
- 修复小屏（1280×720）下设置页底部保存按钮被屏幕裁掉的问题：设置页加入滚动容器

[0.3.0]: https://github.com/styisme/GitDesk/releases/tag/v0.3.0
