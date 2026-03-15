using Microsoft.VisualStudio.TestTools.UnitTesting;
using PressureValveDashboard.Core.Services;

namespace PressureValveDashboard.Core.Tests;

[TestClass]
public sealed class PressureMathTests
{
    [TestMethod]
    public void RawToVolts_ConvertsExpectedValues()
    {
        var cases = new[]
        {
            (RawAdc: 0, ExpectedVolts: 0.0),
            (RawAdc: 512, ExpectedVolts: 2.5024437927663734),
            (RawAdc: 1023, ExpectedVolts: 5.0)
        };

        foreach (var testCase in cases)
        {
            var volts = PressureMath.RawToVolts(testCase.RawAdc);
            Assert.AreEqual(testCase.ExpectedVolts, volts, 0.000001);
        }
    }

    [TestMethod]
    public void VoltsToBar_ClampsToConfiguredRange()
    {
        var cases = new[]
        {
            (Volts: 0.0, ExpectedBar: 0.0),
            (Volts: 2.5, ExpectedBar: 5.0),
            (Volts: 5.0, ExpectedBar: 10.0),
            (Volts: 7.5, ExpectedBar: 10.0)
        };

        foreach (var testCase in cases)
        {
            var bar = PressureMath.VoltsToBar(testCase.Volts);
            Assert.AreEqual(testCase.ExpectedBar, bar, 0.000001);
        }
    }

    [TestMethod]
    public void RawToBar_ConvertsFullScaleValue()
    {
        var bar = PressureMath.RawToBar(1023);

        Assert.AreEqual(10.0, bar, 0.000001);
    }
}
