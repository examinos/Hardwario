using FT260.Reports;
using HidSharp;
using System.Buffers.Binary;
using System.Collections.Concurrent;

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
    private readonly ConcurrentQueue<Ft260UartInterruptStatus> _pendingInterruptReports = new();

    private void SetFeature(ReadOnlySpan<byte> report)
    {
        int length = _stream!.Device.GetMaxFeatureReportLength();
        if (report.Length > length)
            throw new ArgumentOutOfRangeException(nameof(report));

        byte[] buffer = new byte[length];
        report.CopyTo(buffer);
        _stream.SetFeature(buffer);
    }

    private void GetFeature(byte[] report)
    {
        int length = _stream!.Device.GetMaxFeatureReportLength();
        if (report.Length > length)
            throw new ArgumentOutOfRangeException(nameof(report));

        byte[] buffer = new byte[length];
        report.CopyTo(buffer, 0);
        _stream.GetFeature(buffer);
        buffer.AsSpan(0, report.Length).CopyTo(report);
    }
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

    /// <summary>Sends a raw feature output report on the UART HID interface.</summary>
    public void SetFeatureReport(ReadOnlySpan<byte> report)
    {
        if (report.Length != Tf260Reports.HidReportSize || report[0] != (byte)Ft260ReportId.SystemStatus)
            throw new ArgumentException("Expected a 64-byte A1 feature output report.", nameof(report));

        lock (_writeSync)
        lock (_sync)
        {
            EnsureUartOpen();
            SetFeature(report);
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
            SetFeature(Tf260Reports.CreateSetUartModeReport(mode));
            _configuration = _configuration with { FlowControl = mode };
        }
    }

    /// <summary>Reads and decodes the A1 system-status feature report on the UART HID interface.</summary>
    public Ft260SystemStatus GetSystemStatus()
    {
        lock (_sync)
        {
            EnsureUartOpen();
            byte[] report = Tf260Reports.CreateSystemStatusReport();
            GetFeature(report);
            return Tf260Reports.ParseSystemStatus(report);
        }
    }

    /// <summary>Reads and decodes the E0 UART settings feature report.</summary>
    public Ft260UartSettings GetUartStatus()
    {
        lock (_sync)
        {
            EnsureUartOpen();
            byte[] report = Tf260Reports.CreateUartSettingsReport();
            GetFeature(report);
            return Tf260Reports.ParseUartSettings(report);
        }
    }

    /// <summary>Reads and decodes the E2 DCD and ring-indicator feature report.</summary>
    public Ft260UartDcdRiStatus GetModemStatus()
    {
        lock (_sync)
        {
            EnsureUartOpen();
            byte[] report = Tf260Reports.CreateUartDcdRiStatusReport();
            GetFeature(report);
            return Tf260Reports.ParseUartDcdRiStatus(report);
        }
    }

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
            if (report.Length == 0 || !Tf260Reports.IsKnownReportId(report[0]))
                throw new Ft260Exception("The FT260 returned an unknown or empty HID report.");
            return report;
        }
    }

    /// <summary>Writes a raw UART data report (F0-FE) to the UART HID interface.</summary>
    public void WriteRawReport(ReadOnlySpan<byte> report)
    {
        try
        {
            _ = Tf260Reports.ParseUartInputReport(report.ToArray());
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

    /// <summary>Dequeues a parsed B1 UART interrupt report received while reading UART data.</summary>
    public bool TryReadInterruptReport(out Ft260UartInterruptStatus? report) =>
        _pendingInterruptReports.TryDequeue(out report);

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
        SetFeature(Tf260Reports.CreateConfigureUartReport(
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
