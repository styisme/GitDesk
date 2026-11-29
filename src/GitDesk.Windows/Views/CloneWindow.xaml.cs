using System.IO;
using System.Windows;
using GitDesk.Windows.Services;
using Microsoft.Win32;

namespace GitDesk.Windows.Views;

/// <summary>克隆对话框：远程地址 + 目标目录 + 进度。</summary>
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
        var dlg = new OpenFolderDialog { Title = Loc.T("Clone_SelectDir") };
        if (dlg.ShowDialog(this) == true) TargetBox.Text = dlg.FolderName;
    }

    private async void Clone_Click(object sender, RoutedEventArgs e)
    {
        var url = UrlBox.Text.Trim();
        var target = TargetBox.Text.Trim();

        if (string.IsNullOrWhiteSpace(url) || !url.Contains("://") && !url.Contains('@'))
        {
            Ui.Info(Loc.T("Clone_InvalidUrl"));
            return;
        }
        if (string.IsNullOrWhiteSpace(target))
        {
            Ui.Info(Loc.T("Clone_DirRequired"));
            return;
        }
        if (GitCli.LooksSsh(url) && !GitEnvironment.IsAvailable)
        {
            Ui.Info(Loc.T("Clone_SshNoGit"));
            return;
        }

        SetBusy(true);
        var progress = new Progress<string>(s => ProgressText.Text = s);
        var percent = new Progress<double>(p => CloneBar.Value = p);

        try
        {
            await Task.Run(() => GitService.Current.Clone(url, target, progress, percent));
            ProgressText.Text = Loc.T("Clone_Done");
            DialogResult = true;
        }
        catch (Exception ex)
        {
            ProgressText.Text = Loc.T("Clone_Failed");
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

    private void CloneUser_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new CloneUserWindow { Owner = this };
        if (dlg.ShowDialog() == true || dlg.ClonedAny) DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
