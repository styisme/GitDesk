using System.IO;
using System.Text;
using LibGit2Sharp;

namespace GitDesk.Windows.Services;

/// <summary>
/// 无界面自测：在一个临时仓库里把打开/状态/暂存/提交/差异/分支/历史整条链路跑一遍，
/// 再对传入的（只读）仓库做日志与提交详情读取，用来验证服务层没有 API 用错。
/// </summary>
public static class SelfTest
{
    public static void Run(string externalRepo, StringBuilder log)
    {
        var sw = GitService.Current;
        var temp = Path.Combine(Path.GetTempPath(), "gitdesk-selftest-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(temp);

        try
        {
            log.AppendLine($"[temp] {temp}");
            var path = sw.Init(temp);
            log.AppendLine($"init     OK -> {path}");

            File.WriteAllText(Path.Combine(temp, "hello.txt"), "hello\nworld\n");
            var (staged, unstaged) = sw.Status();
            log.AppendLine($"status   untracked={unstaged.Count} staged={staged.Count} -> {string.Join(",", unstaged.Select(u => u.Path + ":" + u.StatusLabel))}");

            sw.Stage(new[] { "hello.txt" });
            (staged, unstaged) = sw.Status();
            log.AppendLine($"stage    staged={staged.Count} unstaged={unstaged.Count}");

            var sha = sw.Commit("初始提交");
            log.AppendLine($"commit   {sha[..8]}");

            File.WriteAllText(Path.Combine(temp, "hello.txt"), "hello\nworld!\n");
            var diff = sw.DiffForPath("hello.txt", false, false);
            log.AppendLine($"diff     {diff.Replace("\n", "\\n")}");

            log.AppendLine($"stash    {sw.Stash("自测储藏", false)}");
            var stashes = sw.Stashes();
            log.AppendLine($"stashes  count={stashes.Count} first={stashes.FirstOrDefault()?.Label}");
            log.AppendLine($"stash-apply {sw.ApplyStash(0, false)}");
            sw.DropStash(0);
            log.AppendLine($"stash-drop 剩余={sw.Stashes().Count}");

            log.AppendLine($"tag      {sw.CreateTag("selftest-tag", sha, "自测标签")}");
            log.AppendLine($"tags     count={sw.Tags().Count}");
            sw.DeleteTag("selftest-tag");
            log.AppendLine($"tag-del  剩余={sw.Tags().Count}");

            var amended = sw.AmendCommit("初始提交（自测修改）");
            log.AppendLine($"amend    {amended[..8]} -> {sw.Log(1)[0].Summary}");

            sw.Stage(new[] { "hello.txt" });
            var second = sw.Commit("第二次提交");
            log.AppendLine($"commit2  {second[..8]}");
            log.AppendLine($"revert   {sw.Revert(second)}");
            log.AppendLine($"log2     {sw.CommitCount()} -> {sw.Log(2)[0].Summary}");

            var commits = sw.Log(10);
            log.AppendLine($"log      {commits.Count} -> {commits[0].ShortSha} {commits[0].Summary}");

            var detail = sw.Detail(sha);
            log.AppendLine($"detail   files={detail.Files.Count} first={detail.Files.FirstOrDefault()?.Path} {detail.Files.FirstOrDefault()?.StatusLabel}");

            sw.CreateBranch("feature");
            var branch = sw.Checkout("feature");
            log.AppendLine($"branch   checkout -> {branch}");

            sw.CreateBranch("rename-me");
            sw.Checkout("rename-me");
            log.AppendLine($"rename   {sw.RenameBranch("rename-me", "renamed-me")}");
            sw.Checkout("feature");

            // 冲突闭环：两个分支改同一行，合并后标记已解决并用系统 git 继续
            sw.CreateBranch("conflict-a");
            sw.Checkout("conflict-a");
            File.WriteAllText(Path.Combine(temp, "hello.txt"), "A\n");
            sw.Stage(new[] { "hello.txt" });
            sw.Commit("A 改动");
            sw.Checkout("feature");
            sw.CreateBranch("conflict-b");
            sw.Checkout("conflict-b");
            File.WriteAllText(Path.Combine(temp, "hello.txt"), "B\n");
            sw.Stage(new[] { "hello.txt" });
            sw.Commit("B 改动");
            sw.Checkout("conflict-a");
            log.AppendLine($"merge-conflict {sw.Merge("conflict-b")}");
            var operation = sw.Operation();
            log.AppendLine($"operation active={operation.Active} kind={operation.Kind} conflicts={operation.Conflicts}");
            var conflictPaths = sw.ConflictPaths();
            log.AppendLine($"conflicts {string.Join(",", conflictPaths)}");
            var conflictViews = sw.Conflicts();
            if (conflictViews.Count > 0)
            {
                var first = conflictViews[0];
                log.AppendLine($"conflict-view path={first.Path} ours={first.OursText.Replace("\r", "").Replace("\n", "|")} theirs={first.TheirsText.Replace("\r", "").Replace("\n", "|")} binary={first.IsBinary}");
            }
            log.AppendLine($"resolve-ours {sw.ResolveConflictWholeFile("hello.txt", true)}");
            log.AppendLine($"conflict-after {sw.ConflictPaths().Count}");
            if (GitEnvironment.IsAvailable)
            {
                log.AppendLine($"continue {sw.ContinueOperation()}");
                log.AppendLine($"operation-after active={sw.Operation().Active} conflicts={sw.ConflictPaths().Count}");
            }
            else
            {
                log.AppendLine("continue skipped (system git unavailable)");
            }

            var snap = sw.Snapshot();
            log.AppendLine($"snapshot branch={snap.Branch} ahead={snap.Ahead} behind={snap.Behind}");

            if (GitEnvironment.IsAvailable)
            {
                var hunksPath = Path.Combine(temp, "hunks.txt");
                var baseLines = Enumerable.Range(1, 20).Select(i => $"line {i}").ToList();
                File.WriteAllText(hunksPath, string.Join("\n", baseLines) + "\n");
                sw.Stage(new[] { "hunks.txt" });
                sw.Commit("hunks base");

                baseLines[2] = "line 3 changed";
                baseLines[17] = "line 18 changed";
                File.WriteAllText(hunksPath, string.Join("\n", baseLines) + "\n");
                var hunks = sw.Hunks("hunks.txt");
                log.AppendLine($"hunks    count={hunks.Count}");
                sw.StageHunk("hunks.txt", hunks[0]);
                var (stagedHunk, unstagedHunk) = sw.Status();
                log.AppendLine($"hunk-1   staged={stagedHunk.Count} unstaged={unstagedHunk.Count} remain={sw.Hunks("hunks.txt").Count}");
                var remain = sw.Hunks("hunks.txt");
                if (remain.Count > 0) sw.StageHunk("hunks.txt", remain[0]);
                sw.Commit("hunk staged");
                log.AppendLine($"hunk-commit {sw.Log(1)[0].Summary}");

                var linePath = Path.Combine(temp, "lines.txt");
                File.WriteAllText(linePath, "a\nb\nc\nd\ne\n");
                sw.Stage(new[] { "lines.txt" });
                sw.Commit("lines base");
                File.WriteAllText(linePath, "a\nb\nC\nD\ne\n");
                var lineHunk = sw.Hunks("lines.txt")[0];
                var diffLines = sw.HunkLines(lineHunk);
                foreach (var l in diffLines.Where(l => l.IsChange)) l.IsSelected = false;
                var firstMinus = diffLines.First(l => l.Kind == '-');
                var firstPlus = diffLines.First(l => l.Kind == '+');
                firstMinus.IsSelected = true;
                firstPlus.IsSelected = true;
                log.AppendLine($"lines    {sw.StageLines("lines.txt", lineHunk, diffLines)} remain={sw.Hunks("lines.txt").Count}");
                sw.StageHunk("lines.txt", sw.Hunks("lines.txt")[0]);
                sw.Commit("line staged");
                log.AppendLine($"line-commit {sw.Log(1)[0].Summary}");
            }
            else
            {
                log.AppendLine("hunk staging skipped (system git unavailable)");
            }

            if (GitEnvironment.IsAvailable)
            {
                var original = sw.CurrentBranchName;
                sw.CreateBranch("rebase-side");
                sw.Checkout("rebase-side");
                File.WriteAllText(Path.Combine(temp, "side.txt"), "side\n");
                sw.Stage(new[] { "side.txt" });
                sw.Commit("rebase side");

                sw.Checkout(original);
                File.WriteAllText(Path.Combine(temp, "mainline.txt"), "main\n");
                sw.Stage(new[] { "mainline.txt" });
                sw.Commit("rebase main");
                log.AppendLine($"rebase {sw.Rebase("rebase-side")}");
                log.AppendLine($"rebase-top {sw.Log(2)[0].Summary}");
            }
            else
            {
                log.AppendLine("rebase skipped (system git unavailable)");
            }

            if (GitEnvironment.IsAvailable)
            {
                var headBefore = sw.Log(1)[0].Sha;
                File.WriteAllText(Path.Combine(temp, "reset.txt"), "soft reset\n");
                sw.Stage(new[] { "reset.txt" });
                sw.Commit("reset test");
                log.AppendLine($"reset-soft {sw.ResetSoft(headBefore)}");
                log.AppendLine($"reset-head match={sw.Log(1)[0].Sha == headBefore} staged={sw.Status().Staged.Count}");

                var reflog = sw.Reflog(10);
                log.AppendLine($"reflog count={reflog.Count} top={reflog.FirstOrDefault()?.Message}");
                var blame = sw.Blame("hello.txt");
                log.AppendLine($"blame lines={blame.Count} first={blame.FirstOrDefault()?.ShortSha}/{blame.FirstOrDefault()?.Author}");
            }
            else
            {
                log.AppendLine("reset/reflog/blame skipped (system git unavailable)");
            }

            sw.Close();

            // 批量克隆：用临时本地仓库当远程源，验证克隆、路径规则与已存在跳过
            var bulkSource = Path.Combine(temp, "bulk-source");
            var bulkRoot = Path.Combine(temp, "bulk-target");
            sw.Init(bulkSource);
            File.WriteAllText(Path.Combine(bulkSource, "README.md"), "bulk clone source\n");
            sw.Stage(new[] { "README.md" });
            sw.Commit("bulk source");
            sw.Close();

            var bulkRepo = new GitHubRepoInfo("bulk-source", "selftest/bulk-source", bulkSource,
                "本地源仓库", false, false, false, 0, "2026-01-01");
            var firstBulk = BulkCloneService.CloneAll(new[] { bulkRepo }, bulkRoot);
            log.AppendLine($"bulk-clone cloned={firstBulk.Cloned} skipped={firstBulk.Skipped} failures={firstBulk.Failures.Count} path={firstBulk.LastPath}");
            log.AppendLine($"bulk-exists {Directory.Exists(Path.Combine(bulkRoot, "bulk-source", ".git"))}");
            var secondBulk = BulkCloneService.CloneAll(new[] { bulkRepo }, bulkRoot);
            log.AppendLine($"bulk-skip cloned={secondBulk.Cloned} skipped={secondBulk.Skipped}");
            sw.Close();

            // 代理配置：地址补全、libgit2 参数、FetchOptions 写入与子进程参数
            var proxyManual = ProxyService.Create(ProxyModes.Manual, "127.0.0.1:7890", "user", "pass");
            var proxyGit = ProxyService.GitOptions(proxyManual);
            log.AppendLine($"proxy-manual url={proxyManual.Url} git-type={proxyGit.ProxyType} git-url={proxyGit.Url} auth={proxyGit.CredentialsProvider is not null}");
            var proxyNone = ProxyService.GitOptions(ProxyService.Create(ProxyModes.None, "127.0.0.1:7890", "", ""));
            log.AppendLine($"proxy-none git-type={proxyNone.ProxyType}");
            var proxyFetch = new FetchOptions();
            ProxyService.Apply(proxyFetch, proxyManual);
            log.AppendLine($"proxy-fetch type={proxyFetch.ProxyOptions.ProxyType} url={proxyFetch.ProxyOptions.Url}");
            var proxyArgs = ProxyService.PrependGitArgs(new[] { "fetch", "origin" }, proxyManual);
            log.AppendLine($"proxy-gitargs {string.Join(" ", proxyArgs.Take(4))}");
            try
            {
                ProxyService.NormalizeUrl("socks5://127.0.0.1:1080");
                log.AppendLine("proxy-reject-socks failed");
            }
            catch (GitException)
            {
                log.AppendLine("proxy-reject-socks ok");
            }

            // GitHub 远程解析：HTTPS / SSH / scp 风格都应得到同一个 owner/repo
            var ghHttps = GitHubRepoRef.TryParseRemote("https://github.com/styisme/GitDesk.git");
            var ghSsh = GitHubRepoRef.TryParseRemote("git@github.com:styisme/GitDesk.git");
            var ghSshUrl = GitHubRepoRef.TryParseRemote("ssh://git@github.com/styisme/GitDesk.git");
            log.AppendLine($"github-parse https={ghHttps?.FullName ?? "null"} ssh={ghSsh?.FullName ?? "null"} ssh-url={ghSshUrl?.FullName ?? "null"}");
            log.AppendLine($"github-parse-match {ghHttps == ghSsh && ghSsh == ghSshUrl}");
            log.AppendLine($"github-parse-reject {GitHubRepoRef.TryParseRemote("https://gitlab.com/styisme/GitDesk.git") is null}");

            if (!string.IsNullOrWhiteSpace(externalRepo) && Directory.Exists(externalRepo))
            {
                sw.Open(externalRepo);
                var log3 = sw.Log(3);
                log.AppendLine($"[external] {sw.RepoPath}");
                log.AppendLine($"external branches={sw.Branches().Count} remotes={sw.Remotes().Count} log={log3.Count}");
                foreach (var c in log3) log.AppendLine($"  {c.ShortSha} {c.Summary} | {c.Author} {c.When}");
                if (log3.Count > 0)
                {
                    var d = sw.Detail(log3[0].Sha);
                    log.AppendLine($"external detail files={d.Files.Count}");
                    foreach (var f in d.Files.Take(3)) log.AppendLine($"  {f.StatusLabel} {f.Path} +{f.Added} -{f.Deleted}");
                }
                sw.Close();
            }
        }
        finally
        {
            try { sw.Close(); } catch { }
            try { if (Directory.Exists(temp)) Directory.Delete(temp, true); } catch { }
        }
    }
}
