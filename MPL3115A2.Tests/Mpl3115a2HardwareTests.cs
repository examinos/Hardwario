using FT260;
using FT260.Interfaces;
using FT260.Sensors;

namespace MPL3115A2.Tests;

[TestClass]
[TestCategory("Hardware")]
[DoNotParallelize]
public sealed class Mpl3115a2HardwareTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task DetectsMpl3115a2AndReadsPlausibleAltitudeAndPressure()
    {
        using Ft260 bridge = OpenBridge();

        foreach (Ft260I2cChannel channel in Enum.GetValues<Ft260I2cChannel>())
        {
            const byte address = 0x60;
            byte identity;
            try
            {
                identity = bridge.I2c.ReadRegister8(channel, address, 0x0C);
            }
            catch (Ft260I2cException exception) when (exception.Status.AddressNotAcknowledged)
            {
                continue;
            }

            if (identity != 0xC4)
                continue;

            using var sensor = new Mpl3115a2(bridge.I2c, channel, address);
            sensor.ReferenceSeaLevelPressurePascal = 101280.0f; // Set reference sea level pressure for accurate altitude readings
            sensor.SiteAltitudeMeter= 310.0f; // Set site altitude for accurate pressure readings

            bool measured = await sensor.Measure();

            Assert.IsTrue(measured,
                $"MPL3115A2 at 0x{address:X2} on {channel} did not complete a measurement.");
            Assert.IsTrue(sensor.GetCorrectedAltitudeMeter(out float altitude),
                "MPL3115A2 did not expose a valid altitude measurement.");
            Assert.IsTrue(float.IsFinite(altitude) && altitude is >= -500f and <= 9000f,
                $"MPL3115A2 returned an implausible altitude: {altitude:F2} m.");
            Assert.IsTrue(sensor.GetSeaLevelPressurePascal(out float pressure),
                "MPL3115A2 did not expose a valid pressure measurement.");
            Assert.IsTrue(float.IsFinite(pressure) && pressure is >= 20000f and <= 110000f,
                $"MPL3115A2 returned an implausible pressure: {pressure:F2} Pa.");

            TestContext.WriteLine(
                $"MPL3115A2 at 0x{address:X2} on {channel}: {altitude:F2} m, {pressure:F2} Pa.");
            return;
        }

        Assert.Fail("No MPL3115A2 acknowledged on I2C mux channels 0 or 1 at address 0x60.");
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
