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
    string Description, string Homepage, bool HasIssues, bool HasWiki, bool HasProjects,
    IReadOnlyList<string> Topics, bool Archived, string Visibility)
{
    public string FullName => $"{Owner}/{Name}";
}

public sealed record GitHubUserInfo(string Login, string Name, string HtmlUrl);

public sealed record GitHubRepoListItem(
    string Owner, string Name, string HtmlUrl, string Description, bool IsPrivate, bool Archived, bool Fork, string UpdatedAt)
{
    public string FullName => $"{Owner}/{Name}";
    public string MetaText
    {
        get
        {
            var flags = new List<string> { IsPrivate ? "private" : "public" };
            if (Archived) flags.Add("archived");
            if (Fork) flags.Add("fork");
            flags.Add(UpdatedAt);
            return string.Join(" · ", flags);
        }
    }
}

public sealed record GitHubOrgInfo(string Login);

public sealed record GitHubCollaboratorInfo(string Login, string Permission, string AvatarUrl);

public sealed record GitHubBranchProtectionInfo(
    string Branch, bool Enabled, int RequiredApprovals, bool EnforceAdmins, bool AllowForcePushes, bool AllowDeletions);

public sealed record GitHubPullRequestListItem(
    int Number, string Title, string State, bool Draft, bool Merged, string HtmlUrl, string Head, string Base,
    string User, string Body, string UpdatedAt, string MergeableState, int Comments, int Additions, int Deletions,
    int ChangedFiles, string HeadSha)
{
    public string DisplayTitle => $"#{Number}  {Title}";
    public string StatusText => Merged ? "merged" : Draft ? "draft" : State;
    public string BranchText => $"{Head} → {Base}";
}

public sealed record GitHubIssueInfo(
    int Number, string Title, string State, string HtmlUrl, string User, string Body, string UpdatedAt,
    IReadOnlyList<string> Labels, IReadOnlyList<string> Assignees, string Milestone, int Comments)
{
    public string DisplayTitle => $"#{Number}  {Title}";
    public string MetaText
    {
        get
        {
            var parts = new List<string> { State };
            if (Labels.Count > 0) parts.Add(string.Join(" · ", Labels));
            if (Assignees.Count > 0) parts.Add("@" + string.Join(" @", Assignees));
            if (Milestone.Length > 0) parts.Add(Milestone);
            parts.Add($"{Comments} comments");
            return string.Join(" | ", parts);
        }
    }
}

public sealed record GitHubMilestoneInfo(int Number, string Title, string State, int Open, int Closed)
{
    public override string ToString() => $"#{Number} {Title} ({Open}/{Open + Closed})";
}

public sealed record GitHubCommentInfo(long Id, string Body, string User, string CreatedAt);

public sealed record GitHubReleaseAssetInfo(
    long Id, string Name, long Size, int DownloadCount, string ContentType, string BrowserUrl)
{
    public string SizeText => Size switch
    {
        >= 1024 * 1024 => $"{Size / 1024.0 / 1024.0:0.0} MB",
        >= 1024 => $"{Size / 1024.0:0} KB",
        _ => $"{Size} B"
    };

    public string DownloadText => $"{DownloadCount} downloads";
}

public sealed record GitHubReleaseDetail(
    long Id, string Tag, string Name, string Body, bool Draft, bool Prerelease, string HtmlUrl,
    IReadOnlyList<GitHubReleaseAssetInfo> Assets);

public sealed record GitHubTagRefInfo(string Name, string Sha);

public sealed record GitHubWorkflowRunInfo(
    long Id, string Name, string DisplayTitle, string Status, string Conclusion, string Branch, string Event,
    string CreatedAt, string HtmlUrl)
{
    public string DisplayText => $"#{Id}  {Name}";
    public string MetaText => $"{Branch} · {Event} · {CreatedAt}";
    public string StatusText => Status + (Conclusion.Length > 0 ? $" / {Conclusion}" : "");
}

public sealed record GitHubWorkflowInfo(long Id, string Name, string Path, string State)
{
    public override string ToString() => $"{Name} ({Path})";
}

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

    public GitHubRepoRef Repo { get; private set; }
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
        string name, string description, bool isPrivate, bool autoInit, string organization = "")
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
        var url = organization.Trim().Length > 0
            ? $"{ApiRoot}/orgs/{Uri.EscapeDataString(organization.Trim())}/repos"
            : $"{ApiRoot}/user/repos";
        using var response = await PostJsonAsync(client, url, payload);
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

    public async Task<IReadOnlyList<string>> UpdateTopicsAsync(IEnumerable<string> topics)
    {
        var payload = new { names = topics.ToArray() };
        using var client = CreateClient();
        using var response = await SendJsonAsync(client, HttpMethod.Put, $"{RepoApi}/topics", payload);
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionTopics"));
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        return ReadTopics(doc.RootElement);
    }

    public async Task<GitHubRepositoryInfo> UpdateDefaultBranchAsync(string branch)
    {
        using var client = CreateClient();
        using var response = await SendJsonAsync(client, HttpMethod.Patch, RepoApi,
            new { default_branch = branch });
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionDefaultBranch"));
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        return ParseRepository(doc.RootElement, Repo.Owner, Repo.Name);
    }

    public async Task<GitHubRepositoryInfo> UpdateArchiveAsync(bool archived)
    {
        using var client = CreateClient();
        using var response = await SendJsonAsync(client, HttpMethod.Patch, RepoApi, new { archived });
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionArchive"));
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        return ParseRepository(doc.RootElement, Repo.Owner, Repo.Name);
    }

    public async Task<GitHubRepositoryInfo> UpdateVisibilityAsync(bool isPrivate)
    {
        using var client = CreateClient();
        using var response = await SendJsonAsync(client, HttpMethod.Patch, RepoApi,
            new { @private = isPrivate, visibility = isPrivate ? "private" : "public" });
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionVisibility"));
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        return ParseRepository(doc.RootElement, Repo.Owner, Repo.Name);
    }

    public async Task<GitHubRepositoryInfo> RenameRepositoryAsync(string newName)
    {
        using var client = CreateClient();
        using var response = await SendJsonAsync(client, HttpMethod.Patch, RepoApi, new { name = newName });
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionRename"));
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        var info = ParseRepository(doc.RootElement, Repo.Owner, newName);
        Repo = new GitHubRepoRef(info.Owner, info.Name);
        return info;
    }

    public async Task<List<GitHubCollaboratorInfo>> GetCollaboratorsAsync()
    {
        using var client = CreateClient();
        using var response = await client.GetAsync($"{RepoApi}/collaborators?per_page=100");
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionCollaborators"));
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return new List<GitHubCollaboratorInfo>();
        var list = new List<GitHubCollaboratorInfo>();
        foreach (var item in doc.RootElement.EnumerateArray())
        {
            var login = JsonString(item, "login");
            if (login.Length == 0) continue;
            list.Add(new GitHubCollaboratorInfo(login, JsonString(item, "role_name"), JsonString(item, "avatar_url")));
        }
        return list;
    }

    public async Task AddCollaboratorAsync(string login, string permission)
    {
        using var client = CreateClient();
        using var response = await SendJsonAsync(client, HttpMethod.Put,
            $"{RepoApi}/collaborators/{Uri.EscapeDataString(login)}", new { permission });
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionAddCollaborator"));
    }

    public async Task RemoveCollaboratorAsync(string login)
    {
        using var client = CreateClient();
        using var response = await client.DeleteAsync($"{RepoApi}/collaborators/{Uri.EscapeDataString(login)}");
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionRemoveCollaborator"));
    }

    public async Task<GitHubBranchProtectionInfo> GetBranchProtectionAsync(string branch)
    {
        using var client = CreateClient();
        using var response = await client.GetAsync(
            $"{RepoApi}/branches/{Uri.EscapeDataString(branch)}/protection");
        if (response.StatusCode == HttpStatusCode.NotFound)
            return new GitHubBranchProtectionInfo(branch, false, 0, false, false, false);
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionProtection"));
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        return ParseProtection(doc.RootElement, branch);
    }

    public async Task<GitHubBranchProtectionInfo> SetBranchProtectionAsync(string branch)
    {
        var payload = new
        {
            required_status_checks = (object?)null,
            enforce_admins = true,
            required_pull_request_reviews = new
            {
                dismiss_stale_reviews = true,
                require_code_owner_reviews = false,
                required_approving_review_count = 1
            },
            restrictions = (object?)null,
            allow_force_pushes = false,
            allow_deletions = false
        };
        using var client = CreateClient();
        using var response = await SendJsonAsync(client, HttpMethod.Put,
            $"{RepoApi}/branches/{Uri.EscapeDataString(branch)}/protection", payload);
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionProtection"));
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        return ParseProtection(doc.RootElement, branch);
    }

    public async Task DeleteBranchProtectionAsync(string branch)
    {
        using var client = CreateClient();
        using var response = await client.DeleteAsync(
            $"{RepoApi}/branches/{Uri.EscapeDataString(branch)}/protection");
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionProtection"));
    }

    public async Task<List<GitHubRepoListItem>> GetUserRepositoriesAsync()
    {
        using var client = CreateClient();
        using var response = await client.GetAsync(
            $"{ApiRoot}/user/repos?per_page=100&sort=updated&affiliation=owner,collaborator,organization_member");
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionUserRepos"));
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return new List<GitHubRepoListItem>();
        var list = new List<GitHubRepoListItem>();
        foreach (var item in doc.RootElement.EnumerateArray())
        {
            var owner = "";
            if (item.TryGetProperty("owner", out var ownerNode)) owner = JsonString(ownerNode, "login");
            var name = JsonString(item, "name");
            if (owner.Length == 0 || name.Length == 0) continue;
            list.Add(new GitHubRepoListItem(
                owner, name, JsonString(item, "html_url"), JsonString(item, "description"),
                item.TryGetProperty("private", out var p) && p.ValueKind == JsonValueKind.True,
                item.TryGetProperty("archived", out var a) && a.ValueKind == JsonValueKind.True,
                item.TryGetProperty("fork", out var f) && f.ValueKind == JsonValueKind.True,
                JsonString(item, "updated_at")));
        }
        return list;
    }

    public static async Task<List<GitHubOrgInfo>> GetOrganizationsAsync()
    {
        var token = RequireToken();
        using var client = CreateClient(token);
        using var response = await client.GetAsync($"{ApiRoot}/user/orgs?per_page=100");
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionOrgs"));
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return new List<GitHubOrgInfo>();
        return doc.RootElement.EnumerateArray()
            .Select(o => JsonString(o, "login"))
            .Where(login => login.Length > 0)
            .Select(login => new GitHubOrgInfo(login))
            .ToList();
    }

    public async Task<GitHubRepositoryInfo> ForkRepositoryAsync(string owner, string name)
    {
        using var client = CreateClient();
        using var response = await PostJsonAsync(client,
            $"{ApiRoot}/repos/{Uri.EscapeDataString(owner)}/{Uri.EscapeDataString(name)}/forks", new { });
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionFork"));
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        return ParseRepository(doc.RootElement, owner, name);
    }

    public async Task<bool> IsRepositoryStarredAsync(string owner, string name)
    {
        using var client = CreateClient();
        using var response = await client.GetAsync(
            $"{ApiRoot}/user/starred/{Uri.EscapeDataString(owner)}/{Uri.EscapeDataString(name)}");
        return response.StatusCode == HttpStatusCode.NoContent;
    }

    public async Task SetRepositoryStarredAsync(string owner, string name, bool starred)
    {
        using var client = CreateClient();
        var url = $"{ApiRoot}/user/starred/{Uri.EscapeDataString(owner)}/{Uri.EscapeDataString(name)}";
        using var response = starred ? await client.PutAsync(url, null) : await client.DeleteAsync(url);
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionStar"));
    }

    public async Task<bool> IsRepositoryWatchedAsync(string owner, string name)
    {
        using var client = CreateClient();
        using var response = await client.GetAsync(
            $"{ApiRoot}/repos/{Uri.EscapeDataString(owner)}/{Uri.EscapeDataString(name)}/subscription");
        if (response.StatusCode == HttpStatusCode.NotFound) return false;
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionWatch"));
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        return doc.RootElement.TryGetProperty("subscribed", out var s) && s.ValueKind == JsonValueKind.True;
    }

    public async Task SetRepositoryWatchedAsync(string owner, string name, bool watched)
    {
        using var client = CreateClient();
        var url = $"{ApiRoot}/repos/{Uri.EscapeDataString(owner)}/{Uri.EscapeDataString(name)}/subscription";
        using var response = watched
            ? await SendJsonAsync(client, HttpMethod.Put, url, new { subscribed = true })
            : await client.DeleteAsync(url);
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionWatch"));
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

    public async Task<List<GitHubPullRequestListItem>> GetPullRequestsAsync(string state = "open")
    {
        var normalized = state is "closed" or "all" ? state : "open";
        using var client = CreateClient();
        using var response = await client.GetAsync(
            $"{RepoApi}/pulls?state={normalized}&per_page=50&sort=updated&direction=desc");
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionPullRequests"));
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return new List<GitHubPullRequestListItem>();
        return doc.RootElement.EnumerateArray().Select(ParsePullRequest).Where(p => p.Number > 0).ToList();
    }

    public async Task<GitHubPullRequestListItem> GetPullRequestAsync(int number)
    {
        using var client = CreateClient();
        using var response = await client.GetAsync($"{RepoApi}/pulls/{number}");
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionPullRequests"));
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        return ParsePullRequest(doc.RootElement);
    }

    public async Task MergePullRequestAsync(
        int number, string method, string title = "", string message = "")
    {
        var mergeMethod = method is "squash" or "rebase" ? method : "merge";
        var payload = new
        {
            merge_method = mergeMethod,
            commit_title = title,
            commit_message = message
        };
        using var client = CreateClient();
        using var response = await SendJsonAsync(client, HttpMethod.Put, $"{RepoApi}/pulls/{number}/merge", payload);
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionMerge"));
    }

    public async Task SetPullRequestStateAsync(int number, bool open)
    {
        using var client = CreateClient();
        using var response = await SendJsonAsync(client, HttpMethod.Patch, $"{RepoApi}/pulls/{number}",
            new { state = open ? "open" : "closed" });
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionPullRequestState"));
    }

    public async Task<GitHubCommentInfo> AddPullRequestCommentAsync(int number, string body)
        => await AddIssueCommentCoreAsync(number, body, Loc.T("GitHub_ActionComment"));

    public async Task AddPullRequestLabelsAsync(int number, IEnumerable<string> labels)
        => await AddLabelsCoreAsync(number, labels, Loc.T("GitHub_ActionLabels"));

    public async Task RequestPullRequestReviewersAsync(int number, IEnumerable<string> reviewers)
    {
        var names = reviewers.Select(v => v.Trim()).Where(v => v.Length > 0).Distinct().ToList();
        if (names.Count == 0) return;
        using var client = CreateClient();
        using var response = await SendJsonAsync(client, HttpMethod.Post,
            $"{RepoApi}/pulls/{number}/requested_reviewers", new { reviewers = names });
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionReviewers"));
    }

    public async Task CreatePullRequestReviewAsync(int number, string reviewEvent, string body)
    {
        var normalized = reviewEvent is "APPROVE" or "REQUEST_CHANGES" or "COMMENT"
            ? reviewEvent
            : "COMMENT";
        using var client = CreateClient();
        using var response = await SendJsonAsync(client, HttpMethod.Post,
            $"{RepoApi}/pulls/{number}/reviews", new { @event = normalized, body });
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionReview"));
    }

    public async Task<List<GitHubIssueInfo>> GetIssuesAsync(string state = "open")
    {
        var normalized = state is "closed" or "all" ? state : "open";
        using var client = CreateClient();
        using var response = await client.GetAsync(
            $"{RepoApi}/issues?state={normalized}&per_page=50&sort=updated&direction=desc");
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionIssues"));
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return new List<GitHubIssueInfo>();
        var list = new List<GitHubIssueInfo>();
        foreach (var item in doc.RootElement.EnumerateArray())
        {
            if (item.TryGetProperty("pull_request", out _)) continue;
            list.Add(ParseIssue(item));
        }
        return list;
    }

    public async Task<GitHubIssueInfo> CreateIssueAsync(
        string title, string body, IEnumerable<string>? labels = null, int? milestone = null)
    {
        var payload = new
        {
            title,
            body,
            labels = (labels ?? Array.Empty<string>()).ToArray(),
            milestone
        };
        using var client = CreateClient();
        using var response = await PostJsonAsync(client, $"{RepoApi}/issues", payload);
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionIssueCreate"));
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        return ParseIssue(doc.RootElement);
    }

    public async Task SetIssueStateAsync(int number, bool open)
    {
        using var client = CreateClient();
        using var response = await SendJsonAsync(client, HttpMethod.Patch, $"{RepoApi}/issues/{number}",
            new { state = open ? "open" : "closed" });
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionIssueState"));
    }

    public async Task<GitHubCommentInfo> AddIssueCommentAsync(int number, string body)
        => await AddIssueCommentCoreAsync(number, body, Loc.T("GitHub_ActionIssueComment"));

    public async Task AddIssueLabelsAsync(int number, IEnumerable<string> labels)
        => await AddLabelsCoreAsync(number, labels, Loc.T("GitHub_ActionLabels"));

    public async Task AddIssueAssigneesAsync(int number, IEnumerable<string> assignees)
    {
        var names = assignees.Select(v => v.Trim()).Where(v => v.Length > 0).Distinct().ToList();
        if (names.Count == 0) return;
        using var client = CreateClient();
        using var response = await SendJsonAsync(client, HttpMethod.Post, $"{RepoApi}/issues/{number}/assignees",
            new { assignees = names });
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionAssignees"));
    }

    public async Task SetIssueMilestoneAsync(int number, int? milestone)
    {
        using var client = CreateClient();
        using var response = await SendJsonAsync(client, HttpMethod.Patch, $"{RepoApi}/issues/{number}",
            new { milestone });
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionMilestone"));
    }

    public async Task<List<GitHubMilestoneInfo>> GetMilestonesAsync()
    {
        using var client = CreateClient();
        using var response = await client.GetAsync($"{RepoApi}/milestones?state=all&per_page=100");
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionMilestones"));
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return new List<GitHubMilestoneInfo>();
        var list = new List<GitHubMilestoneInfo>();
        foreach (var item in doc.RootElement.EnumerateArray())
        {
            var number = item.TryGetProperty("number", out var n) && n.TryGetInt32(out var nn) ? nn : 0;
            if (number == 0) continue;
            var open = item.TryGetProperty("open_issues", out var o) && o.TryGetInt32(out var oo) ? oo : 0;
            var closed = item.TryGetProperty("closed_issues", out var c) && c.TryGetInt32(out var cc) ? cc : 0;
            list.Add(new GitHubMilestoneInfo(number, JsonString(item, "title"), JsonString(item, "state"), open, closed));
        }
        return list;
    }

    private async Task<GitHubCommentInfo> AddIssueCommentCoreAsync(int number, string body, string action)
    {
        using var client = CreateClient();
        using var response = await PostJsonAsync(client, $"{RepoApi}/issues/{number}/comments", new { body });
        await EnsureSuccessAsync(response, action);
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        var root = doc.RootElement;
        return new GitHubCommentInfo(
            root.TryGetProperty("id", out var id) && id.TryGetInt64(out var i) ? i : 0,
            JsonString(root, "body"),
            root.TryGetProperty("user", out var user) ? JsonString(user, "login") : "",
            JsonString(root, "created_at"));
    }

    private async Task AddLabelsCoreAsync(int number, IEnumerable<string> labels, string action)
    {
        var names = labels.Select(v => v.Trim()).Where(v => v.Length > 0).Distinct().ToList();
        if (names.Count == 0) return;
        using var client = CreateClient();
        using var response = await SendJsonAsync(client, HttpMethod.Post, $"{RepoApi}/issues/{number}/labels",
            new { labels = names });
        await EnsureSuccessAsync(response, action);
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

    public async Task<List<GitHubTagRefInfo>> GetTagsAsync()
    {
        using var client = CreateClient();
        using var response = await client.GetAsync($"{RepoApi}/tags?per_page=100");
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionTags"));
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return new List<GitHubTagRefInfo>();
        var list = new List<GitHubTagRefInfo>();
        foreach (var item in doc.RootElement.EnumerateArray())
        {
            var name = JsonString(item, "name");
            var sha = item.TryGetProperty("commit", out var commit) ? JsonString(commit, "sha") : "";
            if (name.Length > 0) list.Add(new GitHubTagRefInfo(name, sha));
        }
        return list;
    }

    public async Task DeleteTagAsync(string tag)
    {
        using var client = CreateClient();
        using var response = await client.DeleteAsync(
            $"{RepoApi}/git/refs/tags/{Uri.EscapeDataString(tag)}");
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionDeleteTag"));
    }

    public async Task<GitHubReleaseDetail> GetReleaseDetailAsync(long releaseId)
    {
        using var client = CreateClient();
        using var response = await client.GetAsync($"{RepoApi}/releases/{releaseId}");
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionReleaseDetail"));
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        return ParseReleaseDetail(doc.RootElement);
    }

    public async Task<GitHubReleaseDetail> UpdateReleaseAsync(
        long releaseId, string name, string body, bool draft, bool prerelease)
    {
        using var client = CreateClient();
        using var response = await SendJsonAsync(client, HttpMethod.Patch, $"{RepoApi}/releases/{releaseId}",
            new { name, body, draft, prerelease });
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionReleaseUpdate"));
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        return ParseReleaseDetail(doc.RootElement);
    }

    public async Task DeleteReleaseAsync(long releaseId)
    {
        using var client = CreateClient();
        using var response = await client.DeleteAsync($"{RepoApi}/releases/{releaseId}");
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionReleaseDelete"));
    }

    public async Task<GitHubReleaseAssetInfo> UploadReleaseAssetAsync(
        long releaseId, string filePath, string assetName, IProgress<double>? progress = null)
    {
        var name = assetName.Trim().Length > 0 ? assetName.Trim() : Path.GetFileName(filePath);
        var url = $"{ApiRoot}/repos/{Repo.Owner}/{Repo.Name}/releases/{releaseId}/assets"
                  + $"?name={Uri.EscapeDataString(name)}";
        using var client = CreateClient(timeout: TimeSpan.FromMinutes(10));
        using var file = File.OpenRead(filePath);
        using var content = new StreamContent(file);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = content };
        using var response = await client.SendAsync(request);
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionAssetUpload"));
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        return ParseReleaseAsset(doc.RootElement);
    }

    public async Task DeleteReleaseAssetAsync(long assetId)
    {
        using var client = CreateClient();
        using var response = await client.DeleteAsync($"{RepoApi}/releases/assets/{assetId}");
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionAssetDelete"));
    }

    public async Task<List<GitHubWorkflowRunInfo>> GetWorkflowRunsAsync()
    {
        using var client = CreateClient();
        using var response = await client.GetAsync($"{RepoApi}/actions/runs?per_page=30");
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionRuns"));
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        if (doc.RootElement.ValueKind != JsonValueKind.Object ||
            !doc.RootElement.TryGetProperty("workflow_runs", out var runs) ||
            runs.ValueKind != JsonValueKind.Array)
            return new List<GitHubWorkflowRunInfo>();
        var list = new List<GitHubWorkflowRunInfo>();
        foreach (var item in runs.EnumerateArray())
        {
            var id = item.TryGetProperty("id", out var i) && i.TryGetInt64(out var ii) ? ii : 0;
            if (id == 0) continue;
            list.Add(new GitHubWorkflowRunInfo(
                id, JsonString(item, "name"), JsonString(item, "display_title"),
                JsonString(item, "status"), JsonString(item, "conclusion"), JsonString(item, "head_branch"),
                JsonString(item, "event"), JsonString(item, "created_at"), JsonString(item, "html_url")));
        }
        return list;
    }

    public async Task<List<GitHubWorkflowInfo>> GetWorkflowsAsync()
    {
        using var client = CreateClient();
        using var response = await client.GetAsync($"{RepoApi}/actions/workflows?per_page=100");
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionWorkflows"));
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        if (doc.RootElement.ValueKind != JsonValueKind.Object ||
            !doc.RootElement.TryGetProperty("workflows", out var workflows) ||
            workflows.ValueKind != JsonValueKind.Array)
            return new List<GitHubWorkflowInfo>();
        var list = new List<GitHubWorkflowInfo>();
        foreach (var item in workflows.EnumerateArray())
        {
            var id = item.TryGetProperty("id", out var i) && i.TryGetInt64(out var ii) ? ii : 0;
            if (id == 0) continue;
            list.Add(new GitHubWorkflowInfo(id, JsonString(item, "name"), JsonString(item, "path"), JsonString(item, "state")));
        }
        return list;
    }

    public async Task RerunWorkflowRunAsync(long runId)
    {
        using var client = CreateClient();
        using var response = await PostJsonAsync(client, $"{RepoApi}/actions/runs/{runId}/rerun", new { });
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionRerun"));
    }

    public async Task CancelWorkflowRunAsync(long runId)
    {
        using var client = CreateClient();
        using var response = await PostJsonAsync(client, $"{RepoApi}/actions/runs/{runId}/cancel", new { });
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionCancelRun"));
    }

    public async Task DownloadWorkflowRunLogsAsync(
        long runId, string targetPath, IProgress<double>? progress = null)
    {
        await DownloadRedirectToFileAsync($"{RepoApi}/actions/runs/{runId}/logs", targetPath,
            Loc.T("GitHub_ActionRunLogs"), progress);
    }

    public async Task DispatchWorkflowAsync(long workflowId, string reference)
    {
        using var client = CreateClient();
        using var response = await PostJsonAsync(client,
            $"{RepoApi}/actions/workflows/{workflowId}/dispatches", new { @ref = reference });
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionDispatch"));
    }

    public async Task DeleteArtifactAsync(long artifactId)
    {
        using var client = CreateClient();
        using var response = await client.DeleteAsync($"{RepoApi}/actions/artifacts/{artifactId}");
        await EnsureSuccessAsync(response, Loc.T("GitHub_ActionArtifactDelete"));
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
        => await DownloadRedirectToFileAsync($"{RepoApi}/actions/artifacts/{artifactId}/zip", targetPath,
            Loc.T("GitHub_ActionArtifactDownload"), progress);

    private async Task DownloadRedirectToFileAsync(
        string apiUrl, string targetPath, string action, IProgress<double>? progress)
    {
        using var client = CreateClient(false, TimeSpan.FromMinutes(10));
        using var response = await client.GetAsync(apiUrl, HttpCompletionOption.ResponseHeadersRead);
        if (response.StatusCode is not (HttpStatusCode.Found or HttpStatusCode.TemporaryRedirect
            or HttpStatusCode.MovedPermanently or HttpStatusCode.SeeOther))
        {
            await EnsureSuccessAsync(response, action);
            throw new GitException(Loc.T("GitHub_ArtifactNoRedirect"));
        }

        var location = response.Headers.Location
                       ?? throw new GitException(Loc.T("GitHub_ArtifactNoRedirect"));
        var signedUrl = location.IsAbsoluteUri ? location : new Uri(new Uri(RepoApi), location);
        using var download = ProxyService.CreateHttpClient(TimeSpan.FromMinutes(10));
        using var fileResponse = await download.GetAsync(signedUrl, HttpCompletionOption.ResponseHeadersRead);
        await EnsureSuccessAsync(fileResponse, action);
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
        => await SendJsonAsync(client, HttpMethod.Patch, url, payload);

    private static async Task<HttpResponseMessage> SendJsonAsync(
        HttpClient client, HttpMethod method, string url, object payload)
    {
        var request = new HttpRequestMessage(method, url)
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
            root.TryGetProperty("has_projects", out var pr) && pr.ValueKind == JsonValueKind.True,
            ReadTopics(root),
            root.TryGetProperty("archived", out var ar) && ar.ValueKind == JsonValueKind.True,
            JsonString(root, "visibility"));
    }

    private static IReadOnlyList<string> ReadTopics(JsonElement root)
    {
        if (!root.TryGetProperty("topics", out var topics) || topics.ValueKind != JsonValueKind.Array)
            return Array.Empty<string>();
        return topics.EnumerateArray()
            .Where(t => t.ValueKind == JsonValueKind.String)
            .Select(t => t.GetString() ?? "")
            .Where(t => t.Length > 0)
            .ToList();
    }

    private static GitHubBranchProtectionInfo ParseProtection(JsonElement root, string branch)
    {
        var approvals = 0;
        if (root.TryGetProperty("required_pull_request_reviews", out var reviews) &&
            reviews.ValueKind == JsonValueKind.Object &&
            reviews.TryGetProperty("required_approving_review_count", out var count) &&
            count.ValueKind == JsonValueKind.Number)
            approvals = count.GetInt32();
        var enforceAdmins = root.TryGetProperty("enforce_admins", out var admins) &&
                            admins.ValueKind == JsonValueKind.Object &&
                            admins.TryGetProperty("enabled", out var ae) && ae.ValueKind == JsonValueKind.True;
        var forcePush = root.TryGetProperty("allow_force_pushes", out var fp) &&
                        fp.ValueKind == JsonValueKind.Object &&
                        fp.TryGetProperty("enabled", out var fpe) && fpe.ValueKind == JsonValueKind.True;
        var deletions = root.TryGetProperty("allow_deletions", out var ad) &&
                        ad.ValueKind == JsonValueKind.Object &&
                        ad.TryGetProperty("enabled", out var ade) && ade.ValueKind == JsonValueKind.True;
        return new GitHubBranchProtectionInfo(branch, true, approvals, enforceAdmins, forcePush, deletions);
    }

    private static GitHubPullRequestListItem ParsePullRequest(JsonElement root)
    {
        var number = root.TryGetProperty("number", out var n) && n.TryGetInt32(out var nn) ? nn : 0;
        var head = root.TryGetProperty("head", out var h) ? JsonString(h, "ref") : "";
        var baseBranch = root.TryGetProperty("base", out var b) ? JsonString(b, "ref") : "";
        var user = root.TryGetProperty("user", out var u) ? JsonString(u, "login") : "";
        var sha = root.TryGetProperty("head", out var hs) ? JsonString(hs, "sha") : "";
        var comments = root.TryGetProperty("comments", out var c) && c.TryGetInt32(out var cc) ? cc : 0;
        var additions = root.TryGetProperty("additions", out var a) && a.TryGetInt32(out var aa) ? aa : 0;
        var deletions = root.TryGetProperty("deletions", out var d) && d.TryGetInt32(out var dd) ? dd : 0;
        var files = root.TryGetProperty("changed_files", out var f) && f.TryGetInt32(out var ff) ? ff : 0;
        var merged = root.TryGetProperty("merged", out var m) && m.ValueKind == JsonValueKind.True;
        if (!merged)
            merged = root.TryGetProperty("merged_at", out var ma) && ma.ValueKind == JsonValueKind.String;
        return new GitHubPullRequestListItem(
            number, JsonString(root, "title"), JsonString(root, "state"),
            root.TryGetProperty("draft", out var dr) && dr.ValueKind == JsonValueKind.True, merged,
            JsonString(root, "html_url"), head, baseBranch, user, JsonString(root, "body"),
            JsonString(root, "updated_at"), JsonString(root, "mergeable_state"), comments,
            additions, deletions, files, sha);
    }

    private static GitHubIssueInfo ParseIssue(JsonElement root)
    {
        var number = root.TryGetProperty("number", out var n) && n.TryGetInt32(out var nn) ? nn : 0;
        var labels = new List<string>();
        if (root.TryGetProperty("labels", out var ls) && ls.ValueKind == JsonValueKind.Array)
        {
            foreach (var label in ls.EnumerateArray())
            {
                var name = JsonString(label, "name");
                if (name.Length > 0) labels.Add(name);
            }
        }
        var assignees = new List<string>();
        if (root.TryGetProperty("assignees", out var at) && at.ValueKind == JsonValueKind.Array)
        {
            foreach (var assignee in at.EnumerateArray())
            {
                var login = JsonString(assignee, "login");
                if (login.Length > 0) assignees.Add(login);
            }
        }
        var milestone = "";
        if (root.TryGetProperty("milestone", out var ms) && ms.ValueKind == JsonValueKind.Object)
            milestone = JsonString(ms, "title");
        var comments = root.TryGetProperty("comments", out var c) && c.TryGetInt32(out var cc) ? cc : 0;
        var user = root.TryGetProperty("user", out var u) ? JsonString(u, "login") : "";
        return new GitHubIssueInfo(
            number, JsonString(root, "title"), JsonString(root, "state"), JsonString(root, "html_url"),
            user, JsonString(root, "body"), JsonString(root, "updated_at"), labels, assignees, milestone, comments);
    }

    private static GitHubReleaseDetail ParseReleaseDetail(JsonElement root)
    {
        var assets = new List<GitHubReleaseAssetInfo>();
        if (root.TryGetProperty("assets", out var list) && list.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in list.EnumerateArray())
                assets.Add(ParseReleaseAsset(item));
        }
        return new GitHubReleaseDetail(
            root.TryGetProperty("id", out var id) && id.TryGetInt64(out var i) ? i : 0,
            JsonString(root, "tag_name"), JsonString(root, "name"), JsonString(root, "body"),
            root.TryGetProperty("draft", out var d) && d.ValueKind == JsonValueKind.True,
            root.TryGetProperty("prerelease", out var p) && p.ValueKind == JsonValueKind.True,
            JsonString(root, "html_url"), assets);
    }

    private static GitHubReleaseAssetInfo ParseReleaseAsset(JsonElement root)
    {
        var id = root.TryGetProperty("id", out var i) && i.TryGetInt64(out var ii) ? ii : 0;
        var size = root.TryGetProperty("size", out var s) && s.TryGetInt64(out var ss) ? ss : 0;
        var downloads = root.TryGetProperty("download_count", out var dc) && dc.TryGetInt32(out var d) ? d : 0;
        return new GitHubReleaseAssetInfo(
            id, JsonString(root, "name"), size, downloads, JsonString(root, "content_type"),
            JsonString(root, "browser_download_url"));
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

