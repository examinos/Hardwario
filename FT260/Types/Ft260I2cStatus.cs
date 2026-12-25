namespace FT260.Types;

public readonly struct Ft260I2cStatus(Ft260I2cBusStatus busStatus, ushort clockSpeedKHz = 0)
{
    public Ft260I2cBusStatus BusStatus { get; } = busStatus;
    public ushort ClockSpeedKHz { get; } = clockSpeedKHz;


    public bool ControllerBusy => (BusStatus & Ft260I2cBusStatus.ControllerBusy) != 0;
    public bool Error => (BusStatus & Ft260I2cBusStatus.Error) != 0;
    public bool AddressNotAcknowledged => (BusStatus & Ft260I2cBusStatus.AddressNack) != 0;
    public bool DataNotAcknowledged => (BusStatus & Ft260I2cBusStatus.DataNack) != 0;
    public bool ArbitrationLost => (BusStatus & Ft260I2cBusStatus.ArbitrationLost) != 0;
    public bool Success => (BusStatus & Ft260I2cBusStatus.ControllerIdle) != 0;
    public bool BusBusy => (BusStatus & Ft260I2cBusStatus.BusBusy) != 0;

    public ushort ClockKhz => ClockSpeedKHz;
}

