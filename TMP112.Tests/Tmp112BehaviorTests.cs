using FT260.Interfaces;
using FT260.Sensors;
using FT260.Types;

namespace TMP112.Tests;

[TestClass]
public sealed class Tmp112BehaviorTests
{
    [TestMethod]
    public async Task MeasureReadsRegistersOnConfiguredChannelAndReportsTemperature()
    {
        var transport = new FakeI2cTransport();
        transport.ReadResults.Enqueue([0x81]);
        transport.ReadResults.Enqueue([0x01, 0x90]);
        using var sensor = new Tmp112(transport, channel: Ft260I2cChannel.Channel1);
        Tmp112Event? reportedEvent = null;
        sensor.SensorEvent += (_, eventType) => reportedEvent = eventType;

        bool measured = await sensor.MeasureAsync();

        Assert.IsTrue(measured);
        Assert.AreEqual(Tmp112Event.Update, reportedEvent);
        Assert.IsTrue(sensor.TryGetTemperatureRaw(out short raw));
        Assert.AreEqual((short)25, raw);
        Assert.IsTrue(sensor.TryGetTemperatureCelsius(out float celsius));
        Assert.AreEqual(1.5625f, celsius);
        Assert.AreEqual(4, transport.Operations.Count);
        CollectionAssert.AreEqual(
            new Ft260I2cChannel?[]
            {
                Ft260I2cChannel.Channel1,
                Ft260I2cChannel.Channel1,
                Ft260I2cChannel.Channel1,
                Ft260I2cChannel.Channel1
            },
            transport.Operations.Select(operation => operation.Channel).ToArray());
        CollectionAssert.AreEqual(new byte[] { 0x01, 0x01, 0x80 }, transport.Operations[0].Data);
        CollectionAssert.AreEqual(new byte[] { 0x01, 0x81 }, transport.Operations[1].Data);
        CollectionAssert.AreEqual(new byte[] { 0x01 }, transport.Operations[2].Data);
        CollectionAssert.AreEqual(new byte[] { 0x00 }, transport.Operations[3].Data);
        Assert.AreEqual(1, transport.Operations[2].ReadLength);
        Assert.AreEqual(2, transport.Operations[3].ReadLength);
    }

    [TestMethod]
    public async Task ConversionNotReadyTransitionsThroughErrorState()
    {
        var transport = new FakeI2cTransport();
        transport.ReadResults.Enqueue([0x01]);
        using var sensor = new Tmp112(transport);
        Tmp112Event? reportedEvent = null;
        sensor.SensorEvent += (_, eventType) => reportedEvent = eventType;

        bool measured = await sensor.MeasureAsync();

        Assert.IsFalse(measured);
        Assert.AreEqual(Tmp112Event.Error, reportedEvent);
        Assert.IsFalse(sensor.IsTemperatureValid);
        Assert.IsFalse(sensor.IsMeasurementActive);
        Assert.AreEqual(3, transport.Operations.Count);
    }
}

internal sealed class FakeI2cTransport : IFt260I2c
{
    public List<(Ft260I2cChannel? Channel, byte Address, byte[] Data, int ReadLength)> Operations { get; } = [];
    public Queue<byte[]> ReadResults { get; } = new();

    public void ResetI2c() => throw new NotSupportedException();

    public void SetI2cClock(int clockKhz) => throw new NotSupportedException();

    public Ft260I2cStatus GetI2cStatus() => throw new NotSupportedException();

    public byte[] ReadRawReport() => throw new NotSupportedException();

    public void WriteRawReport(ReadOnlySpan<byte> report) => throw new NotSupportedException();

    public void SelectChannel(Ft260I2cChannel channel) => throw new NotSupportedException();

    public void WriteOnChannel(Ft260I2cChannel? channel, byte address, ReadOnlySpan<byte> data) =>
        Operations.Add((channel, address, data.ToArray(), 0));

    public byte[] WriteReadOnChannel(
        Ft260I2cChannel? channel,
        byte address,
        ReadOnlySpan<byte> writeData,
        int readLength)
    {
        Operations.Add((channel, address, writeData.ToArray(), readLength));
        return ReadResults.Dequeue();
    }

    public byte[] Read(byte address, int readLength) => throw new NotSupportedException();

    public void Write(byte address, ReadOnlySpan<byte> data) => throw new NotSupportedException();

    public byte[] WriteRead(byte address, ReadOnlySpan<byte> writeData, int readLength) =>
        throw new NotSupportedException();
}
