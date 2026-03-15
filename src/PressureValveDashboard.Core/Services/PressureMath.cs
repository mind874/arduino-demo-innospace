namespace PressureValveDashboard.Core.Services;

public static class PressureMath
{
    public static double RawToVolts(int rawAdc, double referenceVoltage = 5.0, int adcMax = 1023)
    {
        if (referenceVoltage <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(referenceVoltage), "Reference voltage must be positive.");
        }

        if (adcMax <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(adcMax), "ADC max must be positive.");
        }

        var clamped = Math.Clamp(rawAdc, 0, adcMax);
        return clamped * referenceVoltage / adcMax;
    }

    public static double VoltsToBar(double volts, double fullScaleVoltage = 5.0, double fullScaleBar = 10.0)
    {
        if (fullScaleVoltage <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(fullScaleVoltage), "Full-scale voltage must be positive.");
        }

        if (fullScaleBar <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(fullScaleBar), "Full-scale pressure must be positive.");
        }

        var clamped = Math.Clamp(volts, 0.0, fullScaleVoltage);
        return clamped / fullScaleVoltage * fullScaleBar;
    }

    public static double RawToBar(int rawAdc, double referenceVoltage = 5.0, int adcMax = 1023, double fullScaleBar = 10.0)
    {
        return VoltsToBar(RawToVolts(rawAdc, referenceVoltage, adcMax), referenceVoltage, fullScaleBar);
    }
}
