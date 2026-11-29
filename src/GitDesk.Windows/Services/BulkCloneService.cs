using System.IO;

namespace GitDesk.Windows.Services;

public sealed record BulkCloneProgress(int Index, int Total, string Name, double Overall, string Detail);
public sealed record BulkCloneFailure(string Name, string Message);

public sealed record BulkCloneResult(
    int Cloned,
    int Skipped,
    IReadOnlyList<BulkCloneFailure> Failures,
    string? LastPath);

/// <summary>把一个 GitHub 用户选中的仓库依次克隆到同一个根目录。</summary>
public static class BulkCloneService
{
    public static BulkCloneResult CloneAll(
        IReadOnlyList<GitHubRepoInfo> repos,
        string root,
        IProgress<BulkCloneProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(root);
        var failures = new List<BulkCloneFailure>();
        var cloned = 0;
        var skipped = 0;
        string? lastPath = null;

        for (var i = 0; i < repos.Count; i++)
        {
            if (cancellationToken.IsCancellationRequested) break;
            var repo = repos[i];
            var index = i + 1;
            var target = Path.Combine(root, SafeFolderName(repo.Name));

            if (Directory.Exists(target))
            {
                if (File.Exists(Path.Combine(target, ".git")) || Directory.Exists(Path.Combine(target, ".git")))
                {
                    skipped++;
                    progress?.Report(new BulkCloneProgress(index, repos.Count, repo.Name,
                        index * 100.0 / repos.Count, Loc.F("CloneUser_Skipped", repo.Name)));
                    continue;
                }
                if (Directory.EnumerateFileSystemEntries(target).Any())
                {
                    failures.Add(new BulkCloneFailure(repo.Name, Loc.F("CloneUser_TargetNotEmpty", target)));
                    progress?.Report(new BulkCloneProgress(index, repos.Count, repo.Name,
                        index * 100.0 / repos.Count, Loc.F("CloneUser_FailedOne", repo.Name)));
                    continue;
                }
            }

            progress?.Report(new BulkCloneProgress(index, repos.Count, repo.Name,
                (index - 1) * 100.0 / repos.Count, Loc.F("CloneUser_CloningOne", repo.Name)));

            try
            {
                GitService.Current.Clone(repo.CloneUrl, target,
                    new Progress<string>(line => progress?.Report(
                        new BulkCloneProgress(index, repos.Count, repo.Name,
                            ((index - 1) + 0.5) * 100.0 / repos.Count, line))),
                    new Progress<double>(p => progress?.Report(
                        new BulkCloneProgress(index, repos.Count, repo.Name,
                            ((index - 1) + Math.Clamp(p, 0, 100) / 100.0) * 100.0 / repos.Count,
                            Loc.F("CloneUser_Percent", repo.Name, (int)p)))));

                cloned++;
                lastPath = target;
                AppSettings.Current.AddManaged(target);
                progress?.Report(new BulkCloneProgress(index, repos.Count, repo.Name,
                    index * 100.0 / repos.Count, Loc.F("CloneUser_DoneOne", repo.Name)));
            }
            catch (Exception ex)
            {
                failures.Add(new BulkCloneFailure(repo.Name, ex.Message));
                progress?.Report(new BulkCloneProgress(index, repos.Count, repo.Name,
                    index * 100.0 / repos.Count, Loc.F("CloneUser_FailedOne", repo.Name)));
            }
        }

        return new BulkCloneResult(cloned, skipped, failures, lastPath);
    }

    private static string SafeFolderName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var chars = name.Select(c => invalid.Contains(c) ? '_' : c).ToArray();
        var result = new string(chars).Trim();
        return result.Length == 0 ? "repository" : result;
    }
}
