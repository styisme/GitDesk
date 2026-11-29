using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using GitDesk.Windows.Services;
using Microsoft.Win32;

namespace GitDesk.Windows.Views;

/// <summary>Actions 运行记录、重跑/取消、日志下载与 workflow_dispatch 手动触发。</summary>
public partial class GitHubActionsWindow : Window
{
    private readonly GitHubService _service;
    private List<GitHubWorkflowRunInfo> _runs = new();
    private List<GitHubWorkflowInfo> _workflows = new();
    private GitHubWorkflowRunInfo? _selected;
    private bool _loading;

    public GitHubActionsWindow(GitHubService service, string defaultBranch)
    {
        InitializeComponent();
        Anim.WindowIn(this);
        _service = service;
        RefBox.Text = defaultBranch;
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
            _runs = await _service.GetWorkflowRunsAsync();
            RunList.ItemsSource = null;
            RunList.ItemsSource = _runs;
            try
            {
                _workflows = await _service.GetWorkflowsAsync();
                WorkflowCombo.ItemsSource = null;
                WorkflowCombo.ItemsSource = _workflows;
                if (_workflows.Count > 0) WorkflowCombo.SelectedIndex = 0;
            }
            catch
            {
                // Actions 未启用或没有 workflow 时忽略
            }
            _selected = null;
            UpdateButtons();
            StatusText.Text = Loc.F("GitHub_RunsLoaded", _runs.Count);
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

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await LoadAsync();

    private void Run_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _selected = RunList.SelectedItem as GitHubWorkflowRunInfo;
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        var has = _selected is not null;
        RerunButton.IsEnabled = has && _selected!.Status == "completed";
        CancelButton.IsEnabled = has && (_selected!.Status == "in_progress" || _selected.Status == "queued");
        LogsButton.IsEnabled = has;
        OpenRunButton.IsEnabled = has && _selected!.HtmlUrl.Length > 0;
    }

    private async void Rerun_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;
        if (!Ui.Confirm(Loc.F("GitHub_RerunConfirm", _selected.Id))) return;
        try
        {
            await _service.RerunWorkflowRunAsync(_selected.Id);
            StatusText.Text = Loc.F("GitHub_RunRerun", _selected.Id);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            Ui.ShowError(ex);
        }
    }

    private async void Cancel_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;
        if (!Ui.Confirm(Loc.F("GitHub_CancelRunConfirm", _selected.Id))) return;
        try
        {
            await _service.CancelWorkflowRunAsync(_selected.Id);
            StatusText.Text = Loc.F("GitHub_RunCancelled", _selected.Id);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            Ui.ShowError(ex);
        }
    }

    private async void Logs_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;
        var dlg = new SaveFileDialog
        {
            Title = Loc.T("GitHub_DownloadLogs"),
            FileName = $"run-{_selected.Id}-logs.zip",
            Filter = "ZIP (*.zip)|*.zip|All files (*.*)|*.*"
        };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            StatusText.Text = Loc.T("GitHub_DownloadingLogs");
            await _service.DownloadWorkflowRunLogsAsync(_selected.Id, dlg.FileName);
            StatusText.Text = Loc.F("GitHub_LogsSaved", dlg.FileName);
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            Ui.ShowError(ex);
        }
    }

    private async void Dispatch_Click(object sender, RoutedEventArgs e)
    {
        if (WorkflowCombo.SelectedItem is not GitHubWorkflowInfo workflow)
        {
            Ui.Info(Loc.T("GitHub_Workflow"));
            return;
        }
        var reference = RefBox.Text.Trim();
        if (reference.Length == 0)
        {
            Ui.Info(Loc.T("GitHub_WorkflowRef"));
            return;
        }
        try
        {
            StatusText.Text = Loc.T("GitHub_Dispatching");
            await _service.DispatchWorkflowAsync(workflow.Id, reference);
            StatusText.Text = Loc.F("GitHub_WorkflowDispatched", workflow.Name, reference);
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            Ui.ShowError(ex);
        }
    }

    private void OpenRun_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null || _selected.HtmlUrl.Length == 0) return;
        try { Process.Start(new ProcessStartInfo(_selected.HtmlUrl) { UseShellExecute = true }); }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
