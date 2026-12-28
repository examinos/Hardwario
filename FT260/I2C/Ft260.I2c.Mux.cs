using FT260.Interfaces;

namespace FT260;

public sealed partial class Ft260
{
    private const byte I2cMuxAddress = 0x70;

    /// <summary>Selects one branch of the Bridge module's I2C mux.</summary>
    /// <param name="channel">The branch to select.</param>
    /// <exception cref="ArgumentOutOfRangeException">The channel is not supported.</exception>
    public void SelectChannel(Ft260I2cChannel channel)
    {
        byte selection = channel switch
        {
            Ft260I2cChannel.Channel0 => 0x01,
            Ft260I2cChannel.Channel1 => 0x02,
            _ => throw new ArgumentOutOfRangeException(nameof(channel), channel, "Unsupported I2C mux channel.")
        };

        Write(I2cMuxAddress, [selection]);
    }
}
