# 贡献指南

感谢你愿意改进 GitDesk。这个项目是 Windows 原生 Git 客户端，代码以 C# / WPF 为主，安装包使用 Inno Setup 6。

## 环境

- Windows 10 或更高版本
- .NET 10 SDK
- Git for Windows（开发时需要；应用运行 SSH 远程也依赖它）
- Inno Setup 6（只在打安装包时需要）

检查环境：

```powershell
dotnet --version
git --version
```

## 本地构建与自测

```powershell
dotnet build GitDesk.slnx
dotnet run --project src\GitDesk.Windows -- --selftest "C:\path\to\some\repo" selftest.txt
```

`--selftest` 会自己建临时仓库跑完整链路，再读取传入仓库的历史与提交详情。输出最后一行应为 `RESULT: PASS`。

界面改动请用离屏截图自检，不要依赖桌面截屏：

```powershell
$out = "$env:TEMP\gitdesk-snapshots"
Remove-Item $out -Recurse -Force -ErrorAction SilentlyContinue
.\src\GitDesk.Windows\bin\Debug\net10.0-windows\GitDesk.Windows.exe --snapshot $out .
```

没有 Git 的环境可以用 `GITDESK_NO_GIT=1` 检查安装引导页。

## 代码约定

- 服务层集中在 `GitService`，页面不直接调用 LibGit2Sharp
- 可预期的失败抛 `GitException`，由界面统一提示，不要把原始异常直接弹给用户
- 所有用户可见文案走 `Loc.T` / `Loc.F` 或 XAML 的 `DynamicResource`，不要新增中英文硬编码
- 新增资源键必须同时补 `Localization/Strings.zh-CN.xaml` 和 `Strings.en-US.xaml`
- 长时间 Git 操作放线程池，界面进入忙碌态，不阻塞消息循环
- 遵守现有 Win11 设置页样式：`#F3F3F3` 背景、白色卡片、`#E5E5E5` 边框、`#0F6CBD` 强调色

## 提交与 PR

- 提交信息使用 Conventional Commits 前缀：`feat:`、`fix:`、`docs:`、`build:`、`refactor:`、`chore:`
- 一个 PR 只做一件事；UI 改动附截图或 `--snapshot` 产物
- 修 bug 升 PATCH，新增功能升 MINOR，破坏兼容才升 MAJOR
- 用户可见变更必须更新 `CHANGELOG.md` 顶部对应版本；安装包版本由 CHANGELOG 驱动

## 安装包

```powershell
pwsh -ExecutionPolicy Bypass -File installer\build.ps1
```

安装包为自包含 `win-x64`，目标机器不需要预装 .NET。脚本会从 `GitDesk.Windows.csproj` 读取版本，也可以显式传 `-Version`。

## AI 参与

本项目允许 AI 辅助开发，但提交者必须对代码负责：读懂改动、跑过自测、确认没有把 token、私钥或本机路径带进仓库。AI 参与范围见 [docs/AI_DISCLOSURE.md](docs/AI_DISCLOSURE.md)，生成、审阅和验证规则见 [docs/AI-DEVELOPMENT-GUIDELINES.md](docs/AI-DEVELOPMENT-GUIDELINES.md)。
