using System.Collections.Concurrent;
using System.Text.Json;
namespace SourceCode.Services.Common;

public static class JsonConfigLoader<T> where T : class
{
    private static ConcurrentDictionary<string, T> _cache = new();
    /// <summary>
    /// Đọc tất cả file JSON trong thư mục (bao gồm folder con)
    /// </summary>
    public static async Task<IReadOnlyDictionary<string, T>> LoadAllAsync(string folderPath)
    {
        if (!Directory.Exists(folderPath))
            throw new DirectoryNotFoundException($"Không tìm thấy thư mục: {folderPath}");

        var jsonFiles = Directory.GetFiles(folderPath, "*.json", SearchOption.AllDirectories);

        var tasks = jsonFiles.Select(async file =>
        {
            try
            {
                await using var stream = File.OpenRead(file);
                var obj = await JsonSerializer.DeserializeAsync<T>(stream, DefaultValue.JsonOption);
                if (obj != null)
                {
                    _cache[file] = obj;
                }
            }
            catch (Exception ex)
            {
            }
        });

        await Task.WhenAll(tasks);
        return _cache;
    }

    /// <summary>
    /// Lấy lại object từ cache
    /// </summary>
    public static T? Get(string filePath)
    {
        return _cache.TryGetValue(filePath, out var obj) ? obj : null;
    }

    /// <summary>
    /// Reload lại 1 file cụ thể
    /// </summary>
    public static async Task<bool> ReloadFileAsync(string filePath)
    {
        if (!File.Exists(filePath)) return false;

        try
        {
            await using var stream = File.OpenRead(filePath);
            var obj = await JsonSerializer.DeserializeAsync<T>(stream, DefaultValue.JsonOption);
            if (obj != null)
            {
                _cache[filePath] = obj;
                return true;
            }
        }
        catch (Exception ex)
        {
        }
        return false;
    }

    /// <summary>
    /// Xóa cache (toàn bộ)
    /// </summary>
    public static void ClearCache() => _cache.Clear();

    /// <summary>
    /// In ra danh sách file đã load (debug)
    /// </summary>
    public static void PrintLoadedFiles()
    {
        foreach (var key in _cache.Keys)
        {
            Console.WriteLine($"- {key}");
        }
    }

}
