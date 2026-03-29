namespace SourceCode.Services.HttpListener;

public class GatewayConfig
{
    public List<ReRoute> ReRoutes { get; set; } = new();
}

public class ReRoute
{
    // ========== Upstream ==========
    public string UpstreamPathTemplate { get; set; } = "";
    public List<string> UpstreamHttpMethod { get; set; } = new();

    // ========== Downstream cơ bản ==========
    public string DownstreamScheme { get; set; } = "http";

    // backward compatible
    public string DownstreamHost { get; set; } = "localhost";
    public int DownstreamPort { get; set; }

    // /user/{id}
    public string DownstreamPathTemplate { get; set; } = "";

    // copy header xuống service
    public bool PassThroughHeaders { get; set; } = true;

    // ========== Load balancing ==========
    // Nếu set thì ưu tiên cái này, bỏ qua DownstreamHost/DownstreamPort
    public List<DownstreamHostAndPort>? DownstreamHostAndPorts { get; set; }

    // ========== Auth ==========
    public AuthOptions? AuthenticationOptions { get; set; }

    // ========== Rate limit ==========
    public RateLimitOptions? RateLimitOptions { get; set; }

}
public class DownstreamHostAndPort
{
    public string Host { get; set; } = "localhost";
    public int Port { get; set; }
}

public class AuthOptions
{
    // API key
    public bool RequireApiKey { get; set; } = false;
    public string ApiKeyHeaderName { get; set; } = "X-Api-Key";
    public List<string> AllowedApiKeys { get; set; } = new();

    // Bearer token
    public bool RequireBearerToken { get; set; } = false;

    // Nếu list rỗng: chỉ cần có Bearer là chấp nhận.
    // Nếu có phần tử: phải match một trong các token này.
    public List<string> AllowedBearerTokens { get; set; } = new();
}

public class RateLimitOptions
{
    public bool EnableRateLimiting { get; set; } = false;

    // Ví dụ: 60 requests / 60 seconds
    public int Limit { get; set; } = 60;
    public int PeriodSeconds { get; set; } = 60;

    // Dựa trên header nào để phân biệt client
    // nếu null/không có -> fallback sang Authorization / X-Api-Key / "global"
    public string? ClientIdHeaderName { get; set; } = "X-Client-Id";
}

