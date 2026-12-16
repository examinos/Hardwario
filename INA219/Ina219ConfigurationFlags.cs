namespace INA219;

/// <summary>
/// Selects named INA219 configuration settings. These are logical choice flags rather than
/// the register's raw bit positions; select exactly one value from each setting group.
/// </summary>
[Flags]
public enum Ina219ConfigurationFlags : ulong
{
    None = 0,

    BusVoltageRange16V = 1UL << 0,
    BusVoltageRange32V = 1UL << 1,
    BusVoltageRangeMask = BusVoltageRange16V | BusVoltageRange32V,

    ShuntPgaRange40mV = 1UL << 2,
    ShuntPgaRange80mV = 1UL << 3,
    ShuntPgaRange160mV = 1UL << 4,
    ShuntPgaRange320mV = 1UL << 5,
    ShuntPgaRangeMask = ShuntPgaRange40mV | ShuntPgaRange80mV | ShuntPgaRange160mV | ShuntPgaRange320mV,

    BusAdcBits9 = 1UL << 6,
    BusAdcBits10 = 1UL << 7,
    BusAdcBits11 = 1UL << 8,
    BusAdcBits12 = 1UL << 9,
    BusAdcSamples2 = 1UL << 10,
    BusAdcSamples4 = 1UL << 11,
    BusAdcSamples8 = 1UL << 12,
    BusAdcSamples16 = 1UL << 13,
    BusAdcSamples32 = 1UL << 14,
    BusAdcSamples64 = 1UL << 15,
    BusAdcSamples128 = 1UL << 16,
    BusAdcModeMask = BusAdcBits9 | BusAdcBits10 | BusAdcBits11 | BusAdcBits12 |
                     BusAdcSamples2 | BusAdcSamples4 | BusAdcSamples8 | BusAdcSamples16 |
                     BusAdcSamples32 | BusAdcSamples64 | BusAdcSamples128,

    ShuntAdcBits9 = 1UL << 17,
    ShuntAdcBits10 = 1UL << 18,
    ShuntAdcBits11 = 1UL << 19,
    ShuntAdcBits12 = 1UL << 20,
    ShuntAdcSamples2 = 1UL << 21,
    ShuntAdcSamples4 = 1UL << 22,
    ShuntAdcSamples8 = 1UL << 23,
    ShuntAdcSamples16 = 1UL << 24,
    ShuntAdcSamples32 = 1UL << 25,
    ShuntAdcSamples64 = 1UL << 26,
    ShuntAdcSamples128 = 1UL << 27,
    ShuntAdcModeMask = ShuntAdcBits9 | ShuntAdcBits10 | ShuntAdcBits11 | ShuntAdcBits12 |
                       ShuntAdcSamples2 | ShuntAdcSamples4 | ShuntAdcSamples8 | ShuntAdcSamples16 |
                       ShuntAdcSamples32 | ShuntAdcSamples64 | ShuntAdcSamples128,

    OperatingModePowerDown = 1UL << 28,
    OperatingModeShuntVoltageTriggered = 1UL << 29,
    OperatingModeBusVoltageTriggered = 1UL << 30,
    OperatingModeShuntAndBusTriggered = 1UL << 31,
    OperatingModeAdcOff = 1UL << 32,
    OperatingModeShuntVoltageContinuous = 1UL << 33,
    OperatingModeBusVoltageContinuous = 1UL << 34,
    OperatingModeShuntAndBusContinuous = 1UL << 35,
    OperatingModeMask = OperatingModePowerDown | OperatingModeShuntVoltageTriggered |
                       OperatingModeBusVoltageTriggered | OperatingModeShuntAndBusTriggered |
                       OperatingModeAdcOff | OperatingModeShuntVoltageContinuous |
                       OperatingModeBusVoltageContinuous | OperatingModeShuntAndBusContinuous,

    All = BusVoltageRangeMask | ShuntPgaRangeMask | BusAdcModeMask | ShuntAdcModeMask | OperatingModeMask
}
