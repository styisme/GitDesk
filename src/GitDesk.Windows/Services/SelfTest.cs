using System.IO;
using System.Text;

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

            var commits = sw.Log(10);
            log.AppendLine($"log      {commits.Count} -> {commits[0].ShortSha} {commits[0].Summary}");

            var detail = sw.Detail(sha);
            log.AppendLine($"detail   files={detail.Files.Count} first={detail.Files.FirstOrDefault()?.Path} {detail.Files.FirstOrDefault()?.StatusLabel}");

            sw.CreateBranch("feature");
            var branch = sw.Checkout("feature");
            log.AppendLine($"branch   checkout -> {branch}");

            var snap = sw.Snapshot();
            log.AppendLine($"snapshot branch={snap.Branch} ahead={snap.Ahead} behind={snap.Behind}");

            sw.Close();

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
