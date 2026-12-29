using FT260;
using FT260.Interfaces;
using FT260.Types;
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
    public void SetDacCodeEncodesPowerDownModeIntoVolatileCommand()
    {
        var transport = new FakeI2cTransport();
        var dac = new Mcp4725(transport, 0x60, 3300);

        dac.SetDacCode(0xABC, Mcp4725PowerDownMode.Ohm100K);

        CollectionAssert.AreEqual(new byte[] { 0x44, 0xAB, 0xC0 }, transport.Writes.Single().Data);
    }

    [TestMethod]
    public void WriteEepromUsesSeparatePersistentCommand()
    {
        var transport = new FakeI2cTransport();
        var dac = new Mcp4725(transport, 0x60, 3300);

        dac.WriteEeprom(0xABC, Mcp4725PowerDownMode.HighImpedance);

        CollectionAssert.AreEqual(new byte[] { 0x66, 0xAB, 0xC0 }, transport.Writes.Single().Data);
    }

    [TestMethod]
    public void ReadStateReturnsVolatileCodePowerDownAndReadyStatus()
    {
        var transport = new FakeI2cTransport();
        transport.ReadResults.Enqueue([0xE0, 0xAB, 0xC0]);
        var dac = new Mcp4725(transport, 0x60, 3300);

        Mcp4725State state = dac.ReadState();

        Assert.AreEqual((ushort)0xABC, state.DacCode);
        Assert.AreEqual(Mcp4725PowerDownMode.Ohm100K, state.PowerDownMode);
        Assert.IsTrue(state.IsReady);
        Assert.IsTrue(state.PowerOnResetDetected);
        Assert.AreEqual(3, transport.ReadLengths.Single());
    }

    [TestMethod]
    public void ReadStateReportsNotReadyWithoutDiscardingTheStatus()
    {
        var transport = new FakeI2cTransport();
        transport.ReadResults.Enqueue([0x60, 0xAB, 0xC0]);
        transport.ReadResults.Enqueue([0x60, 0xAB, 0xC0]);
        var dac = new Mcp4725(transport, 0x60, 3300);

        Mcp4725State state = dac.ReadState();

        Assert.IsFalse(state.IsReady);
        Assert.IsTrue(state.PowerOnResetDetected);
        Assert.Throws<Ft260Exception>(() => dac.GetDacCode());
    }

    [TestMethod]
    public void ReadEepromStateReturnsPersistedCodeAndPowerDownMode()
    {
        var transport = new FakeI2cTransport();
        transport.ReadResults.Enqueue([0x80, 0x00, 0x00, 0x4A, 0xBC]);
        var dac = new Mcp4725(transport, 0x60, 3300);

        Mcp4725EepromState state = dac.ReadEepromState();

        Assert.AreEqual((ushort)0xABC, state.DacCode);
        Assert.AreEqual(Mcp4725PowerDownMode.Ohm100K, state.PowerDownMode);
        Assert.AreEqual(5, transport.ReadLengths.Single());
    }

    [TestMethod]
    public void PowerDownMethodsRejectUnsupportedEnumValueWithoutWriting()
    {
        var transport = new FakeI2cTransport();
        var dac = new Mcp4725(transport, 0x60, 3300);

        Assert.Throws<ArgumentOutOfRangeException>(() => dac.SetDacCode(0x123, (Mcp4725PowerDownMode)4));
        Assert.Throws<ArgumentOutOfRangeException>(() => dac.WriteEeprom(0x123, (Mcp4725PowerDownMode)4));
        Assert.AreEqual(0, transport.Writes.Count);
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
        transport.ReadFailures.Enqueue(new Ft260I2cException(new Ft260I2cStatus(Ft260I2cBusStatus.AddressNack)));
        transport.ReadResults.Enqueue([0x80, 0x80, 0x00]);

        byte address = Mcp4725.FindMcp4725Address(transport);

        Assert.AreEqual((byte)0x61, address);
        CollectionAssert.AreEqual(new byte[] { 0x60, 0x61 }, transport.ReadAddresses.ToArray());
    }
}

internal sealed class FakeI2cTransport : IFt260I2c
{
    private readonly object _sync = new();

    public List<(byte Address, byte[] Data)> Writes { get; } = [];
    public List<byte> ReadAddresses { get; } = [];
    public List<int> ReadLengths { get; } = [];
    public List<Ft260I2cChannel> SelectedChannels { get; } = [];
    public Queue<byte[]> ReadResults { get; } = new();
    public Queue<Exception> ReadFailures { get; } = new();

    public void ResetI2c() { }

    public void SetI2cClock(int clockKhz) { }

    public Ft260I2cStatus GetI2cStatus() => throw new NotSupportedException();

    public byte[] ReadRawReport() => throw new NotSupportedException();

    public void WriteRawReport(ReadOnlySpan<byte> report) => throw new NotSupportedException();

    public void SelectChannel(Ft260I2cChannel channel)
    {
        lock (_sync)
            SelectedChannels.Add(channel);
    }

    public void WriteOnChannel(Ft260I2cChannel? channel, byte address, ReadOnlySpan<byte> data)
    {
        lock (_sync)
        {
            if (channel is { } selectedChannel)
                SelectedChannels.Add(selectedChannel);
            Writes.Add((address, data.ToArray()));
        }
    }

    public byte[] WriteReadOnChannel(
        Ft260I2cChannel? channel,
        byte address,
        ReadOnlySpan<byte> writeData,
        int readLength) =>
        throw new NotSupportedException();

    public byte[] Read(byte address, int length)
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

    public void Write(byte address, ReadOnlySpan<byte> data)
    {
        lock (_sync)
            Writes.Add((address, data.ToArray()));
    }

    public byte[] WriteRead(byte address, ReadOnlySpan<byte> writeData, int readLength) =>
        throw new NotSupportedException();
}
