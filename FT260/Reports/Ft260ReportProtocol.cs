using System.Buffers.Binary;
using System.Runtime.CompilerServices;

namespace FT260;

/// <summary>Low-level FT260 HID report definitions, builders, and response parsers.</summary>
/// <remarks>
/// All reports begin with the report ID at byte 0. Feature requests and responses use the HID
/// control pipe; I2C/UART data reports and B1 use interrupt endpoints. Multi-byte integers in A1,
/// C2, C0, and E0 are little-endian. Data report IDs select payload capacity in four-byte steps;
/// the length field identifies valid bytes. Parsers reject truncated or mismatched report layouts.
/// </remarks>
public static class Ft260ReportProtocol
{
    public const int HidReportSize = 64;
    public const int MaximumUartDataLength = 60;

    /// <summary>Checks whether a report ID is listed in AN_394 section 4.3 or retained for compatibility.</summary>
    public static bool IsKnownReportId(byte reportId) =>
        reportId is 0xA0 or 0xA1 or 0xB0 or 0xB1 or 0xC0 or 0xC2 or 0xDF or 0xE0 or 0xE2 or
            (>= 0xD0 and <= 0xDE) or (>= 0xF0 and <= 0xFE);




    /// <summary>Decodes the B1 Interrupt Report (AN_394 section 4.8) and preserves its raw bytes.</summary>
    public static Ft260UartInterruptStatus ParseUartInterruptStatus(ReadOnlySpan<byte> report)
    {
        ValidateReport(report, Ft260ReportId.UartInterruptStatus, 3);
        return new Ft260UartInterruptStatus(
            (report[1] & 0x01) != 0,
            (report[2] & 0x01) != 0,
            (report[2] & 0x02) != 0,
            (report[2] & 0x04) != 0,
            (report[2] & 0x08) != 0,
            report[1], report[2], report.ToArray());
    }















    private static byte[] CreateFeatureInputReport(Ft260ReportId reportId)
    {
        byte[] report = new byte[HidReportSize];
        report[0] = (byte)reportId;
        return report;
    }



    private static void ValidateReport(ReadOnlySpan<byte> report, Ft260ReportId expectedId, int minimumLength)
    {
        if (report.Length < minimumLength || report[0] != (byte)expectedId)
            throw InvalidReport($"Expected report 0x{(byte)expectedId:X2} with at least {minimumLength} bytes.");
    }

    private static Ft260Exception InvalidReport(string message) => new($"Invalid FT260 HID report: {message}");

}
