using FT260.Interfaces;
using FT260.Reports;
using FT260.Types;

namespace FT260;

public sealed partial class Ft260I2c
{
    /// <summary>Reads the next raw input report from the I2C HID interface.</summary>
    /// <remarks>Using this method directly can consume a report awaited by a high-level I2C operation.</remarks>
    public byte[] ReadRawReport()
    {
        lock (_transport.Sync)
        {
            byte[] report = _transport.Stream.Read();
            if (report.Length == 0 || !Ft260Reports.IsKnownReportId(report[0]))
                throw new Ft260Exception("The FT260 returned an unknown or empty HID report.");
            return report;
        }
    }

    /// <summary>Reads exactly <paramref name="readLength"/> bytes from a 7-bit I2C address.</summary>
    /// <param name="channel">Optional mux channel selected atomically with the transfer.</param>
    public byte[] Read(
        byte address,
        int readLength,
        Ft260I2cChannel? channel = null)
    {
        ValidateI2cAddress(address);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(readLength);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(readLength, ushort.MaxValue);

        byte[] readData = new byte[readLength];
        lock (_transport.Sync)
        {
            _transport.EnsureOpen();
            SelectChannelIfRequested(channel);

            ReadI2cTransaction(address, readData, repeatedStart: false);
            return readData;
        }
    }

    private byte[] ReadI2cTransaction(
        byte address,
        int readLength,
        bool repeatedStart)
    {
        _transport.EnsureOpen();

        byte[] readData = new byte[readLength];
        ReadI2cTransaction(address, readData, repeatedStart);
        return readData;
    }

    private void ReadI2cTransaction(
        byte address,
        Span<byte> destination,
        bool repeatedStart)
    {
        _transport.EnsureOpen();

        int readLength = destination.Length;

        DiscardPendingInputReports();

        byte[] request = Ft260Reports.CreateI2cReadReport(
            address,
            repeatedStart ? Ft260I2cFlags.RepeatedStartAndStop : Ft260I2cFlags.StartAndStop,
            checked((ushort)readLength));

        if (!repeatedStart && PreTransferDelayMs > 0)
            Thread.Sleep(PreTransferDelayMs);

        _transport.Stream.Write(request, 0, 5);

        int bytesRead = 0;

        while (bytesRead < readLength)
        {
            byte[] inputReport;
            try
            {
                inputReport = _transport.Stream.Read();
            }
            catch (TimeoutException ex)
            {
                try
                {
                    WaitForI2cIdle(expectBusBusy: false);
                }
                catch (Ft260I2cException)
                {
                    throw;
                }

                ResetI2cAfterFailedTransfer();
                throw new TimeoutException(
                    "FT260 nevrátil I2C data report v nastaveném timeoutu.",
                    ex);
            }

            int remainingLength = readLength - bytesRead;
            byte[] payload;
            try
            {
                payload = Ft260Reports.ParseI2cInputReport(inputReport, remainingLength);
            }
            catch (Ft260Exception exception)
            {
                throw CreateInvalidI2cInputReportException(exception.Message);
            }

            payload.CopyTo(destination.Slice(bytesRead, payload.Length));
            bytesRead += payload.Length;
        }

        WaitForI2cIdle(expectBusBusy: false);
    }
}
