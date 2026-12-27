# Contributing

Thanks for helping improve GitDesk. This is a native Git client built with C# / WPF: `src/GitDesk.Windows` is the Windows installer build and `src/GitDesk.Linux` is the Linux port of the same UI on the WPF-NT runtime; the installer is built with Inno Setup 6.

## Environment

- Windows 10 or later
- .NET 10 SDK
- Git for Windows (needed for development and for SSH remotes at runtime)
- Inno Setup 6 (only for building the installer)
- Linux port: an x64 distribution, the .NET 10 SDK, and system `git`; GCM is optional for GitHub sign-in

```powershell
dotnet --version
git --version
```

## Build and test

```powershell
dotnet build GitDesk.slnx
dotnet run --project src\GitDesk.Windows -- --selftest "C:\path\to\some\repo" selftest.txt
```

The self-test creates its own temporary repository, exercises the full service flow, then reads history from the repository you pass in. The last line must be `RESULT: PASS`.

For UI changes, use the offscreen snapshot mode instead of desktop screenshots:

```powershell
$out = "$env:TEMP\gitdesk-snapshots"
Remove-Item $out -Recurse -Force -ErrorAction SilentlyContinue
.\src\GitDesk.Windows\bin\Debug\net10.0-windows\GitDesk.Windows.exe --snapshot $out .
```

Use `GITDESK_NO_GIT=1` to check the Git setup guidance page without Git installed.

Linux port:

```bash
dotnet publish src/GitDesk.Linux/GitDesk.Linux.csproj -c Release -r linux-x64 --self-contained false -o out
cp src/GitDesk.Linux/run.sh out/ && chmod +x out/run.sh
./out/run.sh --selftest /tmp/some-repo /tmp/selftest.txt
```

Self-contained publish fails on Linux (the WPF-NT win32compat hook cannot find a dotnet host), so the output needs the .NET 10 runtime on the target machine. Without a desktop, use `Xvfb :99 -screen 0 1920x1080x24` with `--snapshot` to check the UI.

## Code conventions

- Git operations live in `GitService`; views must not call LibGit2Sharp directly
- Expected failures throw `GitException` and are shown by the shared UI helper
- All user-facing strings go through `Loc.T` / `Loc.F` or XAML `DynamicResource`; do not add hard-coded Chinese or English
- Every new resource key must exist in both `Localization/Strings.zh-CN.xaml` and `Strings.en-US.xaml`
- Run long Git operations on the thread pool and show the busy state; never block the message loop
- Follow the existing Win11 settings look: `#F3F3F3` background, white cards, `#E5E5E5` borders, `#0F6CBD` accent

## Commits and pull requests

- Use Conventional Commits: `feat:`, `fix:`, `docs:`, `build:`, `refactor:`, `chore:`
- Keep one concern per PR; attach a screenshot or `--snapshot` output for UI changes
- Bug fixes bump PATCH, new features bump MINOR, breaking changes bump MAJOR
- Update the matching version at the top of `CHANGELOG.md` for user-visible changes; the installer version is driven by CHANGELOG

## Installer

```powershell
pwsh -ExecutionPolicy Bypass -File installer\build.ps1
```

The installer is self-contained `win-x64` and does not require .NET on the target machine. The script reads the version from `GitDesk.Windows.csproj` or accepts an explicit `-Version`. Linux has no installer: distribute `run.sh` plus the publish output.

## AI involvement

AI-assisted development is welcome, but the contributor is responsible: understand the change, run the tests, and make sure no token, private key, or local path is committed. See [docs/AI_DISCLOSURE.md](docs/AI_DISCLOSURE.md) for scope and [docs/AI-DEVELOPMENT-GUIDELINES.md](docs/AI-DEVELOPMENT-GUIDELINES.md) for generation, review, and verification rules (Chinese).
