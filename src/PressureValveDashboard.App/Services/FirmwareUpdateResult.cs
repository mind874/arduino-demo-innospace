namespace PressureValveDashboard.App.Services;

public sealed record FirmwareUpdateResult(bool Success, string Message, string Output = "")
{
    public static FirmwareUpdateResult Failed(string message, string output = "")
        => new(false, message, output);

    public static FirmwareUpdateResult Succeeded(string message, string output = "")
        => new(true, message, output);
}
