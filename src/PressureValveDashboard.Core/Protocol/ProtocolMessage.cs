using PressureValveDashboard.Core.Models;

namespace PressureValveDashboard.Core.Protocol;

public abstract record ProtocolMessage;

public sealed record HelloMessage(DeviceIdentity Identity) : ProtocolMessage;

public sealed record TelemetryMessage(PressureTelemetry Telemetry) : ProtocolMessage;

public sealed record AcknowledgementMessage(Acknowledgement Acknowledgement) : ProtocolMessage;

public sealed record ErrorMessage(DeviceError Error) : ProtocolMessage;
