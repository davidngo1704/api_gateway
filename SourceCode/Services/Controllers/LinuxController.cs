

using SourceCode.Services.Common;
using System.Diagnostics;
using System.Text;

namespace SourceCode.Services.Controllers;

public class LinuxController
{
    public static async Task<bool> Exists(string serviceName)
    {
        var result = LinuxServiceManager.Exists(serviceName!);

        return result;
    }
    public static async Task<string> ExecuteCommand(string request)
    {
        var requestModel = JsonService.FromJson<LinuxRequestModel>(request);

        var result = await LinuxServiceManager.Run(requestModel?.command!);

        return result;
    }
    public static async Task Reboot()
    {
        await LinuxServiceManager.Reboot();
    }
    public static async Task<bool> IsRunning(string serviceName)
    {
        var result = LinuxServiceManager.IsRunning(serviceName!);

        return result;
    }
    public static async Task<string> GetStatus(string serviceName)
    {
        var result = LinuxServiceManager.GetStatus(serviceName!);

        return result;
    }
    public static async Task<bool> Start(string serviceName)
    {
        var result = LinuxServiceManager.Start(serviceName!);

        return result;
    }
    public static async Task<bool> Stop(string serviceName)
    {
        var result = LinuxServiceManager.Stop(serviceName!);

        return result;
    }
    public static async Task<bool> Restart(string serviceName)
    {
        var result = LinuxServiceManager.Restart(serviceName!);

        return result;
    }
}
public class LinuxRequestModel
{
    public string? command { get; set; }
}
public class LinuxServiceManager
{
    public static async Task<string> Run(string command)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "/bin/bash",
                Arguments = $"-c \"{command}\"",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                WorkingDirectory = Environment.CurrentDirectory,
            };

            if (!File.Exists(psi.FileName))
            {
                return $"Lỗi: FileName không tồn tại.  {psi.FileName}";
            }

            Process? process = null;
            try
            {
                process = Process.Start(psi);
            }
            catch (Exception ex)
            {
                return $"❌ Process.Start() threw: {ex.Message}";
            }

            if (process == null)
            {
                return $"❌ Process.Start() returned null";
            }

            await Task.Delay(100);

            await process.WaitForExitAsync();

            string stdout = await process.StandardOutput.ReadToEndAsync();
            string stderr = await process.StandardError.ReadToEndAsync();

            return string.IsNullOrWhiteSpace(stdout) ? stderr : stdout; ;


        }
        catch (Exception ex)
        {
        }


        return string.Empty;
    }
    public static bool Exists(string serviceName)
    {
        return RunCommand($"systemctl list-unit-files | grep -w '{serviceName}'", out string output)
               && !string.IsNullOrWhiteSpace(output);
    }
    public static async Task Reboot()
    {
        await Run("sudo reboot");
    }
    public static bool IsRunning(string serviceName)
    {

        if (!Exists(serviceName))
            return false;

        bool ok = RunCommand($"systemctl is-active {serviceName}", out string output);
        return ok && output.Trim().Equals("active", StringComparison.OrdinalIgnoreCase);
    }
    public static string GetStatus(string serviceName)
    {
        if (!Exists(serviceName))
            return $"Service '{serviceName}' không tồn tại.";

        RunCommand($"systemctl status {serviceName} --no-pager", out string output);
        return output;
    }
    public static bool Start(string serviceName)
    {
        if (!Exists(serviceName))
            return false;

        return RunCommand($"sudo systemctl start {serviceName}", out _);
    }
    public static bool Stop(string serviceName)
    {
        if (!Exists(serviceName))
            return false;

        return RunCommand($"sudo systemctl stop {serviceName}", out _);
    }
    public static bool Restart(string serviceName)
    {
        if (!Exists(serviceName))
            return false;

        return RunCommand($"sudo systemctl restart {serviceName}", out _);
    }
    public static bool RunCommand(string command, out string output)
    {
        output = string.Empty;
        try
        {
            using (var process = new Process())
            {
                process.StartInfo = new ProcessStartInfo
                {
                    FileName = "bash",
                    Arguments = $"-c \"{command}\"",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8
                };

                process.Start();
                string stdOut = process.StandardOutput.ReadToEnd();
                string stdErr = process.StandardError.ReadToEnd();
                process.WaitForExit();

                output = string.IsNullOrWhiteSpace(stdOut) ? stdErr : stdOut;
                return process.ExitCode == 0;
            }
        }
        catch (Exception ex)
        {
            output = $"[RunCommand Error] {ex.Message}";
            return false;
        }
    }
}
