using System.Diagnostics;

namespace GitDesk.Windows.Services;

/// <summary>
/// 借用系统里的 Git Credential Manager 完成 GitHub 授权登录：
/// 1) 调起浏览器授权页（OAuth）；2) 从 Windows 凭据管理器读回 token。
/// 这样用户不用手工复制 Personal Access Token，凭据也统一由 GCM 管理。
/// </summary>
public static class GitHubLogin
{
    private const string Host = "github.com";

    /// <summary>执行登录并返回 (用户名, token)。必须在后台线程调用（会等待用户在浏览器里完成授权）。</summary>
    public static (string User, string Token) SignIn()
    {
        if (!GitEnvironment.IsAvailable)
            throw new GitException("没有安装 Git。GitHub 一键登录依赖 Git for Windows，请先在“设置”里安装 Git。");

        if (!HasCredentialManager())
            throw new GitException("没有找到 Git Credential Manager。请安装 Git for Windows 并勾选 Git Credential Manager。");

        // --browser 让 GCM 打开 GitHub 授权页；--force 允许切换账号
        var git = GitEnvironment.Executable;
        var (code, output) = Run(git, new[] { "credential-manager", "github", "login", "--browser", "--force" }, null, 240);
        if (code != 0)
            throw new GitException("GitHub 登录没有完成" + (string.IsNullOrWhiteSpace(output) ? "。" : "：" + Tail(output)));

        // 登录成功后凭据已写入 Windows 凭据管理器，用 git credential fill 读回来
        var stdin = $"protocol=https\nhost={Host}\n\n";
        var (fillCode, fillOut) = Run(git, new[] { "credential", "fill" }, stdin, 60);
        var user = Extract(fillOut, "username");
        var token = Extract(fillOut, "password");
        if (fillCode != 0 || string.IsNullOrEmpty(user) || string.IsNullOrEmpty(token))
            throw new GitException("授权完成，但没能读回 GitHub 凭据。可以改用 Personal Access Token 手工填写。");

        return (user, token);
    }

    private static bool HasCredentialManager()
    {
        if (GitEnvironment.CredentialManagerPath() is not null) return true;
        try
        {
            var (code, _) = Run(GitEnvironment.Executable, new[] { "credential-manager", "--version" }, null, 20);
            return code == 0;
        }
        catch
        {
            return false;
        }
    }

    private static string Extract(string text, string key)
    {
        foreach (var line in text.Replace("\r\n", "\n").Split('\n'))
            if (line.StartsWith(key + "=", StringComparison.OrdinalIgnoreCase))
                return line[(key.Length + 1)..].Trim();
        return string.Empty;
    }

    private static string Tail(string text)
    {
        var lines = text.Replace("\r\n", "\n").Trim().Split('\n');
        return lines.Length == 0 ? "" : lines[^1].Trim();
    }

    private static (int Code, string Output) Run(string exe, string[] args, string? stdin, int timeoutSeconds)
    {
        var psi = new ProcessStartInfo(exe)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = stdin is not null,
            StandardOutputEncoding = System.Text.Encoding.UTF8,
            StandardErrorEncoding = System.Text.Encoding.UTF8,
        };
        foreach (var a in args) psi.ArgumentList.Add(a);

        using var p = Process.Start(psi) ?? throw new GitException($"无法启动 {exe}");
        var stdout = new System.Text.StringBuilder();
        var stderr = new System.Text.StringBuilder();
        p.OutputDataReceived += (_, e) => { if (e.Data is not null) stdout.AppendLine(e.Data); };
        p.ErrorDataReceived += (_, e) => { if (e.Data is not null) stderr.AppendLine(e.Data); };
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();

        if (stdin is not null)
        {
            p.StandardInput.Write(stdin);
            p.StandardInput.Close();
        }

        if (!p.WaitForExit(timeoutSeconds * 1000))
        {
            try { p.Kill(true); } catch { }
            throw new GitException("等待 GitHub 授权超时，请重试。");
        }
        p.WaitForExit(); // 让异步输出读完

        return (p.ExitCode, (stdout.ToString() + "\n" + stderr.ToString()).Trim());
    }
}
