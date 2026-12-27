**English** | [简体中文](README.md)

# GitDesk

[![Windows build](https://github.com/styisme/GitDesk/actions/workflows/windows-build.yml/badge.svg)](https://github.com/styisme/GitDesk/actions/workflows/windows-build.yml)
[![Linux build](https://github.com/styisme/GitDesk/actions/workflows/linux-build.yml/badge.svg)](https://github.com/styisme/GitDesk/actions/workflows/linux-build.yml)
[![Release](https://github.com/styisme/GitDesk/actions/workflows/windows-release.yml/badge.svg)](https://github.com/styisme/GitDesk/actions/workflows/windows-release.yml)
[![Version](https://img.shields.io/badge/version-0.9.2-512BD4)](CHANGELOG.md)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%2B%20%7C%20Linux%20x64-brightgreen)]()
[![Made with AI](https://img.shields.io/badge/made%20with-AI-FF6B6B)](docs/AI_DISCLOSURE.md)

A native Git client built with **.NET 10 + WPF + LibGit2Sharp**. Light Fluent UI, covering repositories, staging and commits, history, branches, and remotes. Windows is the primary installer build; a Linux port of the same UI is included (see Linux (port) below).

Git work is provided by libgit2 (LibGit2Sharp 0.32). HTTPS uses libgit2 directly; SSH URLs are handled by system Git.

**Download the latest release**: [GitDesk Releases](https://github.com/styisme/GitDesk/releases/latest) · Windows 10/11 x64 installer about 45 MB, self-contained .NET runtime · Linux x64 source and package

## AI disclosure

This project is developed with AI assistance. AI helps draft and iterate code, UI, and documentation. Requirements, real Windows and Linux testing, installer acceptance, and release decisions are handled by the maintainer. See [docs/AI_DISCLOSURE.md](docs/AI_DISCLOSURE.md) for scope; development rules are in [docs/AI-DEVELOPMENT-GUIDELINES.md](docs/AI-DEVELOPMENT-GUIDELINES.md) (Chinese).

## Why GitDesk

- **Native and light**: .NET 10 + WPF, no Electron or WebView shell; the installer is self-contained, so the target machine does not need .NET.
- **Everyday work in one window**: open, clone, stage, commit, history, branches, and remotes without switching to a terminal.
- **Multi-repository friendly**: add, scan, and batch fetch + pull across projects.
- **Tray resident**: close to the tray and restore the existing window on the next launch, without a second tray icon.
- **Bilingual UI**: follows the system language on first launch and switches instantly in Settings.

## Status

Current version: **0.9.2**: the Windows installer is published and the Linux port is part of the main repository. See [CHANGELOG.md](CHANGELOG.md) for history and [docs/ROADMAP.md](docs/ROADMAP.md) for directional next steps. The roadmap is not a release commitment.

## Features

- Open a local repository, initialize one, or clone with progress
- Bulk clone: enter a GitHub username, load their repositories, select the ones you want, and clone them into one shared root folder; filter forks / archived repos, and existing clones are skipped
- Changes page with staged / unstaged columns, double-click staging, line-level diff, discard changes; stage by hunk or by line
- Enhanced diff: side-by-side / unified views, ignore whitespace, synchronized scrolling, word-level highlights; image diffs show both versions
- Conflict handling: the banner lists conflicts; a side-by-side window resolves each file by taking ours or theirs and auto-stages it, and you can stage all, continue, or abort merge / cherry-pick / revert / rebase
- Commit and commit-and-push; amend, soft reset, revert, reflog; configurable author name and email
- History, commit details, per-file patch against the parent, cherry-pick; 300 commits by default with load-more, search by message / author, single-file history and blame
- Branches: create, checkout, rename, delete, merge, rebase; remote branches create local tracking branches; delete remote branches, set upstream, prune stale remote-tracking branches
- Stash and tags: create / apply / pop / drop stash, create / delete / push tags
- Remotes: add / remove, fetch, pull, push, ahead / behind counts
- Multi-repository manager: add, scan, batch fetch + pull, remove from list, delete local repository; each row shows branch / ahead-behind / change count and can open in a new window
- Auto fetch: an option to fetch in the background when opening a repository, updating remote-tracking branches without touching the worktree
- Themes: light / dark / high contrast / follow system, applied instantly from Settings
- Command palette and shortcuts: `Ctrl+K` to search and run commands, `Ctrl+O` to open, `Ctrl+R`/F5 to refresh, `Alt+1..4` to switch pages
- Touchpad and wheel: pixel-level smooth scrolling, scroll chaining from lists to the outer page, Shift+wheel and native horizontal touchpad gestures, and pixel-based long-list scrolling
- Update check: "Check for updates" in the palette reads GitHub Releases and can download and launch the installer
- Explorer context menu: the installer registers "Open in GitDesk" for folders
- HTTPS username / token; GitHub browser sign-in through Git Credential Manager
- In-app proxy: system / no proxy / manual HTTP(S) proxy, applied to GitHub API, HTTPS clone/fetch/pull/push, update checks, Git downloads, system Git and GCM sign-in; supports proxy authentication and a connection test
- GitHub collaboration: create pull requests, remote tags and releases, and download Actions artifacts in-app for the current repository's GitHub remote; reuses the token and proxy from Settings
- GitHub repository management: create public / private repositories under the signed-in account or an organization, optionally clone and open right after creation; edit description, homepage, topics, default branch, visibility and archive state, and manage collaborators and branch protection
- Pull requests and issues: dedicated windows with state filters, details, merge (merge / squash / rebase), close / reopen, comments, labels, reviewers and reviews; issues can be created, commented on, assigned, labeled and attached to milestones
- Releases, tags and Actions: edit / publish / delete releases, upload and delete assets, see download counts, delete remote tags; view workflow runs, rerun, cancel, download logs, dispatch workflows and delete artifacts
- Account and repositories: current account plus token-visible repositories, local search by name / description, Fork, Star / Watch and open on GitHub
- First-run Git detection and automatic Git for Windows installation
- Win11 settings-style Fluent UI with light, dark, and high-contrast palettes; navigation indicator animation, staggered list fade-in, and diff fade
- Simplified Chinese / English UI: follows the system language on first launch, switchable in Settings without restart
- Background mode: closing to the tray, first-close prompt for background vs exit with a remember option, and a Settings policy
- Single instance: launching again from the Start menu restores the existing tray window instead of starting a second process
- Inno Setup installer with bilingual UI, per-user or all-users install, branded wizard art, Start menu, optional desktop and taskbar shortcuts
- `--selftest` service test and `--snapshot` offscreen visual check
- Linux port: same WPF UI on the WPF-NT runtime with SDL3; libgit2 for local work, system Git for SSH / rebase / hunk staging; settings, themes, and GitHub tools match the Windows build

## Screenshots

`--snapshot` offscreen rendering (not desktop screenshots). The GIF gives a quick tour; the grid below covers each page. Images use jsDelivr CDN so they do not depend on GitHub's raw host.

<p align="center">
  <img src="https://gcore.jsdelivr.net/gh/styisme/GitDesk@20367f6/docs/screenshots/gitdesk-overview-0.9.0.gif" width="860" alt="GitDesk UI tour">
</p>

<table>
  <tr>
    <td align="center" width="50%"><img src="https://gcore.jsdelivr.net/gh/styisme/GitDesk@20367f6/docs/screenshots/01-welcome.png" width="420" alt="Welcome"><br><b>Welcome</b><br>Open, clone, or initialize a repository</td>
    <td align="center" width="50%"><img src="https://gcore.jsdelivr.net/gh/styisme/GitDesk@20367f6/docs/screenshots/02-status.png" width="420" alt="Changes"><br><b>Changes</b><br>Staged / unstaged and line-level diff</td>
  </tr>
  <tr>
    <td align="center"><img src="https://gcore.jsdelivr.net/gh/styisme/GitDesk@20367f6/docs/screenshots/03-log.png" width="420" alt="History"><br><b>History</b><br>Commit details, patches, and cherry-pick</td>
    <td align="center"><img src="https://gcore.jsdelivr.net/gh/styisme/GitDesk@20367f6/docs/screenshots/04-branch.png" width="420" alt="Branches"><br><b>Branches</b><br>Create, checkout, merge, delete</td>
  </tr>
  <tr>
    <td align="center"><img src="https://gcore.jsdelivr.net/gh/styisme/GitDesk@20367f6/docs/screenshots/05-remote.png" width="420" alt="Remotes"><br><b>Remotes</b><br>fetch / pull / push with ahead-behind</td>
    <td align="center"><img src="https://gcore.jsdelivr.net/gh/styisme/GitDesk@20367f6/docs/screenshots/06-settings.png" width="420" alt="Settings"><br><b>Settings</b><br>Identity, credentials, language, close behavior</td>
  </tr>
  <tr>
    <td align="center"><img src="https://gcore.jsdelivr.net/gh/styisme/GitDesk@20367f6/docs/screenshots/20-github.png" width="420" alt="GitHub tools"><br><b>GitHub tools</b><br>PRs / tags / releases / Actions artifacts / repository settings</td>
    <td align="center"><img src="https://gcore.jsdelivr.net/gh/styisme/GitDesk@20367f6/docs/screenshots/21-create-github.png" width="420" alt="New GitHub repository"><br><b>New GitHub repository</b><br>Create a public or private repository under the account or an organization</td>
  </tr>
  <tr>
    <td align="center"><img src="https://gcore.jsdelivr.net/gh/styisme/GitDesk@20367f6/docs/screenshots/22-github-settings.png" width="420" alt="Repository advanced settings"><br><b>Repository settings</b><br>Topics, default branch, collaborators, branch protection</td>
    <td align="center"><img src="https://gcore.jsdelivr.net/gh/styisme/GitDesk@20367f6/docs/screenshots/25-github-actions.png" width="420" alt="Actions runs"><br><b>Actions runs</b><br>Runs, rerun, logs, and manual dispatch</td>
  </tr>
  <tr>
    <td align="center"><img src="https://gcore.jsdelivr.net/gh/styisme/GitDesk@20367f6/docs/screenshots/07-repos.png" width="420" alt="Repositories"><br><b>Repositories</b><br>Add, scan, and batch update</td>
    <td align="center"><img src="https://gcore.jsdelivr.net/gh/styisme/GitDesk@20367f6/docs/screenshots/08-git-setup.png" width="420" alt="Git setup"><br><b>Git setup</b><br>First-run detection and automatic install</td>
  </tr>
  <tr>
    <td align="center"><img src="https://gcore.jsdelivr.net/gh/styisme/GitDesk@20367f6/docs/screenshots/09-close-choice.png" width="420" alt="Close prompt"><br><b>Close prompt</b><br>Background or exit, with a remember option</td>
    <td></td>
  </tr>
</table>

If images still look broken, press `Ctrl+F5`. Opening a `blob/.../xxx.png` file page still uses GitHub's raw host and may stay broken; use the CDN URL above.

## Install

Requirements: Windows 10 (1809 or later recommended) or Windows 11, x64. The installer is self-contained; SSH URLs still require system Git.

1. Download `GitDesk-<version>-x64-setup.exe` (currently `0.9.2`) from [Releases](https://github.com/styisme/GitDesk/releases/latest).
2. Run it. The default is a per-user install under `%LOCALAPPDATA%\Programs\GitDesk` without UAC; the wizard also offers an all-users install.
3. On first launch, GitDesk checks for system Git. Use “Install Git automatically” (winget first, then the official installer), or install Git for Windows yourself and restart.
4. A Start menu shortcut is always created; desktop and taskbar shortcuts are optional. Windows 11 does not allow an installer to pin silently. If GitDesk is missing from the taskbar, right-click it in the Start menu and choose “Pin to taskbar”.

> The installer is not code-signed yet, so SmartScreen may warn about an unknown publisher. Download only from this repository's Releases; after confirming the source, choose “More info → Run anyway”.

Settings live in `%APPDATA%\GitDesk\settings.json`. Uninstalling does not delete it, so author identity and the repository list survive a reinstall. Delete the folder manually for a full cleanup. See [docs/FAQ.md](docs/FAQ.md) for install, SmartScreen, taskbar, Git detection, and authentication questions.

### Linux (port)

The Linux build is a port of the same WPF UI (WPF-NT runtime + SDL3). Local repository work uses libgit2; SSH transport, rebase, and hunk/line staging still call system Git.

1. Requires the .NET 10 runtime and system `git`. GitHub browser sign-in also needs `libsecret` and Git Credential Manager.
2. GCM is optional: put `git-credential-manager` in `~/.local/bin`, `~/.local/share/gcm-core`, or on PATH and it is detected; otherwise enter a username and Personal Access Token directly.
3. Publish with the commands under Build, keep `run.sh` next to the executable, and start it. `run.sh` fills in `DOTNET_ROOT`, `GITDESK_GIT_EXE`, `XAUTHORITY`, and the `libSDL3.so` symlink, and writes `~/.cache/gitdesk/last-run.log`.
4. Verified on Debian 13 / i3-3110M (x86-64-v2, AVX without AVX2): UI, settings, clone/commit, and `--selftest` all pass.

Settings live in `~/.config/GitDesk/settings.json`. Linux has no DPAPI: credentials are stored Base64-encoded in a file with 600 permissions (see Security and privacy).

## Build

Requires .NET 10 SDK on Windows. Linux builds need the .NET 10 SDK and system `git`.

```powershell
dotnet build GitDesk.slnx
dotnet run --project src\GitDesk.Windows
```

Service self-test:

```powershell
dotnet run --project src\GitDesk.Windows -- --selftest "C:\path\to\repo" selftest.txt
```

The last line of the self-test output should be `RESULT: PASS`.

Linux port:

```bash
dotnet publish src/GitDesk.Linux/GitDesk.Linux.csproj -c Release -r linux-x64 --self-contained false -o out
cp src/GitDesk.Linux/run.sh out/ && chmod +x out/run.sh
./out/run.sh --selftest /tmp/some-repo /tmp/selftest.txt
```

Self-contained publish is not available on Linux yet (the WPF-NT win32compat hook cannot find a dotnet host), so the target machine needs the .NET 10 runtime. `run.sh` adds `DOTNET_ROOT`, `GITDESK_GIT_EXE`, `XAUTHORITY`, and a `libSDL3.so` symlink, and logs to `~/.cache/gitdesk/last-run.log`. On Linux, settings are stored in `~/.config/GitDesk/settings.json`.

## Installer

Install Inno Setup 6 once, then build the self-contained installer:

```powershell
winget install --id JRSoftware.InnoSetup -e
pwsh -ExecutionPolicy Bypass -File installer\build.ps1
```

Output: `dist\GitDesk-<version>-x64-setup.exe`, about 45 MB, no .NET required on the target machine. Use `-SkipPublish` to rebuild only the installer after a previous publish. `-Version 0.9.2` overrides the version explicitly (CI passes the CHANGELOG version).

The wizard uses dark GitDesk artwork and a dynamic light/dark style. It defaults to a per-user install under `%LOCALAPPDATA%\Programs\GitDesk` without UAC; the wizard also offers an all-users install. A Start menu shortcut is always created; desktop and taskbar shortcuts are optional. Windows 11 does not allow an installer to pin to the taskbar silently: if GitDesk does not appear there, right-click GitDesk in the Start menu and choose “Pin to taskbar”; the finished page shows this hint. Uninstalling keeps `%APPDATA%\GitDesk\settings.json`. The installer is not code-signed yet, so SmartScreen may warn about an unknown publisher.

## Cloud builds

- `windows-build.yml`: normal push / PR, compiles Release, runs the service self-test, builds the installer, and uploads an artifact
- `linux-build.yml`: normal push / PR, publishes `linux-x64` on ubuntu-latest, runs the same `run.sh --selftest` under Xvfb, and uploads `GitDesk-<version>-linux-x64.tar.gz` as an artifact
- `windows-release.yml`: triggered by `CHANGELOG.md` changes or manually; reads the version at the top of CHANGELOG, builds the installer, creates a tag if missing, and publishes a GitHub Release; the follow-up `linux-package` job attaches the Linux tarball to the same release

## Security and privacy

- **No telemetry**: there is no usage analytics or crash reporting; only a manual "Check for updates" calls the GitHub Releases API and sends no local repository data.
- **Encrypted credentials**: on Windows, HTTPS tokens and SSH passphrases are encrypted with DPAPI inside `%APPDATA%\GitDesk\settings.json`; only the current Windows user can decrypt them. Linux has no DPAPI: credentials are stored Base64-encoded in a 600-permission file, which is effectively plaintext. SSH key paths, repository lists, and other metadata remain plaintext on both platforms. Do not commit or share this file; use a low-scope token on shared machines.
- **Network scope**: only Git remote operations, GitHub sign-in through GCM, GitHub collaboration and repository management, automatic Git installation, and manual update checks.
- **Unsigned installer**: SmartScreen may warn about an unknown publisher. Download only from GitHub Releases.
- **Private vulnerability reports**: do not open a public issue; use the GitHub Security Advisories channel in [SECURITY.md](SECURITY.md).

## Known limitations

1. **SSH**: LibGit2Sharp 0.32 has no SSH key credential; `git@` / `ssh://` URLs use system Git with `GIT_SSH_COMMAND` and `GIT_TERMINAL_PROMPT=0`. HTTPS uses libgit2.
2. **Conflicts**: the Changes page lists conflicted files and opens a side-by-side view where you take ours or theirs for the whole file and auto-stage it; you can also stage all, continue, or abort merge / cherry-pick / revert / rebase. It is not a line-level merge editor, so complex conflicts still need an external tool.
3. **Rebase**: libgit2 has no matching API, so Branches → "Rebase onto selection" shells out to system `git rebase`; conflicts stop on the Changes page and resume with Continue.
4. **Large repositories**: History loads 300 commits by default with a Load more button; search filters only the loaded commits, not the whole repository.
5. **Tags**: a dedicated tag dialog can create lightweight/annotated tags, delete local tags, and push a selected tag to the remote.
6. **Hunk / line staging**: select an unstaged file on Changes → "Stage lines"; check lines or stage a whole hunk into the index while the working tree stays unchanged. It requires system Git and does not support unstaging a single hunk or line.
7. **Pull strategy**: merge / rebase / ff-only in Settings; rebase and SSH remotes use system Git.
8. **Update check**: only checks the latest GitHub Release; the installer is unsigned, so SmartScreen may still appear after download.
9. **Context menu**: written to the current-user registry by the installer; portable builds or older installs do not have "Open in GitDesk".
10. **No Linux installer**: release assets are still the Windows `setup.exe`; Linux runs from `run.sh` plus a published folder, with no Start menu, context menu, or automatic Git install (`apt install git` instead).
11. **Linux credentials rely on file permissions**: no DPAPI or keyring integration; credentials sit Base64-encoded in `~/.config/GitDesk/settings.json` with 600 permissions.
12. **Linux update check**: the release asset it reads is the Windows installer; replace the Linux package manually.

## FAQ

- **SmartScreen says unknown publisher**: the installer is unsigned; after confirming it came from Releases, choose “More info → Run anyway”.
- **No taskbar icon**: Windows 11 does not allow silent pinning; right-click GitDesk in the Start menu → Pin to taskbar.
- **Screenshots do not render**: the README uses jsDelivr CDN; press `Ctrl+F5`. File pages may still depend on the raw host.
- **Pull / merge conflicts**: the Changes page shows conflicted files; resolve, stage, and continue. Complex conflicts still need an external merge tool.
- **Linux**: source is in `src/GitDesk.Linux`; publish, keep `run.sh` beside the executable, and run it (see Linux (port)).

Full answers: [docs/FAQ.md](docs/FAQ.md).

## Documentation

- [docs/USER_GUIDE_en.md](docs/USER_GUIDE_en.md) / [docs/USER_GUIDE_zh.md](docs/USER_GUIDE_zh.md)
- [CONTRIBUTING_EN.md](CONTRIBUTING_EN.md) / [CONTRIBUTING.md](CONTRIBUTING.md)
- [docs/FAQ.md](docs/FAQ.md)
- [docs/ROADMAP.md](docs/ROADMAP.md)
- [docs/AI_DISCLOSURE.md](docs/AI_DISCLOSURE.md)
- [docs/AI-DEVELOPMENT-GUIDELINES.md](docs/AI-DEVELOPMENT-GUIDELINES.md)
- [docs/DEVELOPMENT_CONSTRAINTS.md](docs/DEVELOPMENT_CONSTRAINTS.md)
- [SECURITY.md](SECURITY.md)
- [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)

## License

GitDesk itself is MIT licensed; see [LICENSE](LICENSE). Bundled third-party components such as libgit2, llhttp, and Inno Setup keep their own licenses; see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
