using System.IO;
using System.Linq;
using LibGit2Sharp;
using LibGit2Sharp.Handlers;

namespace MGit.Windows.Services;

// ───────────────────────── 数据模型 ─────────────────────────

/// <summary>工作区/暂存区中的一个改动条目。</summary>
public sealed record ChangeItem(string Path, string StatusLabel, bool Staged, bool Untracked);

/// <summary>历史列表中的一条提交。</summary>
public sealed record CommitItem(string Sha, string ShortSha, string Summary, string Author, string When, string Refs);

/// <summary>提交中的一个文件改动（含 unified diff 文本）。</summary>
public sealed record FileChange(string Path, string StatusLabel, int Added, int Deleted, string Patch);

public sealed record CommitDetail(string Sha, string Message, string Author, string When, string Parents,
    IReadOnlyList<FileChange> Files);

public sealed record BranchItem(string FriendlyName, string TipSha, string TipSummary, bool IsRemote,
    bool IsCurrent, string Upstream);

public sealed record RemoteItem(string Name, string Url, string PushUrl);

/// <summary>仓库顶部的状态栏快照。</summary>
public sealed record RepoSnapshot(string Path, string Branch, int Ahead, int Behind, bool Detached, bool HasUpstream);

/// <summary>可预期的业务错误（用于给用户看友好提示，而不是抛原始 libgit2 报错）。</summary>
public sealed class GitException : Exception
{
    public GitException(string message, Exception? inner = null) : base(message, inner) { }
}

// ───────────────────────── 服务层 ─────────────────────────

/// <summary>
/// Git 操作门面。对应 MGit 里基于 JGit 的那一层：所有页面只跟这里打交道。
/// 这里是单例 + 单仓库模型（MGit 也是"当前打开一个仓库"的交互）。
/// </summary>
public sealed class GitService
{
    private Repository? _repo;

    public static GitService Current { get; } = new();

    public Repository Repo => _repo ?? throw new GitException("还没有打开任何仓库");
    public bool IsOpen => _repo is not null;
    public string? RepoPath { get; private set; }

    // ── 仓库的打开/创建/克隆 ────────────────────────────────

    /// <summary>是否是一个可用的 git 仓库（含工作区）。</summary>
    public static bool IsRepository(string path)
    {
        try { return Repository.IsValid(path); }
        catch { return false; }
    }

    public void Open(string path)
    {
        var repo = new Repository(path);
        _repo?.Dispose();
        _repo = repo;
        RepoPath = repo.Info.WorkingDirectory is { Length: > 0 } wd
            ? Path.TrimEndingDirectorySeparator(wd)
            : Path.TrimEndingDirectorySeparator(repo.Info.Path);
        AppSettings.Current.AddRecent(RepoPath);
        AppSettings.Current.AddManaged(RepoPath);
    }

    public void Close()
    {
        _repo?.Dispose();
        _repo = null;
        RepoPath = null;
    }

    public string Init(string path)
    {
        Directory.CreateDirectory(path);
        Repository.Init(path);
        Open(path);
        return RepoPath!;
    }

    /// <summary>克隆远程仓库；progress 用来把对象进度回传给界面。</summary>
    public string Clone(string url, string targetDir, IProgress<string>? progress = null, IProgress<double>? percent = null)
    {
        if (string.IsNullOrWhiteSpace(url)) throw new GitException("请填写远程仓库地址");
        if (string.IsNullOrWhiteSpace(targetDir)) throw new GitException("请选择克隆到哪个目录");
        if (Directory.Exists(targetDir) && Directory.EnumerateFileSystemEntries(targetDir).Any())
            throw new GitException($"目标目录非空：{targetDir}");

        if (GitCli.LooksSsh(url))
        {
            try { GitCli.Clone(url, targetDir, line => progress?.Report(line)); }
            catch (GitException) { throw; }
            Open(targetDir);
            return RepoPath!;
        }

        try
        {
            // CloneOptions 只暴露只读的 FetchOptions，凭据和进度回调挂在这个实例上
            var options = new CloneOptions { IsBare = false };
            options.FetchOptions.CredentialsProvider = CredentialFactory.Provider();
            options.FetchOptions.OnTransferProgress = tp =>
            {
                if (tp.TotalObjects > 0)
                    percent?.Report(tp.ReceivedObjects * 100.0 / tp.TotalObjects);
                progress?.Report($"已接收对象 {tp.ReceivedObjects}/{tp.TotalObjects}");
                return true;
            };
            Repository.Clone(url, targetDir, options);
        }
        catch (LibGit2SharpException ex)
        {
            throw new GitException("克隆失败：" + ex.Message, ex);
        }

        Open(targetDir);
        return RepoPath!;
    }

    // ── 状态与暂存区 ───────────────────────────────────────

    public (List<ChangeItem> Staged, List<ChangeItem> Unstaged) Status()
    {
        var staged = new List<ChangeItem>();
        var unstaged = new List<ChangeItem>();
        var status = Repo.RetrieveStatus(new StatusOptions
        {
            IncludeUntracked = true,
            RecurseUntrackedDirs = true,
            IncludeIgnored = false
        });

        foreach (var entry in status)
        {
            var state = entry.State;
            if (state == FileStatus.Unaltered || state == FileStatus.Ignored) continue;

            var stagedFlag = HasIndexFlag(state);
            var workdirFlag = HasWorkdirFlag(state);

            if (stagedFlag)
                staged.Add(new ChangeItem(entry.FilePath, MapFileStatus(state, true), true, false));
            if (workdirFlag)
                unstaged.Add(new ChangeItem(entry.FilePath, MapFileStatus(state, false), false,
                    state.HasFlag(FileStatus.NewInWorkdir)));
        }

        return (staged, unstaged);
    }

    private static bool HasIndexFlag(FileStatus s) =>
        s.HasFlag(FileStatus.NewInIndex) || s.HasFlag(FileStatus.ModifiedInIndex) ||
        s.HasFlag(FileStatus.DeletedFromIndex) || s.HasFlag(FileStatus.RenamedInIndex) ||
        s.HasFlag(FileStatus.TypeChangeInIndex) || s.HasFlag(FileStatus.Conflicted);

    private static bool HasWorkdirFlag(FileStatus s) =>
        s.HasFlag(FileStatus.NewInWorkdir) || s.HasFlag(FileStatus.ModifiedInWorkdir) ||
        s.HasFlag(FileStatus.DeletedFromWorkdir) || s.HasFlag(FileStatus.RenamedInWorkdir) ||
        s.HasFlag(FileStatus.TypeChangeInWorkdir);

    private static string MapFileStatus(FileStatus s, bool index)
    {
        if (s.HasFlag(FileStatus.Conflicted)) return "冲突";
        if (index)
        {
            if (s.HasFlag(FileStatus.NewInIndex)) return "新增";
            if (s.HasFlag(FileStatus.DeletedFromIndex)) return "删除";
            if (s.HasFlag(FileStatus.RenamedInIndex)) return "重命名";
            if (s.HasFlag(FileStatus.TypeChangeInIndex)) return "类型变更";
            return "修改";
        }
        if (s.HasFlag(FileStatus.NewInWorkdir)) return "未跟踪";
        if (s.HasFlag(FileStatus.DeletedFromWorkdir)) return "已删除";
        if (s.HasFlag(FileStatus.RenamedInWorkdir)) return "重命名";
        if (s.HasFlag(FileStatus.TypeChangeInWorkdir)) return "类型变更";
        return "修改";
    }

    public void Stage(IEnumerable<string> paths)
    {
        var list = paths.ToList();
        if (list.Count == 0) throw new GitException("没有选中任何文件");
        try { Commands.Stage(Repo, list); }
        catch (LibGit2SharpException ex) { throw new GitException("暂存失败：" + ex.Message, ex); }
    }

    public void Unstage(IEnumerable<string> paths)
    {
        var list = paths.ToList();
        if (list.Count == 0) throw new GitException("没有选中任何文件");
        try { Commands.Unstage(Repo, list); }
        catch (LibGit2SharpException ex) { throw new GitException("取消暂存失败：" + ex.Message, ex); }
    }

    /// <summary>丢弃改动：已跟踪文件回到 HEAD 版本，未跟踪文件直接删除。</summary>
    public void Discard(IEnumerable<ChangeItem> items)
    {
        var list = items.ToList();
        if (list.Count == 0) throw new GitException("没有选中任何文件");
        try
        {
            var tracked = list.Where(i => !i.Untracked).Select(i => i.Path).ToList();
            if (tracked.Count > 0)
                Repo.CheckoutPaths("HEAD", tracked, new CheckoutOptions { CheckoutModifiers = CheckoutModifiers.Force });

            foreach (var item in list.Where(i => i.Untracked))
            {
                var full = Path.Combine(RepoPath!, item.Path.Replace('/', '\\'));
                if (File.Exists(full)) File.Delete(full);
            }
        }
        catch (LibGit2SharpException ex) { throw new GitException("丢弃改动失败：" + ex.Message, ex); }
    }

    // ── 差异 ───────────────────────────────────────────────

    private Tree? HeadTree => Repo.Head.Tip?.Tree;

    /// <summary>单个文件的 unified diff。staged=true 看暂存区 vs HEAD，否则看工作区 vs 暂存区。</summary>
    public string DiffForPath(string path, bool staged, bool untracked)
    {
        try
        {
            if (untracked)
                return ReadUntrackedAsDiff(path);

            if (staged && HeadTree is null)
                return "（该仓库还没有提交，暂存内容将在首次提交时写出）";

            Patch patch = staged
                ? Repo.Diff.Compare<Patch>(HeadTree, DiffTargets.Index, new[] { path })
                : Repo.Diff.Compare<Patch>(new[] { path });

            var text = string.Join("\n", patch.Select(p => p.Patch));
            return string.IsNullOrEmpty(text) ? "（无文本差异，可能是二进制文件或仅属性变更）" : text;
        }
        catch (Exception ex)
        {
            return $"（无法生成差异：{ex.Message}）";
        }
    }

    private string ReadUntrackedAsDiff(string path)
    {
        var full = Path.Combine(RepoPath!, path.Replace('/', '\\'));
        if (!File.Exists(full)) return "（文件不存在）";
        try
        {
            var lines = File.ReadLines(full).Take(300).Select(l => "+" + l).ToList();
            return $"--- /dev/null\n+++ b/{path}\n" + string.Join("\n", lines);
        }
        catch (Exception ex) { return $"（无法读取文件：{ex.Message}）"; }
    }

    // ── 提交 ───────────────────────────────────────────────

    public string Commit(string message)
    {
        if (string.IsNullOrWhiteSpace(message)) throw new GitException("提交信息不能为空");

        var (name, email) = AppSettings.Current.EffectiveSignature();
        var sig = new Signature(name, email, DateTimeOffset.Now);

        var status = Repo.RetrieveStatus(new StatusOptions { IncludeUntracked = true });
        if (!status.Any(e => HasIndexFlag(e.State)))
            throw new GitException("暂存区是空的，请先暂存要提交的文件");

        if (Repo.Info.CurrentOperation != CurrentOperation.None)
            throw new GitException("仓库正处于合并/拣选等中间状态，请先处理冲突");

        try
        {
            var commit = Repo.Commit(message, sig, sig, new CommitOptions());
            return commit.Sha;
        }
        catch (LibGit2SharpException ex) { throw new GitException("提交失败：" + ex.Message, ex); }
    }

    // ── 历史 ───────────────────────────────────────────────

    public List<CommitItem> Log(int take = 200)
    {
        // Commit 上没有 Refs 属性，改为先扫一遍 refs 建 sha → 标签映射
        var refMap = BuildRefMap();
        var list = new List<CommitItem>();
        foreach (var c in Repo.Commits.Take(take))
        {
            list.Add(new CommitItem(
                c.Sha,
                c.Sha.Substring(0, Math.Min(8, c.Sha.Length)),
                FirstLine(c.MessageShort),
                c.Author.Name,
                c.Author.When.ToLocalTime().ToString("yyyy-MM-dd HH:mm"),
                refMap.TryGetValue(c.Sha, out var labels) ? string.Join(" · ", labels) : ""));
        }
        return list;
    }

    private Dictionary<string, List<string>> BuildRefMap()
    {
        var map = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in Repo.Refs)
        {
            if (r is not DirectReference direct) continue;
            var target = direct.TargetIdentifier;
            if (string.IsNullOrEmpty(target)) continue;

            string? label = null;
            if (r.CanonicalName.StartsWith("refs/heads/", StringComparison.Ordinal))
                label = r.CanonicalName["refs/heads/".Length..];
            else if (r.CanonicalName.StartsWith("refs/remotes/", StringComparison.Ordinal))
                label = r.CanonicalName["refs/remotes/".Length..];
            else if (r.CanonicalName.StartsWith("refs/tags/", StringComparison.Ordinal))
                label = r.CanonicalName["refs/tags/".Length..];
            if (label is null) continue;

            if (!map.TryGetValue(target, out var labels))
                map[target] = labels = new List<string>();
            if (!labels.Contains(label)) labels.Add(label);
        }
        return map;
    }

    private static string FirstLine(string s) => s.Replace("\r", "").Split('\n')[0].Trim();

    public CommitDetail Detail(string sha)
    {
        Commit? c;
        try { c = Repo.Lookup<Commit>(sha); }
        catch (Exception ex) { throw new GitException("读取提交失败：" + ex.Message, ex); }
        if (c is null) throw new GitException("找不到该提交");

        var files = new List<FileChange>();
        Patch patch;

        var parent = c.Parents.FirstOrDefault();
        if (parent is null)
        {
            // 根提交：与空树比较，libgit2 允许 oldTree 为 null
            patch = Repo.Diff.Compare<Patch>(null, c.Tree);
        }
        else
        {
            patch = Repo.Diff.Compare<Patch>(parent.Tree, c.Tree);
        }

        foreach (var p in patch)
        {
            files.Add(new FileChange(p.Path, MapChangeKind(p.Status), p.LinesAdded, p.LinesDeleted, p.Patch));
        }

        var parents = c.Parents.Any() ? string.Join(" ", c.Parents.Select(p => p.Sha[..Math.Min(8, p.Sha.Length)])) : "（根提交）";
        return new CommitDetail(
            c.Sha,
            c.Message.TrimEnd(),
            $"{c.Author.Name} <{c.Author.Email}>",
            c.Author.When.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"),
            parents,
            files);
    }

    private static string MapChangeKind(ChangeKind kind) => kind switch
    {
        ChangeKind.Added => "新增",
        ChangeKind.Deleted => "删除",
        ChangeKind.Modified => "修改",
        ChangeKind.Renamed => "重命名",
        ChangeKind.Copied => "复制",
        ChangeKind.TypeChanged => "类型变更",
        ChangeKind.Conflicted => "冲突",
        _ => kind.ToString()
    };

    // ── 分支 ───────────────────────────────────────────────

    public List<BranchItem> Branches()
    {
        var list = new List<BranchItem>();
        foreach (var b in Repo.Branches)
        {
            var tip = b.Tip;
            list.Add(new BranchItem(
                b.FriendlyName,
                tip is null ? "-" : tip.Sha[..Math.Min(8, tip.Sha.Length)],
                tip is null ? "（空分支）" : FirstLine(tip.MessageShort),
                b.IsRemote,
                b.IsCurrentRepositoryHead,
                b.TrackedBranch?.FriendlyName ?? ""));
        }
        // 本地在上、远程在下，按名称排序
        return list.OrderBy(b => b.IsRemote).ThenBy(b => b.FriendlyName, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public string CurrentBranchName => Repo.Head.FriendlyName;

    public void CreateBranch(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new GitException("分支名不能为空");
        if (Repo.Branches[name] is not null) throw new GitException($"分支已存在：{name}");
        var tip = Repo.Head.Tip ?? throw new GitException("当前分支还没有提交，无法创建新分支");
        try { Repo.Branches.Add(name, tip); }
        catch (LibGit2SharpException ex) { throw new GitException("创建分支失败：" + ex.Message, ex); }
    }

    public string Checkout(string friendlyName)
    {
        var branch = Repo.Branches[friendlyName] ?? throw new GitException($"找不到分支：{friendlyName}");

        try
        {
            if (branch.IsRemote)
            {
                // 远程分支 → 建本地跟踪分支再切换（对应 MGit 的 "检出远程分支"
                var localName = branch.FriendlyName;
                var remotePrefix = branch.RemoteName + "/";
                if (localName.StartsWith(remotePrefix, StringComparison.OrdinalIgnoreCase))
                    localName = localName.Substring(remotePrefix.Length);
                var existing = Repo.Branches[localName];
                if (existing is null)
                {
                    var local = Repo.Branches.Add(localName, branch.Tip);
                    // Branch 的跟踪信息是只读的，必须通过 Branches.Update 设置上游
                    Repo.Branches.Update(local,
                        b => b.Remote = branch.RemoteName ?? "origin",
                        b => b.UpstreamBranch = branch.CanonicalName);
                }
                branch = Repo.Branches[localName] ?? branch;
            }

            Commands.Checkout(Repo, branch);
            return Repo.Head.FriendlyName;
        }
        catch (CheckoutConflictException ex)
        {
            throw new GitException("本地改动与目标分支冲突，请先提交或暂存改动：" + ex.Message, ex);
        }
        catch (LibGit2SharpException ex) { throw new GitException("切换分支失败：" + ex.Message, ex); }
    }

    public void DeleteBranch(string friendlyName)
    {
        var branch = Repo.Branches[friendlyName] ?? throw new GitException($"找不到分支：{friendlyName}");
        if (branch.IsCurrentRepositoryHead) throw new GitException("不能删除当前分支");
        try
        {
            Repo.Branches.Remove(branch);
        }
        catch (LibGit2SharpException ex) { throw new GitException("删除分支失败：" + ex.Message, ex); }
    }

    public string Merge(string friendlyName)
    {
        var branch = Repo.Branches[friendlyName] ?? throw new GitException($"找不到分支：{friendlyName}");
        var (name, email) = AppSettings.Current.EffectiveSignature();
        var sig = new Signature(name, email, DateTimeOffset.Now);
        try
        {
            var result = Repo.Merge(branch, sig, new MergeOptions
            {
                FastForwardStrategy = FastForwardStrategy.Default,
                MergeFileFavor = MergeFileFavor.Normal
            });
            return result.Status switch
            {
                MergeStatus.UpToDate => "已经是最新，无需合并",
                MergeStatus.FastForward => "快进合并完成",
                MergeStatus.NonFastForward => "合并完成（产生了合并提交）",
                MergeStatus.Conflicts => "存在冲突，请在“变更”页解决后提交",
                _ => result.Status.ToString()
            };
        }
        catch (LibGit2SharpException ex) { throw new GitException("合并失败：" + ex.Message, ex); }
    }

    public string CherryPick(string sha)
    {
        var commit = Repo.Lookup<Commit>(sha) ?? throw new GitException("找不到该提交");
        var (name, email) = AppSettings.Current.EffectiveSignature();
        try
        {
            var result = Repo.CherryPick(commit, new Signature(name, email, DateTimeOffset.Now));
            return result.Status == CherryPickStatus.Conflicts
                ? "拣选产生冲突，请手动解决"
                : $"拣选完成 {result.Commit?.Sha[..8]}";
        }
        catch (LibGit2SharpException ex) { throw new GitException("拣选失败：" + ex.Message, ex); }
    }

    // ── 远程 ───────────────────────────────────────────────

    public List<RemoteItem> Remotes()
    {
        var list = new List<RemoteItem>();
        foreach (var r in Repo.Network.Remotes)
            list.Add(new RemoteItem(r.Name, r.Url, r.PushUrl ?? r.Url));
        return list;
    }

    public void AddRemote(string name, string url)
    {
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(url))
            throw new GitException("远程名称和地址都必须填写");
        try { Repo.Network.Remotes.Add(name, url); }
        catch (LibGit2SharpException ex) { throw new GitException("添加远程失败：" + ex.Message, ex); }
    }

    public void RemoveRemote(string name)
    {
        var remote = Repo.Network.Remotes[name] ?? throw new GitException($"找不到远程：{name}");
        try { Repo.Network.Remotes.Remove(remote.Name); }
        catch (LibGit2SharpException ex) { throw new GitException("删除远程失败：" + ex.Message, ex); }
    }

    public void Fetch(string remoteName, IProgress<string>? progress = null)
    {
        var remote = Repo.Network.Remotes[remoteName] ?? throw new GitException($"找不到远程：{remoteName}");

        if (GitCli.LooksSsh(remote.Url))
        {
            GitCli.Run(RepoPath, new[] { "fetch", remote.Name, "--prune" }, line => progress?.Report(line));
            return;
        }

        try
        {
            Repo.Network.Fetch(remote.Name, remote.FetchRefSpecs.Select(r => r.Specification),
                new FetchOptions
                {
                    CredentialsProvider = CredentialFactory.Provider(),
                    Prune = true,
                    TagFetchMode = TagFetchMode.Auto,
                    OnTransferProgress = tp =>
                    {
                        if (tp.TotalObjects > 0) progress?.Report($"{remoteName}: {tp.ReceivedObjects}/{tp.TotalObjects}");
                        return true;
                    }
                });
        }
        catch (LibGit2SharpException ex) { throw new GitException($"拉取远程 {remoteName} 失败：" + ex.Message, ex); }
    }

    public string Pull()
    {
        var head = Repo.Head;
        if (!head.IsTracking) throw new GitException("当前分支没有设置上游分支，无法 pull");

        // SSH 远程交给系统 git，libgit2 的托管层没有 SSH 私钥凭据
        var trackingRemote = head.TrackedBranch?.RemoteName;
        if (trackingRemote is not null && Repo.Network.Remotes[trackingRemote] is { } remote &&
            GitCli.LooksSsh(remote.Url))
        {
            GitCli.Run(RepoPath, new[] { "pull" }, line => { });
            return "已通过系统 git 完成 pull";
        }

        var (name, email) = AppSettings.Current.EffectiveSignature();

        try
        {
            var result = Commands.Pull(Repo, new Signature(name, email, DateTimeOffset.Now), new PullOptions
            {
                FetchOptions = new FetchOptions { CredentialsProvider = CredentialFactory.Provider(), Prune = true },
                MergeOptions = new MergeOptions { FastForwardStrategy = FastForwardStrategy.Default }
            });
            return result.Status switch
            {
                MergeStatus.UpToDate => "已经是最新",
                MergeStatus.FastForward => "快进更新完成",
                MergeStatus.NonFastForward => "合并完成（产生了合并提交）",
                MergeStatus.Conflicts => "存在冲突，请在“变更”页解决",
                _ => result.Status.ToString()
            };
        }
        catch (LibGit2SharpException ex) { throw new GitException("pull 失败：" + ex.Message, ex); }
    }

    public string Push()
    {
        var head = Repo.Head;
        if (!head.IsTracking) throw new GitException("当前分支没有设置上游分支，无法 push");

        var trackingRemote = head.TrackedBranch?.RemoteName;
        if (trackingRemote is not null && Repo.Network.Remotes[trackingRemote] is { } remote &&
            GitCli.LooksSsh(remote.Url))
        {
            GitCli.Run(RepoPath, new[] { "push" }, line => { });
            return "已通过系统 git 完成 push";
        }

        try
        {
            Repo.Network.Push(head, new PushOptions { CredentialsProvider = CredentialFactory.Provider() });
            return $"已推送到 {head.TrackedBranch?.FriendlyName ?? "上游"}";
        }
        catch (LibGit2SharpException ex) { throw new GitException("push 失败：" + ex.Message, ex); }
    }

    // ── 状态栏快照 ─────────────────────────────────────────

    public RepoSnapshot Snapshot()
    {
        var head = Repo.Head;
        var ahead = head.TrackingDetails.AheadBy ?? 0;
        var behind = head.TrackingDetails.BehindBy ?? 0;
        var detached = Repo.Info.IsHeadDetached;
        var hasUpstream = !detached && head.TrackedBranch is not null;
        var name = detached ? $"（游离 HEAD {head.Tip?.Sha[..Math.Min(8, head.Tip?.Sha.Length ?? 0)]}）" : head.FriendlyName;
        return new RepoSnapshot(RepoPath ?? "", name, ahead, behind, detached, hasUpstream);
    }
}

/// <summary>凭据来源：HTTPS 账号 / token（libgit2 0.32 只支持用户名密码类凭据）。</summary>
internal static class CredentialFactory
{
    public static CredentialsHandler Provider() => (url, usernameFromUrl, types) =>
    {
        var s = AppSettings.Current;

        if (!string.IsNullOrEmpty(s.Username) || !string.IsNullOrEmpty(s.Password))
        {
            // 只填 token 时，GitHub 接受任意用户名；这里统一回落到 "x-access-token"
            var user = !string.IsNullOrWhiteSpace(s.Username)
                ? s.Username
                : !string.IsNullOrWhiteSpace(usernameFromUrl) ? usernameFromUrl : "x-access-token";
            return new UsernamePasswordCredentials { Username = user, Password = s.Password };
        }

        return new DefaultCredentials();
    };
}
