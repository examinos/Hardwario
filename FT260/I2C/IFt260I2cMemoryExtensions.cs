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
        i2c.Write(address, [register, value], channel);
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
        i2c.Write(address,
        [
            register,
            (byte)(value >> 8),
            (byte)value
        ], channel);
    }

    /// <summary>Reads an 8-bit value from a register on an optional mux channel.</summary>
    public static byte ReadRegister8(
        this IFt260I2c i2c,
        Ft260I2cChannel? channel,
        byte address,
        byte register)
    {
        ArgumentNullException.ThrowIfNull(i2c);
        return i2c.WriteRead(address, [register], 1, channel)[0];
    }

    /// <summary>Reads a 16-bit big-endian value from a register on an optional mux channel.</summary>
    public static ushort ReadRegister16(
        this IFt260I2c i2c,
        Ft260I2cChannel? channel,
        byte address,
        byte register)
    {
        ArgumentNullException.ThrowIfNull(i2c);
        byte[] data = i2c.WriteRead(address, [register], 2, channel);
        return (ushort)((data[0] << 8) | data[1]);
    }

    /// <summary>Tries to write an 8-bit value using TWR SDK memory-operation semantics.</summary>
    public static bool TryMemoryWrite8(
        this IFt260I2c i2c,
        Ft260I2cChannel? channel,
        byte address,
        byte register,
        byte value)
    {
        try
        {
            i2c.WriteRegister8(channel, address, register, value);
            return true;
        }
        catch (Exception exception) when (IsCommunicationException(exception))
        {
            return false;
        }
    }

    /// <summary>Tries to write a 16-bit big-endian value using TWR SDK memory-operation semantics.</summary>
    public static bool TryMemoryWrite16(
        this IFt260I2c i2c,
        Ft260I2cChannel? channel,
        byte address,
        byte register,
        ushort value)
    {
        try
        {
            i2c.WriteRegister16(channel, address, register, value);
            return true;
        }
        catch (Exception exception) when (IsCommunicationException(exception))
        {
            return false;
        }
    }

    /// <summary>Tries to read an 8-bit value using TWR SDK memory-operation semantics.</summary>
    public static bool TryMemoryRead8(
        this IFt260I2c i2c,
        Ft260I2cChannel? channel,
        byte address,
        byte register,
        out byte value)
    {
        try
        {
            value = i2c.ReadRegister8(channel, address, register);
            return true;
        }
        catch (Exception exception) when (IsCommunicationException(exception))
        {
            value = 0;
            return false;
        }
    }

    /// <summary>Tries to read a 16-bit big-endian value using TWR SDK memory-operation semantics.</summary>
    public static bool TryMemoryRead16(
        this IFt260I2c i2c,
        Ft260I2cChannel? channel,
        byte address,
        byte register,
        out ushort value)
    {
        try
        {
            value = i2c.ReadRegister16(channel, address, register);
            return true;
        }
        catch (Exception exception) when (IsCommunicationException(exception))
        {
            value = 0;
            return false;
        }
    }

    private static bool IsCommunicationException(Exception exception) =>
        exception is IOException or TimeoutException or Ft260Exception;
}
