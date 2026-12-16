using System.Buffers.Binary;
using HidSharp;

namespace FT260;

/// <summary>
/// UART transport for the FT260's separate USB HID UART interface (interface 1).
/// Owns its HID stream and can be used alongside an <see cref="Ft260"/> I2C interface.
/// The Bridge Module routes this single UART to its UART pin headers; it does not provide
/// independent UART ports or UART address handling.
/// </summary>
public sealed class Ft260Uart : IDisposable
{
    private const byte ReportSystemSetting = 0xA1;
    private const byte ReportUartDataMin = 0xF0;
    private const byte ReportUartDataMax = 0xFE;
    private const byte ReportUartInterruptStatus = 0xB1;
    private const byte ConfigureUartCommand = 0x41;
    private const byte SetUartBreakCommand = 0x46;
    private const int MaximumPayloadLength = 60;

    private readonly HidDevice _device;
    private readonly object _sync = new();
    private readonly object _readSync = new();
    private readonly object _writeSync = new();
    private HidStream? _stream;
    private byte[] _pendingRead = [];
    private int _pendingReadOffset;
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
        ValidateConfiguration(_configuration);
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
                ApplyConfiguration(_configuration);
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
            _pendingRead = [];
            _pendingReadOffset = 0;
        }
    }

    /// <summary>Closes the UART HID interface.</summary>
    public void Dispose() => Close();

    /// <summary>Applies UART baud, frame format, and flow-control settings.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The configuration contains an unsupported field value.</exception>
    /// <exception cref="InvalidOperationException">The UART interface is not open.</exception>
    /// <exception cref="IOException">The HID transport fails while applying settings.</exception>
    public void Configure(Ft260UartConfiguration configuration)
    {
        ValidateConfiguration(configuration);
        lock (_writeSync)
        lock (_sync)
        {
            EnsureOpen();
            ApplyConfiguration(configuration);
            _configuration = configuration;
        }
    }

    /// <summary>Writes all supplied bytes, split into FT260 UART reports of at most 60 bytes.</summary>
    /// <param name="data">Bytes to transmit; an empty payload is a no-op.</param>
    /// <exception cref="InvalidOperationException">The UART interface is not open.</exception>
    /// <exception cref="IOException">The HID transport fails while transmitting.</exception>
    public void Write(ReadOnlySpan<byte> data)
    {
        lock (_writeSync)
        {
            HidStream stream;
            lock (_sync)
            {
                EnsureOpen();
                stream = _stream!;
            }

            int offset = 0;
            while (offset < data.Length)
            {
                int count = Math.Min(MaximumPayloadLength, data.Length - offset);
                byte[] report = new byte[count + 2];
                report[0] = GetDataReportId(count);
                report[1] = checked((byte)count);
                data.Slice(offset, count).CopyTo(report.AsSpan(2));
                stream.Write(report, 0, report.Length);
                offset += count;
            }
        }
    }

    /// <summary>
    /// Reads up to <paramref name="buffer"/>. Waits for at least one UART report when no buffered
    /// data is available, then returns any remaining bytes from that report on subsequent calls.
    /// </summary>
    /// <param name="buffer">Destination for received bytes; an empty buffer returns zero.</param>
    /// <returns>The number of bytes copied.</returns>
    /// <exception cref="InvalidOperationException">The UART interface is not open.</exception>
    /// <exception cref="TimeoutException">No UART report arrives before <see cref="TimeoutMs"/>.</exception>
    /// <exception cref="Ft260Exception">The FT260 returns a malformed UART report.</exception>
    /// <exception cref="IOException">The HID transport fails while receiving.</exception>
    public int Read(Span<byte> buffer)
    {
        if (buffer.IsEmpty)
            return 0;

        lock (_readSync)
        {
            HidStream stream;
            lock (_sync)
            {
                EnsureOpen();
                stream = _stream!;
            }

            if (_pendingReadOffset >= _pendingRead.Length)
                ReadNextReport(stream);

            int count = Math.Min(buffer.Length, _pendingRead.Length - _pendingReadOffset);
            _pendingRead.AsSpan(_pendingReadOffset, count).CopyTo(buffer);
            _pendingReadOffset += count;
            return count;
        }
    }

    /// <summary>Sets or clears the UART break condition.</summary>
    public void SetBreak(bool enabled)
    {
        lock (_writeSync)
        lock (_sync)
        {
            EnsureOpen();
            byte[] report = new byte[64];
            report[0] = ReportSystemSetting;
            report[1] = SetUartBreakCommand;
            report[2] = enabled ? (byte)1 : (byte)0;
            _stream!.SetFeature(report);
        }
    }

    private void ApplyConfiguration(Ft260UartConfiguration configuration)
    {
        byte[] report = new byte[64];
        report[0] = ReportSystemSetting;
        report[1] = ConfigureUartCommand;
        report[2] = (byte)configuration.FlowControl;
        BinaryPrimitives.WriteUInt32LittleEndian(report.AsSpan(3, sizeof(uint)), configuration.BaudRate);
        report[7] = (byte)configuration.DataBits;
        report[8] = (byte)configuration.Parity;
        report[9] = (byte)configuration.StopBits;
        report[10] = 0;
        _stream!.SetFeature(report);
    }

    private void ReadNextReport(HidStream stream)
    {
        while (true)
        {
            byte[] report = stream.Read();
            if (report.Length < 2)
                throw InvalidInputReport("Report is shorter than its header.");

            if (report[0] == ReportUartInterruptStatus)
                continue;

            if (report[0] is < ReportUartDataMin or > ReportUartDataMax)
                throw InvalidInputReport($"Unexpected report ID 0x{report[0]:X2}.");

            int payloadLength = report[1];
            int reportCapacity = (report[0] - ReportUartDataMin + 1) * 4;
            if (payloadLength is < 1 or > MaximumPayloadLength ||
                payloadLength > reportCapacity ||
                report.Length < payloadLength + 2)
            {
                throw InvalidInputReport($"Invalid UART payload length {payloadLength}.");
            }

            _pendingRead = report.AsSpan(2, payloadLength).ToArray();
            _pendingReadOffset = 0;
            return;
        }
    }

    private Ft260Exception InvalidInputReport(string message) =>
        new($"Invalid FT260 UART input report: {message}");

    private static byte GetDataReportId(int length)
    {
        if (length is < 1 or > MaximumPayloadLength)
            throw new ArgumentOutOfRangeException(nameof(length));
        return checked((byte)(ReportUartDataMin + (length - 1) / 4));
    }

    private static void ValidateConfiguration(Ft260UartConfiguration configuration)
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

    private void EnsureOpen()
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
