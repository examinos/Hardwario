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
    public const int MaximumI2cDataLength = 60;
    public const int MaximumUartDataLength = 60;

    /// <summary>Checks whether a report ID is listed in AN_394 section 4.3 or retained for compatibility.</summary>
    public static bool IsKnownReportId(byte reportId) =>
        reportId is 0xA0 or 0xA1 or 0xB0 or 0xB1 or 0xC0 or 0xC2 or 0xDF or 0xE0 or 0xE2 or
            (>= 0xD0 and <= 0xDE) or (>= 0xF0 and <= 0xFE);




    /// <summary>Builds A1 requests from AN_394 sections 4.4.3-4.4.24 into a zero-padded 64-byte report.</summary>
    public static byte[] BuildSystemRequest(Ft260SystemRequest request, ReadOnlySpan<byte> parameters)
    {
        if (!Enum.IsDefined(request))
            throw new ArgumentOutOfRangeException(nameof(request), request, "Unknown catalogued FT260 system request.");
        if (parameters.Length > HidReportSize - 2)
            throw new ArgumentOutOfRangeException(nameof(parameters));

        byte[] report = new byte[HidReportSize];
        report[0] = (byte)Ft260ReportId.SystemStatus;
        report[1] = (byte)request;
        parameters.CopyTo(report.AsSpan(2));
        return report;
    }

    /// <summary>Creates a feature-input buffer for C0 Get I2C Status (AN_394 section 4.5.1).</summary>
    public static byte[] CreateI2cStatusReport() => CreateFeatureInputReport(Ft260ReportId.I2cStatus);

    /// <summary>Decodes C0 Get I2C Status (AN_394 section 4.5.1), including its little-endian bus clock.</summary>
    public static Ft260I2cStatus ParseI2cStatus(ReadOnlySpan<byte> report)
    {
        ValidateReport(report, Ft260ReportId.I2cStatus, 5);
        return new Ft260I2cStatus(report[1], BinaryPrimitives.ReadUInt16LittleEndian(report.Slice(2, 2)));
    }

    /// <summary>Builds a D0-DE I2C Write Request (AN_394 section 4.5.2) with the smallest fitting report ID.</summary>
    public static byte[] BuildI2cDataReport(byte address, ReadOnlySpan<byte> payload, Ft260I2cFlags condition)
    {
        ValidateI2cAddress(address);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(payload.Length);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(payload.Length, MaximumI2cDataLength);
        if (!Enum.IsDefined(condition))
            throw new ArgumentOutOfRangeException(nameof(condition), condition, "Unsupported I2C condition.");

        byte[] report = new byte[payload.Length + 4];
        report[0] = (byte)((byte)Ft260ReportId.I2cDataFirst + (payload.Length - 1) / 4);
        report[1] = address;
        report[2] = (byte)condition;
        report[3] = checked((byte)payload.Length);
        payload.CopyTo(report.AsSpan(4));
        return report;
    }

    private static void ValidateI2cDataOutputReport(ReadOnlySpan<byte> report)
    {
        if (report[0] is < 0xD0 or > 0xDE || report.Length < 5 || report[1] > 0x7F ||
            !Enum.IsDefined((Ft260I2cFlags)report[2]))
            throw InvalidReport("Malformed I2C data report header.");

        int length = report[3];
        int reportCapacity = (report[0] - 0xD0 + 1) * 4;
        if (length is < 1 or > MaximumI2cDataLength || length > reportCapacity || report.Length != length + 4)
            throw InvalidReport($"Malformed I2C data length {length} for report ID 0x{report[0]:X2}.");
    }

    /// <summary>Builds a C2 I2C Read Request (AN_394 section 4.5.3).</summary>
    public static byte[] BuildI2cReadRequest(byte address, int length, Ft260I2cFlags condition)
    {
        ValidateI2cAddress(address);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(length);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(length, ushort.MaxValue);
        if (!Enum.IsDefined(condition))
            throw new ArgumentOutOfRangeException(nameof(condition), condition, "Unsupported I2C condition.");

        byte[] report = new byte[5];
        report[0] = (byte)Ft260ReportId.I2cReadRequest;
        report[1] = address;
        report[2] = (byte)condition;
        BinaryPrimitives.WriteUInt16LittleEndian(report.AsSpan(3), checked((ushort)length));
        return report;
    }

    private static void ValidateI2cReadRequestOutput(ReadOnlySpan<byte> report)
    {
        if (report.Length != 5 || report[1] > 0x7F || !Enum.IsDefined((Ft260I2cFlags)report[2]) ||
            BinaryPrimitives.ReadUInt16LittleEndian(report.Slice(3, 2)) == 0)
            throw InvalidReport("Malformed C2 I2C read request.");
    }

    /// <summary>Parses a D0-DE I2C Input Report (AN_394 section 4.5.4), checking length against the selected capacity.</summary>
    public static byte[] ParseI2cDataReport(ReadOnlySpan<byte> report, int expectedLength)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(expectedLength);
        if (report.Length < 2)
            throw InvalidReport("I2C report is shorter than its header.");
        if (report[0] is < 0xD0 or > 0xDE)
            throw InvalidReport($"Unexpected I2C report ID 0x{report[0]:X2}.");

        int length = report[1];
        int reportCapacity = (report[0] - 0xD0 + 1) * 4;
        if (length is < 1 or > MaximumI2cDataLength || length > expectedLength || length > reportCapacity ||
            report.Length < length + 2)
            throw InvalidReport($"Invalid I2C payload length {length}; expected at most {expectedLength} bytes.");

        return report.Slice(2, length).ToArray();
    }

    /// <summary>Validates raw C2 and D0-DE output reports, dispatching to their section-specific layouts.</summary>
    public static void ValidateI2cOutputReport(ReadOnlySpan<byte> report)
    {
        if (report.IsEmpty)
            throw InvalidReport("I2C output report is empty.");

        if (report[0] == (byte)Ft260ReportId.I2cReadRequest)
        {
            ValidateI2cReadRequestOutput(report);
            return;
        }

        ValidateI2cDataOutputReport(report);
    }

    /// <summary>Creates a feature-input buffer for E0 Get UART Settings (AN_394 section 4.6.1).</summary>
    public static byte[] CreateUartStatusReport() => CreateFeatureInputReport(Ft260ReportId.UartStatus);

    /// <summary>Decodes E0 Get UART Settings (AN_394 section 4.6.1), bytes 1 through 9.</summary>
    public static Ft260UartStatus ParseUartStatus(ReadOnlySpan<byte> report)
    {
        ValidateReport(report, Ft260ReportId.UartStatus, 10);
        if (report[1] > (byte)Ft260UartFlowControl.NoFlowControl)
            throw InvalidReport($"Unsupported UART mode value {report[1]}.");
        if (!Enum.IsDefined((Ft260UartDataBits)report[6]) || !Enum.IsDefined((Ft260UartParity)report[7]) ||
            !Enum.IsDefined((Ft260UartStopBits)report[8]) || report[9] > 1)
            throw InvalidReport("UART status contains an unsupported frame setting.");

        return new Ft260UartStatus(
            (Ft260UartFlowControl)report[1],
            BinaryPrimitives.ReadUInt32LittleEndian(report.Slice(2, 4)),
            (Ft260UartDataBits)report[6],
            (Ft260UartParity)report[7],
            (Ft260UartStopBits)report[8],
            report[9] != 0,
            report.ToArray());
    }

    /// <summary>Builds F0-FE UART Write Request data (AN_394 section 4.6.2) using one grouped method.</summary>
    public static byte[] BuildUartDataReport(ReadOnlySpan<byte> payload)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(payload.Length);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(payload.Length, MaximumUartDataLength);

        byte[] report = new byte[payload.Length + 2];
        report[0] = (byte)((byte)Ft260ReportId.UartDataFirst + (payload.Length - 1) / 4);
        report[1] = checked((byte)payload.Length);
        payload.CopyTo(report.AsSpan(2));
        return report;
    }

    /// <summary>Parses F0-FE UART Input Reports (AN_394 section 4.6.3), validating the payload capacity.</summary>
    public static byte[] ParseUartDataReport(ReadOnlySpan<byte> report)
    {
        if (report.Length < 2)
            throw InvalidReport("UART report is shorter than its header.");

        int length = report[1];
        int reportCapacity = (report[0] - (byte)Ft260ReportId.UartDataFirst + 1) * 4;
        if (report[0] < (byte)Ft260ReportId.UartDataFirst || report[0] > (byte)Ft260ReportId.UartDataLast ||
            length is < 1 or > MaximumUartDataLength || length > reportCapacity || report.Length < length + 2)
        {
            throw InvalidReport($"Invalid UART report ID 0x{report[0]:X2} or payload length {length}.");
        }

        return report.Slice(2, length).ToArray();
    }

    /// <summary>Creates a feature-input buffer for E2 Get DCD &amp; RI Status (AN_394 section 4.6.4).</summary>
    public static byte[] CreateUartModemStatusReport() => CreateFeatureInputReport(Ft260ReportId.UartRiDcdStatus);

    /// <summary>Decodes E2 Get DCD &amp; RI Status (AN_394 section 4.6.4).</summary>
    public static Ft260UartModemStatus ParseUartModemStatus(ReadOnlySpan<byte> report)
    {
        ValidateReport(report, Ft260ReportId.UartRiDcdStatus, 2);
        return new Ft260UartModemStatus((report[1] & 0x01) != 0, (report[1] & 0x02) != 0, report[1]);
    }

    /// <summary>Creates a feature-input buffer for B0 GPIO Read Request (AN_394 section 4.7.2).</summary>
    public static byte[] CreateGpioReport() => CreateFeatureInputReport(Ft260ReportId.Gpio);

    /// <summary>Builds a B0 GPIO Write Request (AN_394 section 4.7.1), preserving the report's reserved bytes.</summary>
    public static byte[] BuildGpioReport(Ft260GpioState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(state.RawReport);
        if (state.RawReport.Length != HidReportSize || state.RawReport[0] != (byte)Ft260ReportId.Gpio)
            throw InvalidReport("Expected a 64-byte B0 GPIO report as the source for the output report.");

        byte[] report = state.RawReport.ToArray();
        report[1] = state.Gpio0To5Values;
        report[2] = state.Gpio0To5Directions;
        report[3] = state.GpioAToHValues;
        report[4] = state.GpioAToHDirections;
        return report;
    }

    /// <summary>Decodes B0 GPIO Read Request values and directions (AN_394 section 4.7.2).</summary>
    public static Ft260GpioState ParseGpioState(ReadOnlySpan<byte> report)
    {
        ValidateReport(report, Ft260ReportId.Gpio, 5);
        return new Ft260GpioState(report[1], report[2], report[3], report[4], report.ToArray());
    }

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


    private static void ValidateI2cAddress(byte address)
    {
        if (address > 0x7F)
            throw new ArgumentOutOfRangeException(nameof(address), "I2C address must be an unshifted 7-bit value.");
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
