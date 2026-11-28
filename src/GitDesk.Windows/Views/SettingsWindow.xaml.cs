using System.Windows;
using GitDesk.Windows.Services;
using Microsoft.Win32;

namespace GitDesk.Windows.Views;

/// <summary>设置窗口：提交身份、HTTPS 凭据、SSH 私钥。</summary>
public partial class SettingsWindow : Window
{
    public SettingsWindow()
    {
        InitializeComponent();
        Anim.WindowIn(this);
        var s = AppSettings.Current;
        NameBox.Text = s.AuthorName;
        EmailBox.Text = s.AuthorEmail;
        UserBox.Text = s.Username;
        TokenBox.Password = s.Password;
        SshKeyBox.Text = s.SshPrivateKeyPath;
        SshPubBox.Text = s.SshPublicKeyPath;
        SshPassBox.Password = s.SshPassphrase;
        RefreshGitState();
    }

    /// <summary>没有 Git 时隐藏依赖它的入口；装好后自动恢复。</summary>
    private void RefreshGitState()
    {
        var info = GitEnvironment.RefreshAndPatchPath();
        GitMissingCard.Visibility = info.Available ? Visibility.Collapsed : Visibility.Visible;
        GitReadyText.Visibility = info.Available ? Visibility.Visible : Visibility.Collapsed;
        GitReadyText.Text = info.Display;
        GitHubSection.Visibility = info.Available ? Visibility.Visible : Visibility.Collapsed;
        SshSection.Visibility = info.Available ? Visibility.Visible : Visibility.Collapsed;
    }

    private void InstallGit_Click(object sender, RoutedEventArgs e)
    {
        new GitSetupWindow(false) { Owner = this }.ShowDialog();
        RefreshGitState();
        AppSettings.Current.GitSetupAsked = true;
        AppSettings.Current.GitInstallDeclined = !GitEnvironment.IsAvailable;
        AppSettings.Current.Save();
    }

    private void PickSshKey_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Title = "选择 SSH 私钥（如 id_rsa）" };
        if (dlg.ShowDialog(this) == true) SshKeyBox.Text = dlg.FileName;
    }

    private async void GitHubLogin_Click(object sender, RoutedEventArgs e)
    {
        GitHubLoginButton.IsEnabled = false;
        GitHubLoginHint.Text = "正在打开浏览器，请在授权页完成确认…";
        try
        {
            var result = await Task.Run(GitHubLogin.SignIn);
            UserBox.Text = result.User;
            TokenBox.Password = result.Token;
            GitHubLoginHint.Text = $"已登录：{result.User}，token 已自动填入，记得点保存。";
        }
        catch (Exception ex)
        {
            GitHubLoginHint.Text = ex is GitException ? ex.Message : "登录失败：" + ex.Message;
        }
        finally
        {
            GitHubLoginButton.IsEnabled = true;
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var s = AppSettings.Current;
        s.AuthorName = NameBox.Text.Trim();
        s.AuthorEmail = EmailBox.Text.Trim();
        s.Username = UserBox.Text.Trim();
        s.Password = TokenBox.Password;
        s.SshPrivateKeyPath = SshKeyBox.Text.Trim();
        s.SshPublicKeyPath = SshPubBox.Text.Trim();
        s.SshPassphrase = SshPassBox.Password;
        s.Save();
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
