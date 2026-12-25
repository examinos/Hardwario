using FT260;

namespace FT260.Tests;

[TestClass]
[TestCategory("Hardware")]
[DoNotParallelize]
public sealed class Ft260HardwareTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void GetChipVersionReadsFromPhysicalBridge()
    {
        using Ft260 bridge = OpenBridge();

        Ft260ChipVersion chipVersion = bridge.GetChipVersion();

        Assert.AreEqual(64, chipVersion.RawReport.Length);
        Assert.AreEqual(0xA0, chipVersion.RawReport[0]);
        Assert.AreEqual((ushort)((chipVersion.RawReport[1] << 8) | chipVersion.RawReport[2]), chipVersion.PartNumber);
        Assert.AreEqual(chipVersion.RawReport[3], chipVersion.MinorVersion);
        Assert.AreEqual(chipVersion.RawReport[4], chipVersion.MajorVersion);
    }

    [TestMethod]
    public void GetI2cStatusReportsInitializedController()
    {
        using Ft260 bridge = OpenBridge();

        Ft260I2cStatus status = bridge.GetI2cStatus();

        Assert.AreEqual((ushort)100, status.ClockKhz, "The bridge was not initialized at 100 kHz.");
        Assert.IsFalse(status.ControllerBusy, "The I2C controller is unexpectedly busy.");
        Assert.IsFalse(status.Error, $"The I2C controller reports an error (status {status}).");
    }

    [TestMethod]
    public void SetBridgeLedTogglesAndRestoresPhysicalLed()
    {
        using Ft260 bridge = OpenBridge();
        bool originalState = bridge.GetBridgeLed();
        bool toggledState = !originalState;

        try
        {
            bridge.SetBridgeLed(toggledState);
            Assert.AreEqual(toggledState, bridge.GetBridgeLed(), "The bridge LED did not change state.");
            Thread.Sleep(TimeSpan.FromMilliseconds(500));
        }
        finally
        {
            bridge.SetBridgeLed(originalState);
        }

        Assert.AreEqual(originalState, bridge.GetBridgeLed(), "The bridge LED was not restored to its original state.");
    }

    private static Ft260 OpenBridge()
    {
        var bridge = new Ft260();
        try
        {
            bridge.Open();
            return bridge;
        }
        catch
        {
            bridge.Dispose();
            throw;
        }
    }
}
