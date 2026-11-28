**English** | [简体中文](README.md)

# GitDesk

[![Windows build](https://github.com/styisme/GitDesk/actions/workflows/windows-build.yml/badge.svg)](https://github.com/styisme/GitDesk/actions/workflows/windows-build.yml)
[![Release](https://github.com/styisme/GitDesk/actions/workflows/windows-release.yml/badge.svg)](https://github.com/styisme/GitDesk/actions/workflows/windows-release.yml)
[![Version](https://img.shields.io/badge/version-0.4.0-512BD4)](CHANGELOG.md)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%2B-brightgreen)]()
[![Made with AI](https://img.shields.io/badge/made%20with-AI-FF6B6B)](docs/AI_DISCLOSURE.md)

A native Windows Git client built with **.NET 10 + WPF + LibGit2Sharp**. Light Fluent UI, covering repositories, staging and commits, history, branches, and remotes.

Git work is provided by libgit2 (LibGit2Sharp 0.32). HTTPS uses libgit2 directly; SSH URLs are handled by system Git.

## AI disclosure

This project is developed with AI assistance. AI helps draft and iterate code, UI, and documentation. Requirements, real Windows testing, installer acceptance, and release decisions are handled by the maintainer. See [docs/AI_DISCLOSURE.md](docs/AI_DISCLOSURE.md) for scope; development rules are in [docs/AI-DEVELOPMENT-GUIDELINES.md](docs/AI-DEVELOPMENT-GUIDELINES.md) (Chinese).

Current version: **0.4.0**. History: [CHANGELOG.md](CHANGELOG.md).

## Features

- Open a local repository, initialize one, or clone with progress
- Changes page with staged / unstaged columns, double-click staging, line-level diff, discard changes
- Commit and commit-and-push; configurable author name and email
- History, commit details, per-file patch against the parent, cherry-pick
- Branches: create, checkout, delete, merge; remote branches create local tracking branches
- Remotes: add / remove, fetch, pull, push, ahead / behind counts
- Multi-repository manager: add, scan, batch fetch + pull, remove from list, delete local repository
- HTTPS username / token; GitHub browser sign-in through Git Credential Manager
- First-run Git detection and automatic Git for Windows installation
- Light Win11 settings-style UI with navigation indicator animation, staggered list fade-in, and diff fade
- Simplified Chinese / English UI: follows the system language on first launch, switchable in Settings without restart
- Background mode: closing to the tray, first-close prompt for background vs exit with a remember option, and a Settings policy
- Single instance: launching again from the Start menu restores the existing tray window instead of starting a second process
- Inno Setup installer with bilingual UI, per-user or all-users install, branded wizard art, Start menu, optional desktop and taskbar shortcuts
- `--selftest` service test and `--snapshot` offscreen visual check

## Screenshots

`--snapshot` offscreen rendering (not desktop screenshots):

![Welcome](https://gcore.jsdelivr.net/gh/styisme/GitDesk@main/docs/screenshots/01-welcome.png)
![Changes](https://gcore.jsdelivr.net/gh/styisme/GitDesk@main/docs/screenshots/02-status.png)
![History](https://gcore.jsdelivr.net/gh/styisme/GitDesk@main/docs/screenshots/03-log.png)
![Settings](https://gcore.jsdelivr.net/gh/styisme/GitDesk@main/docs/screenshots/06-settings.png)
![Close prompt](https://gcore.jsdelivr.net/gh/styisme/GitDesk@main/docs/screenshots/09-close-choice.png)
![Repositories](https://gcore.jsdelivr.net/gh/styisme/GitDesk@main/docs/screenshots/07-repos.png)

## Build

Requires .NET 10 SDK on Windows.

```powershell
dotnet build GitDesk.slnx
dotnet run --project src\GitDesk.Windows
```

Service self-test:

```powershell
dotnet run --project src\GitDesk.Windows -- --selftest "C:\path\to\repo" selftest.txt
```

The last line of the self-test output should be `RESULT: PASS`.

## Installer

Install Inno Setup 6 once, then build the self-contained installer:

```powershell
winget install --id JRSoftware.InnoSetup -e
pwsh -ExecutionPolicy Bypass -File installer\build.ps1
```

Output: `dist\GitDesk-<version>-x64-setup.exe`, about 45 MB, no .NET required on the target machine. Use `-SkipPublish` to rebuild only the installer after a previous publish. `-Version 0.4.0` overrides the version explicitly (CI passes the CHANGELOG version).

The wizard uses dark GitDesk artwork and a dynamic light/dark style. It defaults to a per-user install under `%LOCALAPPDATA%\Programs\GitDesk` without UAC; the wizard also offers an all-users install. A Start menu shortcut is always created; desktop and taskbar shortcuts are optional. Windows 11 does not allow an installer to pin to the taskbar silently: if GitDesk does not appear there, right-click GitDesk in the Start menu and choose “Pin to taskbar”; the finished page shows this hint. Uninstalling keeps `%APPDATA%\GitDesk\settings.json`. The installer is not code-signed yet, so SmartScreen may warn about an unknown publisher.

## Cloud builds

- `windows-build.yml`: normal push / PR, compiles Release, runs the service self-test, builds the installer, and uploads an artifact
- `windows-release.yml`: triggered by `CHANGELOG.md` changes or manually; reads the version at the top of CHANGELOG, builds the installer, creates a tag if missing, and publishes a GitHub Release

## Known limitations

1. **SSH**: LibGit2Sharp 0.32 has no SSH key credential; `git@` / `ssh://` URLs use system Git with `GIT_SSH_COMMAND` and `GIT_TERMINAL_PROMPT=0`. HTTPS uses libgit2.
2. **Conflicts**: pull / merge / cherry-pick conflicts are reported only; resolve them on the Changes page or in an external tool, then commit.
3. **Rebase**: not implemented because libgit2 has no matching API.
4. **Large repositories**: History reads 300 commits at a time with no pagination.
5. **Tags**: shown only as refs in history; no dedicated tag manager.

## Documentation

- [docs/USER_GUIDE_en.md](docs/USER_GUIDE_en.md) / [docs/USER_GUIDE_zh.md](docs/USER_GUIDE_zh.md)
- [CONTRIBUTING_EN.md](CONTRIBUTING_EN.md) / [CONTRIBUTING.md](CONTRIBUTING.md)
- [docs/AI_DISCLOSURE.md](docs/AI_DISCLOSURE.md)
- [docs/AI-DEVELOPMENT-GUIDELINES.md](docs/AI-DEVELOPMENT-GUIDELINES.md)
- [docs/DEVELOPMENT_CONSTRAINTS.md](docs/DEVELOPMENT_CONSTRAINTS.md)

## License

MIT, see [LICENSE](LICENSE).
