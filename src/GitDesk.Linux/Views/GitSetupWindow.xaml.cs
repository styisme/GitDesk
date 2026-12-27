using System.Windows;
using GitDesk.Windows.Services;

namespace GitDesk.Windows.Views;

/// <summary>
/// 首次启动/设置里调用的 Git 安装向导：说明影响、自动安装（winget→官方安装包）、失败可重试。
/// </summary>
public partial class GitSetupWindow : Window
{
    private readonly bool _firstRun;
    private bool _installing;
    private bool _installed;
    private readonly List<string> _log = new();

    /// <summary>用户选择暂不安装（关窗也算）。</summary>
    public bool Declined { get; private set; }

    /// <summary>本次是否成功装好 Git。</summary>
    public bool Installed => _installed;

    public GitSetupWindow(bool firstRun)
    {
        InitializeComponent();
        Anim.WindowIn(this);
        _firstRun = firstRun;

        Heading.Text = Loc.T(firstRun ? "GitSetup_FirstHeading" : "GitSetup_InstallHeading");
        SubHeading.Text = Loc.T(firstRun ? "GitSetup_FirstSub" : "GitSetup_InstallSub");

        BodyText.Text = Loc.T(firstRun ? "GitSetup_FirstBody" : "GitSetup_InstallBody");

        if (!firstRun) SkipButton.Content = Loc.T("GitSetup_Close");

        var info = GitEnvironment.RefreshAndPatchPath();
        StateText.Text = info.Available ? Loc.T("GitSetup_Available") : info.Display;
        DetailText.Text = info.Available
            ? Loc.T("GitSetup_AvailableDetail")
            : Loc.T("GitSetup_NoGitDetail");

        if (info.Available)
        {
            InstallButton.Content = Loc.T("GitSetup_Done");
            InstallButton.Click -= Install_Click;
            InstallButton.Click += (_, _) => Close();
            SkipButton.Visibility = Visibility.Collapsed;
            _installed = true;
        }
    }

    private async void Install_Click(object sender, RoutedEventArgs e)
    {
        if (_installing) return;
        if (_installed)
        {
            Close();
            return;
        }

        _installing = true;
        InstallButton.IsEnabled = false;
        SkipButton.IsEnabled = false;
        SkipButton.Content = Loc.T("GitSetup_Later");
        Bar.Visibility = Visibility.Visible;
        LogBox.Visibility = Visibility.Visible;
        StateText.Text = Loc.T("GitSetup_Installing");
        DetailText.Text = Loc.T("GitSetup_DoNotClose");
        AppendLog(Loc.T("GitSetup_StartLog"));

        try
        {
            var result = await GitInstaller.InstallAsync(line =>
            {
                // 后台线程 → UI 线程
                Dispatcher.Invoke(() => AppendLog(line));
            });

            if (result.Ok)
            {
                _installed = true;
                StateText.Text = Loc.T("GitSetup_Complete");
                DetailText.Text = Loc.F("GitSetup_CompleteDetail", result.Message);
                Bar.Visibility = Visibility.Collapsed;
                InstallButton.Content = Loc.T("GitSetup_Done");
                InstallButton.IsEnabled = true;
                SkipButton.Visibility = Visibility.Collapsed;
            }
            else
            {
                StateText.Text = Loc.T("GitSetup_NotComplete");
                DetailText.Text = result.Message;
                Bar.Visibility = Visibility.Collapsed;
                InstallButton.Content = Loc.T("GitSetup_Retry");
                InstallButton.IsEnabled = true;
                SkipButton.IsEnabled = true;
                AppendLog(result.Message);
            }
        }
        catch (Exception ex)
        {
            StateText.Text = Loc.T("GitSetup_Error");
            DetailText.Text = ex.Message;
            Bar.Visibility = Visibility.Collapsed;
            InstallButton.Content = Loc.T("GitSetup_Retry");
            InstallButton.IsEnabled = true;
            SkipButton.IsEnabled = true;
            AppendLog(ex.Message);
        }
        finally
        {
            _installing = false;
        }
    }

    private void Skip_Click(object sender, RoutedEventArgs e)
    {
        if (_installing) return;
        Declined = !_installed;
        Close();
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (_installing)
        {
            e.Cancel = true;
            return;
        }
        if (!_installed) Declined = true;
        base.OnClosing(e);
    }

    private void AppendLog(string line)
    {
        _log.Add(line);
        if (_log.Count > 8) _log.RemoveAt(0);
        LogBox.Text = string.Join(Environment.NewLine, _log);
        LogBox.ScrollToEnd();
    }
}
