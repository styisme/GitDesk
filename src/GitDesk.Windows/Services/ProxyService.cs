using System.Diagnostics;
using System.Net;
using System.Net.Http;
using LibGit2Sharp;

namespace GitDesk.Windows.Services;

/// <summary>代理模式：跟随系统 / 不使用代理 / 手动指定。</summary>
public static class ProxyModes
{
    public const string System = "system";
    public const string None = "none";
    public const string Manual = "manual";

    public static string Normalize(string? value) =>
        value switch
        {
            None => None,
            Manual => Manual,
            _ => System
        };
}

/// <summary>一次网络操作使用的代理配置快照。</summary>
public sealed record ProxyConfig(string Mode, string Url, string Username, string Password)
{
    public static ProxyConfig FromSettings()
    {
        var s = AppSettings.Current;
        return new ProxyConfig(
            ProxyModes.Normalize(s.ProxyMode),
            s.ProxyUrl ?? "",
            s.ProxyUsername ?? "",
            s.ProxyPassword ?? "");
    }
}

/// <summary>
/// 统一给应用内的 HTTP 请求、LibGit2Sharp 和系统 Git 子进程接入代理。
/// 手动模式目前只接受 HTTP/HTTPS 代理；SSH 远程本身不经过 HTTP 代理。
/// </summary>
public static class ProxyService
{
    private static readonly Uri ProbeUrl = new("https://api.github.com/zen");

    /// <summary>从界面输入构造配置；手动模式会先校验地址。</summary>
    public static ProxyConfig Create(string? mode, string? url, string? username, string? password)
    {
        var normalizedMode = ProxyModes.Normalize(mode);
        var normalizedUrl = normalizedMode == ProxyModes.Manual
            ? NormalizeUrl(url)
            : (url ?? "").Trim();
        return new ProxyConfig(normalizedMode, normalizedUrl, (username ?? "").Trim(), password ?? "");
    }

    /// <summary>补全协议并校验代理地址，返回可直接使用的字符串。</summary>
    public static string NormalizeUrl(string? input)
    {
        var value = (input ?? "").Trim();
        if (value.Length == 0) throw new GitException(Loc.T("Proxy_UrlRequired"));
        if (!value.Contains("://", StringComparison.Ordinal)) value = "http://" + value;

        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || string.IsNullOrWhiteSpace(uri.Host))
            throw new GitException(Loc.F("Proxy_InvalidUrl", value));
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            throw new GitException(Loc.F("Proxy_UnsupportedScheme", uri.Scheme));

        return value;
    }

    /// <summary>创建带代理配置的 HttpClient；调用方负责 Dispose。</summary>
    public static HttpClient CreateHttpClient(TimeSpan timeout, ProxyConfig? config = null, bool allowRedirects = true)
    {
        config ??= ProxyConfig.FromSettings();
        var mode = ProxyModes.Normalize(config.Mode);
        var handler = new SocketsHttpHandler
        {
            ConnectTimeout = TimeSpan.FromSeconds(15),
            AutomaticDecompression = DecompressionMethods.All,
            UseProxy = mode != ProxyModes.None,
            AllowAutoRedirect = allowRedirects
        };

        if (mode == ProxyModes.Manual)
            handler.Proxy = BuildWebProxy(config);

        return new HttpClient(handler, disposeHandler: true) { Timeout = timeout };
    }

    /// <summary>LibGit2Sharp 的 fetch/pull/push/clone 代理参数。</summary>
    public static ProxyOptions GitOptions(ProxyConfig? config = null)
    {
        config ??= ProxyConfig.FromSettings();
        var mode = ProxyModes.Normalize(config.Mode);

        if (mode == ProxyModes.None)
            return new ProxyOptions { ProxyType = ProxyType.None };

        if (mode == ProxyModes.Manual)
        {
            var uri = new Uri(NormalizeUrl(config.Url));
            var manualOptions = new ProxyOptions
            {
                ProxyType = ProxyType.Specified,
                Url = TrimProxyUrl(WithoutUserInfo(uri))
            };
            var manualCredentials = ResolveCredentials(config, uri, includeConfig: true);
            if (manualCredentials != null)
            {
                manualOptions.CredentialsProvider = (_, _, _) => new UsernamePasswordCredentials
                {
                    Username = manualCredentials.UserName,
                    Password = manualCredentials.Password
                };
            }
            return manualOptions;
        }

        // 跟随系统：优先把 Windows/.NET 的系统代理显式交给 libgit2；
        // 拿不到固定代理地址时退回 libgit2 的 Auto（读取 Git 配置）。
        var systemProxy = ResolveSystemProxy();
        if (systemProxy == null)
            return new ProxyOptions { ProxyType = ProxyType.Auto };

        var options = new ProxyOptions
        {
            ProxyType = ProxyType.Specified,
            Url = TrimProxyUrl(WithoutUserInfo(systemProxy))
        };
        var credentials = ResolveCredentials(config, systemProxy, includeConfig: false);
        if (credentials != null)
        {
            options.CredentialsProvider = (_, _, _) => new UsernamePasswordCredentials
            {
                Username = credentials.UserName,
                Password = credentials.Password
            };
        }
        return options;
    }

    /// <summary>FetchOptions 的 ProxyOptions 是只读对象，需要把配置写进它的字段。</summary>
    public static void Apply(FetchOptions options, ProxyConfig? config = null)
    {
        var target = options.ProxyOptions;
        var source = GitOptions(config);
        target.ProxyType = source.ProxyType;
        target.Url = source.Url;
        target.CredentialsProvider = source.CredentialsProvider;
        target.CertificateCheck = source.CertificateCheck;
    }

    /// <summary>把代理写进子进程环境；GCM 也读取 HTTP(S)_PROXY。</summary>
    public static void ApplyEnvironment(ProcessStartInfo psi, ProxyConfig? config = null)
    {
        config ??= ProxyConfig.FromSettings();
        var mode = ProxyModes.Normalize(config.Mode);
        if (mode == ProxyModes.System) return;

        var names = new[]
        {
            "HTTP_PROXY", "HTTPS_PROXY", "ALL_PROXY", "GCM_HTTP_PROXY",
            "http_proxy", "https_proxy", "all_proxy", "gcm_http_proxy"
        };

        if (mode == ProxyModes.None)
        {
            foreach (var name in names) psi.Environment.Remove(name);
            return;
        }

        // 手动代理时清掉继承的 NO_PROXY，否则环境里可能把 github.com 排除在代理之外
        psi.Environment.Remove("NO_PROXY");
        psi.Environment.Remove("no_proxy");
        var proxyUrl = ProxyUrlWithCredentials(config, new Uri(NormalizeUrl(config.Url)));
        foreach (var name in names) psi.Environment[name] = proxyUrl;
    }

    /// <summary>给 git 命令前置 -c http.proxy，保证子进程也使用应用内代理。</summary>
    public static string[] PrependGitArgs(string[] args, ProxyConfig? config = null)
    {
        config ??= ProxyConfig.FromSettings();
        var mode = ProxyModes.Normalize(config.Mode);

        if (mode == ProxyModes.None)
            return new[] { "-c", "http.proxy=", "-c", "https.proxy=" }.Concat(args).ToArray();
        if (mode == ProxyModes.Manual)
        {
            var proxyUrl = ProxyUrlWithCredentials(config, new Uri(NormalizeUrl(config.Url)));
            return new[] { "-c", $"http.proxy={proxyUrl}", "-c", $"https.proxy={proxyUrl}" }
                .Concat(args)
                .ToArray();
        }
        return args;
    }

    /// <summary>用一次 GitHub API 请求验证当前代理是否可用。</summary>
    public static async Task TestAsync(ProxyConfig config)
    {
        using var client = CreateHttpClient(TimeSpan.FromSeconds(12), config);
        client.DefaultRequestHeaders.UserAgent.ParseAdd("GitDesk-Proxy-Test/1.0");
        using var response = await client.GetAsync(ProbeUrl);
        if (!response.IsSuccessStatusCode)
            throw new GitException(Loc.F("Proxy_TestFailed", (int)response.StatusCode, response.ReasonPhrase ?? ""));
    }

    private static IWebProxy BuildWebProxy(ProxyConfig config)
    {
        var uri = new Uri(NormalizeUrl(config.Url));
        var proxy = new WebProxy(WithoutUserInfo(uri));
        var credentials = ResolveCredentials(config, uri, includeConfig: true);
        if (credentials != null) proxy.Credentials = credentials;
        return proxy;
    }

    private static NetworkCredential? ResolveCredentials(ProxyConfig config, Uri uri, bool includeConfig)
    {
        var user = includeConfig ? config.Username : "";
        var password = includeConfig ? config.Password : "";

        if (string.IsNullOrEmpty(user) && !string.IsNullOrEmpty(uri.UserInfo))
        {
            var parts = uri.UserInfo.Split(':', 2);
            user = Uri.UnescapeDataString(parts[0]);
            password = parts.Length > 1 ? Uri.UnescapeDataString(parts[1]) : "";
        }

        return string.IsNullOrEmpty(user) ? null : new NetworkCredential(user, password);
    }

    private static Uri WithoutUserInfo(Uri uri)
    {
        var builder = new UriBuilder(uri) { UserName = "", Password = "" };
        return builder.Uri;
    }

    private static string TrimProxyUrl(Uri uri)
    {
        var value = uri.AbsoluteUri;
        // 代理通常没有路径；去掉 UriBuilder 自动补出的根斜杠，兼容只接受 host:port 的实现
        if (uri.AbsolutePath == "/" && string.IsNullOrEmpty(uri.Query)) value = value.TrimEnd('/');
        return value;
    }

    private static string ProxyUrlWithCredentials(ProxyConfig config, Uri uri)
    {
        var builder = new UriBuilder(WithoutUserInfo(uri));
        if (!string.IsNullOrEmpty(config.Username))
        {
            builder.UserName = config.Username;
            builder.Password = config.Password;
        }
        var value = builder.Uri.AbsoluteUri;
        return value.EndsWith("/", StringComparison.Ordinal) ? value[..^1] : value;
    }

    private static Uri? ResolveSystemProxy()
    {
        try
        {
            var proxy = HttpClient.DefaultProxy.GetProxy(ProbeUrl);
            if (proxy == null) return null;
            if (string.Equals(proxy.Scheme, ProbeUrl.Scheme, StringComparison.OrdinalIgnoreCase)
                && string.Equals(proxy.Host, ProbeUrl.Host, StringComparison.OrdinalIgnoreCase)
                && proxy.Port == ProbeUrl.Port)
                return null;
            return proxy;
        }
        catch
        {
            return null;
        }
    }
}
