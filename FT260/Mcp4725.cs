namespace FT260;

public sealed class Mcp4725
{
    public const byte MinimumAddress = 0x60;
    public const byte MaximumAddress = 0x67;
    public const ushort MaximumDacCode = 0x0FFF;

    private const byte WriteDacRegisterCommand = 0x40;
    private const int DacCodeCount = 4096;

    private readonly Ft260 _bridge;
    private readonly int _referenceVoltageMillivolts;

    public Mcp4725(Ft260 bridge, byte address, int referenceVoltageMillivolts)
    {
        _bridge = bridge ?? throw new ArgumentNullException(nameof(bridge));

        if (address is < MinimumAddress or > MaximumAddress)
            throw new ArgumentOutOfRangeException(nameof(address), "MCP4725 address must be in the range 0x60-0x67.");
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(referenceVoltageMillivolts);

        Address = address;
        _referenceVoltageMillivolts = referenceVoltageMillivolts;
    }

    public byte Address { get; }

    public static byte FindMcp4725Address(Ft260 bridge)
    {
        ArgumentNullException.ThrowIfNull(bridge);

        for (byte address = MinimumAddress; address <= MaximumAddress; address++)
        {
            try
            {
                _ = new Mcp4725(bridge, address, 1).GetDacCode();
                return address;
            }
            catch (Ft260I2cException exception) when (exception.Status.AddressNotAcknowledged)
            {
            }
        }

        throw new Ft260Exception("MCP4725 not found at addresses 0x60 through 0x67.");
    }

    public void SetVoltage(int millivolts)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(millivolts);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(millivolts, _referenceVoltageMillivolts);

        ushort dacCode = (ushort)Math.Min(
            (long)millivolts * DacCodeCount / _referenceVoltageMillivolts,
            MaximumDacCode);
        SetDacCode(dacCode);
    }

    public void SetDacCode(ushort dacCode)
    {
        if (dacCode > MaximumDacCode)
            throw new ArgumentOutOfRangeException(nameof(dacCode));

        _bridge.Write(
            Address,
            [WriteDacRegisterCommand, (byte)(dacCode >> 4), (byte)((dacCode & 0x0F) << 4)]);
    }

    public ushort GetDacCode()
    {
        byte[] report = _bridge.Read(Address, 3);
        if ((report[0] & 0x80) == 0)
            throw new Ft260Exception("MCP4725 did not report the ready status bit.");

        return (ushort)((report[1] << 4) | (report[2] >> 4));
    }
}
