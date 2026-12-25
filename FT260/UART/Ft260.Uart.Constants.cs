using FT260.Reports;

namespace FT260;

public sealed partial class Ft260Uart
{
    private const byte ReportUartDataMin = 0xF0;
    private const byte ReportUartDataMax = 0xFE;
    private const byte ReportUartInterruptStatus = 0xB1;
    private const int MaximumPayloadLength = Tf260Reports.MaximumUartDataLength;
}
