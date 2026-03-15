namespace PressureValveDashboard.Core.Protocol;

public static class DeviceCommands
{
    public const string Identify = "IDENTIFY";
    public const string Ping = "PING";
    public const string ValveOpen = "VALVE,OPEN";
    public const string ValveClose = "VALVE,CLOSE";
    public const string ValveSafeOff = "VALVE,SAFE_OFF";
}
