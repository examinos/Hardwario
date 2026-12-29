using FT260.Interfaces;
using FT260.Reports;
using FT260.Types;

namespace FT260;

/// <summary>GPIO operations for an FT260 device.</summary>
public sealed class Ft260Gpio : IFt260Gpio
{
    private readonly Ft260HidTransport _transport;

    internal Ft260Gpio(Ft260HidTransport transport)
    {
        _transport = transport;
    }

    /// <summary>Reads and decodes the B0 GPIO state feature report.</summary>
    public Ft260GpioState GetGpioState()
    {
        lock (_transport.Sync)
        {
            byte[] report = Ft260Reports.CreateGpioReadReport();
            _transport.GetFeature(report);
            return Ft260Reports.ParseGpioState(report);
        }
    }

    /// <summary>Writes GPIO values and directions using the B0 feature report.</summary>
    /// <param name="state">GPIO0-GPIO5 and GPIOA-GPIOH values and directions.</param>
    public void SetGpioState(Ft260GpioState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        lock (_transport.Sync)
            _transport.SetFeature(Ft260Reports.CreateGpioWriteReport(state));
    }
}
