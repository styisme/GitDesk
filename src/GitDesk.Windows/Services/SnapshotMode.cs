using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GitDesk.Windows.Services;

/// <summary>
/// 离屏渲染模式：把主窗口各个页面渲染成 PNG，用于在没有屏幕授权时也能核验界面效果。
/// 用法：GitDesk.Windows.exe --snapshot &lt;输出目录&gt; [仓库路径]
/// </summary>
public static class SnapshotMode
{
    public static async void Run(string outDir, string? repo)
    {
        try
        {
            Directory.CreateDirectory(outDir);
            // 离屏渲染时关闭入场/切页动画：窗口不在屏幕上，动画时钟可能停在起始帧。
            Anim.Suppress = true;
            var liveGithub = Environment.GetEnvironmentVariable("GITDESK_SNAPSHOT_GITHUB") == "1";
            var window = new MainWindow
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -4000,
                Top = -4000,
                ShowInTaskbar = false
            };
            window.Show();
            await Task.Delay(600);

            Capture(window.RootGrid, Path.Combine(outDir, "01-welcome.png"));

            if (!string.IsNullOrWhiteSpace(repo) && Directory.Exists(repo))
            {
                window.OpenRepository(repo);
                await Task.Delay(400);

                foreach (var (tag, file) in new[]
                         {
                             ("status", "02-status.png"),
                             ("log", "03-log.png"),
                             ("branch", "04-branch.png"),
                             ("remote", "05-remote.png")
                         })
                {
                    window.SelectPage(tag);
                    await Task.Delay(350);
                    Capture(window.RootGrid, Path.Combine(outDir, file));
                }
            }

            // 设置窗口（含 GitHub 登录入口）
            var settings = new Views.SettingsWindow
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -4000,
                Top = -4000,
                ShowInTaskbar = false,
                SizeToContent = SizeToContent.Manual,
                Width = 640,
                Height = 900,
                // 离线截图不受屏幕工作区限制，放开高度以便完整记录设置页内容。
                MaxHeight = 1000
            };
            settings.Show();
            await Task.Delay(250);
            Capture(settings, Path.Combine(outDir, "06-settings.png"));

            // 手动代理展开态：验证地址、认证与测试按钮的布局
            settings.ProxyModeBox.SelectedItem = settings.ProxyModeBox.Items.OfType<ComboBoxItem>()
                .FirstOrDefault(i => string.Equals(i.Tag as string, ProxyModes.Manual, StringComparison.Ordinal));
            settings.ProxyUrlBox.Text = "http://127.0.0.1:7890";
            await Task.Delay(250);
            // 渲染 ScrollViewer 的完整内容，避免代理设置下半部分被视口裁掉
            Capture((FrameworkElement)settings.SettingsScroll.Content, Path.Combine(outDir, "06b-settings-proxy.png"));
            settings.Close();

            // GitHub 协作窗口：默认不联网，验证卡片布局与空列表状态；设置环境变量后可联调真实数据
            if (GitService.Current.IsOpen)
            {
                var github = new Views.GitHubWindow(GitService.Current.RepoPath ?? "", false)
                {
                    WindowStartupLocation = WindowStartupLocation.Manual,
                    Left = -4000,
                    Top = -4000,
                    ShowInTaskbar = false,
                    Width = 700,
                    Height = 980,
                    MaxHeight = 1000
                };
                github.Show();
                if (liveGithub)
                    await github.LoadDataAsync();
                else
                    await Task.Delay(250);
                Capture((FrameworkElement)github.MainScroll.Content, Path.Combine(outDir, "20-github.png"));
                github.Close();

                if (liveGithub)
                {
                    var snapRemote = GitService.Current.Remotes()
                        .FirstOrDefault(r => string.Equals(r.Name, GitService.Current.DefaultRemoteName(),
                            StringComparison.Ordinal));
                    var snapRef = GitHubRepoRef.TryParseRemote(snapRemote?.Url);
                    if (snapRef is not null)
                    {
                        var snapService = new GitHubService(snapRef);
                        var snapRepo = await snapService.GetRepoAsync();
                        var manage = new Views.GitHubManageWindow(snapService, snapRepo)
                        {
                            WindowStartupLocation = WindowStartupLocation.Manual, Left = -4000, Top = -4000,
                            ShowInTaskbar = false, Width = 700, Height = 980, MaxHeight = 1000
                        };
                        manage.Show();
                        await Task.Delay(3000);
                        Capture(manage, Path.Combine(outDir, "22-github-settings.png"));
                        manage.Close();

                        var pulls = new Views.GitHubPullsWindow(snapService)
                        {
                            WindowStartupLocation = WindowStartupLocation.Manual, Left = -4000, Top = -4000,
                            ShowInTaskbar = false, Width = 740, Height = 980, MaxHeight = 1000
                        };
                        pulls.Show();
                        await Task.Delay(3000);
                        Capture(pulls, Path.Combine(outDir, "23-github-pulls.png"));
                        pulls.Close();

                        var releases = new Views.GitHubReleasesWindow(snapService)
                        {
                            WindowStartupLocation = WindowStartupLocation.Manual, Left = -4000, Top = -4000,
                            ShowInTaskbar = false, Width = 740, Height = 980, MaxHeight = 1000
                        };
                        releases.Show();
                        await Task.Delay(3000);
                        Capture(releases, Path.Combine(outDir, "24-github-releases.png"));
                        releases.Close();

                        var actionsWindow = new Views.GitHubActionsWindow(snapService, snapRepo.DefaultBranch)
                        {
                            WindowStartupLocation = WindowStartupLocation.Manual, Left = -4000, Top = -4000,
                            ShowInTaskbar = false, Width = 720, Height = 920, MaxHeight = 1000
                        };
                        actionsWindow.Show();
                        await Task.Delay(3000);
                        Capture(actionsWindow, Path.Combine(outDir, "25-github-actions.png"));
                        actionsWindow.Close();

                        var issues = new Views.GitHubIssuesWindow(snapService)
                        {
                            WindowStartupLocation = WindowStartupLocation.Manual, Left = -4000, Top = -4000,
                            ShowInTaskbar = false, Width = 740, Height = 980, MaxHeight = 1000
                        };
                        issues.Show();
                        await Task.Delay(3000);
                        Capture(issues, Path.Combine(outDir, "26-github-issues.png"));
                        issues.Close();

                        var account = new Views.GitHubAccountWindow(snapService)
                        {
                            WindowStartupLocation = WindowStartupLocation.Manual, Left = -4000, Top = -4000,
                            ShowInTaskbar = false, Width = 740, Height = 920, MaxHeight = 1000
                        };
                        account.Show();
                        await Task.Delay(3000);
                        Capture(account, Path.Combine(outDir, "27-github-account.png"));
                        account.Close();
                    }
                }
            }

            // 新建 GitHub 仓库窗口：默认离线展示布局，设置 GITDESK_SNAPSHOT_GITHUB=1 时读取真实账号
            var createGithub = new Views.CreateGitHubRepoWindow(liveGithub)
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -4000,
                Top = -4000,
                ShowInTaskbar = false,
                Width = 600,
                Height = 700,
                MaxHeight = 1000
            };
            createGithub.Show();
            await Task.Delay(liveGithub ? 700 : 250);
            Capture((FrameworkElement)createGithub.MainScroll.Content, Path.Combine(outDir, "21-create-github.png"));
            createGithub.Close();

            // 关闭询问框（第一次点 X 时出现）
            var closeChoice = new Views.CloseChoiceWindow
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -4000,
                Top = -4000,
                ShowInTaskbar = false
            };
            closeChoice.Show();
            await Task.Delay(250);
            Capture(closeChoice, Path.Combine(outDir, "09-close-choice.png"));
            closeChoice.Close();

            // 仓库管理页
            var repos = new Views.ReposWindow
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -4000,
                Top = -4000,
                ShowInTaskbar = false
            };
            repos.Show();
            await Task.Delay(400);
            Capture(repos, Path.Combine(outDir, "07-repos.png"));
            repos.Close();

            var cloneUser = new Views.CloneUserWindow
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -4000,
                Top = -4000,
                ShowInTaskbar = false
            };
            cloneUser.Show();
            await Task.Delay(250);
            Capture(cloneUser, Path.Combine(outDir, "19-clone-user.png"));
            cloneUser.Close();

            // 储藏与标签对话框：验证新窗口的 XAML 资源和数据绑定能正常加载
            if (GitService.Current.IsOpen)
            {
                var stash = new Views.StashWindow
                {
                    WindowStartupLocation = WindowStartupLocation.Manual,
                    Left = -4000,
                    Top = -4000,
                    ShowInTaskbar = false
                };
                stash.Show();
                await Task.Delay(300);
                Capture(stash, Path.Combine(outDir, "10-stash.png"));
                stash.Close();

                var commits = GitService.Current.Log(1);
                if (commits.Count > 0)
                {
                    var tags = new Views.TagsWindow(commits[0].Sha, commits[0].Summary)
                    {
                        WindowStartupLocation = WindowStartupLocation.Manual,
                        Left = -4000,
                        Top = -4000,
                        ShowInTaskbar = false
                    };
                    tags.Show();
                    await Task.Delay(300);
                    Capture(tags, Path.Combine(outDir, "11-tags.png"));
                    tags.Close();
                }

                var unstaged = GitService.Current.Status().Unstaged.FirstOrDefault();
                if (unstaged is not null)
                {
                    var hunks = new Views.HunkWindow(unstaged.Path)
                    {
                        WindowStartupLocation = WindowStartupLocation.Manual,
                        Left = -4000,
                        Top = -4000,
                        ShowInTaskbar = false
                    };
                    hunks.Show();
                    await Task.Delay(300);
                    Capture(hunks, Path.Combine(outDir, "12-hunks.png"));
                    hunks.Close();
                }

                var diffFile = GitService.Current.Status().Unstaged
                    .FirstOrDefault(f => !f.Untracked && !GitService.IsImagePath(f.Path));
                if (diffFile is not null)
                {
                    var diffWindow = new Views.DiffWindow(diffFile.Path, Loc.T("Status_WorkSuffix"),
                        ignore => GitService.Current.DiffForPath(diffFile.Path, false, false, ignore))
                    {
                        WindowStartupLocation = WindowStartupLocation.Manual,
                        Left = -4000,
                        Top = -4000,
                        ShowInTaskbar = false
                    };
                    diffWindow.Show();
                    await Task.Delay(300);
                    diffWindow.SetSideBySide(true);
                    await Task.Delay(250);
                    Capture(diffWindow, Path.Combine(outDir, "16-diff-side.png"));
                    diffWindow.Close();
                }

                if (GitService.Current.ConflictPaths().Count > 0)
                {
                    var conflictWindow = new Views.ConflictWindow
                    {
                        WindowStartupLocation = WindowStartupLocation.Manual,
                        Left = -4000,
                        Top = -4000,
                        ShowInTaskbar = false
                    };
                    conflictWindow.Show();
                    await Task.Delay(300);
                    Capture(conflictWindow, Path.Combine(outDir, "17-conflict.png"));
                    conflictWindow.Close();
                }

                var recent = GitService.Current.Log(1);
                if (recent.Count > 0)
                {
                    var detail = GitService.Current.Detail(recent[0].Sha);
                    var historyFile = detail.Files.FirstOrDefault();
                    if (historyFile is not null)
                    {
                        var history = new Views.FileHistoryWindow(historyFile.Path)
                        {
                            WindowStartupLocation = WindowStartupLocation.Manual,
                            Left = -4000,
                            Top = -4000,
                            ShowInTaskbar = false
                        };
                        history.Show();
                        await Task.Delay(300);
                        Capture(history, Path.Combine(outDir, "18-file-history.png"));
                        history.Close();
                    }
                }

                var reflog = new Views.ReflogWindow
                {
                    WindowStartupLocation = WindowStartupLocation.Manual,
                    Left = -4000,
                    Top = -4000,
                    ShowInTaskbar = false
                };
                reflog.Show();
                await Task.Delay(250);
                Capture(reflog, Path.Combine(outDir, "13-reflog.png"));
                reflog.Close();

                var blamePath = GitService.Current.Status().Staged.FirstOrDefault()?.Path
                                ?? unstaged?.Path;
                if (blamePath is not null)
                {
                    var blame = new Views.BlameWindow(blamePath)
                    {
                        WindowStartupLocation = WindowStartupLocation.Manual,
                        Left = -4000,
                        Top = -4000,
                        ShowInTaskbar = false
                    };
                    blame.Show();
                    await Task.Delay(250);
                    Capture(blame, Path.Combine(outDir, "14-blame.png"));
                    blame.Close();
                }
            }

            // 没有 Git 时的安装引导（用 GITDESK_NO_GIT=1 预览/截图）
            if (!GitEnvironment.IsAvailable)
            {
                var setup = new Views.GitSetupWindow(true)
                {
                    WindowStartupLocation = WindowStartupLocation.Manual,
                    Left = -4000,
                    Top = -4000,
                    ShowInTaskbar = false
                };
                setup.Show();
                await Task.Delay(400);
                Capture(setup, Path.Combine(outDir, "08-git-setup.png"));
                setup.Close();
            }

            // 命令面板
            if (GitService.Current.IsOpen)
            {
                window.ShowCommandPalette();
                await Task.Delay(250);
                Capture(window.RootGrid, Path.Combine(outDir, "15-palette.png"));
            }

            File.WriteAllText(Path.Combine(outDir, "snapshot.log"),
                $"ok {DateTime.Now:yyyy-MM-dd HH:mm:ss} repo={repo}");
            // 截图模式不能走正常关闭（第一次关闭会弹“后台还是退出”），显式跳过询问
            window.CloseSilently();
        }
        catch (Exception ex)
        {
            try
            {
                Directory.CreateDirectory(outDir);
                File.WriteAllText(Path.Combine(outDir, "snapshot-error.log"), ex.ToString());
            }
            catch { /* 忽略 */ }
        }
        finally
        {
            Application.Current.Shutdown();
        }
    }

    private static void Capture(FrameworkElement element, string path)
    {
        element.UpdateLayout();
        var width = (int)Math.Ceiling(element.ActualWidth);
        var height = (int)Math.Ceiling(element.ActualHeight);
        if (width <= 0 || height <= 0) throw new InvalidOperationException("窗口尚未完成布局");

        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(element);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }
}
