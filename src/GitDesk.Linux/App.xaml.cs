using System.IO;
using System.Text;
using System.Windows;
using GitDesk.Windows.Services;

namespace GitDesk.Windows;

public partial class App : Application
{
    private Mutex? _instanceMutex;
    private TrayIcon? _tray;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // 先应用界面语言：后续的自测日志、安装向导、截图都使用同一套资源。
        var settings = AppSettings.Current;
        Loc.Apply(settings.Language);
        ThemeManager.Apply(settings.Theme);
        ScrollAssist.Register();

        // 命令行自测：GitDesk.Windows.exe --selftest <只读仓库路径> <输出文件>
        // 用最小仓库把服务层跑一遍，避免 GUI 手动点。
        if (e.Args.Length >= 1 && e.Args[0] == "--selftest")
        {
            var repo = e.Args.Length >= 2 ? e.Args[1] : string.Empty;
            var outFile = e.Args.Length >= 3
                ? e.Args[2]
                : Path.Combine(Path.GetTempPath(), "gitdesk-selftest.txt");

            var log = new StringBuilder();
            try
            {
                SelfTest.Run(repo, log);
                log.AppendLine("RESULT: PASS");
            }
            catch (Exception ex)
            {
                log.AppendLine("RESULT: FAIL");
                log.AppendLine(ex.ToString());
            }

            File.WriteAllText(outFile, log.ToString(), Encoding.UTF8);
            Shutdown();
            return;
        }

        if (e.Args.Length >= 2 && e.Args[0] == "--snapshot")
        {
            Services.SnapshotMode.Run(e.Args[1], e.Args.Length >= 3 ? e.Args[2] : null);
            return;
        }

        // 正常启动才做单实例：自测/截图模式允许和应用本体并行运行。
        if (!TryAcquireSingleInstance()) return;

        // 注销/关机时直接放行关闭，不要在系统退出流程里弹“后台还是退出”。
        SessionEnding += (_, _) => (MainWindow as MainWindow)?.PrepareForSystemShutdown();

        EnsureGitSetup();

        // 资源管理器右键入口会把文件夹路径作为第一个参数传入
        var startupRepo = e.Args.Length >= 1 && !e.Args[0].StartsWith("-") && Directory.Exists(e.Args[0])
            ? e.Args[0]
            : null;

        var window = new MainWindow();
        MainWindow = window;
        if (startupRepo is not null)
        {
            try { window.OpenRepository(startupRepo); }
            catch (Exception ex) { Views.Ui.ShowError(ex); }
        }
        window.Show();

        // 托盘消息挂在主窗口句柄上，因此必须等 Show() 创建 HWND 后再注册。
        try
        {
            var tray = new TrayIcon(window);
            window.AttachTray(tray);
            _tray = tray;
        }
        catch
        {
            // 个别安全软件会拦截托盘注册；此时关闭窗口只能退出，不能让窗口消失后无法找回
            _tray = null;
        }
    }

    /// <summary>
    /// 后台常驻后用户可能再次点开始菜单。第二个进程只广播消息，让已有实例显示窗口，
    /// 避免出现两个托盘图标、两套设置缓存。
    /// </summary>
    private bool TryAcquireSingleInstance()
    {
        try
        {
            _instanceMutex = new Mutex(true, @"Local\GitDesk.SingleInstance.{154A3E54-7AB9-4886-9E2C-44342F4D831C}", out var created);
            if (created) return true;

            NativeMethods.RequestExistingInstanceShow();
            _instanceMutex.Dispose();
            _instanceMutex = null;
            Shutdown();
            return false;
        }
        catch
        {
            // 命名对象被系统策略禁用时宁可允许多开，也不要因此启动失败
            return true;
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        _tray = null;
        _instanceMutex?.Dispose();
        _instanceMutex = null;
        base.OnExit(e);
    }

    /// <summary>首次启动检查系统 Git：缺失时询问是否自动安装，用户拒绝后隐藏依赖 Git 的入口。</summary>
    private static void EnsureGitSetup()
    {
        var settings = AppSettings.Current;
        var info = GitEnvironment.RefreshAndPatchPath();

        if (info.Available)
        {
            // 之前拒绝过、后来自己装了 Git：把状态改回来，入口自动恢复。
            if (!settings.GitSetupAsked || settings.GitInstallDeclined)
            {
                settings.GitSetupAsked = true;
                settings.GitInstallDeclined = false;
                settings.Save();
                GitEnvironment.RefreshAndPatchPath();
            }
            return;
        }

        if (settings.GitSetupAsked) return;

        var dlg = new Views.GitSetupWindow(true);
        dlg.ShowDialog();

        settings.GitSetupAsked = true;
        settings.GitInstallDeclined = !GitEnvironment.RefreshAndPatchPath().Available;
        settings.Save();
    }
}
