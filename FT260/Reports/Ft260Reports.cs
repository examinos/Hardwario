﻿namespace FT260.Reports
{
    public static partial class Ft260Reports
    {
        public const int HidReportSize = 64;

        public static bool IsKnownReportId(byte reportId) =>
            reportId is 0xA0 or 0xA1 or 0xB0 or 0xB1 or 0xC0 or 0xC2 or 0xDF or 0xE0 or 0xE2 or
            (>= 0xD0 and <= 0xDE) or (>= 0xF0 and <= 0xFE);

        private static bool ValidateReport(byte[] report, byte expectedId, int minimumLength) =>
            report.Length >= minimumLength && report[0] == expectedId;


        private static Ft260Exception InvalidReport(string message) => new($"Invalid FT260 HID report: {message}");

    }
}
