namespace FT260.Types;

/// <summary>Decoded fields from the 0xA1 system-status feature-input report.</summary>
/// <remarks>Byte 0 is the report ID; properties map to bytes 1-14. Bytes 15-25 are reserved in AN_394 v1.3.</remarks>
public sealed record Ft260SystemStatus(
    Ft260ChipMode ChipMode,
    Ft260SystemClock Clock,
    bool Suspended,
    bool Ready,
    bool I2cEnabled,
    Ft260UartFlowControl UartMode,
    bool HidOverI2cEnabled,
    Ft260Gpio2Function Gpio2Function,
    Ft260GpioAFunction GpioAFunction,
    Ft260GpioGFunction GpioGFunction,
    bool SuspendOutputActiveLow,
    bool InterruptWakeupEnabled,
    Ft260InterruptTriggerCondition InterruptTriggerCondition,
    Ft260InterruptLevelDuration InterruptLevelDuration,
    bool PowerSavingEnabled);

