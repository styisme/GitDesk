using System.ComponentModel;
using System.IO;
using System.Windows;
using GitDesk.Windows.Services;
using Microsoft.Win32;

namespace GitDesk.Windows.Views;

/// <summary>按 GitHub 用户批量克隆：拉取公开仓库列表，勾选后依次克隆到同一个根目录。</summary>
public partial class CloneUserWindow : Window
{
    private readonly List<RepoChoice> _all = new();
    private bool _busy;
    private bool _clonedAny;
    private CancellationTokenSource? _cts;

    public CloneUserWindow()
    {
        InitializeComponent();
        Anim.WindowIn(this);
        ApplyFilter();
    }

    public bool ClonedAny => _clonedAny;

    private async void Load_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var user = GitHubUserService.NormalizeUser(UserBox.Text);
        if (user.Length == 0)
        {
            Ui.Info(Loc.T("CloneUser_UserRequired"));
            return;
        }

        SetBusy(true);
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        StatusText.Text = Loc.F("CloneUser_Loading", user);
        try
        {
            var repos = await GitHubUserService.FetchReposAsync(user, UseTokenCheck.IsChecked == true, _cts.Token);
            Unsubscribe();
            _all.Clear();
            foreach (var repo in repos) _all.Add(new RepoChoice(repo));
            Subscribe();

            if (string.IsNullOrWhiteSpace(TargetBox.Text))
                TargetBox.Text = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "GitHub", user);

            ApplyFilter();
            UserBox.Text = user;
            StatusText.Text = repos.Count == 0
                ? Loc.F("CloneUser_NoRepos", user)
                : Loc.F("CloneUser_Loaded", repos.Count, user);
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = Loc.T("CloneUser_Cancelled");
        }
        catch (Exception ex)
        {
            _all.Clear();
            ApplyFilter();
            StatusText.Text = "";
            Ui.ShowError(ex);
        }
        finally
        {
            SetBusy(false);
            _cts?.Dispose();
            _cts = null;
        }
    }

    private void Filter_Click(object sender, RoutedEventArgs e)
    {
        if (_all.Count > 0) ApplyFilter();
    }

    private void SelectAll_Click(object sender, RoutedEventArgs e)
    {
        var select = SelectAllCheck.IsChecked == true;
        foreach (var choice in VisibleChoices()) choice.Selected = select;
        UpdateCount();
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { Title = Loc.T("CloneUser_SelectDir") };
        if (dlg.ShowDialog(this) == true) TargetBox.Text = dlg.FolderName;
    }

    private async void Clone_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var selected = VisibleChoices().Where(c => c.Selected).ToList();
        if (selected.Count == 0)
        {
            Ui.Info(Loc.T("CloneUser_SelectRequired"));
            return;
        }

        var target = TargetBox.Text.Trim();
        if (target.Length == 0)
        {
            Ui.Info(Loc.T("CloneUser_DirRequired"));
            return;
        }

        SetBusy(true);
        CloneBar.Value = 0;
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        StatusText.Text = Loc.F("CloneUser_StartBusy", selected.Count);
        var progress = new Progress<BulkCloneProgress>(p =>
        {
            CloneBar.Value = Math.Clamp(p.Overall, 0, 100);
            StatusText.Text = Loc.F("CloneUser_Progress", p.Index, p.Total, p.Detail);
        });

        try
        {
            var result = await Task.Run(() =>
                BulkCloneService.CloneAll(selected.Select(c => c.Info).ToList(), target, progress, token));

            CloneBar.Value = 100;
            _clonedAny = result.Cloned > 0;
            StatusText.Text = token.IsCancellationRequested
                ? Loc.F("CloneUser_Partial", result.Cloned, result.Skipped)
                : result.Failures.Count == 0
                    ? Loc.F("CloneUser_Result", result.Cloned, result.Skipped)
                    : Loc.F("CloneUser_ResultWithFailures", result.Cloned, result.Skipped, result.Failures.Count,
                        string.Join("、", result.Failures.Take(5).Select(f => f.Name)));
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = Loc.T("CloneUser_Cancelled");
        }
        catch (Exception ex)
        {
            StatusText.Text = "";
            Ui.ShowError(ex);
        }
        finally
        {
            SetBusy(false);
            _cts?.Dispose();
            _cts = null;
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        _cts?.Cancel();
        CancelButton.IsEnabled = false;
        StatusText.Text = Loc.T("CloneUser_Cancelling");
    }

    protected override void OnClosed(EventArgs e)
    {
        _cts?.Cancel();
        base.OnClosed(e);
    }

    private void Close_Click(object sender, RoutedEventArgs e) => DialogResult = _clonedAny;

    private IEnumerable<RepoChoice> VisibleChoices() => _all.Where(MatchesFilter);

    private bool MatchesFilter(RepoChoice choice)
        => (IncludeForkCheck.IsChecked == true || !choice.Info.IsFork)
           && (IncludeArchivedCheck.IsChecked == true || !choice.Info.IsArchived);

    private void ApplyFilter()
    {
        var visible = _all.Where(MatchesFilter).ToList();
        RepoList.ItemsSource = visible;
        EmptyHint.Visibility = visible.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        UpdateCount();
    }

    private void UpdateCount()
    {
        var visible = VisibleChoices().ToList();
        var selected = visible.Count(c => c.Selected);
        CountText.Text = Loc.F("CloneUser_Count", selected, visible.Count);
        CloneButton.IsEnabled = !_busy && selected > 0;
        var allSelected = visible.Count > 0 && selected == visible.Count;
        SelectAllCheck.IsChecked = allSelected;
    }

    private void Subscribe()
    {
        foreach (var choice in _all) choice.PropertyChanged += Choice_PropertyChanged;
    }

    private void Unsubscribe()
    {
        foreach (var choice in _all) choice.PropertyChanged -= Choice_PropertyChanged;
    }

    private void Choice_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(RepoChoice.Selected)) UpdateCount();
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        LoadButton.IsEnabled = !busy;
        RefreshButton.IsEnabled = !busy;
        UserBox.IsEnabled = !busy;
        UseTokenCheck.IsEnabled = !busy;
        IncludeForkCheck.IsEnabled = !busy;
        IncludeArchivedCheck.IsEnabled = !busy;
        SelectAllCheck.IsEnabled = !busy;
        TargetBox.IsEnabled = !busy;
        BrowseButton.IsEnabled = !busy;
        RepoList.IsEnabled = !busy;
        CloseButton.IsEnabled = !busy;
        CancelButton.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        CancelButton.IsEnabled = true;
        CloneButton.IsEnabled = !busy && VisibleChoices().Any(c => c.Selected);
        Cursor = busy ? System.Windows.Input.Cursors.Wait : System.Windows.Input.Cursors.Arrow;
    }
}

public sealed class RepoChoice : INotifyPropertyChanged
{
    private bool _selected;

    public RepoChoice(GitHubRepoInfo info)
    {
        Info = info;
        _selected = true;
    }

    public GitHubRepoInfo Info { get; }
    public string Name => Info.Name;
    public string Description => string.IsNullOrWhiteSpace(Info.Description)
        ? Loc.T("CloneUser_NoDescription")
        : Info.Description;
    public string Meta => Loc.F("CloneUser_Meta", Info.Stars, Info.Updated);
    public Visibility ForkVisibility => Info.IsFork ? Visibility.Visible : Visibility.Collapsed;
    public Visibility ArchivedVisibility => Info.IsArchived ? Visibility.Visible : Visibility.Collapsed;
    public Visibility PrivateVisibility => Info.IsPrivate ? Visibility.Visible : Visibility.Collapsed;

    public bool Selected
    {
        get => _selected;
        set
        {
            if (_selected == value) return;
            _selected = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Selected)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}
