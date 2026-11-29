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
            row.Detail = Loc.T("Repos_DetailMissing");
            row.Status = Loc.T("Repos_StatusMissing");
            return;
        }

        try
        {
            using var repo = new Repository(row.Path);
            var head = repo.Head;
            row.Branch = repo.Info.IsHeadDetached ? Loc.T("Repos_Detached") : (head.FriendlyName ?? "—");
            var dirty = CountDirty(repo);
            var ahead = head.TrackingDetails.AheadBy ?? 0;
            var behind = head.TrackingDetails.BehindBy ?? 0;
            row.Detail = dirty > 0
                ? Loc.F("Repos_Dirty", dirty, ahead, behind)
                : Loc.F("Repos_Clean", ahead, behind);
            row.Status = Loc.T("Repos_Ready");
        }
        catch (Exception ex)
        {
            row.Branch = "—";
            row.Detail = Loc.T("Repos_ReadFailed");
            row.Status = Loc.F("Repos_OpenFailed", ex.Message);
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
            MessageBox.Show(this, Loc.T("Repos_SelectUpdate"), Loc.T("Repos_UpdateTitle"),
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        SetBusy(true);
        var ok = 0;
        var failed = 0;
        for (var i = 0; i < selected.Count; i++)
        {
            var row = selected[i];
            row.Status = Loc.T("Repos_UpdatingState");
            SummaryText.Text = Loc.F("Repos_Updating", i + 1, selected.Count, row.Name);

            var result = await Task.Run(() => UpdateOne(row.Path));
            row.Branch = result.Branch;
            row.Detail = result.Detail;
            row.Status = result.Status;
            if (result.Ok) ok++; else failed++;
        }
        SetBusy(false);
        SummaryText.Text = Loc.F("Repos_UpdateDone", ok, failed);
    }

    private static UpdateResult UpdateOne(string path)
    {
        try
        {
            using var repo = new Repository(path);
            var fetchOptions = new FetchOptions
            {
                CredentialsProvider = CredentialFactory.Provider()
            };
            ProxyService.Apply(fetchOptions);
            var remotes = repo.Network.Remotes.ToList();
            if (remotes.Count == 0)
                return new UpdateResult(false, Loc.T("Repos_NoRemote"), "—", "—");

            // SSH 远程走系统 git（libgit2 托管层没有 SSH 私钥凭据），和主窗口保持一致
            if (remotes.Any(r => GitCli.LooksSsh(r.Url)))
                return UpdateOneSsh(path, repo, remotes);

            foreach (var remote in remotes)
                repo.Network.Fetch(remote.Name, remote.FetchRefSpecs.Select(r => r.Specification), fetchOptions);

            var head = repo.Head;
            if (repo.Info.IsHeadDetached || head.Tip is null)
            {
                var (a0, b0) = AheadBehind(head);
                return new UpdateResult(true, Loc.T("Repos_FetchedDetached"), head.FriendlyName ?? Loc.T("Repos_Detached"),
                    Loc.F("Repos_BranchAheadBehind", a0, b0));
            }

            var branch = head.FriendlyName;
            if (!head.IsTracking)
            {
                var (a1, b1) = AheadBehind(head);
                return new UpdateResult(true, Loc.F("Repos_FetchedNoUpstream", branch), branch, Loc.F("Repos_BranchAheadBehind", a1, b1));
            }

            var dirty = CountDirty(repo);
            var (ahead, behind) = AheadBehind(head);
            if (dirty > 0)
                return new UpdateResult(true, Loc.T("Repos_DirtyFetch"), branch,
                    Loc.F("Repos_Dirty", dirty, ahead, behind));

            if (behind == 0)
                return new UpdateResult(true, Loc.T("Repos_UpToDate"), branch,
                    Loc.F("Repos_Clean", ahead, behind));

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
            return new UpdateResult(true, Loc.T("Repos_Updated"), newHead.FriendlyName ?? branch,
                nd > 0 ? Loc.F("Repos_Dirty", nd, na, nb) : Loc.F("Repos_Clean", na, nb));
        }
        catch (Exception ex)
        {
            return new UpdateResult(false, Loc.F("Repos_Failed", ex.Message), "—", "—");
        }
    }

    private static UpdateResult UpdateOneSsh(string path, Repository repo, List<Remote> remotes)
    {
        var head = repo.Head;
        var branch = repo.Info.IsHeadDetached ? Loc.T("Repos_Detached") : (head.FriendlyName ?? "—");

        if (repo.Info.IsHeadDetached || head.Tip is null || !head.IsTracking)
        {
            GitCli.Run(path, new[] { "fetch", "--all", "--prune" }, null, 300);
            var (a, b) = AheadBehind(head);
            return new UpdateResult(true, Loc.T("Repos_NoUpstreamOrDetached"), branch, Loc.F("Repos_BranchAheadBehind", a, b));
        }

        var dirty = CountDirty(repo);
        if (dirty > 0)
        {
            GitCli.Run(path, new[] { "fetch", "--all", "--prune" }, null, 300);
            var (a, b) = AheadBehind(head);
            return new UpdateResult(true, Loc.T("Repos_DirtyFetch"), branch,
                Loc.F("Repos_Dirty", dirty, a, b));
        }

        GitCli.Run(path, new[] { "pull", "--ff-only" }, null, 300);
        var (na, nb) = AheadBehind(repo.Head);
        return new UpdateResult(true, Loc.T("Repos_Updated"), repo.Head.FriendlyName ?? branch, Loc.F("Repos_Clean", na, nb));
    }

    private static (int Ahead, int Behind) AheadBehind(Branch head)
    {
        try { return (head.TrackingDetails.AheadBy ?? 0, head.TrackingDetails.BehindBy ?? 0); }
        catch { return (0, 0); }
    }

    // ── 添加 / 扫描 ──────────────────────────────────────

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { Title = Loc.T("Repos_ChooseTitle") };
        if (dlg.ShowDialog(this) != true) return;

        var path = Path.TrimEndingDirectorySeparator(dlg.FolderName);
        if (!GitService.IsRepository(path))
        {
            MessageBox.Show(this, Loc.T("Repos_NotRepo"), Loc.T("Repos_AddTitle"),
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        AddPath(path);
    }

    private async void Scan_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { Title = Loc.T("Repos_ScanTitle") };
        if (dlg.ShowDialog(this) != true) return;

        SetBusy(true);
        SummaryText.Text = Loc.T("Repos_Scanning");
        var found = await Task.Run(() => ScanRepos(dlg.FolderName, 4));
        var added = 0;
        foreach (var path in found) if (AddPath(path)) added++;
        SetBusy(false);

        SummaryText.Text = Loc.F("Repos_ScanDone", found.Count, added);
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
            MessageBox.Show(this, Loc.T("Repos_SelectRemove"), Loc.T("Repos_Remove"),
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        foreach (var row in selected)
        {
            AppSettings.Current.RemoveManaged(row.Path);
            _rows.Remove(row);
        }
        UpdateSummary();
        SummaryText.Text = Loc.F("Repos_Removed", selected.Count);
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        var selected = _rows.Where(r => r.IsChecked).ToList();
        if (selected.Count == 0)
        {
            MessageBox.Show(this, Loc.T("Repos_SelectDelete"), Loc.T("Repos_Delete"),
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var openPath = GitService.Current.RepoPath;
        var openRow = selected.FirstOrDefault(r =>
            openPath is not null && string.Equals(r.Path, openPath, StringComparison.OrdinalIgnoreCase));
        if (openRow is not null)
        {
            MessageBox.Show(this, Loc.F("Repos_DeleteOpen", openRow.Name),
                Loc.T("Repos_Delete"), MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var names = string.Join("\n", selected.Take(6).Select(r => "· " + r.Path));
        if (selected.Count > 6) names += "\n" + Loc.F("Repos_DeleteMore", selected.Count - 6);

        var confirm = MessageBox.Show(this,
            Loc.F("Repos_DeleteConfirm", selected.Count, names),
            Loc.T("Repos_Delete"), MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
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
                row.Status = Loc.F("Repos_DeleteFailed", ex.Message);
                failed++;
            }
        }
        UpdateSummary();
        SummaryText.Text = Loc.F("Repos_Deleted", deleted, failed);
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
            MessageBox.Show(this, Loc.T("Repos_DirMissing"), Loc.T("Repos_OpenTitle"), MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (Owner is MainWindow main)
        {
            main.OpenRepository(row.Path);
            Close();
        }
    }

    private void NewWindow_Click(object sender, RoutedEventArgs e)
    {
        if (RepoList.SelectedItem is not RepoRow row)
        {
            MessageBox.Show(this, Loc.T("Repos_SelectNewWindow"), Loc.T("Repos_OpenTitle"),
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (!Directory.Exists(row.Path))
        {
            MessageBox.Show(this, Loc.T("Repos_DirMissing"), Loc.T("Repos_OpenTitle"),
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var window = new MainWindow { SecondaryWindow = true };
        window.OpenRepository(row.Path);
        window.Show();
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
        CountText.Text = Loc.F("Repos_Count", selected, _rows.Count);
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
            MessageBox.Show(this, Loc.T("Repos_BusyClose"), Loc.T("Repos_Title"),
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
    private string _status = Loc.T("Repos_Ready");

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
