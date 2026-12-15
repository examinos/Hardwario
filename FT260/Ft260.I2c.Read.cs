namespace FT260;

public sealed partial class Ft260
{
    public byte[] Read(
        byte address,
        int length)
    {
        return Read(address, length, retryTransientFailure: false);
    }

    /// <summary>
    /// Reads data and optionally retries once after a timeout or arbitration loss.
    /// </summary>
    public byte[] Read(
        byte address,
        int length,
        bool retryTransientFailure)
    {
        lock (_sync)
        {
            ValidateAddress(address);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(length);

            if (retryTransientFailure)
            {
                return ExecuteWithRetry(() =>
                    ReadInternal(
                        address,
                        length,
                        repeatedStart: false));
            }

            return ReadInternal(
                address,
                length,
                repeatedStart: false);
        }
    }

    private byte[] ReadInternal(
        byte address,
        int length,
        bool repeatedStart)
    {
        EnsureOpen();

        ArgumentOutOfRangeException.ThrowIfGreaterThan(length, ushort.MaxValue);

        FlushInputReports();

        byte[] request = CreateReport();
        request[0] = ReportI2cRead;
        request[1] = address;
        request[2] = repeatedStart
            ? I2cConditionRepeatedStartAndStop
            : I2cConditionStartAndStop;
        request[3] = (byte)(length & 0xff);
        request[4] = (byte)(length >> 8);

        if (!repeatedStart && PreTransferDelayMs > 0)
            Thread.Sleep(PreTransferDelayMs);

        _stream!.Write(request, 0, 5);

        byte[] result = new byte[length];
        int received = 0;

        while (received < length)
        {
            byte[] report;
            try
            {
                report = _stream.Read();
            }
            catch (TimeoutException ex)
            {
                try
                {
                    WaitForIdle(expectBusBusy: false);
                }
                catch (Ft260I2cException)
                {
                    throw;
                }

                ResetAfterFailedTransfer();
                throw new TimeoutException(
                    "FT260 nevrátil I2C data report v nastaveném timeoutu.",
                    ex);
            }

            if (report.Length < 2)
                throw InvalidInputReport("Report je kratší než hlavička.");

            int packetLength = report[1];
            int remaining = length - received;

            if (packetLength is < 1 or > MaxReadPayload ||
                packetLength > remaining ||
                report.Length < packetLength + 2)
            {
                throw InvalidInputReport(
                    $"Neplatná délka payloadu {packetLength}, zbývá {remaining} bytů.");
            }

            byte expectedReportId = GetDataReportId(packetLength);
            if (report[0] != expectedReportId)
            {
                throw InvalidInputReport(
                    $"Neočekávané Report ID 0x{report[0]:X2}, " +
                    $"očekáváno 0x{expectedReportId:X2}.");
            }

            Buffer.BlockCopy(
                report,
                2,
                result,
                received,
                packetLength);
            received += packetLength;
        }

        WaitForIdle(expectBusBusy: false);
        return result;
    }
}
