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
        LocalHeader.Text = $"本地分支 ({(all.Count(b => !b.IsRemote))})";
        RemoteHeader.Text = $"远程分支 ({all.Count(b => b.IsRemote)})，双击可检出为本地分支";
    }

    private void Refresh_Click(object sender, RoutedEventArgs e)
    {
        try { RefreshData(); Host?.UpdateShell(); }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void CreateBranch_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new PromptWindow("新建分支", "分支名（基于当前 HEAD）") { Owner = Window.GetWindow(this) };
        if (dlg.ShowDialog() != true) return;

        try
        {
            Git.CreateBranch(dlg.Value);
            RefreshData();
            Host?.SetStatus("已创建分支 " + dlg.Value);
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
            Ui.Info("请先选择一个分支");
            return;
        }

        try
        {
            var name = Git.Checkout(item.FriendlyName);
            RefreshData();
            Host?.UpdateShell();
            Host?.SetStatus($"已切换到 {name}");
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (LocalList.SelectedItem is not BranchItem item)
        {
            Ui.Info("请先选择要删除的本地分支");
            return;
        }
        if (!Ui.Confirm($"删除本地分支 “{item.FriendlyName}”？")) return;

        try
        {
            Git.DeleteBranch(item.FriendlyName);
            RefreshData();
            Host?.SetStatus("已删除分支 " + item.FriendlyName);
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void Merge_Click(object sender, RoutedEventArgs e)
    {
        if (LocalList.SelectedItem is not BranchItem item)
        {
            Ui.Info("请先选择要合并进来的分支");
            return;
        }
        if (!Ui.Confirm($"把 “{item.FriendlyName}” 合并到当前分支 {Git.CurrentBranchName}？")) return;

        _ = Host?.RunBackgroundAsync($"正在合并 {item.FriendlyName}…", () => Git.Merge(item.FriendlyName),
            () => { RefreshData(); Host?.UpdateShell(); });
    }
}
