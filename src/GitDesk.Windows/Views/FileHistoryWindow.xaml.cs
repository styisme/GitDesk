using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GitDesk.Windows.Services;

namespace GitDesk.Windows.Views;

/// <summary>单文件历史：只列出修改过某个路径的提交。</summary>
public partial class FileHistoryWindow : Window
{
    private readonly string _path;
    private readonly Action<string>? _openCommit;

    public FileHistoryWindow(string path, Action<string>? openCommit = null)
    {
        InitializeComponent();
        _path = path;
        _openCommit = openCommit;
        SubtitleText.Text = Loc.F("Log_FileHistorySubtitle", path);
        LoadHistory();
    }

    private void LoadHistory()
    {
        try
        {
            var list = GitService.Current.LogForPath(_path);
            HistoryList.ItemsSource = list;
            EmptyHint.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            StatusText.Text = Loc.F("Log_Count", list.Count);
        }
        catch (Exception ex)
        {
            EmptyHint.Visibility = Visibility.Collapsed;
            Ui.ShowError(ex);
        }
    }

    private void HistoryList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        => OpenCommitButton.IsEnabled = HistoryList.SelectedItem is CommitItem;

    private void HistoryList_DoubleClick(object sender, MouseButtonEventArgs e) => OpenSelected();

    private void OpenCommit_Click(object sender, RoutedEventArgs e) => OpenSelected();

    private void OpenSelected()
    {
        if (HistoryList.SelectedItem is not CommitItem item) return;
        _openCommit?.Invoke(item.Sha);
        Close();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
