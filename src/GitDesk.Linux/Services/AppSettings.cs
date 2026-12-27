using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace GitDesk.Windows.Services;

/// <summary>
/// 应用配置：提交身份、HTTPS 凭据、SSH 密钥与仓库列表。
/// 保存在 %APPDATA%\GitDesk\settings.json。
/// </summary>
public sealed class AppSettings
{
    public string AuthorName { get; set; } = string.Empty;
    public string AuthorEmail { get; set; } = string.Empty;

    /// <summary>HTTPS 用户名（GitHub 用 token 时用户名可任意填写，例如 x-access-token）。</summary>
    public string Username { get; set; } = string.Empty;
    /// <summary>HTTPS 密码 / Personal Access Token。</summary>
    public string Password { get; set; } = string.Empty;
    /// <summary>
    /// DPAPI 加密后的 Password。写入磁盘时只保存这个字段，Password 本身在 JSON 里留空；
    /// 旧版配置里的明文 Password 仍能读入，并在下次保存时自动迁移。
    /// </summary>
    public string PasswordProtected { get; set; } = string.Empty;

    /// <summary>界面语言：auto / zh-CN / en-US。空值等同 auto。</summary>
    public string Language { get; set; } = "auto";

    /// <summary>Pull 策略：merge / rebase / ff-only；旧配置默认 merge。</summary>
    public string PullStrategy { get; set; } = PullStrategies.Merge;

    /// <summary>界面主题：light / dark / system；旧配置默认 light（保持 0.4.0 外观）。</summary>
    public string Theme { get; set; } = "light";

    /// <summary>
    /// 点击窗口右上角 X 时的行为：ask（每次询问）、background（隐藏到托盘继续运行）、exit（直接退出）。
    /// 旧版配置没有这个字段，默认按首次询问处理。
    /// </summary>
    public string CloseBehavior { get; set; } = CloseModes.Ask;

    /// <summary>打开仓库后是否自动 fetch 一次（默认关闭，避免无网络时启动卡顿）。</summary>
    public bool AutoFetchOnOpen { get; set; }

    /// <summary>代理模式：system / none / manual；旧配置默认跟随系统。</summary>
    public string ProxyMode { get; set; } = ProxyModes.System;
    /// <summary>手动代理地址，例如 http://127.0.0.1:7890。</summary>
    public string ProxyUrl { get; set; } = string.Empty;
    public string ProxyUsername { get; set; } = string.Empty;
    public string ProxyPassword { get; set; } = string.Empty;
    public string ProxyPasswordProtected { get; set; } = string.Empty;

    public string SshPrivateKeyPath { get; set; } = string.Empty;
    public string SshPublicKeyPath { get; set; } = string.Empty;
    public string SshPassphrase { get; set; } = string.Empty;
    public string SshPassphraseProtected { get; set; } = string.Empty;

    public List<string> RecentRepos { get; set; } = new();

    /// <summary>仓库管理页维护的仓库集合（可批量更新/删除），与“最近打开”分开保存。</summary>
    public List<string> ManagedRepos { get; set; } = new();

    /// <summary>是否已经询问过“要不要安装 Git”，避免每次启动都弹窗。</summary>
    public bool GitSetupAsked { get; set; }
    /// <summary>用户选择了暂不安装；只用于界面提示，实际能力仍以运行时探测为准。</summary>
    public bool GitInstallDeclined { get; set; }

    private static AppSettings? _current;
    private static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GitDesk");
    private static string FilePath => Path.Combine(Dir, "settings.json");

    public static AppSettings Current => _current ??= Load();

    private static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var json = File.ReadAllText(FilePath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
                loaded.Password = Unprotect(loaded.PasswordProtected, loaded.Password);
                loaded.SshPassphrase = Unprotect(loaded.SshPassphraseProtected, loaded.SshPassphrase);
                loaded.ProxyPassword = Unprotect(loaded.ProxyPasswordProtected, loaded.ProxyPassword);
                loaded.PruneRecents();
                return loaded;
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

            // 序列化期间临时清空明文，磁盘上只留 DPAPI 密文；
            // 序列化后把内存里的明文放回去，界面和后续提交还能继续用。
            var password = Password;
            var passphrase = SshPassphrase;
            var proxyPassword = ProxyPassword;
            PasswordProtected = Protect(password);
            SshPassphraseProtected = Protect(passphrase);
            ProxyPasswordProtected = Protect(proxyPassword);
            // 加密成功才清空明文；DPAPI 不可用时保留明文，避免凭据直接丢失
            Password = PasswordProtected.Length > 0 ? "" : password;
            SshPassphrase = SshPassphraseProtected.Length > 0 ? "" : passphrase;
            ProxyPassword = ProxyPasswordProtected.Length > 0 ? "" : proxyPassword;
            try
            {
                var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(FilePath, json);
                // 非 Windows 没有 DPAPI，退化成明文（Base64）后必须收紧文件权限
                if (!OperatingSystem.IsWindows())
                {
                    try { File.SetUnixFileMode(FilePath, UnixFileMode.UserRead | UnixFileMode.UserWrite); } catch { }
                }
            }
            finally
            {
                Password = password;
                SshPassphrase = passphrase;
                ProxyPassword = proxyPassword;
            }
        }
        catch
        {
            // 忽略写入失败
        }
    }

    private static string Protect(string value)
    {
        if (string.IsNullOrEmpty(value)) return "";

        // 非 Windows 没有 DPAPI：用带标记的 Base64 保存，配置文件本身按 600 权限落盘
        if (!OperatingSystem.IsWindows())
            return "plain:" + Convert.ToBase64String(Encoding.UTF8.GetBytes(value));

        try
        {
            var bytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null, DataProtectionScope.CurrentUser);
            return Convert.ToBase64String(bytes);
        }
        catch
        {
            // DPAPI 不可用时宁可退回明文，也不要让用户保存失败后丢掉凭据
            return "";
        }
    }

    private static string Unprotect(string protectedValue, string fallback)
    {
        if (string.IsNullOrEmpty(protectedValue)) return fallback;

        if (protectedValue.StartsWith("plain:", StringComparison.Ordinal))
        {
            try { return Encoding.UTF8.GetString(Convert.FromBase64String(protectedValue[6..])); }
            catch { return fallback; }
        }

        try
        {
            var bytes = ProtectedData.Unprotect(Convert.FromBase64String(protectedValue), null,
                DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(bytes);
        }
        catch
        {
            return fallback;
        }
    }

    /// <summary>最近打开的仓库不允许出现自测临时目录或已删除的路径。</summary>
    public static bool IsIgnorablePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return true;

        var temp = Path.TrimEndingDirectorySeparator(Path.GetTempPath());
        if (path.StartsWith(temp, StringComparison.OrdinalIgnoreCase)) return true;
        if (path.Contains("gitdesk-selftest-", StringComparison.OrdinalIgnoreCase)) return true;
        return !Directory.Exists(path);
    }

    private void PruneRecents()
    {
        var removed = RecentRepos.RemoveAll(IsIgnorablePath);
        if (removed > 0) Save();
    }

    /// <summary>仓库管理：加入一个仓库路径（去重、跳过无效路径）。</summary>
    public bool AddManaged(string path)
    {
        if (IsIgnorablePath(path)) return false;
        if (ManagedRepos.Any(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase))) return false;
        ManagedRepos.Add(path);
        Save();
        return true;
    }

    /// <summary>仓库管理：移出列表（不动磁盘文件）。</summary>
    public void RemoveManaged(string path)
    {
        ManagedRepos.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
        RecentRepos.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
        Save();
    }

    /// <summary>仓库管理页第一次打开时，用“最近打开”补齐列表。</summary>
    public void EnsureManagedFromRecent()
    {
        var added = false;
        foreach (var p in RecentRepos.ToList())
            if (AddManagedNoSave(p)) added = true;
        if (added) Save();
    }

    private bool AddManagedNoSave(string path)
    {
        if (IsIgnorablePath(path)) return false;
        if (ManagedRepos.Any(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase))) return false;
        ManagedRepos.Add(path);
        return true;
    }

    public void AddRecent(string path)
    {
        if (IsIgnorablePath(path)) return;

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

/// <summary>关闭窗口的三种行为。存成字符串，方便旧配置缺省与手工编辑。</summary>
public static class CloseModes
{
    public const string Ask = "ask";
    public const string Background = "background";
    public const string Exit = "exit";

    public static string Normalize(string? value) =>
        value switch
        {
            Background => Background,
            Exit => Exit,
            _ => Ask
        };
}

/// <summary>Pull 时如何处理分叉历史。</summary>
public static class PullStrategies
{
    public const string Merge = "merge";
    public const string Rebase = "rebase";
    public const string FastForwardOnly = "ff-only";

    public static string Normalize(string? value) =>
        value switch
        {
            Rebase => Rebase,
            FastForwardOnly => FastForwardOnly,
            _ => Merge
        };
}
