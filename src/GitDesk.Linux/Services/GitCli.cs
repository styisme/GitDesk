using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace GitDesk.Windows.Services;

/// <summary>
/// SSH 传输的退化路径：libgit2 0.32 的托管层只暴露用户名/密码凭据，
/// 没有 SSH 私钥凭据，所以 git@ / ssh:// 地址改为调用系统 git 命令行完成。
/// HTTPS 走原生 LibGit2Sharp，不经过这里。
/// </summary>
internal static class GitCli
{
    private static readonly Regex ScpLike = new(@"^[\w.\-]+@[\w.\-]+:", RegexOptions.Compiled);

    public static bool LooksSsh(string url) =>
        url.StartsWith("ssh://", StringComparison.OrdinalIgnoreCase) || ScpLike.IsMatch(url);

    public static string Clone(string url, string targetDir, Action<string>? onLine)
        => Run(Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(targetDir)) ?? Environment.CurrentDirectory,
            new[] { "clone", url, Path.GetFileName(Path.TrimEndingDirectorySeparator(targetDir)) }, onLine);

    public static string Run(string? workDir, string[] args, Action<string>? onLine = null, int timeoutSeconds = 600)
    {
        if (!GitEnvironment.IsAvailable)
            throw new GitException(Loc.T("Git_SystemGitMissing"));

        var command = args[0];
        // 手动代理用 git -c 参数覆盖仓库/全局配置；禁用代理时显式清空，避免继承环境代理
        var effectiveArgs = ProxyService.PrependGitArgs(args);
        var psi = new ProcessStartInfo(GitEnvironment.Executable)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        if (!string.IsNullOrWhiteSpace(workDir) && Directory.Exists(workDir))
            psi.WorkingDirectory = workDir;
        foreach (var a in effectiveArgs) psi.ArgumentList.Add(a);

        // 禁止交互式密码提示，避免后台线程挂死
        psi.Environment["GIT_TERMINAL_PROMPT"] = "0";
        // --continue 可能要求编辑提交信息；用 true 接受默认信息，避免弹出控制台编辑器
        psi.Environment["GIT_EDITOR"] = "true";
        psi.Environment["GIT_SEQUENCE_EDITOR"] = "true";
        // 代理环境变量供 HTTPS 远程与 GCM 使用；SSH 远程不受 HTTP 代理影响
        ProxyService.ApplyEnvironment(psi);

        // 系统 git 不读 GitDesk 的 settings.json，继续 merge/cherry-pick 时需要显式注入提交身份
        var (authorName, authorEmail) = AppSettings.Current.EffectiveSignature();
        psi.Environment["GIT_AUTHOR_NAME"] = authorName;
        psi.Environment["GIT_AUTHOR_EMAIL"] = authorEmail;
        psi.Environment["GIT_COMMITTER_NAME"] = authorName;
        psi.Environment["GIT_COMMITTER_EMAIL"] = authorEmail;

        var s = AppSettings.Current;
        if (!string.IsNullOrWhiteSpace(s.SshPrivateKeyPath))
            psi.Environment["GIT_SSH_COMMAND"] =
                $"ssh -i \"{s.SshPrivateKeyPath}\" -o IdentitiesOnly=yes -o StrictHostKeyChecking=accept-new";

        var output = new StringBuilder();
        using var p = new Process { StartInfo = psi };
        void Collect(object _, DataReceivedEventArgs e)
        {
            if (e.Data is null) return;
            lock (output) output.AppendLine(e.Data);
            onLine?.Invoke(e.Data);
        }

        p.OutputDataReceived += Collect;
        p.ErrorDataReceived += Collect;
        p.Start();
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();

        if (!p.WaitForExit(timeoutSeconds * 1000))
        {
            try { p.Kill(true); } catch { }
            throw new GitException(Loc.F("Git_Timeout", command, timeoutSeconds));
        }
        p.WaitForExit(); // 等待异步输出读完

        var text = output.ToString().Trim();
        if (p.ExitCode != 0)
            throw new GitException(Loc.F("Git_CommandFailed", command, LastLines(text, 4)));

        return LastLines(text, 2);
    }

    private static string LastLines(string text, int count)
        => string.Join(" / ", text.Split('\n').Select(l => l.TrimEnd()).Where(l => l.Length > 0).TakeLast(count));
}
