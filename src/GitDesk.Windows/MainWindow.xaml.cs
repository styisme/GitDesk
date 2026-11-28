using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using GitDesk.Windows.Services;
using GitDesk.Windows.Views;
using Microsoft.Win32;

namespace GitDesk.Windows;

public partial class MainWindow : Window
{
    private readonly StatusView _statusView = new();
    private readonly LogView _logView = new();
    private readonly BranchView _branchView = new();
    private readonly RemoteView _remoteView = new();
    private bool _busy;
    private double _navBarTop;
    private double _navBarHeight;

    public MainWindow()
    {
        InitializeComponent();
        Anim.WindowIn(this);
        RenderRecent();
        NavList.SelectedIndex = 0;
        UpdateShell();
        if (!GitEnvironment.IsAvailable)
            SetStatus(Loc.T("Main_NoGitStatus"));

        Loaded += (_, _) => UpdateNavIndicator(false);
        NavIndicatorLayer.SizeChanged += (_, _) => UpdateNavIndicator(false);
    }

    private static GitService Git => GitService.Current;

    /// <summary>供离屏渲染/脚本调用：直接打开并刷新。</summary>
    public void OpenRepository(string path)
    {
        Git.Open(path);
        SetStatus(Loc.F("Main_Opened", Git.RepoPath));
        UpdateShell();
    }

    /// <summary>供离屏渲染/脚本调用：切到指定页面。</summary>
    public void SelectPage(string tag)
    {
        var item = NavList.Items.OfType<ListBoxItem>().FirstOrDefault(i => (i.Tag as string) == tag);
        if (item is not null) NavList.SelectedItem = item;
        ShowPage(tag);
    }

    // ── 界面状态 ──────────────────────────────────────────

    /// <summary>仓库打开/关闭后整体刷新：欢迎页、顶栏、当前页。</summary>
    public void UpdateShell()
    {
        var open = Git.IsOpen;
        WelcomePanel.Visibility = open ? Visibility.Collapsed : Visibility.Visible;
        PageHost.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        BranchPill.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        NavList.IsEnabled = open;
        NavList.Opacity = open ? 1.0 : 0.4;
        RefreshNavButton.IsEnabled = open;
        CloseNavButton.IsEnabled = open;

        if (open)
        {
            RepoPathText.Text = Git.RepoPath;
            try
            {
                var snap = Git.Snapshot();
                BranchText.Text = snap.Branch;
                AheadBehindText.Text = snap.Detached
                    ? Loc.T("Main_Detached")
                    : !snap.HasUpstream
                        ? Loc.T("Main_NoUpstream")
                        : snap.Ahead + snap.Behind == 0
                            ? Loc.T("Main_Synced")
                            : Loc.F("Main_AheadBehind", snap.Ahead, snap.Behind);
            }
            catch
            {
                BranchText.Text = "—";
                AheadBehindText.Text = "";
            }
            if (NavList.SelectedIndex < 0) NavList.SelectedIndex = 0;
            ShowPage(CurrentPageTag());
            UpdateNavIndicator(false);
        }
        else
        {
            RepoPathText.Text = Loc.T("Main_NoRepo");
            BranchText.Text = "—";
            AheadBehindText.Text = "";
            PageHost.Content = null;
            _shownPage = null;
            NavList.SelectedIndex = -1;
            UpdateNavIndicator(false);
            RenderRecent();
        }
    }

    private string CurrentPageTag() =>
        (NavList.SelectedItem as ListBoxItem)?.Tag as string ?? "status";

    private string? _shownPage;

    private void ShowPage(string tag)
    {
        if (!Git.IsOpen) return;

        var page = tag switch
        {
            "log" => (FrameworkElement)_logView,
            "branch" => _branchView,
            "remote" => _remoteView,
            _ => _statusView
        };

        var entering = tag != _shownPage;
        // 同一个页面重复赋给 Content 会把控件从可视树摘下再挂回，正在播放的淡入动画会丢失，
        // 控件可能停在 Opacity=0 上。只有真的换页时才重新挂载。
        var contentChanged = !ReferenceEquals(PageHost.Content, page);
        if (contentChanged) PageHost.Content = page;
        try
        {
            switch (tag)
            {
                case "log": _logView.RefreshData(); break;
                case "branch": _branchView.RefreshData(); break;
                case "remote": _remoteView.RefreshData(); break;
                default: _statusView.RefreshData(); break;
            }
        }
        catch (Exception ex)
        {
            Ui.ShowError(ex);
        }

        if (entering && contentChanged) Anim.PageIn(page);
        _shownPage = tag;
    }

    private void Nav_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateNavIndicator(true);
        if (!IsLoaded || !Git.IsOpen) return;
        ShowPage(CurrentPageTag());
    }

    /// <summary>
    /// 导航蓝条：单一覆盖层在选中项之间滑动，而不是让每个项各自显示/隐藏一条。
    /// 用 Canvas.Top + Height 动画，跟随项位置与高度；首屏和截图模式直接落位。
    /// </summary>
    private void UpdateNavIndicator(bool animate)
    {
        if (NavIndicator is null) return;

        if (NavList.SelectedItem is not ListBoxItem item)
        {
            if (NavIndicator.Opacity <= 0 && NavIndicator.Visibility != Visibility.Visible) return;
            if (!Anim.Enabled)
            {
                NavIndicator.Opacity = 0;
                NavIndicator.Visibility = Visibility.Collapsed;
            }
            else
            {
                Anim.FadeOut(NavIndicator, () => NavIndicator.Visibility = Visibility.Collapsed, 120);
            }
            return;
        }

        if (NavList.ItemContainerGenerator.ContainerFromItem(item) is not ListBoxItem container ||
            container.ActualHeight <= 0)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => UpdateNavIndicator(animate)));
            return;
        }

        var top = container.TransformToAncestor(NavHost)
            .Transform(new Point(0, 0)).Y + 4;
        var height = Math.Max(28, container.ActualHeight - 8);
        var wasVisible = NavIndicator.Visibility == Visibility.Visible && NavIndicator.Opacity > 0.2;

        NavIndicator.Visibility = Visibility.Visible;
        if (!animate || !Anim.Enabled || !wasVisible)
        {
            NavIndicator.BeginAnimation(Canvas.TopProperty, null);
            NavIndicator.BeginAnimation(FrameworkElement.HeightProperty, null);
            Canvas.SetTop(NavIndicator, top);
            NavIndicator.Height = height;
            NavIndicator.Opacity = 1;
            _navBarTop = top;
            _navBarHeight = height;
            return;
        }

        var fromTop = _navBarHeight > 0 ? _navBarTop : top;
        var fromHeight = _navBarHeight > 0 ? _navBarHeight : height;
        _navBarTop = top;
        _navBarHeight = height;

        // 先把基础值放到终点，再以 Stop 填充方式从旧位置补间，结束后自然落回终点。
        Canvas.SetTop(NavIndicator, top);
        NavIndicator.Height = height;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var duration = new Duration(TimeSpan.FromMilliseconds(220));
        NavIndicator.BeginAnimation(Canvas.TopProperty,
            new DoubleAnimation(fromTop, top, duration) { EasingFunction = ease, FillBehavior = FillBehavior.Stop });
        NavIndicator.BeginAnimation(FrameworkElement.HeightProperty,
            new DoubleAnimation(fromHeight, height, duration) { EasingFunction = ease, FillBehavior = FillBehavior.Stop });
        if (NavIndicator.Opacity < 1) Anim.FadeIn(NavIndicator, 140);
    }

    // ── 仓库入口 ──────────────────────────────────────────

    private void OpenRepo_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { Title = Loc.T("Main_ChooseRepoTitle") };
        if (dlg.ShowDialog(this) != true) return;
        OpenPath(dlg.FolderName);
    }

    private void OpenPath(string path)
    {
        try
        {
            if (!GitService.IsRepository(path))
            {
                var r = MessageBox.Show(this, Loc.F("Main_NotRepoInit", path),
                    "GitDesk", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (r != MessageBoxResult.Yes) return;
                Git.Init(path);
            }
            else
            {
                Git.Open(path);
            }

            SetStatus(Loc.F("Main_Opened", Git.RepoPath));
            UpdateShell();
        }
        catch (Exception ex)
        {
            Ui.ShowError(ex);
        }
    }

    private void InitRepo_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { Title = Loc.T("Main_InitializeTitle") };
        if (dlg.ShowDialog(this) != true) return;

        try
        {
            Git.Init(dlg.FolderName);
            SetStatus(Loc.F("Main_Initialized", Git.RepoPath));
            UpdateShell();
        }
        catch (Exception ex)
        {
            Ui.ShowError(ex);
        }
    }

    private void CloneRepo_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new CloneWindow { Owner = this };
        if (dlg.ShowDialog() == true)
        {
            SetStatus(Loc.F("Main_Cloned", Git.RepoPath));
            UpdateShell();
        }
    }

    private void CloseRepo_Click(object sender, RoutedEventArgs e)
    {
        Git.Close();
        SetStatus(Loc.T("Main_Closed"));
        UpdateShell();
    }

    private void Refresh_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            UpdateShell();
            SetStatus(Loc.T("Main_Refreshed"));
        }
        catch (Exception ex)
        {
            Ui.ShowError(ex);
        }
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        var before = Loc.Current;
        new SettingsWindow { Owner = this }.ShowDialog();
        if (before != Loc.Current) UpdateShell();
        SetStatus(Loc.T("Main_SettingsSaved"));
    }

    private void ManageRepos_Click(object sender, RoutedEventArgs e)
    {
        new ReposWindow { Owner = this }.ShowDialog();
        RenderRecent();
    }

    private void RenderRecent()
    {
        RecentList.ItemsSource = null;
        var items = AppSettings.Current.RecentRepos
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => Directory.Exists(p) ? p : p + Loc.T("Main_RecentMissingSuffix"))
            .ToList();
        RecentList.ItemsSource = items.Count > 0
            ? items
            : new List<string> { Loc.T("Main_RecentEmpty") };
    }

    private void RecentList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (RecentList.SelectedItem is not string s) return;
        var path = s.Replace(Loc.T("Main_RecentMissingSuffix"), "");
        if (Directory.Exists(path)) OpenPath(path);
    }

    // ── 后台任务与状态条 ──────────────────────────────────

    /// <summary>把耗时操作丢到线程池，期间禁用界面并显示忙碌条。</summary>
    public async Task RunBackgroundAsync(string busyText, Func<string> work, Action? onComplete = null)
    {
        SetBusy(true, busyText);
        try
        {
            var msg = await Task.Run(work);
            SetStatus(msg);
            onComplete?.Invoke();
        }
        catch (Exception ex)
        {
            Ui.ShowError(ex);
        }
        finally
        {
            SetBusy(false);
            try { UpdateShell(); } catch { /* 仓库可能已被关闭 */ }
        }
    }

    public void SetBusy(bool busy, string text = "")
    {
        _busy = busy;
        RootGrid.IsEnabled = !busy;
        if (busy)
        {
            BusyBar.Visibility = Visibility.Visible;
            Anim.FadeIn(BusyBar, 140);
        }
        else
        {
            Anim.FadeOut(BusyBar, () => BusyBar.Visibility = Visibility.Collapsed);
        }
        BusyText.Text = busy ? text : "";
        if (busy) Anim.TextIn(BusyText);
        Cursor = busy ? Cursors.Wait : Cursors.Arrow;
    }

    public void SetStatus(string text)
    {
        StatusText.Text = text;
        Anim.TextIn(StatusText);
    }
}
