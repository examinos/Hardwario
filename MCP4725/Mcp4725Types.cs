namespace MCP4725;

/// <summary>Output behavior while the MCP4725 DAC is powered down.</summary>
public enum Mcp4725PowerDownMode : byte
{
    /// <summary>Normal operation; the DAC output is connected to VOUT.</summary>
    Normal = 0,

    /// <summary>VOUT is connected to ground through approximately 1 kOhm.</summary>
    Ohm1K = 1,

    /// <summary>VOUT is connected to ground through approximately 100 kOhm.</summary>
    Ohm100K = 2,

    /// <summary>VOUT is high impedance.</summary>
    HighImpedance = 3
}

/// <summary>Current volatile DAC state and status reported by an MCP4725.</summary>
/// <param name="DacCode">The 12-bit code in the volatile DAC register.</param>
/// <param name="PowerDownMode">The current DAC output mode.</param>
/// <param name="IsReady">Whether the device is ready for another command.</param>
/// <param name="PowerOnResetDetected">Whether the device reports that a power-on reset occurred.</param>
public sealed record Mcp4725State(
    ushort DacCode,
    Mcp4725PowerDownMode PowerDownMode,
    bool IsReady,
    bool PowerOnResetDetected);

/// <summary>DAC code and output mode saved in the MCP4725 EEPROM.</summary>
/// <param name="DacCode">The 12-bit code saved in EEPROM.</param>
/// <param name="PowerDownMode">The output mode saved in EEPROM.</param>
public sealed record Mcp4725EepromState(
    ushort DacCode,
    Mcp4725PowerDownMode PowerDownMode);
