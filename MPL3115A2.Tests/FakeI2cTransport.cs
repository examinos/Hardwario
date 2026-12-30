using FT260.Interfaces;

namespace MPL3115A2.Tests;

internal sealed class FakeI2cTransport : IFt260I2c
{
    public List<(Ft260I2cChannel? Channel, byte Address, byte[] Data, int ReadLength)> Operations { get; } = [];
    public Queue<byte[]> ReadResults { get; } = new();

    public byte[] Read(byte address, int readLength, Ft260I2cChannel? channel = null) =>
        throw new NotSupportedException();

    public void Write(byte address, ReadOnlySpan<byte> data, Ft260I2cChannel? channel = null) =>
        Operations.Add((channel, address, data.ToArray(), 0));

    public byte[] WriteRead(
        byte address,
        ReadOnlySpan<byte> writeData,
        int readLength,
        Ft260I2cChannel? channel = null)
    {
        Operations.Add((channel, address, writeData.ToArray(), readLength));
        return ReadResults.Dequeue();
    }
}
