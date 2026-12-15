using System.Reflection;
using FT260;

namespace FT260.Tests;

[TestClass]
public sealed class Mcp4725BehaviorTests
{
    [TestMethod]
    public void SetVoltageWritesScaledVolatileDacCode()
    {
        var stream = new FakeHidStream();
        using Ft260 bridge = CreateBridge(stream);
        var dac = new Mcp4725(bridge, 0x60, 3300);

        dac.SetVoltage(1650);

        CollectionAssert.AreEqual(
            new byte[] { 0xD0, 0x60, 0x06, 0x03, 0x40, 0x80, 0x00 },
            stream.OutputReports.Single());
    }

    [TestMethod]
    public void SetVoltageAtReferenceVoltageUsesMaximumDacCode()
    {
        var stream = new FakeHidStream();
        using Ft260 bridge = CreateBridge(stream);
        var dac = new Mcp4725(bridge, 0x60, 3300);

        dac.SetVoltage(3300);

        CollectionAssert.AreEqual(
            new byte[] { 0xD0, 0x60, 0x06, 0x03, 0x40, 0xFF, 0xF0 },
            stream.OutputReports.Single());
    }

    [TestMethod]
    public void SetVoltageRejectsValuesOutsideReferenceRange()
    {
        var stream = new FakeHidStream();
        using Ft260 bridge = CreateBridge(stream);
        var dac = new Mcp4725(bridge, 0x60, 3300);

        Assert.Throws<ArgumentOutOfRangeException>(() => dac.SetVoltage(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => dac.SetVoltage(3301));
        Assert.AreEqual(0, stream.WriteCount);
    }

    [TestMethod]
    public void ConstructorRejectsAddressOutsideMcp4725Range()
    {
        var stream = new FakeHidStream();
        using Ft260 bridge = CreateBridge(stream);

        Assert.Throws<ArgumentOutOfRangeException>(() => new Mcp4725(bridge, 0x68, 3300));
    }

    [TestMethod]
    public void FindMcp4725AddressSkipsAddressNackAndReturnsRespondingDevice()
    {
        var stream = new FakeHidStream();
        stream.Statuses.Enqueue(0x04);
        stream.InputReports.Enqueue([0xD0, 0x03, 0x80, 0x00, 0x00]);
        stream.InputReports.Enqueue([0xD0, 0x03, 0x80, 0x80, 0x00]);
        using Ft260 bridge = CreateBridge(stream);

        byte address = Mcp4725.FindMcp4725Address(bridge);

        Assert.AreEqual((byte)0x61, address);
        Assert.AreEqual(2, stream.OutputReports.Count);
        Assert.AreEqual((byte)0x60, stream.OutputReports[0][1]);
        Assert.AreEqual((byte)0x61, stream.OutputReports[1][1]);
    }

    private static Ft260 CreateBridge(FakeHidStream stream)
    {
        var driver = new Ft260(new FakeHidDevice(stream))
        {
            PreTransferDelayMs = 0
        };

        typeof(Ft260)
            .GetField("_stream", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(driver, stream);
        return driver;
    }
}
