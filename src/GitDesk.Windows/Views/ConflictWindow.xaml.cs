using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using GitDesk.Windows.Services;

namespace GitDesk.Windows.Views;

/// <summary>冲突文件双栏预览：整文件选择“我的”或“对方”，并自动暂存标记已解决。</summary>
public partial class ConflictWindow : Window
{
    private bool _changed;

    public ConflictWindow()
    {
        InitializeComponent();
        LoadConflicts();
    }

    public bool Changed => _changed;

    private static GitService Git => GitService.Current;

    private static void SetText(RichTextBox box, string text)
    {
        box.Document.Blocks.Clear();
        box.Document.Blocks.Add(new Paragraph(new Run(text)) { Margin = new Thickness(0) });
        box.ScrollToHome();
    }

    private void LoadConflicts()
    {
        var keep = (ConflictList.SelectedItem as ConflictFile)?.Path;
        try
        {
            var list = Git.Conflicts();
            ConflictList.ItemsSource = list;
            EmptyHint.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            StatusText.Text = Loc.F("Conflict_Count", list.Count);
            if (keep is not null)
                ConflictList.SelectedItem = list.FirstOrDefault(c => c.Path == keep);
            if (ConflictList.SelectedItem is null && list.Count > 0) ConflictList.SelectedIndex = 0;
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void ConflictList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ConflictList.SelectedItem is not ConflictFile file)
        {
            SetText(OursBox, "");
            SetText(TheirsBox, "");
            UseOursButton.IsEnabled = false;
            UseTheirsButton.IsEnabled = false;
            OursState.Text = "";
            TheirsState.Text = "";
            return;
        }

        SetText(OursBox, file.HasOurs ? file.OursText : Loc.T("Conflict_SideMissing"));
        SetText(TheirsBox, file.HasTheirs ? file.TheirsText : Loc.T("Conflict_SideMissing"));
        OursState.Text = file.HasOurs ? "" : Loc.T("Conflict_SideAbsent");
        TheirsState.Text = file.HasTheirs ? "" : Loc.T("Conflict_SideAbsent");
        UseOursButton.IsEnabled = true;
        UseTheirsButton.IsEnabled = true;
        if (file.IsBinary) StatusText.Text = Loc.T("Conflict_BinaryHint");
    }

    private void UseOurs_Click(object sender, RoutedEventArgs e) => Resolve(true);

    private void UseTheirs_Click(object sender, RoutedEventArgs e) => Resolve(false);

    private void Resolve(bool useOurs)
    {
        if (ConflictList.SelectedItem is not ConflictFile file)
        {
            Ui.Info(Loc.T("Conflict_SelectFirst"));
            return;
        }

        try
        {
            var message = Git.ResolveConflictWholeFile(file.Path, useOurs);
            _changed = true;
            LoadConflicts();
            StatusText.Text = message;
        }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
