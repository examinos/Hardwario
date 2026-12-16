using FT260;

namespace MCP4725;

/// <summary>Controls an MCP4725 12-bit, single-channel DAC over an I2C transport.</summary>
public sealed class Mcp4725
{
    /// <summary>First supported 7-bit I2C address (A2:A0 = 000).</summary>
    public const byte MinimumAddress = 0x60;
    /// <summary>Last supported 7-bit I2C address (A2:A0 = 111).</summary>
    public const byte MaximumAddress = 0x67;
    /// <summary>Largest supported 12-bit DAC code.</summary>
    public const ushort MaximumDacCode = 0x0FFF;

    private const byte WriteDacRegisterCommand = 0x40;
    private const int DacCodeCount = 4096;

    private readonly IFt260I2c _bridge;
    private readonly int _referenceVoltageMillivolts;

    /// <summary>Creates a driver using the supplied transport and configured reference voltage.</summary>
    public Mcp4725(IFt260I2c bridge, byte address, int referenceVoltageMillivolts)
    {
        _bridge = bridge ?? throw new ArgumentNullException(nameof(bridge));

        if (address is < MinimumAddress or > MaximumAddress)
            throw new ArgumentOutOfRangeException(nameof(address), "MCP4725 address must be in the range 0x60-0x67.");
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(referenceVoltageMillivolts);

        Address = address;
        _referenceVoltageMillivolts = referenceVoltageMillivolts;
    }

    /// <summary>The device's 7-bit I2C address.</summary>
    public byte Address { get; }

    /// <summary>Returns the first responding address in the supported MCP4725 address range.</summary>
    /// <exception cref="Ft260Exception">No supported address acknowledges as an MCP4725.</exception>
    public static byte FindMcp4725Address(IFt260I2c bridge)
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

    /// <summary>Sets the output using integer millivolts, without writing the EEPROM.</summary>
    public void SetVoltage(int millivolts)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(millivolts);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(millivolts, _referenceVoltageMillivolts);

        ushort dacCode = (ushort)Math.Min(
            (long)millivolts * DacCodeCount / _referenceVoltageMillivolts,
            MaximumDacCode);
        SetDacCode(dacCode);
    }

    /// <summary>Sets the volatile DAC register to a 12-bit code, without writing the EEPROM.</summary>
    public void SetDacCode(ushort dacCode)
    {
        if (dacCode > MaximumDacCode)
            throw new ArgumentOutOfRangeException(nameof(dacCode));

        _bridge.Write(
            Address,
            [WriteDacRegisterCommand, (byte)(dacCode >> 4), (byte)((dacCode & 0x0F) << 4)]);
    }

    /// <summary>Reads the current 12-bit DAC register value.</summary>
    public ushort GetDacCode()
    {
        byte[] report = _bridge.Read(Address, 3);
        if ((report[0] & 0x80) == 0)
            throw new Ft260Exception("MCP4725 did not report the ready status bit.");

        return (ushort)((report[1] << 4) | (report[2] >> 4));
    }
}
