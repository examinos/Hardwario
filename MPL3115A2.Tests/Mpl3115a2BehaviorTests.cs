using FT260.Interfaces;
using FT260.Sensors;

namespace MPL3115A2.Tests;

[TestClass]
public sealed class Mpl3115a2BehaviorTests
{
    [TestMethod]
    public async Task MeasureReadsAltitudeAndPressureInTwrSdkOrder()
    {
        var transport = new FakeI2cTransport();
        transport.ReadResults.Enqueue([0x04]);
        transport.ReadResults.Enqueue([0x00, 0x64, 0x00, 0x00, 0x00]);
        transport.ReadResults.Enqueue([0x04]);
        transport.ReadResults.Enqueue([0x62, 0xF3, 0x40, 0x00, 0x00]);
        using var sensor = new Mpl3115a2(transport, i2cChannel: Ft260I2cChannel.Channel1);
        Mpl3115a2Event? reportedEvent = null;
        sensor.SetEventHandler((_, eventType) => reportedEvent = eventType);

        bool measured = await sensor.Measure();

        Assert.IsTrue(measured);
        Assert.AreEqual(Mpl3115a2Event.Update, reportedEvent);
        Assert.IsTrue(sensor.IsAltitudeValid);
        Assert.IsTrue(sensor.IsPressureValid);
        Assert.IsFalse(sensor.IsMeasurementActive);
        Assert.IsTrue(sensor.GetAltitudeMeter(out float altitude));
        Assert.AreEqual(100f, altitude);
        Assert.IsTrue(sensor.GetPressurePascal(out float pressure));
        Assert.AreEqual(101325f, pressure);

        Assert.AreEqual(10, transport.Operations.Count);
        CollectionAssert.AreEqual(
            Enumerable.Repeat<Ft260I2cChannel?>(Ft260I2cChannel.Channel1, 10).ToArray(),
            transport.Operations.Select(operation => operation.Channel).ToArray());
        CollectionAssert.AreEqual(new byte[] { 0x26, 0x04 }, transport.Operations[0].Data);
        CollectionAssert.AreEqual(new byte[] { 0x26, 0xB8 }, transport.Operations[1].Data);
        CollectionAssert.AreEqual(new byte[] { 0x13, 0x07 }, transport.Operations[2].Data);
        CollectionAssert.AreEqual(new byte[] { 0x26, 0xBA }, transport.Operations[3].Data);
        CollectionAssert.AreEqual(new byte[] { 0x00 }, transport.Operations[4].Data);
        CollectionAssert.AreEqual(new byte[] { 0x01 }, transport.Operations[5].Data);
        CollectionAssert.AreEqual(new byte[] { 0x26, 0x38 }, transport.Operations[6].Data);
        CollectionAssert.AreEqual(new byte[] { 0x13, 0x07 }, transport.Operations[7].Data);
        CollectionAssert.AreEqual(new byte[] { 0x26, 0x3A }, transport.Operations[8].Data);
        CollectionAssert.AreEqual(new byte[] { 0x00 }, transport.Operations[9].Data);
        Assert.AreEqual(1, transport.Operations[4].ReadLength);
        Assert.AreEqual(5, transport.Operations[5].ReadLength);
        Assert.AreEqual(1, transport.Operations[9].ReadLength);
    }

    [TestMethod]
    public async Task AltitudeNotReadyReportsErrorAndInvalidatesBothResults()
    {
        var transport = new FakeI2cTransport();
        transport.ReadResults.Enqueue([0x00]);
        using var sensor = new Mpl3115a2(transport);
        Mpl3115a2Event? reportedEvent = null;
        sensor.SetEventHandler((_, eventType) => reportedEvent = eventType);

        bool measured = await sensor.Measure();

        Assert.IsFalse(measured);
        Assert.AreEqual(Mpl3115a2Event.Error, reportedEvent);
        Assert.IsFalse(sensor.IsAltitudeValid);
        Assert.IsFalse(sensor.IsPressureValid);
        Assert.IsFalse(sensor.IsMeasurementActive);
        Assert.AreEqual(5, transport.Operations.Count);
    }
}
