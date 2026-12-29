using FT260;
using FT260.Interfaces;
using INA219;

namespace INA219.Tests;

[TestClass]
[TestCategory("Hardware")]
[DoNotParallelize]
public sealed class Ina219HardwareTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void Ina219RespondsOnChannel1ButNotChannel0()
    {
        using Ft260 bridge = OpenBridge();
        var monitor = new Ina219(bridge.I2c);

        bridge.I2c.SelectChannel(Ft260I2cChannel.Channel0);
        Ina219CommunicationException channel0Failure = Assert.Throws<Ina219CommunicationException>(
            () => monitor.ReadConfigurationRegister());
        Assert.IsInstanceOfType<Ft260I2cException>(channel0Failure.InnerException);
        var channel0TransportFailure = (Ft260I2cException)channel0Failure.InnerException!;
        Assert.IsTrue(channel0TransportFailure.Status.AddressNotAcknowledged,
            $"Expected no INA219 at address 0x{monitor.Address:X2} on channel 0, got status {channel0TransportFailure.Status}.");

        bridge.I2c.SelectChannel(Ft260I2cChannel.Channel1);
        ushort configuration = monitor.ReadConfigurationRegister();
        Ina219ConfigurationFlags configurationFlags = monitor.ReadConfigurationFlags();
        ushort busVoltageRegister = monitor.ReadBusVoltageRegister();
        double busVoltageVolts = Ina219.ConvertBusVoltageVolts(busVoltageRegister);

        Assert.AreNotEqual((ushort)0xFFFF, configuration,
            "INA219 returned an invalid all-ones configuration register.");
        Assert.IsTrue(double.IsFinite(busVoltageVolts) && busVoltageVolts >= 0 && busVoltageVolts <= 32.8,
            $"INA219 returned an implausible bus voltage: {busVoltageVolts:F3} V.");

        TestContext.WriteLine(
            $"INA219 at 0x{monitor.Address:X2} acknowledged on channel 1 (configuration 0x{configuration:X4}: {configurationFlags}, bus voltage {busVoltageVolts:F3} V); channel 0 correctly NACKed.");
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
