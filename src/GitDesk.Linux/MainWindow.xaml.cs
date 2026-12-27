using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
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
    private TrayIcon? _tray;
    private HwndSource? _hwndSource;
    private bool _allowClose;
    private bool _trayTipShown;

    /// <summary>从“仓库管理”打开的第二窗口：不接管托盘，关闭即退出本窗口。</summary>
    public bool SecondaryWindow { get; init; }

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

    /// <summary>App 创建托盘后交给主窗口；关闭、恢复和退出都从同一条链路走。</summary>
    public void AttachTray(TrayIcon tray)
    {
        _tray = tray;
        tray.ShowRequested += (_, _) => RestoreFromTray();
        tray.ExitRequested += (_, _) => ExitApplication();
    }

    /// <summary>
    /// 单实例恢复：第二个进程不直接启动新窗口，而是广播自定义消息。
    /// 已经在托盘里的实例收到消息后把窗口显示出来。
    /// </summary>
    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwndSource = (HwndSource?)PresentationSource.FromVisual(this);
        _hwndSource?.AddHook(WndProc);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == (int)NativeMethods.ShowWindowMessage)
        {
            Dispatcher.BeginInvoke(new Action(RestoreFromTray));
            handled = true;
        }
        else if (msg == TrayIcon.MessageId)
        {
            _tray?.HandleMessage(lParam);
            handled = true;
        }
        return IntPtr.Zero;
    }

    protected override void OnClosed(EventArgs e)
    {
        _hwndSource?.RemoveHook(WndProc);
        base.OnClosed(e);
    }

    /// <summary>从托盘恢复窗口。隐藏时不要改 ShowInTaskbar，否则 WPF 会重建 HWND。</summary>
    public void RestoreFromTray()
    {
        if (_allowClose) return;
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        SetStatus(Loc.T("Tray_Restored"));
    }

    private void HideToTray()
    {
        if (_allowClose) return;
        // Hide() 本身会移除任务栏按钮；改 ShowInTaskbar 会让 WPF 重建主窗口句柄，
        // 托盘回调和单实例广播都挂在原句柄上，重建后就失效了。
        Hide();
        if (!_trayTipShown)
        {
            _trayTipShown = true;
            _tray?.ShowBackgroundTip();
        }
    }

    /// <summary>托盘菜单“退出”与系统注销/关机共用，跳过询问直接结束进程。</summary>
    public void ExitApplication()
    {
        _allowClose = true;
        Application.Current.Shutdown();
    }

    /// <summary>系统注销/关机时不要弹“后台还是退出”，直接放行。</summary>
    public void PrepareForSystemShutdown() => _allowClose = true;

    /// <summary>截图/自测关闭窗口时不要触发询问。</summary>
    public void CloseSilently()
    {
        _allowClose = true;
        Close();
    }

    /// <summary>
    /// 点 X 的行为：ask 弹一次选择框；background 隐藏到托盘；exit 直接退出。
    /// 选择框右上角被关掉时取消本次关闭，避免误退出。
    /// </summary>
    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (e.Cancel || _allowClose) return;

        // 第二窗口没有托盘，关闭就是关闭，避免隐藏后无法找回
        if (SecondaryWindow)
        {
            _allowClose = true;
            return;
        }

        var settings = AppSettings.Current;
        var mode = CloseModes.Normalize(settings.CloseBehavior);

        if (mode == CloseModes.Exit)
        {
            _allowClose = true;
            return;
        }

        if (mode == CloseModes.Background)
        {
            // 托盘创建失败时不能把窗口藏起来，否则用户再也叫不回来
            if (_tray is null)
            {
                _allowClose = true;
                return;
            }
            e.Cancel = true;
            HideToTray();
            return;
        }

        var dialog = new CloseChoiceWindow { Owner = this };
        if (dialog.ShowDialog() != true)
        {
            e.Cancel = true;
            return;
        }

        if (dialog.Remember)
        {
            settings.CloseBehavior = dialog.Choice == CloseChoice.Background
                ? CloseModes.Background
                : CloseModes.Exit;
            settings.Save();
        }

        if (dialog.Choice == CloseChoice.Exit)
        {
            _allowClose = true;
            return;
        }

        if (_tray is null)
        {
            _allowClose = true;
            return;
        }

        e.Cancel = true;
        HideToTray();
    }

    /// <summary>供离屏渲染/脚本调用：直接打开并刷新。</summary>
    public void OpenRepository(string path)
    {
        Git.Open(path);
        SetStatus(Loc.F("Main_Opened", Git.RepoPath));
        UpdateShell();

        if (AppSettings.Current.AutoFetchOnOpen && Git.DefaultRemoteName() is { } remote)
        {
            _ = RunBackgroundAsync(Loc.F("Main_AutoFetching", remote),
                () => { Git.Fetch(remote); return Loc.F("Main_AutoFetchDone", remote); });
        }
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

    private void CreateGitHubRepo_Click(object sender, RoutedEventArgs e) => OpenCreateGitHubRepo();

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

    private void CloneUser_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new CloneUserWindow { Owner = this };
        var accepted = dlg.ShowDialog();
        if (accepted == true || dlg.ClonedAny)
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
        if (before != Loc.Current)
        {
            _tray?.RefreshLanguage();
            UpdateShell();
        }
        SetStatus(Loc.T("Main_SettingsSaved"));
    }

    private void ManageRepos_Click(object sender, RoutedEventArgs e)
    {
        new ReposWindow { Owner = this }.ShowDialog();
        RenderRecent();
    }

    private void OpenGitHubTools()
    {
        if (!GitService.Current.IsOpen || string.IsNullOrEmpty(GitService.Current.RepoPath))
        {
            Ui.Info(Loc.T("GitHub_OpenRepoFirst"));
            return;
        }
        new GitHubWindow(GitService.Current.RepoPath!) { Owner = this }.ShowDialog();
    }

    private void OpenCreateGitHubRepo()
    {
        new CreateGitHubRepoWindow { Owner = this }.ShowDialog();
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

    // ── 命令面板与快捷键 ────────────────────────────────

    private sealed record PaletteAction(string Title, string Hint, string Key, Action Run);
    private readonly List<PaletteAction> _paletteActions = new();

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
        if (ctrl && e.Key is Key.K)
        {
            TogglePalette();
            e.Handled = true;
            return;
        }
        if (ctrl && e.Key is Key.O)
        {
            OpenRepo_Click(this, new RoutedEventArgs());
            e.Handled = true;
            return;
        }
        if (ctrl && e.Key is Key.R)
        {
            Refresh_Click(this, new RoutedEventArgs());
            e.Handled = true;
            return;
        }
        if (e.Key is Key.F5)
        {
            Refresh_Click(this, new RoutedEventArgs());
            e.Handled = true;
            return;
        }
        if ((Keyboard.Modifiers & ModifierKeys.Alt) != 0 && e.Key is >= Key.D1 and <= Key.D4)
        {
            var pages = new[] { "status", "log", "branch", "remote" };
            SelectPage(pages[(int)e.Key - (int)Key.D1]);
            e.Handled = true;
            return;
        }
        if (e.Key is Key.Escape && PaletteLayer.Visibility == Visibility.Visible)
        {
            ClosePalette();
            e.Handled = true;
        }
    }

    private void TogglePalette()
    {
        if (PaletteLayer.Visibility == Visibility.Visible) ClosePalette();
        else OpenPalette();
    }

    /// <summary>供离屏截图打开命令面板。</summary>
    public void ShowCommandPalette() => OpenPalette();

    private void OpenPalette()
    {
        BuildPaletteActions();
        PaletteBox.Text = "";
        PaletteList.ItemsSource = _paletteActions;
        PaletteEmpty.Visibility = Visibility.Collapsed;
        if (_paletteActions.Count > 0) PaletteList.SelectedIndex = 0;
        PaletteLayer.Visibility = Visibility.Visible;
        PaletteBox.Focus();
    }

    private void ClosePalette()
    {
        PaletteLayer.Visibility = Visibility.Collapsed;
        PaletteBox.Text = "";
        PaletteList.ItemsSource = null;
    }

    private void BuildPaletteActions()
    {
        _paletteActions.Clear();
        void Add(string titleKey, string hintKey, string key, Action run) =>
            _paletteActions.Add(new PaletteAction(Loc.T(titleKey), Loc.T(hintKey), key, run));

        Add("Common_Open", "Palette_OpenRepo", "Ctrl+O", () => OpenRepo_Click(this, new RoutedEventArgs()));
        Add("Common_Clone", "Palette_CloneRepo", "", () => CloneRepo_Click(this, new RoutedEventArgs()));
        Add("CloneUser_Entry", "Palette_CloneUser", "", () => CloneUser_Click(this, new RoutedEventArgs()));
        Add("Main_NewRepo", "Palette_NewRepo", "", () => InitRepo_Click(this, new RoutedEventArgs()));
        Add("Main_ManageRepos", "Palette_ManageRepos", "", () => ManageRepos_Click(this, new RoutedEventArgs()));
        Add("Common_Refresh", "Palette_Refresh", "Ctrl+R", () => Refresh_Click(this, new RoutedEventArgs()));
        Add("Common_Settings", "Palette_Settings", "", () => Settings_Click(this, new RoutedEventArgs()));
        Add("GitHub_Title", "Palette_GitHub", "", OpenGitHubTools);
        Add("GitHub_NewRepo", "Palette_GitHubNewRepo", "", OpenCreateGitHubRepo);
        Add("Main_CloseRepo", "Palette_CloseRepo", "", () => CloseRepo_Click(this, new RoutedEventArgs()));

        Add("Nav_Changes", "Palette_GoChanges", "Alt+1", () => SelectPage("status"));
        Add("Nav_History", "Palette_GoHistory", "Alt+2", () => SelectPage("log"));
        Add("Nav_Branches", "Palette_GoBranches", "Alt+3", () => SelectPage("branch"));
        Add("Nav_Remotes", "Palette_GoRemotes", "Alt+4", () => SelectPage("remote"));

        Add("Settings_ThemeDark", "Palette_ThemeDark", "", () => SetTheme(Themes.Dark));
        Add("Settings_ThemeLight", "Palette_ThemeLight", "", () => SetTheme(Themes.Light));
        Add("Update_Check", "Palette_CheckUpdate", "", () => _ = CheckUpdatesAsync());
    }

    private async Task CheckUpdatesAsync()
    {
        SetBusy(true, Loc.T("Update_Checking"));
        try
        {
            var info = await UpdateService.CheckAsync();
            if (info is null || !info.IsNewer)
            {
                Ui.Info(Loc.F("Update_UpToDate", UpdateService.CurrentVersion));
                return;
            }

            if (!Ui.Confirm(Loc.F("Update_Available", info.Version, UpdateService.CurrentVersion))) return;

            if (string.IsNullOrWhiteSpace(info.SetupUrl))
            {
                if (Ui.Confirm(Loc.T("Update_OpenPage")))
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(info.PageUrl)
                        { UseShellExecute = true });
                return;
            }

            SetBusy(true, Loc.F("Update_Downloading", info.Version));
            var path = await UpdateService.DownloadAsync(info);
            if (!Ui.Confirm(Loc.F("Update_ReadyToInstall", path))) return;

            UpdateService.LaunchInstaller(path);
            CloseSilently();
            Application.Current.Shutdown();
        }
        catch (Exception ex) { Ui.ShowError(ex); }
        finally { SetBusy(false); }
    }

    private void SetTheme(string theme)
    {
        AppSettings.Current.Theme = theme;
        AppSettings.Current.Save();
        ThemeManager.Apply(theme);
        SetStatus(Loc.F("Palette_ThemeApplied",
            Loc.T(theme == Themes.Dark ? "Settings_ThemeDark" : "Settings_ThemeLight")));
    }

    private void RunPaletteItem(PaletteAction? action)
    {
        if (action is null) return;
        ClosePalette();
        action.Run();
    }

    private void PaletteBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        var query = PaletteBox.Text.Trim();
        var filtered = string.IsNullOrEmpty(query)
            ? _paletteActions
            : _paletteActions.Where(a =>
                a.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                a.Hint.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
        PaletteList.ItemsSource = filtered;
        PaletteEmpty.Visibility = filtered.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (filtered.Count > 0) PaletteList.SelectedIndex = 0;
    }

    private void PaletteBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            RunPaletteItem(PaletteList.SelectedItem as PaletteAction
                           ?? (PaletteList.Items.Count > 0 ? PaletteList.Items[0] as PaletteAction : null));
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            ClosePalette();
            e.Handled = true;
        }
        else if (e.Key == Key.Down && PaletteList.Items.Count > 0)
        {
            PaletteList.SelectedIndex = Math.Min(PaletteList.SelectedIndex + 1, PaletteList.Items.Count - 1);
            e.Handled = true;
        }
        else if (e.Key == Key.Up && PaletteList.Items.Count > 0)
        {
            PaletteList.SelectedIndex = Math.Max(PaletteList.SelectedIndex - 1, 0);
            e.Handled = true;
        }
    }

    private void PaletteList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        => RunPaletteItem(PaletteList.SelectedItem as PaletteAction);

    private void PaletteBackdrop_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, PaletteLayer)) ClosePalette();
    }
}
