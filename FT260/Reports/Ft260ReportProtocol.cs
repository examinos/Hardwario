using System.Buffers.Binary;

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

    /// <summary>Builds a zero-padded 64-byte feature report for an A1 system request.</summary>
    public static byte[] BuildSystemRequest(Ft260SystemRequest request, ReadOnlySpan<byte> parameters)
    {
        if (!Enum.IsDefined(request))
            throw new ArgumentOutOfRangeException(nameof(request), request, "Unknown catalogued FT260 system request.");
        if (parameters.Length > HidReportSize - 2)
            throw new ArgumentOutOfRangeException(nameof(parameters));

        byte[] report = new byte[HidReportSize];
        report[0] = (byte)Ft260ReportId.SystemSetting;
        report[1] = (byte)request;
        parameters.CopyTo(report.AsSpan(2));
        return report;
    }

    /// <summary>Builds an output report requesting an I2C read.</summary>
    public static byte[] BuildI2cReadRequest(byte address, int length, Ft260I2cCondition condition)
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

    /// <summary>Builds an output report carrying one I2C data chunk.</summary>
    public static byte[] BuildI2cDataReport(byte address, ReadOnlySpan<byte> payload, Ft260I2cCondition condition)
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

    /// <summary>Builds an output report carrying one UART data chunk.</summary>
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

    /// <summary>Validates the structure of a raw I2C output report before transmission.</summary>
    public static void ValidateI2cOutputReport(ReadOnlySpan<byte> report)
    {
        if (report.IsEmpty)
            throw InvalidReport("I2C output report is empty.");

        if (report[0] == (byte)Ft260ReportId.I2cReadRequest)
        {
            if (report.Length != 5 || report[1] > 0x7F || !Enum.IsDefined((Ft260I2cCondition)report[2]) ||
                BinaryPrimitives.ReadUInt16LittleEndian(report.Slice(3, 2)) == 0)
                throw InvalidReport("Malformed C2 I2C read request.");
            return;
        }

        if (report[0] is < 0xD0 or > 0xDE || report.Length < 5 || report[1] > 0x7F ||
            !Enum.IsDefined((Ft260I2cCondition)report[2]))
            throw InvalidReport("Malformed I2C data report header.");

        int length = report[3];
        if (length is < 1 or > MaximumI2cDataLength)
            throw InvalidReport($"Malformed I2C data length {length} for report ID 0x{report[0]:X2}.");

        byte expectedId = checked((byte)(0xD0 + (length - 1) / 4));
        if (report.Length != length + 4 || report[0] != expectedId)
            throw InvalidReport($"Malformed I2C data length {length} for report ID 0x{report[0]:X2}.");
    }

    /// <summary>Validates an I2C input data report and returns its payload.</summary>
    public static byte[] ParseI2cDataReport(ReadOnlySpan<byte> report, int expectedLength)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(expectedLength);
        if (report.Length < 2)
            throw InvalidReport("I2C report is shorter than its header.");

        int length = report[1];
        if (length is < 1 or > MaximumI2cDataLength || length > expectedLength || report.Length < length + 2)
            throw InvalidReport($"Invalid I2C payload length {length}; expected at most {expectedLength} bytes.");

        byte expectedId = checked((byte)((byte)Ft260ReportId.I2cDataFirst + (length - 1) / 4));
        if (report[0] != expectedId)
            throw InvalidReport($"Unexpected I2C report ID 0x{report[0]:X2}; expected 0x{expectedId:X2}.");

        return report.Slice(2, length).ToArray();
    }

    /// <summary>Validates a UART data input report and returns its payload.</summary>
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

    /// <summary>Decodes the A1 system-status feature input: status bytes 1-14 and reserved bytes 15-25.</summary>
    public static Ft260SystemStatus ParseSystemStatus(ReadOnlySpan<byte> report)
    {
        ValidateReport(report, Ft260ReportId.SystemSetting, 26);
        if (report[6] > (byte)Ft260UartFlowControl.NoFlowControl)
            throw InvalidReport($"Unsupported UART mode value {report[6]} in system status.");

        return new Ft260SystemStatus(
            report[1], report[2], report[3] != 0, report[4] != 0, report[5] != 0,
            (Ft260UartFlowControl)report[6], report[7] != 0, report[8], report[9], report[10],
            report[11] != 0, report[12] != 0, report[13], report[14] != 0, report.ToArray());
    }

    /// <summary>Decodes B0 GPIO values and directions from bytes 1-4.</summary>
    public static Ft260GpioState ParseGpioState(ReadOnlySpan<byte> report)
    {
        ValidateReport(report, Ft260ReportId.Gpio, 5);
        return new Ft260GpioState(report[1], report[2], report[3], report[4], report.ToArray());
    }

    /// <summary>Decodes the UART-status feature report (E0), bytes 1 through 9.</summary>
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

    /// <summary>Decodes C0 I2C status byte 1 and the little-endian clock in bytes 2-3; byte 4 is reserved.</summary>
    public static Ft260I2cStatus ParseI2cStatus(ReadOnlySpan<byte> report)
    {
        ValidateReport(report, Ft260ReportId.I2cStatus, 5);
        return new Ft260I2cStatus(report[1], BinaryPrimitives.ReadUInt16LittleEndian(report.Slice(2, 2)));
    }

    /// <summary>Decodes B1 interrupt flags from bytes 1-2 and preserves the raw report.</summary>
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

    /// <summary>Decodes UART RI/DCD feature report E2; byte 1 bit 0 is DCD and bit 1 is RI.</summary>
    public static Ft260UartModemStatus ParseUartModemStatus(ReadOnlySpan<byte> report)
    {
        ValidateReport(report, Ft260ReportId.UartRiDcdStatus, 2);
        return new Ft260UartModemStatus((report[1] & 0x01) != 0, (report[1] & 0x02) != 0, report[1]);
    }

    /// <summary>Returns whether an ID is in the report catalog, including the unlisted 0xDF compatibility value.</summary>
    public static bool IsKnownReportId(byte reportId) =>
        reportId is 0xA0 or 0xA1 or 0xB0 or 0xB1 or 0xC0 or 0xC2 or 0xDF or 0xE0 or 0xE2 or
            (>= 0xD0 and <= 0xDE) or (>= 0xF0 and <= 0xFE);

    private static void ValidateI2cAddress(byte address)
    {
        if (address > 0x7F)
            throw new ArgumentOutOfRangeException(nameof(address), "I2C address must be an unshifted 7-bit value.");
    }

    private static void ValidateReport(ReadOnlySpan<byte> report, Ft260ReportId expectedId, int minimumLength)
    {
        if (report.Length < minimumLength || report[0] != (byte)expectedId)
            throw InvalidReport($"Expected report 0x{(byte)expectedId:X2} with at least {minimumLength} bytes.");
    }

    private static Ft260Exception InvalidReport(string message) => new($"Invalid FT260 HID report: {message}");
}
