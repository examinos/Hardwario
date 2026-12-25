using FT260.Reports;
using FT260.Types;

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
        ValidateI2cAddress(address);
        if (data.Length == 0)
            throw new ArgumentException(
                "Write vyžaduje alespoň jeden byte.",
                nameof(data));

        if (!retryTransientFailure)
        {
            lock (_sync)
                WriteI2cTransaction(address, data);
            return;
        }

        byte[] writeDataCopy = data.ToArray();
        lock (_sync)
            ExecuteI2cWithRetry(() => WriteI2cTransaction(address, writeDataCopy));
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
        ValidateI2cAddress(address);
        if (writeData.Length == 0)
            throw new ArgumentException(
                "WriteRead vyžaduje data k zápisu.",
                nameof(writeData));

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(readLength);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(readLength, ushort.MaxValue);

        if (!retryTransientFailure)
        {
            lock (_sync)
            {
                WriteI2cTransactionWithoutStop(address, writeData);
                return ReadI2cTransaction(
                    address,
                    readLength,
                    repeatedStart: true);
            }
        }

        byte[] writeDataCopy = writeData.ToArray();
        lock (_sync)
        {
            return ExecuteI2cWithRetry(() =>
            {
                WriteI2cTransactionWithoutStop(address, writeDataCopy);
                return ReadI2cTransaction(
                    address,
                    readLength,
                    repeatedStart: true);
            });
        }
    }

    private void WriteI2cTransaction(
        byte address,
        ReadOnlySpan<byte> data)
    {
        int dataOffset = 0;

        while (dataOffset < data.Length)
        {
            int chunkLength = Math.Min(
                Tf260Reports.MaximumI2cDataLength,
                data.Length - dataOffset);

            bool isFirstChunk = dataOffset == 0;
            bool isLastChunk = dataOffset + chunkLength == data.Length;

            WriteI2cDataReport(
                address,
                data.Slice(dataOffset, chunkLength),
                GetI2cWriteCondition(isFirstChunk, isLastChunk));

            dataOffset += chunkLength;
        }
    }

    private void WriteI2cTransactionWithoutStop(
        byte address,
        ReadOnlySpan<byte> data)
    {
        int dataOffset = 0;

        while (dataOffset < data.Length)
        {
            int chunkLength = Math.Min(
                Tf260Reports.MaximumI2cDataLength,
                data.Length - dataOffset);

            Ft260I2cFlags transferCondition = dataOffset == 0
                ? Ft260I2cFlags.Start
                : Ft260I2cFlags.None;

            WriteI2cDataReport(
                address,
                data.Slice(dataOffset, chunkLength),
                transferCondition);

            dataOffset += chunkLength;
        }
    }

    private void WriteI2cDataReport(
        byte address,
        ReadOnlySpan<byte> writePayload,
        Ft260I2cFlags transferCondition)
    {
        EnsureOpen();

        byte[] report = Tf260Reports.CreateI2cWriteReport(
            address,
            transferCondition,
            writePayload);

        if (PreTransferDelayMs > 0)
            Thread.Sleep(PreTransferDelayMs);

        _stream!.Write(report, 0, writePayload.Length + 4);
        WaitForI2cIdle(expectBusBusy: (transferCondition & Ft260I2cFlags.Stop) == 0);
    }
}
