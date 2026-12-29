using FT260.Interfaces;

namespace FT260;

/// <summary>Provides register-oriented I2C operations over an FT260 transport.</summary>
public static class IFt260I2cMemoryExtensions
{
    /// <summary>Writes an 8-bit value to a register on an optional mux channel.</summary>
    public static void WriteRegister8(
        this IFt260I2c i2c,
        Ft260I2cChannel? channel,
        byte address,
        byte register,
        byte value)
    {
        ArgumentNullException.ThrowIfNull(i2c);
        i2c.WriteOnChannel(channel, address, [register, value]);
    }

    /// <summary>Writes a 16-bit big-endian value to a register on an optional mux channel.</summary>
    public static void WriteRegister16(
        this IFt260I2c i2c,
        Ft260I2cChannel? channel,
        byte address,
        byte register,
        ushort value)
    {
        ArgumentNullException.ThrowIfNull(i2c);
        i2c.WriteOnChannel(channel, address,
        [
            register,
            (byte)(value >> 8),
            (byte)value
        ]);
    }

    /// <summary>Reads an 8-bit value from a register on an optional mux channel.</summary>
    public static byte ReadRegister8(
        this IFt260I2c i2c,
        Ft260I2cChannel? channel,
        byte address,
        byte register)
    {
        ArgumentNullException.ThrowIfNull(i2c);
        return i2c.WriteReadOnChannel(channel, address, [register], 1)[0];
    }

    /// <summary>Reads a 16-bit big-endian value from a register on an optional mux channel.</summary>
    public static ushort ReadRegister16(
        this IFt260I2c i2c,
        Ft260I2cChannel? channel,
        byte address,
        byte register)
    {
        ArgumentNullException.ThrowIfNull(i2c);
        byte[] data = i2c.WriteReadOnChannel(channel, address, [register], 2);
        return (ushort)((data[0] << 8) | data[1]);
    }
}
