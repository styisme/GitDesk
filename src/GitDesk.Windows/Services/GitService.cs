using System.IO;
using System.Linq;
using LibGit2Sharp;
using LibGit2Sharp.Handlers;

namespace GitDesk.Windows.Services;

// ───────────────────────── 数据模型 ─────────────────────────

/// <summary>工作区/暂存区中的一个改动条目。</summary>
public sealed record ChangeItem(string Path, string StatusLabel, bool Staged, bool Untracked);

/// <summary>历史列表中的一条提交。</summary>
public sealed record CommitItem(string Sha, string ShortSha, string Summary, string Author, string When, string Refs);

/// <summary>提交中的一个文件改动（含 unified diff 文本）。</summary>
public sealed record FileChange(string Path, string StatusLabel, int Added, int Deleted, string Patch);

public sealed record ConflictFile(string Path, string OursText, string TheirsText,
    bool HasOurs, bool HasTheirs, bool IsBinary);

public sealed record CommitDetail(string Sha, string Message, string Author, string When, string Parents,
    IReadOnlyList<FileChange> Files);

public sealed record BranchItem(string FriendlyName, string TipSha, string TipSummary, bool IsRemote,
    bool IsCurrent, string Upstream);

public sealed record RemoteItem(string Name, string Url, string PushUrl);

/// <summary>储藏列表中的一条记录。Index 是 stash@{n} 里的 n。</summary>
public sealed record StashItem(int Index, string Label, string Message, string When);

/// <summary>标签列表中的一条记录。</summary>
public sealed record TagItem(string Name, string TargetSha, string Summary, bool Annotated);

/// <summary>仓库当前的中间操作（merge / cherry-pick / revert 等）与冲突数量。</summary>
public sealed record OperationState(string Kind, string Label, int Conflicts)
{
    public bool Active => Kind.Length > 0;
}

/// <summary>工作区 diff 中的一个 hunk，供“逐块暂存”选择。</summary>
public sealed record DiffHunk(int Index, string Header, string Body, int Added, int Removed)
{
    public string Preview => Header + "\n" + Body;
}

/// <summary>hunk 内的一行，Kind 为 ' ' / '+' / '-' / '\\'；IsSelected 用于逐行暂存。</summary>
public sealed class DiffLine(int index, char kind, string text, int oldLine, int newLine)
{
    public int Index { get; } = index;
    public char Kind { get; } = kind;
    public string Text { get; } = text;
    public int OldLine { get; } = oldLine;
    public int NewLine { get; } = newLine;
    public bool IsChange => Kind is '+' or '-';
    public bool IsSelected { get; set; } = kind is '+' or '-';
    public string Prefix => Kind == ' ' ? "" : Kind.ToString();
}

/// <summary>reflog 中的一条 HEAD 移动记录。</summary>
public sealed record ReflogItem(string Sha, string ShortSha, string Message, string When);

/// <summary>blame 结果中的一行。</summary>
public sealed record BlameLine(int Line, string Sha, string ShortSha, string Author, string When, string Text);

/// <summary>仓库顶部的状态栏快照。</summary>
public sealed record RepoSnapshot(string Path, string Branch, int Ahead, int Behind, bool Detached, bool HasUpstream);

/// <summary>可预期的业务错误（用于给用户看友好提示，而不是抛原始 libgit2 报错）。</summary>
public sealed class GitException : Exception
{
    public GitException(string message, Exception? inner = null) : base(message, inner) { }
}

// ───────────────────────── 服务层 ─────────────────────────

/// <summary>
/// Git 操作门面：所有页面只跟这里打交道。
/// 单例 + 单仓库模型，同一时间打开一个仓库。
/// </summary>
public sealed class GitService
{
    private Repository? _repo;

    public static GitService Current { get; } = new();

    public Repository Repo => _repo ?? throw new GitException(Loc.T("Git_NoRepo"));
    public bool IsOpen => _repo is not null;
    public string? RepoPath { get; private set; }
    public bool HasHead => _repo?.Head.Tip is not null;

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

    /// <summary>外部 Git 改过索引后，重建 LibGit2Sharp 句柄，避免读到过期缓存。</summary>
    public void RefreshRepository()
    {
        if (RepoPath is null) return;
        var repo = new Repository(RepoPath);
        _repo?.Dispose();
        _repo = repo;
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
        if (string.IsNullOrWhiteSpace(url)) throw new GitException(Loc.T("Git_CloneUrlRequired"));
        if (string.IsNullOrWhiteSpace(targetDir)) throw new GitException(Loc.T("Git_CloneDirRequired"));
        if (Directory.Exists(targetDir) && Directory.EnumerateFileSystemEntries(targetDir).Any())
            throw new GitException(Loc.F("Git_TargetNotEmpty", targetDir));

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
            ProxyService.Apply(options.FetchOptions);
            options.FetchOptions.OnTransferProgress = tp =>
            {
                if (tp.TotalObjects > 0)
                    percent?.Report(tp.ReceivedObjects * 100.0 / tp.TotalObjects);
                progress?.Report(Loc.F("Git_ReceiveObjects", tp.ReceivedObjects, tp.TotalObjects));
                return true;
            };
            Repository.Clone(url, targetDir, options);
        }
        catch (LibGit2SharpException ex)
        {
            throw new GitException(Loc.F("Git_CloneFailed", ex.Message), ex);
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
        if (s.HasFlag(FileStatus.Conflicted)) return Loc.T("Git_Status_Conflict");
        if (index)
        {
            if (s.HasFlag(FileStatus.NewInIndex)) return Loc.T("Git_Status_Added");
            if (s.HasFlag(FileStatus.DeletedFromIndex)) return Loc.T("Git_Status_Deleted");
            if (s.HasFlag(FileStatus.RenamedInIndex)) return Loc.T("Git_Status_Renamed");
            if (s.HasFlag(FileStatus.TypeChangeInIndex)) return Loc.T("Git_Status_TypeChanged");
            return Loc.T("Git_Status_Modified");
        }
        if (s.HasFlag(FileStatus.NewInWorkdir)) return Loc.T("Git_Status_Untracked");
        if (s.HasFlag(FileStatus.DeletedFromWorkdir)) return Loc.T("Git_Status_DeletedWorkdir");
        if (s.HasFlag(FileStatus.RenamedInWorkdir)) return Loc.T("Git_Status_Renamed");
        if (s.HasFlag(FileStatus.TypeChangeInWorkdir)) return Loc.T("Git_Status_TypeChanged");
        return Loc.T("Git_Status_Modified");
    }

    public void Stage(IEnumerable<string> paths)
    {
        var list = paths.ToList();
        if (list.Count == 0) throw new GitException(Loc.T("Git_NoFiles"));
        try { Commands.Stage(Repo, list); }
        catch (LibGit2SharpException ex) { throw new GitException(Loc.F("Git_StageFailed", ex.Message), ex); }
    }

    public void Unstage(IEnumerable<string> paths)
    {
        var list = paths.ToList();
        if (list.Count == 0) throw new GitException(Loc.T("Git_NoFiles"));
        try { Commands.Unstage(Repo, list); }
        catch (LibGit2SharpException ex) { throw new GitException(Loc.F("Git_UnstageFailed", ex.Message), ex); }
    }

    /// <summary>丢弃改动：已跟踪文件回到 HEAD 版本，未跟踪文件直接删除。</summary>
    public void Discard(IEnumerable<ChangeItem> items)
    {
        var list = items.ToList();
        if (list.Count == 0) throw new GitException(Loc.T("Git_NoFiles"));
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
        catch (LibGit2SharpException ex) { throw new GitException(Loc.F("Git_DiscardFailed", ex.Message), ex); }
    }

    // ── 差异 ───────────────────────────────────────────────

    private Tree? HeadTree => Repo.Head.Tip?.Tree;

    /// <summary>单个文件的 unified diff。staged=true 看暂存区 vs HEAD，否则看工作区 vs 暂存区。</summary>
    public string DiffForPath(string path, bool staged, bool untracked, bool ignoreWhitespace = false)
    {
        try
        {
            if (untracked)
                return ReadUntrackedAsDiff(path);

            if (staged && HeadTree is null)
                return Loc.T("Git_UnbornDiff");

            if (ignoreWhitespace && GitEnvironment.IsAvailable)
            {
                var args = staged
                    ? new[] { "diff", "--cached", "--no-color", "-w", "--", path }
                    : new[] { "diff", "--no-color", "-w", "--", path };
                return GitCli.Run(RepoPath, args);
            }

            Patch patch = staged
                ? Repo.Diff.Compare<Patch>(HeadTree, DiffTargets.Index, new[] { path })
                : Repo.Diff.Compare<Patch>(new[] { path });

            var text = string.Join("\n", patch.Select(p => p.Patch));
            return string.IsNullOrEmpty(text) ? Loc.T("Git_NoTextDiff") : text;
        }
        catch (Exception ex)
        {
            return Loc.F("Git_DiffError", ex.Message);
        }
    }

    /// <summary>某个提交里单文件的 diff；ignoreWhitespace 走系统 Git。</summary>
    public string DiffForCommit(string sha, string path, bool ignoreWhitespace = false)
    {
        var c = Repo.Lookup<Commit>(sha) ?? throw new GitException(Loc.T("Git_CommitNotFound"));
        var parent = c.Parents.FirstOrDefault();
        if (ignoreWhitespace && GitEnvironment.IsAvailable)
        {
            var args = parent is null
                ? new[] { "show", "--format=", "--no-color", "-w", sha, "--", path }
                : new[] { "diff", "--no-color", "-w", parent.Sha, sha, "--", path };
            return GitCli.Run(RepoPath, args);
        }

        var patch = parent is null
            ? Repo.Diff.Compare<Patch>(null, c.Tree, new[] { path })
            : Repo.Diff.Compare<Patch>(parent.Tree, c.Tree, new[] { path });
        var text = string.Join("\n", patch.Select(p => p.Patch));
        return string.IsNullOrEmpty(text) ? Loc.T("Git_NoTextDiff") : text;
    }

    public static bool IsImagePath(string path)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        return ext is ".png" or ".jpg" or ".jpeg" or ".gif" or ".bmp" or ".ico" or ".webp";
    }

    private static byte[]? BlobBytes(Blob? blob)
    {
        if (blob is null) return null;
        using var stream = blob.GetContentStream();
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    private byte[]? TreeBytes(Tree? tree, string path)
        => tree?[path]?.Target is Blob b ? BlobBytes(b) : null;

    public byte[]? HeadBytes(string path) => TreeBytes(Repo.Head.Tip?.Tree, path);

    public byte[]? IndexBytes(string path)
    {
        var entry = Repo.Index[path];
        return entry is null ? null : BlobBytes(Repo.Lookup<Blob>(entry.Id));
    }

    public byte[]? CommitBytes(string sha, string path)
        => TreeBytes(Repo.Lookup<Commit>(sha)?.Tree, path);

    public byte[]? ParentBytes(string sha, string path)
        => TreeBytes(Repo.Lookup<Commit>(sha)?.Parents.FirstOrDefault()?.Tree, path);

    public byte[]? WorktreeBytes(string path)
    {
        var full = Path.Combine(RepoPath!, path.Replace('/', Path.DirectorySeparatorChar));
        return File.Exists(full) ? File.ReadAllBytes(full) : null;
    }

    /// <summary>把未暂存的单文件 diff 拆成 hunk，供逐块暂存。</summary>
    public List<DiffHunk> Hunks(string path)
    {
        var diff = DiffForPath(path, staged: false, untracked: false);
        var lines = diff.Replace("\r\n", "\n").Split('\n').ToList();
        var first = lines.FindIndex(l => l.StartsWith("@@", StringComparison.Ordinal));
        if (first < 0) return new List<DiffHunk>();

        var hunks = new List<DiffHunk>();
        var i = first;
        while (i < lines.Count)
        {
            if (!lines[i].StartsWith("@@", StringComparison.Ordinal)) { i++; continue; }
            var header = lines[i];
            var body = new List<string>();
            i++;
            while (i < lines.Count && !lines[i].StartsWith("@@", StringComparison.Ordinal))
            {
                body.Add(lines[i]);
                i++;
            }
            var added = body.Count(l => l.StartsWith("+", StringComparison.Ordinal));
            var removed = body.Count(l => l.StartsWith("-", StringComparison.Ordinal));
            hunks.Add(new DiffHunk(hunks.Count, header, string.Join("\n", body), added, removed));
        }
        return hunks;
    }

    /// <summary>把 hunk 拆成可勾选的行，并保留行号。</summary>
    public List<DiffLine> HunkLines(DiffHunk hunk)
    {
        var regex = new System.Text.RegularExpressions.Regex(@"^@@ -(\d+)(?:,\d+)? \+(\d+)(?:,\d+)? @@");
        var m = regex.Match(hunk.Header);
        var oldLine = m.Success ? int.Parse(m.Groups[1].Value) : 1;
        var newLine = m.Success ? int.Parse(m.Groups[2].Value) : 1;

        var result = new List<DiffLine>();
        foreach (var raw in hunk.Body.Replace("\r\n", "\n").Split('\n'))
        {
            if (raw.Length == 0) continue;
            var kind = raw[0];
            var text = raw.Length > 1 ? raw[1..] : "";
            if (kind == '\\')
            {
                result.Add(new DiffLine(result.Count, kind, raw[1..], oldLine, newLine));
                continue;
            }
            if (kind == '+')
            {
                result.Add(new DiffLine(result.Count, kind, text, oldLine, newLine));
                newLine++;
            }
            else if (kind == '-')
            {
                result.Add(new DiffLine(result.Count, kind, text, oldLine, newLine));
                oldLine++;
            }
            else
            {
                result.Add(new DiffLine(result.Count, ' ', text, oldLine, newLine));
                oldLine++;
                newLine++;
            }
        }
        return result;
    }

    /// <summary>
    /// 只暂存勾选的行：未勾选的 + 行从补丁里去掉，未勾选的 - 行降级为上下文，
    /// 再把重算后的计数写回 @@ 头，交给 git apply --cached。
    /// </summary>
    public string StageLines(string path, DiffHunk hunk, IReadOnlyList<DiffLine>? selection = null)
    {
        if (!GitEnvironment.IsAvailable)
            throw new GitException(Loc.T("Git_SystemGitMissing"));

        var lines = selection ?? HunkLines(hunk);
        if (!lines.Any(l => l.IsChange && l.IsSelected))
            throw new GitException(Loc.T("Git_LinesRequired"));

        var regex = new System.Text.RegularExpressions.Regex(@"^@@ -(\d+)(?:,(\d+))? \+(\d+)(?:,(\d+))? @@");
        var m = regex.Match(hunk.Header);
        var oldStart = m.Success ? int.Parse(m.Groups[1].Value) : 1;
        var newStart = m.Success ? int.Parse(m.Groups[3].Value) : 1;

        var body = new List<string>();
        var oldCount = 0;
        var newCount = 0;
        var i = 0;
        while (i < lines.Count)
        {
            var line = lines[i];
            if (line.Kind == '\\')
            {
                body.Add("\\" + line.Text);
                i++;
                continue;
            }
            if (line.Kind == ' ')
            {
                body.Add(" " + line.Text);
                oldCount++;
                newCount++;
                i++;
                continue;
            }

            // 一段连续的 -/+ 是一个替换块。先按旧顺序输出删除行，
            // 勾选的 + 行紧跟在最后一个勾选的 - 行之后，未勾选的 - 行降级为上下文。
            var deletions = new List<DiffLine>();
            var additions = new List<DiffLine>();
            while (i < lines.Count && lines[i].Kind is '-' or '+')
            {
                if (lines[i].Kind == '-') deletions.Add(lines[i]);
                else additions.Add(lines[i]);
                i++;
            }

            var plusEmitted = false;
            foreach (var del in deletions)
            {
                if (del.IsSelected)
                {
                    body.Add("-" + del.Text);
                    oldCount++;
                    if (!plusEmitted)
                    {
                        foreach (var add in additions.Where(a => a.IsSelected))
                        {
                            body.Add("+" + add.Text);
                            newCount++;
                        }
                        plusEmitted = true;
                    }
                }
                else
                {
                    body.Add(" " + del.Text);
                    oldCount++;
                    newCount++;
                }
            }
            if (!plusEmitted)
            {
                foreach (var add in additions.Where(a => a.IsSelected))
                {
                    body.Add("+" + add.Text);
                    newCount++;
                }
            }
        }

        if (oldCount == 0) oldStart = 0;
        if (newCount == 0) newStart = 0;

        var newHeader = $"@@ -{oldStart},{oldCount} +{newStart},{newCount} @@";
        var patch = BuildPatchHeader(path) + "\n" + newHeader + "\n" + string.Join("\n", body) + "\n";
        ApplyPatch(patch);
        return Loc.F("Git_LinesStaged", lines.Count(l => l.IsChange && l.IsSelected));
    }

    private string BuildPatchHeader(string path)
    {
        var diff = DiffForPath(path, staged: false, untracked: false);
        var lines = diff.Replace("\r\n", "\n").Split('\n').ToList();
        var first = lines.FindIndex(l => l.StartsWith("@@", StringComparison.Ordinal));
        if (first < 0) throw new GitException(Loc.T("Git_NoHunks"));

        var header = lines.Take(first)
            .Where(l => l.StartsWith("diff --git", StringComparison.Ordinal)
                        || l.StartsWith("index ", StringComparison.Ordinal)
                        || l.StartsWith("--- ", StringComparison.Ordinal)
                        || l.StartsWith("+++ ", StringComparison.Ordinal))
            .ToList();
        if (header.Count == 0) throw new GitException(Loc.T("Git_NoHunks"));
        return string.Join("\n", header);
    }

    private void ApplyPatch(string patch)
    {
        var temp = Path.Combine(Path.GetTempPath(), "gitdesk-hunk-" + Guid.NewGuid().ToString("N")[..8] + ".patch");
        try
        {
            File.WriteAllText(temp, patch, new System.Text.UTF8Encoding(false));
            GitCli.Run(RepoPath, new[] { "apply", "--cached", "--whitespace=nowarn", temp });
            // 系统 Git 直接改了磁盘上的索引，LibGit2Sharp 的缓存看不到这次变化；
            // 重新打开仓库，让后续的状态和 diff 读取新索引。
            RefreshRepository();
        }
        catch (GitException) { throw; }
        catch (Exception ex) { throw new GitException(Loc.F("Git_HunkStageFailed", ex.Message), ex); }
        finally
        {
            try { File.Delete(temp); } catch { }
        }
    }

    /// <summary>
    /// 只把一个 hunk 写进索引，工作区保持不变。git apply --cached 比手工拼 blob
    /// 更能保证换行符和文件模式一致；没有系统 Git 时这个功能不可用。
    /// </summary>
    public string StageHunk(string path, DiffHunk hunk)
    {
        if (!GitEnvironment.IsAvailable)
            throw new GitException(Loc.T("Git_SystemGitMissing"));

        var patch = BuildPatchHeader(path) + "\n" + hunk.Preview.TrimEnd('\n') + "\n";
        ApplyPatch(patch);
        return Loc.F("Git_HunkStaged", hunk.Index + 1);
    }

    private string ReadUntrackedAsDiff(string path)
    {
        var full = Path.Combine(RepoPath!, path.Replace('/', '\\'));
        if (!File.Exists(full)) return Loc.T("Git_FileMissing");
        try
        {
            var lines = File.ReadLines(full).Take(300).Select(l => "+" + l).ToList();
            return $"--- /dev/null\n+++ b/{path}\n" + string.Join("\n", lines);
        }
        catch (Exception ex) { return Loc.F("Git_ReadFileError", ex.Message); }
    }

    // ── 提交 ───────────────────────────────────────────────

    public string Commit(string message)
    {
        if (string.IsNullOrWhiteSpace(message)) throw new GitException(Loc.T("Git_CommitMessageRequired"));

        var (name, email) = AppSettings.Current.EffectiveSignature();
        var sig = new Signature(name, email, DateTimeOffset.Now);

        var status = Repo.RetrieveStatus(new StatusOptions { IncludeUntracked = true });
        if (!status.Any(e => HasIndexFlag(e.State)))
            throw new GitException(Loc.T("Git_StagingEmpty"));

        if (Repo.Info.CurrentOperation != CurrentOperation.None)
            throw new GitException(Loc.T("Git_MergeInProgress"));

        try
        {
            var commit = Repo.Commit(message, sig, sig, new CommitOptions());
            return commit.Sha;
        }
        catch (LibGit2SharpException ex) { throw new GitException(Loc.F("Git_CommitFailed", ex.Message), ex); }
    }

    /// <summary>
    /// 修改上一次提交：沿用原提交的父提交，只替换提交信息与暂存区内容。
    /// 没有暂存改动时等同于只改提交信息。
    /// </summary>
    public string AmendCommit(string message)
    {
        if (string.IsNullOrWhiteSpace(message)) throw new GitException(Loc.T("Git_CommitMessageRequired"));
        if (Repo.Head.Tip is null) throw new GitException(Loc.T("Git_NoCommitBranch"));
        if (Repo.Info.CurrentOperation != CurrentOperation.None)
            throw new GitException(Loc.T("Git_MergeInProgress"));

        var (name, email) = AppSettings.Current.EffectiveSignature();
        var sig = new Signature(name, email, DateTimeOffset.Now);

        try
        {
            var commit = Repo.Commit(message, sig, sig, new CommitOptions { AmendPreviousCommit = true });
            return commit.Sha;
        }
        catch (LibGit2SharpException ex) { throw new GitException(Loc.F("Git_AmendFailed", ex.Message), ex); }
    }

    /// <summary>
    /// 还原一个提交：生成一个内容相反的新提交，历史不会改写，已经推送过的分支也能用。
    /// </summary>
    public string Revert(string sha)
    {
        var commit = Repo.Lookup<Commit>(sha) ?? throw new GitException(Loc.T("Git_CommitNotFound"));
        if (Repo.Info.CurrentOperation != CurrentOperation.None)
            throw new GitException(Loc.T("Git_MergeInProgress"));

        var (name, email) = AppSettings.Current.EffectiveSignature();
        try
        {
            var result = Repo.Revert(commit, new Signature(name, email, DateTimeOffset.Now), new RevertOptions());
            return result.Status switch
            {
                RevertStatus.Reverted => Loc.F("Git_RevertDone", result.Commit?.Sha[..8] ?? ""),
                RevertStatus.Conflicts => Loc.T("Git_RevertConflicts"),
                RevertStatus.NothingToRevert => Loc.T("Git_NothingToRevert"),
                _ => result.Status.ToString()
            };
        }
        catch (LibGit2SharpException ex) { throw new GitException(Loc.F("Git_RevertFailed", ex.Message), ex); }
    }

    // ── 储藏（stash） ───────────────────────────────────────

    public List<StashItem> Stashes()
    {
        var list = new List<StashItem>();
        var i = 0;
        foreach (var stash in Repo.Stashes)
        {
            list.Add(new StashItem(i, $"stash@{{{i}}}", FirstLine(stash.Message),
                stash.Base.Author.When.ToLocalTime().ToString("yyyy-MM-dd HH:mm")));
            i++;
        }
        return list;
    }

    /// <summary>把工作区和暂存区的改动收进 stash；includeUntracked 时连未跟踪文件一起收。</summary>
    public string Stash(string? message, bool includeUntracked)
    {
        var (name, email) = AppSettings.Current.EffectiveSignature();
        var sig = new Signature(name, email, DateTimeOffset.Now);
        var text = string.IsNullOrWhiteSpace(message)
            ? $"WIP on {Repo.Head.FriendlyName}: {Repo.Head.Tip?.Sha[..8] ?? "unborn"}"
            : message.Trim();

        try
        {
            var modifiers = includeUntracked ? StashModifiers.IncludeUntracked : StashModifiers.Default;
            var stash = Repo.Stashes.Add(sig, text, modifiers);
            if (stash is null) throw new GitException(Loc.T("Git_StashNothing"));
            return Loc.F("Git_StashDone", text);
        }
        catch (GitException) { throw; }
        catch (LibGit2SharpException ex) { throw new GitException(Loc.F("Git_StashFailed", ex.Message), ex); }
    }

    /// <summary>应用储藏。drop=true 时相当于 git stash pop。</summary>
    public string ApplyStash(int index, bool drop)
    {
        var count = Repo.Stashes.Count();
        if (index < 0 || index >= count) throw new GitException(Loc.T("Git_StashNotFound"));

        try
        {
            var options = new StashApplyOptions { ApplyModifiers = StashApplyModifiers.ReinstateIndex };
            if (drop) Repo.Stashes.Pop(index, options);
            else Repo.Stashes.Apply(index, options);
            return drop ? Loc.T("Git_StashPopped") : Loc.T("Git_StashApplied");
        }
        catch (LibGit2SharpException ex) { throw new GitException(Loc.F("Git_StashApplyFailed", ex.Message), ex); }
    }

    public void DropStash(int index)
    {
        if (index < 0 || index >= Repo.Stashes.Count()) throw new GitException(Loc.T("Git_StashNotFound"));
        try { Repo.Stashes.Remove(index); }
        catch (LibGit2SharpException ex) { throw new GitException(Loc.F("Git_StashDropFailed", ex.Message), ex); }
    }

    // ── 标签 ───────────────────────────────────────────────

    public List<TagItem> Tags()
    {
        var list = new List<TagItem>();
        foreach (var tag in Repo.Tags)
        {
            var target = tag.Target;
            var committed = tag.PeeledTarget as Commit;
            list.Add(new TagItem(
                tag.FriendlyName,
                target is null ? "" : target.Sha[..Math.Min(8, target.Sha.Length)],
                tag.Annotation?.Message is { Length: > 0 } msg
                    ? FirstLine(msg)
                    : committed is null ? "" : FirstLine(committed.MessageShort),
                tag.IsAnnotated));
        }
        return list.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>在指定提交上打标签；message 为空时创建轻量标签。</summary>
    public string CreateTag(string name, string sha, string? message)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new GitException(Loc.T("Git_TagNameRequired"));
        if (Repo.Tags[name] is not null) throw new GitException(Loc.F("Git_TagExists", name));
        var target = Repo.Lookup<Commit>(sha) ?? throw new GitException(Loc.T("Git_CommitNotFound"));

        try
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                Repo.Tags.Add(name, target);
            }
            else
            {
                var (n, e) = AppSettings.Current.EffectiveSignature();
                Repo.Tags.Add(name, target, new Signature(n, e, DateTimeOffset.Now), message.Trim());
            }
            return Loc.F("Git_TagCreated", name);
        }
        catch (LibGit2SharpException ex) { throw new GitException(Loc.F("Git_TagCreateFailed", ex.Message), ex); }
    }

    public void DeleteTag(string name)
    {
        if (Repo.Tags[name] is null) throw new GitException(Loc.F("Git_TagNotFound", name));
        try { Repo.Tags.Remove(name); }
        catch (LibGit2SharpException ex) { throw new GitException(Loc.F("Git_TagDeleteFailed", ex.Message), ex); }
    }

    /// <summary>把本地标签推到远程；SSH 远程交给系统 git。</summary>
    public string PushTag(string name)
    {
        if (Repo.Tags[name] is null) throw new GitException(Loc.F("Git_TagNotFound", name));
        var remote = Repo.Head.TrackedBranch?.RemoteName
                     ?? Repo.Network.Remotes["origin"]?.Name
                     ?? Repo.Network.Remotes.FirstOrDefault()?.Name;
        if (remote is null) throw new GitException(Loc.T("Git_NoRemote"));

        try
        {
            var refspec = $"refs/tags/{name}:refs/tags/{name}";
            if (GitCli.LooksSsh(Repo.Network.Remotes[remote]!.Url))
                GitCli.Run(RepoPath, new[] { "push", remote, refspec });
            else
                Repo.Network.Push(Repo.Network.Remotes[remote], refspec,
                    new PushOptions { CredentialsProvider = CredentialFactory.Provider(), ProxyOptions = ProxyService.GitOptions() });
            return Loc.F("Git_TagPushed", name, remote);
        }
        catch (LibGit2SharpException ex) { throw new GitException(Loc.F("Git_TagPushFailed", ex.Message), ex); }
    }

    /// <summary>当前 merge / cherry-pick / revert 等中间状态，供变更页显示“继续”横幅。</summary>
    public OperationState Operation()
    {
        var op = Repo.Info.CurrentOperation;
        var kind = op switch
        {
            CurrentOperation.Merge => "merge",
            CurrentOperation.CherryPick => "cherry-pick",
            CurrentOperation.CherryPickSequence => "cherry-pick",
            CurrentOperation.Revert => "revert",
            CurrentOperation.RevertSequence => "revert",
            CurrentOperation.Rebase => "rebase",
            CurrentOperation.RebaseInteractive => "rebase",
            CurrentOperation.RebaseMerge => "rebase",
            _ => ""
        };
        var label = kind switch
        {
            "merge" => Loc.T("Git_OpMerge"),
            "cherry-pick" => Loc.T("Git_OpCherryPick"),
            "revert" => Loc.T("Git_OpRevert"),
            "rebase" => Loc.T("Git_OpRebase"),
            _ => ""
        };
        return new OperationState(kind, label, ConflictPaths().Count);
    }

    public List<string> ConflictPaths()
    {
        var paths = new List<string>();
        foreach (var conflict in Repo.Index.Conflicts)
        {
            var path = conflict.Ours?.Path ?? conflict.Theirs?.Path ?? conflict.Ancestor?.Path;
            if (!string.IsNullOrEmpty(path) && !paths.Contains(path)) paths.Add(path);
        }
        return paths;
    }

    public List<ConflictFile> Conflicts()
    {
        var list = new List<ConflictFile>();
        foreach (var conflict in Repo.Index.Conflicts)
        {
            var path = conflict.Ours?.Path ?? conflict.Theirs?.Path ?? conflict.Ancestor?.Path;
            if (string.IsNullOrEmpty(path) || list.Any(c => c.Path == path)) continue;
            list.Add(new ConflictFile(path,
                ConflictText(conflict.Ours),
                ConflictText(conflict.Theirs),
                conflict.Ours is not null,
                conflict.Theirs is not null,
                IsBinaryEntry(conflict.Ours) || IsBinaryEntry(conflict.Theirs)));
        }
        return list;
    }

    private bool IsBinaryEntry(IndexEntry? entry)
    {
        if (entry is null) return false;
        var blob = Repo.Lookup<Blob>(entry.Id);
        return blob?.IsBinary == true;
    }

    private string ConflictText(IndexEntry? entry)
    {
        if (entry is null) return "";
        var blob = Repo.Lookup<Blob>(entry.Id);
        if (blob is null) return "";
        if (blob.IsBinary) return Loc.T("Conflict_BinaryPlaceholder");
        try { return blob.GetContentText(); }
        catch { return Loc.T("Conflict_BinaryPlaceholder"); }
    }

    /// <summary>整文件采用“我的”或“对方”版本，并 git add 标记已解决；该侧不存在时删除文件。</summary>
    public string ResolveConflictWholeFile(string path, bool useOurs)
    {
        var conflict = Repo.Index.Conflicts[path]
                       ?? throw new GitException(Loc.F("Git_BranchNotFound", path));
        var entry = useOurs ? conflict.Ours : conflict.Theirs;
        var fullPath = Path.Combine(Repo.Info.WorkingDirectory, path);

        try
        {
            if (entry is null)
            {
                if (File.Exists(fullPath)) File.Delete(fullPath);
            }
            else
            {
                var blob = Repo.Lookup<Blob>(entry.Id) ?? throw new GitException(Loc.T("Git_CommitNotFound"));
                Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
                using var source = blob.GetContentStream();
                using var target = File.Create(fullPath);
                source.CopyTo(target);
            }

            Commands.Stage(Repo, path);
        }
        catch (IOException ex) { throw new GitException(Loc.F("Git_ConflictWriteFailed", ex.Message), ex); }
        catch (LibGit2SharpException ex) { throw new GitException(Loc.F("Git_ConflictResolveFailed", ex.Message), ex); }

        RefreshRepository();
        return Loc.F("Conflict_ResolvedFile", path, useOurs ? Loc.T("Conflict_Ours") : Loc.T("Conflict_Theirs"));
    }

    /// <summary>把冲突文件当前内容写入索引，等价于 git add，标记为已解决。</summary>
    public string MarkResolved(IEnumerable<string> paths)
    {
        var list = paths.ToList();
        if (list.Count == 0) throw new GitException(Loc.T("Git_NoFiles"));
        try
        {
            Commands.Stage(Repo, list);
            return Loc.F("Git_ConflictResolved", list.Count);
        }
        catch (LibGit2SharpException ex) { throw new GitException(Loc.F("Git_ConflictResolveFailed", ex.Message), ex); }
    }

    /// <summary>继续 merge / cherry-pick / revert / rebase。libgit2 没有 continue API，这里走系统 git。</summary>
    public string ContinueOperation()
    {
        var op = Repo.Info.CurrentOperation;
        var args = op switch
        {
            CurrentOperation.Merge => new[] { "merge", "--continue" },
            CurrentOperation.CherryPick => new[] { "cherry-pick", "--continue" },
            CurrentOperation.CherryPickSequence => new[] { "cherry-pick", "--continue" },
            CurrentOperation.Revert => new[] { "revert", "--continue" },
            CurrentOperation.RevertSequence => new[] { "revert", "--continue" },
            CurrentOperation.Rebase or CurrentOperation.RebaseInteractive or CurrentOperation.RebaseMerge
                => new[] { "rebase", "--continue" },
            _ => throw new GitException(Loc.T("Git_NoOperation"))
        };

        if (ConflictPaths().Count > 0)
            throw new GitException(Loc.T("Git_ConflictsRemaining"));

        try { return GitCli.Run(RepoPath, args); }
        catch (GitException) { throw; }
    }

    /// <summary>中止当前 merge / cherry-pick / revert / rebase，恢复到操作前。</summary>
    public string AbortOperation()
    {
        var op = Repo.Info.CurrentOperation;
        var args = op switch
        {
            CurrentOperation.Merge => new[] { "merge", "--abort" },
            CurrentOperation.CherryPick or CurrentOperation.CherryPickSequence => new[] { "cherry-pick", "--abort" },
            CurrentOperation.Revert or CurrentOperation.RevertSequence => new[] { "revert", "--abort" },
            CurrentOperation.Rebase or CurrentOperation.RebaseInteractive or CurrentOperation.RebaseMerge
                => new[] { "rebase", "--abort" },
            _ => throw new GitException(Loc.T("Git_NoOperation"))
        };

        GitCli.Run(RepoPath, args);
        RefreshRepository();
        return Loc.T("Git_AbortDone");
    }

    // ── 历史 ───────────────────────────────────────────────

    /// <summary>软重置：只移动 HEAD，暂存区和工作区都不动，改动会留在“已暂存”。</summary>
    public string ResetSoft(string sha)
    {
        var commit = Repo.Lookup<Commit>(sha) ?? throw new GitException(Loc.T("Git_CommitNotFound"));
        try
        {
            Repo.Reset(ResetMode.Soft, commit);
            return Loc.F("Git_ResetSoftDone", commit.Sha[..Math.Min(8, commit.Sha.Length)]);
        }
        catch (LibGit2SharpException ex) { throw new GitException(Loc.F("Git_ResetFailed", ex.Message), ex); }
    }

    /// <summary>读取 .git/logs/HEAD，按时间倒序返回最近 HEAD 移动记录。</summary>
    public List<ReflogItem> Reflog(int take = 100)
    {
        var list = new List<ReflogItem>();
        var path = Path.Combine(Repo.Info.Path, "logs", "HEAD");
        if (!File.Exists(path)) return list;

        var regex = new System.Text.RegularExpressions.Regex(
            @"^(?<old>[0-9a-f]{40}) (?<new>[0-9a-f]{40}) (?<rest>.*) (?<ts>\d+) (?<tz>[+-]\d{4})$");
        foreach (var line in File.ReadAllLines(path).Reverse())
        {
            var tab = line.IndexOf('\t');
            if (tab < 0) continue;
            var left = line[..tab];
            var message = line[(tab + 1)..].Trim();
            var m = regex.Match(left);
            if (!m.Success) continue;

            var sha = m.Groups["new"].Value;
            if (sha.All(c => c == '0')) continue; // 初始 HEAD 指向全零
            var when = DateTimeOffset.FromUnixTimeSeconds(long.Parse(m.Groups["ts"].Value))
                .ToLocalTime().ToString("yyyy-MM-dd HH:mm");
            list.Add(new ReflogItem(sha, sha[..8], message, when));
            if (list.Count >= take) break;
        }
        return list;
    }

    /// <summary>逐行作者：文件名相对仓库根目录。</summary>
    public List<BlameLine> Blame(string path)
    {
        var fullPath = Path.Combine(RepoPath ?? "", path.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(fullPath)) throw new GitException(Loc.F("Git_FileNotFound", path));

        var lines = File.ReadAllLines(fullPath);
        var result = new List<BlameLine>();
        try
        {
            foreach (var hunk in Repo.Blame(path))
            {
                var commit = hunk.FinalCommit;
                if (commit is null) continue;
                var author = hunk.FinalSignature?.Name ?? commit.Author.Name;
                var when = commit.Author.When.ToLocalTime().ToString("yyyy-MM-dd");
                var start = hunk.FinalStartLineNumber; // LibGit2Sharp 返回 0 基行号
                for (var i = 0; i < hunk.LineCount; i++)
                {
                    var index = start + i;
                    if (index < 0 || index >= lines.Length) continue;
                    result.Add(new BlameLine(index + 1, commit.Sha, commit.Sha[..8], author, when, lines[index]));
                }
            }
        }
        catch (LibGit2SharpException ex) { throw new GitException(Loc.F("Git_BlameFailed", ex.Message), ex); }

        return result.OrderBy(l => l.Line).ToList();
    }

    /// <summary>把当前分支变基到某个提交/分支；libgit2 没有 rebase API，走系统 git。</summary>
    public string Rebase(string onto)
    {
        if (string.IsNullOrWhiteSpace(onto)) throw new GitException(Loc.T("Git_RebaseTargetRequired"));
        if (ConflictPaths().Count > 0) throw new GitException(Loc.T("Git_ConflictsRemaining"));

        try
        {
            GitCli.Run(RepoPath, new[] { "rebase", onto }, line => { });
            return Loc.F("Git_RebaseDone", onto);
        }
        catch (GitException)
        {
            // rebase 冲突时 git 会停下来保留中间状态，这里转成“去解决冲突”的提示
            if (Repo.Info.CurrentOperation is CurrentOperation.Rebase
                or CurrentOperation.RebaseInteractive or CurrentOperation.RebaseMerge)
                return Loc.F("Git_RebasePaused", onto);
            throw;
        }
    }

    /// <summary>当前分支可枚举的提交总数，用于判断“加载更多”是否还有内容。</summary>
    public int CommitCount() => Repo.Commits.Count();

    public List<CommitItem> Log(int take = 200)
    {
        // Commit 上没有 Refs 属性，改为先扫一遍 refs 建 sha → 标签映射
        var refMap = BuildRefMap();
        return Repo.Commits.Take(take).Select(c => ToCommitItem(c, refMap)).ToList();
    }

    /// <summary>只包含修改过指定路径的提交，用于单文件历史。</summary>
    public List<CommitItem> LogForPath(string path, int take = 300)
    {
        var refMap = BuildRefMap();
        return Repo.Commits.QueryBy(path).Take(take).Select(e => ToCommitItem(e.Commit, refMap)).ToList();
    }

    private static CommitItem ToCommitItem(Commit c, Dictionary<string, List<string>> refMap)
        => new(
            c.Sha,
            c.Sha.Substring(0, Math.Min(8, c.Sha.Length)),
            FirstLine(c.MessageShort),
            c.Author.Name,
            c.Author.When.ToLocalTime().ToString("yyyy-MM-dd HH:mm"),
            refMap.TryGetValue(c.Sha, out var labels) ? string.Join(" · ", labels) : "");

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
        catch (Exception ex) { throw new GitException(Loc.F("Git_ReadCommitFailed", ex.Message), ex); }
        if (c is null) throw new GitException(Loc.T("Git_CommitNotFound"));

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

        var parents = c.Parents.Any() ? string.Join(" ", c.Parents.Select(p => p.Sha[..Math.Min(8, p.Sha.Length)])) : Loc.T("Git_RootCommit");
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
        ChangeKind.Added => Loc.T("Git_Change_Added"),
        ChangeKind.Deleted => Loc.T("Git_Change_Deleted"),
        ChangeKind.Modified => Loc.T("Git_Change_Modified"),
        ChangeKind.Renamed => Loc.T("Git_Change_Renamed"),
        ChangeKind.Copied => Loc.T("Git_Change_Copied"),
        ChangeKind.TypeChanged => Loc.T("Git_Change_TypeChanged"),
        ChangeKind.Conflicted => Loc.T("Git_Change_Conflicted"),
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
                tip is null ? Loc.T("Git_EmptyBranch") : FirstLine(tip.MessageShort),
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
        if (string.IsNullOrWhiteSpace(name)) throw new GitException(Loc.T("Git_BranchNameRequired"));
        if (Repo.Branches[name] is not null) throw new GitException(Loc.F("Git_BranchExists", name));
        var tip = Repo.Head.Tip ?? throw new GitException(Loc.T("Git_NoCommitBranch"));
        try { Repo.Branches.Add(name, tip); }
        catch (LibGit2SharpException ex) { throw new GitException(Loc.F("Git_CreateBranchFailed", ex.Message), ex); }
    }

    public string Checkout(string friendlyName)
    {
        var branch = Repo.Branches[friendlyName] ?? throw new GitException(Loc.F("Git_BranchNotFound", friendlyName));

        try
        {
            if (branch.IsRemote)
            {
                // 远程分支 → 建本地跟踪分支再切换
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
            throw new GitException(Loc.F("Git_CheckoutConflict", ex.Message), ex);
        }
        catch (LibGit2SharpException ex) { throw new GitException(Loc.F("Git_CheckoutFailed", ex.Message), ex); }
    }

    public void DeleteBranch(string friendlyName)
    {
        var branch = Repo.Branches[friendlyName] ?? throw new GitException(Loc.F("Git_BranchNotFound", friendlyName));
        if (branch.IsCurrentRepositoryHead) throw new GitException(Loc.T("Git_DeleteCurrentBranch"));
        try
        {
            Repo.Branches.Remove(branch);
        }
        catch (LibGit2SharpException ex) { throw new GitException(Loc.F("Git_DeleteBranchFailed", ex.Message), ex); }
    }

    public string RenameBranch(string friendlyName, string newName)
    {
        newName = newName.Trim();
        if (string.IsNullOrWhiteSpace(newName)) throw new GitException(Loc.T("Git_BranchNameRequired"));
        if (newName == friendlyName) return newName;
        if (Repo.Branches[friendlyName] is null) throw new GitException(Loc.F("Git_BranchNotFound", friendlyName));
        if (Repo.Branches[newName] is not null) throw new GitException(Loc.F("Git_BranchExists", newName));

        try
        {
            Repo.Branches.Rename(friendlyName, newName);
            return newName;
        }
        catch (LibGit2SharpException ex) { throw new GitException(Loc.F("Git_RenameBranchFailed", ex.Message), ex); }
    }

    /// <summary>fetch 所有远程并清理已删除的远程跟踪分支；SSH 也由系统 Git 处理。</summary>
    public string PruneRemotes()
    {
        if (!GitEnvironment.IsAvailable) throw new GitException(Loc.T("Git_SystemGitMissing"));
        try
        {
            GitCli.Run(RepoPath, new[] { "fetch", "--all", "--prune" }, _ => { });
            return Loc.T("Git_PruneDone");
        }
        catch (GitException ex) { throw new GitException(Loc.F("Git_PruneFailed", ex.Message), ex); }
    }

    /// <summary>
    /// 删除远程分支。friendlyName 形如 origin/feature；SSH 远程交给系统 git，
    /// HTTPS 走 libgit2 的空源 refspec（push :refs/heads/xxx）。
    /// </summary>
    public string DeleteRemoteBranch(string friendlyName)
    {
        var slash = friendlyName.IndexOf('/');
        if (slash <= 0 || slash == friendlyName.Length - 1)
            throw new GitException(Loc.F("Git_RemoteBranchInvalid", friendlyName));

        var remoteName = friendlyName[..slash];
        var branchName = friendlyName[(slash + 1)..];
        var remote = Repo.Network.Remotes[remoteName] ?? throw new GitException(Loc.F("Git_RemoteNotFound", remoteName));

        try
        {
            if (GitCli.LooksSsh(remote.Url))
            {
                GitCli.Run(RepoPath, new[] { "push", remoteName, "--delete", branchName }, _ => { });
            }
            else
            {
                Repo.Network.Push(remote, $":refs/heads/{branchName}",
                    new PushOptions { CredentialsProvider = CredentialFactory.Provider(), ProxyOptions = ProxyService.GitOptions() });
            }
            return Loc.F("Git_RemoteBranchDeleted", friendlyName);
        }
        catch (GitException) { throw; }
        catch (LibGit2SharpException ex)
        {
            throw new GitException(Loc.F("Git_RemoteBranchDeleteFailed", friendlyName, ex.Message), ex);
        }
    }

    /// <summary>把本地分支的上游设为指定远程分支。</summary>
    public string SetUpstream(string localName, string remoteFriendlyName)
    {
        var local = Repo.Branches[localName] ?? throw new GitException(Loc.F("Git_BranchNotFound", localName));
        var remote = Repo.Branches[remoteFriendlyName] ?? throw new GitException(Loc.F("Git_BranchNotFound", remoteFriendlyName));
        if (!remote.IsRemote) throw new GitException(Loc.F("Git_RemoteBranchInvalid", remoteFriendlyName));

        try
        {
            Repo.Branches.Update(local,
                b => b.Remote = remote.RemoteName,
                b => b.UpstreamBranch = remote.CanonicalName);
            return Loc.F("Git_UpstreamSet", localName, remoteFriendlyName);
        }
        catch (LibGit2SharpException ex) { throw new GitException(Loc.F("Git_SetUpstreamFailed", ex.Message), ex); }
    }

    public string Merge(string friendlyName)
    {
        var branch = Repo.Branches[friendlyName] ?? throw new GitException(Loc.F("Git_BranchNotFound", friendlyName));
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
                MergeStatus.UpToDate => Loc.T("Git_AlreadyUpToDate"),
                MergeStatus.FastForward => Loc.T("Git_FastForward"),
                MergeStatus.NonFastForward => Loc.T("Git_MergeCreated"),
                MergeStatus.Conflicts => Loc.T("Git_MergeConflicts"),
                _ => result.Status.ToString()
            };
        }
        catch (LibGit2SharpException ex) { throw new GitException(Loc.F("Git_MergeFailed", ex.Message), ex); }
    }

    public string CherryPick(string sha)
    {
        var commit = Repo.Lookup<Commit>(sha) ?? throw new GitException(Loc.T("Git_CommitNotFound"));
        var (name, email) = AppSettings.Current.EffectiveSignature();
        try
        {
            var result = Repo.CherryPick(commit, new Signature(name, email, DateTimeOffset.Now));
            return result.Status == CherryPickStatus.Conflicts
                ? Loc.T("Git_CherryConflict")
                : Loc.F("Git_CherryDone", result.Commit?.Sha[..8]);
        }
        catch (LibGit2SharpException ex) { throw new GitException(Loc.F("Git_CherryFailed", ex.Message), ex); }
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
            throw new GitException(Loc.T("Git_RemoteRequired"));
        try { Repo.Network.Remotes.Add(name, url); }
        catch (LibGit2SharpException ex) { throw new GitException(Loc.F("Git_AddRemoteFailed", ex.Message), ex); }
    }

    public void RemoveRemote(string name)
    {
        var remote = Repo.Network.Remotes[name] ?? throw new GitException(Loc.F("Git_RemoteNotFound", name));
        try { Repo.Network.Remotes.Remove(remote.Name); }
        catch (LibGit2SharpException ex) { throw new GitException(Loc.F("Git_RemoveRemoteFailed", ex.Message), ex); }
    }

    /// <summary>重命名 GitHub 仓库后同步本地 origin 地址。</summary>
    public void UpdateRemoteUrl(string name, string url)
    {
        var remote = Repo.Network.Remotes[name] ?? throw new GitException(Loc.F("Git_RemoteNotFound", name));
        try { Repo.Network.Remotes.Update(remote.Name, r => r.Url = url); }
        catch (LibGit2SharpException ex) { throw new GitException(Loc.F("Git_AddRemoteFailed", ex.Message), ex); }
    }

    /// <summary>取默认远程（优先 origin），用于启动时自动 fetch。</summary>
    public string? DefaultRemoteName()
        => Repo.Network.Remotes["origin"]?.Name ?? Repo.Network.Remotes.FirstOrDefault()?.Name;

    public void Fetch(string remoteName, IProgress<string>? progress = null)    {
        var remote = Repo.Network.Remotes[remoteName] ?? throw new GitException(Loc.F("Git_RemoteNotFound", remoteName));

        if (GitCli.LooksSsh(remote.Url))
        {
            GitCli.Run(RepoPath, new[] { "fetch", remote.Name, "--prune" }, line => progress?.Report(line));
            return;
        }

        try
        {
            var fetchOptions = new FetchOptions
            {
                CredentialsProvider = CredentialFactory.Provider(),
                Prune = true,
                TagFetchMode = TagFetchMode.Auto,
                OnTransferProgress = tp =>
                {
                    if (tp.TotalObjects > 0) progress?.Report($"{remoteName}: {tp.ReceivedObjects}/{tp.TotalObjects}");
                    return true;
                }
            };
            ProxyService.Apply(fetchOptions);
            Repo.Network.Fetch(remote.Name, remote.FetchRefSpecs.Select(r => r.Specification), fetchOptions);
        }
        catch (LibGit2SharpException ex) { throw new GitException(Loc.F("Git_FetchFailed", remoteName, ex.Message), ex); }
    }

    public string Pull()
    {
        var head = Repo.Head;
        if (!head.IsTracking) throw new GitException(Loc.T("Git_PullNoUpstream"));

        var strategy = PullStrategies.Normalize(AppSettings.Current.PullStrategy);
        var trackingRemote = head.TrackedBranch?.RemoteName;
        var isSsh = trackingRemote is not null && Repo.Network.Remotes[trackingRemote] is { } remote &&
                    GitCli.LooksSsh(remote.Url);

        // rebase 和 SSH 远程都交给系统 git：libgit2 没有 rebase 托管 API，也没有 SSH 私钥凭据
        if (strategy == PullStrategies.Rebase || isSsh)
        {
            var args = strategy switch
            {
                PullStrategies.Rebase => new[] { "pull", "--rebase" },
                PullStrategies.FastForwardOnly => new[] { "pull", "--ff-only" },
                _ => new[] { "pull" }
            };

            try
            {
                GitCli.Run(RepoPath, args, line => { });
                return Loc.T("Git_PullSystem");
            }
            catch (GitException)
            {
                if (Repo.Info.CurrentOperation is CurrentOperation.Rebase
                    or CurrentOperation.RebaseInteractive or CurrentOperation.RebaseMerge)
                    return Loc.T("Git_RebasePausedUpstream");
                throw;
            }
        }

        var (name, email) = AppSettings.Current.EffectiveSignature();

        var pullFetch = new FetchOptions { CredentialsProvider = CredentialFactory.Provider(), Prune = true };
        ProxyService.Apply(pullFetch);

        try
        {
            var result = Commands.Pull(Repo, new Signature(name, email, DateTimeOffset.Now), new PullOptions
            {
                FetchOptions = pullFetch,
                MergeOptions = new MergeOptions
                {
                    FastForwardStrategy = strategy == PullStrategies.FastForwardOnly
                        ? FastForwardStrategy.FastForwardOnly
                        : FastForwardStrategy.Default
                }
            });
            return result.Status switch
            {
                MergeStatus.UpToDate => Loc.T("Git_PullUpToDate"),
                MergeStatus.FastForward => Loc.T("Git_PullFastForward"),
                MergeStatus.NonFastForward => Loc.T("Git_PullMerged"),
                MergeStatus.Conflicts => Loc.T("Git_PullConflicts"),
                _ => result.Status.ToString()
            };
        }
        catch (LibGit2SharpException ex) when (strategy == PullStrategies.FastForwardOnly)
        {
            throw new GitException(Loc.F("Git_PullNotFastForward", ex.Message), ex);
        }
        catch (LibGit2SharpException ex) { throw new GitException(Loc.F("Git_PullFailed", ex.Message), ex); }
    }

    public string Push()
    {
        var head = Repo.Head;
        if (!head.IsTracking) throw new GitException(Loc.T("Git_PushNoUpstream"));

        var trackingRemote = head.TrackedBranch?.RemoteName;
        if (trackingRemote is not null && Repo.Network.Remotes[trackingRemote] is { } remote &&
            GitCli.LooksSsh(remote.Url))
        {
            GitCli.Run(RepoPath, new[] { "push" }, line => { });
            return Loc.T("Git_PushSystem");
        }

        try
        {
            Repo.Network.Push(head, new PushOptions { CredentialsProvider = CredentialFactory.Provider(), ProxyOptions = ProxyService.GitOptions() });
            return Loc.F("Git_PushedTo", head.TrackedBranch?.FriendlyName ?? Loc.T("Git_Upstream"));
        }
        catch (LibGit2SharpException ex) { throw new GitException(Loc.F("Git_PushFailed", ex.Message), ex); }
    }

    // ── 状态栏快照 ─────────────────────────────────────────

    public RepoSnapshot Snapshot()
    {
        var head = Repo.Head;
        var ahead = head.TrackingDetails.AheadBy ?? 0;
        var behind = head.TrackingDetails.BehindBy ?? 0;
        var detached = Repo.Info.IsHeadDetached;
        var hasUpstream = !detached && head.TrackedBranch is not null;
        var name = detached ? Loc.F("Git_DetachedSnapshot", head.Tip?.Sha[..Math.Min(8, head.Tip?.Sha.Length ?? 0)]) : head.FriendlyName;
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
