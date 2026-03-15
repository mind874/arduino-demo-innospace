using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LiveChartsCore;
using LiveChartsCore.Defaults;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using PressureValveDashboard.App.Services;
using PressureValveDashboard.Core.Models;
using PressureValveDashboard.Core.Protocol;
using PressureValveDashboard.Core.Services;
using SkiaSharp;

namespace PressureValveDashboard.App.ViewModels;

public sealed class MainViewModel : ObservableObject, IAsyncDisposable
{
    private const string DefaultControllerName = "PressureValveController";
    private static readonly TimeSpan ChartWindow = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan ChartRefreshInterval = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan ValveCommandTimeout = TimeSpan.FromSeconds(2);

    private readonly RollingPressureBuffer _pressureBuffer = new(ChartWindow);
    private readonly ObservableCollection<string> _availablePorts = new();
    private readonly ObservableCollection<DateTimePoint> _chartValues = new();
    private readonly SerialDeviceService _serialDeviceService;
    private readonly FirmwareUpdateService _firmwareUpdateService;
    private readonly Dispatcher _dispatcher;
    private readonly object _telemetrySync = new();
    private readonly DispatcherTimer _portRefreshTimer;
    private readonly DispatcherTimer _chartRefreshTimer;
    private readonly Brush _connectedBrush = CreateBrush("#8AE0AE");
    private readonly Brush _disconnectedBrush = CreateBrush("#B9E8F7");
    private readonly Brush _openBrush = CreateBrush("#F6D84A");
    private readonly Brush _closedBrush = CreateBrush("#F4A7CB");

    private double _pressureBar;
    private double _pressureVolts;
    private int _rawAdc;
    private bool _isConnected;
    private bool _isValveOpen;
    private bool _isValveCommandPending;
    private bool _isBusy;
    private bool _isUpdatingFirmware;
    private string? _selectedPort;
    private string _statusMessage = "Select a COM port and connect to begin.";
    private string _firmwareVersion = string.Empty;
    private string _controllerName = DefaultControllerName;
    private DateTimeOffset? _lastTelemetryAt;
    private PressureTelemetry? _pendingTelemetry;
    private DateTimeOffset _pendingTelemetryAt;
    private bool _telemetryUiRefreshScheduled;
    private bool _chartRefreshPending;
    private bool? _requestedValveState;
    private CancellationTokenSource? _heartbeatLoopCts;
    private Task? _heartbeatLoopTask;
    private CancellationTokenSource? _valveCommandTimeoutCts;

    public MainViewModel(SerialDeviceService serialDeviceService, FirmwareUpdateService firmwareUpdateService)
    {
        _serialDeviceService = serialDeviceService;
        _firmwareUpdateService = firmwareUpdateService;
        _dispatcher = Application.Current.Dispatcher;

        AvailablePorts = new ReadOnlyObservableCollection<string>(_availablePorts);

        PressureSeries = new ISeries[]
        {
            new LineSeries<DateTimePoint>
            {
                Values = _chartValues,
                GeometrySize = 0,
                LineSmoothness = 0.3,
                Stroke = new SolidColorPaint(new SKColor(17, 103, 155), 3f),
                Fill = new SolidColorPaint(new SKColor(116, 222, 245, 54)),
                Name = "Pressure"
            }
        };

        XAxes = new Axis[]
        {
            new Axis
            {
                LabelsPaint = new SolidColorPaint(new SKColor(40, 92, 132)),
                SeparatorsPaint = new SolidColorPaint(new SKColor(17, 103, 155, 26)),
                TextSize = 11,
                Labeler = value => new DateTime((long)value).ToLocalTime().ToString("HH:mm:ss"),
                MinStep = TimeSpan.FromSeconds(1).Ticks,
                MinLimit = DateTime.Now.Add(-ChartWindow).Ticks,
                MaxLimit = DateTime.Now.Ticks
            }
        };

        YAxes = new Axis[]
        {
            new Axis
            {
                LabelsPaint = new SolidColorPaint(new SKColor(40, 92, 132)),
                SeparatorsPaint = new SolidColorPaint(new SKColor(17, 103, 155, 26)),
                TextSize = 11,
                MinLimit = 0,
                MaxLimit = 10,
                MinStep = 2,
                Labeler = value => $"{value:0.0}"
            }
        };

        ToggleConnectionCommand = new AsyncRelayCommand(ToggleConnectionAsync, CanToggleConnection);
        ToggleValveCommand = new AsyncRelayCommand<bool?>(ToggleValveAsync, _ => CanToggleValve());
        UpdateFirmwareCommand = new AsyncRelayCommand(UpdateFirmwareAsync, CanUpdateFirmware);

        _serialDeviceService.LineReceived += OnLineReceived;
        _serialDeviceService.ConnectionLost += OnConnectionLost;

        _portRefreshTimer = new DispatcherTimer(DispatcherPriority.Background, _dispatcher)
        {
            Interval = TimeSpan.FromSeconds(2)
        };
        _portRefreshTimer.Tick += (_, _) => RefreshPorts();
        _portRefreshTimer.Start();

        _chartRefreshTimer = new DispatcherTimer(DispatcherPriority.Background, _dispatcher)
        {
            Interval = ChartRefreshInterval
        };
        _chartRefreshTimer.Tick += OnChartRefreshTick;
        _chartRefreshTimer.Start();

        RefreshPorts();
    }

    public ReadOnlyObservableCollection<string> AvailablePorts { get; }

    public IEnumerable<ISeries> PressureSeries { get; }

    public Axis[] XAxes { get; }

    public Axis[] YAxes { get; }

    public AsyncRelayCommand ToggleConnectionCommand { get; }

    public AsyncRelayCommand<bool?> ToggleValveCommand { get; }

    public AsyncRelayCommand UpdateFirmwareCommand { get; }

    public string? SelectedPort
    {
        get => _selectedPort;
        set
        {
            if (SetProperty(ref _selectedPort, value))
            {
                NotifyCommandStateChanged();
            }
        }
    }

    public double PressureBar
    {
        get => _pressureBar;
        private set
        {
            if (SetProperty(ref _pressureBar, value))
            {
                OnPropertyChanged(nameof(PressureBarDisplay));
            }
        }
    }

    public double PressureVolts
    {
        get => _pressureVolts;
        private set
        {
            if (SetProperty(ref _pressureVolts, value))
            {
                OnPropertyChanged(nameof(PressureVoltsDisplay));
            }
        }
    }

    public int RawAdc
    {
        get => _rawAdc;
        private set
        {
            if (SetProperty(ref _rawAdc, value))
            {
                OnPropertyChanged(nameof(RawAdcDisplay));
            }
        }
    }

    public bool IsConnected
    {
        get => _isConnected;
        private set
        {
            if (SetProperty(ref _isConnected, value))
            {
                OnPropertyChanged(nameof(ConnectionStatusText));
                OnPropertyChanged(nameof(ConnectionStatusBrush));
                OnPropertyChanged(nameof(ConnectButtonText));
                NotifyCommandStateChanged();
            }
        }
    }

    public bool IsValveOpen
    {
        get => _isValveOpen;
        private set
        {
            if (SetProperty(ref _isValveOpen, value))
            {
                OnPropertyChanged(nameof(ValveStatusText));
                OnPropertyChanged(nameof(ValveStatusBrush));
                OnPropertyChanged(nameof(ValveToggleTitle));
                OnPropertyChanged(nameof(ValveToggleDescription));
                NotifyCommandStateChanged();
            }
        }
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                NotifyCommandStateChanged();
            }
        }
    }

    public bool IsValveCommandPending
    {
        get => _isValveCommandPending;
        private set
        {
            if (SetProperty(ref _isValveCommandPending, value))
            {
                NotifyCommandStateChanged();
            }
        }
    }

    public bool IsUpdatingFirmware
    {
        get => _isUpdatingFirmware;
        private set
        {
            if (SetProperty(ref _isUpdatingFirmware, value))
            {
                NotifyCommandStateChanged();
            }
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public string FirmwareVersion
    {
        get => _firmwareVersion;
        private set
        {
            if (SetProperty(ref _firmwareVersion, value))
            {
                OnPropertyChanged(nameof(FirmwareVersionDisplay));
            }
        }
    }

    public string ControllerName
    {
        get => _controllerName;
        private set => SetProperty(ref _controllerName, value);
    }

    public DateTimeOffset? LastTelemetryAt
    {
        get => _lastTelemetryAt;
        private set
        {
            if (SetProperty(ref _lastTelemetryAt, value))
            {
                OnPropertyChanged(nameof(LastTelemetryText));
            }
        }
    }

    public string PressureBarDisplay => $"{PressureBar:0.00} bar";

    public string PressureVoltsDisplay => $"{PressureVolts:0.000} V";

    public string RawAdcDisplay => $"ADC {RawAdc}";

    public string ConnectionStatusText => IsConnected ? "Connected" : "Disconnected";

    public Brush ConnectionStatusBrush => IsConnected ? _connectedBrush : _disconnectedBrush;

    public string ValveStatusText => IsValveOpen ? "Open" : "Closed";

    public Brush ValveStatusBrush => IsValveOpen ? _openBrush : _closedBrush;

    public string ValveToggleTitle => IsValveOpen ? "Valve Open" : "Valve Closed";

    public string ValveToggleDescription => IsValveOpen
        ? "Click to close the valve and de-energize the solenoid."
        : "Click to open the valve and energize the solenoid.";

    public string FirmwareVersionDisplay => string.IsNullOrWhiteSpace(FirmwareVersion) ? "Waiting for HELLO" : FirmwareVersion;

    public string ConnectButtonText => IsConnected ? "Disconnect" : "Connect";

    public string LastTelemetryText => LastTelemetryAt is null
        ? "Awaiting telemetry"
        : $"Updated {LastTelemetryAt.Value.LocalDateTime:HH:mm:ss}";

    public async ValueTask DisposeAsync()
    {
        _portRefreshTimer.Stop();
        _chartRefreshTimer.Stop();
        _serialDeviceService.LineReceived -= OnLineReceived;
        _serialDeviceService.ConnectionLost -= OnConnectionLost;

        await StopHeartbeatLoopAsync();

        if (_serialDeviceService.IsConnected)
        {
            await _serialDeviceService.DisconnectAsync(sendSafeOff: true, CancellationToken.None);
        }

        await _serialDeviceService.DisposeAsync();
    }

    private bool CanToggleConnection()
    {
        return !IsBusy && (IsConnected || !string.IsNullOrWhiteSpace(SelectedPort));
    }

    private bool CanToggleValve()
    {
        return !IsBusy && !IsUpdatingFirmware && !IsValveCommandPending && IsConnected;
    }

    private bool CanUpdateFirmware()
    {
        return !IsBusy && !string.IsNullOrWhiteSpace(SelectedPort);
    }

    private async Task ToggleConnectionAsync()
    {
        if (IsConnected)
        {
            await DisconnectAsync();
            return;
        }

        if (string.IsNullOrWhiteSpace(SelectedPort))
        {
            StatusMessage = "Select a COM port before connecting.";
            return;
        }

        IsBusy = true;
        StatusMessage = $"Connecting to {SelectedPort}...";

        try
        {
            await _serialDeviceService.ConnectAsync(SelectedPort, CancellationToken.None);
            IsConnected = true;
            ControllerName = DefaultControllerName;
            FirmwareVersion = string.Empty;
            StartHeartbeatLoop();

            await _serialDeviceService.SendAsync(DeviceCommands.Identify, CancellationToken.None);
            StatusMessage = $"Connected to {SelectedPort}. Waiting for controller identity...";
        }
        catch (Exception ex)
        {
            ApplyDisconnectedState($"Connection failed: {ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task DisconnectAsync()
    {
        IsBusy = true;
        StatusMessage = "Disconnecting and forcing safe/off...";

        try
        {
            await StopHeartbeatLoopAsync();
            await _serialDeviceService.DisconnectAsync(sendSafeOff: true, CancellationToken.None);
            ApplyDisconnectedState("Disconnected. Valve returned to safe/off.");
        }
        catch (Exception ex)
        {
            ApplyDisconnectedState($"Disconnect completed with a warning: {ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task ToggleValveAsync(bool? requestedState)
    {
        var shouldOpen = requestedState ?? !IsValveOpen;

        if (shouldOpen == IsValveOpen)
        {
            return;
        }

        _requestedValveState = shouldOpen;
        IsValveCommandPending = true;
        StartValveCommandTimeout();
        OnPropertyChanged(nameof(IsValveOpen));

        if (!shouldOpen)
        {
            await SendValveCommandAsync(DeviceCommands.ValveClose, "Closing valve...");
            return;
        }

        await SendValveCommandAsync(DeviceCommands.ValveOpen, "Opening valve...");
    }

    private async Task UpdateFirmwareAsync()
    {
        if (string.IsNullOrWhiteSpace(SelectedPort))
        {
            StatusMessage = "Select a COM port before updating firmware.";
            return;
        }

        IsBusy = true;
        IsUpdatingFirmware = true;
        StatusMessage = "Preparing firmware update...";

        try
        {
            if (_serialDeviceService.IsConnected)
            {
                await _serialDeviceService.DisconnectAsync(sendSafeOff: true, CancellationToken.None);
                ApplyDisconnectedState("Disconnected for firmware update. Flashing the Arduino now...");
            }

            var result = await _firmwareUpdateService.UpdateFirmwareAsync(SelectedPort, CancellationToken.None);
            StatusMessage = result.Success
                ? result.Message
                : $"{result.Message}{FormatOutputSuffix(result.Output)}";

            if (result.Success)
            {
                FirmwareVersion = "Reconnect to verify";
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Firmware update failed: {ex.Message}";
        }
        finally
        {
            IsUpdatingFirmware = false;
            IsBusy = false;
        }
    }

    private async Task SendValveCommandAsync(string command, string statusText)
    {
        if (!_serialDeviceService.IsConnected)
        {
            ResetPendingValveRequest();
            StatusMessage = "Connect to the Arduino before controlling the valve.";
            return;
        }

        try
        {
            StatusMessage = statusText;
            await _serialDeviceService.SendAsync(command, CancellationToken.None);
        }
        catch (Exception ex)
        {
            ResetPendingValveRequest();
            StatusMessage = $"Valve command failed: {ex.Message}";
        }
    }

    private void RefreshPorts()
    {
        var ports = _serialDeviceService.GetAvailablePorts();
        var selectedPort = SelectedPort;

        _availablePorts.Clear();
        foreach (var port in ports)
        {
            _availablePorts.Add(port);
        }

        if (selectedPort is not null && ports.Contains(selectedPort, StringComparer.OrdinalIgnoreCase))
        {
            SelectedPort = selectedPort;
        }
        else if (!IsConnected)
        {
            SelectedPort = ports.FirstOrDefault();
        }
    }

    private void OnLineReceived(object? sender, string line)
    {
        if (!ProtocolMessageParser.TryParse(line, out var message) || message is null)
        {
            _ = _dispatcher.InvokeAsync(
                () => StatusMessage = $"Ignoring unrecognized line: {line}",
                DispatcherPriority.Background);
            return;
        }

        if (message is TelemetryMessage telemetry)
        {
            BufferTelemetry(telemetry.Telemetry);
            return;
        }

        _ = _dispatcher.InvokeAsync(
            () => ProcessIncomingMessage(message),
            DispatcherPriority.Background);
    }

    private void OnConnectionLost(object? sender, string message)
    {
        _ = _dispatcher.InvokeAsync(() =>
        {
            ApplyDisconnectedState($"Connection lost: {message}. Firmware will force the valve safe/off.");
        });
    }

    private void BufferTelemetry(PressureTelemetry telemetry)
    {
        var telemetryAt = DateTimeOffset.Now;
        _pressureBuffer.Add(telemetryAt, telemetry.PressureBar);

        var shouldScheduleUiRefresh = false;

        lock (_telemetrySync)
        {
            _pendingTelemetry = telemetry;
            _pendingTelemetryAt = telemetryAt;

            if (!_telemetryUiRefreshScheduled)
            {
                _telemetryUiRefreshScheduled = true;
                shouldScheduleUiRefresh = true;
            }

            _chartRefreshPending = true;
        }

        if (shouldScheduleUiRefresh)
        {
            _ = _dispatcher.InvokeAsync(FlushPendingTelemetryToUi, DispatcherPriority.Background);
        }
    }

    private void FlushPendingTelemetryToUi()
    {
        PressureTelemetry? telemetry;
        DateTimeOffset telemetryAt;

        lock (_telemetrySync)
        {
            telemetry = _pendingTelemetry;
            telemetryAt = _pendingTelemetryAt;
            _telemetryUiRefreshScheduled = false;
        }

        if (telemetry is null)
        {
            return;
        }

        PressureBar = telemetry.PressureBar;
        PressureVolts = telemetry.Volts;
        RawAdc = telemetry.RawAdc;
        LastTelemetryAt = telemetryAt;
        IsValveOpen = telemetry.ValveOpen;

        if (_requestedValveState.HasValue && telemetry.ValveOpen == _requestedValveState.Value)
        {
            ResetPendingValveRequest();
        }
    }

    private void ProcessIncomingMessage(ProtocolMessage message)
    {
        switch (message)
        {
            case HelloMessage hello:
                ResetPendingValveRequest();
                IsValveOpen = false;
                ControllerName = hello.Identity.ControllerName;
                FirmwareVersion = hello.Identity.FirmwareVersion;
                StatusMessage = $"{hello.Identity.ControllerName} ready on {SelectedPort}. Valve returned to safe/off.";
                break;

            case AcknowledgementMessage acknowledgement:
                HandleAcknowledgement(acknowledgement.Acknowledgement.Domain, acknowledgement.Acknowledgement.Command);
                break;

            case ErrorMessage error:
                StatusMessage = $"Device error: {error.Error.Message}";
                break;
        }
    }

    private void HandleAcknowledgement(string domain, string command)
    {
        if (!domain.Equals("VALVE", StringComparison.OrdinalIgnoreCase))
        {
            StatusMessage = $"ACK received: {domain} {command}";
            return;
        }

        switch (command.ToUpperInvariant())
        {
            case "OPEN":
                IsValveOpen = true;
                ResetPendingValveRequest();
                StatusMessage = "Valve open command acknowledged.";
                break;

            case "CLOSE":
                IsValveOpen = false;
                ResetPendingValveRequest();
                StatusMessage = "Valve close command acknowledged.";
                break;

            case "SAFE_OFF":
                IsValveOpen = false;
                ResetPendingValveRequest();
                StatusMessage = "Valve forced to safe/off.";
                break;

            default:
                StatusMessage = $"ACK received: VALVE {command}";
                break;
        }
    }

    private void OnChartRefreshTick(object? sender, EventArgs e)
    {
        var now = DateTimeOffset.Now;
        var shouldRefresh = _chartValues.Count > 0;

        lock (_telemetrySync)
        {
            if (_chartRefreshPending)
            {
                _chartRefreshPending = false;
                shouldRefresh = true;
            }
        }

        if (!shouldRefresh)
        {
            return;
        }

        RenderChart(now);
    }

    private void RenderChart(DateTimeOffset now)
    {
        var snapshot = _pressureBuffer.Snapshot(now);

        _chartValues.Clear();
        foreach (var reading in snapshot)
        {
            _chartValues.Add(new DateTimePoint(reading.Timestamp.LocalDateTime, reading.PressureBar));
        }

        XAxes[0].MinLimit = now.Add(-ChartWindow).Ticks;
        XAxes[0].MaxLimit = now.Ticks;
        OnPropertyChanged(nameof(XAxes));
    }

    private void ApplyDisconnectedState(string statusMessage)
    {
        CancelHeartbeatLoop();

        lock (_telemetrySync)
        {
            _pendingTelemetry = null;
            _telemetryUiRefreshScheduled = false;
        }

        ResetPendingValveRequest();
        IsConnected = false;
        IsValveOpen = false;
        StatusMessage = statusMessage;
    }

    private void NotifyCommandStateChanged()
    {
        ToggleConnectionCommand.NotifyCanExecuteChanged();
        ToggleValveCommand.NotifyCanExecuteChanged();
        UpdateFirmwareCommand.NotifyCanExecuteChanged();
    }

    private void ResetPendingValveRequest()
    {
        CancelValveCommandTimeout();
        _requestedValveState = null;
        IsValveCommandPending = false;
    }

    private void StartHeartbeatLoop()
    {
        CancelHeartbeatLoop();

        var cts = new CancellationTokenSource();
        _heartbeatLoopCts = cts;
        _heartbeatLoopTask = RunHeartbeatLoopAsync(cts.Token);
    }

    private void CancelHeartbeatLoop()
    {
        _heartbeatLoopCts?.Cancel();
        _heartbeatLoopCts?.Dispose();
        _heartbeatLoopCts = null;
    }

    private async Task StopHeartbeatLoopAsync()
    {
        var heartbeatTask = _heartbeatLoopTask;
        CancelHeartbeatLoop();
        _heartbeatLoopTask = null;

        if (heartbeatTask is null)
        {
            return;
        }

        try
        {
            await heartbeatTask;
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task RunHeartbeatLoopAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(500));

        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                if (!_serialDeviceService.IsConnected)
                {
                    break;
                }

                try
                {
                    await _serialDeviceService.SendAsync(DeviceCommands.Ping, cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _ = _dispatcher.InvokeAsync(
                        () => ApplyDisconnectedState($"Heartbeat failed: {ex.Message}"),
                        DispatcherPriority.Background);
                    break;
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    private void StartValveCommandTimeout()
    {
        CancelValveCommandTimeout();

        var expectedValveState = _requestedValveState;
        var cts = new CancellationTokenSource();
        _valveCommandTimeoutCts = cts;
        _ = MonitorValveCommandTimeoutAsync(expectedValveState, cts.Token);
    }

    private void CancelValveCommandTimeout()
    {
        _valveCommandTimeoutCts?.Cancel();
        _valveCommandTimeoutCts?.Dispose();
        _valveCommandTimeoutCts = null;
    }

    private async Task MonitorValveCommandTimeoutAsync(bool? expectedValveState, CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(ValveCommandTimeout, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        _ = _dispatcher.InvokeAsync(() =>
        {
            if (!IsValveCommandPending || _requestedValveState != expectedValveState)
            {
                return;
            }

            ResetPendingValveRequest();
            OnPropertyChanged(nameof(IsValveOpen));
            StatusMessage = "Valve command timed out. The Arduino did not confirm the state change.";
        }, DispatcherPriority.Background);
    }

    private static Brush CreateBrush(string hex)
    {
        var color = (Color)ColorConverter.ConvertFromString(hex)!;
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static string FormatOutputSuffix(string output)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return string.Empty;
        }

        var summary = output
            .Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Take(2)
            .ToArray();

        return summary.Length == 0 ? string.Empty : $" Details: {string.Join(" | ", summary)}";
    }
}
