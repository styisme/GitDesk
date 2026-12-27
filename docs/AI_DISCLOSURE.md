# AI 生成声明

GitDesk 是一个由 AI 辅助开发的桌面 Git 客户端（Windows 安装包版 + Linux 移植版）。本文说明 AI 在项目中的参与范围、人类负责的工作、已经完成的验证，以及仍然存在的局限。

**核心声明：约 90% 的代码由 AI 直接输出；人类开发者负责产品定义、架构取舍、代码审阅、Windows 与 Linux 真机验证、安装包验收与发布决策。**

比例按模块和改动量粗估，不是逐行统计；取整时偏保守。本文档本身由 AI 起草，按《GitDesk AI 开发规范》由维护者审阅后发布。

最后更新：2026-11-29

## AI 参与的部分

- `src/GitDesk.Windows/Services/`：Git 服务、LibGit2Sharp 调用、Git 环境探测与安装、HTTPS / SSH 配置、GitHub 登录、设置读写、自测与离屏截图
- `src/GitDesk.Windows/Views/`：变更页、历史页、分支页、远程页、仓库管理、克隆、设置、Git 安装引导、关闭询问框
- `src/GitDesk.Windows/MainWindow.xaml` 与 `App.xaml.cs`：主窗口布局、导航、单实例、托盘接线和关闭策略
- `src/GitDesk.Windows/Localization/`：简体中文和英文资源字典，以及 `Loc` 切换逻辑
- `installer/GitDesk.iss`、`installer/build.ps1`、`installer/assets/`：Inno Setup 脚本、品牌向导图生成脚本和安装包构建流程
- `.github/workflows/`：Windows 日常构建、Linux 日常构建和 CHANGELOG 驱动的 Release 工作流（Linux 包由 Release 的 `linux-package` 作业自动挂载）
- `README.md`、`README_EN.md`、`docs/USER_GUIDE_*.md`、`docs/DEVELOPMENT_CONSTRAINTS.md`、`CHANGELOG.md`：文档、用户手册和发布说明草稿
- `docs/screenshots/` 与 `--snapshot` 截图流程：界面视觉自检产物

## 人类负责的工作

- 产品定位、功能取舍、版本计划和发布时机
- 架构决策：WPF + LibGit2Sharp、服务层集中、双语资源、单实例与托盘方案
- 对 AI 产出的代码逐段审阅，尤其是凭据、命令执行、路径处理和安装脚本
- 在真实 Windows 10/11 环境上编译、运行、回归和验收
- 安装包在临时目录或干净环境中的安装、启动、卸载验证
- Token、私钥、账号等敏感信息的处理和仓库公开检查
- 最终是否合并、是否发布、发布哪个版本

## 验证状态

| 项目 | 状态 |
|---|---|
| Debug 编译 | 编译通过（0.9.2） |
| Release 编译 | 编译通过（0.9.2，Windows CI） |
| `--selftest` | `RESULT: PASS` |
| `--snapshot` | 生成 01–07、09、10–21，以及 22–26 等离屏截图；无 Git 时额外生成 08 |
| GitHub Actions | Windows Build 与 Windows Release 均成功；新增 Linux Build（ubuntu-latest，publish + Xvfb 自测 + tar.gz artifact） |
| Linux 移植版 | Debian 13 / i3-3110M（x86-64-v2）编译通过，`--selftest` 为 PASS，Xvfb 离屏截图核对界面与设置页布局 |
| Release 附件 | `GitDesk-0.9.2-x64-setup.exe` 与 `GitDesk-0.9.2-linux-x64.tar.gz`，已核对 Release 页面、文件名与下载后的 sha256 |
| 安装包构建 | Windows CI 成功，产物约 45 MB |
| 关闭询问 / 托盘完整点击链路 | 部分验证：早期观察到询问框和托盘通知；最终构建未做完整前台点击验收 |
| 安装向导视觉 | 品牌图已编译进包；0.9.x 未在真实向导中完整点击验收 |
| 任务栏快捷方式 | 已写入 `User Pinned\TaskBar`；Windows 11 是否显示未验证 |
| 干净环境安装 / 卸载 | 未做 0.9.2 在干净环境下的完整安装/卸载验收 |
| 代码签名 | 未签名，SmartScreen 可能提示未知发布者 |

“0 警告 0 错误”只证明编译正确；“CI 绿了”只证明流水线走通；都不等于所有功能已在真实桌面验证。

## 已知局限

1. **真实桌面验证不完整。** 0.4.0 收尾阶段按维护者要求没有在前台启动应用和安装向导。关闭询问、托盘菜单、安装向导和任务栏的实际鼠标操作没有完成完整的最终验收。
2. **Windows 11 任务栏限制。** 安装程序不能静默固定任务栏。当前做法是写入 `User Pinned\TaskBar`，并在完成页和用户手册提示从开始菜单右键 GitDesk 选择“固定到任务栏”；该方案在 Windows 11 上的实际显示仍需使用者确认。
3. **安装向导视觉未完整走查。** 深色品牌图、动态样式和完成页提示已经编译通过，但没有在最终安装包中逐页点击检查布局和文字换行。
4. **关闭行为的边界场景未复测。** 早期测试中曾观察到重复 `WM_CLOSE` 产生多个“关闭 GitDesk”顶层句柄，以及测试期间 `CloseBehavior` 被写成 `background` 的异常；测试设置已还原，但根因尚未定位，最终版本需要在受控桌面复现。
5. **凭据只做本机加密。** `%APPDATA%\GitDesk\settings.json` 中的 HTTPS Token 与 SSH 口令使用 Windows DPAPI（CurrentUser）加密，只有当前 Windows 用户能解密；SSH 私钥路径、仓库列表等元数据仍为明文。该文件仍应视为敏感文件，只在个人可信机器上使用。Linux 版没有 DPAPI，`~/.config/GitDesk/settings.json` 中的凭据以 Base64 保存、靠 600 权限保护，等同明文。
6. **未做代码签名。** 安装包和 exe 都没有签名，首次运行可能触发 SmartScreen；这不代表代码经过第三方安全审计。
7. **AI 可能遗漏边缘情况。** LibGit2Sharp 的失败分支、异常仓库状态、特殊路径、旧配置迁移、不同 Windows 版本和不同 Linux 桌面（Wayland / X11、缩放、托盘）的行为，仍依赖人类测试补充。
8. **GitDesk 是个人维护的桌面工具。** 不保证适合生产关键场景；重要仓库操作前请备份，并优先用命令行 Git 复核。

## 协议

本项目遵循 [MIT License](../LICENSE)。

## 相关文档

- [GitDesk AI 开发规范](AI-DEVELOPMENT-GUIDELINES.md)
- [开发约束](DEVELOPMENT_CONSTRAINTS.md)
- [用户手册（中文）](USER_GUIDE_zh.md)
- [上游 AI 开发规范](https://github.com/styisme/ai-development-guidelines)（CC BY 4.0）
