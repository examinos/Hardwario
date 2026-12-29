using FT260;
using FT260.Interfaces;
using FT260.Sensors;
using FT260.Types;

namespace HDC2080.Tests;

[TestClass]
[TestCategory("Hardware")]
[DoNotParallelize]
public sealed class Hdc2080HardwareTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task DetectsHdc2080AndReadsPlausibleHumidityAndTemperature()
    {
        using Ft260 bridge = OpenBridge();

        foreach (Ft260I2cChannel channel in Enum.GetValues<Ft260I2cChannel>())
        {
            for (byte address = 0x40; address <= 0x41; address++)
            {
                try
                {
                    _ = bridge.I2c.ReadRegister8(channel, address, 0x04);
                }
                catch (Ft260I2cException exception) when (exception.Status.AddressNotAcknowledged)
                {
                    continue;
                }

                using var sensor = new Hdc2080(bridge.I2c, channel, address);
                bool measured = await sensor.Measure();

                Assert.IsTrue(measured,
                    $"HDC2080 at 0x{address:X2} on {channel} did not complete a measurement.");
                Assert.IsTrue(sensor.GetHumidityRaw(out ushort humidityRaw),
                    "HDC2080 did not expose a valid raw humidity measurement.");
                Assert.IsTrue(sensor.GetHumidityPercentage(out float humidity),
                    "HDC2080 did not expose a valid humidity measurement.");
                Assert.IsTrue(float.IsFinite(humidity) && humidity is >= 0f and <= 100f,
                    $"HDC2080 returned an implausible humidity: {humidity:F2}%.");
                Assert.IsTrue(sensor.GetTemperatureCelsius(out float celsius),
                    "HDC2080 did not expose a valid Celsius measurement.");
                Assert.IsTrue(float.IsFinite(celsius) && celsius is >= -40f and <= 125f,
                    $"HDC2080 returned an implausible temperature: {celsius:F2} °C.");

                byte manufacturerIdLow = bridge.I2c.ReadRegister8(channel, address, 0xFC);
                byte manufacturerIdHigh = bridge.I2c.ReadRegister8(channel, address, 0xFD);
                byte deviceIdLow = bridge.I2c.ReadRegister8(channel, address, 0xFE);
                byte deviceIdHigh = bridge.I2c.ReadRegister8(channel, address, 0xFF);
                byte humidityLow = bridge.I2c.ReadRegister8(channel, address, 0x02);
                byte humidityHigh = bridge.I2c.ReadRegister8(channel, address, 0x03);

                TestContext.WriteLine(
                    $"HDC2080 at 0x{address:X2} on {channel}: ID {manufacturerIdHigh:X2}{manufacturerIdLow:X2}/" +
                    $"{deviceIdHigh:X2}{deviceIdLow:X2}, humidity bytes {humidityHigh:X2} {humidityLow:X2}, " +
                    $"raw 0x{humidityRaw:X4} ({humidity:F4}% RH), {celsius:F2} °C.");
                return;
            }
        }

        Assert.Fail("No HDC2080 acknowledged on I2C mux channels 0 or 1 at addresses 0x40-0x41.");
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
