using System.Windows;
using GitDesk.Windows.Services;

namespace GitDesk.Windows.Views;

public enum CloseChoice
{
    Background,
    Exit
}

/// <summary>
/// 第一次点 X 时的选择框：留在后台还是退出，并可记住选择。
/// 点右上角 X 关闭对话框视为“暂不决定”，主窗口会取消这次关闭。
/// </summary>
public partial class CloseChoiceWindow : Window
{
    public CloseChoiceWindow()
    {
        InitializeComponent();
        Anim.WindowIn(this);
    }

    public CloseChoice Choice { get; private set; } = CloseChoice.Background;

    public bool Remember { get; private set; }

    private void Background_Click(object sender, RoutedEventArgs e)
    {
        Choice = CloseChoice.Background;
        Remember = RememberBox.IsChecked == true;
        DialogResult = true;
    }

    private void Exit_Click(object sender, RoutedEventArgs e)
    {
        Choice = CloseChoice.Exit;
        Remember = RememberBox.IsChecked == true;
        DialogResult = true;
    }
}
