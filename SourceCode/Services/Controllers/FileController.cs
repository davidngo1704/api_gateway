
using SourceCode.Services.Common;

namespace SourceCode.Services.Controllers;

public class FileController
{
    public static async Task<FileResponse> GetFolder(string path)
    {
        var result = new FileResponse();

        var pathReal = path.Split(".");

        var folderPath = Path.Combine(StaticData.FolderProject!);

        foreach (var item in pathReal)
        {
            folderPath = Path.Combine(folderPath, item);
        }

        result.data = Directory.GetDirectories(folderPath).ToList();

        return result;
    }
    public static async Task<FileResponse> GetFile(string path)
    {
        var result = new FileResponse();

        var pathReal = path.Split(".");

        var folderPath = Path.Combine(StaticData.FolderProject!);

        foreach (var item in pathReal)
        {
            folderPath = Path.Combine(folderPath, item);
        }

        result.data = Directory.GetFiles(folderPath).ToList();

        return result;
    }
    public static async Task<FileResponse> CreateFolder(string param)
    {
        var result = new FileResponse();

        var pathReal = param.Split("___");

        var folderPath = Path.Combine(StaticData.FolderProject!);

        foreach (var item in pathReal)
        {
            folderPath = Path.Combine(folderPath, item);
        }

        var res = Directory.CreateDirectory(folderPath);

        result.data = new List<string>()
        {
            res.FullName,
        };

        return result;
    }
    public static async Task<FileResponse> CreateFile(string param)
    {
        var result = new FileResponse();

        var pathReal = param.Split("___");

        var filePath = Path.Combine(StaticData.FolderProject!);

        foreach (var item in pathReal)
        {
            filePath = Path.Combine(filePath, item);
        }

        var directory = Path.GetDirectoryName(filePath);

        if (!Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory!);
        }

        File.WriteAllText(filePath, $"{Guid.NewGuid().ToString()}");

        result.data = new List<string>()
        {
            FileHelper.IsExist(filePath) ? "Đã tồn tại" : "Không tồn tại",
            File.ReadAllText(filePath),
            filePath
        };

        return result;
    }
    public static async Task<FileResponse> Delete(string param)
    {
        var result = new FileResponse();

        var pathReal = param.Split("___");

        var filePath = Path.Combine(StaticData.FolderProject!);

        foreach (var item in pathReal)
        {
            filePath = Path.Combine(filePath!, item);
        }

        if (File.Exists(filePath))
            File.Delete(filePath);
        else if (Directory.Exists(filePath))
            Directory.Delete(filePath, true);

        return result;
    }
    public static async Task<FileResponse> ReadFile(string param)
    {
        var result = new FileResponse();

        var pathReal = param.Split("___");

        var filePath = Path.Combine(StaticData.FolderProject!);

        foreach (var item in pathReal)
        {
            filePath = Path.Combine(filePath, item);
        }

        List<string> extensions = new List<string>() {
            ".zip"
        };

        FileInfo f = new FileInfo(filePath);

        if (extensions.Contains(f.Extension))
        {
            result.content = "File Zip không mở được";
        }
        else
        {
            result.content = File.ReadAllText(filePath);

        }
        return result;
    }
    public static async Task<FileResponse> Rename(string oldpath, string newpath)
    {
        var result = new FileResponse();

        var pathReal = oldpath.Split("___");

        var oldfilePath = Path.Combine(StaticData.FolderProject!);

        foreach (var item in pathReal)
        {
            oldfilePath = Path.Combine(oldfilePath, item);
        }

        pathReal = newpath.Split("___");

        var newfilePath = Path.Combine(StaticData.FolderProject!);

        foreach (var item in pathReal)
        {
            newfilePath = Path.Combine(newfilePath, item);
        }

        if (File.Exists(oldfilePath))
            File.Move(oldfilePath, newfilePath);
        else if (Directory.Exists(oldfilePath))
            Directory.Move(oldfilePath, newfilePath);

        return result;
    }
    public static async Task<FileResponse> SaveFile(string param, string content)
    {
        var result = new FileResponse();

        var pathReal = param.Split("___");

        var filePath = Path.Combine(StaticData.FolderProject!);

        foreach (var item in pathReal)
        {
            filePath = Path.Combine(filePath, item);
        }

        List<string> extensions = new List<string>() {
            ".zip"
        };

        FileInfo f = new FileInfo(filePath);

        if (extensions.Contains(f.Extension))
        {
            result.content = "Không đè được file cấm";
        }
        else
        {
            File.WriteAllText(filePath, content);

            result.content = content;
        }
        return result;
    }
    public static async Task<FileResponse> Size(string param)
    {
        var result = new FileResponse();

        var filePath = param;

        if (File.Exists(filePath))
        {
            long size = new FileInfo(filePath).Length;
            result.content = $"File size: {FormatSize(size)}";

        }
        else if (Directory.Exists(filePath))
        {
            long size = GetDirectorySize(filePath);
            result.content = $"Folder size: {FormatSize(size)}";
        }

        return result;
    }
    public static string FormatSize(long bytes)
    {
        const double KB = 1024.0;
        const double MB = KB * 1024;
        const double GB = MB * 1024;

        if (bytes >= GB)
            return $"{bytes / GB:F2} GB";
        if (bytes >= MB)
            return $"{bytes / MB:F2} MB";
        if (bytes >= KB)
            return $"{bytes / KB:F2} KB";

        return $"{bytes} bytes";
    }
    public static long GetDirectorySize(string folderPath)
    {
        try
        {
            long size = 0;
            string[] files = Directory.GetFiles(folderPath, "*.*", SearchOption.AllDirectories);
            foreach (string file in files)
            {
                try
                {
                    size += new FileInfo(file).Length;
                }
                catch { }
            }
            return size;
        }
        catch { return 0; }
    }
    public static List<ItemNode> Scan(string folderPath)
    {
        var filePath = !string.IsNullOrEmpty(folderPath) ? folderPath : Path.Combine(StaticData.FolderProject!);

        var result = new List<ItemNode>();

        if (!Directory.Exists(filePath)) throw new DirectoryNotFoundException(filePath);

        Traverse(filePath, null, result);

        return result;
    }
    private static void Traverse(string path, string? parent, List<ItemNode> list)
    {
        // Thêm chính folder này (trừ case là root không muốn thêm)
        if (parent != null)
        {
            list.Add(new ItemNode
            {
                Key = path,
                Label = Path.GetFileName(path),
                Type = "folder",
                ParentKey = parent
            });
        }

        // Lấy tất cả file trong folder
        foreach (var file in Directory.GetFiles(path))
        {
            list.Add(new ItemNode
            {
                Key = file,
                Label = Path.GetFileName(file),
                Type = "file",
                ParentKey = path
            });
        }

        // Lấy tất cả folder con
        foreach (var folder in Directory.GetDirectories(path))
        {
            Traverse(folder, path, list);
        }
    }

    public static string Create(ItemNode node)
    {
        if (string.IsNullOrWhiteSpace(node.ParentKey))
            throw new ArgumentException("ParentKey không được null.");

        string newPath = Path.Combine(node.ParentKey, node.Label!);

        if (node.Type == "folder")
        {
            Directory.CreateDirectory(newPath);
        }
        else if (node.Type == "file")
        {
            // tạo file rỗng
            using (File.Create(newPath)) { }
        }
        else
        {
            throw new ArgumentException("Type phải là 'file' hoặc 'folder'.");
        }

        node.Key = newPath;

        return newPath;
    }

    // =========================
    // 2. UPDATE (Rename hoặc Move)
    // =========================
    public static string Update(ItemNode node)
    {
        if (!File.Exists(node.Key) && !Directory.Exists(node.Key))
            throw new FileNotFoundException($"Không tìm thấy: {node.Key}");

        string newPath = Path.Combine(node.ParentKey!, node.Label!);

        // Nếu path mới giống path cũ thì không làm gì
        if (string.Equals(node.Key, newPath, StringComparison.OrdinalIgnoreCase))
            return "path mới giống path cũ thì không làm gì";

        if (node.Type == "folder")
        {
            Directory.Move(node.Key, newPath);
        }
        else if (node.Type == "file")
        {
            File.Move(node.Key, newPath);
        }
        else
        {
            throw new ArgumentException("Type phải là 'file' hoặc 'folder'.");
        }

        node.Key = newPath;

        return newPath;
    }

    // =========================
    // 3. DELETE
    // =========================
    public static string Delete(ItemNode node)
    {
        if (node.Type == "folder")
        {
            if (Directory.Exists(node.Key))
                Directory.Delete(node.Key, true); // xóa cả con cháu
        }
        else if (node.Type == "file")
        {
            if (File.Exists(node.Key))
                File.Delete(node.Key);
        }
        else
        {
            throw new ArgumentException("Type phải là 'file' hoặc 'folder'.");
        }
        return node.Key!;
    }


}
public class ItemNode
{
    public string? Key { get; set; }        // fullPath
    public string? Label { get; set; }      // tên file hoặc folder
    public string? Type { get; set; }       // "folder" | "file"
    public string? ParentKey { get; set; }  // full path của folder cha
}

public class FileResponse
{
    public List<string>? data { get; set; }
    public string? content { get; set; }
}