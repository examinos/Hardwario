using FT260.Reports;
using FT260.Types;
using System.Diagnostics;

namespace FT260;

public sealed partial class Ft260
{
    /// <summary>Resets the I2C controller using the A1 I2C reset request.</summary>
    public void ResetI2c()
    {
        lock (_sync)
        {
            EnsureOpen();
            SetFeature(Tf260Reports.CreateI2cResetReport());
        }
    }

    /// <summary>Sets the I2C clock speed in kHz.</summary>
    public void SetI2cClock(int clockKhz)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(clockKhz, 60);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(clockKhz, 3400);

        lock (_sync)
        {
            EnsureOpen();
            SetFeature(Tf260Reports.CreateSetI2cClockSpeedReport((ushort)clockKhz));
        }
    }

    /// <summary>Reads and decodes C0 I2C status.</summary>
    public Ft260I2cStatus GetI2cStatus()
    {
        lock (_sync)
        {
            EnsureOpen();
            byte[] report = Tf260Reports.CreateI2cStatusReport();
            GetFeature(report);
            return Tf260Reports.ParseI2cStatus(report);
        }
    }

    private void WaitForI2cIdle(bool expectBusBusy)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();

        while (true)
        {
            Ft260I2cStatus status = GetI2cStatus();

            if (!status.ControllerBusy)
            {
                if (status.Error)
                {
                    ResetI2cAfterFailedTransfer();
                    throw new Ft260I2cException(status);
                }

                if (expectBusBusy)
                {
                    if (!status.BusBusy)
                    {
                        ResetI2cAfterFailedTransfer();
                        throw new Ft260Exception(
                            "I2C bus měl zůstat BUS BUSY.");
                    }
                }
                else
                {
                    if (status.BusBusy)
                    {
                        CheckI2cTransferTimeout(stopwatch);
                        Thread.Sleep(1);
                        continue;
                    }

                    if (!status.Success)
                    {
                        ResetI2cAfterFailedTransfer();
                        throw new Ft260Exception(
                            "FT260 nehlásí úspěšně dokončenou I2C transakci.");
                    }
                }

                return;
            }

            CheckI2cTransferTimeout(stopwatch);
            Thread.Sleep(1);
        }
    }
}
