using FT260.Reports;
using FT260.Types;

namespace FT260;

public sealed partial class Ft260
{
    /// <summary>Reads and decodes the B0 GPIO state feature report.</summary>
    public Ft260GpioState GetGpioState()
    {
        lock (_sync)
        {
            EnsureOpen();
            byte[] report = Tf260Reports.CreateGpioReadReport();
            GetFeature(report);
            return Tf260Reports.ParseGpioState(report);
        }
    }

    /// <summary>Writes GPIO values and directions using the B0 feature report.</summary>
    /// <param name="state">GPIO0-GPIO5 and GPIOA-GPIOH values and directions.</param>
    public void SetGpioState(Ft260GpioState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        lock (_sync)
        {
            EnsureOpen();
            byte[] report = Tf260Reports.CreateGpioWriteReport(state);
            SetFeature(report);
        }
    }
}
