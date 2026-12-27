# 常见问题 / FAQ

**简体中文** | [English](#english)

## 中文

### 1. 支持哪些系统？

Windows 10（建议 1809 及以上）和 Windows 11，x64；0.9.2 起另有 Linux 移植版（见第 12 条）。Windows 安装包自带 .NET 运行时，目标机器不需要预装 .NET；但 SSH 地址需要系统 Git。

### 2. 安装时提示“未知发布者”怎么办？

当前安装包没有代码签名，SmartScreen 会拦截。确认文件来自 [GitHub Releases](https://github.com/styisme/GitDesk/releases) 后，点“更多信息 → 仍要运行”。不要从第三方网盘或转载站下载。

### 3. 安装后任务栏没有 GitDesk 图标？

Windows 11 不允许安装程序静默固定任务栏。打开开始菜单，右键 GitDesk，选择“固定到任务栏”；安装完成页也有同样提示。桌面和任务栏快捷方式在安装时是可选任务。

### 4. 提示找不到 Git，SSH 和 GitHub 登录入口也不见了？

首次启动会检查系统 Git。没装时可以点“自动安装 Git”（先走 winget，失败后下载官方安装包）；也可以自己装 Git for Windows 后重启 GitDesk。选择“暂不安装”时，依赖 Git 的 SSH / GitHub 登录入口会隐藏，本地和 HTTPS 功能仍可用。

### 5. clone / pull 提示认证失败？

- HTTPS：在“设置”里填用户名和 Personal Access Token，或点“用 GitHub 登录…”走 GCM 浏览器授权。
- SSH：确认 `git@...` 地址、私钥路径和系统 `git` 可用；GitDesk 以 `GIT_TERMINAL_PROMPT=0` 调用系统 Git，不会弹终端让你输密码。
- 公司网络需要代理时，先确认系统 Git 的代理配置可用。

### 6. pull / merge / cherry-pick 冲突了怎么办？

变更页会显示冲突横幅和冲突文件。简单冲突可直接打开“双栏合并”，逐文件整文件采用“我的”或“对方”并自动暂存；复杂冲突用编辑器解决文件内容后，点“暂存全部冲突文件”或逐个暂存，再点“继续”完成 merge / cherry-pick / revert，也可以点“中止”放弃本次操作。双栏视图不是逐行合并编辑器，复杂冲突建议先用外部工具处理。

### 7. 设置和 Token 存在哪里？会上传吗？

`%APPDATA%\GitDesk\settings.json`，包括提交身份、HTTPS Token、SSH 私钥路径、语言、关闭行为和仓库列表。Windows 下 HTTPS Token 与 SSH 口令使用 DPAPI 加密（仅当前 Windows 用户可解密）；Linux 版配置在 `~/.config/GitDesk/settings.json`，没有 DPAPI，凭据以 Base64 保存、靠 600 权限保护，等同明文。SSH 私钥路径和仓库列表等元数据在两个平台都是明文；不会上传到任何服务器。共用电脑建议用低权限 Token，且不要把这个文件提交到仓库。

### 8. 为什么安装包约 45 MB？

安装包是自包含发布，带 .NET 10 运行时和 WPF 依赖，所以比“框架依赖”版本大；换来的是目标机器不用预装 .NET。

### 9. README 或仓库里的截图显示不出来？

GitHub 会把 README 的相对图片指向 `raw.githubusercontent.com`，部分网络访问该域名会超时。README 已改用 jsDelivr CDN 绝对地址；如果仍破图，可按 `Ctrl+F5` 刷新。直接打开 `blob/.../xxx.png` 的文件页仍走 raw 主机，可能继续破图，用 README 里的 CDN 链接即可。

### 10. 卸载后配置还在吗？

在。卸载不会删除 `%APPDATA%\GitDesk\settings.json`，重装后提交身份和仓库列表仍保留。要彻底清理，手动删除该目录。

### 11. 怎么反馈问题？

普通 Bug 和功能请求请用 [Issues](https://github.com/styisme/GitDesk/issues/new/choose)，并按模板附版本、系统（Windows 版本或 Linux 发行版）和复现步骤。安全漏洞不要开公开 Issue，走 [SECURITY.md](../SECURITY.md) 里的私密渠道。

### 12. 有 Linux 版吗？怎么装？

有，0.9.2 起提供 Linux 移植版，源码在 `src/GitDesk.Linux`。它不是安装包，而是「publish 输出 + `run.sh`」的分发包：装好 .NET 10 运行时与系统 `git`，把 `run.sh` 和可执行文件放同一目录后 `./run.sh` 启动，日志在 `~/.cache/gitdesk/last-run.log`。GitHub 浏览器登录需要 Git Credential Manager（可选），没装就在设置里直接填用户名 + Token。配置在 `~/.config/GitDesk/settings.json`；Linux 没有 DPAPI，凭据以 Base64 保存在 600 权限的文件里，共用电脑请用低权限 Token。

### 13. Linux 上点“用 GitHub 登录…”浏览器成功了，应用却报 406 或凭据缺失？

先别怀疑网络。最常见的原因不是 GitHub 拒绝请求，而是本机没有可用的 Secret Service 凭据库：`git-credential-manager diagnose` 会显示 `Failed to open the Secret Service session / No such secret collection at path: /org/freedesktop/secrets/collection/login`。GCM 拿到 token 后写凭据库失败，git 只把最后一行错误抛给应用，于是显示成 `406 (Not Acceptable)` 之类的噪声。

处理方式（任选其一）：

- 让 GitDesk 自己降级：0.9.2 之后的构建在首次失败后会用 GCM 的文件凭据库重试一次，凭据落在 `~/.gcm/store`（0600）。
- 手工固定凭据库：`git config --global credential.credentialStore plaintext`，再重新点一次登录。
- 想让 token 进密钥环：装 `libsecret-tools`，确认 `gnome-keyring-daemon` 已随会话解锁，再 `secret-tool store` 建出默认集合，然后用 `credentialStore=secretservice`。

排查时打开 GCM 自己的日志最省事：`GCM_TRACE=~/.cache/gcm/gcm-trace.log git credential-manager github login --browser --force`，日志里能看到具体请求与状态码。文件凭据库是明文，虽然权限是 0600，共用电脑请改用低权限 Token。

## English

### 1. Which systems are supported?

Windows 10 (1809 or later recommended) and Windows 11, x64; since 0.9.2 there is also a Linux port (see 12). The Windows installer is self-contained and does not require .NET on the target machine; SSH URLs do require system Git.

### 2. SmartScreen says “unknown publisher”. What should I do?

The installer is not code-signed yet. After confirming it came from [GitHub Releases](https://github.com/styisme/GitDesk/releases), choose “More info → Run anyway”. Do not download from third-party mirrors.

### 3. GitDesk is missing from the taskbar after installation.

Windows 11 does not allow an installer to pin silently. Open the Start menu, right-click GitDesk, and choose “Pin to taskbar”. The installer’s finish page shows the same hint. Desktop and taskbar shortcuts are optional install tasks.

### 4. Git is not found and the SSH / GitHub sign-in entries disappeared.

GitDesk checks for system Git on first launch. Use “Install Git automatically” (winget first, then the official installer), or install Git for Windows yourself and restart GitDesk. If you choose “Not now”, Git-dependent SSH and GitHub sign-in entries are hidden; local and HTTPS features still work.

### 5. Clone or pull fails with an authentication error.

- HTTPS: enter a username and Personal Access Token in Settings, or use “Sign in with GitHub…” through GCM.
- SSH: check the `git@...` URL, key path, and that system `git` works. GitDesk calls system Git with `GIT_TERMINAL_PROMPT=0`, so it will not open a terminal prompt.
- Behind a corporate proxy, make sure system Git’s proxy settings work first.

### 6. How do I resolve a pull / merge / cherry-pick conflict?

The Changes page shows a conflict banner and conflicted files. For simple cases, open Merge view and take ours or theirs for each whole file; it is staged automatically. For complex cases, resolve the contents in an editor, stage all or one by one, then click Continue. You can also Abort the operation. The side-by-side view is not a line-level merge editor; use an external tool for complex conflicts.

### 7. Where are settings and tokens stored? Are they uploaded?

`%APPDATA%\GitDesk\settings.json` stores author identity, HTTPS tokens, SSH key paths, language, close behavior, and the repository list. On Windows, HTTPS tokens and SSH passphrases are protected with DPAPI (CurrentUser). On Linux, settings live in `~/.config/GitDesk/settings.json`; there is no DPAPI, so credentials are stored Base64-encoded behind 600 file permissions, which is effectively plaintext. SSH key paths and repository metadata remain plaintext on both platforms. Nothing is uploaded. Use a low-scope token on shared machines and never commit this file.

### 8. Why is the installer about 45 MB?

It is a self-contained build with the .NET 10 runtime and WPF dependencies. That makes it larger, but the target machine does not need .NET preinstalled.

### 9. README or repository screenshots do not render.

GitHub points relative README images at `raw.githubusercontent.com`, which some networks cannot reach. The README now uses absolute jsDelivr CDN URLs; press `Ctrl+F5` if an old broken image is cached. Opening a `blob/.../xxx.png` file page still uses the raw host and may stay broken; use the CDN link in the README.

### 10. Are settings kept after uninstall?

Yes. Uninstalling does not delete `%APPDATA%\GitDesk\settings.json`, so author identity and the repository list survive a reinstall. Delete that folder manually for a full cleanup.

### 11. How do I report a problem?

Use [Issues](https://github.com/styisme/GitDesk/issues/new/choose) for normal bugs and feature requests, including the version, the OS (Windows version or Linux distribution), and reproduction steps. Do not open a public issue for security problems; use the private channel in [SECURITY.md](../SECURITY.md).

### 12. Is there a Linux build, and how do I install it?

Yes, since 0.9.2. The source is `src/GitDesk.Linux`. It is not an installer but a publish output plus `run.sh`: install the .NET 10 runtime and system `git`, keep `run.sh` beside the executable, and start `./run.sh`; the log is `~/.cache/gitdesk/last-run.log`. GitHub browser sign-in needs Git Credential Manager (optional); otherwise enter a username and token in Settings. Settings live in `~/.config/GitDesk/settings.json`; without DPAPI, credentials sit Base64-encoded in a 600-permission file, so use a low-scope token on shared machines.

### 13. On Linux, the browser says the GitHub sign-in succeeded but the app reports 406 or "credential missing".

Suspect the local credential store before the network. The usual cause is an unusable Secret Service store: `git-credential-manager diagnose` prints `Failed to open the Secret Service session / No such secret collection at path: /org/freedesktop/secrets/collection/login`. GCM gets the token but cannot persist it, and git passes only the last error line to the app, where it shows up as `406 (Not Acceptable)` and similar noise.

Fix it in any of these ways:

- Let GitDesk degrade by itself: builds after 0.9.2 retry once with GCM's file store, writing to `~/.gcm/store` (0600).
- Pin the store manually: `git config --global credential.credentialStore plaintext`, then sign in again.
- To keep the token in the keyring, install `libsecret-tools`, make sure `gnome-keyring-daemon` is unlocked with the session, create the default collection with `secret-tool store`, then use `credentialStore=secretservice`.

For debugging, turn on GCM's own log: `GCM_TRACE=~/.cache/gcm/gcm-trace.log git credential-manager github login --browser --force`. The file store is plaintext; permissions are 0600, but prefer a low-scope token on shared machines.
