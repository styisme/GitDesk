using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using GitDesk.Windows.Services;
using Microsoft.Win32;

namespace GitDesk.Windows.Views;

/// <summary>Release 与 Tag 管理：编辑、发布草稿、删除、附件上传/删除、下载次数。</summary>
public partial class GitHubReleasesWindow : Window
{
    private readonly GitHubService _service;
    private List<GitHubReleaseInfo> _releases = new();
    private GitHubReleaseDetail? _detail;
    private GitHubReleaseAssetInfo? _selectedAsset;
    private bool _loading;

    public GitHubReleasesWindow(GitHubService service)
    {
        InitializeComponent();
        Anim.WindowIn(this);
        _service = service;
        Loaded += Window_Loaded;
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        Loaded -= Window_Loaded;
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        if (_loading) return;
        _loading = true;
        try
        {
            StatusText.Text = Loc.T("GitHub_Loading");
            _releases = await _service.GetReleasesAsync();
            ReleaseList.ItemsSource = null;
            ReleaseList.ItemsSource = _releases;
            TagList.ItemsSource = null;
            TagList.ItemsSource = await _service.GetTagsAsync();
            _detail = null;
            _selectedAsset = null;
            FillDetail(null);
            StatusText.Text = Loc.F("GitHub_ReleasesLoaded", _releases.Count);
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            Ui.ShowError(ex);
        }
        finally
        {
            _loading = false;
        }
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await LoadAsync();

    private async void Release_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ReleaseList.SelectedItem is not GitHubReleaseInfo info)
        {
            _detail = null;
            FillDetail(null);
            return;
        }
        try
        {
            _detail = await _service.GetReleaseDetailAsync(info.Id);
            FillDetail(_detail);
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            Ui.ShowError(ex);
        }
    }

    private void FillDetail(GitHubReleaseDetail? detail)
    {
        _selectedAsset = null;
        AssetList.SelectedItem = null;
        if (detail is null)
        {
            DetailMetaText.Text = "";
            NameBox.Clear();
            BodyBox.Clear();
            DraftCheck.IsChecked = false;
            PreCheck.IsChecked = false;
            AssetList.ItemsSource = null;
            SetReleaseButtons(false);
            return;
        }

        DetailMetaText.Text = $"#{detail.Id} · {detail.Tag}"
                              + (detail.Draft ? " · draft" : "")
                              + (detail.Prerelease ? " · prerelease" : "");
        NameBox.Text = detail.Name;
        BodyBox.Text = detail.Body;
        DraftCheck.IsChecked = detail.Draft;
        PreCheck.IsChecked = detail.Prerelease;
        AssetList.ItemsSource = null;
        AssetList.ItemsSource = detail.Assets;
        SetReleaseButtons(true);
    }

    private void SetReleaseButtons(bool enabled)
    {
        SaveButton.IsEnabled = enabled;
        OpenButton.IsEnabled = enabled;
        DeleteButton.IsEnabled = enabled;
        UploadButton.IsEnabled = enabled;
        PublishButton.IsEnabled = enabled && _detail?.Draft == true;
        DeleteAssetButton.IsEnabled = false;
        OpenAssetButton.IsEnabled = false;
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (_detail is null) return;
        try
        {
            StatusText.Text = Loc.T("GitHub_Saving");
            _detail = await _service.UpdateReleaseAsync(_detail.Id, NameBox.Text.Trim(), BodyBox.Text,
                DraftCheck.IsChecked == true, PreCheck.IsChecked == true);
            FillDetail(_detail);
            StatusText.Text = Loc.T("GitHub_ReleaseSaved");
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            Ui.ShowError(ex);
        }
    }

    private async void Publish_Click(object sender, RoutedEventArgs e)
    {
        if (_detail is null) return;
        try
        {
            _detail = await _service.UpdateReleaseAsync(_detail.Id, NameBox.Text.Trim(), BodyBox.Text,
                false, PreCheck.IsChecked == true);
            FillDetail(_detail);
            StatusText.Text = Loc.T("GitHub_DraftPublished");
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            Ui.ShowError(ex);
        }
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (_detail is null) return;
        if (!Ui.Confirm(Loc.F("GitHub_DeleteReleaseConfirm", _detail.Tag))) return;
        try
        {
            await _service.DeleteReleaseAsync(_detail.Id);
            StatusText.Text = Loc.F("GitHub_ReleaseDeleted", _detail.Tag);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            Ui.ShowError(ex);
        }
    }

    private async void Upload_Click(object sender, RoutedEventArgs e)
    {
        if (_detail is null) return;
        var dlg = new OpenFileDialog { Title = Loc.T("GitHub_UploadAsset"), CheckFileExists = true };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            StatusText.Text = Loc.F("GitHub_UploadingAsset", Path.GetFileName(dlg.FileName));
            await _service.UploadReleaseAssetAsync(_detail.Id, dlg.FileName, Path.GetFileName(dlg.FileName));
            _detail = await _service.GetReleaseDetailAsync(_detail.Id);
            FillDetail(_detail);
            StatusText.Text = Loc.F("GitHub_AssetUploaded", Path.GetFileName(dlg.FileName));
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            Ui.ShowError(ex);
        }
    }

    private void Asset_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _selectedAsset = AssetList.SelectedItem as GitHubReleaseAssetInfo;
        DeleteAssetButton.IsEnabled = _selectedAsset is not null;
        OpenAssetButton.IsEnabled = _selectedAsset?.BrowserUrl.Length > 0;
    }

    private async void DeleteAsset_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedAsset is null || _detail is null) return;
        if (!Ui.Confirm(Loc.F("GitHub_DeleteAssetConfirm", _selectedAsset.Name))) return;
        try
        {
            await _service.DeleteReleaseAssetAsync(_selectedAsset.Id);
            _detail = await _service.GetReleaseDetailAsync(_detail.Id);
            FillDetail(_detail);
            StatusText.Text = Loc.F("GitHub_AssetDeleted", _selectedAsset.Name);
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            Ui.ShowError(ex);
        }
    }

    private void OpenAsset_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedAsset is null) return;
        OpenUrl(_selectedAsset.BrowserUrl);
    }

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        if (_detail is null) return;
        OpenUrl(_detail.HtmlUrl);
    }

    private async void DeleteTag_Click(object sender, RoutedEventArgs e)
    {
        if (TagList.SelectedItem is not GitHubTagRefInfo tag) return;
        if (!Ui.Confirm(Loc.F("GitHub_DeleteTagConfirm", tag.Name))) return;
        try
        {
            await _service.DeleteTagAsync(tag.Name);
            TagList.ItemsSource = null;
            TagList.ItemsSource = await _service.GetTagsAsync();
            StatusText.Text = Loc.F("GitHub_TagDeleted", tag.Name);
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            Ui.ShowError(ex);
        }
    }

    private static void OpenUrl(string url)
    {
        if (url.Length == 0) return;
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception ex) { Ui.ShowError(ex); }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
