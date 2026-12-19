namespace FT260;

/// <summary>Decoded fields from the 0xA1 system-status feature-input report.</summary>
/// <remarks>Byte 0 is the report ID; properties map to bytes 1-14. Bytes 15-25 are reserved in AN_394 v1.3. See that guide for the chip-mode bits, clock values, GPIO function values, and interrupt-condition bit fields.</remarks>
public sealed record Ft260SystemStatus(
    byte ChipMode,
    byte Clock,
    bool Suspended,
    bool Ready,
    bool I2cEnabled,
    Ft260UartFlowControl UartMode,
    bool HidOverI2cEnabled,
    byte Gpio2Function,
    byte GpioAFunction,
    byte GpioGFunction,
    bool SuspendOutputActiveLow,
    bool InterruptWakeupEnabled,
    byte InterruptCondition,
    bool PowerSavingEnabled,
    byte[] RawReport);
