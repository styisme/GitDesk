using System.Windows;
using System.Windows.Controls;
using GitDesk.Windows.Services;

namespace GitDesk.Windows.Views;

/// <summary>reflog：查看 HEAD 的移动历史，可软重置到任意一条记录。</summary>
public partial class ReflogWindow : Window
{
    public ReflogWindow()
    {
        InitializeComponent();
        Anim.WindowIn(this);
        ReflogList.SelectionChanged += (_, _) => ResetButton.IsEnabled = ReflogList.SelectedItem is ReflogItem;
        Reload();
    }

    private void Reload()
    {
        var items = GitService.Current.Reflog();
        ReflogList.ItemsSource = items;
        EmptyHint.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        if (ReflogList.SelectedItem is not ReflogItem item) return;
        if (!Ui.Confirm(Loc.F("Reflog_ResetConfirm", item.ShortSha, item.Message))) return;

        try
        {
            StatusText.Text = GitService.Current.ResetSoft(item.Sha);
            Reload();
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
