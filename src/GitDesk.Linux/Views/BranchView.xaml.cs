using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GitDesk.Windows.Services;

namespace GitDesk.Windows.Views;

/// <summary>“分支”页：本地/远程分支的检出、新建、删除、合并。</summary>
public partial class BranchView : UserControl
{
    public BranchView()
    {
        InitializeComponent();
    }

    private static GitService Git => GitService.Current;
    private MainWindow? Host => Window.GetWindow(this) as MainWindow;

    public void RefreshData()
    {
        if (!Git.IsOpen) return;
        var all = Git.Branches();
        LocalList.ItemsSource = all.Where(b => !b.IsRemote).ToList();
        RemoteList.ItemsSource = all.Where(b => b.IsRemote).ToList();
        Anim.StaggerItems(LocalList, 24, 8);
        Anim.StaggerItems(RemoteList, 24, 8);
        LocalHeader.Text = Loc.F("Branch_LocalHeader", all.Count(b => !b.IsRemote));
        RemoteHeader.Text = Loc.F("Branch_RemoteHeader", all.Count(b => b.IsRemote));
    }

    private void Refresh_Click(object sender, RoutedEventArgs e)
    {
        try { RefreshData(); Host?.UpdateShell(); }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void CreateBranch_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new PromptWindow(Loc.T("Branch_NewTitle"), Loc.T("Branch_NewPrompt")) { Owner = Window.GetWindow(this) };
        if (dlg.ShowDialog() != true) return;

        try
        {
            Git.CreateBranch(dlg.Value);
            RefreshData();
            Host?.SetStatus(Loc.F("Branch_Created", dlg.Value));
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void Checkout_Click(object sender, RoutedEventArgs e) => CheckoutBranch(LocalList.SelectedItem);

    private void LocalList_DoubleClick(object sender, MouseButtonEventArgs e) => CheckoutBranch(LocalList.SelectedItem);

    private void RemoteList_DoubleClick(object sender, MouseButtonEventArgs e) => CheckoutBranch(RemoteList.SelectedItem);

    private void CheckoutBranch(object? selected)
    {
        if (selected is not BranchItem item)
        {
            Ui.Info(Loc.T("Branch_SelectToCheckout"));
            return;
        }

        try
        {
            var name = Git.Checkout(item.FriendlyName);
            RefreshData();
            Host?.UpdateShell();
            Host?.SetStatus(Loc.F("Branch_Switched", name));
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (LocalList.SelectedItem is not BranchItem item)
        {
            Ui.Info(Loc.T("Branch_SelectToDelete"));
            return;
        }
        if (!Ui.Confirm(Loc.F("Branch_DeleteConfirm", item.FriendlyName))) return;

        try
        {
            Git.DeleteBranch(item.FriendlyName);
            RefreshData();
            Host?.SetStatus(Loc.F("Branch_Deleted", item.FriendlyName));
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void Rename_Click(object sender, RoutedEventArgs e)
    {
        if (LocalList.SelectedItem is not BranchItem item)
        {
            Ui.Info(Loc.T("Branch_SelectRename"));
            return;
        }

        var dlg = new PromptWindow(Loc.T("Branch_RenameTitle"), Loc.T("Branch_RenamePrompt"), item.FriendlyName)
        {
            Owner = Window.GetWindow(this)
        };
        if (dlg.ShowDialog() != true) return;

        try
        {
            var name = Git.RenameBranch(item.FriendlyName, dlg.Value);
            RefreshData();
            Host?.UpdateShell();
            Host?.SetStatus(Loc.F("Branch_RenameDone", name));
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void Prune_Click(object sender, RoutedEventArgs e)
    {
        if (!GitEnvironment.IsAvailable)
        {
            Ui.Info(Loc.T("Branch_PruneNoGit"));
            return;
        }

        _ = Host?.RunBackgroundAsync(Loc.T("Branch_PruneBusy"),
            () => Git.PruneRemotes(),
            () =>
            {
                RefreshData();
                Host?.UpdateShell();
            });
    }

    private void Merge_Click(object sender, RoutedEventArgs e)
    {
        if (LocalList.SelectedItem is not BranchItem item)
        {
            Ui.Info(Loc.T("Branch_SelectToMerge"));
            return;
        }
        if (!Ui.Confirm(Loc.F("Branch_MergeConfirm", item.FriendlyName, Git.CurrentBranchName))) return;

        _ = Host?.RunBackgroundAsync(Loc.F("Branch_Merging", item.FriendlyName), () => Git.Merge(item.FriendlyName),
            () => { RefreshData(); Host?.UpdateShell(); });
    }

    private void Rebase_Click(object sender, RoutedEventArgs e)
    {
        var item = LocalList.SelectedItem as BranchItem ?? RemoteList.SelectedItem as BranchItem;
        if (item is null)
        {
            Ui.Info(Loc.T("Branch_RebaseNoTarget"));
            return;
        }
        if (item.IsCurrent)
        {
            Ui.Info(Loc.T("Branch_RebaseSelf"));
            return;
        }
        if (!Ui.Confirm(Loc.F("Branch_RebaseConfirm", item.FriendlyName))) return;

        try
        {
            Host?.SetStatus(Git.Rebase(item.FriendlyName));
            RefreshData();
            Host?.UpdateShell();
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void DeleteRemote_Click(object sender, RoutedEventArgs e)
    {
        if (RemoteList.SelectedItem is not BranchItem item)
        {
            Ui.Info(Loc.T("Branch_SelectRemoteDelete"));
            return;
        }
        if (!Ui.Confirm(Loc.F("Branch_RemoteDeleteConfirm", item.FriendlyName))) return;

        _ = Host?.RunBackgroundAsync(Loc.F("Branch_DeleteRemoteBusy", item.FriendlyName),
            () => Git.DeleteRemoteBranch(item.FriendlyName),
            () => { RefreshData(); Host?.UpdateShell(); });
    }

    private void SetUpstream_Click(object sender, RoutedEventArgs e)
    {
        if (LocalList.SelectedItem is not BranchItem local || RemoteList.SelectedItem is not BranchItem remote)
        {
            Ui.Info(Loc.T("Branch_SelectLocalForUpstream"));
            return;
        }
        if (!Ui.Confirm(Loc.F("Branch_UpstreamConfirm", local.FriendlyName, remote.FriendlyName))) return;

        try
        {
            Git.SetUpstream(local.FriendlyName, remote.FriendlyName);
            RefreshData();
            Host?.UpdateShell();
            Host?.SetStatus(Loc.F("Branch_UpstreamSet", remote.FriendlyName));
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }
}
