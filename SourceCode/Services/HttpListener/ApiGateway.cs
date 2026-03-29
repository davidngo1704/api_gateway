using SourceCode.Services.Common;
using System.Collections.Concurrent;
using System.Text.Json;

namespace SourceCode.Services.HttpListener;

public class ApiGateway
{
    private static readonly HttpClient _httpClient = new HttpClient();
    private static GatewayConfig _config = new GatewayConfig();
    private static bool _loaded = false;
    private static readonly object _lock = new();

    private class RateLimitState
    {
        public int Count;
        public DateTime WindowStartUtc;
    }

    private static readonly ConcurrentDictionary<string, RateLimitState> _rateLimitStore = new ConcurrentDictionary<string, RateLimitState>();

    private static int _lbCounter = 0;

    public static void LoadConfig()
    {
       string path = Path.Combine(StaticData.FolderProject!, "Configs", "SystemConfig", "ApiGateway", "config.json");

        if (_loaded) return;

        lock (_lock)
        {
            if (_loaded) return;

            if (!File.Exists(path))
            {
                Console.WriteLine($"gateway config not found: {path}");
                _config = new GatewayConfig();
                _loaded = true;
                return;
            }

            var json = File.ReadAllText(path);

            _config = JsonSerializer.Deserialize<GatewayConfig>(json,
                new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                }
            ) ?? new GatewayConfig();

            _loaded = true;
        }
    }

    public static async Task<HttpResponse?> TryProxyAsync(
        string method,
        string path,
        Dictionary<string, string> headers,
        string bodyText,
        byte[] rawBodyBytes)
    {
        if (!_loaded) LoadConfig();

        method = method.ToUpperInvariant();

        var reRoute = FindMatchingRoute(method, path, out var routeParams);

        if (reRoute == null)
        {
            return null; // không match, cho code hiện tại xử lý
        }

        if (!CheckAuth(reRoute, headers, out var authErrorResponse))
        {
            return authErrorResponse;
        }

        if (!CheckRateLimit(reRoute, headers, out var rateLimitErrorResponse))
        {
            return rateLimitErrorResponse;
        }



        var downstreamUrl = BuildDownstreamUrl(reRoute, routeParams, path);

        //string pathLog = Path.Combine(StaticData.FolderProject!, "logs", "downstreamUrl.jsonl");

        //await FileHelper.WriteJsonObjectSafeAsync(pathLog, downstreamUrl);

        var requestMessage = new HttpRequestMessage(
            new HttpMethod(method),
            downstreamUrl
        );

        // body
        if (!method.Equals("GET", StringComparison.OrdinalIgnoreCase) &&
            !method.Equals("HEAD", StringComparison.OrdinalIgnoreCase))
        {
            if (rawBodyBytes != null && rawBodyBytes.Length > 0)
            {
                try
                {
                    requestMessage.Content = new ByteArrayContent(rawBodyBytes);

                    if (headers.TryGetValue("Content-Type", out var contentType))
                    {
                        var mediaType = contentType;
                        string? charset = null;
                        var parts = contentType.Split(';', 2, StringSplitOptions.TrimEntries);
                        if (parts.Length > 1)
                        {
                            mediaType = parts[0];
                            var charsetPart = parts[1];
                            if (charsetPart.StartsWith("charset=", StringComparison.OrdinalIgnoreCase))
                            {
                                charset = charsetPart.Substring("charset=".Length);
                            }
                        }
                        var mediaTypeHeader = new System.Net.Http.Headers.MediaTypeHeaderValue(mediaType);
                        if (charset != null)
                            mediaTypeHeader.CharSet = charset;
                        requestMessage.Content.Headers.ContentType = mediaTypeHeader;
                    }
                }
                catch (Exception ex)
                {

                }

            }
        }

        // headers
        if (reRoute.PassThroughHeaders)
        {
            foreach (var kv in headers)
            {
                // loại mấy header hop-by-hop
                if (kv.Key.Equals("Host", StringComparison.OrdinalIgnoreCase) ||
                    kv.Key.Equals("Content-Length", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (!requestMessage.Headers.TryAddWithoutValidation(kv.Key, kv.Value))
                {
                    if (requestMessage.Content != null)
                    {
                        requestMessage.Content.Headers.TryAddWithoutValidation(kv.Key, kv.Value);
                    }
                }
            }
        }

        var downstreamResponse = await _httpClient.SendAsync(requestMessage);

        var responseBytes = await downstreamResponse.Content.ReadAsByteArrayAsync();
        var responseString = await downstreamResponse.Content.ReadAsStringAsync();

        // Ở đây mình đơn giản wrap về kiểu HttpResponse của bạn
        // ok = status code 2xx
        var response = new HttpResponse
        {
            ok = downstreamResponse.IsSuccessStatusCode,
            data = TryParseJson(responseString) ?? responseString
        };

        return response;
    }

    private static ReRoute? FindMatchingRoute(
        string method,
        string path,
        out Dictionary<string, string> routeParams)
    {
        routeParams = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // bỏ query string
        var pathWithoutQuery = path.Split('?', 2)[0];

        foreach (var r in _config.ReRoutes)
        {
            if (r.UpstreamHttpMethod != null &&
                r.UpstreamHttpMethod.Count > 0 &&
                !r.UpstreamHttpMethod.Contains(method, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            if (MatchTemplate(r.UpstreamPathTemplate, pathWithoutQuery, out routeParams))
            {
                return r;
            }
        }

        return null;
    }

    private static bool MatchTemplate(
        string template,
        string path,
        out Dictionary<string, string> routeParams)
    {
        routeParams = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        template = template.Trim('/');
        path = path.Trim('/');

        var templateSegments = template.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var pathSegments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);

        // hỗ trợ wildcard * ở cuối template
        bool hasWildcard = templateSegments.Length > 0 && templateSegments[^1] == "*";
        int matchLength = hasWildcard ? templateSegments.Length - 1 : templateSegments.Length;

        if (!hasWildcard && templateSegments.Length != pathSegments.Length)
            return false;
        if (hasWildcard && pathSegments.Length < matchLength)
            return false;

        for (int i = 0; i < matchLength; i++)
        {
            var t = templateSegments[i];
            var p = pathSegments[i];

            if (t.StartsWith("{") && t.EndsWith("}"))
            {
                var key = t.Trim('{', '}');
                routeParams[key] = p;
            }
            else
            {
                if (!string.Equals(t, p, StringComparison.OrdinalIgnoreCase))
                    return false;
            }
        }

        // Nếu có wildcard thì lưu phần còn lại vào routeParams["*"], nếu cần
        if (hasWildcard)
        {
            var remaining = string.Join('/', pathSegments.Skip(matchLength));
            routeParams["*"] = remaining;
        }

        return true;
    }

    private static string BuildDownstreamUrl(
        ReRoute route,
        Dictionary<string, string> routeParams,
        string originalPath)
    {
        var scheme = route.DownstreamScheme ?? "http";

        var (host, port) = SelectDownstreamHost(route);

        // build path
        var downstreamPath = route.DownstreamPathTemplate;

        // Nếu downstreamPath là /* và có routeParams["*"], thì downstreamPath = "/" + routeParams["*"]
        if (downstreamPath == "/*" && routeParams.TryGetValue("*", out var starValue))
        {
            downstreamPath = "/" + starValue;
        }
        else
        {
            foreach (var kv in routeParams)
            {
                downstreamPath = downstreamPath.Replace("{" + kv.Key + "}", kv.Value);
            }
        }

        var queryIndex = originalPath.IndexOf('?');
        var query = queryIndex >= 0 ? originalPath.Substring(queryIndex) : "";

        if (!downstreamPath.StartsWith("/"))
            downstreamPath = "/" + downstreamPath;

        var url = $"{scheme}://{host}:{port}{downstreamPath}{query}";
        return url;
    }



    private static object? TryParseJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;

        try
        {
            return JsonSerializer.Deserialize<object>(json,
                new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
        }
        catch
        {
            return null;
        }
    }

    private static bool CheckAuth(
    ReRoute route,
    Dictionary<string, string> headers,
    out HttpResponse errorResponse)
    {
        errorResponse = null!;

        var auth = route.AuthenticationOptions;
        if (auth == null)
        {
            return true;
        }

        // ===== API KEY =====
        if (auth.RequireApiKey)
        {
            var headerName = string.IsNullOrWhiteSpace(auth.ApiKeyHeaderName)
                ? "X-Api-Key"
                : auth.ApiKeyHeaderName;

            if (!headers.TryGetValue(headerName, out var apiKey) ||
                string.IsNullOrWhiteSpace(apiKey) ||
                (auth.AllowedApiKeys != null &&
                 auth.AllowedApiKeys.Count > 0 &&
                 !auth.AllowedApiKeys.Contains(apiKey)))
            {
                errorResponse = new HttpResponse
                {
                    ok = false,
                    data = "unauthorized: invalid or missing API key"
                };
                return false;
            }
        }

        return true;
    }

    private static bool CheckRateLimit(
    ReRoute route,
    Dictionary<string, string> headers,
    out HttpResponse errorResponse)
    {
        errorResponse = null!;

        var rl = route.RateLimitOptions;
        if (rl == null || !rl.EnableRateLimiting)
        {
            return true;
        }

        var now = DateTime.UtcNow;
        var period = TimeSpan.FromSeconds(
            rl.PeriodSeconds > 0 ? rl.PeriodSeconds : 60);

        // Xác định client key
        string clientId = "global";

        if (!string.IsNullOrWhiteSpace(rl.ClientIdHeaderName) &&
            headers.TryGetValue(rl.ClientIdHeaderName, out var clientIdHeader) &&
            !string.IsNullOrWhiteSpace(clientIdHeader))
        {
            clientId = clientIdHeader;
        }
        else if (headers.TryGetValue("Authorization", out var authHeader) &&
                 !string.IsNullOrWhiteSpace(authHeader))
        {
            clientId = authHeader;
        }
        else if (headers.TryGetValue("X-Api-Key", out var apiKey) &&
                 !string.IsNullOrWhiteSpace(apiKey))
        {
            clientId = apiKey;
        }

        var key = $"{route.UpstreamPathTemplate}|{clientId}";

        var state = _rateLimitStore.GetOrAdd(key, _ => new RateLimitState
        {
            Count = 0,
            WindowStartUtc = now
        });

        lock (state)
        {
            // reset window
            if (now - state.WindowStartUtc >= period)
            {
                state.WindowStartUtc = now;
                state.Count = 0;
            }

            state.Count++;

            if (state.Count > (rl.Limit > 0 ? rl.Limit : 60))
            {
                errorResponse = new HttpResponse
                {
                    ok = false,
                    data = "too many requests: rate limit exceeded"
                };
                return false;
            }
        }

        return true;
    }

    private static (string host, int port) SelectDownstreamHost(ReRoute route)
    {
        if (route.DownstreamHostAndPorts != null &&
            route.DownstreamHostAndPorts.Count > 0)
        {
            var list = route.DownstreamHostAndPorts;
            var idx = Math.Abs(Interlocked.Increment(ref _lbCounter));
            var target = list[idx % list.Count];
            return (target.Host, target.Port);
        }

        // fallback về config cũ
        return (route.DownstreamHost, route.DownstreamPort);
    }


}
