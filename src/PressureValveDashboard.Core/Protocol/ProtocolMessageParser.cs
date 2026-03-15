using System.Globalization;
using PressureValveDashboard.Core.Models;

namespace PressureValveDashboard.Core.Protocol;

public static class ProtocolMessageParser
{
    public static bool TryParse(string line, out ProtocolMessage? message)
    {
        message = null;

        if (string.IsNullOrWhiteSpace(line))
        {
            return false;
        }

        var parts = line
            .Trim()
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length == 0)
        {
            return false;
        }

        switch (parts[0].ToUpperInvariant())
        {
            case "HELLO":
                if (parts.Length != 4)
                {
                    return false;
                }

                message = new HelloMessage(new DeviceIdentity(parts[1], parts[2], parts[3]));
                return true;

            case "TEL":
                if (parts.Length != 7
                    || !long.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var millis)
                    || !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var rawAdc)
                    || !double.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var volts)
                    || !double.TryParse(parts[4], NumberStyles.Float, CultureInfo.InvariantCulture, out var pressureBar)
                    || !TryParseFlag(parts[5], out var valveOpen)
                    || !TryParseFlag(parts[6], out var relayEnergized))
                {
                    return false;
                }

                message = new TelemetryMessage(
                    new PressureTelemetry(millis, rawAdc, volts, pressureBar, valveOpen, relayEnergized));
                return true;

            case "ACK":
                if (parts.Length != 3)
                {
                    return false;
                }

                message = new AcknowledgementMessage(new Acknowledgement(parts[1], parts[2]));
                return true;

            case "ERR":
                if (parts.Length < 2)
                {
                    return false;
                }

                message = new ErrorMessage(new DeviceError(string.Join(',', parts.Skip(1))));
                return true;

            default:
                return false;
        }
    }

    private static bool TryParseFlag(string value, out bool parsed)
    {
        switch (value.Trim().ToUpperInvariant())
        {
            case "1":
            case "TRUE":
            case "OPEN":
            case "ON":
                parsed = true;
                return true;

            case "0":
            case "FALSE":
            case "CLOSED":
            case "OFF":
                parsed = false;
                return true;

            default:
                parsed = false;
                return false;
        }
    }
}
