using System.Windows;

namespace MGit.Windows.Views;

/// <summary>统一的消息提示，业务异常只显示消息本身，其余显示完整信息。</summary>
public static class Ui
{
    public static void ShowError(Exception ex)
    {
        var text = ex is Services.GitException ? ex.Message : ex.Message;
        MessageBox.Show(text, "MGit for Windows", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    public static void Info(string text) =>
        MessageBox.Show(text, "MGit for Windows", MessageBoxButton.OK, MessageBoxImage.Information);

    public static bool Confirm(string text) =>
        MessageBox.Show(text, "MGit for Windows", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
}
