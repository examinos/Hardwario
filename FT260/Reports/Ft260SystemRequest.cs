namespace FT260;

/// <summary>Request codes carried at byte 1 of the 0xA1 System Setting feature-output report.</summary>
/// <remarks>Each request's parameter bytes begin at byte 2. See FT260/README.md for documented field offsets and values. Codes 0x10, 0x11, 0x50-0x53, and 0x61-0x65 are present in this catalog but their layouts are not specified by AN_394 v1.3.</remarks>
public enum Ft260SystemRequest : byte
{
    SetSystemClock = 0x01,
    SetI2cMode = 0x02,
    SetUartMode = 0x03,
    EnableInterruptWakeup = 0x05,
    SelectGpio2Function = 0x06,
    EnableUartDcdRi = 0x07,
    SelectGpioAFunction = 0x08,
    SelectGpioGFunction = 0x09,
    SetInterruptTriggerCondition = 0x0A,
    SetSuspendOutputPolarity = 0x0B,
    EnableUartRiWakeup = 0x0C,
    SetUartRiWakeupConfig = 0x0D,
    SetSuspendModeGpio0 = 0x10,
    SetSuspendModeGpioA = 0x11,
    ResetI2c = 0x20,
    SetI2cClockSpeed = 0x22,
    ResetUart = 0x40,
    ConfigureUart = 0x41,
    SetUartBaudRate = 0x42,
    SetUartDataBits = 0x43,
    SetUartParity = 0x44,
    SetUartStopBit = 0x45,
    SetUartBreaking = 0x46,
    SetUartXonXoffCharacters = 0x49,
    SetDriveStrength0 = 0x50,
    SetDriveStrength3 = 0x51,
    SetDriveStrength4 = 0x52,
    SetSlewRate0 = 0x53,
    SetGpioPullUp = 0x61,
    SetGpioOpenDrain = 0x62,
    SetGpioPullDown = 0x63,
    SetDriveStrengthGpio0 = 0x64,
    SetGpioSlewRate = 0x65
}
