using System.IO;
using System.Windows;
using MGit.Windows.Services;
using Microsoft.Win32;

namespace MGit.Windows.Views;

/// <summary>克隆对话框：URL + 目标目录 + 进度（对应 MGit 的 CloneActivity 带进度和取消）。</summary>
public partial class CloneWindow : Window
{
    public CloneWindow()
    {
        InitializeComponent();
        Anim.WindowIn(this);
        if (!GitEnvironment.IsAvailable) SshHint.Visibility = Visibility.Visible;
        UrlBox.Focus();
        UrlBox.CaretIndex = UrlBox.Text.Length;
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { Title = "选择克隆到的目录（空目录）" };
        if (dlg.ShowDialog(this) == true) TargetBox.Text = dlg.FolderName;
    }

    private async void Clone_Click(object sender, RoutedEventArgs e)
    {
        var url = UrlBox.Text.Trim();
        var target = TargetBox.Text.Trim();

        if (string.IsNullOrWhiteSpace(url) || !url.Contains("://") && !url.Contains('@'))
        {
            Ui.Info("请填写有效的远程仓库地址（https://… 或 git@host:path.git）");
            return;
        }
        if (string.IsNullOrWhiteSpace(target))
        {
            Ui.Info("请选择克隆到的目录");
            return;
        }
        if (GitCli.LooksSsh(url) && !GitEnvironment.IsAvailable)
        {
            Ui.Info("SSH 地址需要 Git for Windows。请改用 HTTPS 地址，或在“设置”里安装 Git。");
            return;
        }

        SetBusy(true);
        var progress = new Progress<string>(s => ProgressText.Text = s);
        var percent = new Progress<double>(p => CloneBar.Value = p);

        try
        {
            await Task.Run(() => GitService.Current.Clone(url, target, progress, percent));
            ProgressText.Text = "克隆完成";
            DialogResult = true;
        }
        catch (Exception ex)
        {
            ProgressText.Text = "克隆失败";
            Ui.ShowError(ex);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void SetBusy(bool busy)
    {
        CloneButton.IsEnabled = !busy;
        UrlBox.IsEnabled = !busy;
        TargetBox.IsEnabled = !busy;
        CloneBar.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        if (busy) CloneBar.IsIndeterminate = true;
        Cursor = busy ? System.Windows.Input.Cursors.Wait : System.Windows.Input.Cursors.Arrow;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
