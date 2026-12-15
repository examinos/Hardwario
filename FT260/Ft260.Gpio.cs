namespace FT260;

public sealed partial class Ft260
{
    /// <summary>
    /// Reads the Hardwario Bridge status LED output, connected to GPIOH.
    /// </summary>
    public bool GetBridgeLed()
    {
        lock (_sync)
        {
            EnsureOpen();

            byte[] report = CreateReport();
            report[0] = ReportGpio;
            _stream!.GetFeature(report);

            if (report[0] != ReportGpio)
                throw new Ft260Exception(
                    $"Neočekávaný GPIO report 0x{report[0]:X2}.");

            return (report[3] & 0x80) != 0;
        }
    }

    /// <summary>
    /// Sets the Hardwario Bridge status LED, connected to GPIOH.
    /// </summary>
    public void SetBridgeLed(bool enabled)
    {
        lock (_sync)
        {
            EnsureOpen();

            byte[] report = CreateReport();
            report[0] = ReportGpio;
            _stream!.GetFeature(report);

            if (report[0] != ReportGpio)
                throw new Ft260Exception(
                    $"Neočekávaný GPIO report 0x{report[0]:X2}.");

            const byte ledMask = 0x80;
            report[3] = enabled
                ? (byte)(report[3] | ledMask)
                : (byte)(report[3] & ~ledMask);
            report[4] |= ledMask;

            _stream.SetFeature(report);
        }
    }
}
