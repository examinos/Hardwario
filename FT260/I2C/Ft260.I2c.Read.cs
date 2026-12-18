namespace FT260;

public sealed partial class Ft260
{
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

        byte[] request = CreateReport();
        request[0] = ReportI2cRead;
        request[1] = address;
        request[2] = repeatedStart
            ? I2cConditionRepeatedStartAndStop
            : I2cConditionStartAndStop;
        request[3] = (byte)(readLength & 0xff);
        request[4] = (byte)(readLength >> 8);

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

            if (inputReport.Length < 2)
                throw CreateInvalidI2cInputReportException("Report je kratší než hlavička.");

            int reportPayloadLength = inputReport[1];
            int remainingLength = readLength - bytesRead;

            if (reportPayloadLength is < 1 or > MaxReadPayload ||
                reportPayloadLength > remainingLength ||
                inputReport.Length < reportPayloadLength + 2)
            {
                throw CreateInvalidI2cInputReportException(
                    $"Neplatná délka payloadu {reportPayloadLength}, zbývá {remainingLength} bytů.");
            }

            byte expectedReportId = GetI2cDataReportId(reportPayloadLength);
            if (inputReport[0] != expectedReportId)
            {
                throw CreateInvalidI2cInputReportException(
                    $"Neočekávané Report ID 0x{inputReport[0]:X2}, " +
                    $"očekáváno 0x{expectedReportId:X2}.");
            }

            inputReport.AsSpan(2, reportPayloadLength)
                .CopyTo(destination.Slice(bytesRead, reportPayloadLength));
            bytesRead += reportPayloadLength;
        }

        WaitForI2cIdle(expectBusBusy: false);
    }
}
