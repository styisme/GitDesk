using System.Windows;
using GitDesk.Windows.Services;

namespace GitDesk.Windows.Views;

/// <summary>标签管理：在指定提交上创建轻量/附注标签，并删除本地标签。</summary>
public partial class TagsWindow : Window
{
    private readonly string _targetSha;
    private readonly string _targetSummary;

    public TagsWindow(string targetSha, string targetSummary)
    {
        InitializeComponent();
        Anim.WindowIn(this);
        _targetSha = targetSha;
        _targetSummary = targetSummary;
        TargetText.Text = $"{Loc.T("Tag_Target")}: {Short(targetSha)}  {targetSummary}";
        Reload();
    }

    private static GitService Git => GitService.Current;

    private static string Short(string sha) => sha.Length > 8 ? sha[..8] : sha;

    private void Reload()
    {
        try
        {
            var list = Git.Tags();
            TagList.ItemsSource = list;
            ListHeader.Text = Loc.F("Tag_ListHeader", list.Count);
            EmptyHint.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void Create_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var name = NameBox.Text.Trim();
            Git.CreateTag(name, _targetSha, MessageBox.Text);
            NameBox.Text = "";
            MessageBox.Text = "";
            StatusText.Text = Loc.F("Tag_Created", name);
            Reload();
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void Push_Click(object sender, RoutedEventArgs e)
    {
        if (TagList.SelectedItem is not TagItem item)
        {
            Ui.Info(Loc.T("Tag_SelectFirst"));
            return;
        }

        try
        {
            StatusText.Text = Git.PushTag(item.Name);
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (TagList.SelectedItem is not TagItem item)
        {
            Ui.Info(Loc.T("Tag_SelectDelete"));
            return;
        }
        if (!Ui.Confirm(Loc.F("Tag_DeleteConfirm", item.Name))) return;

        try
        {
            Git.DeleteTag(item.Name);
            StatusText.Text = Loc.F("Tag_Deleted", item.Name);
            Reload();
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
