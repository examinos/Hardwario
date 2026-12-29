using FT260.Interfaces;
using FT260.Sensors;
using FT260.Types;

namespace HDC2080.Tests;

[TestClass]
public sealed class Hdc2080BehaviorTests
{
    [TestMethod]
    public async Task MeasureReadsRegistersOnConfiguredChannelAndReportsHumidityAndTemperature()
    {
        var transport = new FakeI2cTransport();
        transport.ReadResults.Enqueue([0x80]);
        transport.ReadResults.Enqueue([0x00, 0x80]);
        transport.ReadResults.Enqueue([0xEE, 0x64]);
        using var sensor = new Hdc2080(transport, i2cChannel: Ft260I2cChannel.Channel1);
        Hdc2080Event? reportedEvent = null;
        sensor.SetEventHandler((_, eventType) => reportedEvent = eventType);

        bool measured = await sensor.Measure();

        Assert.IsTrue(measured);
        Assert.AreEqual(Hdc2080Event.Update, reportedEvent);
        Assert.IsTrue(sensor.GetHumidityRaw(out ushort humidityRaw));
        Assert.AreEqual((ushort)0x8000, humidityRaw);
        Assert.IsTrue(sensor.GetHumidityPercentage(out float humidity));
        Assert.AreEqual(50f, humidity);
        Assert.IsTrue(sensor.GetTemperatureRaw(out ushort temperatureRaw));
        Assert.AreEqual((ushort)0x64EE, temperatureRaw);
        Assert.IsTrue(sensor.GetTemperatureCelsius(out float celsius));
        Assert.AreEqual(25f, celsius, 0.1f);
        Assert.AreEqual(5, transport.Operations.Count);
        CollectionAssert.AreEqual(
            new Ft260I2cChannel?[]
            {
                Ft260I2cChannel.Channel1,
                Ft260I2cChannel.Channel1,
                Ft260I2cChannel.Channel1,
                Ft260I2cChannel.Channel1,
                Ft260I2cChannel.Channel1
            },
            transport.Operations.Select(operation => operation.Channel).ToArray());
        CollectionAssert.AreEqual(new byte[] { 0x0E, 0x80 }, transport.Operations[0].Data);
        CollectionAssert.AreEqual(new byte[] { 0x0F, 0x07 }, transport.Operations[1].Data);
        CollectionAssert.AreEqual(new byte[] { 0x04 }, transport.Operations[2].Data);
        CollectionAssert.AreEqual(new byte[] { 0x02 }, transport.Operations[3].Data);
        CollectionAssert.AreEqual(new byte[] { 0x00 }, transport.Operations[4].Data);
        Assert.AreEqual(1, transport.Operations[2].ReadLength);
        Assert.AreEqual(2, transport.Operations[3].ReadLength);
        Assert.AreEqual(2, transport.Operations[4].ReadLength);
    }

    [TestMethod]
    public async Task ConversionNotReadyTransitionsThroughErrorState()
    {
        var transport = new FakeI2cTransport();
        transport.ReadResults.Enqueue([0x00]);
        using var sensor = new Hdc2080(transport);
        Hdc2080Event? reportedEvent = null;
        sensor.SetEventHandler((_, eventType) => reportedEvent = eventType);

        bool measured = await sensor.Measure();

        Assert.IsFalse(measured);
        Assert.AreEqual(Hdc2080Event.Error, reportedEvent);
        Assert.IsFalse(sensor.IsHumidityValid);
        Assert.IsFalse(sensor.IsTemperatureValid);
        Assert.IsFalse(sensor.IsMeasurementActive);
        Assert.AreEqual(3, transport.Operations.Count);
    }
}
