using System.Windows;
using MGit.Windows.Services;
using Microsoft.Win32;

namespace MGit.Windows.Views;

/// <summary>设置窗口：提交身份、HTTPS 凭据、SSH 私钥。</summary>
public partial class SettingsWindow : Window
{
    public SettingsWindow()
    {
        InitializeComponent();
        var s = AppSettings.Current;
        NameBox.Text = s.AuthorName;
        EmailBox.Text = s.AuthorEmail;
        UserBox.Text = s.Username;
        TokenBox.Password = s.Password;
        SshKeyBox.Text = s.SshPrivateKeyPath;
        SshPubBox.Text = s.SshPublicKeyPath;
        SshPassBox.Password = s.SshPassphrase;
    }

    private void PickSshKey_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Title = "选择 SSH 私钥（如 id_rsa）" };
        if (dlg.ShowDialog(this) == true) SshKeyBox.Text = dlg.FileName;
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
