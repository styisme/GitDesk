using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;

namespace GitDesk.Windows.Services;

public sealed record GitHubRepoInfo(
    string Name,
    string FullName,
    string CloneUrl,
    string Description,
    bool IsFork,
    bool IsArchived,
    bool IsPrivate,
    int Stars,
    string Updated);

/// <summary>读取 GitHub 用户的仓库列表（公开 API，分页拉全）。</summary>
public static class GitHubUserService
{
    private const string ApiRoot = "https://api.github.com";

    public static string NormalizeUser(string input)
    {
        var value = input.Trim();
        if (value.Length == 0) return value;

        // 去掉链接里的查询串 / 锚点，例如 github.com/owner?tab=repositories
        var cut = value.IndexOfAny(new[] { '?', '#' });
        if (cut >= 0) value = value[..cut];

        // 接受 owner、@owner、github.com/owner、完整仓库/用户链接
        if (value.Contains("github.com/", StringComparison.OrdinalIgnoreCase))
        {
            var index = value.IndexOf("github.com/", StringComparison.OrdinalIgnoreCase) + "github.com/".Length;
            value = value[index..];
            var slash = value.IndexOf('/');
            if (slash >= 0) value = value[..slash];
        }
        return value.Trim().TrimStart('@').TrimEnd('/');
    }

    public static async Task<List<GitHubRepoInfo>> FetchReposAsync(
        string user, bool useToken, CancellationToken cancellationToken = default)
    {
        user = NormalizeUser(user);
        if (user.Length == 0 || user.Any(c => !(char.IsLetterOrDigit(c) || c is '-' or '_' or '.')))
            throw new GitException(Loc.F("CloneUser_InvalidUser", user));

        using var http = ProxyService.CreateHttpClient(TimeSpan.FromSeconds(30));
        http.DefaultRequestHeaders.UserAgent.ParseAdd("GitDesk-CloneUser");
        http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));

        var token = AppSettings.Current.Password.Trim();
        if (useToken && token.Length > 0)
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // /users/{user}/repos 只返回公开仓库；查询自己时改走 /user/repos 才能拿到私有仓库。
        var apiPath = $"/users/{Uri.EscapeDataString(user)}/repos";
        var ownRepos = false;
        if (useToken && token.Length > 0)
        {
            var login = await GetAuthenticatedLoginAsync(http, cancellationToken);
            if (login is not null && string.Equals(login, user, StringComparison.OrdinalIgnoreCase))
            {
                apiPath = "/user/repos";
                ownRepos = true;
            }
        }

        var repos = new List<GitHubRepoInfo>();
        for (var page = 1; page <= 20; page++)
        {
            var url = $"{ApiRoot}{apiPath}?per_page=100&page={page}&sort=updated" +
                      (ownRepos ? "&affiliation=owner&visibility=all" : "&type=all");
            using var response = await http.GetAsync(url, cancellationToken);
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
                throw new GitException(Loc.F("CloneUser_NotFound", user));
            if (response.StatusCode == System.Net.HttpStatusCode.Forbidden ||
                response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
                throw new GitException(Loc.T("CloneUser_RateLimit"));
            if (!response.IsSuccessStatusCode)
                throw new GitException(Loc.F("CloneUser_HttpFailed", (int)response.StatusCode));

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) break;

            var count = 0;
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                count++;
                var name = item.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                if (name.Length == 0) continue;
                var fullName = item.TryGetProperty("full_name", out var f) ? f.GetString() ?? "" : $"{user}/{name}";
                var cloneUrl = item.TryGetProperty("clone_url", out var c) ? c.GetString() ?? "" : "";
                if (cloneUrl.Length == 0)
                    cloneUrl = $"https://github.com/{fullName}.git";
                var description = item.TryGetProperty("description", out var d) ? d.GetString() ?? "" : "";
                var fork = item.TryGetProperty("fork", out var fk) && fk.ValueKind == JsonValueKind.True;
                var archived = item.TryGetProperty("archived", out var ar) && ar.ValueKind == JsonValueKind.True;
                var isPrivate = item.TryGetProperty("private", out var pr) && pr.ValueKind == JsonValueKind.True;
                var stars = item.TryGetProperty("stargazers_count", out var st) && st.TryGetInt32(out var s) ? s : 0;
                var updated = item.TryGetProperty("updated_at", out var up) ? up.GetString() ?? "" : "";
                if (updated.Length >= 10) updated = updated[..10];

                repos.Add(new GitHubRepoInfo(name, fullName, cloneUrl, description,
                    fork, archived, isPrivate, stars, updated));
            }
            if (count < 100) break;
        }

        repos.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        return repos;
    }

    private static async Task<string?> GetAuthenticatedLoginAsync(
        HttpClient http, CancellationToken cancellationToken)
    {
        using var response = await http.GetAsync($"{ApiRoot}/user", cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            throw new GitException(Loc.T("CloneUser_TokenInvalid"));
        if (response.StatusCode == System.Net.HttpStatusCode.Forbidden ||
            response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
            throw new GitException(Loc.T("CloneUser_RateLimit"));
        if (!response.IsSuccessStatusCode) return null;

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        if (doc.RootElement.ValueKind != JsonValueKind.Object) return null;
        return doc.RootElement.TryGetProperty("login", out var login) ? login.GetString() : null;
    }
}
