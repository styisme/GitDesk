using System.Windows;
using System.Windows.Controls;
using GitDesk.Windows.Services;

namespace GitDesk.Windows.Views;

/// <summary>逐块暂存：列出未暂存 diff 的 hunk，选中后只把该块写入索引。</summary>
public partial class HunkWindow : Window
{
    private readonly string _path;

    public HunkWindow(string path)
    {
        InitializeComponent();
        Anim.WindowIn(this);
        _path = path;
        FileText.Text = Loc.F("Hunk_File", path);

        var canRun = GitEnvironment.IsAvailable;
        StageButton.IsEnabled = canRun;
        StageAllButton.IsEnabled = canRun;
        if (!canRun)
        {
            StageButton.ToolTip = Loc.T("Hunk_NoGit");
            StageAllButton.ToolTip = Loc.T("Hunk_NoGit");
            StatusText.Text = Loc.T("Hunk_NoGit");
        }
        Reload();
    }

    private static GitService Git => GitService.Current;

    private void Reload()
    {
        try
        {
            var hunks = Git.Hunks(_path);
            HunkList.ItemsSource = hunks;
            EmptyHint.Visibility = hunks.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (hunks.Count > 0) HunkList.SelectedIndex = 0;
            else
            {
                DiffRenderer.Fill(PreviewBox, "");
            }
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void HunkList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (HunkList.SelectedItem is not DiffHunk hunk) return;
        DiffRenderer.Fill(PreviewBox, hunk.Preview, emptyText: Loc.T("Hunk_Empty"));
        PreviewBox.ScrollToHome();
    }

    private void Stage_Click(object sender, RoutedEventArgs e)
    {
        if (HunkList.SelectedItem is not DiffHunk hunk)
        {
            Ui.Info(Loc.T("Hunk_Select"));
            return;
        }

        try
        {
            Git.StageHunk(_path, hunk);
            StatusText.Text = Loc.F("Hunk_Staged", hunk.Index + 1);
            Reload();
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void StageAll_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var staged = 0;
            while (true)
            {
                var hunks = Git.Hunks(_path);
                if (hunks.Count == 0) break;
                Git.StageHunk(_path, hunks[0]);
                staged++;
                if (staged > 500) break;
            }
            StatusText.Text = staged == 0
                ? Loc.T("Hunk_Empty")
                : Loc.F("Git_HunkStaged", staged);
            Reload();
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
