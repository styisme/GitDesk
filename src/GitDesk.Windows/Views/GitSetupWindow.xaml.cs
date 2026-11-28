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

        Heading.Text = firstRun ? "本机还没有 Git" : "安装 Git";
        SubHeading.Text = firstRun ? "首次启动检查" : "用于 SSH 传输与 GitHub 一键登录";

        BodyText.Text = firstRun
            ? "GitDesk 内置 LibGit2，本地提交、历史、分支和 HTTPS 拉取推送都能直接使用；" +
              "但 SSH 地址（git@…）和 GitHub 一键登录需要 Git for Windows。\n\n" +
              "现在自动安装吗？安装过程可能弹出一次 UAC 授权，除此之外不需要手动操作。"
            : "SSH 地址（git@…）和 GitHub 一键登录依赖 Git for Windows。\n\n" +
              "现在自动安装吗？安装过程可能弹出一次 UAC 授权，除此之外不需要手动操作。";

        if (!firstRun) SkipButton.Content = "关闭";

        var info = GitEnvironment.RefreshAndPatchPath();
        StateText.Text = info.Available ? "Git 已经可用" : info.Display;
        DetailText.Text = info.Available
            ? "无需安装，可直接使用全部功能。"
            : "本地仓库与 HTTPS 远程不受影响，Git 相关入口会在安装后自动出现。";

        if (info.Available)
        {
            InstallButton.Content = "完成";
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
        SkipButton.Content = "暂不安装";
        Bar.Visibility = Visibility.Visible;
        LogBox.Visibility = Visibility.Visible;
        StateText.Text = "正在安装…";
        DetailText.Text = "请不要关闭窗口；如需授权，请在 UAC 弹窗里点“是”。";
        AppendLog("开始安装 Git for Windows");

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
                StateText.Text = "安装完成";
                DetailText.Text = result.Message + "，Git 相关入口已启用。";
                Bar.Visibility = Visibility.Collapsed;
                InstallButton.Content = "完成";
                InstallButton.IsEnabled = true;
                SkipButton.Visibility = Visibility.Collapsed;
            }
            else
            {
                StateText.Text = "安装没有完成";
                DetailText.Text = result.Message;
                Bar.Visibility = Visibility.Collapsed;
                InstallButton.Content = "重试安装";
                InstallButton.IsEnabled = true;
                SkipButton.IsEnabled = true;
                AppendLog(result.Message);
            }
        }
        catch (Exception ex)
        {
            StateText.Text = "安装失败";
            DetailText.Text = ex.Message;
            Bar.Visibility = Visibility.Collapsed;
            InstallButton.Content = "重试安装";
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
