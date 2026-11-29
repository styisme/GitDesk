using System.Windows;
using System.Windows.Controls;
using GitDesk.Windows.Services;

namespace GitDesk.Windows.Views;

/// <summary>逐块/逐行暂存：选中 hunk 后勾选要写入索引的行。</summary>
public partial class HunkWindow : Window
{
    private readonly string _path;
    private List<DiffLine> _lines = new();

    public HunkWindow(string path)
    {
        InitializeComponent();
        Anim.WindowIn(this);
        _path = path;
        FileText.Text = Loc.F("Hunk_File", path);

        var canRun = GitEnvironment.IsAvailable;
        StageLinesButton.IsEnabled = canRun;
        StageButton.IsEnabled = canRun;
        StageAllButton.IsEnabled = canRun;
        if (!canRun)
        {
            StageLinesButton.ToolTip = Loc.T("Hunk_NoGit");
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
                _lines = new List<DiffLine>();
                LineList.ItemsSource = null;
            }
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void HunkList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (HunkList.SelectedItem is not DiffHunk hunk) return;
        try
        {
            _lines = Git.HunkLines(hunk);
            LineList.ItemsSource = _lines;
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void StageLines_Click(object sender, RoutedEventArgs e)
    {
        if (HunkList.SelectedItem is not DiffHunk hunk)
        {
            Ui.Info(Loc.T("Hunk_Select"));
            return;
        }
        var selected = _lines.Count(l => l.IsChange && l.IsSelected);
        if (selected == 0)
        {
            Ui.Info(Loc.T("Git_LinesRequired"));
            return;
        }

        try
        {
            Git.StageLines(_path, hunk, _lines);
            StatusText.Text = Loc.F("Git_LinesStaged", selected);
            Reload();
        }
        catch (Exception ex) { Ui.ShowError(ex); }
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
