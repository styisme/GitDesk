using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GitDesk.Windows.Services;

namespace GitDesk.Windows.Views;

/// <summary>当前仓库的高级设置：Topics、默认分支、可见性、归档、协作者与分支保护。</summary>
public partial class GitHubManageWindow : Window
{
    private readonly GitHubService _service;
    private GitHubRepositoryInfo _repo;
    private List<GitHubBranchInfo> _branches = new();
    private List<GitHubCollaboratorInfo> _collaborators = new();
    private GitHubBranchProtectionInfo? _protection;
    private bool _loading;

    public GitHubManageWindow(GitHubService service, GitHubRepositoryInfo repo)
    {
        InitializeComponent();
        Anim.WindowIn(this);
        _service = service;
        _repo = repo;
        PermissionCombo.ItemsSource = new[] { "pull", "triage", "push", "maintain", "admin" };
        PermissionCombo.SelectedItem = "push";
        Loaded += Window_Loaded;
        FillRepo();
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        Loaded -= Window_Loaded;
        await ReloadAsync();
    }

    private void FillRepo()
    {
        RepoText.Text = _repo.FullName;
        var visibility = _repo.IsPrivate ? Loc.T("GitHub_Private") : Loc.T("GitHub_Public");
        var archived = _repo.Archived ? " · " + Loc.T("GitHub_Archived") : "";
        RepoMetaText.Text = $"{visibility}{archived} · {_repo.HtmlUrl}";
        TopicsBox.Text = string.Join(", ", _repo.Topics);
        PrivateCheck.IsChecked = _repo.IsPrivate;
        ArchiveButton.Content = _repo.Archived
            ? Loc.T("GitHub_UnarchiveRepo")
            : Loc.T("GitHub_ArchiveRepo");
    }

    private async Task ReloadAsync()
    {
        if (_loading) return;
        _loading = true;
        try
        {
            StatusText.Text = Loc.T("GitHub_Loading");
            _repo = await _service.GetRepoAsync();
            _branches = await _service.GetBranchesAsync();
            DefaultBranchCombo.ItemsSource = _branches.Select(b => b.Name).ToList();
            DefaultBranchCombo.SelectedItem = _repo.DefaultBranch;
            ProtectionBranchCombo.ItemsSource = _branches.Select(b => b.Name).ToList();
            ProtectionBranchCombo.SelectedItem = _repo.DefaultBranch;
            FillRepo();
            await LoadCollaboratorsAsync();
            await LoadProtectionAsync(_repo.DefaultBranch);
            StatusText.Text = Loc.T("GitHub_Ready");
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            Ui.ShowError(ex);
        }
        finally
        {
            _loading = false;
        }
    }

    private async Task LoadCollaboratorsAsync()
    {
        _collaborators = await _service.GetCollaboratorsAsync();
        CollaboratorList.ItemsSource = null;
        CollaboratorList.ItemsSource = _collaborators;
        RemoveCollaboratorButton.IsEnabled = false;
    }

    private async Task LoadProtectionAsync(string branch)
    {
        if (branch.Length == 0) return;
        _protection = await _service.GetBranchProtectionAsync(branch);
        if (_protection.Enabled)
        {
            ProtectionStatusText.Text = Loc.F("GitHub_ProtectionOn", branch, _protection.RequiredApprovals);
            ProtectionStatusText.Foreground = (Brush)FindResource("TextBrush");
            ProtectButton.IsEnabled = false;
            UnprotectButton.IsEnabled = true;
        }
        else
        {
            ProtectionStatusText.Text = Loc.F("GitHub_ProtectionOff", branch);
            ProtectionStatusText.Foreground = (Brush)FindResource("TextTertiaryBrush");
            ProtectButton.IsEnabled = true;
            UnprotectButton.IsEnabled = false;
        }
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            StatusText.Text = Loc.T("GitHub_Saving");
            var topics = TopicsBox.Text.Split(new[] { ',', '，', ' ', ';', '；' },
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct().ToList();
            await _service.UpdateTopicsAsync(topics);
            var branch = DefaultBranchCombo.SelectedItem as string ?? _repo.DefaultBranch;
            _repo = await _service.UpdateDefaultBranchAsync(branch);
            if ((PrivateCheck.IsChecked == true) != _repo.IsPrivate)
                _repo = await _service.UpdateVisibilityAsync(PrivateCheck.IsChecked == true);
            FillRepo();
            StatusText.Text = Loc.T("GitHub_AdvancedSaved");
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            Ui.ShowError(ex);
        }
    }

    private async void Rename_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new PromptWindow(Loc.T("GitHub_RenameRepo"), Loc.T("GitHub_RenameRepoPrompt"), _repo.Name)
        {
            Owner = this
        };
        if (dlg.ShowDialog() != true) return;
        var name = dlg.Value;
        if (!System.Text.RegularExpressions.Regex.IsMatch(name, @"^[A-Za-z0-9._-]+$"))
        {
            Ui.Info(Loc.T("GitHub_NewRepoNameInvalid"));
            return;
        }
        if (!Ui.Confirm(Loc.F("GitHub_RenameRepoConfirm", _repo.FullName, name))) return;
        try
        {
            StatusText.Text = Loc.T("GitHub_Saving");
            var updated = await _service.RenameRepositoryAsync(name);
            var oldFullName = _repo.FullName;
            _repo = updated;
            try
            {
                var remotes = GitService.Current.Remotes();
                var origin = remotes.FirstOrDefault(r => r.Name == "origin") ?? remotes.FirstOrDefault();
                if (origin is not null)
                {
                    var oldUrl = origin.Url;
                    var newUrl = oldUrl.Replace(oldFullName, updated.FullName, StringComparison.OrdinalIgnoreCase)
                                 .Replace(_repo.Name + ".git", updated.Name + ".git",
                                     StringComparison.OrdinalIgnoreCase);
                    GitService.Current.UpdateRemoteUrl(origin.Name, newUrl);
                }
            }
            catch
            {
                // 远程地址更新失败时仍保留仓库重命名结果
            }
            FillRepo();
            StatusText.Text = Loc.F("GitHub_Renamed", updated.FullName);
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            Ui.ShowError(ex);
        }
    }

    private async void Visibility_Click(object sender, RoutedEventArgs e)
    {
        var makePrivate = !_repo.IsPrivate;
        var question = makePrivate
            ? Loc.F("GitHub_MakePrivateConfirm", _repo.FullName)
            : Loc.F("GitHub_MakePublicConfirm", _repo.FullName);
        if (!Ui.Confirm(question)) return;
        try
        {
            _repo = await _service.UpdateVisibilityAsync(makePrivate);
            FillRepo();
            StatusText.Text = makePrivate ? Loc.T("GitHub_NowPrivate") : Loc.T("GitHub_NowPublic");
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            Ui.ShowError(ex);
        }
    }

    private async void Archive_Click(object sender, RoutedEventArgs e)
    {
        var archive = !_repo.Archived;
        if (!Ui.Confirm(archive
                ? Loc.F("GitHub_ArchiveConfirm", _repo.FullName)
                : Loc.F("GitHub_UnarchiveConfirm", _repo.FullName)))
            return;
        try
        {
            _repo = await _service.UpdateArchiveAsync(archive);
            FillRepo();
            StatusText.Text = archive ? Loc.T("GitHub_ArchivedNow") : Loc.T("GitHub_UnarchivedNow");
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            Ui.ShowError(ex);
        }
    }

    private async void AddCollaborator_Click(object sender, RoutedEventArgs e)
    {
        var login = CollaboratorBox.Text.Trim();
        if (login.Length == 0)
        {
            Ui.Info(Loc.T("GitHub_CollaboratorLogin"));
            return;
        }
        var permission = PermissionCombo.SelectedItem as string ?? "push";
        try
        {
            await _service.AddCollaboratorAsync(login, permission);
            CollaboratorBox.Clear();
            await LoadCollaboratorsAsync();
            StatusText.Text = Loc.F("GitHub_CollaboratorAdded", login);
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            Ui.ShowError(ex);
        }
    }

    private async void RemoveCollaborator_Click(object sender, RoutedEventArgs e)
    {
        if (CollaboratorList.SelectedItem is not GitHubCollaboratorInfo selected) return;
        if (!Ui.Confirm(Loc.F("GitHub_RemoveCollaboratorConfirm", selected.Login))) return;
        try
        {
            await _service.RemoveCollaboratorAsync(selected.Login);
            await LoadCollaboratorsAsync();
            StatusText.Text = Loc.F("GitHub_CollaboratorRemoved", selected.Login);
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            Ui.ShowError(ex);
        }
    }

    private void CollaboratorList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        => RemoveCollaboratorButton.IsEnabled = CollaboratorList.SelectedItem is GitHubCollaboratorInfo;

    private async void ProtectionBranch_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        var branch = ProtectionBranchCombo.SelectedItem as string;
        if (branch is null) return;
        try { await LoadProtectionAsync(branch); }
        catch (Exception ex) { StatusText.Text = ex.Message; }
    }

    private async void Protect_Click(object sender, RoutedEventArgs e)
    {
        var branch = ProtectionBranchCombo.SelectedItem as string ?? _repo.DefaultBranch;
        try
        {
            _protection = await _service.SetBranchProtectionAsync(branch);
            await LoadProtectionAsync(branch);
            StatusText.Text = Loc.F("GitHub_ProtectionEnabled", branch);
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            Ui.ShowError(ex);
        }
    }

    private async void Unprotect_Click(object sender, RoutedEventArgs e)
    {
        var branch = ProtectionBranchCombo.SelectedItem as string ?? _repo.DefaultBranch;
        if (!Ui.Confirm(Loc.F("GitHub_DisableProtectionConfirm", branch))) return;
        try
        {
            await _service.DeleteBranchProtectionAsync(branch);
            await LoadProtectionAsync(branch);
            StatusText.Text = Loc.F("GitHub_ProtectionDisabled", branch);
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            Ui.ShowError(ex);
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
