namespace FT260;

public sealed partial class Ft260
{
    public void Write(
        byte address,
        ReadOnlySpan<byte> data)
    {
        Write(address, data, retryTransientFailure: false);
    }

    /// <summary>
    /// Writes data and optionally retries once after a timeout or arbitration loss.
    /// Enable retry only when repeating the complete operation is safe for the target device.
    /// </summary>
    public void Write(
        byte address,
        ReadOnlySpan<byte> data,
        bool retryTransientFailure)
    {
        lock (_sync)
        {
            ValidateAddress(address);

            if (data.Length == 0)
                throw new ArgumentException(
                    "Write vyžaduje alespoň jeden byte.",
                    nameof(data));

            if (!retryTransientFailure)
            {
                WriteInternal(address, data);
                return;
            }

            byte[] retryBuffer = data.ToArray();
            ExecuteWithRetry(() => WriteInternal(address, retryBuffer));
        }
    }

    /// <summary>
    /// Typická I2C register transakce:
    ///
    /// START
    /// address + W
    /// writeData
    /// REPEATED START
    /// address + R
    /// readData
    /// STOP
    /// </summary>
    public byte[] WriteRead(
        byte address,
        ReadOnlySpan<byte> writeData,
        int readLength)
    {
        return WriteRead(
            address,
            writeData,
            readLength,
            retryTransientFailure: false);
    }

    /// <summary>
    /// Performs a combined write/read transaction and optionally retries the complete transaction once.
    /// Enable retry only when repeating both the write and read is safe for the target device.
    /// </summary>
    public byte[] WriteRead(
        byte address,
        ReadOnlySpan<byte> writeData,
        int readLength,
        bool retryTransientFailure)
    {
        lock (_sync)
        {
            ValidateAddress(address);

            if (writeData.Length == 0)
                throw new ArgumentException(
                    "WriteRead vyžaduje data k zápisu.",
                    nameof(writeData));

            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(readLength);

            if (!retryTransientFailure)
            {
                WriteWithoutStop(address, writeData);
                return ReadInternal(
                    address,
                    readLength,
                    repeatedStart: true);
            }

            byte[] retryBuffer = writeData.ToArray();
            return ExecuteWithRetry(() =>
            {
                WriteWithoutStop(address, retryBuffer);
                return ReadInternal(
                    address,
                    readLength,
                    repeatedStart: true);
            });
        }
    }

    private void WriteInternal(
        byte address,
        ReadOnlySpan<byte> data)
    {
        int offset = 0;

        while (offset < data.Length)
        {
            int count = Math.Min(
                MaxWritePayload,
                data.Length - offset);

            bool first = offset == 0;
            bool last = offset + count == data.Length;

            WritePacket(
                address,
                data.Slice(offset, count),
                GetWriteCondition(first, last));

            offset += count;
        }
    }

    private void WriteWithoutStop(
        byte address,
        ReadOnlySpan<byte> data)
    {
        int offset = 0;

        while (offset < data.Length)
        {
            int count = Math.Min(
                MaxWritePayload,
                data.Length - offset);

            byte condition = offset == 0
                ? I2cConditionStart
                : (byte)0;

            WritePacket(
                address,
                data.Slice(offset, count),
                condition);

            offset += count;
        }
    }

    private void WritePacket(
        byte address,
        ReadOnlySpan<byte> payload,
        byte condition)
    {
        EnsureOpen();

        if (payload.Length is < 1 or > MaxWritePayload)
            throw new ArgumentOutOfRangeException(
                nameof(payload));

        byte[] report = CreateReport();

        report[0] = GetDataReportId(payload.Length);
        report[1] = address;
        report[2] = condition;
        report[3] = checked((byte)payload.Length);

        payload.CopyTo(report.AsSpan(4));

        if (PreTransferDelayMs > 0)
            Thread.Sleep(PreTransferDelayMs);

        _stream!.Write(report, 0, payload.Length + 4);
        WaitForIdle(expectBusBusy: (condition & I2cConditionStop) == 0);
    }
}
