namespace PressureValveDashboard.Core.Models;

public sealed record PressureTelemetry(
    long Millis,
    int RawAdc,
    double Volts,
    double PressureBar,
    bool ValveOpen,
    bool RelayEnergized);
