namespace FT260;

public sealed partial class Ft260
{
    private const byte ReportChipVersion = 0xA0;
    private const byte ReportSystemStatus = 0xA1;
    private const byte ReportGpio = 0xB0;
    private const byte ReportI2cStatus = 0xC0;
    private const byte ReportI2cRead = 0xC2;
    private const byte ReportI2cDataMin = 0xD0;

    private const byte SetSystemClock = 0x01;
    private const byte SetI2cMode = 0x02;
    private const byte SetUartMode = 0x03;
    private const byte ResetI2cCommand = 0x20;
    private const byte SetI2cClockCommand = 0x22;

    private const byte I2cConditionStart = 0x02;
    private const byte I2cConditionRepeatedStart = 0x03;
    private const byte I2cConditionStop = 0x04;
    private const byte I2cConditionStartAndStop = 0x06;
    private const byte I2cConditionRepeatedStartAndStop = 0x07;

    private const int HidReportSize = 64;
    private const int MaxWritePayload = 60;
    private const int MaxReadPayload = 60;
}
