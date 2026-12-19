using System.Diagnostics;

namespace FT260;

public sealed partial class Ft260
{
    public Ft260I2cStatus GetI2cStatus()
    {
        lock (_sync)
        {
            EnsureOpen();

            return Ft260ReportProtocol.ParseI2cStatus(GetFeatureReport(Ft260ReportId.I2cStatus));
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
