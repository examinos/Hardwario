using FT260.Interfaces;

namespace FT260;

public sealed partial class Ft260I2c
{
    private const byte I2cMuxAddress = 0x70;

    /// <summary>Selects one branch of the I2C mux.</summary>
    /// <param name="channel">The branch to select.</param>
    /// <exception cref="ArgumentOutOfRangeException">The channel is not supported.</exception>
    public void SelectChannel(Ft260I2cChannel channel)
    {
        lock (_transport.Sync)
            SelectChannelWithoutLock(channel);
    }

    private void SelectChannelWithoutLock(Ft260I2cChannel channel)
    {
        byte selection = channel switch
        {
            Ft260I2cChannel.Channel0 => 0x01,
            Ft260I2cChannel.Channel1 => 0x02,
            _ => throw new ArgumentOutOfRangeException(nameof(channel), channel, "Unsupported I2C mux channel.")
        };

        WriteI2cTransaction(I2cMuxAddress, [selection]);
    }

    private void SelectChannelIfRequested(Ft260I2cChannel? channel)
    {
        if (channel is { } selectedChannel)
            SelectChannelWithoutLock(selectedChannel);
    }
}
