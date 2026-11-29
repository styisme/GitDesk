using System.Windows;
using System.Windows.Controls;
using GitDesk.Windows.Services;

namespace GitDesk.Windows.Views;

/// <summary>“历史”页：提交列表 + 提交详情 + 单文件 diff。</summary>
public partial class LogView : UserControl
{
    private List<CommitItem> _all = new();
    private CommitDetail? _detail;
    private FileChange? _patchFile;
    private string _currentSha = "";
    private bool _loading;
    private int _take = 300;
    private string? _loadedRepo;

    public LogView()
    {
        InitializeComponent();
    }

    private static GitService Git => GitService.Current;
    private MainWindow? Host => Window.GetWindow(this) as MainWindow;

    public void RefreshData()
    {
        if (!Git.IsOpen) return;

        // 换仓库时把分页大小归零，避免上一个仓库的“加载更多”状态带过来
        if (!string.Equals(_loadedRepo, Git.RepoPath, StringComparison.OrdinalIgnoreCase))
        {
            _loadedRepo = Git.RepoPath;
            _take = 300;
        }

        _all = Git.Log(_take);
        var total = Git.CommitCount();
        LoadMoreButton.Visibility = _all.Count < total ? Visibility.Visible : Visibility.Collapsed;
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        var keyword = FilterBox.Text.Trim();
        var list = keyword.Length == 0
            ? _all
            : _all.Where(c => c.Summary.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                              || c.Author.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                              || c.Sha.StartsWith(keyword, StringComparison.OrdinalIgnoreCase)).ToList();

        var previous = _currentSha;
        _loading = true;
        CommitList.ItemsSource = list;
        Anim.StaggerItems(CommitList, 20, 10);
        CountText.Text = Loc.F("Log_Count", list.Count);
        if (previous.Length > 0)
        {
            var restore = list.FirstOrDefault(c => c.Sha == previous);
            if (restore is not null) CommitList.SelectedItem = restore;
        }
        if (CommitList.SelectedItem is null && list.Count > 0) CommitList.SelectedIndex = 0;
        _loading = false;

        // 选中动作在 _loading 期间被跳过了，这里补一次详情加载，避免右侧空白
        if (CommitList.SelectedItem is CommitItem current) ShowDetail(current);
        else ClearDetail();
    }

    private void FilterBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (FilterHint is not null)
            FilterHint.Visibility = FilterBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        ApplyFilter();
    }

    private void ClearDetail()
    {
        _detail = null;
        _currentSha = "";
        _patchFile = null;
        EnhancePatchButton.IsEnabled = false;
        FileHistoryButton.IsEnabled = false;
        CherryPickButton.IsEnabled = false;
        TagButton.IsEnabled = false;
        RevertButton.IsEnabled = false;
        ResetButton.IsEnabled = false;
        MessageText.Text = "";
        MetaText.Text = "";
        FilesHeader.Text = Loc.T("Log_ChangesHeader");
        FilesList.ItemsSource = null;
        DiffRenderer.Fill(PatchBox, "");
        TogglePatchHint(true);
    }

    private void ShowDetail(CommitItem item)
    {
        _currentSha = item.Sha;
        CherryPickButton.IsEnabled = true;
        TagButton.IsEnabled = true;
        RevertButton.IsEnabled = true;
        ResetButton.IsEnabled = true;
        try
        {
            _detail = Git.Detail(item.Sha);
            MessageText.Text = _detail.Message;
            MetaText.Text = Loc.F("Log_Meta", _detail.Sha[..8], _detail.Author, _detail.When, _detail.Parents);
            FilesHeader.Text = Loc.F("Log_ChangesHeaderCount", _detail.Files.Count);
            FilesList.ItemsSource = _detail.Files;
            Anim.StaggerItems(FilesList, 22, 8);
            if (_detail.Files.Count > 0) FilesList.SelectedIndex = 0;
            else
            {
                DiffRenderer.Fill(PatchBox, "");
                TogglePatchHint(true);
            }
        }
        catch (Exception ex)
        {
            Ui.ShowError(ex);
        }
    }

    private void Refresh_Click(object sender, RoutedEventArgs e)
    {
        try { RefreshData(); Host?.UpdateShell(); }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void LoadMore_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _take += 300;
            RefreshData();
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void CommitList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        if (CommitList.SelectedItem is CommitItem item) ShowDetail(item);
        else ClearDetail();
    }

    private void TogglePatchHint(bool show) =>
        PatchHint.Visibility = show ? Visibility.Visible : Visibility.Collapsed;

    private void FilesList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (FilesList.SelectedItem is not FileChange file)
        {
            _patchFile = null;
            EnhancePatchButton.IsEnabled = false;
            FileHistoryButton.IsEnabled = false;
            return;
        }
        _patchFile = file;
        EnhancePatchButton.IsEnabled = true;
        FileHistoryButton.IsEnabled = true;
        var hasPatch = !string.IsNullOrWhiteSpace(file.Patch);
        DiffRenderer.Fill(PatchBox, hasPatch ? file.Patch : Loc.T("Log_NoPatch"));
        TogglePatchHint(!hasPatch);
        PatchBox.ScrollToHome();
        Anim.FadeIn(PatchBox, 170);
    }

    private void FileHistory_Click(object sender, RoutedEventArgs e)
    {
        if (_patchFile is null) return;
        new FileHistoryWindow(_patchFile.Path) { Owner = Window.GetWindow(this) }.ShowDialog();
    }

    private void EnhancePatch_Click(object sender, RoutedEventArgs e)
    {
        if (_detail is null || _patchFile is null)
        {
            Ui.Info(Loc.T("Diff_NoFile"));
            return;
        }

        var file = _patchFile;
        var sha = _detail.Sha;
        var oldImage = GitService.IsImagePath(file.Path) ? Git.ParentBytes(sha, file.Path) : null;
        var newImage = GitService.IsImagePath(file.Path) ? Git.CommitBytes(sha, file.Path) : null;
        var window = new DiffWindow(file.Path, Loc.F("Diff_CommitSubtitle", sha[..8]),
            ignore => Git.DiffForCommit(sha, file.Path, ignore), oldImage, newImage)
        {
            Owner = Window.GetWindow(this)
        };
        window.ShowDialog();
    }

    private void CherryPick_Click(object sender, RoutedEventArgs e)
    {
        if (_detail is null) return;
        if (!Ui.Confirm(Loc.F("Log_CherryConfirm", _detail.Sha[..8]))) return;

        _ = Host?.RunBackgroundAsync(Loc.T("Log_CherryBusy"), () => Git.CherryPick(_detail.Sha), RefreshData);
    }

    private void Tag_Click(object sender, RoutedEventArgs e)
    {
        if (_detail is null)
        {
            Ui.Info(Loc.T("Log_SelectCommitFirst"));
            return;
        }

        try
        {
            var summary = _detail.Message.Replace("\r", "").Split('\n')[0].Trim();
            new TagsWindow(_detail.Sha, summary) { Owner = Window.GetWindow(this) }.ShowDialog();
            RefreshData();
            Host?.UpdateShell();
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void Revert_Click(object sender, RoutedEventArgs e)
    {
        if (_detail is null)
        {
            Ui.Info(Loc.T("Log_SelectCommitFirst"));
            return;
        }
        if (!Ui.Confirm(Loc.F("Log_RevertConfirm", _detail.Sha[..8]))) return;

        _ = Host?.RunBackgroundAsync(Loc.T("Log_RevertBusy"), () => Git.Revert(_detail.Sha), RefreshData);
    }

    private void ResetSoft_Click(object sender, RoutedEventArgs e)
    {
        if (_detail is null)
        {
            Ui.Info(Loc.T("Log_SelectCommitFirst"));
            return;
        }
        if (!Ui.Confirm(Loc.F("Log_ResetConfirm", _detail.Sha[..8]))) return;

        try
        {
            var shortSha = _detail.Sha[..8];
            Git.ResetSoft(_detail.Sha);
            RefreshData();
            Host?.UpdateShell();
            Host?.SetStatus(Loc.F("Git_ResetSoftDone", shortSha));
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void Reflog_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            new ReflogWindow { Owner = Window.GetWindow(this) }.ShowDialog();
            RefreshData();
            Host?.UpdateShell();
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }
}
