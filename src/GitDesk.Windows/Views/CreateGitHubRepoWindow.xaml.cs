using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using GitDesk.Windows.Services;

namespace GitDesk.Windows.Views;

/// <summary>
/// 在当前 GitHub 账号下创建仓库。只依赖设置里的 Token，不要求已经打开本地仓库。
/// </summary>
public partial class CreateGitHubRepoWindow : Window
{
    private bool _accountReady;
    private bool _busy;
    private bool _created;
    private string _htmlUrl = "";

    public CreateGitHubRepoWindow(bool loadAccount = true)
    {
        InitializeComponent();
        Anim.WindowIn(this);
        if (loadAccount) Loaded += Window_Loaded;
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        Loaded -= Window_Loaded;
        try
        {
            var user = await GitHubService.GetUserAsync();
            AccountText.Text = user.Login;
            AccountText.Foreground = (Brush)FindResource("TextBrush");
            _accountReady = true;
        }
        catch (Exception ex)
        {
            AccountText.Text = Loc.F("GitHub_AccountFailed", ex.Message);
            AccountText.Foreground = (Brush)FindResource("DangerBrush");
            StatusText.Text = ex.Message;
        }
        UpdateAvailability();
    }

    private void SetBusy(bool busy, string? status)
    {
        _busy = busy;
        if (!string.IsNullOrEmpty(status)) StatusText.Text = status;
        UpdateAvailability();
    }

    private void UpdateAvailability()
    {
        CreateButton.IsEnabled = _accountReady && !_busy && !_created;
    }

    private async void Create_Click(object sender, RoutedEventArgs e)
    {
        var name = NameBox.Text.Trim();
        if (name.Length == 0)
        {
            Ui.Info(Loc.T("GitHub_NewRepoNameRequired"));
            return;
        }
        if (!Regex.IsMatch(name, @"^[A-Za-z0-9._-]+$"))
        {
            Ui.Info(Loc.T("GitHub_NewRepoNameInvalid"));
            return;
        }

        SetBusy(true, Loc.T("GitHub_NewRepoCreating"));
        try
        {
            var info = await GitHubService.CreateRepositoryAsync(
                name, DescriptionBox.Text.Trim(), PrivateCheck.IsChecked == true, AutoInitCheck.IsChecked == true);
            _created = true;
            _htmlUrl = info.HtmlUrl;
            CloneUrlBox.Text = info.CloneUrl;
            ResultCard.Visibility = Visibility.Visible;
            StatusText.Text = Loc.F("GitHub_NewRepoCreated", info.FullName, info.HtmlUrl);
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            Ui.ShowError(ex);
        }
        finally
        {
            SetBusy(false, null);
        }
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(CloneUrlBox.Text);
            StatusText.Text = Loc.T("GitHub_Copied");
        }
        catch (Exception ex)
        {
            Ui.ShowError(ex);
        }
    }

    private void OpenPage_Click(object sender, RoutedEventArgs e)
    {
        if (_htmlUrl.Length == 0) return;
        try
        {
            Process.Start(new ProcessStartInfo(_htmlUrl) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Ui.ShowError(ex);
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
