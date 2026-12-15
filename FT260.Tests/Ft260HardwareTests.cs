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

        byte[] report = bridge.GetChipVersion();

        Assert.AreEqual(64, report.Length);
        Assert.AreEqual(0xA0, report[0], "Unexpected FT260 chip-version report ID.");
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
