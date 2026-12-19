using System.Buffers.Binary;
using System.Collections.Concurrent;
using HidSharp;

namespace FT260;

/// <summary>
/// UART transport for the FT260's separate USB HID UART interface (interface 1).
/// Owns its HID stream and can be used alongside an <see cref="Ft260"/> I2C interface.
/// The Bridge Module routes this single UART to its UART pin headers; it does not provide
/// independent UART ports or UART address handling.
/// </summary>
public sealed partial class Ft260Uart : IFt260Uart
{
    private readonly HidDevice _device;
    private readonly object _sync = new();
    private readonly object _readSync = new();
    private readonly object _writeSync = new();
    private HidStream? _stream;
    private byte[] _bufferedReadData = [];
    private int _bufferedReadOffset;
    private readonly ConcurrentQueue<byte[]> _pendingInterruptReports = new();
    private int _timeoutMs = 1000;
    private Ft260UartConfiguration _configuration;

    /// <summary>Opens the UART HID interface for the first matching FT260.</summary>
    public Ft260Uart(
        int vendorId = Ft260.DefaultVid,
        int productId = Ft260.DefaultPid,
        Ft260UartConfiguration? configuration = null)
        : this(FindUartDevice(vendorId, productId), configuration)
    {
    }

    /// <summary>Creates a UART driver for a specific FT260 UART HID interface.</summary>
    /// <param name="device">The FT260 USB HID UART interface, normally interface 1.</param>
    /// <param name="configuration">Initial UART settings, or the default 115200 8N1 format.</param>
    public Ft260Uart(HidDevice device, Ft260UartConfiguration? configuration = null)
    {
        _device = device ?? throw new ArgumentNullException(nameof(device));
        _configuration = configuration ?? Ft260UartConfiguration.Default;
        ValidateUartConfiguration(_configuration);
    }

    /// <summary>Read/write timeout in milliseconds. Defaults to 1000.</summary>
    public int TimeoutMs
    {
        get
        {
            lock (_sync)
                return _timeoutMs;
        }
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            lock (_sync)
            {
                _timeoutMs = value;
                if (_stream != null)
                {
                    _stream.ReadTimeout = value;
                    _stream.WriteTimeout = value;
                }
            }
        }
    }

    /// <summary>The settings to apply on open, or most recently applied successfully.</summary>
    public Ft260UartConfiguration Configuration
    {
        get
        {
            lock (_sync)
                return _configuration;
        }
    }

    /// <summary>Opens the HID interface and applies the configured UART format.</summary>
    /// <exception cref="InvalidOperationException">The UART HID interface cannot be opened.</exception>
    /// <exception cref="IOException">The HID transport fails while opening or configuring.</exception>
    public void Open()
    {
        lock (_sync)
        {
            if (_stream != null)
                return;

            var openConfiguration = new OpenConfiguration();
            openConfiguration.SetOption(OpenOption.Exclusive, true);

            if (!_device.TryOpen(openConfiguration, out _stream))
                throw new InvalidOperationException("FT260 UART interface could not be opened.");

            try
            {
                _stream.ReadTimeout = _timeoutMs;
                ApplyUartConfiguration(_configuration);
            }
            catch
            {
                _stream?.Dispose();
                _stream = null;
                throw;
            }
        }
    }

    /// <summary>Closes the UART HID interface.</summary>
    public void Close()
    {
        lock (_readSync)
        lock (_writeSync)
        lock (_sync)
        {
            _stream?.Dispose();
            _stream = null;
            _bufferedReadData = [];
            _bufferedReadOffset = 0;
            _pendingInterruptReports.Clear();
        }
    }

    /// <summary>Closes the UART HID interface.</summary>
    public void Dispose() => Close();

    /// <summary>Reads a feature report by its FT260 report ID from the UART HID interface.</summary>
    public byte[] GetFeatureReport(Ft260ReportId reportId)
    {
        if (reportId is not (Ft260ReportId.SystemSetting or Ft260ReportId.UartStatus or Ft260ReportId.UartRiDcdStatus))
            throw new ArgumentOutOfRangeException(nameof(reportId), reportId, "This report is not a feature input on the UART interface.");

        lock (_sync)
        {
            EnsureUartOpen();
            byte[] report = new byte[Ft260ReportProtocol.HidReportSize];
            report[0] = (byte)reportId;
            _stream!.GetFeature(report);
            if (report[0] != (byte)reportId)
                throw new Ft260Exception($"Unexpected FT260 feature report 0x{report[0]:X2}; expected 0x{(byte)reportId:X2}.");
            return report;
        }
    }

    /// <summary>Sends a raw feature output report on the UART HID interface.</summary>
    public void SetFeatureReport(ReadOnlySpan<byte> report)
    {
        if (report.Length != Ft260ReportProtocol.HidReportSize || report[0] != (byte)Ft260ReportId.SystemSetting)
            throw new ArgumentException("Expected a 64-byte A1 feature output report.", nameof(report));

        lock (_writeSync)
        lock (_sync)
        {
            EnsureUartOpen();
            _stream!.SetFeature(report.ToArray());
        }
    }

    /// <summary>Sends a documented A1 System Setting request on the UART HID interface.</summary>
    public void SetSystemRequest(Ft260SystemRequest request, ReadOnlySpan<byte> parameters)
    {
        byte[] report = Ft260ReportProtocol.BuildSystemRequest(request, parameters);
        lock (_writeSync)
        lock (_sync)
        {
            EnsureUartOpen();
            _stream!.SetFeature(report);
        }
    }

    /// <summary>Sets the UART mode using the A1 request 0x03 described in AN_394 §4.4.5.</summary>
    /// <param name="mode">Disabled (UART pins become GPIO), RTS/CTS, DTR/DSR, XON/XOFF, or no flow control.</param>
    public void SetMode(Ft260UartFlowControl mode)
    {
        if (!Enum.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unsupported FT260 UART mode.");

        lock (_writeSync)
        lock (_sync)
        {
            EnsureUartOpen();
            Span<byte> parameters = stackalloc byte[] { (byte)mode };
            _stream!.SetFeature(Ft260ReportProtocol.BuildSystemRequest(Ft260SystemRequest.SetUartMode, parameters));
            _configuration = _configuration with { FlowControl = mode };
        }
    }

    /// <summary>Reads and decodes the A1 system-status feature report on the UART HID interface.</summary>
    public Ft260SystemStatus GetSystemStatus() =>
        Ft260ReportProtocol.ParseSystemStatus(GetFeatureReport(Ft260ReportId.SystemSetting));

    /// <summary>Reads and decodes the UART configuration feature report E0.</summary>
    public Ft260UartStatus GetUartStatus() =>
        Ft260ReportProtocol.ParseUartStatus(GetFeatureReport(Ft260ReportId.UartStatus));

    /// <summary>Reads the DCD and ring-indicator state from feature report E2.</summary>
    public Ft260UartModemStatus GetModemStatus() =>
        Ft260ReportProtocol.ParseUartModemStatus(GetFeatureReport(Ft260ReportId.UartRiDcdStatus));

    /// <summary>Reads the next raw input report on the UART HID interface.</summary>
    /// <remarks>This consumes the next report, including UART data or interrupt reports.</remarks>
    public byte[] ReadRawReport()
    {
        lock (_readSync)
        {
            HidStream stream;
            lock (_sync)
            {
                EnsureUartOpen();
                stream = _stream!;
            }

            byte[] report = stream.Read();
            if (report.Length == 0 || !Ft260ReportProtocol.IsKnownReportId(report[0]))
                throw new Ft260Exception("The FT260 returned an unknown or empty HID report.");
            return report;
        }
    }

    /// <summary>Writes a raw UART data report (F0-FE) to the UART HID interface.</summary>
    public void WriteRawReport(ReadOnlySpan<byte> report)
    {
        try
        {
            _ = Ft260ReportProtocol.ParseUartDataReport(report);
        }
        catch (Ft260Exception exception)
        {
            throw new ArgumentException(exception.Message, nameof(report), exception);
        }

        lock (_writeSync)
        {
            HidStream stream;
            lock (_sync)
            {
                EnsureUartOpen();
                stream = _stream!;
            }

            byte[] copy = report.ToArray();
            stream.Write(copy, 0, copy.Length);
        }
    }

    /// <summary>Dequeues a B1 UART interrupt report received while reading UART data.</summary>
    public bool TryReadInterruptReport(out byte[] report)
    {
        if (_pendingInterruptReports.TryDequeue(out byte[]? pending))
        {
            report = pending;
            return true;
        }

        report = [];
        return false;
    }

    /// <summary>Applies UART baud, frame format, and flow-control settings.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The configuration contains an unsupported field value.</exception>
    /// <exception cref="InvalidOperationException">The UART interface is not open.</exception>
    /// <exception cref="IOException">The HID transport fails while applying settings.</exception>
    public void Configure(Ft260UartConfiguration configuration)
    {
        ValidateUartConfiguration(configuration);
        lock (_writeSync)
        lock (_sync)
        {
            EnsureUartOpen();
            ApplyUartConfiguration(configuration);
            _configuration = configuration;
        }
    }

    private void ApplyUartConfiguration(Ft260UartConfiguration configuration)
    {
        Span<byte> parameters = stackalloc byte[9];
        parameters[0] = (byte)configuration.FlowControl;
        BinaryPrimitives.WriteUInt32LittleEndian(parameters.Slice(1, sizeof(uint)), configuration.BaudRate);
        parameters[5] = (byte)configuration.DataBits;
        parameters[6] = (byte)configuration.Parity;
        parameters[7] = (byte)configuration.StopBits;
        parameters[8] = 0;
        _stream!.SetFeature(Ft260ReportProtocol.BuildSystemRequest(Ft260SystemRequest.ConfigureUart, parameters));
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

    private void EnsureUartOpen()
    {
        if (_stream == null)
            throw new InvalidOperationException("FT260 UART interface is not open.");
    }

    private static HidDevice FindUartDevice(int vendorId, int productId)
    {
        HidDevice[] devices = DeviceList.Local
            .GetHidDevices(vendorId, productId)
            .Where(device => device.DevicePath.Contains("mi_01", StringComparison.OrdinalIgnoreCase))
            .ToArray();

        if (devices.Length == 0)
            throw new InvalidOperationException($"FT260 UART interface {vendorId:X4}:{productId:X4} was not found.");
        if (devices.Length > 1)
            throw new InvalidOperationException($"Multiple FT260 UART interfaces {vendorId:X4}:{productId:X4} were found; select a specific HID interface.");
        return devices[0];
    }
}
