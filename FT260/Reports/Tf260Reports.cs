namespace FT260.Reports
{
    public static partial class Tf260Reports
    {
        private static bool ValidateReport(byte[] report, byte expectedId, int minimumLength) =>
            report.Length >= minimumLength && report[0] == expectedId;


        private static Ft260Exception InvalidReport(string message) => new($"Invalid FT260 HID report: {message}");

    }
}
