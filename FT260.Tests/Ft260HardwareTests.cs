using FT260.Types;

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

        Ft260ChipVersion chipVersion = bridge.System.GetChipVersion();

        Assert.AreNotEqual((ushort)0, chipVersion.PartNumber);
    }

    [TestMethod]
    public void GetI2cStatusReportsInitializedController()
    {
        using Ft260 bridge = OpenBridge();

        Ft260I2cStatus status = bridge.I2c.GetI2cStatus();

        Assert.AreEqual((ushort)100, status.ClockKhz, "The bridge was not initialized at 100 kHz.");
        Assert.IsFalse(status.ControllerBusy, "The I2C controller is unexpectedly busy.");
        Assert.IsFalse(status.Error, $"The I2C controller reports an error (status {status}).");
    }

    [TestMethod]
    public void SetGpioStateTogglesAndRestoresPhysicalGpioH()
    {
        using Ft260 bridge = OpenBridge();
        Ft260GpioState original = bridge.Gpio.GetGpioState();
        bool originalState = (original.ExtendedValues & Ft260GpioEx.GpioH) != 0;
        bool toggledState = !originalState;

        Ft260GpioState toggled = original with
        {
            ExtendedValues = toggledState
                ? original.ExtendedValues | Ft260GpioEx.GpioH
                : original.ExtendedValues & ~Ft260GpioEx.GpioH,
            ExtendedDirections = original.ExtendedDirections | Ft260GpioEx.GpioH
        };

        try
        {
            bridge.Gpio.SetGpioState(toggled);
            Ft260GpioState afterToggle = bridge.Gpio.GetGpioState();
            Assert.AreEqual(toggledState, (afterToggle.ExtendedValues & Ft260GpioEx.GpioH) != 0,
                "The GPIOH output did not change state.");
            Thread.Sleep(TimeSpan.FromMilliseconds(500));
        }
        finally
        {
            bridge.Gpio.SetGpioState(original);
        }

        Ft260GpioState afterRestore = bridge.Gpio.GetGpioState();
        Assert.AreEqual(originalState, (afterRestore.ExtendedValues & Ft260GpioEx.GpioH) != 0,
            "GPIOH was not restored to its original state.");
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
