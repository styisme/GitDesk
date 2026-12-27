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
            throw new GitException(Loc.T("GitHub_NoGit"));

        if (!HasCredentialManager())
            throw new GitException(Loc.T("GitHub_NoGcm"));

        // --browser 让 GCM 打开 GitHub 授权页；--force 允许切换账号
        var git = GitEnvironment.Executable;
        var loginArgs = new[] { "credential-manager", "github", "login", "--browser", "--force" };
        var (code, output) = Run(git, loginArgs, null, 240);

        // 失败时用 GCM 的文件凭据库（plaintext，0600）重试一次：
        // Linux 上没有 gnome-keyring 的 login 集合时，secret-service 存 token 会直接抛错，
        // GCM 只往 stderr 抛一句“Response status code does not indicate success: 406”，
        // 用户完全看不出是凭据库的问题。
        Dictionary<string, string>? extraEnv = null;
        if (code != 0)
        {
            extraEnv = new Dictionary<string, string> { ["GCM_CREDENTIAL_STORE"] = "plaintext" };
            var (retryCode, retryOutput) = Run(git, loginArgs, null, 240, extraEnv);
            if (retryCode != 0)
            {
                var detail = string.IsNullOrWhiteSpace(retryOutput) ? output : retryOutput;
                throw new GitException(Loc.F("GitHub_LoginIncomplete", string.IsNullOrWhiteSpace(detail) ? "" : Tail(detail)));
            }
        }

        // 登录成功后凭据已写入凭据库，用 git credential fill 读回来
        // 走了降级重试时，fill 也必须用同一个凭据库，否则会去 secret-service 里找不到
        var stdin = $"protocol=https\nhost={Host}\n\n";
        var (fillCode, fillOut) = Run(git, new[] { "credential", "fill" }, stdin, 60, extraEnv);
        var user = Extract(fillOut, "username");
        var token = Extract(fillOut, "password");
        if (fillCode != 0 || string.IsNullOrEmpty(user) || string.IsNullOrEmpty(token))
            throw new GitException(Loc.T("GitHub_CredentialMissing"));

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

    private static (int Code, string Output) Run(string exe, string[] args, string? stdin, int timeoutSeconds, IDictionary<string, string>? extraEnv = null)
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
        // GCM 自己发 OAuth/API 请求，需要与应用内代理保持一致
        ProxyService.ApplyEnvironment(psi);
        if (extraEnv is not null)
            foreach (var (k, v) in extraEnv) psi.Environment[k] = v;

        using var p = Process.Start(psi) ?? throw new GitException(Loc.F("GitHub_CannotStart", exe));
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
            throw new GitException(Loc.T("GitHub_Timeout"));
        }
        p.WaitForExit(); // 让异步输出读完

        return (p.ExitCode, (stdout.ToString() + "\n" + stderr.ToString()).Trim());
    }
}
