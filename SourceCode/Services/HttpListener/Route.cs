

using SourceCode.Services.Common;
using SourceCode.Services.Controllers;

namespace SourceCode.Services.HttpListener;

public class Route
{
    public static async Task<HttpResponse> RouteGet(string path)
    {
        var result = new HttpResponse()
        {
            ok = false
        };
        try
        {
            var (controller, action, query) = RouteParser.Parse(path);

            switch (controller)
            {
                case "file":
                    {
                        switch (action)
                        {
                            case "download":
                                {
                                    if (query.TryGetValue("filepath", out var filepath))
                                    {
                                        if (!File.Exists(filepath))
                                        {
                                            result.ok = false;
                                            result.data = "File not found";
                                            break;
                                        }

                                        byte[]? fileBytes = await File.ReadAllBytesAsync(filepath);

                                        result.ok = true;

                                        result.data = new FileDownloadResponse
                                        {
                                            FileName = Path.GetFileName(filepath),
                                            Bytes = fileBytes,
                                            ContentType = "application/octet-stream"
                                        };

                                    }

                                    break;
                                }
                            case "download-text":
                                {
                                    if (query.TryGetValue("filepath", out var filepath))
                                    {
                                        if (!File.Exists(filepath))
                                        {
                                            result.ok = false;
                                            result.data = "File not found";
                                            break;
                                        }

                                        string ext = Path.GetExtension(filepath).ToLower();

                                        string[] binarytExt = {
                                            ".exe", ".dll", ".so", ".bin", ".msi", ".zip", ".rar", ".7z", ".pdf", ".tar", ".gz",
                                            ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".mp3", ".mp4", ".mkv", string.Empty
                                        };

                                        bool looksLikebinary = binarytExt.Contains(ext);

                                        string data = looksLikebinary ? "Không mở được" : File.ReadAllText(filepath);

                                        result.ok = true;

                                        result.data = data;
                                    }

                                    break;
                                }
                            case "getfolder":
                                {
                                    if (query.TryGetValue("filepath", out var filepath))
                                    {
                                        result.ok = true;
                                        result.data = await FileController.GetFolder(filepath);
                                    }
                                    break;
                                }
                            case "getfiles":
                                {
                                    if (query.TryGetValue("filepath", out var filepath))
                                    {
                                        result.ok = true;
                                        result.data = await FileController.GetFile(filepath);
                                    }
                                    break;
                                }
                            case "readfile":
                                {
                                    if (query.TryGetValue("param", out var param))
                                    {
                                        result.ok = true;

                                        result.data = await FileController.ReadFile(param);
                                    }
                                    break;
                                }
                            case "size":
                                {
                                    if (query.TryGetValue("param", out var filepath))
                                    {
                                        result.ok = true;

                                        result.data = await FileController.Size(filepath);
                                    }
                                    break;
                                }
                            case "scan":
                                {
                                    result.ok = true;

                                    if (query.TryGetValue("filepath", out var filepath))
                                    {
                                        result.data = FileController.Scan(filepath);
                                    }
                                    else
                                    {
                                        result.data = FileController.Scan(StaticData.FolderProject!);
                                    }
                                    break;
                                }
                        }
                        break;
                    }
                default:
                    {
                        result.ok = true;
                        break;
                    }
            }

        }
        catch (Exception ex)
        {
            result.data = ex.Message;
        }

        return result;
    }

    public static async Task<HttpResponse> RoutePost(string path, string bodyText, byte[] rawBytes)
    {
        var result = new HttpResponse()
        {
            ok = false,
            data = string.Empty
        };

        var (controller, action, query) = RouteParser.Parse(path);

        switch (controller)
        {
            case "linux":
                {
                    switch (action)
                    {
                        case "execute":
                            {
                                var output = await LinuxController.ExecuteCommand(bodyText);
                                result.ok = true;
                                result.data = output;
                                break;
                            }
                    }
                    break;
                }
            case "file":
                {
                    switch (action)
                    {
                        case "upload":
                            {
                                if (!query.TryGetValue("filename", out var filename))
                                {
                                    result.ok = false;
                                    result.data = "Missing filename";
                                    break;
                                }

                                if (query.TryGetValue("filepath", out var filepath))
                                {
                                    Directory.CreateDirectory(filepath);

                                    var filePath = Path.Combine(filepath, filename);

                                    File.WriteAllBytes(filePath, rawBytes);

                                    result.ok = true;

                                    result.data = $"uploaded {filePath}";
                                }

                                break;
                            }
                        case "add":
                            {
                                var requestModel = JsonService.FromJson<ItemNode>(bodyText);

                                result.ok = true;

                                result.data = FileController.Create(requestModel!);

                                break;
                            }
                        case "update":
                            {
                                var requestModel = JsonService.FromJson<ItemNode>(bodyText);

                                result.ok = true;

                                result.data = FileController.Update(requestModel!);

                                break;
                            }
                        case "delete":
                            {
                                var requestModel = JsonService.FromJson<ItemNode>(bodyText);

                                result.ok = true;

                                result.data = FileController.Delete(requestModel!);

                                break;
                            }
                    }
                    break;
                }
        }

        return result;
    }
}

public static class RouteParser
{
    public static (string Controller, string Action, Dictionary<string, string> Query) Parse(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("Path cannot be null or empty.", nameof(path));

        string routePart;
        string? queryPart = null;

        if (path.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            if (Uri.TryCreate(path, UriKind.Absolute, out var uri))
            {
                routePart = uri.AbsolutePath?.Trim() ?? string.Empty;
                queryPart = uri.Query?.TrimStart('?');
            }
            else
            {
                var parts = path.Split('?', 2, StringSplitOptions.RemoveEmptyEntries);
                routePart = parts[0].Trim().Trim('/');
                queryPart = parts.Length > 1 ? parts[1] : null;
            }
        }
        else
        {
            var parts = path.Split('?', 2, StringSplitOptions.RemoveEmptyEntries);
            routePart = parts[0].Trim();
            queryPart = parts.Length > 1 ? parts[1] : null;
        }

        routePart = routePart.Trim('/');

        var query = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        var segments = string.IsNullOrEmpty(routePart)
            ? Array.Empty<string>()
            : routePart.Split('/', StringSplitOptions.RemoveEmptyEntries);

        if (segments.Length < 2)
            throw new InvalidOperationException($"Invalid path format: {path}. Expected /controller/action");

        var controller = segments[0];

        var action = segments[1];

        if (!string.IsNullOrEmpty(queryPart))
        {
            var queryPairs = queryPart.Split('&', StringSplitOptions.RemoveEmptyEntries);
            foreach (var pair in queryPairs)
            {
                var kv = pair.Split('=', 2);
                var key = kv[0];
                var value = kv.Length > 1 ? kv[1] : string.Empty;
                query[key] = Uri.UnescapeDataString(value);
            }
        }

        return (controller, action, query);
    }
}
public class FileDownloadResponse
{
    public string FileName { get; set; } = "";
    public byte[] Bytes { get; set; } = Array.Empty<byte>();
    public string ContentType { get; set; } = "application/octet-stream";
}