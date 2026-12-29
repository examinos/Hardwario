using HidSharp;
using FT260.Reports;
using FT260.Types;
using FT260.Interfaces;

namespace FT260;
public sealed partial class Ft260 : IDisposable, IFt260I2c, IFt260SystemStatus, IFt260Gpio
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

    private void EnsureOpen()
    {
        if (_stream == null)
            throw new InvalidOperationException(
                "FT260 není otevřen.");
    }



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

    private void InitializeController()
    {
        GetChipVersion();

        GetSystemStatus();

        SetFeature(Tf260Reports.CreateSetSystemClockReport(Ft260SystemClock.Mhz24));
        SetFeature(Tf260Reports.CreateSetI2cModeReport(true));
        ResetI2c();
        SetI2cClock(InitialI2cClockKhz);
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

}
