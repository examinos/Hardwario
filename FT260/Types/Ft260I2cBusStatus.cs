namespace FT260.Types;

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

