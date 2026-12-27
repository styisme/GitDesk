using System.Windows;
using System.Windows.Controls;
using GitDesk.Windows.Services;
using Microsoft.Win32;

namespace GitDesk.Windows.Views;

/// <summary>设置窗口：提交身份、HTTPS 凭据、SSH 私钥。</summary>
public partial class SettingsWindow : Window
{
    public SettingsWindow()
    {
        InitializeComponent();
        // 小屏（例如 1366×768、1080p 带顶栏）上内容高于可用工作区时，限制窗口高度并交给 ScrollViewer 滚动，
        // 页脚固定，保证“保存 / 取消”不会被屏幕裁掉。WorkArea 不可用时退回主屏高度。
        ApplyScreenLimit();
        // 高度按内容自适应，但绝不超过工作区（超出部分交给 ScrollViewer，页脚固定）。
        Loaded += (_, _) => FitToContent();
        Anim.WindowIn(this);
        var s = AppSettings.Current;
        var language = string.IsNullOrWhiteSpace(s.Language) ? Loc.Auto : s.Language;
        foreach (var item in LanguageBox.Items.OfType<ComboBoxItem>())
            if (string.Equals(item.Tag as string, language, StringComparison.OrdinalIgnoreCase))
                LanguageBox.SelectedItem = item;
        if (LanguageBox.SelectedItem is null) LanguageBox.SelectedIndex = 0;

        var closeMode = CloseModes.Normalize(s.CloseBehavior);
        foreach (var item in CloseBehaviorBox.Items.OfType<ComboBoxItem>())
            if (string.Equals(item.Tag as string, closeMode, StringComparison.OrdinalIgnoreCase))
                CloseBehaviorBox.SelectedItem = item;
        if (CloseBehaviorBox.SelectedItem is null) CloseBehaviorBox.SelectedIndex = 0;

        var pull = PullStrategies.Normalize(s.PullStrategy);
        foreach (var item in PullStrategyBox.Items.OfType<ComboBoxItem>())
            if (string.Equals(item.Tag as string, pull, StringComparison.OrdinalIgnoreCase))
                PullStrategyBox.SelectedItem = item;
        if (PullStrategyBox.SelectedItem is null) PullStrategyBox.SelectedIndex = 0;

        var theme = Themes.Normalize(s.Theme);
        foreach (var item in ThemeBox.Items.OfType<ComboBoxItem>())
            if (string.Equals(item.Tag as string, theme, StringComparison.OrdinalIgnoreCase))
                ThemeBox.SelectedItem = item;
        if (ThemeBox.SelectedItem is null) ThemeBox.SelectedIndex = 0;

        var proxyMode = ProxyModes.Normalize(s.ProxyMode);
        foreach (var item in ProxyModeBox.Items.OfType<ComboBoxItem>())
            if (string.Equals(item.Tag as string, proxyMode, StringComparison.OrdinalIgnoreCase))
                ProxyModeBox.SelectedItem = item;
        if (ProxyModeBox.SelectedItem is null) ProxyModeBox.SelectedIndex = 0;
        ProxyUrlBox.Text = s.ProxyUrl;
        ProxyUserBox.Text = s.ProxyUsername;
        ProxyPassBox.Password = s.ProxyPassword;
        UpdateProxyPanel();

        AutoFetchBox.IsChecked = s.AutoFetchOnOpen;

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
        var dlg = new OpenFileDialog { Title = Loc.T("Settings_PickSshTitle") };
        if (dlg.ShowDialog(this) == true) SshKeyBox.Text = dlg.FileName;
    }

    private async void GitHubLogin_Click(object sender, RoutedEventArgs e)
    {
        GitHubLoginButton.IsEnabled = false;
        GitHubLoginHint.Text = Loc.T("Settings_LoginOpening");
        try
        {
            var result = await Task.Run(GitHubLogin.SignIn);
            UserBox.Text = result.User;
            TokenBox.Password = result.Token;
            GitHubLoginHint.Text = Loc.F("Settings_LoggedIn", result.User);
        }
        catch (Exception ex)
        {
            GitHubLoginHint.Text = ex is GitException ? ex.Message : Loc.F("Settings_LoginFailed", ex.Message);
        }
        finally
        {
            GitHubLoginButton.IsEnabled = true;
        }
    }

    private void ProxyMode_Changed(object sender, SelectionChangedEventArgs e) => UpdateProxyPanel();

    private void UpdateProxyPanel()
    {
        if (ProxyManualPanel is null) return;
        var manual = SelectedProxyMode == ProxyModes.Manual;
        ProxyManualPanel.Visibility = manual ? Visibility.Visible : Visibility.Collapsed;
        if (!manual) ProxyTestText.Text = "";
    }

    private string SelectedProxyMode =>
        (ProxyModeBox.SelectedItem as ComboBoxItem)?.Tag as string ?? ProxyModes.System;

    private void ShowProxyError(string message)
    {
        ProxyModeBox.SelectedItem = ProxyModeBox.Items.OfType<ComboBoxItem>()
            .FirstOrDefault(i => string.Equals(i.Tag as string, ProxyModes.Manual, StringComparison.Ordinal));
        UpdateProxyPanel();
        ProxyTestText.Text = message;
    }

    private async void ProxyTest_Click(object sender, RoutedEventArgs e)
    {
        ProxyConfig config;
        try
        {
            config = ProxyService.Create(SelectedProxyMode, ProxyUrlBox.Text, ProxyUserBox.Text, ProxyPassBox.Password);
        }
        catch (GitException ex)
        {
            ShowProxyError(ex.Message);
            return;
        }

        ProxyTestButton.IsEnabled = false;
        ProxyTestText.Text = Loc.T("Settings_ProxyTesting");
        try
        {
            await ProxyService.TestAsync(config);
            ProxyTestText.Text = Loc.T("Settings_ProxyTestOk");
        }
        catch (Exception ex)
        {
            ProxyTestText.Text = ex is GitException ? ex.Message : Loc.F("Settings_ProxyTestFailed", ex.Message);
        }
        finally
        {
            ProxyTestButton.IsEnabled = true;
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        ProxyConfig proxy;
        try
        {
            proxy = ProxyService.Create(SelectedProxyMode, ProxyUrlBox.Text, ProxyUserBox.Text, ProxyPassBox.Password);
        }
        catch (GitException ex)
        {
            ShowProxyError(ex.Message);
            return;
        }

        var s = AppSettings.Current;
        s.AuthorName = NameBox.Text.Trim();
        s.AuthorEmail = EmailBox.Text.Trim();
        s.Username = UserBox.Text.Trim();
        s.Password = TokenBox.Password;
        s.SshPrivateKeyPath = SshKeyBox.Text.Trim();
        s.SshPublicKeyPath = SshPubBox.Text.Trim();
        s.SshPassphrase = SshPassBox.Password;
        s.ProxyMode = proxy.Mode;
        s.ProxyUrl = proxy.Url;
        s.ProxyUsername = proxy.Username;
        s.ProxyPassword = proxy.Password;
        s.PullStrategy = (PullStrategyBox.SelectedItem as ComboBoxItem)?.Tag as string ?? PullStrategies.Merge;
        s.AutoFetchOnOpen = AutoFetchBox.IsChecked == true;
        s.Theme = Themes.Normalize((ThemeBox.SelectedItem as ComboBoxItem)?.Tag as string);
        var language = (LanguageBox.SelectedItem as ComboBoxItem)?.Tag as string ?? Loc.Auto;
        var languageChanged = !string.Equals(s.Language, language, StringComparison.OrdinalIgnoreCase);
        s.Language = language;
        s.CloseBehavior = CloseModes.Normalize((CloseBehaviorBox.SelectedItem as ComboBoxItem)?.Tag as string);
        s.Save();
        if (languageChanged) Loc.Apply(language);
        ThemeManager.Apply(s.Theme);
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    /// <summary>内容多高窗口就多高（上限为工作区），避免固定尺寸窗口把内容压扁或溢出屏幕。</summary>
    private void FitToContent()
    {
        var chrome = Height - SettingsScroll.ActualHeight;
        var target = SettingsScroll.ExtentHeight + chrome;
        if (double.IsNaN(target) || target <= 0) return;
        Height = Math.Min(MaxHeight, Math.Max(360, target));
        Recenter();
    }

    /// <summary>尺寸变化后重新居中，避免加高后窗口底部跑到屏幕外。</summary>
    private void Recenter()
    {
        var screenW = SystemParameters.PrimaryScreenWidth;
        var screenH = SystemParameters.PrimaryScreenHeight;
        if (double.IsNaN(screenW) || screenW <= 0) return;
        Left = Math.Max(0, (screenW - Width) / 2);
        Top = Math.Max(0, (screenH - Height) / 2);
    }

    /// <summary>把窗口高度限制在当前屏幕可用工作区内，避免对话框超出屏幕、底部内容被裁。</summary>
    private void ApplyScreenLimit()
    {
        var workArea = SystemParameters.WorkArea.Height;
        if (double.IsNaN(workArea) || workArea <= 0)
            workArea = SystemParameters.PrimaryScreenHeight;
        if (double.IsNaN(workArea) || workArea <= 0)
            workArea = 768; // 兜底：宁可滚动也不要超出屏幕
        MaxHeight = Math.Max(360, workArea - 64);
        // 已被限制高度时会由 ScrollViewer 滚动，居中显示更稳（避免跟随 owner 偏移后压到屏幕边缘）。
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
    }
}
