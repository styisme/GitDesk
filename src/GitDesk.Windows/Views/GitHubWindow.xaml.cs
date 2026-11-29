using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GitDesk.Windows.Services;
using Microsoft.Win32;

namespace GitDesk.Windows.Views;

/// <summary>
/// GitHub 协作工具：创建 PR、远程 Tag、Release，并下载 Actions 构建产物。
/// 网络请求全部通过 GitHubService，沿用设置里的代理与 Token。
/// </summary>
public partial class GitHubWindow : Window
{
    private GitHubRepoRef? _repoRef;
    private GitHubService? _service;
    private GitHubRepositoryInfo? _repo;
    private List<GitHubBranchInfo> _branches = new();
    private List<GitHubArtifactInfo> _artifacts = new();
    private List<GitHubReleaseInfo> _releases = new();
    private GitHubArtifactInfo? _selectedArtifact;
    private ReleaseRow? _selectedRelease;
    private bool _loading;

    private sealed record ReleaseRow(string Tag, string Summary, string HtmlUrl);

    public GitHubWindow(string repoPath, bool autoLoad = true)
    {
        InitializeComponent();
        Anim.WindowIn(this);
        RepoText.ToolTip = repoPath;
        ResolveRemote();
        if (autoLoad) Loaded += Window_Loaded;
    }

    private static GitService Git => GitService.Current;

    private void ResolveRemote()
    {
        try
        {
            var remotes = Git.Remotes();
            var name = Git.DefaultRemoteName();
            var remote = remotes.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.Ordinal))
                         ?? remotes.FirstOrDefault();
            _repoRef = GitHubRepoRef.TryParseRemote(remote?.Url)
                       ?? GitHubRepoRef.TryParseRemote(remote?.PushUrl);
            if (_repoRef is null)
            {
                RepoText.Text = Loc.T("GitHub_NoRemote");
                RepoMetaText.Text = Loc.T("GitHub_NoRemoteHint");
                AuthText.Text = "";
                UpdateActionAvailability();
                return;
            }

            RepoText.Text = _repoRef.FullName;
            RepoMetaText.Text = remote?.Url ?? $"https://github.com/{_repoRef.FullName}";
            try
            {
                _service = new GitHubService(_repoRef);
                AuthText.Text = Loc.T("GitHub_AuthOk");
                AuthText.Foreground = (Brush)FindResource("TextTertiaryBrush");
            }
            catch (GitException ex)
            {
                _service = null;
                AuthText.Text = ex.Message;
                AuthText.Foreground = (Brush)FindResource("DangerBrush");
            }
        }
        catch (Exception ex)
        {
            RepoText.Text = Loc.T("GitHub_NoRemote");
            RepoMetaText.Text = ex.Message;
            AuthText.Text = "";
        }
        UpdateActionAvailability();
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        Loaded -= Window_Loaded;
        await LoadAllAsync();
    }

    /// <summary>供离屏联调使用：显式加载一次 GitHub 数据。</summary>
    public Task LoadDataAsync() => LoadAllAsync();

    private async Task LoadAllAsync()
    {
        if (_service is null) return;

        SetBusy(true, Loc.T("GitHub_Loading"));
        try
        {
            var repoTask = _service.GetRepoAsync();
            var branchesTask = _service.GetBranchesAsync();
            var releasesTask = _service.GetReleasesAsync();
            var artifactsTask = _service.GetArtifactsAsync();

            await Task.WhenAll(repoTask, branchesTask, releasesTask, artifactsTask);

            _repo = repoTask.Result;
            _branches = branchesTask.Result;
            _releases = releasesTask.Result;
            _artifacts = artifactsTask.Result;

            FillBranches();
            BindArtifacts();
            BindReleases();
            FillSettings();

            var visibility = _repo.IsPrivate ? Loc.T("GitHub_PrivateRepo") : Loc.T("GitHub_PublicRepo");
            RepoMetaText.Text = Loc.F("GitHub_RepoMeta", _repo.DefaultBranch, visibility,
                _releases.Count, _artifacts.Count);
            AuthText.Text = Loc.T("GitHub_AuthOk");
            StatusText.Text = Loc.F("GitHub_Loaded", _repo.FullName, _repo.DefaultBranch);
        }
        catch (Exception ex)
        {
            StatusText.Text = Loc.F("GitHub_LoadFailed", ex.Message);
            Ui.ShowError(ex);
        }
        finally
        {
            SetBusy(false, null);
        }
    }

    private void FillBranches()
    {
        var names = _branches.Select(b => b.Name).ToList();
        var current = Git.CurrentBranchName;
        var defaultBranch = _repo?.DefaultBranch ?? names.FirstOrDefault() ?? "";

        PrHeadCombo.ItemsSource = names;
        PrBaseCombo.ItemsSource = names;
        ReleaseTargetCombo.ItemsSource = names;

        PrHeadCombo.SelectedItem = names.Contains(current) ? current : names.FirstOrDefault();
        PrBaseCombo.SelectedItem = names.Contains(defaultBranch) ? defaultBranch : names.FirstOrDefault();
        ReleaseTargetCombo.SelectedItem = names.Contains(defaultBranch) ? defaultBranch : names.FirstOrDefault();
    }

    private void FillSettings()
    {
        if (_repo is null) return;
        DescriptionBox.Text = _repo.Description;
        HomepageBox.Text = _repo.Homepage;
        IssuesCheck.IsChecked = _repo.HasIssues;
        ProjectsCheck.IsChecked = _repo.HasProjects;
        UpdateActionAvailability();
    }

    private void BindArtifacts()
    {
        ArtifactList.ItemsSource = _artifacts;
        ArtifactList.Visibility = _artifacts.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        ArtifactEmptyText.Visibility = _artifacts.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        _selectedArtifact = null;
        UpdateActionAvailability();
    }

    private void BindReleases()
    {
        var rows = _releases.Select(r =>
        {
            var flags = new List<string>();
            if (r.Draft) flags.Add(Loc.T("GitHub_Draft"));
            if (r.Prerelease) flags.Add(Loc.T("GitHub_PreRelease"));
            if (flags.Count == 0) flags.Add(Loc.T("GitHub_ReleasePublished"));
            var summary = $"{r.Name} · {string.Join(" · ", flags)} · {Loc.F("GitHub_Assets", r.AssetCount)}";
            return new ReleaseRow(r.TagName, summary, r.HtmlUrl);
        }).ToList();

        ReleaseList.ItemsSource = rows;
        ReleaseList.Visibility = rows.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        ReleaseEmptyText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        _selectedRelease = null;
        UpdateActionAvailability();
    }

    private void SetBusy(bool busy, string? status)
    {
        _loading = busy;
        if (!string.IsNullOrEmpty(status)) StatusText.Text = status;
        UpdateActionAvailability();
    }

    private void UpdateActionAvailability()
    {
        var canCall = _service is not null && !_loading;
        RefreshButton.IsEnabled = canCall;
        SaveSettingsButton.IsEnabled = canCall && _repo is not null;
        CreatePrButton.IsEnabled = canCall;
        CreateReleaseButton.IsEnabled = canCall;
        CreateTagButton.IsEnabled = canCall;
        RefreshArtifactsButton.IsEnabled = canCall;
        DeleteArtifactButton.IsEnabled = canCall && _selectedArtifact is not null;
        DownloadButton.IsEnabled = canCall && _selectedArtifact is { Expired: false };
        OpenReleaseButton.IsEnabled = !_loading && _selectedRelease is not null;
        OpenBrowserButton.IsEnabled = _repoRef is not null;
    }

    private void Manage_Click(object sender, RoutedEventArgs e) => OpenManageWindow();
    private void Pulls_Click(object sender, RoutedEventArgs e) => OpenPullsWindow();
    private void Releases_Click(object sender, RoutedEventArgs e) => OpenReleasesWindow();
    private void Actions_Click(object sender, RoutedEventArgs e) => OpenActionsWindow();
    private void Issues_Click(object sender, RoutedEventArgs e) => OpenIssuesWindow();
    private void Account_Click(object sender, RoutedEventArgs e) => OpenAccountWindow();

    private void OpenManageWindow()
    {
        if (_service is null || _repo is null) { Ui.Info(Loc.T("GitHub_SettingsRequiresRepo")); return; }
        new GitHubManageWindow(_service, _repo) { Owner = this }.ShowDialog();
        _ = LoadAllAsync();
    }

    private void OpenPullsWindow()
    {
        if (_service is null) { Ui.Info(Loc.T("GitHub_SettingsRequiresRepo")); return; }
        new GitHubPullsWindow(_service) { Owner = this }.ShowDialog();
    }

    private void OpenReleasesWindow()
    {
        if (_service is null) { Ui.Info(Loc.T("GitHub_SettingsRequiresRepo")); return; }
        new GitHubReleasesWindow(_service) { Owner = this }.ShowDialog();
        _ = LoadAllAsync();
    }

    private void OpenActionsWindow()
    {
        if (_service is null) { Ui.Info(Loc.T("GitHub_SettingsRequiresRepo")); return; }
        new GitHubActionsWindow(_service, _repo?.DefaultBranch ?? "") { Owner = this }.ShowDialog();
        _ = LoadAllAsync();
    }

    private void OpenIssuesWindow()
    {
        if (_service is null) { Ui.Info(Loc.T("GitHub_SettingsRequiresRepo")); return; }
        new GitHubIssuesWindow(_service) { Owner = this }.ShowDialog();
    }

    private void OpenAccountWindow()
    {
        if (_service is null) { Ui.Info(Loc.T("GitHub_SettingsRequiresRepo")); return; }
        new GitHubAccountWindow(_service) { Owner = this }.ShowDialog();
    }

    private async void DeleteArtifact_Click(object sender, RoutedEventArgs e)
    {
        if (_service is null || _selectedArtifact is null) return;
        if (!Ui.Confirm(Loc.F("GitHub_DeleteArtifactConfirm", _selectedArtifact.Name))) return;
        var name = _selectedArtifact.Name;
        try
        {
            await _service.DeleteArtifactAsync(_selectedArtifact.Id);
            _artifacts = await _service.GetArtifactsAsync();
            BindArtifacts();
            StatusText.Text = Loc.F("GitHub_ArtifactDeleted", name);
        }
        catch (Exception ex)
        {
            StatusText.Text = Loc.F("GitHub_LoadFailed", ex.Message);
            Ui.ShowError(ex);
        }
    }

    private void NewRepo_Click(object sender, RoutedEventArgs e)
    {
        new CreateGitHubRepoWindow { Owner = this }.ShowDialog();
    }

    private async void SaveSettings_Click(object sender, RoutedEventArgs e)
    {
        if (_service is null || _repo is null)
        {
            Ui.Info(Loc.T("GitHub_SettingsRequiresRepo"));
            return;
        }

        SetBusy(true, Loc.T("GitHub_SavingSettings"));
        try
        {
            _repo = await _service.UpdateRepositoryAsync(
                DescriptionBox.Text.Trim(),
                HomepageBox.Text.Trim(),
                IssuesCheck.IsChecked == true,
                _repo.HasWiki,
                ProjectsCheck.IsChecked == true);
            FillSettings();
            StatusText.Text = Loc.T("GitHub_SettingsSaved");
            Ui.Info(Loc.T("GitHub_SettingsSaved"));
        }
        catch (Exception ex)
        {
            StatusText.Text = Loc.F("GitHub_LoadFailed", ex.Message);
            Ui.ShowError(ex);
        }
        finally
        {
            SetBusy(false, null);
        }
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await LoadAllAsync();

    private async void RefreshArtifacts_Click(object sender, RoutedEventArgs e)
    {
        if (_service is null) return;
        SetBusy(true, Loc.T("GitHub_Loading"));
        try
        {
            _artifacts = await _service.GetArtifactsAsync();
            BindArtifacts();
            StatusText.Text = Loc.F("GitHub_ArtifactsLoaded", _artifacts.Count);
        }
        catch (Exception ex)
        {
            StatusText.Text = Loc.F("GitHub_LoadFailed", ex.Message);
            Ui.ShowError(ex);
        }
        finally
        {
            SetBusy(false, null);
        }
    }

    private async void CreatePr_Click(object sender, RoutedEventArgs e)
    {
        if (_service is null) return;
        var title = PrTitleBox.Text.Trim();
        if (title.Length == 0)
        {
            Ui.Info(Loc.T("GitHub_PRTitleRequired"));
            return;
        }
        if (PrHeadCombo.SelectedItem is not string head || PrBaseCombo.SelectedItem is not string baseBranch)
        {
            Ui.Info(Loc.T("GitHub_PRNeedsBranches"));
            return;
        }
        if (string.Equals(head, baseBranch, StringComparison.Ordinal))
        {
            Ui.Info(Loc.T("GitHub_PRSameBranch"));
            return;
        }

        SetBusy(true, Loc.T("GitHub_PRCreating"));
        try
        {
            var info = await _service.CreatePullRequestAsync(
                title, head, baseBranch, PrBodyBox.Text.Trim(), PrDraftCheck.IsChecked == true);
            StatusText.Text = Loc.F("GitHub_PRCreated", info.Number, info.Title);
            Ui.Info(Loc.F("GitHub_PRCreatedWithUrl", info.Number, info.Title, info.HtmlUrl));
        }
        catch (Exception ex)
        {
            StatusText.Text = Loc.F("GitHub_LoadFailed", ex.Message);
            Ui.ShowError(ex);
        }
        finally
        {
            SetBusy(false, null);
        }
    }

    private async void CreateRelease_Click(object sender, RoutedEventArgs e)
    {
        if (_service is null) return;
        var tag = TagBox.Text.Trim();
        if (tag.Length == 0)
        {
            Ui.Info(Loc.T("GitHub_TagRequired"));
            return;
        }
        var target = ReleaseTargetCombo.SelectedItem as string ?? _repo?.DefaultBranch;
        if (string.IsNullOrEmpty(target))
        {
            Ui.Info(Loc.T("GitHub_PRNeedsBranches"));
            return;
        }

        SetBusy(true, Loc.T("GitHub_Releasing"));
        try
        {
            var info = await _service.CreateReleaseAsync(
                tag, target, ReleaseNameBox.Text.Trim(), ReleaseBodyBox.Text.Trim(),
                ReleaseDraftCheck.IsChecked == true, ReleasePreCheck.IsChecked == true);
            StatusText.Text = Loc.F("GitHub_ReleaseCreated", info.TagName, info.HtmlUrl);
            Ui.Info(Loc.F("GitHub_ReleaseCreatedWithUrl", info.TagName, info.HtmlUrl));
            _releases = await _service.GetReleasesAsync();
            BindReleases();
        }
        catch (Exception ex)
        {
            StatusText.Text = Loc.F("GitHub_LoadFailed", ex.Message);
            Ui.ShowError(ex);
        }
        finally
        {
            SetBusy(false, null);
        }
    }

    private async void CreateTag_Click(object sender, RoutedEventArgs e)
    {
        if (_service is null) return;
        var tag = TagBox.Text.Trim();
        if (tag.Length == 0)
        {
            Ui.Info(Loc.T("GitHub_TagRequired"));
            return;
        }
        var target = ReleaseTargetCombo.SelectedItem as string ?? _repo?.DefaultBranch;
        if (string.IsNullOrEmpty(target)) return;

        SetBusy(true, Loc.T("GitHub_Tagging"));
        try
        {
            var info = await _service.CreateTagAsync(tag, target);
            StatusText.Text = Loc.F("GitHub_TagCreated", target, info.Name);
        }
        catch (Exception ex)
        {
            StatusText.Text = Loc.F("GitHub_LoadFailed", ex.Message);
            Ui.ShowError(ex);
        }
        finally
        {
            SetBusy(false, null);
        }
    }

    private async void Download_Click(object sender, RoutedEventArgs e)
    {
        if (_service is null || _selectedArtifact is null) return;
        var artifact = _selectedArtifact;
        if (artifact.Expired)
        {
            Ui.Info(Loc.T("GitHub_ArtifactExpired"));
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = Loc.T("GitHub_SaveArtifact"),
            FileName = $"{SafeName(artifact.Name)}-{artifact.RunId}.zip",
            Filter = "ZIP (*.zip)|*.zip",
            DefaultExt = ".zip",
            AddExtension = true,
            OverwritePrompt = true,
            InitialDirectory = DefaultDownloadDirectory()
        };
        if (dialog.ShowDialog(this) != true) return;

        SetBusy(true, Loc.F("GitHub_ArtifactDownloading", artifact.Name));
        DownloadProgress.Visibility = Visibility.Visible;
        DownloadProgress.IsIndeterminate = true;
        try
        {
            var progress = new Progress<double>(value =>
            {
                DownloadProgress.IsIndeterminate = false;
                DownloadProgress.Value = Math.Clamp(value, 0, 100);
            });
            await _service.DownloadArtifactAsync(artifact.Id, dialog.FileName, progress);
            DownloadProgress.IsIndeterminate = false;
            DownloadProgress.Value = 100;
            StatusText.Text = Loc.F("GitHub_ArtifactSaved", dialog.FileName);
        }
        catch (Exception ex)
        {
            StatusText.Text = Loc.F("GitHub_LoadFailed", ex.Message);
            Ui.ShowError(ex);
        }
        finally
        {
            SetBusy(false, null);
            DownloadProgress.Visibility = Visibility.Collapsed;
        }
    }

    private void ArtifactList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _selectedArtifact = ArtifactList.SelectedItem as GitHubArtifactInfo;
        UpdateActionAvailability();
    }

    private void ReleaseList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _selectedRelease = ReleaseList.SelectedItem as ReleaseRow;
        UpdateActionAvailability();
    }

    private void ReleaseList_DoubleClick(object sender, MouseButtonEventArgs e) => OpenSelectedRelease();

    private void OpenRelease_Click(object sender, RoutedEventArgs e) => OpenSelectedRelease();

    private void OpenSelectedRelease()
    {
        if (_selectedRelease is null)
        {
            Ui.Info(Loc.T("GitHub_OpenRelease"));
            return;
        }
        OpenUrl(_selectedRelease.HtmlUrl);
    }

    private void OpenBrowser_Click(object sender, RoutedEventArgs e)
    {
        var url = _repo?.HtmlUrl ?? (_repoRef is null ? null : $"https://github.com/{_repoRef.FullName}");
        if (!string.IsNullOrEmpty(url)) OpenUrl(url);
    }

    private void OpenUrl(string url)
    {
        if (string.IsNullOrEmpty(url)) return;
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private static string DefaultDownloadDirectory()
    {
        var downloads = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        return Directory.Exists(downloads) ? downloads : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
    }

    private static string SafeName(string name)
    {
        var value = name.Trim();
        foreach (var c in Path.GetInvalidFileNameChars())
            value = value.Replace(c, '_');
        return value.Length > 80 ? value[..80] : value.Length == 0 ? "artifact" : value;
    }
}
