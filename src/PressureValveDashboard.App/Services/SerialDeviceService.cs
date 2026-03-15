using System.IO.Ports;
using System.Text;
using PressureValveDashboard.Core.Protocol;

namespace PressureValveDashboard.App.Services;

public sealed class SerialDeviceService : IAsyncDisposable
{
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private CancellationTokenSource? _readerCts;
    private Task? _readerTask;
    private SerialPort? _serialPort;
    private int _disconnecting;

    public event EventHandler<string>? LineReceived;

    public event EventHandler<string>? ConnectionLost;

    public bool IsConnected => _serialPort?.IsOpen == true;

    public IReadOnlyList<string> GetAvailablePorts()
    {
        return SerialPort.GetPortNames()
            .OrderBy(static port => port, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public async Task ConnectAsync(string portName, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(portName))
        {
            throw new ArgumentException("A valid COM port is required.", nameof(portName));
        }

        if (IsConnected)
        {
            await DisconnectAsync(sendSafeOff: false, CancellationToken.None);
        }

        var serialPort = new SerialPort(portName, 115200, Parity.None, 8, StopBits.One)
        {
            Handshake = Handshake.None,
            DtrEnable = true,
            RtsEnable = false,
            NewLine = "\n",
            ReadTimeout = 500,
            WriteTimeout = 1000,
            Encoding = Encoding.ASCII
        };

        serialPort.Open();
        await Task.Delay(TimeSpan.FromMilliseconds(1500), cancellationToken);
        serialPort.DiscardInBuffer();
        serialPort.DiscardOutBuffer();

        _serialPort = serialPort;
        _readerCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _readerTask = Task.Run(() => ReadLoopAsync(serialPort, _readerCts.Token), CancellationToken.None);
    }

    public async Task SendAsync(string command, CancellationToken cancellationToken)
    {
        var serialPort = _serialPort;
        if (serialPort is null || !serialPort.IsOpen)
        {
            throw new InvalidOperationException("The Arduino is not connected.");
        }

        await _writeLock.WaitAsync(cancellationToken);
        try
        {
            serialPort.WriteLine(command);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task DisconnectAsync(bool sendSafeOff, CancellationToken cancellationToken)
    {
        Interlocked.Exchange(ref _disconnecting, 1);

        try
        {
            if (sendSafeOff && IsConnected)
            {
                try
                {
                    await SendAsync(DeviceCommands.ValveSafeOff, cancellationToken);
                    await Task.Delay(150, cancellationToken);
                }
                catch
                {
                    // Best effort only. The firmware heartbeat handles the fallback path.
                }
            }

            if (_readerCts is not null)
            {
                _readerCts.Cancel();
            }

            if (_readerTask is not null)
            {
                try
                {
                    await _readerTask;
                }
                catch
                {
                    // The port may be closed while the read loop is blocked.
                }
            }

            CloseAndDisposePort();
        }
        finally
        {
            _readerTask = null;
            _readerCts?.Dispose();
            _readerCts = null;
            Interlocked.Exchange(ref _disconnecting, 0);
        }
    }

    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync(sendSafeOff: false, CancellationToken.None);
        _writeLock.Dispose();
    }

    private async Task ReadLoopAsync(SerialPort serialPort, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                var line = serialPort.ReadLine();

                if (!string.IsNullOrWhiteSpace(line))
                {
                    LineReceived?.Invoke(this, line.Trim());
                }
            }
            catch (TimeoutException)
            {
                await Task.Yield();
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (InvalidOperationException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                if (cancellationToken.IsCancellationRequested || Interlocked.CompareExchange(ref _disconnecting, 0, 0) == 1)
                {
                    break;
                }

                ConnectionLost?.Invoke(this, ex.Message);
                CloseAndDisposePort();
                break;
            }
        }
    }

    private void CloseAndDisposePort()
    {
        if (_serialPort is null)
        {
            return;
        }

        try
        {
            if (_serialPort.IsOpen)
            {
                _serialPort.Close();
            }
        }
        finally
        {
            _serialPort.Dispose();
            _serialPort = null;
        }
    }
}
