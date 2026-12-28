using FT260.Reports;
using FT260.Types;

namespace FT260;

public sealed partial class Ft260
{
    /// <summary>Reads the next raw input report from the I2C HID interface.</summary>
    /// <remarks>Using this method directly can consume a report awaited by a high-level I2C operation.</remarks>
    public byte[] ReadRawReport()
    {
        lock (_sync)
        {
            EnsureOpen();
            byte[] report = _stream!.Read();
            if (report.Length == 0 || !Tf260Reports.IsKnownReportId(report[0]))
                throw new Ft260Exception("The FT260 returned an unknown or empty HID report.");
            return report;
        }
    }

    /// <summary>Reads exactly <paramref name="readLength"/> bytes from a 7-bit I2C address.</summary>
    public byte[] Read(
        byte address,
        int readLength)
    {
        return Read(address, readLength, retryTransientFailure: false);
    }

    /// <summary>
    /// Reads data and optionally retries once after a timeout or arbitration loss.
    /// </summary>
    public byte[] Read(
        byte address,
        int readLength,
        bool retryTransientFailure)
    {
        ValidateI2cAddress(address);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(readLength);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(readLength, ushort.MaxValue);

        byte[] readData = new byte[readLength];
        lock (_sync)
        {
            EnsureOpen();
            ExecuteI2cReadWithRetry(address, readData, retryTransientFailure);
            return readData;
        }
    }

    /// <summary>Reads exactly the destination buffer's length without allocating a result array.</summary>
    public int Read(byte address, Span<byte> buffer)
    {
        return Read(address, buffer, retryTransientFailure: false);
    }

    /// <summary>Reads into a caller-provided buffer and optionally retries once after a transient failure.</summary>
    public int Read(byte address, Span<byte> buffer, bool retryTransientFailure)
    {
        ValidateI2cAddress(address);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(buffer.Length);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(buffer.Length, ushort.MaxValue);

        lock (_sync)
        {
            EnsureOpen();
            ExecuteI2cReadWithRetry(address, buffer, retryTransientFailure);
            return buffer.Length;
        }
    }

    private void ExecuteI2cReadWithRetry(byte address, Span<byte> buffer, bool retryTransientFailure)
    {
        if (!retryTransientFailure)
        {
            ReadI2cTransaction(address, buffer, repeatedStart: false);
            return;
        }

        try
        {
            ReadI2cTransaction(address, buffer, repeatedStart: false);
        }
        catch (Exception exception) when (IsTransientI2cFailure(exception))
        {
            ResetI2cAfterFailedTransfer();
            ReadI2cTransaction(address, buffer, repeatedStart: false);
        }
    }

    private byte[] ReadI2cTransaction(
        byte address,
        int readLength,
        bool repeatedStart)
    {
        EnsureOpen();

        byte[] readData = new byte[readLength];
        ReadI2cTransaction(address, readData, repeatedStart);
        return readData;
    }

    private void ReadI2cTransaction(
        byte address,
        Span<byte> destination,
        bool repeatedStart)
    {
        EnsureOpen();

        int readLength = destination.Length;

        DiscardPendingInputReports();

        byte[] request = Tf260Reports.CreateI2cReadReport(
            address,
            repeatedStart ? Ft260I2cFlags.RepeatedStartAndStop : Ft260I2cFlags.StartAndStop,
            checked((ushort)readLength));

        if (!repeatedStart && PreTransferDelayMs > 0)
            Thread.Sleep(PreTransferDelayMs);

        _stream!.Write(request, 0, 5);

        int bytesRead = 0;

        while (bytesRead < readLength)
        {
            byte[] inputReport;
            try
            {
                inputReport = _stream.Read();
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
                payload = Tf260Reports.ParseI2cInputReport(inputReport, remainingLength);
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
