using System.Diagnostics;
using HidSharp;
using FT260.Reports;
using FT260.Types;

namespace FT260;

public sealed partial class Ft260
{
    private void InitializeController()
    {
        GetChipVersion();

        GetSystemStatus();

        SetFeature(Tf260Reports.CreateSetSystemClockReport(Ft260SystemClock.Mhz24));
        SetFeature(Tf260Reports.CreateSetI2cModeReport(true));
        ResetI2c();
        SetI2cClock(InitialI2cClockKhz);
    }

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
        EnsureOpen();

        int originalReadTimeout = _stream!.ReadTimeout;
        _stream.ReadTimeout = 1;

        try
        {
            for (int reportIndex = 0; reportIndex < 8; reportIndex++)
            {
                try
                {
                    _stream.Read();
                }
                catch (TimeoutException)
                {
                    break;
                }
            }
        }
        finally
        {
            _stream.ReadTimeout = originalReadTimeout;
        }
    }

    private Ft260Exception CreateInvalidI2cInputReportException(string message)
    {
        ResetI2cAfterFailedTransfer();
        return new Ft260Exception($"Neplatný FT260 I2C input report: {message}");
    }

    private T ExecuteI2cWithRetry<T>(Func<T> operation)
    {
        try
        {
            return operation();
        }
        catch (Exception exception) when (IsTransientI2cFailure(exception))
        {
            ResetI2cAfterFailedTransfer();
            return operation();
        }
    }

    private void ExecuteI2cWithRetry(Action operation)
    {
        ExecuteI2cWithRetry(() =>
        {
            operation();
            return true;
        });
    }

    private static bool IsTransientI2cFailure(Exception exception)
    {
        return exception is TimeoutException ||
            exception is Ft260I2cException
            {
                Status.ArbitrationLost: true
            };
    }

    private void CheckI2cTransferTimeout(Stopwatch stopwatch)
    {
        if (stopwatch.ElapsedMilliseconds > TimeoutMs)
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

    private void EnsureOpen()
    {
        if (_stream == null)
            throw new InvalidOperationException(
                "FT260 není otevřen.");
    }

    private static void ValidateI2cAddress(byte address)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(address, (byte)0x7f);
    }

    private static HidDevice FindI2cDevice(
        int vendorId,
        int productId)
    {
        HidDevice[] devices = DeviceList.Local
            .GetHidDevices(vendorId, productId)
            .ToArray();

        if (devices.Length == 0)
        {
            throw new InvalidOperationException(
                $"FT260 {vendorId:X4}:{productId:X4} nebyl nalezen.");
        }

        return devices
            .OrderByDescending(device =>
                device.DevicePath.Contains(
                    "mi_00",
                    StringComparison.OrdinalIgnoreCase))
            .First();
    }
}
