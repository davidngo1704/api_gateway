using System.Text.Json.Serialization;
using System.Text.Json;
using SourceCode.Services.Common;

namespace SourceCode.Services.HttpListener;

public class MasterSlaveConfig
{
    [JsonPropertyName("MasterSlaveConfig")]
    public MasterSlaveSettings? Config { get; set; }
}

public class MasterSlaveSettings
{
    [JsonPropertyName("CurrentRole")]
    public string? CurrentRole { get; set; }

    [JsonPropertyName("Master")]
    public HostInfo? Master { get; set; }

    [JsonPropertyName("Slave")]
    public List<HostInfo>? Slaves { get; set; }
}

public class HostInfo
{
    [JsonPropertyName("Host")]
    public string? Host { get; set; }

    [JsonPropertyName("Port")]
    public int Port { get; set; }
}

public static class MasterSlaveConfigLoader
{
    private static MasterSlaveSettings? _config = null;
    private static bool _loaded = false;
    private static readonly object _lock = new object();

    public static MasterSlaveSettings? GetConfig()
    {
        if (!_loaded)
        {
            Load();
        }
        return _config;
    }

    public static bool IsMaster()
    {
        var config = GetConfig();
        return config?.CurrentRole?.Equals("Master", StringComparison.OrdinalIgnoreCase) ?? false;
    }

    public static List<string> GetSlaveUrls()
    {
        var urls = new List<string>();
        var config = GetConfig();
        
        if (config?.Slaves != null && config.Slaves.Count > 0)
        {
            foreach (var slave in config.Slaves)
            {
                if (!string.IsNullOrWhiteSpace(slave.Host) && slave.Port > 0)
                {
                    urls.Add($"http://{slave.Host}:{slave.Port}");
                }
            }
        }

        return urls;
    }

    private static void Load()
    {
        lock (_lock)
        {
            if (_loaded) return;

            try
            {
                string path = Path.Combine(StaticData.FolderProject!, "Configs", "SystemConfig", "MasterSlaveConfig.json");

                if (!File.Exists(path))
                {
                    Console.WriteLine($"MasterSlaveConfig not found: {path}");
                    _config = new MasterSlaveSettings { CurrentRole = "Master", Slaves = new List<HostInfo>() };
                    _loaded = true;
                    return;
                }

                var json = File.ReadAllText(path);
                var root = JsonSerializer.Deserialize<MasterSlaveConfig>(json,
                    new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    });

                _config = root?.Config ?? new MasterSlaveSettings { CurrentRole = "Master", Slaves = new List<HostInfo>() };
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error loading MasterSlaveConfig: {ex.Message}");
                _config = new MasterSlaveSettings { CurrentRole = "Master", Slaves = new List<HostInfo>() };
            }
            finally
            {
                _loaded = true;
            }
        }
    }
}
