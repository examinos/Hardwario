using FT260;
using FT260.Interfaces;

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
    private const byte WriteDacAndEepromCommand = 0x60;
    private const int DacCodeCount = 4096;

    private readonly IFt260I2c _i2c;
    private readonly Ft260I2cChannel? _i2cChannel;
    private readonly int _referenceVoltageMillivolts;

    /// <summary>Creates a driver using the supplied transport and configured reference voltage.</summary>
    public Mcp4725(
        IFt260I2c i2c,
        byte address,
        int referenceVoltageMillivolts,
        Ft260I2cChannel? i2cChannel = null)
    {
        _i2c = i2c ?? throw new ArgumentNullException(nameof(i2c));

        if (address is < MinimumAddress or > MaximumAddress)
            throw new ArgumentOutOfRangeException(nameof(address), "MCP4725 address must be in the range 0x60-0x67.");
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(referenceVoltageMillivolts);

        Address = address;
        _i2cChannel = i2cChannel;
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
    public void SetVoltage(int millivolts) => SetVoltage(millivolts, Mcp4725PowerDownMode.Normal);

    /// <summary>Sets the output voltage and volatile power-down mode, without writing the EEPROM.</summary>
    public void SetVoltage(int millivolts, Mcp4725PowerDownMode powerDownMode)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(millivolts);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(millivolts, _referenceVoltageMillivolts);

        ushort dacCode = (ushort)Math.Min(
            (long)millivolts * DacCodeCount / _referenceVoltageMillivolts,
            MaximumDacCode);
        SetDacCode(dacCode, powerDownMode);
    }

    /// <summary>Sets the volatile DAC register to a 12-bit code, without writing the EEPROM.</summary>
    public void SetDacCode(ushort dacCode) => SetDacCode(dacCode, Mcp4725PowerDownMode.Normal);

    /// <summary>Sets the volatile DAC register and output mode, without writing the EEPROM.</summary>
    public void SetDacCode(ushort dacCode, Mcp4725PowerDownMode powerDownMode)
    {
        ValidateDacCode(dacCode);
        ValidatePowerDownMode(powerDownMode);
        WriteDac(WriteDacRegisterCommand, dacCode, powerDownMode);
    }

    /// <summary>Sets the DAC code and output mode in both the volatile registers and EEPROM.</summary>
    /// <remarks>EEPROM has limited write endurance; use only when the value must persist across power cycles.</remarks>
    public void WriteEeprom(ushort dacCode, Mcp4725PowerDownMode powerDownMode = Mcp4725PowerDownMode.Normal)
    {
        ValidateDacCode(dacCode);
        ValidatePowerDownMode(powerDownMode);
        WriteDac(WriteDacAndEepromCommand, dacCode, powerDownMode);
    }

    /// <summary>Reads the current volatile DAC code, output mode, and device status.</summary>
    public Mcp4725State ReadState()
    {
        byte[] report = _i2c.Read(Address, 3, _i2cChannel);

        return new Mcp4725State(
            (ushort)((report[1] << 4) | (report[2] >> 4)),
            (Mcp4725PowerDownMode)((report[0] >> 4) & 0x03),
            IsReady: (report[0] & 0x80) != 0,
            PowerOnResetDetected: (report[0] & 0x40) != 0);
    }

    /// <summary>Reads the current 12-bit DAC register value and requires the device to be ready.</summary>
    public ushort GetDacCode()
    {
        Mcp4725State state = ReadState();
        if (!state.IsReady)
            throw new Ft260Exception("MCP4725 did not report the ready status bit.");

        return state.DacCode;
    }

    /// <summary>Reads the code and output mode saved in EEPROM.</summary>
    public Mcp4725EepromState ReadEepromState()
    {
        byte[] report = _i2c.Read(Address, 5, _i2cChannel);
        ValidateReadyStatus(report[0]);

        return new Mcp4725EepromState(
            (ushort)(((report[3] & 0x0F) << 8) | report[4]),
            (Mcp4725PowerDownMode)((report[3] >> 5) & 0x03));
    }

    private void WriteDac(byte command, ushort dacCode, Mcp4725PowerDownMode powerDownMode)
    {
        byte commandWithMode = (byte)(command | ((byte)powerDownMode << 1));
        _i2c.Write(
            Address,
            [commandWithMode, (byte)(dacCode >> 4), (byte)((dacCode & 0x0F) << 4)],
            _i2cChannel);
    }

    private static void ValidateDacCode(ushort dacCode)
    {
        if (dacCode > MaximumDacCode)
            throw new ArgumentOutOfRangeException(nameof(dacCode));
    }

    private static void ValidatePowerDownMode(Mcp4725PowerDownMode powerDownMode)
    {
        if (!Enum.IsDefined(powerDownMode))
            throw new ArgumentOutOfRangeException(nameof(powerDownMode));
    }

    private static void ValidateReadyStatus(byte status)
    {
        if ((status & 0x80) == 0)
            throw new Ft260Exception("MCP4725 did not report the ready status bit.");
    }
}
