namespace FT260;

public sealed partial class Ft260Uart
{
    private const byte ReportSystemSetting = 0xA1;
    private const byte ReportUartDataMin = 0xF0;
    private const byte ReportUartDataMax = 0xFE;
    private const byte ReportUartInterruptStatus = 0xB1;
    private const byte ConfigureUartCommand = 0x41;
    private const byte SetUartBreakCommand = 0x46;
    private const int MaximumPayloadLength = 60;
}
