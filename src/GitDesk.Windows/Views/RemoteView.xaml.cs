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
        if (!GitEnvironment.IsAvailable)
            RemoteHint.Text = "提示：未检测到 Git，SSH 远程（git@…）暂不可用；请改用 HTTPS，或在“设置”里安装 Git。";
    }

    private static GitService Git => GitService.Current;
    private MainWindow? Host => Window.GetWindow(this) as MainWindow;

    public void RefreshData()
    {
        if (!Git.IsOpen) return;
        RemoteList.ItemsSource = Git.Remotes();
        Anim.StaggerItems(RemoteList, 24, 8);
        if (RemoteList.SelectedItem is null && RemoteList.Items.Count > 0)
            RemoteList.SelectedIndex = 0;
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        var nameDlg = new PromptWindow("添加远程", "远程名称", "origin") { Owner = Window.GetWindow(this) };
        if (nameDlg.ShowDialog() != true) return;

        var urlDlg = new PromptWindow("添加远程", $"远程 {nameDlg.Value} 的地址（HTTPS 或 SSH）")
            { Owner = Window.GetWindow(this) };
        if (urlDlg.ShowDialog() != true) return;

        try
        {
            Git.AddRemote(nameDlg.Value, urlDlg.Value);
            RefreshData();
            Host?.SetStatus($"已添加远程 {nameDlg.Value}");
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (RemoteList.SelectedItem is not RemoteItem item)
        {
            Ui.Info("请先选择要删除的远程");
            return;
        }
        if (!Ui.Confirm($"删除远程 “{item.Name}”？（不会删除服务器上的仓库）")) return;

        try
        {
            Git.RemoveRemote(item.Name);
            RefreshData();
            Host?.SetStatus("已删除远程 " + item.Name);
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void Fetch_Click(object sender, RoutedEventArgs e)
    {
        if (RemoteList.SelectedItem is not RemoteItem item)
        {
            Ui.Info("请先选择要获取的远程");
            return;
        }

        _ = Host?.RunBackgroundAsync($"正在获取 {item.Name}…", () =>
        {
            Git.Fetch(item.Name);
            return $"已获取 {item.Name} 的最新引用";
        }, RefreshData);
    }

    private void Pull_Click(object sender, RoutedEventArgs e) =>
        _ = Host?.RunBackgroundAsync("正在 pull…", () => Git.Pull(), RefreshData);

    private void Push_Click(object sender, RoutedEventArgs e) =>
        _ = Host?.RunBackgroundAsync("正在 push…", () => Git.Push(), RefreshData);
}
