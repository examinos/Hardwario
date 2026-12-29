using FT260;
using FT260.Interfaces;
using FT260.Sensors;
using FT260.Types;

namespace TMP112.Tests;

[TestClass]
[TestCategory("Hardware")]
[DoNotParallelize]
public sealed class Tmp112HardwareTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task DetectsTmp112AndReadsPlausibleTemperature()
    {
        using Ft260 bridge = OpenBridge();

        foreach (Ft260I2cChannel channel in Enum.GetValues<Ft260I2cChannel>())
        {
            for (byte address = 0x48; address <= 0x4B; address++)
            {
                try
                {
                    _ = bridge.ReadRegister8(channel, address, 0x01);
                }
                catch (Ft260I2cException exception) when (exception.Status.AddressNotAcknowledged)
                {
                    continue;
                }

                using var sensor = new Tmp112(bridge, channel, address);
                bool measured = await sensor.MeasureAsync();

                Assert.IsTrue(measured,
                    $"TMP112 at 0x{address:X2} on {channel} did not complete a measurement.");
                Assert.IsTrue(sensor.TryGetTemperatureCelsius(out float celsius),
                    "TMP112 did not expose a valid Celsius measurement.");
                Assert.IsTrue(float.IsFinite(celsius) && celsius is >= -55f and <= 125f,
                    $"TMP112 returned an implausible temperature: {celsius:F2} °C.");

                TestContext.WriteLine(
                    $"TMP112 at 0x{address:X2} on {channel}: {celsius:F2} °C.");
                return;
            }
        }

        Assert.Fail("No TMP112 acknowledged on I2C mux channels 0 or 1 at addresses 0x48-0x4B.");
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
