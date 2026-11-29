using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace GitDesk.Windows.Services;

/// <summary>从 HTTPS / SSH 远程地址解析出的 GitHub 仓库标识。</summary>
public sealed record GitHubRepoRef(string Owner, string Name)
{
    public string FullName => $"{Owner}/{Name}";

    public static GitHubRepoRef? TryParseRemote(string? remote)
    {
        var value = (remote ?? "").Trim();
        if (value.Length == 0) return null;

        string path;
        if (value.StartsWith("git@github.com:", StringComparison.OrdinalIgnoreCase))
        {
            path = value["git@github.com:".Length..];
        }
        else if (value.StartsWith("ssh://", StringComparison.OrdinalIgnoreCase)
                 || value.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                 || value.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
        {
            if (!Uri.TryCreate(value, UriKind.Absolute, out var uri)) return null;
            if (!string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(uri.Host, "www.github.com", StringComparison.OrdinalIgnoreCase))
                return null;
            path = uri.AbsolutePath.Trim('/');
        }
        else
        {
            return null;
        }

        var cut = path.IndexOfAny(new[] { '?', '#' });
        if (cut >= 0) path = path[..cut];
        if (path.EndsWith(".git", StringComparison.OrdinalIgnoreCase))
            path = path[..^4];

        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2) return null;
        return new GitHubRepoRef(parts[0], parts[1]);
    }
}

public sealed record GitHubRepositoryInfo(
    string Owner, string Name, string DefaultBranch, string HtmlUrl, string CloneUrl, bool IsPrivate,
    string Description, string Homepage, bool HasIssues, bool HasWiki, bool HasProjects)
{
    public string FullName => $"{Owner}/{Name}";
}

public sealed record GitHubUserInfo(string Login, string Name, string HtmlUrl);

public sealed record GitHubBranchInfo(string Name, string Sha);

public sealed record GitHubPullRequestInfo(
    int Number, string Title, string HtmlUrl, string State, bool Draft);

public sealed record GitHubTagInfo(string Name, string Sha);

public sealed record GitHubReleaseInfo(
    long Id, string TagName, string Name, string HtmlUrl, bool Draft, bool Prerelease,
    int AssetCount, string PublishedAt);

public sealed record GitHubArtifactInfo(
    long Id, string Name, long Size, long RunId, string Branch, string CreatedAt, bool Expired)
{
    public string SizeText => Size switch
    {
        >= 1024 * 1024 * 1024 => $"{Size / 1024.0 / 1024.0 / 1024.0:0.0} GB",
        >= 1024 * 1024 => $"{Size / 1024.0 / 1024.0:0.0} MB",
        >= 1024 => $"{Size / 1024.0:0} KB",
        _ => $"{Size} B"
    };

    public string MetaText
    {
        get
        {
            var date = CreatedAt.Length >= 10 ? CreatedAt[..10] : CreatedAt;
            var branch = Branch.Length > 0 ? Branch : "-";
            return $"#{RunId} · {branch} · {date}";
        }
    }
}

/// <summary>
/// 通过 GitHub REST API 完成 PR、Tag、Release 与 Actions 产物下载。
/// 所有请求都使用应用内代理和设置中的 Token。
/// </summary>
public sealed class GitHubService
{
    private const string ApiRoot = "https://api.github.com";

    public GitHubRepoRef Repo { get; }
    private readonly string _token;

    public GitHubService(GitHubRepoRef repo)
    {
        Repo = repo;
        _token = RequireToken();
    }

    private static string RequireToken()
    {
        var token = AppSettings.Current.Password.Trim();
        if (token.Length == 0)
            throw new GitException(Loc.T("GitHub_TokenRequired"));
        return token;
    }

    private string RepoApi => $"{ApiRoot}/repos/{Uri.EscapeDataString(Repo.Owner)}/{Uri.EscapeDataString(Repo.Name)}";

    /// <summary>读取当前 Token 对应的 GitHub 账号，用于新建仓库时确认归属。</summary>
    public static async Task<GitHubUserInfo> GetUserAsync()
    {
        var token = RequireToken();
        using var client = CreateClient(token);
        using var response = await client.GetAsync($"{ApiRoot}/user");
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionUser"));
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        var root = doc.RootElement;
        return new GitHubUserInfo(
            JsonString(root, "login"),
            JsonString(root, "name"),
            JsonString(root, "html_url"));
    }

    /// <summary>在当前登录账号下创建仓库；不依赖已打开仓库。</summary>
    public static async Task<GitHubRepositoryInfo> CreateRepositoryAsync(
        string name, string description, bool isPrivate, bool autoInit)
    {
        var token = RequireToken();
        var payload = new
        {
            name,
            description,
            @private = isPrivate,
            auto_init = autoInit,
            has_issues = true,
            has_wiki = true,
            has_projects = true
        };
        using var client = CreateClient(token);
        using var response = await PostJsonAsync(client, $"{ApiRoot}/user/repos", payload);
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionCreateRepo"));
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        return ParseRepository(doc.RootElement, "", name);
    }

    /// <summary>更新当前仓库的简介、主页与基础功能开关。</summary>
    public async Task<GitHubRepositoryInfo> UpdateRepositoryAsync(
        string description, string homepage, bool hasIssues, bool hasWiki, bool hasProjects)
    {
        var payload = new
        {
            description,
            homepage,
            has_issues = hasIssues,
            has_wiki = hasWiki,
            has_projects = hasProjects
        };
        using var client = CreateClient();
        using var response = await PatchJsonAsync(client, RepoApi, payload);
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionUpdateRepo"));
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        return ParseRepository(doc.RootElement, Repo.Owner, Repo.Name);
    }

    public async Task<GitHubRepositoryInfo> GetRepoAsync()
    {
        using var client = CreateClient();
        using var response = await client.GetAsync(RepoApi);
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionRepo"));
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        return ParseRepository(doc.RootElement, Repo.Owner, Repo.Name);
    }

    public async Task<List<GitHubBranchInfo>> GetBranchesAsync()
    {
        using var client = CreateClient();
        using var response = await client.GetAsync($"{RepoApi}/branches?per_page=100");
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionBranches"));
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return new List<GitHubBranchInfo>();

        var list = new List<GitHubBranchInfo>();
        foreach (var item in doc.RootElement.EnumerateArray())
        {
            var name = JsonString(item, "name");
            var sha = "";
            if (item.TryGetProperty("commit", out var commit)) sha = JsonString(commit, "sha");
            if (name.Length == 0 || sha.Length == 0) continue;
            list.Add(new GitHubBranchInfo(name, sha));
        }
        return list;
    }

    public async Task<GitHubPullRequestInfo> CreatePullRequestAsync(
        string title, string head, string baseBranch, string body, bool draft)
    {
        var payload = new
        {
            title,
            head,
            @base = baseBranch,
            body,
            draft
        };
        using var client = CreateClient();
        using var response = await PostJsonAsync(client, $"{RepoApi}/pulls", payload);
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionPullRequest"));
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        var root = doc.RootElement;
        return new GitHubPullRequestInfo(
            root.TryGetProperty("number", out var n) && n.TryGetInt32(out var number) ? number : 0,
            JsonString(root, "title"),
            JsonString(root, "html_url"),
            JsonString(root, "state"),
            root.TryGetProperty("draft", out var d) && d.ValueKind == JsonValueKind.True);
    }

    public async Task<GitHubTagInfo> CreateTagAsync(string name, string branch)
    {
        var branches = await GetBranchesAsync();
        var target = branches.FirstOrDefault(b =>
            string.Equals(b.Name, branch, StringComparison.OrdinalIgnoreCase));
        if (target is null)
            throw new GitException(Loc.F("GitHub_BranchNotFound", branch));

        var payload = new { @ref = $"refs/tags/{name}", sha = target.Sha };
        using var client = CreateClient();
        using var response = await PostJsonAsync(client, $"{RepoApi}/git/refs", payload);
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionTag"));
        return new GitHubTagInfo(name, target.Sha);
    }

    public async Task<GitHubReleaseInfo> CreateReleaseAsync(
        string tag, string target, string name, string body, bool draft, bool prerelease)
    {
        var payload = new
        {
            tag_name = tag,
            target_commitish = target,
            name = name.Length > 0 ? name : tag,
            body,
            draft,
            prerelease
        };
        using var client = CreateClient();
        using var response = await PostJsonAsync(client, $"{RepoApi}/releases", payload);
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionRelease"));
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        return ParseRelease(doc.RootElement);
    }

    public async Task<List<GitHubReleaseInfo>> GetReleasesAsync()
    {
        using var client = CreateClient();
        using var response = await client.GetAsync($"{RepoApi}/releases?per_page=20");
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionReleases"));
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return new List<GitHubReleaseInfo>();

        var list = new List<GitHubReleaseInfo>();
        foreach (var item in doc.RootElement.EnumerateArray())
            list.Add(ParseRelease(item));
        return list;
    }

    public async Task<List<GitHubArtifactInfo>> GetArtifactsAsync()
    {
        using var client = CreateClient();
        using var response = await client.GetAsync($"{RepoApi}/actions/artifacts?per_page=50");
        if (response.StatusCode == HttpStatusCode.NotFound) return new List<GitHubArtifactInfo>();
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionArtifacts"));
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        if (doc.RootElement.ValueKind != JsonValueKind.Object) return new List<GitHubArtifactInfo>();
        if (!doc.RootElement.TryGetProperty("artifacts", out var artifacts)
            || artifacts.ValueKind != JsonValueKind.Array)
            return new List<GitHubArtifactInfo>();

        var list = new List<GitHubArtifactInfo>();
        foreach (var item in artifacts.EnumerateArray())
        {
            var id = item.TryGetProperty("id", out var i) && i.TryGetInt64(out var value)
                ? value
                : long.TryParse(JsonString(item, "id"), out var parsed) ? parsed : 0;
            var name = JsonString(item, "name");
            var size = item.TryGetProperty("size_in_bytes", out var s) && s.TryGetInt64(out var sz) ? sz : 0;
            var expired = item.TryGetProperty("expired", out var e) && e.ValueKind == JsonValueKind.True;
            var created = JsonString(item, "created_at");
            var branch = "";
            var runId = 0L;
            if (item.TryGetProperty("workflow_run", out var run))
            {
                branch = JsonString(run, "head_branch");
                if (run.TryGetProperty("id", out var rid) && rid.TryGetInt64(out var rv)) runId = rv;
            }
            if (id == 0 || name.Length == 0) continue;
            list.Add(new GitHubArtifactInfo(id, name, size, runId, branch, created, expired));
        }
        return list;
    }

    /// <summary>下载 Actions artifact zip；302 跳到签名地址后不再携带 Token。</summary>
    public async Task DownloadArtifactAsync(long artifactId, string targetPath, IProgress<double>? progress = null)
    {
        using var client = CreateClient(false, TimeSpan.FromMinutes(10));
        using var response = await client.GetAsync($"{RepoApi}/actions/artifacts/{artifactId}/zip",
            HttpCompletionOption.ResponseHeadersRead);
        if (response.StatusCode is not (HttpStatusCode.Found or HttpStatusCode.TemporaryRedirect
            or HttpStatusCode.MovedPermanently or HttpStatusCode.SeeOther))
        {
            await EnsureSuccessAsync(response, Loc.T("GitHub_ActionArtifactDownload"));
            throw new GitException(Loc.T("GitHub_ArtifactNoRedirect"));
        }

        var location = response.Headers.Location
                       ?? throw new GitException(Loc.T("GitHub_ArtifactNoRedirect"));
        var signedUrl = location.IsAbsoluteUri ? location : new Uri(new Uri(RepoApi), location);
        using var download = ProxyService.CreateHttpClient(TimeSpan.FromMinutes(10));
        using var fileResponse = await download.GetAsync(signedUrl, HttpCompletionOption.ResponseHeadersRead);
        await EnsureSuccessAsync(fileResponse, Loc.T("GitHub_ActionArtifactDownload"));
        await using var input = await fileResponse.Content.ReadAsStreamAsync();
        await using var output = File.Create(targetPath);
        var total = fileResponse.Content.Headers.ContentLength ?? 0;
        var buffer = new byte[81920];
        long written = 0;
        int read;
        while ((read = await input.ReadAsync(buffer)) > 0)
        {
            await output.WriteAsync(buffer.AsMemory(0, read));
            written += read;
            if (total > 0) progress?.Report(written * 100.0 / total);
        }
    }

    private HttpClient CreateClient(bool allowRedirects = true, TimeSpan? timeout = null)
        => CreateClient(_token, allowRedirects, timeout);

    private static HttpClient CreateClient(string token, bool allowRedirects = true, TimeSpan? timeout = null)
    {
        var client = ProxyService.CreateHttpClient(timeout ?? TimeSpan.FromSeconds(30), null, allowRedirects);
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"GitDesk-GitHub/{UpdateService.CurrentVersion}");
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        client.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static async Task<HttpResponseMessage> PostJsonAsync(
        HttpClient client, string url, object payload)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
        };
        return await client.SendAsync(request);
    }

    private static async Task<HttpResponseMessage> PatchJsonAsync(
        HttpClient client, string url, object payload)
    {
        var request = new HttpRequestMessage(HttpMethod.Patch, url)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
        };
        return await client.SendAsync(request);
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, string action)
    {
        if (response.IsSuccessStatusCode) return;
        var detail = "";
        try
        {
            var text = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(text);
            detail = JsonString(doc.RootElement, "message");
            if (detail.Length == 0) detail = text;
        }
        catch
        {
            // 错误响应不是 JSON 时用状态码提示即可
        }
        if (detail.Length > 240) detail = detail[..240];
        throw new GitException(Loc.F("GitHub_ApiError", action, (int)response.StatusCode, detail));
    }

    private static GitHubRepositoryInfo ParseRepository(
        JsonElement root, string fallbackOwner, string fallbackName)
    {
        var owner = fallbackOwner;
        var name = JsonString(root, "name");
        if (name.Length == 0) name = fallbackName;
        if (root.TryGetProperty("owner", out var ownerNode))
        {
            var login = JsonString(ownerNode, "login");
            if (login.Length > 0) owner = login;
        }
        return new GitHubRepositoryInfo(
            owner,
            name,
            JsonString(root, "default_branch"),
            JsonString(root, "html_url"),
            JsonString(root, "clone_url"),
            root.TryGetProperty("private", out var p) && p.ValueKind == JsonValueKind.True,
            JsonString(root, "description"),
            JsonString(root, "homepage"),
            root.TryGetProperty("has_issues", out var i) && i.ValueKind == JsonValueKind.True,
            root.TryGetProperty("has_wiki", out var w) && w.ValueKind == JsonValueKind.True,
            root.TryGetProperty("has_projects", out var pr) && pr.ValueKind == JsonValueKind.True);
    }

    private static GitHubReleaseInfo ParseRelease(JsonElement root)
    {
        var assets = 0;
        if (root.TryGetProperty("assets", out var a) && a.ValueKind == JsonValueKind.Array)
            assets = a.GetArrayLength();
        return new GitHubReleaseInfo(
            root.TryGetProperty("id", out var i) && i.TryGetInt64(out var id) ? id : 0,
            JsonString(root, "tag_name"),
            JsonString(root, "name"),
            JsonString(root, "html_url"),
            root.TryGetProperty("draft", out var d) && d.ValueKind == JsonValueKind.True,
            root.TryGetProperty("prerelease", out var p) && p.ValueKind == JsonValueKind.True,
            assets,
            JsonString(root, "published_at"));
    }

    private static string JsonString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String)
            return "";
        return value.GetString() ?? "";
    }
}

