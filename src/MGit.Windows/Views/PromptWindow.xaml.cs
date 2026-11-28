using System.Windows;
using MGit.Windows.Services;

namespace MGit.Windows.Views;

/// <summary>单行文本输入对话框（新建分支、添加远程等）。</summary>
public partial class PromptWindow : Window
{
    public PromptWindow(string title, string label, string initial = "")
    {
        InitializeComponent();
        Anim.WindowIn(this);
        Title = title;
        LabelText.Text = label;
        ValueBox.Text = initial;
        ValueBox.Focus();
        ValueBox.SelectAll();
    }

    public string Value => ValueBox.Text.Trim();

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(Value))
        {
            MessageBox.Show(this, "不能为空", "MGit for Windows", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
