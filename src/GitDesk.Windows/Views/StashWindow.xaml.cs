using System.Windows;
using GitDesk.Windows.Services;

namespace GitDesk.Windows.Views;

/// <summary>储藏对话框：创建、应用、弹出和删除 stash。</summary>
public partial class StashWindow : Window
{
    public StashWindow()
    {
        InitializeComponent();
        Anim.WindowIn(this);
        Reload();
    }

    private static GitService Git => GitService.Current;

    private void Reload()
    {
        try
        {
            var list = Git.Stashes();
            StashList.ItemsSource = list;
            ListHeader.Text = Loc.F("Stash_ListHeader", list.Count);
            EmptyHint.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            // 没有改动时禁用“储藏当前改动”，避免用户点了才看到错误
            var status = Git.Status();
            var dirty = status.Staged.Count + status.Unstaged.Count > 0;
            CreateButton.IsEnabled = dirty;
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private StashItem? Selected =>
        StashList.SelectedItem as StashItem;

    private void Create_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var message = MessageBox.Text.Trim();
            Git.Stash(message, IncludeUntracked.IsChecked == true);
            MessageBox.Text = "";
            StatusText.Text = Loc.T("Stash_Created");
            Reload();
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void Apply_Click(object sender, RoutedEventArgs e) => ApplySelected(drop: false);

    private void Pop_Click(object sender, RoutedEventArgs e) => ApplySelected(drop: true);

    private void ApplySelected(bool drop)
    {
        if (Selected is not StashItem item)
        {
            Ui.Info(Loc.T("Stash_Select"));
            return;
        }

        try
        {
            Git.ApplyStash(item.Index, drop);
            StatusText.Text = Loc.T(drop ? "Stash_Popped" : "Stash_Applied");
            Reload();
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void Drop_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not StashItem item)
        {
            Ui.Info(Loc.T("Stash_Select"));
            return;
        }
        if (!Ui.Confirm(Loc.F("Stash_DropConfirm", item.Label))) return;

        try
        {
            Git.DropStash(item.Index);
            StatusText.Text = Loc.T("Stash_Deleted");
            Reload();
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
