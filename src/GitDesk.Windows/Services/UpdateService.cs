using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;

namespace GitDesk.Windows.Services;

public sealed record UpdateInfo(string Version, string PageUrl, string? SetupUrl, string Notes, bool IsNewer);

/// <summary>读取 GitHub Releases 最新版本，并可下载安装包交给系统运行。</summary>
public static class UpdateService
{
    private const string LatestApi = "https://api.github.com/repos/styisme/GitDesk/releases/latest";

    public static string CurrentVersion =>
        Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.0.0";

    public static async Task<UpdateInfo?> CheckAsync()
    {
        using var http = ProxyService.CreateHttpClient(TimeSpan.FromSeconds(20));
        http.DefaultRequestHeaders.UserAgent.ParseAdd("GitDesk-UpdateCheck");
        http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");

        using var response = await http.GetAsync(LatestApi);
        if (!response.IsSuccessStatusCode)
            throw new GitException(Loc.F("Update_HttpFailed", (int)response.StatusCode));

        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        var root = doc.RootElement;
        var tag = root.TryGetProperty("tag_name", out var t) ? t.GetString() ?? "" : "";
        var page = root.TryGetProperty("html_url", out var h) ? h.GetString() ?? "" : "";
        var notes = root.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "";

        string? setup = null;
        if (root.TryGetProperty("assets", out var assets))
        {
            foreach (var asset in assets.EnumerateArray())
            {
                var name = asset.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                if (!name.Contains("setup", StringComparison.OrdinalIgnoreCase) ||
                    !name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
                setup = asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() : null;
                break;
            }
        }

        var version = tag.TrimStart('v', 'V');
        return new UpdateInfo(version, page, setup, notes, IsNewer(version));
    }

    private static bool IsNewer(string remote)
    {
        if (!Version.TryParse(remote, out var remoteVersion)) return false;
        if (!Version.TryParse(CurrentVersion, out var localVersion)) return true;
        return remoteVersion > localVersion;
    }

    public static async Task<string> DownloadAsync(UpdateInfo info)
    {
        if (string.IsNullOrWhiteSpace(info.SetupUrl))
            throw new GitException(Loc.T("Update_NoInstaller"));

        using var http = ProxyService.CreateHttpClient(TimeSpan.FromMinutes(10));
        http.DefaultRequestHeaders.UserAgent.ParseAdd("GitDesk-UpdateCheck");
        var target = Path.Combine(Path.GetTempPath(), $"GitDesk-{info.Version}-setup.exe");
        await using var source = await http.GetStreamAsync(info.SetupUrl);
        await using var file = File.Create(target);
        await source.CopyToAsync(file);
        return target;
    }

    public static void LaunchInstaller(string path)
    {
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }
}
