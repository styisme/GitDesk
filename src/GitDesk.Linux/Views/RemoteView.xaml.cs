using System.Windows;
using System.Windows.Controls;
using GitDesk.Windows.Services;

namespace GitDesk.Windows.Views;

/// <summary>“远程”页：远程管理，fetch / pull / push 都在这里触发。</summary>
public partial class RemoteView : UserControl
{
    public RemoteView()
    {
        InitializeComponent();
        RefreshHint();
    }

    private static GitService Git => GitService.Current;
    private MainWindow? Host => Window.GetWindow(this) as MainWindow;

    private void RefreshHint()
    {
        RemoteHint.SetResourceReference(TextBlock.TextProperty, "Remote_Hint");
        if (!GitEnvironment.IsAvailable)
            RemoteHint.Text = Loc.T("Remote_NoGitHint");
    }

    public void RefreshData()
    {
        if (!Git.IsOpen) return;
        RefreshHint();
        RemoteList.ItemsSource = Git.Remotes();
        Anim.StaggerItems(RemoteList, 24, 8);
        if (RemoteList.SelectedItem is null && RemoteList.Items.Count > 0)
            RemoteList.SelectedIndex = 0;
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        var nameDlg = new PromptWindow(Loc.T("Remote_AddTitle"), Loc.T("Remote_NamePrompt"), "origin") { Owner = Window.GetWindow(this) };
        if (nameDlg.ShowDialog() != true) return;

        var urlDlg = new PromptWindow(Loc.T("Remote_AddTitle"), Loc.F("Remote_UrlPrompt", nameDlg.Value))
            { Owner = Window.GetWindow(this) };
        if (urlDlg.ShowDialog() != true) return;

        try
        {
            Git.AddRemote(nameDlg.Value, urlDlg.Value);
            RefreshData();
            Host?.SetStatus(Loc.F("Remote_Added", nameDlg.Value));
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (RemoteList.SelectedItem is not RemoteItem item)
        {
            Ui.Info(Loc.T("Remote_SelectRemove"));
            return;
        }
        if (!Ui.Confirm(Loc.F("Remote_RemoveConfirm", item.Name))) return;

        try
        {
            Git.RemoveRemote(item.Name);
            RefreshData();
            Host?.SetStatus(Loc.F("Remote_Removed", item.Name));
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void Fetch_Click(object sender, RoutedEventArgs e)
    {
        if (RemoteList.SelectedItem is not RemoteItem item)
        {
            Ui.Info(Loc.T("Remote_SelectFetch"));
            return;
        }

        _ = Host?.RunBackgroundAsync(Loc.F("Remote_Fetching", item.Name), () =>
        {
            Git.Fetch(item.Name);
            return Loc.F("Remote_Fetched", item.Name);
        }, RefreshData);
    }

    private void Pull_Click(object sender, RoutedEventArgs e) =>
        _ = Host?.RunBackgroundAsync(Loc.T("Remote_Pulling"), () => Git.Pull(), RefreshData);

    private void Push_Click(object sender, RoutedEventArgs e) =>
        _ = Host?.RunBackgroundAsync(Loc.T("Remote_Pushing"), () => Git.Push(), RefreshData);

    private void GitHub_Click(object sender, RoutedEventArgs e)
    {
        if (!Git.IsOpen || string.IsNullOrEmpty(Git.RepoPath))
        {
            Ui.Info(Loc.T("GitHub_OpenRepoFirst"));
            return;
        }
        new GitHubWindow(Git.RepoPath) { Owner = Window.GetWindow(this) }.ShowDialog();
    }
}
