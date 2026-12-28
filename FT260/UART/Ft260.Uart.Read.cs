using HidSharp;
using FT260.Reports;

namespace FT260;

public sealed partial class Ft260Uart
{
    /// <summary>Reads the next raw input report on the UART HID interface.</summary>
    /// <remarks>This consumes the next report, including UART data or interrupt reports.</remarks>
    public byte[] ReadRawReport()
    {
        lock (_readSync)
        {
            HidStream stream;
            lock (_sync)
            {
                EnsureUartOpen();
                stream = _stream!;
            }

            byte[] report = stream.Read();
            if (report.Length == 0 || !Tf260Reports.IsKnownReportId(report[0]))
                throw new Ft260Exception("The FT260 returned an unknown or empty HID report.");
            return report;
        }
    }

    /// <summary>
    /// Reads up to <paramref name="buffer"/>. Waits for at least one UART report when no buffered
    /// data is available, then returns any remaining bytes from that report on subsequent calls.
    /// </summary>
    /// <param name="buffer">Destination for received bytes; an empty buffer returns zero.</param>
    /// <returns>The number of bytes copied.</returns>
    /// <exception cref="InvalidOperationException">The UART interface is not open.</exception>
    /// <exception cref="TimeoutException">No UART report arrives before <see cref="TimeoutMs"/>.</exception>
    /// <exception cref="Ft260Exception">The FT260 returns a malformed UART report.</exception>
    /// <exception cref="IOException">The HID transport fails while receiving.</exception>
    public int Read(Span<byte> buffer)
    {
        if (buffer.IsEmpty)
            return 0;

        lock (_readSync)
        {
            HidStream stream;
            lock (_sync)
            {
                EnsureUartOpen();
                stream = _stream!;
            }

            if (_bufferedReadOffset >= _bufferedReadData.Length)
                ReadNextDataReport(stream);

            int bytesRead = Math.Min(buffer.Length, _bufferedReadData.Length - _bufferedReadOffset);
            _bufferedReadData.AsSpan(_bufferedReadOffset, bytesRead).CopyTo(buffer);
            _bufferedReadOffset += bytesRead;
            return bytesRead;
        }
    }

    /// <summary>Reads the remaining payload from the current UART report, waiting for a report if needed.</summary>
    /// <returns>The remaining bytes in the report, up to 60 bytes.</returns>
    /// <exception cref="InvalidOperationException">The UART interface is not open.</exception>
    /// <exception cref="TimeoutException">No UART report arrives before <see cref="TimeoutMs"/>.</exception>
    /// <exception cref="Ft260Exception">The FT260 returns a malformed UART report.</exception>
    /// <exception cref="IOException">The HID transport fails while receiving.</exception>
    public byte[] Read()
    {
        lock (_readSync)
        {
            HidStream stream;
            lock (_sync)
            {
                EnsureUartOpen();
                stream = _stream!;
            }

            if (_bufferedReadOffset >= _bufferedReadData.Length)
                ReadNextDataReport(stream);

            byte[] readData = _bufferedReadData.AsSpan(_bufferedReadOffset).ToArray();
            _bufferedReadOffset = _bufferedReadData.Length;
            return readData;
        }
    }

    private void ReadNextDataReport(HidStream stream)
    {
        while (true)
        {
            byte[] inputReport = stream.Read();
            if (inputReport.Length > 0 && inputReport[0] == ReportUartInterruptStatus)
            {
                try
                {
                    _pendingInterruptReports.Enqueue(Tf260Reports.ParseUartInterruptStatus(inputReport));
                }
                catch (Ft260Exception exception)
                {
                    throw CreateInvalidUartInputReportException(exception.Message);
                }

                continue;
            }

            if (inputReport.Length < 2)
                throw CreateInvalidUartInputReportException("Report is shorter than its header.");

            if (inputReport[0] is < ReportUartDataMin or > ReportUartDataMax)
                throw CreateInvalidUartInputReportException($"Unexpected report ID 0x{inputReport[0]:X2}.");

            try
            {
                _bufferedReadData = Tf260Reports.ParseUartInputReport(inputReport);
            }
            catch (Ft260Exception exception)
            {
                throw CreateInvalidUartInputReportException(exception.Message);
            }
            _bufferedReadOffset = 0;
            return;
        }
    }

    private Ft260Exception CreateInvalidUartInputReportException(string message) =>
        new($"Invalid FT260 UART input report: {message}");
}
