using FT260.Interfaces;
using FT260.Reports;
using FT260.Types;

namespace FT260;

/// <summary>System status and configuration operations for an FT260 device.</summary>
public sealed class Ft260System : IFt260System
{
    private readonly Ft260HidTransport _transport;

    internal Ft260System(Ft260HidTransport transport)
    {
        _transport = transport;
    }

    public Ft260ChipVersion GetChipVersion()
    {
        lock (_transport.Sync)
        {
            byte[] report = Ft260Reports.CreateChipVersionReport();
            _transport.GetFeature(report);
            return Ft260Reports.ParseChipVersion(report);
        }
    }

    public Ft260SystemStatus GetSystemStatus()
    {
        lock (_transport.Sync)
        {
            byte[] report = Ft260Reports.CreateSystemStatusReport();
            _transport.GetFeature(report);
            return Ft260Reports.ParseSystemStatus(report);
        }
    }

    public void SetSystemClock(Ft260SystemClock clock)
    {
        if (!Enum.IsDefined(clock))
            throw new ArgumentOutOfRangeException(nameof(clock), clock, "Unsupported FT260 system clock.");

        lock (_transport.Sync)
            _transport.SetFeature(Ft260Reports.CreateSetSystemClockReport(clock));
    }

    public void SetI2cMode(bool enabled)
    {
        lock (_transport.Sync)
            _transport.SetFeature(Ft260Reports.CreateSetI2cModeReport(enabled));
    }

    public void SetUartMode(Ft260UartFlowControl mode)
    {
        if (!Enum.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unsupported FT260 UART mode.");

        lock (_transport.Sync)
            _transport.SetFeature(Ft260Reports.CreateSetUartModeReport(mode));
    }

    public void EnableInterruptWakeup(bool enabled)
    {
        lock (_transport.Sync)
            _transport.SetFeature(Ft260Reports.CreateEnableInterruptWakeupReport(enabled));
    }

    public void SelectGpio2Function(Ft260Gpio2Function function)
    {
        if (!Enum.IsDefined(function))
            throw new ArgumentOutOfRangeException(nameof(function), function, "Unsupported FT260 GPIO2 function.");

        lock (_transport.Sync)
            _transport.SetFeature(Ft260Reports.CreateSelectGpio2FunctionReport(function));
    }

    public void EnableUartDcdRi(bool enabled)
    {
        lock (_transport.Sync)
            _transport.SetFeature(Ft260Reports.CreateEnableUartDcdRiReport(enabled));
    }

    public void SelectGpioAFunction(Ft260GpioAFunction function)
    {
        if (!Enum.IsDefined(function))
            throw new ArgumentOutOfRangeException(nameof(function), function, "Unsupported FT260 GPIOA function.");

        lock (_transport.Sync)
            _transport.SetFeature(Ft260Reports.CreateSelectGpioAFunctionReport(function));
    }

    public void SelectGpioGFunction(Ft260GpioGFunction function)
    {
        if (!Enum.IsDefined(function))
            throw new ArgumentOutOfRangeException(nameof(function), function, "Unsupported FT260 GPIOG function.");

        lock (_transport.Sync)
            _transport.SetFeature(Ft260Reports.CreateSelectGpioGFunctionReport(function));
    }

    public void SetInterruptTriggerCondition(
        Ft260InterruptTriggerCondition condition,
        Ft260InterruptLevelDuration duration)
    {
        if (!Enum.IsDefined(condition))
            throw new ArgumentOutOfRangeException(nameof(condition), condition, "Unsupported FT260 interrupt trigger condition.");
        if (!Enum.IsDefined(duration))
            throw new ArgumentOutOfRangeException(nameof(duration), duration, "Unsupported FT260 interrupt level/duration.");

        lock (_transport.Sync)
            _transport.SetFeature(Ft260Reports.CreateSetInterruptTriggerConditionReport(condition, duration));
    }

    public void SetSuspendOutPolarity(bool activeLow)
    {
        lock (_transport.Sync)
            _transport.SetFeature(Ft260Reports.CreateSetSuspendOutPolarityReport(activeLow));
    }

    public void EnableUartRiWakeup(bool enabled)
    {
        lock (_transport.Sync)
            _transport.SetFeature(Ft260Reports.CreateEnableUartRiWakeupReport(enabled));
    }

    public void SetUartRiWakeupConfig(Ft260UartRiWakeup config)
    {
        if (!Enum.IsDefined(config))
            throw new ArgumentOutOfRangeException(nameof(config), config, "Unsupported FT260 UART RI wake-up configuration.");

        lock (_transport.Sync)
            _transport.SetFeature(Ft260Reports.CreateSetUartRiWakeupConfigReport(config));
    }

    public void ResetUart()
    {
        lock (_transport.Sync)
            _transport.SetFeature(Ft260Reports.CreateUartResetReport());
    }

    public void ConfigureUart(
        Ft260UartFlowControl flowControl,
        uint baudRate,
        Ft260UartDataBits dataBits,
        Ft260UartParity parity,
        Ft260UartStopBits stopBits,
        bool breaking)
    {
        ValidateUartArguments(flowControl, baudRate, dataBits, parity, stopBits);

        lock (_transport.Sync)
        {
            _transport.SetFeature(Ft260Reports.CreateConfigureUartReport(
                flowControl, baudRate, dataBits, parity, stopBits, breaking));
        }
    }

    public void SetUartBaudRate(uint baudRate)
    {
        if (baudRate is < 1200 or > 12_000_000)
            throw new ArgumentOutOfRangeException(nameof(baudRate), baudRate, "UART baud rate must be between 1200 and 12000000.");

        lock (_transport.Sync)
            _transport.SetFeature(Ft260Reports.CreateSetUartBaudRateReport(baudRate));
    }

    public void SetUartDataBits(Ft260UartDataBits dataBits)
    {
        if (!Enum.IsDefined(dataBits))
            throw new ArgumentOutOfRangeException(nameof(dataBits), dataBits, "Unsupported FT260 UART data-bit format.");

        lock (_transport.Sync)
            _transport.SetFeature(Ft260Reports.CreateSetUartDataBitsReport(dataBits));
    }

    public void SetUartParity(Ft260UartParity parity)
    {
        if (!Enum.IsDefined(parity))
            throw new ArgumentOutOfRangeException(nameof(parity), parity, "Unsupported FT260 UART parity format.");

        lock (_transport.Sync)
            _transport.SetFeature(Ft260Reports.CreateSetUartParityReport(parity));
    }

    public void SetUartStopBits(Ft260UartStopBits stopBits)
    {
        if (!Enum.IsDefined(stopBits))
            throw new ArgumentOutOfRangeException(nameof(stopBits), stopBits, "Unsupported FT260 UART stop-bit format.");

        lock (_transport.Sync)
            _transport.SetFeature(Ft260Reports.CreateSetUartStopBitsReport(stopBits));
    }

    public void SetUartBreaking(bool breaking)
    {
        lock (_transport.Sync)
            _transport.SetFeature(Ft260Reports.CreateSetUartBreakingReport(breaking));
    }

    public void SetUartXonXoff(byte xon, byte xoff)
    {
        lock (_transport.Sync)
            _transport.SetFeature(Ft260Reports.CreateSetUartXonXoffReport(xon, xoff));
    }

    private static void ValidateUartArguments(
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
