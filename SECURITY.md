# 安全策略 / Security Policy

**简体中文** | [English](#english)

## 报告安全问题

请不要为安全漏洞开公开 Issue。请通过 GitHub 的私密渠道报告：

<https://github.com/styisme/GitDesk/security/advisories/new>

报告中请尽量包含：

- 受影响版本（例如 `0.4.0`）和 Windows 版本
- 复现步骤、实际结果与预期结果
- 影响范围（凭据泄露、任意代码执行、安装包篡改等）
- 可选的日志、截图或最小复现仓库

我会尽量在 7 天内确认收到，并在修复后于 Release 说明中披露。请不要在修复发布前公开细节。

## 支持范围

| 版本 | 安全修复 |
| --- | --- |
| 最新 Release（当前 `0.4.x`） | 支持 |
| 更早版本 | 建议先升级到最新版 |

## 已知的安全边界

以下内容不是漏洞，但使用前应当知道：

- **安装包未签名**：SmartScreen 会提示“未知发布者”。请只从 [GitHub Releases](https://github.com/styisme/GitDesk/releases) 下载。
- **凭据明文保存**：HTTPS Token、SSH 私钥路径等保存在 `%APPDATA%\GitDesk\settings.json`，没有系统凭据库加密。请勿把该文件提交到仓库或发给他人；共用电脑建议使用单独的低权限 Token。
- **无遥测**：当前版本没有使用统计或崩溃上报。联网只发生在 Git 远程操作、GitHub 登录（GCM）和自动安装 Git 时。
- **SSH 走系统 Git**：私钥由系统 `git` 子进程使用，GitDesk 只传路径，不读取私钥内容。

## English

### Reporting a vulnerability

Please do not open a public issue for security problems. Report privately through GitHub Security Advisories:

<https://github.com/styisme/GitDesk/security/advisories/new>

Include the affected version, Windows version, reproduction steps, impact, and any logs or a minimal repository. I aim to acknowledge within 7 days and disclose after a fix is released. Please do not publish details before the fix.

### Supported versions

Only the latest release (currently `0.4.x`) receives security fixes. Older versions should be upgraded.

### Known security boundaries

- The installer is **not code-signed**; SmartScreen may warn about an unknown publisher. Download only from GitHub Releases.
- HTTPS tokens and SSH key paths are stored **in plaintext** in `%APPDATA%\GitDesk\settings.json`. Do not commit or share this file; use a low-scope token on shared machines.
- There is **no telemetry**. Network access only happens for Git remote operations, GitHub sign-in through GCM, and automatic Git installation.
- SSH uses system Git; GitDesk passes the key path and does not read the private key itself.
