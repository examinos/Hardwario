using FT260.Types;

namespace FT260.Interfaces;

/// <summary>System status and configuration operations for an FT260 device.</summary>
public interface IFt260SystemStatus
{
    /// <summary>Reads the A0 chip-version feature report.</summary>
    Ft260ChipVersion GetChipVersion();

    /// <summary>Reads the A1 system-status feature report.</summary>
    Ft260SystemStatus GetSystemStatus();

    /// <summary>Sets the FT260 system clock.</summary>
    void SetSystemClock(Ft260SystemClock clock);

    /// <summary>Enables or disables I2C mode.</summary>
    void SetI2cMode(bool enabled);

    /// <summary>Sets the UART flow-control mode.</summary>
    void SetUartMode(Ft260UartFlowControl mode);

    /// <summary>Enables or disables interrupt/wake-up.</summary>
    void EnableInterruptWakeup(bool enabled);

    /// <summary>Selects the GPIO2 function.</summary>
    void SelectGpio2Function(Ft260Gpio2Function function);

    /// <summary>Enables or disables UART DCD/RI reporting.</summary>
    void EnableUartDcdRi(bool enabled);

    /// <summary>Selects the GPIOA function.</summary>
    void SelectGpioAFunction(Ft260GpioAFunction function);

    /// <summary>Selects the GPIOG function.</summary>
    void SelectGpioGFunction(Ft260GpioGFunction function);

    /// <summary>Sets the interrupt trigger condition and level/duration.</summary>
    void SetInterruptTriggerCondition(
        Ft260InterruptTriggerCondition condition,
        Ft260InterruptLevelDuration duration);

    /// <summary>Sets the suspend-out output polarity.</summary>
    void SetSuspendOutPolarity(bool activeLow);

    /// <summary>Enables or disables UART RI wake-up.</summary>
    void EnableUartRiWakeup(bool enabled);

    /// <summary>Sets the UART RI wake-up edge configuration.</summary>
    void SetUartRiWakeupConfig(Ft260UartRiWakeup config);

    /// <summary>Resets the I2C controller.</summary>
    void ResetI2c();

    /// <summary>Sets the I2C clock speed in kHz.</summary>
    void SetI2cClock(int clockKhz);

    /// <summary>Resets the UART controller.</summary>
    void ResetUart();

    /// <summary>Applies all UART configuration fields in one feature report.</summary>
    void ConfigureUart(
        Ft260UartFlowControl flowControl,
        uint baudRate,
        Ft260UartDataBits dataBits,
        Ft260UartParity parity,
        Ft260UartStopBits stopBits,
        bool breaking);

    /// <summary>Sets the UART baud rate.</summary>
    void SetUartBaudRate(uint baudRate);

    /// <summary>Sets the UART data-bit format.</summary>
    void SetUartDataBits(Ft260UartDataBits dataBits);

    /// <summary>Sets the UART parity format.</summary>
    void SetUartParity(Ft260UartParity parity);

    /// <summary>Sets the UART stop-bit format.</summary>
    void SetUartStopBits(Ft260UartStopBits stopBits);

    /// <summary>Sets or clears the UART break condition.</summary>
    void SetUartBreaking(bool breaking);

    /// <summary>Sets the UART XON and XOFF characters.</summary>
    void SetUartXonXoff(byte xon, byte xoff);
}
