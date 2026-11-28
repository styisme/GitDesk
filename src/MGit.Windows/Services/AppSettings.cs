using System.IO;
using System.Text.Json;

namespace MGit.Windows.Services;

/// <summary>
/// 应用配置（对应 MGit 的 Preferences：作者信息、凭据、最近打开的仓库）。
/// 保存在 %APPDATA%\MGit-Windows\settings.json。
/// </summary>
public sealed class AppSettings
{
    public string AuthorName { get; set; } = string.Empty;
    public string AuthorEmail { get; set; } = string.Empty;

    /// <summary>HTTPS 用户名（GitHub 用 token 时用户名可任意填写，例如 x-access-token）。</summary>
    public string Username { get; set; } = string.Empty;
    /// <summary>HTTPS 密码 / Personal Access Token。</summary>
    public string Password { get; set; } = string.Empty;

    public string SshPrivateKeyPath { get; set; } = string.Empty;
    public string SshPublicKeyPath { get; set; } = string.Empty;
    public string SshPassphrase { get; set; } = string.Empty;

    public List<string> RecentRepos { get; set; } = new();

    private static AppSettings? _current;
    private static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MGit-Windows");
    private static string FilePath => Path.Combine(Dir, "settings.json");

    public static AppSettings Current => _current ??= Load();

    private static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var json = File.ReadAllText(FilePath);
                return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            }
        }
        catch
        {
            // 配置损坏时退回默认值，不阻断启动
        }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
            // 忽略写入失败
        }
    }

    public void AddRecent(string path)
    {
        RecentRepos.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
        RecentRepos.Insert(0, path);
        if (RecentRepos.Count > 12) RecentRepos.RemoveRange(12, RecentRepos.Count - 12);
        Save();
    }

    /// <summary>提交签名；未配置时退回当前 Windows 用户。</summary>
    public (string Name, string Email) EffectiveSignature()
    {
        var name = string.IsNullOrWhiteSpace(AuthorName) ? Environment.UserName : AuthorName;
        var email = string.IsNullOrWhiteSpace(AuthorEmail) ? $"{Environment.UserName}@localhost" : AuthorEmail;
        return (name, email);
    }
}
