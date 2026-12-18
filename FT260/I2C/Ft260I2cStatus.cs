namespace FT260;

public readonly struct Ft260I2cStatus(
    byte raw,
    ushort clockKhz = 0)
{
    public byte Raw { get; } = raw;

    public ushort ClockKhz { get; } = clockKhz;

    public bool ControllerBusy =>
        (Raw & 0x01) != 0;

    public bool Error =>
        (Raw & 0x1e) != 0;

    public bool AddressNotAcknowledged =>
        (Raw & 0x04) != 0;

    public bool DataNotAcknowledged =>
        (Raw & 0x08) != 0;

    public bool ArbitrationLost =>
        (Raw & 0x10) != 0;

    public bool Success =>
        (Raw & 0x20) != 0;

    public bool BusBusy =>
        (Raw & 0x40) != 0;

    public override string ToString()
    {
        return $"0x{Raw:X2}";
    }
}
