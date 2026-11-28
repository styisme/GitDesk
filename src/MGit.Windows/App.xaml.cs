using System.IO;
using System.Text;
using System.Windows;
using MGit.Windows.Services;

namespace MGit.Windows;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // 命令行自测：MGit.Windows.exe --selftest <只读仓库路径> <输出文件>
        // 用最小仓库把服务层跑一遍，避免 GUI 手动点。
        if (e.Args.Length >= 1 && e.Args[0] == "--selftest")
        {
            var repo = e.Args.Length >= 2 ? e.Args[1] : string.Empty;
            var outFile = e.Args.Length >= 3
                ? e.Args[2]
                : Path.Combine(Path.GetTempPath(), "mgit-selftest.txt");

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

        var window = new MainWindow();
        MainWindow = window;
        window.Show();
    }
}
