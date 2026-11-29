using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using GitDesk.Windows.Services;

namespace GitDesk.Windows.Views;

/// <summary>账号仓库列表、搜索、Fork、Star、Watch 与新建仓库。</summary>
public partial class GitHubAccountWindow : Window
{
    private readonly GitHubService _service;
    private List<GitHubRepoListItem> _all = new();
    private GitHubRepoListItem? _selected;
    private bool _starred;
    private bool _watched;
    private bool _loading;

    public GitHubAccountWindow(GitHubService service)
    {
        InitializeComponent();
        Anim.WindowIn(this);
        _service = service;
        Loaded += Window_Loaded;
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        Loaded -= Window_Loaded;
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        if (_loading) return;
        _loading = true;
        try
        {
            StatusText.Text = Loc.T("GitHub_Loading");
            var user = await GitHubService.GetUserAsync();
            AccountText.Text = user.Login;
            AccountMetaText.Text = user.HtmlUrl;
            _all = await _service.GetUserRepositoriesAsync();
            ApplyFilter();
            StatusText.Text = Loc.F("GitHub_ReposLoaded", _all.Count);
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

    private void ApplyFilter()
    {
        var query = SearchBox.Text.Trim();
        var list = query.Length == 0
            ? _all
            : _all.Where(r => r.FullName.Contains(query, StringComparison.OrdinalIgnoreCase)
                              || r.Description.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
        RepoList.ItemsSource = null;
        RepoList.ItemsSource = list;
        _selected = null;
        UpdateButtons();
    }

    private void Search_Changed(object sender, TextChangedEventArgs e)
    {
        if (IsLoaded) ApplyFilter();
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await LoadAsync();

    private async void Repo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _selected = RepoList.SelectedItem as GitHubRepoListItem;
        _starred = false;
        _watched = false;
        UpdateButtons();
        if (_selected is null) return;
        try
        {
            _starred = await _service.IsRepositoryStarredAsync(_selected.Owner, _selected.Name);
            _watched = await _service.IsRepositoryWatchedAsync(_selected.Owner, _selected.Name);
            UpdateButtons();
        }
        catch
        {
            // Star/Watch 状态读取失败时仍允许打开仓库
        }
    }

    private void UpdateButtons()
    {
        var has = _selected is not null;
        OpenButton.IsEnabled = has;
        ForkButton.IsEnabled = has;
        StarButton.IsEnabled = has;
        WatchButton.IsEnabled = has;
        StarButton.Content = _starred ? Loc.T("GitHub_Unstar") : Loc.T("GitHub_Star");
        WatchButton.Content = _watched ? Loc.T("GitHub_Unwatch") : Loc.T("GitHub_Watch");
    }

    private async void Star_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;
        try
        {
            _starred = !_starred;
            await _service.SetRepositoryStarredAsync(_selected.Owner, _selected.Name, _starred);
            UpdateButtons();
            StatusText.Text = _starred
                ? Loc.F("GitHub_Starred", _selected.FullName)
                : Loc.F("GitHub_Unstarred", _selected.FullName);
        }
        catch (Exception ex)
        {
            _starred = !_starred;
            StatusText.Text = ex.Message;
            Ui.ShowError(ex);
        }
    }

    private async void Watch_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;
        try
        {
            _watched = !_watched;
            await _service.SetRepositoryWatchedAsync(_selected.Owner, _selected.Name, _watched);
            UpdateButtons();
            StatusText.Text = _watched
                ? Loc.F("GitHub_Watched", _selected.FullName)
                : Loc.F("GitHub_Unwatched", _selected.FullName);
        }
        catch (Exception ex)
        {
            _watched = !_watched;
            StatusText.Text = ex.Message;
            Ui.ShowError(ex);
        }
    }

    private async void Fork_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;
        if (!Ui.Confirm(Loc.F("GitHub_ForkConfirm", _selected.FullName))) return;
        try
        {
            StatusText.Text = Loc.F("GitHub_Forking", _selected.FullName);
            var fork = await _service.ForkRepositoryAsync(_selected.Owner, _selected.Name);
            StatusText.Text = Loc.F("GitHub_Forked", fork.FullName);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            Ui.ShowError(ex);
        }
    }

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;
        try { Process.Start(new ProcessStartInfo(_selected.HtmlUrl) { UseShellExecute = true }); }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private async void NewRepo_Click(object sender, RoutedEventArgs e)
    {
        new CreateGitHubRepoWindow { Owner = this }.ShowDialog();
        await LoadAsync();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
