﻿using FT260.Types;

namespace FT260.Reports
{
    public static partial class Ft260Reports
    {
        public const int MaximumUartDataLength = 60;

        /// <summary>Creates an E0 Get UART Settings feature-input report (AN_394 section 4.6.1).</summary>
        public static byte[] CreateUartSettingsReport() =>
            [0xE0, 0, 0, 0, 0, 0, 0, 0, 0, 0];


        /// <summary>Parses an E0 Get UART Settings feature-input report (AN_394 section 4.6.1).</summary>
        public static Ft260UartSettings ParseUartSettings(byte[] report) =>
            ValidateReport(report, 0xE0, 10)
                ? new(
                    (Ft260UartFlowControl)report[1],
                    (uint)(report[2] | report[3] << 8 | report[4] << 16 | report[5] << 24),
                    (Ft260UartDataBits)report[6],
                    (Ft260UartParity)report[7],
                    (Ft260UartStopBits)report[8],
                    (report[9] != 0))
                : throw InvalidReport("Invalid UART Settings report.");



        /// <summary>Creates a UART Write Request interrupt-output report (AN_394 section 4.6.2).</summary>
        public static byte[] CreateUartWriteReport(ReadOnlySpan<byte> data)
        {
            ArgumentOutOfRangeException.ThrowIfZero(data.Length);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(data.Length, 60);

            int payloadSize = (data.Length + 3) & ~3;
            byte[] report = new byte[2 + payloadSize];

            report[0] = (byte)(0xF0 + payloadSize / 4 - 1);
            report[1] = (byte)data.Length;

            data.CopyTo(report.AsSpan(2));

            return report;
        }

        /// <summary>Validates a UART output data report (F0-FE, AN_394 section 4.6.2).</summary>
        public static void ValidateUartOutputReport(byte[] report)
        {
            if (report.Length < 2 || report[0] is < 0xF0 or > 0xFE)
                throw InvalidReport("Invalid UART output report header.");

            int length = report[1];
            int reportCapacity = (report[0] - 0xF0 + 1) * 4;

            if (length is < 1 or > MaximumUartDataLength ||
                length > reportCapacity ||
                report.Length != reportCapacity + 2)
                throw InvalidReport("Malformed UART output report length.");
        }

        /// <summary>Parses a UART Input Report (AN_394 section 4.6.3).</summary>
        public static byte[] ParseUartInputReport(byte[] report) =>
            report.Length >= 2 &&
            report[0] is >= 0xF0 and <= 0xFE &&
            report[1] <= report.Length - 2 &&
            report[1] <= (report[0] - 0xF0 + 1) * 4
                ? report.AsSpan(2, report[1]).ToArray()
                : throw InvalidReport("Invalid UART Input Report.");



        /// <summary>Parses the B1 UART interrupt input report (AN_394 section 4.8).</summary>
        public static Ft260UartInterruptStatus ParseUartInterruptStatus(byte[] report) =>
            ValidateReport(report, 0xB1, 3)
                ? new(
                    (report[1] & 0x01) != 0,
                    (report[2] & 0x01) != 0,
                    (report[2] & 0x02) != 0,
                    (report[2] & 0x04) != 0,
                    (report[2] & 0x08) != 0,
                    report[1],
                    report[2])
                : throw InvalidReport("Invalid UART interrupt report.");



        /// <summary>Creates an E2 Get DCD and RI Status feature-input report (AN_394 section 4.6.4).</summary>
        public static byte[] CreateUartDcdRiStatusReport() =>
            [0xE2, 0];


        /// <summary>Parses an E2 Get DCD and RI Status feature-input report (AN_394 section 4.6.4).</summary>
        public static Ft260UartDcdRiStatus ParseUartDcdRiStatus(byte[] report) =>
            ValidateReport(report, 0xE2, 2)
                ? (Ft260UartDcdRiStatus)(report[1] & 0x03)
                : throw InvalidReport("Invalid UART DCD/RI Status report.");


    }
}
