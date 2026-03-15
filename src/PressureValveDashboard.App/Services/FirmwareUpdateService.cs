using System.Diagnostics;
using System.IO;
using System.Text;

namespace PressureValveDashboard.App.Services;

public sealed class FirmwareUpdateService
{
    private const string RelativeFirmwarePath = @"assets\firmware\uno\PressureValveController.hex";
    private const string RelativeAvrdudePath = @"tools\avrdude\avrdude.exe";
    private const string RelativeAvrdudeConfigPath = @"tools\avrdude\avrdude.conf";
    private const string DefaultArduinoCliPath = @"C:\Program Files\Arduino CLI\arduino-cli.exe";

    public async Task<FirmwareUpdateResult> UpdateFirmwareAsync(string portName, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(portName))
        {
            return FirmwareUpdateResult.Failed("Select a COM port before updating firmware.");
        }

        var firmwarePath = FindFileFromBaseDirectory(RelativeFirmwarePath);
        if (firmwarePath is null)
        {
            return FirmwareUpdateResult.Failed(
                "Bundled firmware was not found. Build the Arduino sketch or place PressureValveController.hex in assets/firmware/uno.");
        }

        var avrdudePath = FindFileFromBaseDirectory(RelativeAvrdudePath) ?? FindExecutableOnPath("avrdude.exe");
        var arduinoCliPath = FindExecutableOnPath("arduino-cli.exe");

        if (arduinoCliPath is null && File.Exists(DefaultArduinoCliPath))
        {
            arduinoCliPath = DefaultArduinoCliPath;
        }

        if (avrdudePath is null && arduinoCliPath is null)
        {
            return FirmwareUpdateResult.Failed(
                "No firmware uploader was found. Add bundled avrdude under tools/avrdude or install arduino-cli.");
        }

        var uploader = avrdudePath is not null
            ? BuildAvrdudeStartInfo(avrdudePath, FindFileFromBaseDirectory(RelativeAvrdudeConfigPath), firmwarePath, portName)
            : BuildArduinoCliStartInfo(arduinoCliPath!, firmwarePath, portName);

        using var process = new Process { StartInfo = uploader.StartInfo, EnableRaisingEvents = true };
        var outputBuilder = new StringBuilder();

        process.OutputDataReceived += (_, args) =>
        {
            if (!string.IsNullOrWhiteSpace(args.Data))
            {
                outputBuilder.AppendLine(args.Data);
            }
        };

        process.ErrorDataReceived += (_, args) =>
        {
            if (!string.IsNullOrWhiteSpace(args.Data))
            {
                outputBuilder.AppendLine(args.Data);
            }
        };

        try
        {
            if (!process.Start())
            {
                return FirmwareUpdateResult.Failed($"Firmware update could not start using {uploader.DisplayName}.");
            }

            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            await process.WaitForExitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return FirmwareUpdateResult.Failed($"Firmware update was canceled while using {uploader.DisplayName}.", outputBuilder.ToString());
        }
        catch (Exception ex)
        {
            return FirmwareUpdateResult.Failed(
                $"Firmware update failed while using {uploader.DisplayName}: {ex.Message}",
                outputBuilder.ToString());
        }

        var output = outputBuilder.ToString().Trim();

        return process.ExitCode == 0
            ? FirmwareUpdateResult.Succeeded(
                $"Firmware update completed successfully using {uploader.DisplayName}. Reconnect to confirm the version.",
                output)
            : FirmwareUpdateResult.Failed(
                $"Firmware update failed with exit code {process.ExitCode} while using {uploader.DisplayName}.",
                output);
    }

    private static UploaderStartInfo BuildAvrdudeStartInfo(
        string avrdudePath,
        string? avrdudeConfigPath,
        string firmwarePath,
        string portName)
    {
        var startInfo = CreateBaseStartInfo(avrdudePath);

        if (!string.IsNullOrWhiteSpace(avrdudeConfigPath))
        {
            startInfo.ArgumentList.Add("-C");
            startInfo.ArgumentList.Add(avrdudeConfigPath);
        }

        startInfo.ArgumentList.Add("-v");
        startInfo.ArgumentList.Add("-patmega328p");
        startInfo.ArgumentList.Add("-carduino");
        startInfo.ArgumentList.Add($"-P{portName}");
        startInfo.ArgumentList.Add("-b115200");
        startInfo.ArgumentList.Add("-D");
        startInfo.ArgumentList.Add($"-Uflash:w:{firmwarePath}:i");

        return new UploaderStartInfo("bundled avrdude", startInfo);
    }

    private static UploaderStartInfo BuildArduinoCliStartInfo(
        string arduinoCliPath,
        string firmwarePath,
        string portName)
    {
        var startInfo = CreateBaseStartInfo(arduinoCliPath);
        startInfo.ArgumentList.Add("upload");
        startInfo.ArgumentList.Add("--fqbn");
        startInfo.ArgumentList.Add("arduino:avr:uno");
        startInfo.ArgumentList.Add("--input-file");
        startInfo.ArgumentList.Add(firmwarePath);
        startInfo.ArgumentList.Add("--port");
        startInfo.ArgumentList.Add(portName);
        startInfo.ArgumentList.Add("--protocol");
        startInfo.ArgumentList.Add("serial");
        startInfo.ArgumentList.Add("--verbose");

        return new UploaderStartInfo("arduino-cli", startInfo);
    }

    private static ProcessStartInfo CreateBaseStartInfo(string executablePath)
    {
        return new ProcessStartInfo
        {
            FileName = executablePath,
            WorkingDirectory = Path.GetDirectoryName(executablePath) ?? AppContext.BaseDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
    }

    private static string? FindFileFromBaseDirectory(string relativePath)
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);

        while (current is not null)
        {
            var candidate = Path.Combine(current.FullName, relativePath);
            if (File.Exists(candidate))
            {
                return candidate;
            }

            current = current.Parent;
        }

        return null;
    }

    private static string? FindExecutableOnPath(string executableName)
    {
        var pathValue = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(pathValue))
        {
            return null;
        }

        foreach (var pathEntry in pathValue.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var candidate = Path.Combine(pathEntry, executableName);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    private sealed record UploaderStartInfo(string DisplayName, ProcessStartInfo StartInfo);
}
