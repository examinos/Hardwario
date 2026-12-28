using FT260.Reports;
using FT260.Types;

namespace FT260;

public sealed partial class Ft260
{
    /// <summary>Reads and decodes A0 Chip Version as a typed result.</summary>
    public Ft260ChipVersion GetChipVersion()
    {
        lock (_sync)
        {
            EnsureOpen();
            byte[] report = Tf260Reports.CreateChipVersionReport();
            GetFeature(report);
            return Tf260Reports.ParseChipVersion(report);
        }
    }

    /// <summary>Reads and decodes the A1 system-status feature report.</summary>
    public Ft260SystemStatus GetSystemStatus()
    {
        lock (_sync)
        {
            EnsureOpen();
            byte[] report = Tf260Reports.CreateSystemStatusReport();
            GetFeature(report);
            return Tf260Reports.ParseSystemStatus(report);
        }
    }

    /// <summary>Sets the FT260 system clock using A1 request 0x01.</summary>
    public void SetSystemClock(Ft260SystemClock clock)
    {
        if (!Enum.IsDefined(clock))
            throw new ArgumentOutOfRangeException(nameof(clock), clock, "Unsupported FT260 system clock.");

        lock (_sync)
        {
            EnsureOpen();
            SetFeature(Tf260Reports.CreateSetSystemClockReport(clock));
        }
    }

    /// <summary>Enables or disables I2C mode using A1 request 0x02.</summary>
    public void SetI2cMode(bool enabled)
    {
        lock (_sync)
        {
            EnsureOpen();
            SetFeature(Tf260Reports.CreateSetI2cModeReport(enabled));
        }
    }

    /// <summary>Sets the UART mode using A1 request 0x03.</summary>
    public void SetUartMode(Ft260UartFlowControl mode)
    {
        if (!Enum.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unsupported FT260 UART mode.");

        lock (_sync)
        {
            EnsureOpen();
            SetFeature(Tf260Reports.CreateSetUartModeReport(mode));
        }
    }

    /// <summary>Enables or disables interrupt/wake-up using A1 request 0x05.</summary>
    public void EnableInterruptWakeup(bool enabled)
    {
        lock (_sync)
        {
            EnsureOpen();
            SetFeature(Tf260Reports.CreateEnableInterruptWakeupReport(enabled));
        }
    }

    /// <summary>Selects the GPIO2 function using A1 request 0x06.</summary>
    public void SelectGpio2Function(Ft260Gpio2Function function)
    {
        if (!Enum.IsDefined(function))
            throw new ArgumentOutOfRangeException(nameof(function), function, "Unsupported FT260 GPIO2 function.");

        lock (_sync)
        {
            EnsureOpen();
            SetFeature(Tf260Reports.CreateSelectGpio2FunctionReport(function));
        }
    }

    /// <summary>Enables or disables UART DCD/RI reporting using A1 request 0x07.</summary>
    public void EnableUartDcdRi(bool enabled)
    {
        lock (_sync)
        {
            EnsureOpen();
            SetFeature(Tf260Reports.CreateEnableUartDcdRiReport(enabled));
        }
    }

    /// <summary>Selects the GPIOA function using A1 request 0x08.</summary>
    public void SelectGpioAFunction(Ft260GpioAFunction function)
    {
        if (!Enum.IsDefined(function))
            throw new ArgumentOutOfRangeException(nameof(function), function, "Unsupported FT260 GPIOA function.");

        lock (_sync)
        {
            EnsureOpen();
            SetFeature(Tf260Reports.CreateSelectGpioAFunctionReport(function));
        }
    }

    /// <summary>Selects the GPIOG function using A1 request 0x09.</summary>
    public void SelectGpioGFunction(Ft260GpioGFunction function)
    {
        if (!Enum.IsDefined(function))
            throw new ArgumentOutOfRangeException(nameof(function), function, "Unsupported FT260 GPIOG function.");

        lock (_sync)
        {
            EnsureOpen();
            SetFeature(Tf260Reports.CreateSelectGpioGFunctionReport(function));
        }
    }

    /// <summary>Sets the interrupt trigger condition using A1 request 0x0A.</summary>
    public void SetInterruptTriggerCondition(
        Ft260InterruptTriggerCondition condition,
        Ft260InterruptLevelDuration duration)
    {
        if (!Enum.IsDefined(condition))
            throw new ArgumentOutOfRangeException(nameof(condition), condition, "Unsupported FT260 interrupt trigger condition.");
        if (!Enum.IsDefined(duration))
            throw new ArgumentOutOfRangeException(nameof(duration), duration, "Unsupported FT260 interrupt level/duration.");

        lock (_sync)
        {
            EnsureOpen();
            SetFeature(Tf260Reports.CreateSetInterruptTriggerConditionReport(condition, duration));
        }
    }

    /// <summary>Sets suspend-out polarity using A1 request 0x0B.</summary>
    public void SetSuspendOutPolarity(bool activeLow)
    {
        lock (_sync)
        {
            EnsureOpen();
            SetFeature(Tf260Reports.CreateSetSuspendOutPolarityReport(activeLow));
        }
    }

    /// <summary>Enables or disables UART RI wake-up using A1 request 0x0C.</summary>
    public void EnableUartRiWakeup(bool enabled)
    {
        lock (_sync)
        {
            EnsureOpen();
            SetFeature(Tf260Reports.CreateEnableUartRiWakeupReport(enabled));
        }
    }

    /// <summary>Sets the UART RI wake-up edge using A1 request 0x0D.</summary>
    public void SetUartRiWakeupConfig(Ft260UartRiWakeup config)
    {
        if (!Enum.IsDefined(config))
            throw new ArgumentOutOfRangeException(nameof(config), config, "Unsupported FT260 UART RI wake-up configuration.");

        lock (_sync)
        {
            EnsureOpen();
            SetFeature(Tf260Reports.CreateSetUartRiWakeupConfigReport(config));
        }
    }

    /// <summary>Resets the UART controller using A1 request 0x40.</summary>
    public void ResetUart()
    {
        lock (_sync)
        {
            EnsureOpen();
            SetFeature(Tf260Reports.CreateUartResetReport());
        }
    }

    /// <summary>Applies all UART settings using A1 request 0x41.</summary>
    public void ConfigureUart(
        Ft260UartFlowControl flowControl,
        uint baudRate,
        Ft260UartDataBits dataBits,
        Ft260UartParity parity,
        Ft260UartStopBits stopBits,
        bool breaking)
    {
        ValidateUartSystemStatusArguments(flowControl, baudRate, dataBits, parity, stopBits);

        lock (_sync)
        {
            EnsureOpen();
            SetFeature(Tf260Reports.CreateConfigureUartReport(
                flowControl, baudRate, dataBits, parity, stopBits, breaking));
        }
    }

    /// <summary>Sets the UART baud rate using A1 request 0x42.</summary>
    public void SetUartBaudRate(uint baudRate)
    {
        if (baudRate is < 1200 or > 12_000_000)
            throw new ArgumentOutOfRangeException(nameof(baudRate), baudRate, "UART baud rate must be between 1200 and 12000000.");

        lock (_sync)
        {
            EnsureOpen();
            SetFeature(Tf260Reports.CreateSetUartBaudRateReport(baudRate));
        }
    }

    /// <summary>Sets UART data bits using A1 request 0x43.</summary>
    public void SetUartDataBits(Ft260UartDataBits dataBits)
    {
        if (!Enum.IsDefined(dataBits))
            throw new ArgumentOutOfRangeException(nameof(dataBits), dataBits, "Unsupported FT260 UART data-bit format.");

        lock (_sync)
        {
            EnsureOpen();
            SetFeature(Tf260Reports.CreateSetUartDataBitsReport(dataBits));
        }
    }

    /// <summary>Sets UART parity using A1 request 0x44.</summary>
    public void SetUartParity(Ft260UartParity parity)
    {
        if (!Enum.IsDefined(parity))
            throw new ArgumentOutOfRangeException(nameof(parity), parity, "Unsupported FT260 UART parity format.");

        lock (_sync)
        {
            EnsureOpen();
            SetFeature(Tf260Reports.CreateSetUartParityReport(parity));
        }
    }

    /// <summary>Sets UART stop bits using A1 request 0x45.</summary>
    public void SetUartStopBits(Ft260UartStopBits stopBits)
    {
        if (!Enum.IsDefined(stopBits))
            throw new ArgumentOutOfRangeException(nameof(stopBits), stopBits, "Unsupported FT260 UART stop-bit format.");

        lock (_sync)
        {
            EnsureOpen();
            SetFeature(Tf260Reports.CreateSetUartStopBitsReport(stopBits));
        }
    }

    /// <summary>Sets the UART break condition using A1 request 0x46.</summary>
    public void SetUartBreaking(bool breaking)
    {
        lock (_sync)
        {
            EnsureOpen();
            SetFeature(Tf260Reports.CreateSetUartBreakingReport(breaking));
        }
    }

    /// <summary>Sets UART XON/XOFF characters using A1 request 0x49.</summary>
    public void SetUartXonXoff(byte xon, byte xoff)
    {
        lock (_sync)
        {
            EnsureOpen();
            SetFeature(Tf260Reports.CreateSetUartXonXoffReport(xon, xoff));
        }
    }

    private static void ValidateUartSystemStatusArguments(
        Ft260UartFlowControl flowControl,
        uint baudRate,
        Ft260UartDataBits dataBits,
        Ft260UartParity parity,
        Ft260UartStopBits stopBits)
    {
        if (!Enum.IsDefined(flowControl))
            throw new ArgumentOutOfRangeException(nameof(flowControl), flowControl, "Unsupported FT260 UART mode.");
        if (baudRate is < 1200 or > 12_000_000)
            throw new ArgumentOutOfRangeException(nameof(baudRate), baudRate, "UART baud rate must be between 1200 and 12000000.");
        if (!Enum.IsDefined(dataBits))
            throw new ArgumentOutOfRangeException(nameof(dataBits), dataBits, "Unsupported FT260 UART data-bit format.");
        if (!Enum.IsDefined(parity))
            throw new ArgumentOutOfRangeException(nameof(parity), parity, "Unsupported FT260 UART parity format.");
        if (!Enum.IsDefined(stopBits))
            throw new ArgumentOutOfRangeException(nameof(stopBits), stopBits, "Unsupported FT260 UART stop-bit format.");
    }
}
