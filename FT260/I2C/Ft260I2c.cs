using FT260.Interfaces;

namespace FT260;

/// <summary>I2C transfers and controller operations for an FT260 device.</summary>
public sealed partial class Ft260I2c : IFt260I2c, IFt260I2cController
{
    private readonly Ft260HidTransport _transport;
    private int _preTransferDelayMs = 10;
    private int _initialClockKhz = 100;

    internal Ft260I2c(Ft260HidTransport transport)
    {
        _transport = transport;
    }

    public int PreTransferDelayMs
    {
        get
        {
            lock (_transport.Sync)
                return _preTransferDelayMs;
        }
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);

            lock (_transport.Sync)
                _preTransferDelayMs = value;
        }
    }

    public int InitialClockKhz
    {
        get
        {
            lock (_transport.Sync)
                return _initialClockKhz;
        }
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 60);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 3400);

            lock (_transport.Sync)
                _initialClockKhz = value;
        }
    }
}
