using System.Diagnostics;
using System.IO;

namespace GitDesk.Windows.Services;

/// <summary>
/// 探测系统里的 Git 命令行。
/// 应用本身靠 LibGit2Sharp 完成本地与 HTTPS 操作，只有 SSH 传输和
/// Git Credential Manager（GitHub 一键登录）需要真正的 git.exe。
/// </summary>
public sealed class GitInfo
{
    public bool Available { get; init; }
    public string? Path { get; init; }
    public string? Version { get; init; }
    public string? Reason { get; init; }

    public string Display => Available
        ? $"Git {Version}{(string.IsNullOrWhiteSpace(Path) ? "" : " · " + Path)}"
        : Reason ?? Loc.T("GitEnv_NotFound");
}

public static class GitEnvironment
{
    private static GitInfo? _cached;

    public static GitInfo Info => _cached ??= Detect();

    public static bool IsAvailable => Info.Available;

    /// <summary>给 GitCli 用的可执行文件：优先绝对路径，找不到时才退回 PATH 里的 git。</summary>
    public static string Executable => Info.Path ?? "git";

    public static void Invalidate() => _cached = null;

    /// <summary>重新探测，并保证新装的 Git 立刻能被子进程找到（当前进程的 PATH 不会自动更新）。</summary>
    public static GitInfo RefreshAndPatchPath()
    {
        Invalidate();
        var info = Info;
        if (info.Available && !string.IsNullOrWhiteSpace(info.Path))
        {
            var dir = Path.GetDirectoryName(info.Path);
            if (!string.IsNullOrEmpty(dir))
            {
                var path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
                var parts = path.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (!parts.Any(p => string.Equals(p.Trim('"'), dir, StringComparison.OrdinalIgnoreCase)))
                    Environment.SetEnvironmentVariable("PATH", dir + ";" + path, EnvironmentVariableTarget.Process);
            }
        }
        return info;
    }

    private static GitInfo Detect()
    {
        // 仅供界面预览/截图：模拟“系统里没有 Git”，不影响真实安装。
        // 用法：set GITDESK_NO_GIT=1 后启动应用。
        if (Environment.GetEnvironmentVariable("GITDESK_NO_GIT") == "1")
            return new GitInfo { Available = false, Reason = Loc.T("GitEnv_NotFound") };

        var exe = FindExecutable();
        if (exe is null)
            return new GitInfo { Available = false, Reason = Loc.T("GitEnv_NoCommand") };

        var version = ReadVersion(exe);
        return new GitInfo { Available = true, Path = exe, Version = version ?? Loc.T("GitEnv_UnknownVersion") };
    }

    private static string? FindExecutable()
    {
        var explicitPath = Environment.GetEnvironmentVariable("GITDESK_GIT_EXE");
        if (!string.IsNullOrWhiteSpace(explicitPath) && File.Exists(explicitPath))
            return explicitPath;

        foreach (var dir in CandidateDirs())
        {
            var candidate = Path.Combine(dir, "git.exe");
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }

    private static IEnumerable<string> CandidateDirs()
    {
        // 1) 当前 PATH
        var path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var raw in path.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var dir = raw.Trim().Trim('"');
            if (dir.Length > 0) yield return dir;
        }

        // 2) Git for Windows 默认安装位置（新装完 PATH 还没刷新时也能找到）
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        yield return Path.Combine(programFiles, "Git", "cmd");
        yield return Path.Combine(programFiles, "Git", "bin");
        yield return Path.Combine(programFilesX86, "Git", "cmd");
        yield return Path.Combine(localAppData, "Programs", "Git", "cmd");
    }

    private static string? ReadVersion(string exe)
    {
        try
        {
            var psi = new ProcessStartInfo(exe)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = System.Text.Encoding.UTF8,
                StandardErrorEncoding = System.Text.Encoding.UTF8
            };
            psi.ArgumentList.Add("--version");

            using var p = Process.Start(psi);
            if (p is null) return null;
            var text = p.StandardOutput.ReadToEnd().Trim();
            if (!p.WaitForExit(8000))
            {
                try { p.Kill(true); } catch { }
                return null;
            }
            // 形如 "git version 2.56.1.windows.1"
            var idx = text.IndexOf("git version", StringComparison.OrdinalIgnoreCase);
            var version = idx >= 0 ? text[(idx + "git version".Length)..].Trim() : text;
            return string.IsNullOrWhiteSpace(version) ? null : version;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Git for Windows 自带的 GCM 位置（不依赖 PATH）。</summary>
    public static string? CredentialManagerPath()
    {
        var info = Info;
        if (!info.Available || string.IsNullOrWhiteSpace(info.Path)) return null;

        var gitCmdDir = Path.GetDirectoryName(info.Path)!;
        var gitRoot = Path.GetDirectoryName(gitCmdDir) ?? gitCmdDir;

        var candidates = new[]
        {
            Path.Combine(gitCmdDir, "git-credential-manager.exe"),
            Path.Combine(gitRoot, "ucrt64", "bin", "git-credential-manager.exe"),
            Path.Combine(gitRoot, "mingw64", "bin", "git-credential-manager.exe"),
            Path.Combine(gitRoot, "mingw64", "libexec", "git-core", "git-credential-manager.exe")
        };
        foreach (var c in candidates)
            if (File.Exists(c)) return c;

        // 最后按 PATH 找
        foreach (var dir in CandidateDirs())
        {
            var c = Path.Combine(dir, "git-credential-manager.exe");
            if (File.Exists(c)) return c;
        }
        return null;
    }
}