using Microsoft.VisualStudio.TestTools.UnitTesting;
using PressureValveDashboard.Core.Protocol;

namespace PressureValveDashboard.Core.Tests;

[TestClass]
public sealed class ProtocolMessageParserTests
{
    [TestMethod]
    public void TryParse_ParsesHelloMessage()
    {
        var parsed = ProtocolMessageParser.TryParse("HELLO,PressureValveController,1.0.0,UNO", out var message);

        Assert.IsTrue(parsed);
        Assert.IsInstanceOfType(message, typeof(HelloMessage));
        var hello = (HelloMessage)message!;
        Assert.AreEqual("PressureValveController", hello.Identity.ControllerName);
        Assert.AreEqual("1.0.0", hello.Identity.FirmwareVersion);
        Assert.AreEqual("UNO", hello.Identity.Board);
    }

    [TestMethod]
    public void TryParse_ParsesTelemetryMessage()
    {
        var parsed = ProtocolMessageParser.TryParse("TEL,1250,512,2.502,5.004,1,1", out var message);

        Assert.IsTrue(parsed);
        Assert.IsInstanceOfType(message, typeof(TelemetryMessage));
        var telemetry = (TelemetryMessage)message!;
        Assert.AreEqual(1250L, telemetry.Telemetry.Millis);
        Assert.AreEqual(512, telemetry.Telemetry.RawAdc);
        Assert.AreEqual(2.502, telemetry.Telemetry.Volts, 0.001);
        Assert.AreEqual(5.004, telemetry.Telemetry.PressureBar, 0.001);
        Assert.IsTrue(telemetry.Telemetry.ValveOpen);
        Assert.IsTrue(telemetry.Telemetry.RelayEnergized);
    }

    [TestMethod]
    public void TryParse_ParsesAcknowledgementMessage()
    {
        var parsed = ProtocolMessageParser.TryParse("ACK,VALVE,SAFE_OFF", out var message);

        Assert.IsTrue(parsed);
        Assert.IsInstanceOfType(message, typeof(AcknowledgementMessage));
        var acknowledgement = (AcknowledgementMessage)message!;
        Assert.AreEqual("VALVE", acknowledgement.Acknowledgement.Domain);
        Assert.AreEqual("SAFE_OFF", acknowledgement.Acknowledgement.Command);
    }

    [TestMethod]
    public void TryParse_ReturnsFalseForMalformedMessages()
    {
        var parsed = ProtocolMessageParser.TryParse("TEL,not,a,valid,payload", out var message);

        Assert.IsFalse(parsed);
        Assert.IsNull(message);
    }
}
