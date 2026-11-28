using System.Globalization;
using System.Windows;

namespace GitDesk.Windows.Services;

/// <summary>
/// 两套界面资源（zh-CN / en-US）切换。XAML 用 DynamicResource，代码用 T/F。
/// 配置值 "auto" 时跟随系统 UI 语言；也可以用 GITDESK_LANG 环境变量预览。
/// </summary>
public static class Loc
{
    public const string Auto = "auto";
    public const string Chinese = "zh-CN";
    public const string English = "en-US";

    public static string Current { get; private set; } = Chinese;

    /// <summary>进程启动时的系统语言。必须在 Apply 改动线程 culture 之前记下来，
    /// 否则用户之后选回“自动”时会拿到上次应用的界面语言而不是系统语言。</summary>
    private static readonly string SystemLanguage = DetectSystemLanguage();

    private static ResourceDictionary? _dictionary;

    private static string DetectSystemLanguage()
    {
        var system = CultureInfo.CurrentUICulture.Name.ToLowerInvariant();
        return system.StartsWith("zh") ? Chinese : English;
    }

    public static string Resolve(string? preference)
    {
        var forced = Environment.GetEnvironmentVariable("GITDESK_LANG");
        var value = string.IsNullOrWhiteSpace(forced) ? preference : forced;
        value = value?.Trim().ToLowerInvariant() ?? string.Empty;

        if (value.StartsWith("zh")) return Chinese;
        if (value.StartsWith("en")) return English;

        return SystemLanguage;
    }

    public static void Apply(string? preference)
    {
        var language = Resolve(preference);
        if (_dictionary is not null && language == Current) return;

        var dict = new ResourceDictionary
        {
            Source = new Uri($"/GitDesk.Windows;component/Localization/Strings.{language}.xaml", UriKind.Relative)
        };

        var merged = Application.Current.Resources.MergedDictionaries;
        if (_dictionary is not null) merged.Remove(_dictionary);
        merged.Insert(0, dict);
        _dictionary = dict;
        Current = language;

        var culture = new CultureInfo(language);
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }

    public static string T(string key) =>
        Application.Current?.TryFindResource(key) as string ?? key;

    public static string F(string key, params object?[] args) =>
        string.Format(CultureInfo.CurrentCulture, T(key), args);
}
