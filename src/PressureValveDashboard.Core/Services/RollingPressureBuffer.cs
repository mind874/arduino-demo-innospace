using PressureValveDashboard.Core.Models;

namespace PressureValveDashboard.Core.Services;

public sealed class RollingPressureBuffer
{
    private readonly object _sync = new();
    private readonly TimeSpan _window;
    private readonly Queue<PressureReading> _readings = new();

    public RollingPressureBuffer(TimeSpan window)
    {
        if (window <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(window), "Window must be positive.");
        }

        _window = window;
    }

    public IReadOnlyList<PressureReading> Add(DateTimeOffset timestamp, double pressureBar)
    {
        lock (_sync)
        {
            _readings.Enqueue(new PressureReading(timestamp, pressureBar));
            Trim(timestamp);
            return _readings.ToArray();
        }
    }

    public IReadOnlyList<PressureReading> Snapshot(DateTimeOffset now)
    {
        lock (_sync)
        {
            Trim(now);
            return _readings.ToArray();
        }
    }

    private void Trim(DateTimeOffset now)
    {
        while (_readings.Count > 0 && now - _readings.Peek().Timestamp > _window)
        {
            _readings.Dequeue();
        }
    }
}
