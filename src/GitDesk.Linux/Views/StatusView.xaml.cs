using System.Windows;
using System.Windows.Controls;
using GitDesk.Windows.Services;

namespace GitDesk.Windows.Views;

/// <summary>“变更”页：暂存区/工作区两栏 + diff 预览 + 提交框。</summary>
public partial class StatusView : UserControl
{
    public StatusView()
    {
        InitializeComponent();
    }

    private static GitService Git => GitService.Current;
    private MainWindow? Host => Window.GetWindow(this) as MainWindow;

    private List<ChangeItem> _staged = new();
    private List<ChangeItem> _unstaged = new();
    private bool _suppressDiffLoad;
    private ChangeItem? _diffItem;
    private bool _diffStaged;

    public void RefreshData()
    {
        if (!Git.IsOpen) return;

        var status = Git.Status();
        _staged = status.Staged;
        _unstaged = status.Unstaged;

        var operation = Git.Operation();
        ConflictBanner.Visibility = operation.Active ? Visibility.Visible : Visibility.Collapsed;
        if (operation.Active)
        {
            ConflictText.Text = Loc.F("Status_ConflictBanner", operation.Label, operation.Conflicts);
            StageConflictsButton.IsEnabled = operation.Conflicts > 0;
            ContinueButton.IsEnabled = GitEnvironment.IsAvailable;
            ContinueButton.ToolTip = GitEnvironment.IsAvailable ? null : Loc.T("Status_ConflictNoGit");
            AbortButton.IsEnabled = GitEnvironment.IsAvailable;
            AbortButton.ToolTip = GitEnvironment.IsAvailable ? null : Loc.T("Status_ConflictNoGit");
        }

        StagedList.ItemsSource = _staged;
        UnstagedList.ItemsSource = _unstaged;
        Anim.StaggerItems(StagedList, 24, 8);
        Anim.StaggerItems(UnstagedList, 24, 8);
        StagedHeader.Text = Loc.F("Status_StagedHeader", _staged.Count);
        UnstagedHeader.Text = Loc.F("Status_UnstagedHeader", _unstaged.Count);

        var total = _staged.Count + _unstaged.Count;
        HintText.Text = total == 0
            ? Loc.T("Status_CleanHint")
            : Loc.F("Status_CountHint", total);
        StagedEmptyHint.Visibility = _staged.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        UnstagedEmptyHint.Visibility = _unstaged.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        DiffHint.Visibility = Visibility.Visible;
        DiffHeader.Text = Loc.T("Status_DiffTitle");
        DiffRenderer.Fill(DiffBox, "", emptyText: "");
        _diffItem = null;
        _diffStaged = false;
        EnhanceDiffButton.IsEnabled = false;
        if (AmendButton is not null) AmendButton.IsEnabled = Git.HasHead;
    }

    private void LoadDiff(ChangeItem? item, bool staged)
    {
        if (item is null)
        {
            DiffRenderer.Fill(DiffBox, "", emptyText: "");
            DiffHint.Visibility = Visibility.Visible;
            DiffHeader.Text = Loc.T("Status_DiffTitle");
            _diffItem = null;
            EnhanceDiffButton.IsEnabled = false;
            return;
        }
        DiffHint.Visibility = Visibility.Collapsed;
        _diffItem = item;
        _diffStaged = staged;
        EnhanceDiffButton.IsEnabled = true;
        var suffix = staged ? Loc.T("Status_StagedSuffix") : Loc.T("Status_WorkSuffix");
        DiffHeader.Text = $"{item.Path}  ({item.StatusLabel}{suffix})";
        DiffRenderer.Fill(DiffBox, Git.DiffForPath(item.Path, staged, item.Untracked));
        DiffBox.ScrollToHome();
        Anim.FadeIn(DiffBox, 170);
    }

    private void EnhanceDiff_Click(object sender, RoutedEventArgs e)
    {
        if (_diffItem is null)
        {
            Ui.Info(Loc.T("Diff_NoFile"));
            return;
        }

        var item = _diffItem;
        var staged = _diffStaged;
        byte[]? oldImage = null;
        byte[]? newImage = null;
        if (GitService.IsImagePath(item.Path))
        {
            if (staged)
            {
                oldImage = Git.HeadBytes(item.Path);
                newImage = Git.IndexBytes(item.Path);
            }
            else
            {
                oldImage = item.Untracked ? null : Git.IndexBytes(item.Path);
                newImage = Git.WorktreeBytes(item.Path);
            }
        }

        var suffix = staged ? Loc.T("Status_StagedSuffix") : Loc.T("Status_WorkSuffix");
        var window = new DiffWindow(item.Path, $"{item.StatusLabel}{suffix}",
            ignore => Git.DiffForPath(item.Path, staged, item.Untracked, ignore),
            oldImage, newImage)
        {
            Owner = Window.GetWindow(this)
        };
        window.ShowDialog();
    }

    private void StagedList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (StagedList.SelectedItem is ChangeItem item)
        {
            _suppressDiffLoad = true;
            UnstagedList.UnselectAll();
            _suppressDiffLoad = false;
            LoadDiff(item, true);
        }
    }

    private void UnstagedList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (UnstagedList.SelectedItem is ChangeItem item && !_suppressDiffLoad)
        {
            StagedList.UnselectAll();
            LoadDiff(item, false);
        }
    }

    private void StagedList_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (StagedList.SelectedItem is not ChangeItem item) return;
        Unstage(new[] { item.Path });
    }

    private void UnstagedList_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (UnstagedList.SelectedItem is not ChangeItem item) return;
        Stage(new[] { item.Path });
    }

    // ── 工具栏动作 ────────────────────────────────────────

    private void StageAll_Click(object sender, RoutedEventArgs e) => Stage(_unstaged.Select(i => i.Path).ToList());

    private void UnstageAll_Click(object sender, RoutedEventArgs e) => Unstage(_staged.Select(i => i.Path).ToList());

    private void Refresh_Click(object sender, RoutedEventArgs e)
    {
        try { RefreshData(); Host?.UpdateShell(); }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void Discard_Click(object sender, RoutedEventArgs e)
    {
        var selected = StagedList.SelectedItems.Cast<ChangeItem>()
            .Concat(UnstagedList.SelectedItems.Cast<ChangeItem>())
            .ToList();
        if (selected.Count == 0)
        {
            Ui.Info(Loc.T("Status_SelectDiscard"));
            return;
        }
        if (!Ui.Confirm(Loc.F("Status_DiscardConfirm", selected.Count))) return;

        try
        {
            Git.Discard(selected);
            RefreshData();
            Host?.SetStatus(Loc.T("Status_Discarded"));
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    // ── 提交 ──────────────────────────────────────────────

    private void Commit_Click(object sender, RoutedEventArgs e) => DoCommit(push: false);

    private void CommitAndPush_Click(object sender, RoutedEventArgs e) => DoCommit(push: true);

    private void Stash_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            new StashWindow { Owner = Window.GetWindow(this) }.ShowDialog();
            RefreshData();
            Host?.UpdateShell();
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void Blame_Click(object sender, RoutedEventArgs e)
    {
        var item = UnstagedList.SelectedItem as ChangeItem ?? StagedList.SelectedItem as ChangeItem;
        if (item is null)
        {
            Ui.Info(Loc.T("Status_HunkSelectFile"));
            return;
        }
        if (item.Untracked)
        {
            Ui.Info(Loc.T("Blame_Empty"));
            return;
        }

        try
        {
            new BlameWindow(item.Path) { Owner = Window.GetWindow(this) }.ShowDialog();
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void HunkStage_Click(object sender, RoutedEventArgs e)
    {
        if (UnstagedList.SelectedItem is not ChangeItem item)
        {
            Ui.Info(Loc.T("Status_HunkSelectFile"));
            return;
        }
        if (item.Untracked)
        {
            Ui.Info(Loc.T("Hunk_Empty"));
            return;
        }

        try
        {
            new HunkWindow(item.Path) { Owner = Window.GetWindow(this) }.ShowDialog();
            RefreshData();
            Host?.UpdateShell();
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void StageConflicts_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var paths = Git.ConflictPaths();
            if (paths.Count == 0)
            {
                Ui.Info(Loc.T("Git_NoFiles"));
                return;
            }
            Git.MarkResolved(paths);
            RefreshData();
            Host?.SetStatus(Loc.F("Git_ConflictResolved", paths.Count));
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void MergeView_Click(object sender, RoutedEventArgs e)
    {
        if (Git.ConflictPaths().Count == 0)
        {
            Ui.Info(Loc.T("Conflict_Empty"));
            return;
        }

        var window = new ConflictWindow { Owner = Window.GetWindow(this) };
        window.ShowDialog();
        if (window.Changed)
        {
            RefreshData();
            Host?.UpdateShell();
        }
    }

    private void Continue_Click(object sender, RoutedEventArgs e)
    {
        if (!GitEnvironment.IsAvailable)
        {
            Ui.Info(Loc.T("Status_ConflictNoGit"));
            return;
        }

        var operation = Git.Operation();
        if (!operation.Active)
        {
            Ui.Info(Loc.T("Git_NoOperation"));
            return;
        }

        _ = Host?.RunBackgroundAsync(Loc.F("Status_ConflictContinueBusy", operation.Label),
            () => Git.ContinueOperation(),
            () =>
            {
                RefreshData();
                Host?.UpdateShell();
                Host?.SetStatus(Loc.F("Status_ConflictContinueDone", operation.Label));
            });
    }

    private void Abort_Click(object sender, RoutedEventArgs e)
    {
        if (!GitEnvironment.IsAvailable)
        {
            Ui.Info(Loc.T("Status_ConflictNoGit"));
            return;
        }

        var operation = Git.Operation();
        if (!operation.Active)
        {
            Ui.Info(Loc.T("Git_NoOperation"));
            return;
        }
        if (!Ui.Confirm(Loc.F("Status_AbortConfirm", operation.Label))) return;

        _ = Host?.RunBackgroundAsync(Loc.F("Status_AbortBusy", operation.Label),
            () => Git.AbortOperation(),
            () =>
            {
                RefreshData();
                Host?.UpdateShell();
                Host?.SetStatus(Loc.T("Git_AbortDone"));
            });
    }

    private void Amend_Click(object sender, RoutedEventArgs e)    {
        if (!Git.HasHead)
        {
            Ui.Info(Loc.T("Status_AmendNoHead"));
            return;
        }

        var head = Git.Log(1).FirstOrDefault();
        if (!Ui.Confirm(Loc.F("Status_AmendConfirm", head?.ShortSha ?? "HEAD"))) return;

        try
        {
            var sha = Git.AmendCommit(CommitMessage.Text);
            CommitMessage.Text = "";
            RefreshData();
            Host?.SetStatus(Loc.F("Status_AmendSuccess", sha[..8]));
            Host?.UpdateShell();
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void DoCommit(bool push)
    {
        try
        {
            var sha = Git.Commit(CommitMessage.Text);
            CommitMessage.Text = "";
            RefreshData();
            Host?.SetStatus(Loc.F("Status_CommitSuccess", sha[..8]));
            Host?.UpdateShell();

            if (push)
            {
                _ = Host?.RunBackgroundAsync(Loc.T("Status_Pushing"), () => Git.Push(), () => RefreshData());
            }
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void Stage(IEnumerable<string> paths)
    {
        try
        {
            if (!paths.Any()) { Ui.Info(Loc.T("Status_NoStage")); return; }
            Git.Stage(paths);
            RefreshData();
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void Unstage(IEnumerable<string> paths)
    {
        try
        {
            if (!paths.Any()) { Ui.Info(Loc.T("Status_NoUnstage")); return; }
            Git.Unstage(paths);
            RefreshData();
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }
}
