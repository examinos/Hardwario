namespace INA219;

/// <summary>INA219 register addresses.</summary>
public enum Ina219Register : byte
{
    Configuration = 0x00,
    ShuntVoltage = 0x01,
    BusVoltage = 0x02,
    Power = 0x03,
    Current = 0x04,
    Calibration = 0x05
}

/// <summary>INA219 bus-voltage full-scale range.</summary>
public enum Ina219BusVoltageRange : byte
{
    Volts16 = 0,
    Volts32 = 1
}

/// <summary>INA219 shunt-voltage PGA full-scale range.</summary>
public enum Ina219ShuntPgaRange : byte
{
    Millivolts40 = 0,
    Millivolts80 = 1,
    Millivolts160 = 2,
    Millivolts320 = 3
}

/// <summary>Supported INA219 ADC resolution or averaging settings.</summary>
public enum Ina219AdcMode : byte
{
    Bits9 = 0b0000,
    Bits10 = 0b0001,
    Bits11 = 0b0010,
    Bits12 = 0b0011,
    Samples2 = 0b1001,
    Samples4 = 0b1010,
    Samples8 = 0b1011,
    Samples16 = 0b1100,
    Samples32 = 0b1101,
    Samples64 = 0b1110,
    Samples128 = 0b1111
}

/// <summary>INA219 operating mode field values.</summary>
public enum Ina219OperatingMode : byte
{
    PowerDown = 0b000,
    ShuntVoltageTriggered = 0b001,
    BusVoltageTriggered = 0b010,
    ShuntAndBusTriggered = 0b011,
    AdcOff = 0b100,
    ShuntVoltageContinuous = 0b101,
    BusVoltageContinuous = 0b110,
    ShuntAndBusContinuous = 0b111
}

/// <summary>A snapshot of INA219 measurements and status.</summary>
/// <param name="BusVoltageVolts">Bus voltage in volts.</param>
/// <param name="ShuntVoltageVolts">Signed shunt voltage in volts.</param>
/// <param name="CurrentAmps">Current in amperes, or null unless calibrated and not overflowed.</param>
/// <param name="PowerWatts">Power in watts, or null unless calibrated and not overflowed.</param>
/// <param name="IsConversionReady">Whether the latest conversion has completed.</param>
/// <param name="IsMathOverflow">Whether the INA219 reports current/power math overflow.</param>
/// <param name="IsCalibrated">Whether a successful calibration is active in this driver.</param>
public sealed record Ina219Measurement(
    double BusVoltageVolts,
    double ShuntVoltageVolts,
    double? CurrentAmps,
    double? PowerWatts,
    bool IsConversionReady,
    bool IsMathOverflow,
    bool IsCalibrated);
