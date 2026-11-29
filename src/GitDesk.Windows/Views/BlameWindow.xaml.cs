using System.Windows;
using GitDesk.Windows.Services;

namespace GitDesk.Windows.Views;

/// <summary>逐行作者视图：每行显示提交短 SHA、作者、日期和该行文本。</summary>
public partial class BlameWindow : Window
{
    public BlameWindow(string path)
    {
        InitializeComponent();
        Anim.WindowIn(this);
        FileText.Text = Loc.F("Blame_File", path);

        try
        {
            var lines = GitService.Current.Blame(path);
            LineList.ItemsSource = lines;
            EmptyHint.Visibility = lines.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        catch (Exception ex)
        {
            LineList.ItemsSource = null;
            EmptyHint.Visibility = Visibility.Visible;
            EmptyHint.Text = ex.Message;
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
