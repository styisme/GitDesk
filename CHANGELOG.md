# Changelog

本文件是 GitDesk 的版本记录，也是 GitHub Actions 发布流水线读取版本号的唯一来源。
发布新版本时，把新的 `## [x.y.z]` 标题加在最上面；`windows-release.yml` 会读取第一个版本号，打同名 tag 并创建 Release。

格式参考 [Keep a Changelog](https://keepachangelog.com/zh-CN/1.1.0/)，版本号遵循语义化版本。

## [0.9.2] - 2026-12-29

首次提供 Linux 移植版：同一套 WPF 界面通过 WPF-NT 在 Linux 上运行，本地仓库操作用 libgit2，需要系统 Git 处理 SSH 传输。

### Added

- Linux 移植版源码 `src/GitDesk.Linux`（.NET 10 + WPF-NT + LibGit2Sharp），可用 `dotnet publish -r linux-x64` 出包，配套 `run.sh` 启动器
- Linux 下自动定位 Git Credential Manager（`git-credential-manager` / `-core` / `gcm`），支持“用 GitHub 登录…”走 OAuth 授权
- Linux 版界面完全本地化：把 Windows 专有文案（`%APPDATA%`、DPAPI、Git for Windows）改为 Linux 对应说法

### Fixed

- 设置对话框改为固定底部页脚 + 单个可滚动内容区：内容再长，“取消 / 保存”也始终可见，窗口高度不再超出屏幕
- 设置窗口打开时按屏幕可用工作区限制最大高度并在加高后重新居中，避免底部被屏幕裁掉
- 欢迎页四个按钮改用 `WrapPanel` 且加宽到 700，1080p 下“初始化新仓库”不再被裁切

[0.9.2]: https://github.com/styisme/GitDesk/releases/tag/v0.9.2

## [0.9.1] - 2026-11-29

### Changed

- 触控板 / 滚轮滚动改为像素级缓动，接近 Windows 设置的滚动手感；系统关闭“显示动画”时直接按像素滚动
- 指针停在列表上时，列表滚到边界后会继续滚动外层页面，不再被列表截住
- 列表改用像素滚动单位，长列表的触控板滚动不再按整行跳动
- 支持 Shift + 滚轮横向滚动，并接管精密触控板的横向手势（`WM_MOUSEHWHEEL`）

[0.9.1]: https://github.com/styisme/GitDesk/releases/tag/v0.9.1

## [0.9.0] - 2026-11-29

把 GitHub 协作从“单页工具”扩展成一套可日常使用的仓库管理工作台：新建仓库后可直接克隆打开，Pull Request、Issues、Release / Tag、Actions、账号与仓库、组织与协作者都有独立窗口。

### Added

- 新建仓库闭环：创建时可选组织、选择本地父目录；创建成功后自动克隆并直接在 GitDesk 打开，克隆失败时保留远程仓库并说明原因
- Pull Request 管理：按打开 / 关闭 / 全部筛选，查看正文与文件数 / 行数，支持 merge / squash / rebase 三种合并方式、关闭与重开、评论、添加标签、指定 reviewer、批准或请求修改，并可打开浏览器
- Issues 管理：按状态筛选，创建 Issue（标题、正文、标签、里程碑、指派人），查看详情，关闭 / 重开、评论、添加标签、指派与设置里程碑
- Release 与 Tag 管理：编辑 Release 标题 / 说明 / 草稿 / 预发布状态，发布草稿、删除 Release，上传 / 删除附件并查看下载次数；列出远程 Tag 并可删除
- 仓库高级设置：编辑 Topics、默认分支、公开 / 私有、归档状态与仓库重命名；重命名会二次确认并尝试同步本地 origin；协作者可增删并选择权限，分支保护可一键开启 / 关闭
- Actions 运行管理：查看运行记录与状态，重跑、取消、下载运行日志、打开运行页；列出声明的 workflow，并通过 `workflow_dispatch` 手动触发；可删除 Actions 产物
- 账号与仓库：显示当前账号，列出 Token 可见的仓库，按名称 / 描述本地搜索，支持 Fork、Star / Unstar、Watch / Unwatch、打开仓库与新建仓库
- GitHub API 扩展：仓库属性、协作者、分支保护、组织仓库、用户仓库、Fork、Star / Watch、PR 合并 / 评论 / 标签 / reviewer / review、Issue 与里程碑、Release 附件、远程 Tag、Actions 运行 / 日志 / 手动触发 / 产物删除；Actions 日志与 artifact 下载沿用 302 签名地址，不把 Token 带到第三方域名
- 自测与截图：`--snapshot` 联网模式新增仓库高级设置、PR、Release、Actions、Issues、账号六个管理窗口截图

[0.9.0]: https://github.com/styisme/GitDesk/releases/tag/v0.9.0

## [0.8.0] - 2026-11-29

### Added

- 新建 GitHub 仓库：在当前登录账号下创建公开 / 私有仓库，可填写描述、选择是否用 README 初始化；创建后展示克隆地址，支持复制和打开仓库页面。欢迎页、命令面板与 GitHub 协作窗口均可进入
- 仓库设置：GitHub 协作窗口可修改当前仓库的描述、主页，以及 Issues、Projects 开关；保存后通过 GitHub API 立即同步，刷新后回读实际状态
- 新增 GitHub 账号读取、`POST /user/repos` 创建仓库与 `PATCH /repos/{owner}/{repo}` 设置更新封装，沿用设置中的 Token 与软件内代理

[0.8.0]: https://github.com/styisme/GitDesk/releases/tag/v0.8.0

## [0.7.0] - 2026-11-29

### Added

- GitHub 协作窗口：基于当前仓库的 GitHub 远程创建 Pull Request、远程 Tag 与 Release，并在软件内下载 Actions 构建产物（zip）；命令面板和远程页均可进入
- GitHub 协作沿用设置中的 Token 与软件内代理；仓库地址支持 HTTPS、SSH 与 `git@github.com:owner/repo` 形式
- 构建产物下载会处理 GitHub 的 302 签名地址，避免把 Token 带到第三方下载域名

[0.7.0]: https://github.com/styisme/GitDesk/releases/tag/v0.7.0

## [0.6.0] - 2026-11-29

### Added

- 软件内代理：设置页新增「跟随系统 / 不使用代理 / 手动代理」，统一作用于 GitHub API、HTTPS 克隆 / fetch / pull / push、更新检查、Git 安装包下载、系统 Git 子进程和 GCM 登录；支持 HTTP/HTTPS 代理认证，并可一键测试连接

[0.6.0]: https://github.com/styisme/GitDesk/releases/tag/v0.6.0

## [0.5.1] - 2026-11-29

### Fixed

- 修复全局 TextBox 自定义模板重复计算 Padding，导致输入框内容视口被压成一条线、文字不可见或无法正常输入；影响批量克隆的用户名 / 目标路径、设置页等所有单行输入框

[0.5.1]: https://github.com/styisme/GitDesk/releases/tag/v0.5.1

## [0.5.0] - 2026-11-29

批量克隆 GitHub 用户仓库，并完成一批工作流与界面增强。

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
- 主题：新增深色与高对比配色，设置页可选浅色 / 深色 / 高对比 / 跟随系统，切换即时生效；控件颜色改为动态资源，ComboBox 使用自绘深色模板
- 命令面板：`Ctrl+K` 打开全屏命令面板，支持搜索并执行打开、克隆、新建、仓库管理、刷新、设置、切页、切主题、检查更新等命令
- 快捷键：`Ctrl+O` 打开仓库、`Ctrl+R` / F5 刷新当前页、`Alt+1..4` 切换变更/历史/分支/远程、`Esc` 关闭面板
- 多窗口：仓库管理页可把选中仓库在新窗口打开；第二窗口关闭时直接退出，不接管托盘与全局关闭设置
- 资源管理器右键：安装包注册当前用户「Open in GitDesk」，在文件夹或文件夹空白处直接打开该目录
- 更新检查：命令面板「检查更新」读取 GitHub Releases 最新版本，可下载安装包并启动安装程序；无安装包时打开 Releases 页
- 逐行暂存：逐块对话框改为逐行勾选列表，可只暂存勾选的 + / - 行，也可整块暂存；暂存后重开仓库句柄，避免索引缓存过期
- Diff 增强：变更页与历史页的差异新增并排/统一视图、忽略空白开关、左右同步滚动、词级高亮；图片文件显示新旧两版预览
- 冲突双栏：冲突横幅新增「双栏合并」，逐文件对比“我的/对方”内容，可整文件采用任一侧并自动暂存；新增「中止」放弃 merge / cherry-pick / revert / rebase
- 文件历史：历史页选中文件后可查看只包含该路径改动的提交列表
- 分支维护：分支页新增「重命名」本地分支与「清理远程」（fetch --all --prune）
- 批量克隆：输入 GitHub 用户名读取其仓库列表，勾选后依次克隆到同一根目录；支持过滤 fork / 归档、私有仓库 Token、整体进度与跳过已存在仓库
- 自动 fetch：设置页新增「打开仓库时自动 fetch」，在后台更新远程跟踪分支，不改动工作区
- 自测扩展：`--selftest` 覆盖 stash、tag、amend、revert、冲突标记与继续、冲突双栏数据与整文件解决、hunk/逐行暂存、rebase、软重置、reflog、blame；`--snapshot` 增加储藏/标签/逐块暂存/reflog/blame/命令面板/并排 diff/冲突双栏/文件历史截图

[0.5.0]: https://github.com/styisme/GitDesk/releases/tag/v0.5.0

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
