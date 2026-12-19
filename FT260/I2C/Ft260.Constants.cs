namespace FT260;

public sealed partial class Ft260
{
    private const int HidReportSize = 64;
    private const int MaxWritePayload = Ft260ReportProtocol.MaximumI2cDataLength;
}
