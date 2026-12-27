# GitDesk User Guide

GitDesk is a native Git client (a Windows installer build plus a Linux port) for everyday local repository work, commits, history browsing, and remote collaboration. The UI is a light Fluent design and supports Simplified Chinese and English.

## Installation

Use the installer from the Releases page:

1. Download `GitDesk-<version>-x64-setup.exe`
2. Run it and choose the installer language and install scope
3. By default it installs per-user to `%LOCALAPPDATA%\Programs\GitDesk`, without UAC
4. The wizard always creates a Start menu shortcut; desktop and taskbar shortcuts are optional (Windows 11 may still need a manual pin)
5. Launch from the Start menu or desktop; once GitDesk appears on the taskbar, you can launch it there too

The installer is self-contained `win-x64`; .NET is not required on the target machine. Windows 11 does not allow an installer to pin to the taskbar silently; if GitDesk does not appear there, right-click GitDesk in the Start menu and choose "Pin to taskbar". Uninstalling keeps `%APPDATA%\GitDesk\settings.json`, so your commit identity, credentials, and repository list survive a reinstall.

### Linux (port)

The Linux build is not an installer but a publish output plus `run.sh`:

1. Install the .NET 10 runtime and system `git`
2. Unpack the package (or publish it yourself as described in the README) and make sure `run.sh` sits next to `GitDesk.Windows`
3. Start it with `./run.sh`; the log is `~/.cache/gitdesk/last-run.log`
4. GitHub browser sign-in needs Git Credential Manager; otherwise enter a username and token in Settings
5. Settings live in `~/.config/GitDesk/settings.json`

## First launch

- GitDesk checks for system Git. If missing, it offers to install Git for Windows; the automatic path tries winget first, then the official installer (automatic install only exists on Windows; on Linux run `apt install git`, and Git-dependent entries stay hidden while Git is missing)
- Choosing "Not now" hides SSH and GitHub sign-in entry points; local repositories and HTTPS remotes still work
- The welcome page offers Recent repositories, Open, Clone, and Initialize

## Close and background mode

The first time you click the window X, GitDesk asks:

- **Keep in background**: hides the window to the system tray while GitDesk keeps running, preserving the current repository and sign-in state. Double-click the tray icon, or choose "Show GitDesk" from its menu, to restore it
- **Exit GitDesk**: ends the process; the next launch starts fresh

Check "Remember my choice" to apply the same behavior next time. To change it later, set "When closing the window" in Settings to Ask every time, Minimize to background, or Exit immediately.

If GitDesk is already in the background, launching it again from the Start menu restores the existing window instead of starting a second tray icon. "Exit GitDesk" in the tray menu skips the prompt.

## Open, clone, initialize

### Open a local repository

Click "Open local repository" and select a directory containing `.git`. GitDesk opens it and refreshes Changes, History, Branches, and Remotes.

### Clone

1. Click "Clone remote repository"
2. Enter the HTTPS or SSH URL and a target directory
3. For private repositories, configure username / token in Settings, or use "Sign in with GitHub..."
4. Clone progress is shown; the repository opens when finished

### Bulk clone a user's repositories

1. On the welcome page or in the clone dialog, click "Clone all repositories of a user"
2. Enter a GitHub username (or paste `github.com/user` / a profile URL), then click "Load repositories"
3. Public repositories are listed by default; uncheck "Include forks" / "Include archived" to filter. For your own private repositories, configure a GitHub token in Settings and check "Use token from settings"
4. Choose a target root; each repository is cloned to `<root>\<repository name>`
5. Select repositories and click "Start cloning"; the progress bar shows overall progress. Existing Git repositories at the target are skipped, never overwritten

### Initialize

Click "Initialize repository", choose an empty directory, and GitDesk runs `git init`.

## Changes and commits

The Changes page has staged and unstaged columns:

- Double-click a file to stage or unstage it
- Selecting a file shows a line-level diff on the right; the "Side-by-side / Image" buttons switch views, ignore whitespace, and preview image diffs
- When conflicts exist, the banner opens a side-by-side window to take ours or theirs for each whole file and auto-stage it; you can also stage all, continue, or abort
- "Discard changes" reverts that file in the working tree after confirmation
- Enter a commit message at the bottom and click Commit; Commit and push also pushes the current branch

Commit name and email are configured under Settings → Commit identity. If empty, Git's global configuration is used.

## History

- The left column lists the latest 300 commits
- The right pane shows details, author, time, parents, and changed files
- Click a changed file to view its diff against the parent; File history lists only commits that touched that path
- Use Cherry-pick to apply a commit to the current branch; resolve conflicts on the Changes page, then commit

## Branches

- Local branches show the current branch and upstream
- Double-click a local branch to check it out; double-click a remote branch to create a local tracking branch
- New branch, delete, merge, rebase, and rename are available in the toolbar
- Prune remotes runs `fetch --all --prune` to drop remote-tracking branches deleted on the server
- The current branch cannot be deleted. Switching with uncommitted changes may be rejected by Git; commit or stash first

## Remotes

- The header shows ahead / behind counts against the upstream
- Add and remove remotes
- Fetch updates remote refs; Pull merges into the current branch; Push sends the current branch upstream
- HTTPS uses libgit2; `git@` and `ssh://` URLs use system Git with the SSH key path and passphrase from Settings
- Private repositories can use username + Personal Access Token, or GitHub browser sign-in from Settings

## Multi-repository management

The Repositories window can:

- Add a repository or scan a directory for Git repositories
- Select multiple repositories and batch update them (fetch + pull each)
- "Remove from list" only removes the GitDesk record; it does not touch the directory
- "Delete local repository" deletes the whole directory and requires a second confirmation

## GitHub tools

With a token or GitHub sign-in configured, the GitHub entry points let you:

- Create public or private repositories under your account or an organization, optionally clone and open them; edit description, homepage, topics, default branch, visibility and archive state
- Manage pull requests and issues: state filters, details, merge (merge / squash / rebase), close / reopen, comments, labels, reviewers
- Edit, publish and delete releases, upload and delete assets, delete remote tags
- View workflow runs, rerun, cancel, download logs, dispatch workflows
- Browse account repositories and Fork / Star / Watch

## Settings

- **Language**: Automatic (follow system) / Simplified Chinese / English; applies immediately after saving
- **When closing the window**: Ask every time / Minimize to background / Exit immediately
- **Commit identity**: name and email
- **HTTPS credentials**: username and password / Personal Access Token
- **GitHub account**: opens the system Git Credential Manager browser flow and fills username and token
- **SSH private key**: key path, optional public key path, and passphrase
- **Git status**: detected Git version and path; the setup wizard can be reopened if Git is missing

Configuration lives in `%APPDATA%\GitDesk\settings.json` on Windows and `~/.config/GitDesk/settings.json` on Linux. On Windows, HTTPS tokens and SSH passphrases are protected with DPAPI (CurrentUser). Linux has no DPAPI: credentials are stored Base64-encoded in a 600-permission file, which is effectively plaintext. SSH key paths and other metadata remain plaintext on both platforms. Use GitDesk on a personal machine and protect the file.

## Troubleshooting

**SSH failures?** Make sure Git for Windows is installed, the key path is correct, and the key is readable. GitDesk runs SSH through system Git and never writes the key into a repository.

**Pull / merge conflicts?** Check the conflicted files on the Changes page; simple cases can use the side-by-side window to take one side for the whole file, while complex ones need an external editor. Stage, then Continue, or Abort the operation.

**Rebase or tag management?** Both are supported. "Rebase onto selection" on the Branches page runs system `git rebase` and stops on the Changes page for conflicts; a dedicated tag dialog creates lightweight or annotated tags, deletes local tags, and pushes them.

**Literal resource keys in the UI?** A localization key is missing. Add it to both `Strings.zh-CN.xaml` and `Strings.en-US.xaml`.

## Feedback

Open an issue at [GitHub Issues](https://github.com/styisme/GitDesk/issues) with your OS (Windows version or Linux distribution), Git version, reproduction steps, and relevant logs.
