using SourceCode.Services.Common;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Net.Http;

namespace SourceCode.Services.HttpListener;

public class HttpListenerAppService
{
    public static async Task Run()
    {
        var listener = new TcpListener(IPAddress.Any, 1704);
        listener.Start();

        while (true)
        {
            var client = await listener.AcceptTcpClientAsync();
            _ = Task.Run(() => HandleClient(client));
        }

    }

    static async Task<int> ReadByteAsync(NetworkStream stream)
    {
        var buffer = new byte[1];
        int n = await stream.ReadAsync(buffer, 0, 1);
        return n == 0 ? -1 : buffer[0];
    }


    static async Task<string> ReadLineAscii(NetworkStream stream)
    {
        var bytes = new List<byte>();
        int prev = -1;

        while (true)
        {
            int b = await ReadByteAsync(stream);
            if (b == -1) break;
            if (prev == '\r' && b == '\n')
            {
                bytes.RemoveAt(bytes.Count - 1);
                break;
            }
            bytes.Add((byte)b);
            prev = b;
        }
        return Encoding.ASCII.GetString(bytes.ToArray());
    }


    static async Task ReadCRLF(NetworkStream stream)
    {
        await ReadByteAsync(stream);
        await ReadByteAsync(stream);
    }

    static async Task ReadExact(NetworkStream stream, byte[] buffer, int offset, int count)
    {
        int readTotal = 0;
        while (readTotal < count)
        {
            int n = await stream.ReadAsync(buffer, offset + readTotal, count - readTotal);
            if (n <= 0) throw new IOException("Unexpected end of stream");
            readTotal += n;
        }
    }

    static async Task<string> ReadHeaderAsync(NetworkStream stream)
    {
        var buffer = new byte[1];
        var memory = new List<byte>(1024);
        int prev3 = 0, prev2 = 0, prev1 = 0, cur = 0;

        while (true)
        {
            int bytesRead = await stream.ReadAsync(buffer, 0, 1);
            if (bytesRead == 0)
            {
                break;
            }

            cur = buffer[0];
            memory.Add((byte)cur);

            if (prev3 == '\r' && prev2 == '\n' && prev1 == '\r' && cur == '\n')
            {
                break;
            }

            prev3 = prev2;
            prev2 = prev1;
            prev1 = cur;
        }

        return Encoding.ASCII.GetString(memory.ToArray());
    }

    static async Task HandleClient(TcpClient client)
    {
        using var stream = client.GetStream();

        var headerText = await ReadHeaderAsync(stream);
        if (string.IsNullOrWhiteSpace(headerText))
        {
            Console.WriteLine("Header read failed or empty");
            return;
        }

        var headerLines = headerText.Split(new[] { "\r\n" }, StringSplitOptions.None);
        if (headerLines.Length == 0) return;

        var requestLine = headerLines[0].Split(' ');
        var method = requestLine.Length > 0 ? requestLine[0] : "";
        var path = requestLine.Length > 1 ? requestLine[1] : "/";

        // Parse headers to dictionary
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 1; i < headerLines.Length; i++)
        {
            var line = headerLines[i];
            var idx = line.IndexOf(':');
            if (idx > 0)
            {
                var key = line.Substring(0, idx).Trim();
                var value = line.Substring(idx + 1).Trim();
                headers[key] = value;
            }
        }

        // ================= CORS FIX START =================
        if (method.Equals("OPTIONS", StringComparison.OrdinalIgnoreCase))
        {
            string corsHeader =
                "HTTP/1.1 204 No Content\r\n" +
                "Access-Control-Allow-Origin: *\r\n" +
                "Access-Control-Allow-Methods: GET, POST, PUT, DELETE, OPTIONS\r\n" +
                "Access-Control-Allow-Headers: Content-Type, Authorization\r\n" +
                "Access-Control-Max-Age: 86400\r\n" +
                "Connection: close\r\n\r\n";

            var corsBytes = Encoding.ASCII.GetBytes(corsHeader);
            await stream.WriteAsync(corsBytes, 0, corsBytes.Length);
            await stream.FlushAsync();
            stream.Close();
            client.Close();
            return;
        }
        // ================= CORS FIX END =================

        int contentLength = 0;
        bool isChunked = false;

        foreach (var line in headerLines)
        {
            if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
            {
                var v = line.Split(':')[1].Trim();
                int.TryParse(v, out contentLength);
            }
            if (line.StartsWith("Transfer-Encoding:",
                StringComparison.OrdinalIgnoreCase) && line.Contains("chunked"))
                isChunked = true;
        }

        byte[] rawBodyBytes = Array.Empty<byte>();
        string bodyText = "";

        if (method.Equals("POST", StringComparison.OrdinalIgnoreCase) || method.Equals("PUT", StringComparison.OrdinalIgnoreCase))
        {
            if (isChunked)
            {
                var collected = new List<byte>();
                while (true)
                {
                    var sizeLine = await ReadLineAscii(stream);
                    if (string.IsNullOrEmpty(sizeLine)) break;

                    int chunkSize = int.Parse(sizeLine, System.Globalization.NumberStyles.HexNumber);
                    if (chunkSize == 0)
                    {
                        await ReadCRLF(stream);
                        break;
                    }
                    var chunk = new byte[chunkSize];
                    await ReadExact(stream, chunk, 0, chunkSize);
                    collected.AddRange(chunk);
                    await ReadCRLF(stream);
                }
                rawBodyBytes = collected.ToArray();
            }
            else if (contentLength > 0)
            {
                rawBodyBytes = new byte[contentLength];
                await ReadExact(stream, rawBodyBytes, 0, contentLength);
            }

            bodyText = Encoding.UTF8.GetString(rawBodyBytes).TrimEnd('\0');
        }

        HttpResponse responseObj;
        try
        {
            // Try proxy via API Gateway first
            var proxyResponse = await ApiGateway.TryProxyAsync(method, path, headers, bodyText, rawBodyBytes);
            if (proxyResponse != null)
            {
                responseObj = proxyResponse;
            }
            else
            {
                responseObj = method.ToUpperInvariant() switch
                {
                    "GET" => await HandleGet(path),
                    "POST" => await HandlePost(path, bodyText, rawBodyBytes),
                    _ => new HttpResponse { ok = false, data = "method not supported" }
                };
            }
        }
        catch (Exception ex)
        {
            responseObj = new HttpResponse()
            {
                ok = false,
                data = "internal server error"
            };
        }

        if (responseObj == null)
        {
            responseObj = new HttpResponse()
            {
                ok = false,
                data = "null response from route"
            };
        }

        try
        {
            if (responseObj.data is FileDownloadResponse f)
            {
                var header =
                    "HTTP/1.1 200 OK\r\n" +
                    "Access-Control-Allow-Origin: *\r\n" +
                    "Access-Control-Expose-Headers: Content-Disposition\r\n" +
                    $"Content-Type: {f.ContentType}\r\n" +
                    $"Content-Disposition: attachment; filename=\"{f.FileName}\"\r\n" +
                    $"Content-Length: {f.Bytes.Length}\r\n" +
                    "Connection: close\r\n\r\n";

                var headerBytes = Encoding.ASCII.GetBytes(header);
                await stream.WriteAsync(headerBytes, 0, headerBytes.Length);
                await stream.WriteAsync(f.Bytes, 0, f.Bytes.Length);
                await stream.FlushAsync();
            }
            else
            {
                string json = JsonService.ToJson(responseObj);

                byte[] bodyBytes = Encoding.UTF8.GetBytes(json);

                string header =
                    "HTTP/1.1 200 OK\r\n" +
                    "Access-Control-Allow-Origin: *\r\n" +
                    "Access-Control-Allow-Methods: GET, POST, PUT, DELETE, OPTIONS\r\n" +
                    "Access-Control-Allow-Headers: Content-Type, Authorization\r\n" +
                    "Content-Type: application/json; charset=utf-8\r\n" +
                    $"Content-Length: {bodyBytes.Length}\r\n" +
                    "Connection: close\r\n\r\n";

                byte[] headerBytes = Encoding.ASCII.GetBytes(header);

                await stream.WriteAsync(headerBytes, 0, headerBytes.Length);
                await stream.WriteAsync(bodyBytes, 0, bodyBytes.Length);
                await stream.FlushAsync();
            }

            await Task.Delay(10);

            stream.Close();
            client.Close();
        }
        catch (Exception ex)
        {
        }
    }

    static async Task<HttpResponse> HandleGet(string path)
    {
        var data = await Route.RouteGet(path);
        return data;
    }

    static readonly HttpClient _httpClient = new HttpClient();

    static async Task<HttpResponse> HandlePost(string path, string bodyText, byte[] rawBytes)
    {
        // Fire-and-forget forwarding to slave nodes (asynchronous, don't wait)
        // Only forward if current node is Master
        if (MasterSlaveConfigLoader.IsMaster())
        {
            var slaveUrls = MasterSlaveConfigLoader.GetSlaveUrls();

            if (slaveUrls?.Any() == true)
            {
                foreach (var slave in slaveUrls)
                {
                    _ = ForwardToSlaveAsync(slave, path, rawBytes, bodyText);
                }
            }

        }
        return await Route.RoutePost(path, bodyText, rawBytes);
    }

    static async Task ForwardToSlaveAsync(string slaveBaseUrl, string path, byte[] rawBytes, string bodyText)
    {
        try
        {
            // Build target URI - handle absolute or relative paths
            Uri baseUri = new Uri(slaveBaseUrl.EndsWith("/") ? slaveBaseUrl : slaveBaseUrl + "/");
            // If incoming path starts with '/', remove leading slash to combine correctly
            string trimmedPath = path.StartsWith("/") ? path.Substring(1) : path;
            var target = new Uri(baseUri, trimmedPath);

            HttpContent content;
            if (rawBytes != null && rawBytes.Length > 0)
            {
                content = new ByteArrayContent(rawBytes);
                // try to infer JSON if bodyText looks like JSON
                if (!string.IsNullOrEmpty(bodyText) && (bodyText.TrimStart().StartsWith("{") || bodyText.TrimStart().StartsWith("[")))
                    content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json") { CharSet = "utf-8" };
                else
                    content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");
            }
            else
            {
                content = new StringContent(bodyText ?? string.Empty, Encoding.UTF8, "application/json");
            }

            using var request = new HttpRequestMessage(HttpMethod.Post, target) { Content = content };

            // Send and do not wait for result here (we still await so exceptions are observed inside this helper)
            using var resp = await _httpClient.SendAsync(request);
            // Optionally read response to completion to free resources
            _ = await resp.Content.ReadAsStringAsync();
        }
        catch
        {
            // Swallow exceptions for fire-and-forget behavior
        }
    }
}

public class HttpResponse
{
    public bool ok { get; set; }
    public object? data { get; set; }
}
