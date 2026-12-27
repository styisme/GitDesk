using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using GitDesk.Windows.Services;

namespace GitDesk.Windows.Views;

/// <summary>Pull Request 列表、详情、合并/关闭/评论/标签/审查。</summary>
public partial class GitHubPullsWindow : Window
{
    private readonly GitHubService _service;
    private List<GitHubPullRequestListItem> _items = new();
    private GitHubPullRequestListItem? _selected;
    private bool _loading;
    private bool _ready;

    public GitHubPullsWindow(GitHubService service)
    {
        InitializeComponent();
        Anim.WindowIn(this);
        _service = service;
        StateCombo.Items.Add(new ComboBoxItem { Content = Loc.T("GitHub_StateOpen"), Tag = "open" });
        StateCombo.Items.Add(new ComboBoxItem { Content = Loc.T("GitHub_StateClosed"), Tag = "closed" });
        StateCombo.Items.Add(new ComboBoxItem { Content = Loc.T("GitHub_StateAll"), Tag = "all" });
        StateCombo.SelectedIndex = 0;
        MergeMethodCombo.ItemsSource = new[] { "merge", "squash", "rebase" };
        MergeMethodCombo.SelectedIndex = 0;
        Loaded += Window_Loaded;
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        Loaded -= Window_Loaded;
        _ready = true;
        await LoadAsync();
    }

    private string CurrentState
        => StateCombo.SelectedItem is ComboBoxItem item ? item.Tag as string ?? "open" : "open";

    private async Task LoadAsync()
    {
        if (_loading) return;
        _loading = true;
        try
        {
            StatusText.Text = Loc.T("GitHub_Loading");
            _items = await _service.GetPullRequestsAsync(CurrentState);
            PullList.ItemsSource = null;
            PullList.ItemsSource = _items;
            _selected = null;
            DetailMetaText.Text = "";
            DetailBodyBox.Text = "";
            UpdateButtons();
            StatusText.Text = Loc.F("GitHub_PullsLoaded", _items.Count);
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

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await LoadAsync();

    private void Pull_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _selected = PullList.SelectedItem as GitHubPullRequestListItem;
        if (_selected is null)
        {
            DetailMetaText.Text = "";
            DetailBodyBox.Text = "";
        }
        else
        {
            DetailMetaText.Text = $"#{_selected.Number} · {_selected.User} · {_selected.StatusText}"
                                  + $" · {_selected.ChangedFiles} files · +{_selected.Additions} / -{_selected.Deletions}"
                                  + $" · {_selected.Comments} comments";
            DetailBodyBox.Text = _selected.Body;
            if (_selected.MergeableState.Length > 0)
                DetailMetaText.Text += $" · {_selected.MergeableState}";
        }
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        var has = _selected is not null;
        var open = has && _selected!.State == "open" && !_selected.Merged;
        OpenButton.IsEnabled = has;
        MergeButton.IsEnabled = open;
        CommentButton.IsEnabled = has;
        LabelButton.IsEnabled = has;
        ReviewerButton.IsEnabled = open;
        ApproveButton.IsEnabled = open;
        ChangeButton.IsEnabled = open;
        CloseButton.IsEnabled = has && !_selected!.Merged;
        CloseButton.Content = has && _selected!.State == "closed"
            ? Loc.T("GitHub_ReopenPR")
            : Loc.T("GitHub_ClosePR");
    }

    private async void Merge_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;
        var method = MergeMethodCombo.SelectedItem as string ?? "merge";
        if (!Ui.Confirm(Loc.F("GitHub_MergeConfirm", _selected.Number, method))) return;
        try
        {
            StatusText.Text = Loc.T("GitHub_Merging");
            await _service.MergePullRequestAsync(_selected.Number, method);
            await LoadAsync();
            StatusText.Text = Loc.F("GitHub_Merged", _selected?.Number ?? 0);
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            Ui.ShowError(ex);
        }
    }

    private async void ClosePr_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;
        var reopening = _selected.State == "closed";
        if (!reopening && !Ui.Confirm(Loc.F("GitHub_ClosePRConfirm", _selected.Number))) return;
        try
        {
            await _service.SetPullRequestStateAsync(_selected.Number, reopening);
            var number = _selected.Number;
            await LoadAsync();
            StatusText.Text = reopening
                ? Loc.F("GitHub_Reopened", number)
                : Loc.F("GitHub_ClosedPR", number);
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
            await _service.AddPullRequestCommentAsync(_selected.Number, dlg.Value);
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
            await _service.AddPullRequestLabelsAsync(_selected.Number, SplitNames(dlg.Value));
            StatusText.Text = Loc.F("GitHub_LabelsAdded", _selected.Number);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            Ui.ShowError(ex);
        }
    }

    private async void Reviewer_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;
        var dlg = new PromptWindow(Loc.T("GitHub_RequestReviewers"), Loc.T("GitHub_ReviewersPrompt"))
        {
            Owner = this
        };
        if (dlg.ShowDialog() != true) return;
        try
        {
            await _service.RequestPullRequestReviewersAsync(_selected.Number, SplitNames(dlg.Value));
            StatusText.Text = Loc.F("GitHub_ReviewersAdded", _selected.Number);
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            Ui.ShowError(ex);
        }
    }

    private async void Approve_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;
        try
        {
            await _service.CreatePullRequestReviewAsync(_selected.Number, "APPROVE", "");
            StatusText.Text = Loc.F("GitHub_Approved", _selected.Number);
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            Ui.ShowError(ex);
        }
    }

    private async void Change_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;
        var dlg = new PromptWindow(Loc.T("GitHub_RequestChanges"), Loc.T("GitHub_ChangePrompt"))
        {
            Owner = this
        };
        if (dlg.ShowDialog() != true) return;
        try
        {
            await _service.CreatePullRequestReviewAsync(_selected.Number, "REQUEST_CHANGES", dlg.Value);
            StatusText.Text = Loc.F("GitHub_ChangesRequested", _selected.Number);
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
