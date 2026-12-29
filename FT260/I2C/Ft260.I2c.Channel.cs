using FT260.Interfaces;

namespace FT260;

public sealed partial class Ft260
{
    /// <summary>Selects the optional mux channel and writes without allowing another I2C operation to interleave.</summary>
    public void WriteOnChannel(
        Ft260I2cChannel? channel,
        byte address,
        ReadOnlySpan<byte> data)
    {
        ValidateI2cAddress(address);
        if (data.Length == 0)
            throw new ArgumentException(
                "Write vyžaduje alespoň jeden byte.",
                nameof(data));

        lock (_sync)
        {
            if (channel is { } selectedChannel)
                SelectChannelWithoutLock(selectedChannel);

            WriteI2cTransaction(address, data);
        }
    }

    /// <summary>Selects the optional mux channel and performs a combined transfer atomically.</summary>
    public byte[] WriteReadOnChannel(
        Ft260I2cChannel? channel,
        byte address,
        ReadOnlySpan<byte> writeData,
        int readLength)
    {
        ValidateI2cAddress(address);
        if (writeData.Length == 0)
            throw new ArgumentException(
                "WriteRead vyžaduje data k zápisu.",
                nameof(writeData));

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(readLength);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(readLength, ushort.MaxValue);

        lock (_sync)
        {
            if (channel is { } selectedChannel)
                SelectChannelWithoutLock(selectedChannel);

            WriteI2cTransactionWithoutStop(address, writeData);
            return ReadI2cTransaction(address, readLength, repeatedStart: true);
        }
    }
}
