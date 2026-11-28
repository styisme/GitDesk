using System.IO;
using System.Text;
using System.Windows;
using GitDesk.Windows.Services;

namespace GitDesk.Windows;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // 先应用界面语言：后续的自测日志、安装向导、截图都使用同一套资源。
        var settings = AppSettings.Current;
        Loc.Apply(settings.Language);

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

        EnsureGitSetup();

        var window = new MainWindow();
        MainWindow = window;
        window.Show();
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
