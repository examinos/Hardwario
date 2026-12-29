namespace FT260.Interfaces;

/// <summary>Selects one of an I2C mux's supported branches.</summary>
public enum Ft260I2cChannel : byte
{
    /// <summary>Selects I2C branch 0.</summary>
    Channel0 = 0x01,

    /// <summary>Selects I2C branch 1.</summary>
    Channel1 = 0x02
}

/// <summary>
/// Minimal channel-aware I2C transport used by sensor drivers. Each operation is atomic,
/// including optional mux selection.
/// </summary>
public interface IFt260I2c
{
    /// <summary>Reads exactly <paramref name="readLength"/> bytes.</summary>
    byte[] Read(byte address, int readLength, Ft260I2cChannel? channel = null);

    /// <summary>Writes a non-empty payload.</summary>
    void Write(byte address, ReadOnlySpan<byte> data, Ft260I2cChannel? channel = null);

    /// <summary>Writes a register/command prefix and reads using a repeated START.</summary>
    byte[] WriteRead(
        byte address,
        ReadOnlySpan<byte> writeData,
        int readLength,
        Ft260I2cChannel? channel = null);
}
