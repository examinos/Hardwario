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
        using var sensor = new Tmp112(transport, i2cChannel: Ft260I2cChannel.Channel1);
        Tmp112Event? reportedEvent = null;
        sensor.SetEventHandler((_, eventType) => reportedEvent = eventType);

        bool measured = await sensor.Measure();

        Assert.IsTrue(measured);
        Assert.AreEqual(Tmp112Event.Update, reportedEvent);
        Assert.IsTrue(sensor.GetTemperatureRaw(out short raw));
        Assert.AreEqual((short)25, raw);
        Assert.IsTrue(sensor.GetTemperatureCelsius(out float celsius));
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
        sensor.SetEventHandler((_, eventType) => reportedEvent = eventType);

        bool measured = await sensor.Measure();

        Assert.IsFalse(measured);
        Assert.AreEqual(Tmp112Event.Error, reportedEvent);
        Assert.IsFalse(sensor.IsTemperatureValid);
        Assert.IsFalse(sensor.IsMeasurementActive);
        Assert.AreEqual(3, transport.Operations.Count);
    }
}
