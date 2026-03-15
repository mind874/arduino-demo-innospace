using Microsoft.VisualStudio.TestTools.UnitTesting;
using PressureValveDashboard.Core.Services;

namespace PressureValveDashboard.Core.Tests;

[TestClass]
public sealed class RollingPressureBufferTests
{
    [TestMethod]
    public void Snapshot_DropsEntriesOlderThanTheWindow()
    {
        var buffer = new RollingPressureBuffer(TimeSpan.FromSeconds(10));
        var start = new DateTimeOffset(2026, 3, 15, 12, 0, 0, TimeSpan.Zero);

        buffer.Add(start, 1.0);
        buffer.Add(start.AddSeconds(5), 2.0);
        buffer.Add(start.AddSeconds(11), 3.0);

        var snapshot = buffer.Snapshot(start.AddSeconds(11));

        Assert.AreEqual(2, snapshot.Count);
        Assert.AreEqual(2.0, snapshot[0].PressureBar, 0.000001);
        Assert.AreEqual(3.0, snapshot[1].PressureBar, 0.000001);
    }
}
