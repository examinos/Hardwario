using FT260.Reports;
using FT260.Types;

namespace FT260;

public sealed partial class Ft260Uart
{
    /// <summary>Reads and decodes the A1 system-status feature report.</summary>
    public Ft260SystemStatus GetSystemStatus()
    {
        lock (_sync)
        {
            EnsureUartOpen();
            byte[] report = Tf260Reports.CreateSystemStatusReport();
            GetFeature(report);
            return Tf260Reports.ParseSystemStatus(report);
        }
    }

    /// <summary>Reads and decodes the E0 UART settings feature report.</summary>
    public Ft260UartSettings GetUartSettings()
    {
        lock (_sync)
        {
            EnsureUartOpen();
            byte[] report = Tf260Reports.CreateUartSettingsReport();
            GetFeature(report);
            return Tf260Reports.ParseUartSettings(report);
        }
    }

    /// <summary>Reads and decodes the E2 DCD and ring-indicator feature report.</summary>
    public Ft260UartDcdRiStatus GetDcdRiStatus()
    {
        lock (_sync)
        {
            EnsureUartOpen();
            byte[] report = Tf260Reports.CreateUartDcdRiStatusReport();
            GetFeature(report);
            return Tf260Reports.ParseUartDcdRiStatus(report);
        }
    }

    /// <summary>Dequeues a parsed B1 UART interrupt status report received while reading UART data.</summary>
    public bool TryReadInterruptStatus(out Ft260UartInterruptStatus? report) =>
        _pendingInterruptReports.TryDequeue(out report);
}
