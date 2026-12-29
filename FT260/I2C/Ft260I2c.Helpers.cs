using System.Diagnostics;
using HidSharp;
using FT260.Reports;
using FT260.Types;

namespace FT260;

public sealed partial class Ft260I2c
{
    private static Ft260I2cFlags GetI2cWriteCondition(bool start, bool stop)
    {
        if (start && stop)
            return Ft260I2cFlags.StartAndStop;
        if (start)
            return Ft260I2cFlags.Start;
        if (stop)
            return Ft260I2cFlags.Stop;
        return Ft260I2cFlags.None;
    }

    private void DiscardPendingInputReports()
    {
        _transport.EnsureOpen();

        int originalReadTimeout = _transport.Stream.ReadTimeout;
        _transport.Stream.ReadTimeout = 1;

        try
        {
            for (int reportIndex = 0; reportIndex < 8; reportIndex++)
            {
                try
                {
                    _transport.Stream.Read();
                }
                catch (TimeoutException)
                {
                    break;
                }
            }
        }
        finally
        {
            _transport.Stream.ReadTimeout = originalReadTimeout;
        }
    }

    private Ft260Exception CreateInvalidI2cInputReportException(string message)
    {
        ResetI2cAfterFailedTransfer();
        return new Ft260Exception($"Neplatný FT260 I2C input report: {message}");
    }

    private void CheckI2cTransferTimeout(Stopwatch stopwatch)
    {
        if (stopwatch.ElapsedMilliseconds > _transport.TimeoutMs)
        {
            ResetI2cAfterFailedTransfer();
            throw new TimeoutException(
                "Timeout při čekání na dokončení I2C transakce FT260.");
        }
    }

    private void ResetI2cAfterFailedTransfer()
    {
        try
        {
            ResetI2c();
        }
        catch (IOException)
        {
            // Preserve the original transfer failure when the HID device is gone.
        }
        catch (InvalidOperationException)
        {
            // Preserve the original transfer failure when the stream is already closed.
        }
        catch (TimeoutException)
        {
            // Preserve the original transfer timeout when reset also times out.
        }
    }

    private static void ValidateI2cAddress(byte address)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(address, (byte)0x7f);
    }

}
