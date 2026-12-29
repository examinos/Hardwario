using FT260.Interfaces;
using FT260.Reports;
using FT260.Types;
using System.Collections.Concurrent;

namespace FT260;

/// <summary>UART operations for an FT260 device.</summary>
public sealed partial class Ft260Uart : IFt260Uart
{
    private readonly Ft260HidTransport _transport;
    private readonly object _readSync = new();
    private readonly object _writeSync = new();
    private byte[] _bufferedReadData = [];
    private int _bufferedReadOffset;
    private readonly ConcurrentQueue<Ft260UartInterruptStatus> _pendingInterruptReports = new();
    private Ft260UartConfiguration _configuration;

    internal Ft260Uart(Ft260HidTransport transport, Ft260UartConfiguration configuration)
    {
        ValidateUartConfiguration(configuration);
        _transport = transport;
        _configuration = configuration;
    }

    public Ft260UartConfiguration Configuration
    {
        get
        {
            lock (_transport.Sync)
                return _configuration;
        }
    }

    internal void SetTimeout(int timeoutMs) => _transport.TimeoutMs = timeoutMs;

    internal void Open()
    {
        _transport.Open();
        try
        {
            lock (_transport.Sync)
                ApplyUartConfiguration(_configuration);
        }
        catch
        {
            _transport.Close();
            throw;
        }
    }

    internal void Close()
    {
        lock (_readSync)
        lock (_writeSync)
        {
            _bufferedReadData = [];
            _bufferedReadOffset = 0;
            _pendingInterruptReports.Clear();
            _transport.Close();
        }
    }

    public void SetUartMode(Ft260UartFlowControl mode)
    {
        if (!Enum.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unsupported FT260 UART mode.");

        lock (_writeSync)
        lock (_transport.Sync)
        {
            _transport.SetFeature(Ft260Reports.CreateSetUartModeReport(mode));
            _configuration = _configuration with { FlowControl = mode };
        }
    }

    public void Configure(Ft260UartConfiguration configuration)
    {
        ValidateUartConfiguration(configuration);
        lock (_writeSync)
        lock (_transport.Sync)
        {
            ApplyUartConfiguration(configuration);
            _configuration = configuration;
        }
    }

    private void ApplyUartConfiguration(Ft260UartConfiguration configuration)
    {
        _transport.SetFeature(Ft260Reports.CreateConfigureUartReport(
            configuration.FlowControl,
            configuration.BaudRate,
            configuration.DataBits,
            configuration.Parity,
            configuration.StopBits,
            false));
    }

    private static void ValidateUartConfiguration(Ft260UartConfiguration configuration)
    {
        ArgumentOutOfRangeException.ThrowIfZero(configuration.BaudRate);
        if (!Enum.IsDefined(configuration.FlowControl))
            throw new ArgumentOutOfRangeException(nameof(configuration.FlowControl));
        if (!Enum.IsDefined(configuration.DataBits))
            throw new ArgumentOutOfRangeException(nameof(configuration.DataBits));
        if (!Enum.IsDefined(configuration.Parity))
            throw new ArgumentOutOfRangeException(nameof(configuration.Parity));
        if (!Enum.IsDefined(configuration.StopBits))
            throw new ArgumentOutOfRangeException(nameof(configuration.StopBits));
    }
}
