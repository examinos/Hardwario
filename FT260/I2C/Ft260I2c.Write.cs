using FT260.Interfaces;
using FT260.Reports;
using FT260.Types;

namespace FT260;

public sealed partial class Ft260I2c
{
    /// <summary>Sends a raw C2 or D0-DE I2C output report.</summary>
    /// <remarks>Using this method bypasses high-level transaction sequencing and I2C completion/status checks.</remarks>
    public void WriteRawReport(ReadOnlySpan<byte> report)
    {
        try
        {
            Ft260Reports.ValidateI2cOutputReport(report.ToArray());
        }
        catch (Ft260Exception exception)
        {
            throw new ArgumentException(exception.Message, nameof(report), exception);
        }

        lock (_transport.Sync)
        {
            byte[] copy = report.ToArray();
            _transport.Stream.Write(copy, 0, copy.Length);
        }
    }

    /// <summary>Writes a payload to a 7-bit I2C address.</summary>
    /// <param name="channel">Optional mux channel selected atomically with the transfer.</param>
    public void Write(
        byte address,
        ReadOnlySpan<byte> data,
        Ft260I2cChannel? channel = null)
    {
        ValidateI2cAddress(address);
        if (data.Length == 0)
            throw new ArgumentException(
                "Write vyžaduje alespoň jeden byte.",
                nameof(data));

        byte[] writeDataCopy = data.ToArray();
        lock (_transport.Sync)
        {
            _transport.EnsureOpen();
            SelectChannelIfRequested(channel);

            WriteI2cTransaction(address, writeDataCopy);
        }
    }

    /// <summary>
    /// Performs a combined write/read transaction using a repeated START.
    /// </summary>
    /// <param name="channel">Optional mux channel selected atomically with the transfer.</param>
    public byte[] WriteRead(
        byte address,
        ReadOnlySpan<byte> writeData,
        int readLength,
        Ft260I2cChannel? channel = null)
    {
        ValidateI2cAddress(address);
        if (writeData.Length == 0)
            throw new ArgumentException(
                "WriteRead vyžaduje data k zápisu.",
                nameof(writeData));

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(readLength);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(readLength, ushort.MaxValue);

        byte[] writeDataCopy = writeData.ToArray();
        lock (_transport.Sync)
        {
            _transport.EnsureOpen();
            SelectChannelIfRequested(channel);

            WriteI2cTransactionWithoutStop(address, writeDataCopy);
            return ReadI2cTransaction(address, readLength, repeatedStart: true);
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
                Ft260Reports.MaximumI2cDataLength,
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
                Ft260Reports.MaximumI2cDataLength,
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
        _transport.EnsureOpen();

        byte[] report = Ft260Reports.CreateI2cWriteReport(
            address,
            transferCondition,
            writePayload);

        if (PreTransferDelayMs > 0)
            Thread.Sleep(PreTransferDelayMs);

        _transport.Stream.Write(report, 0, writePayload.Length + 4);
        WaitForI2cIdle(expectBusBusy: (transferCondition & Ft260I2cFlags.Stop) == 0);
    }
}
