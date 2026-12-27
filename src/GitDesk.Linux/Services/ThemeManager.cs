using System.Windows;
using Microsoft.Win32;

namespace GitDesk.Windows.Services;

/// <summary>主题名：light / dark / high-contrast / system。</summary>
public static class Themes
{
    public const string Light = "light";
    public const string Dark = "dark";
    public const string HighContrast = "high-contrast";
    public const string System = "system";

    public static string Normalize(string? value) => value switch
    {
        Dark => Dark,
        HighContrast => HighContrast,
        System => System,
        _ => Light
    };
}

/// <summary>
/// 运行时切换主题：Theme.xaml 提供样式，这里按选择叠加颜色覆盖字典。
/// 颜色键全部改用 DynamicResource，叠加字典后无需重建窗口。
/// </summary>
public static class ThemeManager
{
    private static readonly Uri DarkUri = new("Themes/Theme.Dark.xaml", UriKind.Relative);
    private static readonly Uri HighContrastUri = new("Themes/Theme.HighContrast.xaml", UriKind.Relative);

    /// <summary>把 system 解析成 dark 或 light；系统高对比优先。</summary>
    public static string Resolve(string? theme)
    {
        var normalized = Themes.Normalize(theme);
        if (normalized != Themes.System) return normalized;

        if (SystemParameters.HighContrast) return Themes.HighContrast;

        if (!OperatingSystem.IsWindows()) return Themes.Light;

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key?.GetValue("AppsUseLightTheme") is int light && light == 0)
                return Themes.Dark;
        }
        catch
        {
            // 读不到系统主题时按浅色处理，不影响启动
        }
        return Themes.Light;
    }

    public static void Apply(string? theme)
    {
        var app = Application.Current;
        if (app is null) return;

        var dicts = app.Resources.MergedDictionaries;
        for (var i = dicts.Count - 1; i >= 0; i--)
        {
            var source = dicts[i].Source?.OriginalString ?? "";
            if (source.Contains("Theme.Dark.xaml", StringComparison.OrdinalIgnoreCase) ||
                source.Contains("Theme.HighContrast.xaml", StringComparison.OrdinalIgnoreCase))
                dicts.RemoveAt(i);
        }

        var resolved = Resolve(theme);
        if (resolved == Themes.Dark)
            dicts.Add(new ResourceDictionary { Source = DarkUri });
        else if (resolved == Themes.HighContrast)
            dicts.Add(new ResourceDictionary { Source = HighContrastUri });
    }
}
