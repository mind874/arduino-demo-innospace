namespace PressureValveDashboard.Core.Models;

public sealed record PressureReading(DateTimeOffset Timestamp, double PressureBar);
