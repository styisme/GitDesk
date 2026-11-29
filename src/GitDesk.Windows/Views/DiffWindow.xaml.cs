using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using GitDesk.Windows.Services;

namespace GitDesk.Windows.Views;

/// <summary>增强差异查看：统一/并排切换、忽略空白、图片双版本预览。</summary>
public partial class DiffWindow : Window
{
    private readonly Func<bool, string>? _loadText;
    private bool _sideBySide;
    private ScrollViewer? _leftScroll;
    private ScrollViewer? _rightScroll;
    private bool _syncing;

    public DiffWindow(string path, string subtitle, Func<bool, string>? loadText,
        byte[]? oldImage = null, byte[]? newImage = null)
    {
        InitializeComponent();
        Anim.WindowIn(this);
        _loadText = loadText;
        TitleText.Text = path;
        SubtitleText.Text = subtitle;

        if (GitDesk.Windows.Services.GitService.IsImagePath(path) && (oldImage is not null || newImage is not null))
        {
            ShowImages(oldImage, newImage);
            return;
        }

        if (loadText is null)
        {
            IgnoreWhitespaceBox.Visibility = Visibility.Collapsed;
            SideButton.Visibility = Visibility.Collapsed;
            DiffRenderer.Fill(UnifiedBox, "");
            return;
        }

        RenderText();
        Loaded += (_, _) =>
        {
            _leftScroll = FindScrollViewer(LeftBox);
            _rightScroll = FindScrollViewer(RightBox);
            if (_leftScroll is not null) _leftScroll.ScrollChanged += Left_ScrollChanged;
            if (_rightScroll is not null) _rightScroll.ScrollChanged += Right_ScrollChanged;
        };
    }

    private void RenderOptions_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded && UnifiedBox is null) return;
        RenderText();
    }

    private void RenderText()
    {
        if (_loadText is null) return;
        var text = _loadText(IgnoreWhitespaceBox.IsChecked == true);
        if (_sideBySide)
            DiffRenderer.FillSideBySide(LeftBox, RightBox, text);
        else
            DiffRenderer.Fill(UnifiedBox, text);
    }

    private void ToggleSide_Click(object sender, RoutedEventArgs e) => SwitchSide(!_sideBySide);

    /// <summary>离屏截图用：直接切到并排视图。</summary>
    public void SetSideBySide(bool value) => SwitchSide(value);

    private void SwitchSide(bool value)
    {
        if (_sideBySide == value || _loadText is null) return;
        _sideBySide = value;
        SideGrid.Visibility = _sideBySide ? Visibility.Visible : Visibility.Collapsed;
        UnifiedBox.Visibility = _sideBySide ? Visibility.Collapsed : Visibility.Visible;
        SideButton.Content = Loc.T(_sideBySide ? "Diff_ShowUnified" : "Diff_ShowSide");
        if (_sideBySide)
            DiffRenderer.FillSideBySide(LeftBox, RightBox, _loadText(IgnoreWhitespaceBox.IsChecked == true));
    }

    private void ShowImages(byte[]? oldImage, byte[]? newImage)
    {
        TextPanel.Visibility = Visibility.Collapsed;
        ImagePanel.Visibility = Visibility.Visible;
        SetImage(OldImage, OldImageEmpty, oldImage);
        SetImage(NewImage, NewImageEmpty, newImage);
    }

    private static void SetImage(Image target, TextBlock empty, byte[]? bytes)
    {
        if (bytes is null || bytes.Length == 0)
        {
            target.Source = null;
            target.Visibility = Visibility.Collapsed;
            empty.Visibility = Visibility.Visible;
            return;
        }

        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = new MemoryStream(bytes);
            image.EndInit();
            image.Freeze();
            target.Source = image;
            target.Visibility = Visibility.Visible;
            empty.Visibility = Visibility.Collapsed;
        }
        catch
        {
            target.Source = null;
            target.Visibility = Visibility.Collapsed;
            empty.Visibility = Visibility.Visible;
        }
    }

    private void Left_ScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (_syncing || _rightScroll is null) return;
        _syncing = true;
        _rightScroll.ScrollToVerticalOffset(e.VerticalOffset);
        _syncing = false;
    }

    private void Right_ScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (_syncing || _leftScroll is null) return;
        _syncing = true;
        _leftScroll.ScrollToVerticalOffset(e.VerticalOffset);
        _syncing = false;
    }

    private static ScrollViewer? FindScrollViewer(DependencyObject root)
    {
        if (root is ScrollViewer viewer) return viewer;
        for (var i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var found = FindScrollViewer(System.Windows.Media.VisualTreeHelper.GetChild(root, i));
            if (found is not null) return found;
        }
        return null;
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
