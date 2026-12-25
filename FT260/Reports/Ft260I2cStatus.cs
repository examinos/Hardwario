using FT260.Types;

namespace FT260;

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

