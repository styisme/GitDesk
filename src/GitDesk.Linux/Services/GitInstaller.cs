using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GitDesk.Windows.Services;

public sealed class InstallResult
{
    public bool Ok { get; init; }
    public string Message { get; init; } = string.Empty;
    public string? GitVersion { get; init; }
}

/// <summary>
/// 自动安装 Git for Windows：
/// 1) 优先用 winget（系统自带，包由微软签名）；
/// 2) winget 不可用或失败时，从 git-for-windows 官方 GitHub Release 下载安装包并静默安装。
/// 两条路径都可能弹一次 UAC（安装程序需要管理员权限），除此之外不需要用户操作。
/// </summary>
public static class GitInstaller
{
    private static readonly Regex Ansi = new("\u001b\\[[0-9;?]*[ -/]*[@-~]", RegexOptions.Compiled);
    private static readonly Regex InstallerAsset = new(@"^Git-[\d.]+-64-bit\.exe$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static async Task<InstallResult> InstallAsync(Action<string> log, CancellationToken ct = default)
    {
        if (GitEnvironment.IsAvailable)
            return new InstallResult { Ok = true, Message = Loc.T("Install_Already"), GitVersion = GitEnvironment.Info.Version };

        log(Loc.T("Install_Checking"));

        // ── 方案 A：winget ──
        var winget = FindWinget();
        if (winget is not null)
        {
            log(Loc.T("Install_UsingWinget"));
            var exit = await RunAsync(winget,
                new[]
                {
                    "install", "--id", "Git.Git", "-e", "--source", "winget",
                    "--accept-package-agreements", "--accept-source-agreements",
                    "--silent", "--disable-interactivity"
                },
                log, TimeSpan.FromMinutes(20), ct);

            var afterWinget = GitEnvironment.RefreshAndPatchPath();
            if (afterWinget.Available)
                return Success(afterWinget, Loc.T("Install_WingetSuccess"));

            log(Loc.F("Install_WingetFailed", exit));
        }
        else
        {
            log(Loc.T("Install_NoWinget"));
        }

        // ── 方案 B：官方安装包 ──
        string installer;
        try
        {
            installer = await DownloadLatestInstallerAsync(log, ct);
        }
        catch (Exception ex)
        {
            return new InstallResult
            {
                Ok = false,
                Message = Loc.F("Install_DownloadFailed", ex.Message, "https://git-scm.com/download/win")
            };
        }

        log(Loc.T("Install_Starting"));
        // 放到线程池：安装器可能运行几分钟，不能阻塞界面线程
        var installExit = await Task.Run(() =>
            RunElevated(installer, "/VERYSILENT /NORESTART /NOCANCEL /SP- /CLOSEAPPLICATIONS", log), ct);
        if (installExit is null)
        {
            return new InstallResult
            {
                Ok = false,
                Message = Loc.T("Install_Cancelled")
            };
        }

        var afterInstall = GitEnvironment.RefreshAndPatchPath();
        if (afterInstall.Available)
            return Success(afterInstall, Loc.T("Install_Success"));

        return new InstallResult
        {
            Ok = false,
            Message = Loc.F("Install_NotFound", installExit)
        };
    }

    private static InstallResult Success(GitInfo info, string prefix) => new()
    {
        Ok = true,
        Message = Loc.F("Install_Result", prefix, info.Version),
        GitVersion = info.Version
    };

    private static string? FindWinget()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var candidate = Path.Combine(local, "Microsoft", "WindowsApps", "winget.exe");
        if (File.Exists(candidate)) return candidate;

        var path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var raw in path.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var dir = raw.Trim().Trim('"');
            var exe = Path.Combine(dir, "winget.exe");
            if (File.Exists(exe)) return exe;
        }
        return null;
    }

    private static async Task<string> DownloadLatestInstallerAsync(Action<string> log, CancellationToken ct)
    {
        using var http = ProxyService.CreateHttpClient(TimeSpan.FromMinutes(15));
        http.DefaultRequestHeaders.UserAgent.ParseAdd("GitDesk");

        log(Loc.T("Install_Querying"));
        var json = await http.GetStringAsync("https://api.github.com/repos/git-for-windows/git/releases/latest", ct);
        using var doc = JsonDocument.Parse(json);
        string? url = null;
        foreach (var asset in doc.RootElement.GetProperty("assets").EnumerateArray())
        {
            var name = asset.GetProperty("name").GetString() ?? string.Empty;
            if (InstallerAsset.IsMatch(name))
            {
                url = asset.GetProperty("browser_download_url").GetString();
                log(Loc.F("Install_Found", name));
                break;
            }
        }
        if (url is null) throw new InvalidOperationException(Loc.T("Install_No64"));

        var target = Path.Combine(Path.GetTempPath(), "gitdesk-git-installer.exe");
        using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        var total = response.Content.Headers.ContentLength;

        await using (var input = await response.Content.ReadAsStreamAsync(ct))
        await using (var output = File.Create(target))
        {
            var buffer = new byte[81920];
            long readTotal = 0;
            var lastReported = -1;
            int read;
            while ((read = await input.ReadAsync(buffer, ct)) > 0)
            {
                await output.WriteAsync(buffer.AsMemory(0, read), ct);
                readTotal += read;
                if (total is > 0)
                {
                    var percent = (int)(readTotal * 100 / total.Value);
                    if (percent >= lastReported + 5)
                    {
                        lastReported = percent;
                        log(Loc.F("Install_Downloading", percent));
                    }
                }
            }
        }

        log(Loc.T("Install_Downloaded"));
        return target;
    }

    private static int? RunElevated(string exe, string arguments, Action<string> log)
    {
        try
        {
            var psi = new ProcessStartInfo(exe)
            {
                UseShellExecute = true,
                Verb = "runas",
                Arguments = arguments
            };
            using var p = Process.Start(psi);
            if (p is null) return null;
            p.WaitForExit();
            return p.ExitCode;
        }
        catch (Exception ex)
        {
            // 1223 = 用户在 UAC 里点了“否”
            log(Loc.F("Install_StartFailed", ex.Message));
            return null;
        }
    }

    private static Task<int> RunAsync(string exe, string[] args, Action<string> log, TimeSpan timeout, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(exe)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        foreach (var a in args) psi.ArgumentList.Add(a);
        // winget 是否读取这些变量取决于版本，至少不会破坏原有系统代理行为
        ProxyService.ApplyEnvironment(psi);

        return Task.Run(() =>
        {
            using var p = new Process { StartInfo = psi };
            void OnLine(object? _, DataReceivedEventArgs e)
            {
                if (string.IsNullOrWhiteSpace(e.Data)) return;
                var line = Ansi.Replace(e.Data, "").Trim();
                if (line.Length == 0) return;
                // winget 的进度条会刷大量重复行，只保留有信息量的
                if (line.Contains("█") || line.Contains("▒") || line.Contains("░")) return;
                log(line);
            }

            p.OutputDataReceived += OnLine;
            p.ErrorDataReceived += OnLine;
            p.Start();
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();

            var deadline = DateTime.UtcNow + timeout;
            while (!p.WaitForExit(2000))
            {
                if (ct.IsCancellationRequested)
                {
                    try { p.Kill(true); } catch { }
                    throw new OperationCanceledException(ct);
                }
                if (DateTime.UtcNow > deadline)
                {
                    try { p.Kill(true); } catch { }
                    return -1;
                }
            }
            p.WaitForExit();
            return p.ExitCode;
        }, ct);
    }
}
