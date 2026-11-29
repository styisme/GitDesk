# 第三方组件与许可 / Third-Party Notices

GitDesk 自身以 MIT 协议发布（见 `LICENSE`）。安装包和构建过程包含以下第三方组件；它们各自保留原有许可证，本文不替代上游许可证原文。

GitDesk itself is released under MIT (see `LICENSE`). The installer and build process include the third-party components below; each keeps its own license. This file is a notice, not a replacement for the upstream license texts.

## 运行时 / Runtime

| 组件 | 用途 | 许可证 | 上游 |
| --- | --- | --- | --- |
| .NET 10 / WPF | 运行时与桌面 UI 框架 | MIT | <https://github.com/dotnet/runtime> |
| LibGit2Sharp 0.32.0 | .NET 的 libgit2 绑定 | MIT | <https://github.com/libgit2/libgit2sharp> |
| libgit2 | Git 操作核心，随 LibGit2Sharp 原生包分发 | GPL-2.0 with linking exception | <https://github.com/libgit2/libgit2> |
| llhttp | libgit2 的 HTTP 解析依赖 | MIT | <https://github.com/nodejs/llhttp> |

libgit2 采用 **GPL-2.0 with linking exception**：把 libgit2 链接进其他程序并分发该组合不受 GPL 的传染性限制，但修改 libgit2 本身或单独分发其源码时仍需遵守 GPL-2.0。完整例外条款见上游 `COPYING`。

libgit2 is licensed under **GPL-2.0 with linking exception**. Linking it into another program and distributing that combination is permitted without the GPL's copyleft applying to the whole; modifying libgit2 itself or distributing its source separately still requires GPL-2.0 compliance. See the upstream `COPYING` for the exact exception.

## 构建与安装 / Build and installer

| 组件 | 用途 | 许可证 | 上游 |
| --- | --- | --- | --- |
| Inno Setup 6 | 生成 Windows 安装包 | Inno Setup License | <https://github.com/jrsoftware/issrc> |

Inno Setup 只在构建安装包时使用；生成的安装程序包含 Inno Setup 的运行时代码，需保留其许可声明。Inno Setup is used at build time; the generated installer includes the Inno Setup runtime, and its license notice must be retained.

## 项目资产 / Project assets

- `src/GitDesk.Windows/Assets/app.ico`、`app-icon.png`：GitDesk 项目图标，随本项目 MIT 协议发布。
- `installer/assets/wizard-large.png`、`wizard-small.png`：GitDesk 安装向导品牌图，随本项目 MIT 协议发布。
- 界面截图由 `--snapshot` 离屏渲染生成，随本项目 MIT 协议发布。

## 不随安装包分发 / Not distributed

GitHub Actions、shields.io 徽章、jsDelivr CDN 只用于构建或 README 展示，不进入安装包。GitHub Actions 与 shields.io 徽章、jsDelivr CDN are build/README-only and are not bundled.

## 重新分发 / Redistribution

如果你重新分发 GitDesk 安装包或修改版，请：

1. 保留 `LICENSE` 与本文件；
2. 保留 libgit2、llhttp、Inno Setup 的许可证声明；
3. 若修改 libgit2 本身，按 GPL-2.0 提供对应源码；
4. 不要暗示上游作者为你的修改版背书。

If you redistribute GitDesk or a modified build, keep `LICENSE` and this file, keep the libgit2/llhttp/Inno Setup notices, provide libgit2 source if you modified libgit2 itself, and do not imply upstream endorsement.
