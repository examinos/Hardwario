using HidSharp;

namespace FT260;

public sealed partial class Ft260 : IDisposable, IFt260I2c
{
    public const int DefaultVid = 0x0403;
    public const int DefaultPid = 0x6030;

    public Ft260(
        int vendorId = DefaultVid,
        int productId = DefaultPid)
        : this(FindI2cDevice(vendorId, productId))
    {
    }

    public Ft260(HidDevice device)
    {
        _device = device ?? throw new ArgumentNullException(nameof(device));
    }

    private readonly HidDevice _device;
    private readonly object _sync = new();
    private HidStream? _stream;
    private int _timeoutMs = 1000;
    private int _preTransferDelayMs = 10;
    private int _initialI2cClockKhz = 100;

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

    public int PreTransferDelayMs
    {
        get
        {
            lock (_sync)
                return _preTransferDelayMs;
        }
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);

            lock (_sync)
                _preTransferDelayMs = value;
        }
    }

    public int InitialI2cClockKhz
    {
        get
        {
            lock (_sync)
                return _initialI2cClockKhz;
        }
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 60);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 3400);

            lock (_sync)
                _initialI2cClockKhz = value;
        }
    }

    public void Open()
    {
        lock (_sync)
        {
            if (_stream != null)
                return;

            var configuration = new OpenConfiguration();

            configuration.SetOption(
                OpenOption.Exclusive,
                true);

            if (!_device.TryOpen(configuration, out _stream))
                throw new InvalidOperationException(
                    "FT260 se nepodařilo otevřít.");

            try
            {
                _stream.ReadTimeout = TimeoutMs;
                _stream.WriteTimeout = TimeoutMs;

                InitializeController();
            }
            catch
            {
                Close();
                throw;
            }
        }
    }

    public void Close()
    {
        lock (_sync)
        {
            _stream?.Dispose();
            _stream = null;
        }
    }

    public void Dispose()
    {
        Close();
    }

    // ------------------------------------------------------------
    // Configuration
    // ------------------------------------------------------------

    public void ResetI2c()
    {
        lock (_sync)
        {
            EnsureOpen();

            byte[] report = CreateReport();

            report[0] = ReportSystemStatus;
            report[1] = ResetI2cCommand;

            _stream!.SetFeature(report);
        }
    }

    /// <summary>
    /// Reads the FT260 chip-version feature report. This is also a cheap
    /// liveness check after opening the HID device.
    /// </summary>
    public byte[] GetChipVersion()
    {
        lock (_sync)
        {
            EnsureOpen();

            byte[] report = CreateReport();
            report[0] = ReportChipVersion;
            _stream!.GetFeature(report);
            ValidateFeatureReport(report, ReportChipVersion);
            return report;
        }
    }

    public void SetI2cClock(int clockKhz)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(clockKhz, 60);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(clockKhz, 3400);

        lock (_sync)
        {
            EnsureOpen();

            byte[] report = CreateReport();

            report[0] = ReportSystemStatus;
            report[1] = SetI2cClockCommand;

            report[2] = (byte)(clockKhz & 0xff);
            report[3] = (byte)(clockKhz >> 8);

            _stream!.SetFeature(report);
        }
    }
}
