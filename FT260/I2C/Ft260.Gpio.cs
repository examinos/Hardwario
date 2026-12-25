namespace FT260;

public sealed partial class Ft260
{
    private const byte GpioHMask = 0x80;

    /// <summary>
    /// Reads the Hardwario Bridge status LED output, connected to GPIOH.
    /// </summary>
    /// <remarks>
    /// The 64-byte GPIO feature report (ID 0xB0) is laid out as follows:
    /// byte 0 is the report ID; byte 1 contains GPIO0-GPIO5 output values;
    /// byte 2 contains their directions; byte 3 contains GPIOA-GPIOH output
    /// values; and byte 4 contains their directions. Bytes 5-63 are unused
    /// here. Each bit corresponds to one pin, with bit 7 (mask 0x80) selecting
    /// GPIOH in byte 3, where the LED is connected.
    /// </remarks>
    public bool GetBridgeLed()
    {
        Ft260GpioState gpio = GetGpioState();
        return (gpio.GpioAToHValues & GpioHMask) != 0;
    }

    /// <summary>
    /// Sets the Hardwario Bridge status LED, connected to GPIOH.
    /// </summary>
    /// <remarks>
    /// The 64-byte GPIO feature report (ID 0xB0) is laid out as follows:
    /// byte 0 is the report ID; byte 1 contains GPIO0-GPIO5 output values;
    /// byte 2 contains their directions; byte 3 contains GPIOA-GPIOH output
    /// values; and byte 4 contains their directions. Bytes 5-63 are unused
    /// here. Each bit corresponds to one pin, with bit 7 (mask 0x80) selecting
    /// GPIOH in byte 3 for its output value and byte 4 for its direction.
    /// </remarks>
    public void SetBridgeLed(bool enabled)
    {
        lock (_sync)
        {
            Ft260GpioState gpio = GetGpioState();
            byte gpioValues = enabled
                ? (byte)(gpio.GpioAToHValues | GpioHMask)
                : (byte)(gpio.GpioAToHValues & ~GpioHMask);
            Ft260GpioState updatedGpio = gpio with
            {
                GpioAToHValues = gpioValues,
                GpioAToHDirections = (byte)(gpio.GpioAToHDirections | GpioHMask)
            };
            SetFeatureReport(Ft260ReportProtocol.BuildGpioReport(updatedGpio));
        }
    }
}
