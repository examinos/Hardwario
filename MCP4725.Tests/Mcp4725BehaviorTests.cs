using FT260;
using MCP4725;

namespace MCP4725.Tests;

[TestClass]
public sealed class Mcp4725BehaviorTests
{
    [TestMethod]
    public void SetVoltageWritesScaledVolatileDacCode()
    {
        var transport = new FakeI2cTransport();
        var dac = new Mcp4725(transport, 0x60, 3300);

        dac.SetVoltage(1650);

        Assert.AreEqual((byte)0x60, transport.Writes.Single().Address);
        CollectionAssert.AreEqual(new byte[] { 0x40, 0x80, 0x00 }, transport.Writes.Single().Data);
    }

    [TestMethod]
    public void SetVoltageAtReferenceVoltageUsesMaximumDacCode()
    {
        var transport = new FakeI2cTransport();
        var dac = new Mcp4725(transport, 0x60, 3300);

        dac.SetVoltage(3300);

        CollectionAssert.AreEqual(new byte[] { 0x40, 0xFF, 0xF0 }, transport.Writes.Single().Data);
    }

    [TestMethod]
    public void SetVoltageRejectsValuesOutsideReferenceRange()
    {
        var transport = new FakeI2cTransport();
        var dac = new Mcp4725(transport, 0x60, 3300);

        Assert.Throws<ArgumentOutOfRangeException>(() => dac.SetVoltage(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => dac.SetVoltage(3301));
        Assert.AreEqual(0, transport.Writes.Count);
    }

    [TestMethod]
    public void ConstructorRejectsAddressOutsideMcp4725Range()
    {
        var transport = new FakeI2cTransport();

        Assert.Throws<ArgumentOutOfRangeException>(() => new Mcp4725(transport, 0x68, 3300));
    }

    [TestMethod]
    public void FindMcp4725AddressSkipsAddressNackAndReturnsRespondingDevice()
    {
        var transport = new FakeI2cTransport();
        transport.ReadFailures.Enqueue(new Ft260I2cException(new Ft260I2cStatus(0x04)));
        transport.ReadResults.Enqueue([0x80, 0x80, 0x00]);

        byte address = Mcp4725.FindMcp4725Address(transport);

        Assert.AreEqual((byte)0x61, address);
        CollectionAssert.AreEqual(new byte[] { 0x60, 0x61 }, transport.ReadAddresses.ToArray());
    }
}

internal sealed class FakeI2cTransport : IFt260I2c
{
    public List<(byte Address, byte[] Data)> Writes { get; } = [];
    public List<byte> ReadAddresses { get; } = [];
    public List<Ft260I2cChannel> SelectedChannels { get; } = [];
    public Queue<byte[]> ReadResults { get; } = new();
    public Queue<Exception> ReadFailures { get; } = new();

    public void SelectChannel(Ft260I2cChannel channel) => SelectedChannels.Add(channel);

    public byte[] Read(byte address, int length)
    {
        ReadAddresses.Add(address);
        if (ReadFailures.TryDequeue(out Exception? failure))
            throw failure;
        return ReadResults.Dequeue();
    }

    public void Write(byte address, ReadOnlySpan<byte> data) => Writes.Add((address, data.ToArray()));

    public byte[] WriteRead(byte address, ReadOnlySpan<byte> writeData, int readLength) =>
        throw new NotSupportedException();
}
