namespace FT260;

[Flags]
public enum Ft260ChipMode : byte
{
    None = 0,
    Dcnf0 = 1 << 0,
    Dcnf1 = 1 << 1
}

public enum Ft260SystemClock : byte
{
    Mhz12 = 0,
    Mhz24 = 1,
    Mhz48 = 2
}

public enum Ft260UartFlowControl : byte
{
    Disabled = 0,
    RtsCts = 1,
    DtrDsr = 2,
    XonXoff = 3,
    NoFlowControl = 4
}

public enum Ft260Gpio2Function : byte
{
    Gpio = 0,
    SuspendOutput = 1,
    PowerEnable = 2,
    TransmitLed = 4
}

public enum Ft260GpioAFunction : byte
{
    Gpio = 0,
    TransmitActive = 3,
    TransmitLed = 4
}

public enum Ft260GpioGFunction : byte
{
    Gpio = 0,
    PowerEnable = 2,
    ReceiveLed = 5,
    BatteryChargeDetect = 6
}

public enum Ft260InterruptTriggerCondition : byte
{
    RisingEdge = 0,
    LevelHigh = 1,
    FallingEdge = 2,
    LevelLow = 3
}

public enum Ft260InterruptLevelDuration : byte
{
    OneMillisecond = 1,
    FiveMilliseconds = 2,
    ThirtyMilliseconds = 3
}

public enum Ft260UartRiWakeup : byte
{
    RaisingEdge = 0,
    FallingEdge = 1
}


public enum Ft260UartDataBits : byte
{
    Seven = 7,
    Eight = 8
}

public enum Ft260UartParity : byte
{
    None = 0,
    Odd = 1,
    Even = 2,
    High = 3,
    Low = 4
}

public enum Ft260UartStopBits : byte
{
    One = 0,
    Two = 2
}

[Flags]
public enum Ft260I2cBusStatus : byte
{
    None = 0,
    ControllerBusy = 1 << 0,
    Error = 1 << 1,
    AddressNack = 1 << 2,
    DataNack = 1 << 3,
    ArbitrationLost = 1 << 4,
    ControllerIdle = 1 << 5,
    BusBusy = 1 << 6
}

/// <summary>UART DCD and RI status flags (AN_394 section 4.6.4).</summary>
[Flags]
public enum Ft260UartDcdRiStatus : byte
{
    None = 0,
    Dcd = 1 << 0,
    Ri = 1 << 1
}



[Flags]
public enum Ft260Gpio : byte
{
    None = 0,
    Gpio0 = 1 << 0,
    Gpio1 = 1 << 1,
    Gpio2 = 1 << 2,
    Gpio3 = 1 << 3,
    Gpio4 = 1 << 4,
    Gpio5 = 1 << 5
}

[Flags]
public enum Ft260GpioEx : byte
{
    None = 0,
    GpioA = 1 << 0,
    GpioB = 1 << 1,
    GpioC = 1 << 2,
    GpioD = 1 << 3,
    GpioE = 1 << 4,
    GpioF = 1 << 5,
    GpioG = 1 << 6,
    GpioH = 1 << 7
}


/// <summary>UART DCD and RI interrupt status flags (AN_394 section 4.8).</summary>
[Flags]
public enum Ft260UartInterruptFlags : byte
{
    None = 0,
    DcdOccurred = 1 << 0,
    DcdStatus = 1 << 1,
    RiOccurred = 1 << 2,
    RiStatus = 1 << 3
}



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


public readonly struct Ft260I2cStatus
{
    public Ft260I2cStatus(Ft260I2cBusStatus busStatus, ushort clockSpeedKHz = 0)
    {
        BusStatus = busStatus;
        ClockSpeedKHz = clockSpeedKHz;
        Raw = (byte)busStatus;
    }

    public Ft260I2cStatus(byte raw, ushort clockKHz = 0)
        : this((Ft260I2cBusStatus)raw, clockKHz)
    {
    }

    public Ft260I2cBusStatus BusStatus { get; }
    public ushort ClockSpeedKHz { get; }
    public byte Raw { get; }
    public ushort ClockKhz => ClockSpeedKHz;

    public bool ControllerBusy => (BusStatus & Ft260I2cBusStatus.ControllerBusy) != 0;
    public bool Error => (Raw & 0x1e) != 0;
    public bool AddressNotAcknowledged => (BusStatus & Ft260I2cBusStatus.AddressNack) != 0;
    public bool DataNotAcknowledged => (BusStatus & Ft260I2cBusStatus.DataNack) != 0;
    public bool ArbitrationLost => (BusStatus & Ft260I2cBusStatus.ArbitrationLost) != 0;
    public bool Success => (BusStatus & Ft260I2cBusStatus.ControllerIdle) != 0;
    public bool BusBusy => (BusStatus & Ft260I2cBusStatus.BusBusy) != 0;

    public override string ToString() => $"0x{Raw:X2}";
}


/// <summary>Decoded fields from the 0xE0 UART Settings feature-input report.</summary>
public sealed record Ft260UartSettings(
    Ft260UartFlowControl FlowControl,
    uint BaudRate,
    Ft260UartDataBits DataBits,
    Ft260UartParity Parity,
    Ft260UartStopBits StopBits,
    bool Breaking);


/// <summary>GPIO values and directions (AN_394 section 4.7).</summary>
public sealed record Ft260GpioState(
    Ft260Gpio Values,
    Ft260Gpio Directions,
    Ft260GpioEx ExtendedValues,
    Ft260GpioEx ExtendedDirections);


/// <summary>Decoded fields from the 0xB1 interrupt-input report.</summary>
public sealed record Ft260InterruptStatus(
    bool ExternalInterrupt,
    Ft260UartInterruptFlags UartInterrupts);

