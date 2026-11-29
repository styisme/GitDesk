using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using GitDesk.Windows.Services;

namespace GitDesk.Windows.Views;

/// <summary>Issue 列表、详情、创建、关闭、评论、标签、指派与里程碑。</summary>
public partial class GitHubIssuesWindow : Window
{
    private readonly GitHubService _service;
    private List<GitHubIssueInfo> _items = new();
    private List<GitHubMilestoneInfo> _milestones = new();
    private GitHubIssueInfo? _selected;
    private bool _loading;
    private bool _ready;

    public GitHubIssuesWindow(GitHubService service)
    {
        InitializeComponent();
        Anim.WindowIn(this);
        _service = service;
        StateCombo.Items.Add(new ComboBoxItem { Content = Loc.T("GitHub_StateOpen"), Tag = "open" });
        StateCombo.Items.Add(new ComboBoxItem { Content = Loc.T("GitHub_StateClosed"), Tag = "closed" });
        StateCombo.Items.Add(new ComboBoxItem { Content = Loc.T("GitHub_StateAll"), Tag = "all" });
        StateCombo.SelectedIndex = 0;
        Loaded += Window_Loaded;
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        Loaded -= Window_Loaded;
        _ready = true;
        await LoadMilestonesAsync();
        await LoadAsync();
    }

    private string CurrentState
        => StateCombo.SelectedItem is ComboBoxItem item ? item.Tag as string ?? "open" : "open";

    private async Task LoadMilestonesAsync()
    {
        try
        {
            _milestones = await _service.GetMilestonesAsync();
            MilestoneCombo.ItemsSource = null;
            MilestoneCombo.ItemsSource = _milestones;
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
        }
    }

    private async Task LoadAsync()
    {
        if (_loading) return;
        _loading = true;
        try
        {
            StatusText.Text = Loc.T("GitHub_Loading");
            _items = await _service.GetIssuesAsync(CurrentState);
            IssueList.ItemsSource = null;
            IssueList.ItemsSource = _items;
            _selected = null;
            DetailMetaText.Text = "";
            DetailBodyBox.Text = "";
            UpdateButtons();
            StatusText.Text = Loc.F("GitHub_IssuesLoaded", _items.Count);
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

    private async void State_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_ready && !_loading) await LoadAsync();
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e)
    {
        await LoadMilestonesAsync();
        await LoadAsync();
    }

    private void Issue_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _selected = IssueList.SelectedItem as GitHubIssueInfo;
        if (_selected is null)
        {
            DetailMetaText.Text = "";
            DetailBodyBox.Text = "";
        }
        else
        {
            DetailMetaText.Text = $"#{_selected.Number} · {_selected.User} · {_selected.State}"
                                  + $" · {_selected.Comments} comments"
                                  + (_selected.Milestone.Length > 0 ? $" · {_selected.Milestone}" : "");
            DetailBodyBox.Text = _selected.Body;
        }
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        var has = _selected is not null;
        OpenButton.IsEnabled = has;
        CommentButton.IsEnabled = has;
        LabelButton.IsEnabled = has;
        AssigneeButton.IsEnabled = has;
        MilestoneButton.IsEnabled = has;
        CloseButton.IsEnabled = has;
        CloseButton.Content = has && _selected!.State == "closed"
            ? Loc.T("GitHub_ReopenIssue")
            : Loc.T("GitHub_CloseIssue");
    }

    private async void Create_Click(object sender, RoutedEventArgs e)
    {
        var title = TitleBox.Text.Trim();
        if (title.Length == 0)
        {
            Ui.Info(Loc.T("GitHub_IssueTitleRequired"));
            return;
        }
        try
        {
            StatusText.Text = Loc.T("GitHub_CreatingIssue");
            var milestone = MilestoneCombo.SelectedItem is GitHubMilestoneInfo m ? (int?)m.Number : null;
            var issue = await _service.CreateIssueAsync(title, BodyBox.Text.Trim(),
                SplitNames(LabelsBox.Text), milestone);
            if (SplitNames(AssigneesBox.Text).Any())
                await _service.AddIssueAssigneesAsync(issue.Number, SplitNames(AssigneesBox.Text));
            TitleBox.Clear();
            BodyBox.Clear();
            LabelsBox.Clear();
            AssigneesBox.Clear();
            await LoadAsync();
            StatusText.Text = Loc.F("GitHub_IssueCreated", issue.Number);
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            Ui.ShowError(ex);
        }
    }

    private async void CloseIssue_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;
        var reopening = _selected.State == "closed";
        if (!reopening && !Ui.Confirm(Loc.F("GitHub_CloseIssueConfirm", _selected.Number))) return;
        try
        {
            var number = _selected.Number;
            await _service.SetIssueStateAsync(number, reopening);
            await LoadAsync();
            StatusText.Text = reopening
                ? Loc.F("GitHub_IssueReopened", number)
                : Loc.F("GitHub_IssueClosed", number);
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            Ui.ShowError(ex);
        }
    }

    private async void Comment_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;
        var dlg = new PromptWindow(Loc.T("GitHub_Comment"), Loc.T("GitHub_CommentPrompt")) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        try
        {
            await _service.AddIssueCommentAsync(_selected.Number, dlg.Value);
            StatusText.Text = Loc.F("GitHub_CommentAdded", _selected.Number);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            Ui.ShowError(ex);
        }
    }

    private async void Labels_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;
        var dlg = new PromptWindow(Loc.T("GitHub_AddLabels"), Loc.T("GitHub_LabelsPrompt"))
        {
            Owner = this
        };
        if (dlg.ShowDialog() != true) return;
        try
        {
            await _service.AddIssueLabelsAsync(_selected.Number, SplitNames(dlg.Value));
            StatusText.Text = Loc.F("GitHub_LabelsAdded", _selected.Number);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            Ui.ShowError(ex);
        }
    }

    private async void Assignees_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;
        var dlg = new PromptWindow(Loc.T("GitHub_Assignees"), Loc.T("GitHub_AssigneesPrompt"))
        {
            Owner = this
        };
        if (dlg.ShowDialog() != true) return;
        try
        {
            await _service.AddIssueAssigneesAsync(_selected.Number, SplitNames(dlg.Value));
            StatusText.Text = Loc.F("GitHub_AssigneesAdded", _selected.Number);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            Ui.ShowError(ex);
        }
    }

    private async void Milestone_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;
        if (MilestoneCombo.SelectedItem is not GitHubMilestoneInfo milestone)
        {
            Ui.Info(Loc.T("GitHub_IssueMilestone"));
            return;
        }
        try
        {
            await _service.SetIssueMilestoneAsync(_selected.Number, milestone.Number);
            StatusText.Text = Loc.F("GitHub_MilestoneSet", _selected.Number, milestone.Title);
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
        if (_selected is null || _selected.HtmlUrl.Length == 0) return;
        try { Process.Start(new ProcessStartInfo(_selected.HtmlUrl) { UseShellExecute = true }); }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private static IEnumerable<string> SplitNames(string value)
        => value.Split(new[] { ',', '，', ' ', ';', '；' },
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
