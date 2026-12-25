using HidSharp;
using FT260.Reports;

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

    /// <summary>Reads and decodes A0 Chip Version as a typed result.</summary>
    public Ft260ChipVersion GetChipVersion()
    {
        lock (_sync)
        {
            EnsureOpen();
            byte[] report = Tf260Reports.CreateChipVersionReport();
            _stream!.GetFeature(report);
            return Tf260Reports.ParseChipVersion(report);
        }
    }

    /// <summary>Reads and decodes the A1 system-status feature report.</summary>
    public Ft260SystemStatus GetSystemStatus()
    {
        lock (_sync)
        {
            EnsureOpen();
            byte[] report = Tf260Reports.CreateSystemStatusReport();
            _stream!.GetFeature(report);
            return Tf260Reports.ParseSystemStatus(report);
        }
    }

    /// <summary>Sends a documented A1 System Setting request on the I2C HID interface.</summary>
    public void SetSystemRequest(Ft260SystemRequest request, ReadOnlySpan<byte> parameters)
    {
        byte[] report = Ft260ReportProtocol.BuildSystemRequest(request, parameters);
        lock (_sync)
        {
            EnsureOpen();
            _stream!.SetFeature(report);
        }
    }

    public void ResetI2c() => SetSystemRequest(Ft260SystemRequest.ResetI2c, []);

    public void SetI2cClock(int clockKhz)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(clockKhz, 60);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(clockKhz, 3400);

        byte[] parameters = [(byte)(clockKhz & 0xff), (byte)(clockKhz >> 8)];
        SetSystemRequest(Ft260SystemRequest.SetI2cClockSpeed, parameters);
    }

    /// <summary>Reads and decodes B0 GPIO values and directions.</summary>
    public Ft260GpioState GetGpioState()
    {
        lock (_sync)
        {
            EnsureOpen();
            byte[] report = Ft260ReportProtocol.CreateGpioReport();
            _stream!.GetFeature(report);
            return Ft260ReportProtocol.ParseGpioState(report);
        }
    }

    /// <summary>Sends a raw A1 or B0 feature output report on the I2C HID interface.</summary>
    public void SetFeatureReport(ReadOnlySpan<byte> report)
    {
        if (report.Length != Ft260ReportProtocol.HidReportSize ||
            (report[0] != (byte)Ft260ReportId.SystemStatus && report[0] != (byte)Ft260ReportId.Gpio))
            throw new ArgumentException("Expected a 64-byte A1 or B0 feature output report.", nameof(report));

        lock (_sync)
        {
            EnsureOpen();
            _stream!.SetFeature(report.ToArray());
        }
    }

    /// <summary>Reads and decodes C0 I2C status.</summary>
    public Ft260I2cStatus GetI2cStatus()
    {
        lock (_sync)
        {
            EnsureOpen();
            byte[] report = Ft260ReportProtocol.CreateI2cStatusReport();
            _stream!.GetFeature(report);
            return Ft260ReportProtocol.ParseI2cStatus(report);
        }
    }

    /// <summary>Sends a raw C2 or D0-DE I2C output report.</summary>
    /// <remarks>Using this method bypasses high-level transaction sequencing and I2C completion/status checks.</remarks>
    public void WriteRawReport(ReadOnlySpan<byte> report)
    {
        try
        {
            Ft260ReportProtocol.ValidateI2cOutputReport(report);
        }
        catch (Ft260Exception exception)
        {
            throw new ArgumentException(exception.Message, nameof(report), exception);
        }

        lock (_sync)
        {
            EnsureOpen();
            byte[] copy = report.ToArray();
            _stream!.Write(copy, 0, copy.Length);
        }
    }

    /// <summary>Reads the next raw input report from the I2C HID interface.</summary>
    /// <remarks>Using this method directly can consume a report awaited by a high-level I2C operation.</remarks>
    public byte[] ReadRawReport()
    {
        lock (_sync)
        {
            EnsureOpen();
            byte[] report = _stream!.Read();
            if (report.Length == 0 || !Ft260ReportProtocol.IsKnownReportId(report[0]))
                throw new Ft260Exception("The FT260 returned an unknown or empty HID report.");
            return report;
        }
    }
}
