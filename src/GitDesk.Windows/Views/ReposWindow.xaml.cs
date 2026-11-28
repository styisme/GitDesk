using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using LibGit2Sharp;
using GitDesk.Windows.Services;
using Microsoft.Win32;

namespace GitDesk.Windows.Views;

/// <summary>
/// 仓库管理：维护一组本地仓库，支持批量更新（fetch + pull）、移出列表、删除本地目录。
/// 批量操作直接开独立的 Repository 实例，不影响主窗口当前打开的仓库。
/// </summary>
public partial class ReposWindow : Window
{
    private readonly ObservableCollection<RepoRow> _rows = new();
    private bool _busy;

    public ReposWindow()
    {
        InitializeComponent();
        Anim.WindowIn(this);
        RepoList.ItemsSource = _rows;
        LoadRows();
        Anim.StaggerItems(RepoList, 22, 10);
    }

    private void LoadRows()
    {
        var config = AppSettings.Current;
        config.EnsureManagedFromRecent();

        foreach (var path in config.ManagedRepos.ToList())
        {
            if (_rows.Any(r => string.Equals(r.Path, path, StringComparison.OrdinalIgnoreCase))) continue;
            var row = new RepoRow(path);
            RefreshInfo(row);
            _rows.Add(row);
        }
        UpdateSummary();
    }

    // ── 行内信息 ─────────────────────────────────────────

    private static void RefreshInfo(RepoRow row)
    {
        if (!Directory.Exists(row.Path))
        {
            row.Branch = "—";
            row.Detail = "目录已不存在";
            row.Status = "目录不存在";
            return;
        }

        try
        {
            using var repo = new Repository(row.Path);
            var head = repo.Head;
            row.Branch = repo.Info.IsHeadDetached ? "游离 HEAD" : (head.FriendlyName ?? "—");
            var dirty = CountDirty(repo);
            var ahead = head.TrackingDetails.AheadBy ?? 0;
            var behind = head.TrackingDetails.BehindBy ?? 0;
            row.Detail = dirty > 0
                ? $"{dirty} 项改动 · 领先 {ahead} / 落后 {behind}"
                : $"工作区干净 · 领先 {ahead} / 落后 {behind}";
            row.Status = "就绪";
        }
        catch (Exception ex)
        {
            row.Branch = "—";
            row.Detail = "读取失败";
            row.Status = "无法打开：" + ex.Message;
        }
    }

    private static int CountDirty(Repository repo)
    {
        return repo.RetrieveStatus()
            .Count(s => s.State != FileStatus.Ignored && s.State != FileStatus.Unaltered);
    }

    // ── 批量更新 ─────────────────────────────────────────

    private sealed record UpdateResult(bool Ok, string Status, string Branch, string Detail);

    private async void Update_Click(object sender, RoutedEventArgs e)
    {
        var selected = _rows.Where(r => r.IsChecked).ToList();
        if (selected.Count == 0)
        {
            MessageBox.Show(this, "先勾选要更新的仓库。", "批量更新",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        SetBusy(true);
        var ok = 0;
        var failed = 0;
        for (var i = 0; i < selected.Count; i++)
        {
            var row = selected[i];
            row.Status = "更新中…";
            SummaryText.Text = $"正在更新 {i + 1}/{selected.Count}：{row.Name}";

            var result = await Task.Run(() => UpdateOne(row.Path));
            row.Branch = result.Branch;
            row.Detail = result.Detail;
            row.Status = result.Status;
            if (result.Ok) ok++; else failed++;
        }
        SetBusy(false);
        SummaryText.Text = $"批量更新完成：成功 {ok} 个，失败 {failed} 个。";
    }

    private static UpdateResult UpdateOne(string path)
    {
        try
        {
            using var repo = new Repository(path);
            var fetchOptions = new FetchOptions { CredentialsProvider = CredentialFactory.Provider() };
            var remotes = repo.Network.Remotes.ToList();
            if (remotes.Count == 0)
                return new UpdateResult(false, "没有配置远程", "—", "—");

            // SSH 远程走系统 git（libgit2 托管层没有 SSH 私钥凭据），和主窗口保持一致
            if (remotes.Any(r => GitCli.LooksSsh(r.Url)))
                return UpdateOneSsh(path, repo, remotes);

            foreach (var remote in remotes)
                repo.Network.Fetch(remote.Name, remote.FetchRefSpecs.Select(r => r.Specification), fetchOptions);

            var head = repo.Head;
            if (repo.Info.IsHeadDetached || head.Tip is null)
            {
                var (a0, b0) = AheadBehind(head);
                return new UpdateResult(true, "已 fetch（游离 HEAD，未 pull）", head.FriendlyName ?? "游离 HEAD",
                    $"领先 {a0} / 落后 {b0}");
            }

            var branch = head.FriendlyName;
            if (!head.IsTracking)
            {
                var (a1, b1) = AheadBehind(head);
                return new UpdateResult(true, $"已 fetch（{branch} 无上游）", branch, $"领先 {a1} / 落后 {b1}");
            }

            var dirty = CountDirty(repo);
            var (ahead, behind) = AheadBehind(head);
            if (dirty > 0)
                return new UpdateResult(true, "有未提交改动，仅 fetch", branch,
                    $"{dirty} 项改动 · 领先 {ahead} / 落后 {behind}");

            if (behind == 0)
                return new UpdateResult(true, "已是最新", branch,
                    $"工作区干净 · 领先 {ahead} / 落后 {behind}");

            var (name, email) = AppSettings.Current.EffectiveSignature();
            var signature = new Signature(name, email, DateTimeOffset.Now);
            Commands.Pull(repo, signature, new PullOptions
            {
                FetchOptions = fetchOptions,
                MergeOptions = new MergeOptions { FastForwardStrategy = FastForwardStrategy.Default }
            });

            var newHead = repo.Head;
            var (na, nb) = AheadBehind(newHead);
            var nd = CountDirty(repo);
            return new UpdateResult(true, "已更新", newHead.FriendlyName ?? branch,
                $"{(nd > 0 ? nd + " 项改动" : "工作区干净")} · 领先 {na} / 落后 {nb}");
        }
        catch (Exception ex)
        {
            return new UpdateResult(false, "失败：" + ex.Message, "—", "—");
        }
    }

    private static UpdateResult UpdateOneSsh(string path, Repository repo, List<Remote> remotes)
    {
        var head = repo.Head;
        var branch = repo.Info.IsHeadDetached ? "游离 HEAD" : (head.FriendlyName ?? "—");

        if (repo.Info.IsHeadDetached || head.Tip is null || !head.IsTracking)
        {
            GitCli.Run(path, new[] { "fetch", "--all", "--prune" }, null, 300);
            var (a, b) = AheadBehind(head);
            return new UpdateResult(true, "已 fetch（无上游或游离 HEAD）", branch, $"领先 {a} / 落后 {b}");
        }

        var dirty = CountDirty(repo);
        if (dirty > 0)
        {
            GitCli.Run(path, new[] { "fetch", "--all", "--prune" }, null, 300);
            var (a, b) = AheadBehind(head);
            return new UpdateResult(true, "有未提交改动，仅 fetch", branch,
                $"{dirty} 项改动 · 领先 {a} / 落后 {b}");
        }

        GitCli.Run(path, new[] { "pull", "--ff-only" }, null, 300);
        var (na, nb) = AheadBehind(repo.Head);
        return new UpdateResult(true, "已更新", repo.Head.FriendlyName ?? branch, $"工作区干净 · 领先 {na} / 落后 {nb}");
    }

    private static (int Ahead, int Behind) AheadBehind(Branch head)
    {
        try { return (head.TrackingDetails.AheadBy ?? 0, head.TrackingDetails.BehindBy ?? 0); }
        catch { return (0, 0); }
    }

    // ── 添加 / 扫描 ──────────────────────────────────────

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { Title = "选择 Git 仓库目录（需包含 .git）" };
        if (dlg.ShowDialog(this) != true) return;

        var path = Path.TrimEndingDirectorySeparator(dlg.FolderName);
        if (!GitService.IsRepository(path))
        {
            MessageBox.Show(this, "这个目录不是 Git 仓库（没有找到 .git）。", "添加仓库",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        AddPath(path);
    }

    private async void Scan_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { Title = "选择要扫描的根目录（会查找其下的 Git 仓库）" };
        if (dlg.ShowDialog(this) != true) return;

        SetBusy(true);
        SummaryText.Text = "正在扫描…";
        var found = await Task.Run(() => ScanRepos(dlg.FolderName, 4));
        var added = 0;
        foreach (var path in found) if (AddPath(path)) added++;
        SetBusy(false);

        SummaryText.Text = $"扫描完成：发现 {found.Count} 个仓库，新增 {added} 个。";
    }

    private static List<string> ScanRepos(string root, int maxDepth)
    {
        var result = new List<string>();
        var stack = new Stack<(string Dir, int Depth)>();
        stack.Push((root, 0));

        while (stack.Count > 0)
        {
            var (dir, depth) = stack.Pop();
            if (!Directory.Exists(dir)) continue;

            if (Directory.Exists(Path.Combine(dir, ".git")))
                result.Add(Path.TrimEndingDirectorySeparator(dir));

            if (depth >= maxDepth) continue;

            IEnumerable<string> subs;
            try { subs = Directory.EnumerateDirectories(dir).ToList(); }
            catch { continue; }

            foreach (var sub in subs)
            {
                var name = Path.GetFileName(sub);
                if (name is ".git" or "node_modules" or "bin" or "obj" or ".vs" or "packages") continue;
                try
                {
                    if ((File.GetAttributes(sub) & FileAttributes.Hidden) != 0) continue;
                }
                catch { continue; }
                stack.Push((sub, depth + 1));
            }
        }
        return result;
    }

    private bool AddPath(string path)
    {
        path = Path.TrimEndingDirectorySeparator(path);
        if (_rows.Any(r => string.Equals(r.Path, path, StringComparison.OrdinalIgnoreCase))) return false;

        var config = AppSettings.Current;
        var isNew = config.AddManaged(path);
        if (!isNew && !config.ManagedRepos.Any(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase))) return false;

        var row = new RepoRow(path);
        RefreshInfo(row);
        _rows.Add(row);
        UpdateSummary();
        return true;
    }

    // ── 移出 / 删除 ──────────────────────────────────────

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        var selected = _rows.Where(r => r.IsChecked).ToList();
        if (selected.Count == 0)
        {
            MessageBox.Show(this, "先勾选要移出列表的仓库。", "移出列表",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        foreach (var row in selected)
        {
            AppSettings.Current.RemoveManaged(row.Path);
            _rows.Remove(row);
        }
        UpdateSummary();
        SummaryText.Text = $"已从列表移出 {selected.Count} 个仓库（磁盘文件未改动）。";
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        var selected = _rows.Where(r => r.IsChecked).ToList();
        if (selected.Count == 0)
        {
            MessageBox.Show(this, "先勾选要删除的仓库。", "删除本地仓库",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var openPath = GitService.Current.RepoPath;
        var openRow = selected.FirstOrDefault(r =>
            openPath is not null && string.Equals(r.Path, openPath, StringComparison.OrdinalIgnoreCase));
        if (openRow is not null)
        {
            MessageBox.Show(this, $"「{openRow.Name}」正在主窗口打开，不能删除。请先在主窗口关闭这个仓库，再回来删除。",
                "删除本地仓库", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var names = string.Join("\n", selected.Take(6).Select(r => "· " + r.Path));
        if (selected.Count > 6) names += $"\n… 还有 {selected.Count - 6} 个";

        var confirm = MessageBox.Show(this,
            $"将永久删除以下 {selected.Count} 个仓库的整个目录（包括 .git 和所有未提交的改动），无法恢复：\n\n{names}\n\n确定继续？",
            "删除本地仓库", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
        if (confirm != MessageBoxResult.Yes) return;

        var deleted = 0;
        var failed = 0;
        foreach (var row in selected.ToList())
        {
            try
            {
                ForceDelete(row.Path);
                AppSettings.Current.RemoveManaged(row.Path);
                _rows.Remove(row);
                deleted++;
            }
            catch (Exception ex)
            {
                row.Status = "删除失败：" + ex.Message;
                failed++;
            }
        }
        UpdateSummary();
        SummaryText.Text = $"删除完成：成功 {deleted} 个，失败 {failed} 个。";
    }

    /// <summary>清掉只读属性后递归删除，避免 .git 里的只读对象导致删除失败。</summary>
    private static void ForceDelete(string path)
    {
        foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
        {
            try { File.SetAttributes(file, FileAttributes.Normal); } catch { /* 忽略 */ }
        }
        foreach (var dir in Directory.EnumerateDirectories(path, "*", SearchOption.AllDirectories))
        {
            try { File.SetAttributes(dir, FileAttributes.Normal); } catch { /* 忽略 */ }
        }
        Directory.Delete(path, true);
    }

    // ── 其它交互 ─────────────────────────────────────────

    private void RepoList_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (RepoList.SelectedItem is not RepoRow row) return;
        if (!Directory.Exists(row.Path))
        {
            MessageBox.Show(this, "目录已不存在。", "打开仓库", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (Owner is MainWindow main)
        {
            main.OpenRepository(row.Path);
            Close();
        }
    }

    private void RowCheck_Click(object sender, RoutedEventArgs e) => UpdateSummary();

    private void AllCheck_Click(object sender, RoutedEventArgs e)
    {
        var value = AllCheck.IsChecked == true;
        foreach (var row in _rows) row.IsChecked = value;
    }

    private void UpdateSummary()
    {
        var selected = _rows.Count(r => r.IsChecked);
        CountText.Text = $"已选 {selected} / 共 {_rows.Count}";
        EmptyHint.Visibility = _rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        AllCheck.IsChecked = _rows.Count > 0 && selected == _rows.Count;
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        AddButton.IsEnabled = !busy;
        ScanButton.IsEnabled = !busy;
        UpdateButton.IsEnabled = !busy;
        RemoveButton.IsEnabled = !busy;
        DeleteButton.IsEnabled = !busy;
        AllCheck.IsEnabled = !busy;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (_busy)
        {
            e.Cancel = true;
            MessageBox.Show(this, "批量操作还在进行，请等它完成再关闭。", "仓库管理",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        base.OnClosing(e);
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}

/// <summary>仓库管理列表的一行。</summary>
public sealed class RepoRow : INotifyPropertyChanged
{
    private bool _isChecked;
    private string _branch = "—";
    private string _detail = "—";
    private string _status = "就绪";

    public RepoRow(string path)
    {
        Path = path;
        var trimmed = System.IO.Path.TrimEndingDirectorySeparator(path);
        Name = System.IO.Path.GetFileName(trimmed);
        if (string.IsNullOrEmpty(Name)) Name = trimmed;
    }

    public string Path { get; }
    public string Name { get; }

    public bool IsChecked
    {
        get => _isChecked;
        set
        {
            if (_isChecked == value) return;
            _isChecked = value;
            OnPropertyChanged(nameof(IsChecked));
        }
    }

    public string Branch
    {
        get => _branch;
        set
        {
            if (_branch == value) return;
            _branch = value;
            OnPropertyChanged(nameof(Branch));
        }
    }

    public string Detail
    {
        get => _detail;
        set
        {
            if (_detail == value) return;
            _detail = value;
            OnPropertyChanged(nameof(Detail));
        }
    }

    public string Status
    {
        get => _status;
        set
        {
            if (_status == value) return;
            _status = value;
            OnPropertyChanged(nameof(Status));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged(string name) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
