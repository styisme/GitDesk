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

    public void RefreshData()
    {
        if (!Git.IsOpen) return;

        var status = Git.Status();
        _staged = status.Staged;
        _unstaged = status.Unstaged;

        StagedList.ItemsSource = _staged;
        UnstagedList.ItemsSource = _unstaged;
        Anim.StaggerItems(StagedList, 24, 8);
        Anim.StaggerItems(UnstagedList, 24, 8);
        StagedHeader.Text = $"已暂存 ({_staged.Count})";
        UnstagedHeader.Text = $"未暂存 ({_unstaged.Count})";

        var total = _staged.Count + _unstaged.Count;
        HintText.Text = total == 0
            ? "工作区干净，没有需要提交的改动"
            : $"共 {total} 项改动 · 双击文件可快速暂存/取消暂存";
        StagedEmptyHint.Visibility = _staged.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        UnstagedEmptyHint.Visibility = _unstaged.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        DiffHint.Visibility = Visibility.Visible;
        DiffHeader.Text = "差异";
        DiffRenderer.Fill(DiffBox, "", emptyText: null);
    }

    private void LoadDiff(ChangeItem? item, bool staged)
    {
        if (item is null)
        {
            DiffRenderer.Fill(DiffBox, "", emptyText: null);
            DiffHint.Visibility = Visibility.Visible;
            DiffHeader.Text = "差异";
            return;
        }
        DiffHint.Visibility = Visibility.Collapsed;
        DiffHeader.Text = $"{item.Path}  ({item.StatusLabel}{(staged ? " · 暂存区" : " · 工作区")})";
        DiffRenderer.Fill(DiffBox, Git.DiffForPath(item.Path, staged, item.Untracked));
        DiffBox.ScrollToHome();
        Anim.FadeIn(DiffBox, 170);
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
            Ui.Info("请先在左侧选中要丢弃的文件");
            return;
        }
        if (!Ui.Confirm($"将丢弃 {selected.Count} 个文件的改动，且不可恢复，确定继续？")) return;

        try
        {
            Git.Discard(selected);
            RefreshData();
            Host?.SetStatus("已丢弃改动");
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    // ── 提交 ──────────────────────────────────────────────

    private void Commit_Click(object sender, RoutedEventArgs e) => DoCommit(push: false);

    private void CommitAndPush_Click(object sender, RoutedEventArgs e) => DoCommit(push: true);

    private void DoCommit(bool push)
    {
        try
        {
            var sha = Git.Commit(CommitMessage.Text);
            CommitMessage.Text = "";
            RefreshData();
            Host?.SetStatus($"提交成功 {sha[..8]}");
            Host?.UpdateShell();

            if (push)
            {
                _ = Host?.RunBackgroundAsync("正在推送…", () => Git.Push(), () => RefreshData());
            }
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void Stage(IEnumerable<string> paths)
    {
        try
        {
            if (!paths.Any()) { Ui.Info("没有可暂存的文件"); return; }
            Git.Stage(paths);
            RefreshData();
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void Unstage(IEnumerable<string> paths)
    {
        try
        {
            if (!paths.Any()) { Ui.Info("没有可取消暂存的文件"); return; }
            Git.Unstage(paths);
            RefreshData();
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }
}
