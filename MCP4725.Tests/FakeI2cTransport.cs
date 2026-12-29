using FT260.Interfaces;

namespace MCP4725.Tests;

internal sealed class FakeI2cTransport : IFt260I2c
{
    private readonly object _sync = new();

    public List<(byte Address, byte[] Data)> Writes { get; } = [];
    public List<byte> ReadAddresses { get; } = [];
    public List<int> ReadLengths { get; } = [];
    public Queue<byte[]> ReadResults { get; } = new();
    public Queue<Exception> ReadFailures { get; } = new();

    public byte[] Read(byte address, int length, Ft260I2cChannel? channel = null)
    {
        lock (_sync)
        {
            ReadAddresses.Add(address);
            ReadLengths.Add(length);
            if (ReadFailures.TryDequeue(out Exception? failure))
                throw failure;
            return ReadResults.Dequeue();
        }
    }

    public void Write(byte address, ReadOnlySpan<byte> data, Ft260I2cChannel? channel = null)
    {
        lock (_sync)
            Writes.Add((address, data.ToArray()));
    }

    public byte[] WriteRead(
        byte address,
        ReadOnlySpan<byte> writeData,
        int readLength,
        Ft260I2cChannel? channel = null) =>
        throw new NotSupportedException();
}
