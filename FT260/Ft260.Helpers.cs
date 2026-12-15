using System.Diagnostics;
using HidSharp;

namespace FT260;

public sealed partial class Ft260
{
    private void InitializeController()
    {
        GetChipVersion();

        byte[] system = CreateReport();
        system[0] = ReportSystemStatus;
        _stream!.GetFeature(system);
        ValidateFeatureReport(system, ReportSystemStatus);

        SetSystemFeature(SetSystemClock, 0x02);
        SetSystemFeature(SetI2cMode, 0x01);
        SetSystemFeature(SetUartMode, 0x00);
        ResetI2c();
        SetI2cClock(InitialI2cClockKhz);
    }

    private static void ValidateFeatureReport(byte[] report, byte expectedId)
    {
        if (report.Length < 2 || report[0] != expectedId)
            throw new Ft260Exception(
                $"Neočekávaný feature report 0x{report[0]:X2}, očekáváno 0x{expectedId:X2}.");
    }

    private void SetSystemFeature(
        byte command,
        byte value)
    {
        byte[] report = CreateReport();
        report[0] = ReportSystemStatus;
        report[1] = command;
        report[2] = value;

        _stream!.SetFeature(report);
    }

    private static byte GetWriteCondition(
        bool start,
        bool stop)
    {
        if (start && stop)
            return I2cConditionStartAndStop;

        if (start)
            return I2cConditionStart;

        if (stop)
            return I2cConditionStop;

        return 0;
    }

    private static byte GetDataReportId(int length)
    {
        if (length is < 1 or > MaxWritePayload)
            throw new ArgumentOutOfRangeException(
                nameof(length));

        return checked(
            (byte)(
                ReportI2cDataMin +
                (length - 1) / 4));
    }

    private void FlushInputReports()
    {
        EnsureOpen();

        int originalTimeout = _stream!.ReadTimeout;
        _stream.ReadTimeout = 1;

        try
        {
            for (int i = 0; i < 8; i++)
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
            _stream.ReadTimeout = originalTimeout;
        }
    }

    private Ft260Exception InvalidInputReport(string message)
    {
        ResetAfterFailedTransfer();
        return new Ft260Exception($"Neplatný FT260 I2C input report: {message}");
    }

    private T ExecuteWithRetry<T>(Func<T> operation)
    {
        try
        {
            return operation();
        }
        catch (Exception ex) when (IsTransient(ex))
        {
            ResetAfterFailedTransfer();
            return operation();
        }
    }

    private void ExecuteWithRetry(Action operation)
    {
        ExecuteWithRetry(() =>
        {
            operation();
            return true;
        });
    }

    private static bool IsTransient(Exception exception)
    {
        return exception is TimeoutException ||
            exception is Ft260I2cException
            {
                Status.ArbitrationLost: true
            };
    }

    private void CheckTimeout(Stopwatch stopwatch)
    {
        if (stopwatch.ElapsedMilliseconds > TimeoutMs)
        {
            ResetAfterFailedTransfer();
            throw new TimeoutException(
                "Timeout při čekání na dokončení I2C transakce FT260.");
        }
    }

    private void ResetAfterFailedTransfer()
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

    private static void ValidateAddress(byte address)
    {
        if (address > 0x7f)
            throw new ArgumentOutOfRangeException(
                nameof(address),
                "Je očekávána 7bitová I2C adresa.");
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

    private static byte[] CreateReport()
    {
        return new byte[HidReportSize];
    }
}
